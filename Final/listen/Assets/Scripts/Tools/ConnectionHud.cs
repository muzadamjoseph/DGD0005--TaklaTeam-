// Gato: Fish Grab - the connection box in the top left corner (IMGUI, no Canvas needed).
// Started from our Pong HUD and cut down to what this game needs.
//
//   dedicated version (NetMode.Listen = false):
//       the server is its own program (see ServerBootstrap). Players type its IP + port and press Join.
//   listen version (NetMode.Listen = true):
//       one player presses Start Host = server + player in one window. The guest types the host's IP,
//       or uses Host via Relay / Join via Relay with a six-letter code (no IP needed).
//
// Other scripts can show a message with ConnectionHud.Flash("...").
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using FishNet;
using FishNet.Transporting.UTP;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

public class ConnectionHud : MonoBehaviour
{
    [SerializeField] private string address = "127.0.0.1";
    [SerializeField] private float testLagMs = 150f;
    [SerializeField] private Texture2D logo;

    private NetworkManager _nm;
    private LocalConnectionState _serverState = LocalConnectionState.Stopped;
    private LocalConnectionState _clientState = LocalConnectionState.Stopped;
    private string _port;
    private string _myIps = "";

    private static string _flash = "";
    private static float _flashUntil;

    /// One line, shown for three seconds.
    public static void Flash(string text) { _flash = text; _flashUntil = Time.time + 3f; }

    private void Start()
    {
        _nm = InstanceFinder.NetworkManager;
        if (_nm == null)
        {
            Debug.LogError("[HUD] No NetworkManager in the scene.");
            enabled = false;
            return;
        }
        _nm.ServerManager.OnServerConnectionState += OnServerState;
        _nm.ClientManager.OnClientConnectionState += OnClientState;
        _port = NetMode.DefaultPort.ToString();
        _myIps = LocalIps();
        address = PlayerPrefs.GetString("ip", address);           // the last IP we joined, so nobody types it twice
        AudioListener.volume = PlayerPrefs.GetFloat("volume", 0.5f);
    }

    private void OnDestroy()
    {
        if (_nm == null) return;
        _nm.ServerManager.OnServerConnectionState -= OnServerState;
        _nm.ClientManager.OnClientConnectionState -= OnClientState;
    }

    private void OnServerState(ServerConnectionStateArgs args) => _serverState = args.ConnectionState;

    // HOST LEFT: our client was connected and stopped without us pressing a button.
    // On a guest that means the host (or the dedicated server) went away.
    private bool _leavingOnPurpose, _hostLeft, _wasConnected;
    private string _connectingTo = "", _connectFailed = "";
    private float _connectStart;

    private static string CouldNotConnect(string who) =>
        $"Could not connect to {who}. Is the {(NetMode.Listen ? "host" : "server")} running? " +
        "Is the IP right (Tailscale: 100.x.x.x)? Is Tailscale on? Did Windows Firewall allow the game?";

