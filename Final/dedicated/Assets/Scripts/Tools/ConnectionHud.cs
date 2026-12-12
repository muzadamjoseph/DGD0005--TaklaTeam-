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
    private float _startedAt;   // when this client got in, to notice a match that never shows up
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
        AudioListener.volume = 1f;   // the music and effect knobs (GameAudio) do the volume now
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

    private static string CouldNotConnect(string who) => who.StartsWith("Relay")
        ? $"Can't reach {who}. Check the code and that the host is still in HOST VIA RELAY, or use JOIN HOST with the host's Tailscale IP."
        : $"Can't reach {who}. Check the address, that the {(NetMode.Listen ? "host" : "server")} is running, " +
          "Tailscale is on, and Firewall allows the game.";

    private void OnClientState(ClientConnectionStateArgs args)
    {
        _clientState = args.ConnectionState;
        if (args.ConnectionState == LocalConnectionState.Starting) _hostLeft = false;
        if (args.ConnectionState == LocalConnectionState.Started) { _wasConnected = true; _connectingTo = ""; _startedAt = Time.time; }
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
        if (Input.GetKeyDown(KeyCode.M)) GameAudio.Muted = !GameAudio.Muted;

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

    // ---------- start / stop ----------

    private ushort Port() => ushort.TryParse(_port, out ushort p) ? p : NetMode.DefaultPort;

    /// Listen on every network card, not only 127.0.0.1, or the second computer cannot reach us.
    public static void StartServer(NetworkManager nm, ushort port)
    {
        // after a Relay game the transport is still in Relay mode: this puts it back to plain IP + port
        if (nm.TransportManager.Transport is UnityTransport utp) { utp.UseWebSockets = false; utp.SetConnectionData("127.0.0.1", port, "0.0.0.0"); }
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
        if (_nm.TransportManager.Transport is UnityTransport utp) { utp.UseWebSockets = false; utp.SetConnectionData(address.Trim(), Port()); }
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
        Flash(sim.GetEnabled() ? $"F7 LAG ON · +{testLagMs:0} ms outbound" : "F7 LAG OFF");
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
        _connectFailed = "";
        _leavingOnPurpose = false;
        try
        {
            await RelayLink.StartGuestAsync(_nm, _joinCode);
            _connectingTo = $"Relay room {_joinCode.Trim().ToUpperInvariant()}";   // so the 12 s give-up also covers Relay
            _connectStart = Time.time;
        }
        catch (Exception e) { Debug.LogError($"[Relay] Join failed: {e.Message}"); Flash("Relay join failed: " + e.Message); }
        finally { _relayBusy = false; }
    }

    // ---------- drawing (layout and words from our design doc, 1280 x 720 virtual screen) ----------
    // Not connected: the lobby panel in the middle. Connected: the top bar (the camera leaves it free),
    // so nothing covers the arena while we play. Match.cs draws the score in the same bar.

    public const float BarHeight = 0.11f;         // part of the screen above the arena (the camera rect starts below it)
    public const float BottomBarHeight = 0.06f;   // the key bar under the arena

    private void OnGUI()
    {
        if (_nm == null) return;
        float w = UiSkin.Begin();

        bool bothStopped = _serverState == LocalConnectionState.Stopped && _clientState == LocalConnectionState.Stopped;
        bool isHost = _serverState == LocalConnectionState.Started && _clientState == LocalConnectionState.Started;

        if (bothStopped || _relayBusy) Lobby(w);
        else Bar(isHost);

        VolumeControls(w);

        if (Time.time < _flashUntil)
        {
            // one short message under the top bar: red-orange when the server said no
            bool no = _flash.StartsWith("REFUSED");
            GUIStyle st = UiSkin.Txt(UiSkin.I?.roboto, 17, TextAnchor.MiddleCenter);
            float tw = Mathf.Max(400f, st.CalcSize(new GUIContent(_flash)).x + 48f);
            Rect r = new Rect(w / 2f - tw / 2f, UiSkin.H * BarHeight + 14f, tw, 46f);
            UiSkin.Panel(r, 0.92f);
            UiSkin.Shadow(r, _flash, st, no ? UiSkin.Red : UiSkin.Gold, 1f);
        }
        GUI.matrix = Matrix4x4.identity;
    }

    private void Lobby(float w)
    {
        UiSkin k = UiSkin.I;
        Rect box = new Rect(w / 2f - 260f, 52f, 520f, 600f);
        UiSkin.Panel(box);
        float x = box.x + 30f, cw = box.width - 60f, y = box.y + 24f;

        if (logo != null)
        {
            float lh = cw * logo.height / logo.width;
            GUI.DrawTexture(new Rect(x, y, cw, lh), logo, ScaleMode.ScaleToFit);
            y += lh + 4f;
        }
        else { UiSkin.Shadow(new Rect(x, y, cw, 40), "GATO: FISH GRAB", UiSkin.Txt(k?.anton, 30, TextAnchor.MiddleCenter), UiSkin.Gold); y += 44f; }

        UiSkin.Shadow(new Rect(x, y, cw, 22), NetMode.Listen ? "LISTEN SERVER · one player hosts" : "DEDICATED SERVER · join the server",
                      UiSkin.Txt(k?.oswald, 15, TextAnchor.MiddleCenter), UiSkin.Cyan, 1f);
        y += 30f;

        // what went wrong last time: the host or server is gone, or we never got in
        string problem = "", detail = "";
        if (_hostLeft)
        {
            problem = NetMode.Listen ? "HOST LEFT" : "SERVER LOST";
            detail = NetMode.Listen ? "Host closed the game. The match has ended." : "Server stopped. Start it again, then rejoin.";
        }
        else if (_connectFailed != "") detail = _connectFailed;
        if (detail != "")
        {
            Rect e = new Rect(x, y, cw, problem != "" ? 76f : 64f);
            UiSkin.Panel(e, 0.95f);
            if (problem != "") UiSkin.Shadow(new Rect(e.x, e.y + 8, e.width, 26), problem, UiSkin.Txt(k?.anton, 22, TextAnchor.MiddleCenter), UiSkin.Red);
            UiSkin.Shadow(new Rect(e.x + 16, e.y + (problem != "" ? 34 : 8), e.width - 32, 34), detail, UiSkin.Txt(k?.roboto, 13, TextAnchor.MiddleCenter, true), UiSkin.Red, 1f);
            y += e.height + 10f;
        }

        GUIStyle label = UiSkin.Txt(k?.oswald, 14);
        GUIStyle field = new GUIStyle(GUI.skin.textField) { font = k?.roboto, fontSize = 16, alignment = TextAnchor.MiddleLeft };
        if (_relayBusy)
        {
            UiSkin.Shadow(new Rect(x, y, cw, 30), "Relay: getting a link...", UiSkin.Txt(k?.roboto, 16, TextAnchor.MiddleCenter), UiSkin.Gold, 1f);
            y += 40f;
        }
        else
        {
            UiSkin.Shadow(new Rect(x, y, 80, 30), NetMode.Listen ? "HOST IP" : "SERVER IP", label, UiSkin.Text, 1f);
            address = GUI.TextField(new Rect(x + 84, y, cw - 84 - 100, 30), address, field);
            UiSkin.Shadow(new Rect(x + cw - 92, y, 40, 30), "PORT", label, UiSkin.Text, 1f);
            _port = GUI.TextField(new Rect(x + cw - 50, y, 50, 30), _port, 5, field);
            y += 40f;

            if (UiSkin.Button(new Rect(x, y, cw, 44), NetMode.Listen ? "JOIN HOST" : "JOIN SERVER", 18)) Join();
            y += 52f;

            if (NetMode.Listen)
            {
                if (UiSkin.Button(new Rect(x, y, cw, 44), "HOST GAME", 18)) StartHost();
                y += 52f;
                if (UiSkin.Button(new Rect(x, y, cw, 36), "HOST VIA RELAY", 15)) HostViaRelay();
                y += 42f;
                _joinCode = GUI.TextField(new Rect(x, y, 150, 36), _joinCode, 6, field);
                if (UiSkin.Button(new Rect(x + 158, y, cw - 158, 36), "JOIN VIA RELAY", 15)) JoinViaRelay();
                y += 46f;
            }
#if UNITY_EDITOR
            else
            {
                if (UiSkin.Button(new Rect(x, y, cw, 36), "START SERVER (EDITOR TEST)", 15)) StartServer(_nm, Port());
                y += 46f;
            }
#endif
        }

        GUIStyle small = UiSkin.Txt(k?.roboto, 13, TextAnchor.UpperCenter, true);
        UiSkin.Shadow(new Rect(x, y + 4, cw, 36), $"Same machine: 127.0.0.1. Remote: use the {(NetMode.Listen ? "host" : "server")} Tailscale IP (100.x.x.x).", small, UiSkin.Text, 1f);
        UiSkin.Shadow(new Rect(x, y + 40, cw, 20), $"First to {Match.TargetFish} fish wins.", small, UiSkin.Gold, 1f);
        UiSkin.Shadow(new Rect(x, box.yMax - 40, cw, 20), $"This machine: {_myIps}", UiSkin.Txt(k?.roboto, 13, TextAnchor.MiddleCenter), UiSkin.Text, 1f);
    }

    private void Bar(bool isHost)
    {
        UiSkin k = UiSkin.I;
        string mode = NetMode.Listen ? (isHost ? "LISTEN · HOST" : "LISTEN · GUEST") : "DEDICATED";
        UiSkin.Shadow(new Rect(10, 6, 170, 22), $"GATO  <color=#{UiSkin.Rgb(UiSkin.Dim)}>{mode}</color>", UiSkin.Txt(k?.oswald, 14), UiSkin.Text, 1f);
        if (isHost) { if (UiSkin.Button(new Rect(176, 3, 84, 28), "STOP HOST", 12)) StopHost(); }
        else if (_clientState != LocalConnectionState.Stopped) { if (UiSkin.Button(new Rect(176, 3, 70, 28), "LEAVE", 12)) Leave(); }
        else if (UiSkin.Button(new Rect(176, 3, 96, 28), "STOP SERVER", 12)) _nm.ServerManager.StopConnection(true);

        if (_clientState == LocalConnectionState.Starting && _connectingTo != "")
            UiSkin.Shadow(new Rect(10, 32, 240, 22), $"Connecting: {_connectingTo} ...", UiSkin.Txt(k?.roboto, 13), UiSkin.Gold, 1f);
        if (_clientState == LocalConnectionState.Started)
        {
            long rtt = _nm.TimeManager.RoundTripTime;
            Color c = rtt >= 120 ? UiSkin.Red : rtt >= 60 ? UiSkin.Gold : UiSkin.Hex("#88EE88");
            GUIStyle rs = UiSkin.Txt(k?.digits, 20);
            string rt = $"RTT {rtt} ms";
            float rw = rs.CalcSize(new GUIContent(rt)).x;   // 3-digit ping is wider, keep the F7 text after it
            UiSkin.Shadow(new Rect(10, 32, rw + 4, 26), rt, rs, c, 1f);
            UiSkin.Shadow(new Rect(10 + rw + 10, 34, 140, 22), LagOn ? $"F7 LAG: ON +{testLagMs:0} ms" : "F7 LAG: OFF", UiSkin.Txt(k?.oswald, 12), LagOn ? UiSkin.Red : UiSkin.Dim, 1f);
            // in, but the arena never came: the other side runs the other exe (listen vs dedicated) or an older build
            if (Time.time - _startedAt > 4f && (Match.Instance == null || !Match.Instance.IsClientInitialized))
                UiSkin.Shadow(new Rect(10, 58, 520, 22), NetMode.Listen ? "NO MATCH DATA: the host must use the same listen build as you." : "NO MATCH DATA: use the same build as the server (dedicated). To join a host, open the listen version.", UiSkin.Txt(k?.roboto, 13), UiSkin.Red, 1f);
        }
        if (_serverState == LocalConnectionState.Started)
        {
            string text = _relayCode != "" ? $"JOIN CODE: {_relayCode}" : $"SERVER · {_nm.ServerManager.Clients.Count} CLIENT(S) · {_myIps.Split(',')[0]}:{Port()}";
            UiSkin.Shadow(new Rect(10, 57, 250, 22), text, UiSkin.Txt(_relayCode != "" ? k?.digits : k?.roboto, _relayCode != "" ? 18 : 11), _relayCode != "" ? UiSkin.Cyan : UiSkin.Dim, 1f);
        }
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

    // bottom right, always there: music and effects have their own knob, M mutes both
    private void VolumeControls(float w)
    {
        UiSkin k = UiSkin.I;
        float y = UiSkin.H - UiSkin.H * BottomBarHeight + 3f;
        GUIStyle lab = UiSkin.Txt(k?.oswald, 11);
        string muted = GameAudio.Muted ? "  MUTED" : "";
        UiSkin.Shadow(new Rect(w - 222, y, 100, 18), $"MUSIC {GameAudio.MusicSetting * 100f:0}%{muted}", lab, GameAudio.Muted ? UiSkin.Red : UiSkin.Text, 1f);
        float m = GUI.HorizontalSlider(new Rect(w - 112, y + 5, 100, 12), GameAudio.MusicSetting, 0f, 1f);
        if (m != GameAudio.MusicSetting) GameAudio.MusicSetting = m;   // saved only when it moved
        UiSkin.Shadow(new Rect(w - 222, y + 19, 100, 18), $"SFX {GameAudio.SfxSetting * 100f:0}%{muted}", lab, GameAudio.Muted ? UiSkin.Red : UiSkin.Text, 1f);
        float e = GUI.HorizontalSlider(new Rect(w - 112, y + 24, 100, 12), GameAudio.SfxSetting, 0f, 1f);
        if (e != GameAudio.SfxSetting) GameAudio.SfxSetting = e;
    }
}