    private void OnClientState(ClientConnectionStateArgs args)
    {
        _clientState = args.ConnectionState;
        if (args.ConnectionState == LocalConnectionState.Starting) _hostLeft = false;
        if (args.ConnectionState == LocalConnectionState.Started) { _wasConnected = true; _connectingTo = ""; }
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            // never got in: wrong IP, server not running, Tailscale off or the firewall said no
            if (!_wasConnected && !_leavingOnPurpose && _connectingTo != "")
                _connectFailed = CouldNotConnect(_connectingTo);
            _connectingTo = "";
            if (_wasConnected && !_leavingOnPurpose)
            {
                _hostLeft = true;
                Debug.Log(NetMode.Listen ? "[Client] HOST LEFT: the host closed the game, the match is over." : "[Client] SERVER LOST: the server stopped.");
            }
            _leavingOnPurpose = false;
            _wasConnected = false;
        }
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F7)) ToggleLag();
        if (Input.GetKeyDown(KeyCode.M)) SetVolume(AudioListener.volume > 0f ? 0f : 0.5f);

        // the transport does not always report a failed connect, so we give up ourselves after 12 s
        if (_connectingTo != "" && _clientState != LocalConnectionState.Started && Time.time - _connectStart > 12f)
        {
            _connectFailed = CouldNotConnect(_connectingTo);
            _connectingTo = "";
            _leavingOnPurpose = true;
            _nm.ClientManager.StopConnection();
            // UTP keeps its half-open driver after a failed connect, and then Start Host fails.
            // Its own clean-up method is private, so we call it by name.
            if (_nm.TransportManager.Transport is UnityTransport utp)
                typeof(UnityTransport).GetMethod("ShutdownInternals", BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(utp, null);
            _clientState = LocalConnectionState.Stopped;   // back to the start box even if no event comes
        }
    }

    private static void SetVolume(float v)
    {
        AudioListener.volume = v;
        PlayerPrefs.SetFloat("volume", v);
    }

    // ---------- start / stop ----------

    private ushort Port() => ushort.TryParse(_port, out ushort p) ? p : NetMode.DefaultPort;

    /// Listen on every network card, not only 127.0.0.1, or the second computer cannot reach us.
    public static void StartServer(NetworkManager nm, ushort port)
    {
        // after a Relay game the transport is still in Relay mode: this puts it back to plain IP + port
        if (nm.TransportManager.Transport is UnityTransport utp) utp.SetConnectionData("127.0.0.1", port, "0.0.0.0");
        nm.TransportManager.Transport.SetServerBindAddress("0.0.0.0", IPAddressType.IPv4);
        nm.TransportManager.Transport.SetPort(port);
        nm.ServerManager.StartConnection();
    }

    private void StartHost()
    {
        StartServer(_nm, Port());                                 // 1. become the server
        _nm.ClientManager.StartConnection("127.0.0.1", Port());   // 2. and a player of it, in the same window
    }

    private void StopHost()
    {
        _leavingOnPurpose = true;
        _nm.ClientManager.StopConnection();
        _nm.ServerManager.StopConnection(true);
        _relayCode = "";
    }

    private void Join()
    {
        if (_nm.TransportManager.Transport is UnityTransport utp) utp.SetConnectionData(address.Trim(), Port());
        PlayerPrefs.SetString("ip", address.Trim());
        _connectingTo = $"{address.Trim()}:{Port()}";
        _connectStart = Time.time;
        _leavingOnPurpose = false;   // may be left over from a connect that timed out
        _connectFailed = "";
        _nm.ClientManager.StartConnection(address.Trim(), Port());
    }

    private void Leave()
    {
        _leavingOnPurpose = true;
        _nm.ClientManager.StopConnection();
    }

    // ---------- lag test ----------

    private bool LagOn => _nm != null && _nm.TransportManager.LatencySimulator.GetEnabled();

    /// F7: adds testLagMs to every packet THIS computer sends. Turn it on on the guest for the 150 ms test.
    private void ToggleLag()
    {
        var sim = _nm.TransportManager.LatencySimulator;
        sim.SetLatency((long)testLagMs);
        sim.SetEnabled(!sim.GetEnabled());
        Flash(sim.GetEnabled() ? $"Lag test ON: +{testLagMs:0} ms on what this computer sends" : "Lag test OFF");
    }

    // ---------- Relay (listen version, bonus) ----------

    private string _joinCode = "";
    private string _relayCode = "";
    private bool _relayBusy;

    private async void HostViaRelay()
    {
        _relayBusy = true;
        try { _relayCode = await RelayLink.StartHostAsync(_nm); }
        catch (Exception e) { Debug.LogError($"[Relay] Host failed: {e.Message}"); Flash("Relay host failed: " + e.Message); }
        finally { _relayBusy = false; }
    }

    private async void JoinViaRelay()
    {
        _relayBusy = true;
        try { await RelayLink.StartGuestAsync(_nm, _joinCode); }
        catch (Exception e) { Debug.LogError($"[Relay] Join failed: {e.Message}"); Flash("Relay join failed: " + e.Message); }
        finally { _relayBusy = false; }
    }

    // ---------- drawing ----------
    // Not connected: a lobby box in the middle. Connected: a thin bar on top (the camera leaves it free),
    // so nothing covers the arena while we play. Match.cs draws the score in the same bar.

    public const float BarHeight = 0.14f;   // part of the screen above the arena (the camera rect starts below it)

    private void OnGUI()
    {
        if (_nm == null) return;

        bool bothStopped = _serverState == LocalConnectionState.Stopped && _clientState == LocalConnectionState.Stopped;
        bool isHost = _serverState == LocalConnectionState.Started && _clientState == LocalConnectionState.Started;

        if (bothStopped || _relayBusy) Lobby();
        else Bar(isHost);

        VolumeSlider();

        if (Time.time < _flashUntil)
        {
            Rect r = new Rect(0, Screen.height * (BarHeight + 0.05f), Screen.width, 40);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), $"<color=#000000>{_flash}</color>", Center(22));
            GUI.Label(r, $"<color=#ffcc55>{_flash}</color>", Center(22));
        }
    }

    private void Lobby()
    {
        GUILayout.BeginArea(new Rect(Screen.width / 2f - 190, Screen.height * 0.18f, 380, Screen.height * 0.8f));
        GUILayout.BeginVertical(GUI.skin.box);
        if (logo != null)
        {
            Rect r = GUILayoutUtility.GetRect(360, 360f * logo.height / logo.width);
            GUI.DrawTexture(r, logo, ScaleMode.ScaleToFit);
        }
        else GUILayout.Label("<b>GATO: FISH GRAB</b>", Center(26));
        GUILayout.Label(NetMode.Listen ? "listen server version: one player is the host" : "dedicated server version: join the server program", Center(13));
        GUILayout.Space(8);

        if (_hostLeft)
        {
            GUILayout.Label(NetMode.Listen ? "<b>HOST LEFT</b>" : "<b>SERVER LOST</b>", Big());
            GUILayout.Label(NetMode.Listen
                ? "The host closed the game. The server was inside the host's game, so the match is gone for everybody."
                : "The server program stopped. Start it again and join.", Wrap());
            GUILayout.Space(6);
        }
        if (_connectFailed != "")
        {
            GUILayout.Label($"<color=#ff7766>{_connectFailed}</color>", Wrap());
            GUILayout.Space(6);
        }

        if (_relayBusy) GUILayout.Label("Relay: asking Unity's servers...");
        else
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(NetMode.Listen ? "Host IP" : "Server IP", GUILayout.Width(70));
            address = GUILayout.TextField(address);
            GUILayout.Label("Port", GUILayout.Width(30));
            _port = GUILayout.TextField(_port, 5, GUILayout.Width(50));
            GUILayout.EndHorizontal();

            if (GUILayout.Button(NetMode.Listen ? "Join the host" : "Join the server", GUILayout.Height(30))) Join();

            if (NetMode.Listen)
            {
                GUILayout.Space(6);
                if (GUILayout.Button("Start Host", GUILayout.Height(30))) StartHost();
                GUILayout.Space(6);
                if (GUILayout.Button("Host via Relay")) HostViaRelay();
                GUILayout.BeginHorizontal();
                _joinCode = GUILayout.TextField(_joinCode, 6, GUILayout.Width(110));
                if (GUILayout.Button("Join via Relay")) JoinViaRelay();
                GUILayout.EndHorizontal();
            }
#if UNITY_EDITOR
            else if (GUILayout.Button("Start Server (editor test only)")) StartServer(_nm, Port());
#endif
        }
        GUILayout.Space(6);
        GUILayout.Label($"This computer: {_myIps}", Wrap());
        GUILayout.Label("<size=11>Same computer: 127.0.0.1. Other home: the Tailscale IP (100.x.x.x) of the " +
                        (NetMode.Listen ? "host" : "server") + ".</size>", Wrap());
        GUILayout.Label("A/D or arrows run, Space jump, E shuriken. First cat to 5 fish wins.", Wrap());
        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private void Bar(bool isHost)
    {
        float h = Screen.height * BarHeight;
        GUILayout.BeginArea(new Rect(8, 4, 300, h - 4));
        GUILayout.BeginHorizontal();
        GUILayout.Label($"<b>GATO</b> <size=11>{(NetMode.Listen ? (isHost ? "listen, I am the HOST" : "listen, guest") : "dedicated")}</size>", Rich());
        if (isHost) { if (GUILayout.Button("Stop Host", GUILayout.Width(80))) StopHost(); }
        else if (_clientState != LocalConnectionState.Stopped) { if (GUILayout.Button("Leave", GUILayout.Width(60))) Leave(); }
        else if (GUILayout.Button("Stop Server", GUILayout.Width(90))) _nm.ServerManager.StopConnection(true);
        GUILayout.EndHorizontal();

        if (_clientState == LocalConnectionState.Starting && _connectingTo != "")
            GUILayout.Label($"<color=#ffcc55>Connecting to {_connectingTo} ...</color>", Rich());
        if (_clientState == LocalConnectionState.Started)
        {
            long rtt = _nm.TimeManager.RoundTripTime;
            string c = rtt >= 120 ? "#ff7766" : rtt >= 60 ? "#ffcc55" : "#88ee88";
            GUILayout.Label($"<b><color={c}>RTT {rtt} ms</color></b>   lag test (F7): {(LagOn ? $"<color=#ff7766>ON +{testLagMs:0} ms</color>" : "off")}", Rich());
        }
        if (_serverState == LocalConnectionState.Started)
            GUILayout.Label(_relayCode != "" ? $"<b>JOIN CODE: {_relayCode}</b>" : $"<size=11>server: {_nm.ServerManager.Clients.Count} client(s), {_myIps}:{Port()}</size>", Rich());
        GUILayout.EndArea();
    }

    private static string LocalIps()
    {
        try
        {
            List<string> ips = new List<string>();
            foreach (IPAddress ip in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip) || ip.ToString().StartsWith("169.254.")) continue;
                byte[] b = ip.GetAddressBytes();
                // Tailscale gives every computer an address in 100.64.0.0/10. Show it first: that is the one friends need.
                if (b[0] == 100 && b[1] >= 64 && b[1] <= 127) ips.Insert(0, ip + " (Tailscale)");
                else ips.Add(ip.ToString());
            }
            return ips.Count > 0 ? string.Join(", ", ips) : "127.0.0.1";
        }
        catch (Exception) { return "?"; }
    }

    // bottom right corner, always there: the sound was too loud for some of us
    private void VolumeSlider()
    {
        Rect r = new Rect(Screen.width - 230, Screen.height - 26, 222, 22);
        GUI.Label(new Rect(r.x, r.y, 90, r.height), $"<size=12>Volume {AudioListener.volume * 100f:0}%</size>", Rich());
        float v = GUI.HorizontalSlider(new Rect(r.x + 92, r.y + 6, 100, r.height), AudioListener.volume, 0f, 1f);
        if (!Mathf.Approximately(v, AudioListener.volume)) SetVolume(v);
        GUI.Label(new Rect(r.x + 198, r.y, 30, r.height), "<size=11>M</size>", Rich());
    }

    private static GUIStyle Rich() => new GUIStyle(GUI.skin.label) { richText = true };
    public static GUIStyle Center(int size) => new GUIStyle(GUI.skin.label) { richText = true, alignment = TextAnchor.MiddleCenter, fontSize = size, wordWrap = true };
    private static GUIStyle Wrap() => new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true };

    private static GUIStyle Big()
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 26 };
        s.normal.textColor = new Color(1f, 0.8f, 0.33f);
        return s;
    }
}
