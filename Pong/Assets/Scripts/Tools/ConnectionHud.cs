// Pong — a tiny debug HUD to start/stop the server and client (given; you do not write this one).
// Uses Unity's old IMGUI (OnGUI) so there is no Canvas to set up. Replace it with
// real UI later; the calls into FishNet stay the same.
//
//   NetworkManager.ServerManager.StartConnection()              -> become a server
//   NetworkManager.ClientManager.StartConnection(address, port) -> connect as a client
//   both of them, in this one process, client on 127.0.0.1      -> a host (Week 5: Start Host)
//   Host via Relay / Join via Relay with a six-letter code      -> the same, through Unity Relay (Week 6, RelayLink)
//   Host P2P / Join P2P with the host's Product User ID         -> the same star, on Epic's road (Week 9, FishyEOS)
//
// This file knows nothing about paddles, balls or scores. Your own scripts talk to it through
// two static hooks, so the HUD never dictates how you name or structure your gameplay code:
//
//   ConnectionHud.Panels.Add(() => "LEFT 1 : 0 RIGHT");   // a function that returns text to draw every frame
//                                                          // (return null or "" to draw nothing). Rich text is allowed.
//   ConnectionHud.Flash("YOU SERVE");                       // one line, shown for two seconds
//
// Bytes per second, FishNet 4.7.3: StatisticsManager > Network Traffic > Enable Mode = Development,
// Update Client and Update Server ticked. FishNet then raises OnNetworkTraffic once per TICK with
// the bytes of that tick; this HUD adds them up into one-second windows. The per-tick counters are
// internal to FishNet (they feed its Network Profiler window), so they are read by reflection here.
using System;
using System.Collections.Generic;
using System.Reflection;
using FishNet;
using FishNet.Editing.NetworkProfiler;
using FishNet.Managing;
using FishNet.Managing.Statistic;
using FishNet.Transporting;
using FishNet.Transporting.FishyEOSPlugin;   // FishyEOS (Week 9)
using FishNet.Plugins.FishyEOS.Util;         // EOS: the cached EOS interfaces
using Epic.OnlineServices.P2P;               // direct or relayed
using UnityEngine;

public class ConnectionHud : MonoBehaviour
{
    [SerializeField] private string address = "127.0.0.1";   // "localhost". Type the server's IP here.
    [SerializeField] private ushort port    = 7770;          // Tugboat's default port (UDP)

    /// Text panels drawn under the connection status, in the order they were added.
    /// Each function is called once per OnGUI; return null or "" to draw nothing this frame.
    /// A function that throws (for example because its object was destroyed) is removed.
    public static readonly List<Func<string>> Panels = new List<Func<string>>();

    private NetworkManager _nm;
    private LocalConnectionState _serverState = LocalConnectionState.Stopped;
    private LocalConnectionState _clientState = LocalConnectionState.Stopped;

    private NetworkTrafficStatistics _traffic;               // null when statistics are disabled in the Inspector
    private ulong _inBytes, _outBytes;                       // last full second, this process as a client
    private ulong _srvInBytes, _srvOutBytes;                 // last full second, this process as a server
    private ulong _winIn, _winOut, _winSrvIn, _winSrvOut;    // the second being counted
    private float _winStart;

    private static string _flash = "";
    private static float  _flashUntil;

    /// Show a one-line message for two seconds. Call it from anywhere (an RPC body, an OnChange handler).
    public static void Flash(string text) { _flash = text; _flashUntil = Time.time + 2f; }

    private void Start()
    {
        _nm = InstanceFinder.NetworkManager;       // finds the NetworkManager in the scene
        if (_nm == null)
        {
            Debug.LogError("[HUD] No NetworkManager in the scene. Add one first.");
            enabled = false;
            return;
        }
        _nm.ServerManager.OnServerConnectionState += OnServerState;
        _nm.ClientManager.OnClientConnectionState += OnClientState;

        // Bytes per second. Needs the StatisticsManager component on the NetworkManager
        // object with Network Traffic > Enable Mode = Development and Update Client / Update Server ticked.
        if (_nm.StatisticsManager != null && _nm.StatisticsManager.TryGetNetworkTrafficStatistics(out _traffic))
        {
            _traffic.OnNetworkTraffic += OnTraffic;
            _winStart = Time.time;
        }
    }

    private void OnDestroy()
    {
        if (_nm == null) return;
        _nm.ServerManager.OnServerConnectionState -= OnServerState;
        _nm.ClientManager.OnClientConnectionState -= OnClientState;
        if (_traffic != null) _traffic.OnNetworkTraffic -= OnTraffic;
    }

    private void OnServerState(ServerConnectionStateArgs args)
    {
        _serverState = args.ConnectionState;
        if (args.ConnectionState == LocalConnectionState.Started && IsEos())
        {
            _myId = _nm.TransportManager.GetTransport<FishyEOS>().LocalProductUserId;   // only now: the login is done
            WatchConnections();
        }
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            _myId = "";
            StopWatching();
        }
    }

    // HOST LEFT: the client was Started and stopped without anybody in THIS window clicking a stop button.
    // On a guest that means the host went away (Stop Host, closed the game, lost the internet).
    private bool _leavingOnPurpose;   // set by our own stop buttons, so they do not show HOST LEFT
    private bool _hostLeft;           // shown big until this window connects again
    private bool _wasConnected;       // Started at least once since the last Stopped (the order is Started, Stopping, Stopped)

    private void OnClientState(ClientConnectionStateArgs args)
    {
        _clientState = args.ConnectionState;

        if (args.ConnectionState == LocalConnectionState.Starting) _hostLeft = false;
        if (args.ConnectionState == LocalConnectionState.Started) _wasConnected = true;
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            if (_wasConnected && !_leavingOnPurpose)
            {
                _hostLeft = true;
                Debug.Log("[Client] HOST LEFT: the host stopped, the match is over.");
            }
            _leavingOnPurpose = false;
            _wasConnected = false;
        }
    }

    // Once per tick: the bytes of THAT tick, in and out, for the server side and the client side of this process.
    private void OnTraffic(uint tick, BidirectionalNetworkTraffic serverTraffic, BidirectionalNetworkTraffic clientTraffic)
    {
        _winSrvIn  += BytesOf(serverTraffic, inbound: true);
        _winSrvOut += BytesOf(serverTraffic, inbound: false);
        _winIn     += BytesOf(clientTraffic, inbound: true);
        _winOut    += BytesOf(clientTraffic, inbound: false);

        if (Time.time - _winStart >= 1f)             // roll the window: what the HUD shows is the last full second
        {
            _srvInBytes = _winSrvIn;  _srvOutBytes = _winSrvOut;  _inBytes = _winIn;  _outBytes = _winOut;
            _winSrvIn = _winSrvOut = _winIn = _winOut = 0;
            _winStart = Time.time;
        }
    }

    // FishNet keeps BidirectionalNetworkTraffic.InboundTraffic / OutboundTraffic (and their .Bytes) internal.
    private static FieldInfo _inField, _outField, _bytesField;
    private static ulong BytesOf(BidirectionalNetworkTraffic traffic, bool inbound)
    {
        if (traffic == null) return 0;
        if (_inField == null)
        {
            _inField  = typeof(BidirectionalNetworkTraffic).GetField("InboundTraffic",  BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            _outField = typeof(BidirectionalNetworkTraffic).GetField("OutboundTraffic", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        }
        object side = (inbound ? _inField : _outField)?.GetValue(traffic);
        if (side == null) return 0;
        if (_bytesField == null) _bytesField = side.GetType().GetField("Bytes", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
        return _bytesField == null ? 0 : (ulong)_bytesField.GetValue(side);
    }

    // Week 5: a host is the two calls in ONE process. Its client connects to its own server.
    private void StartHost()
    {
        _nm.ServerManager.StartConnection();                    // 1. become the server
        _nm.ClientManager.StartConnection("127.0.0.1", port);   // 2. connect a client to it, same process
    }

    // Client first, then the server.
    private void StopHost()
    {
        _leavingOnPurpose = true;
        _nm.ClientManager.StopConnection();
        _nm.ServerManager.StopConnection(true);
        _relayCode = "";                          // the room dies with its host, so does the code
        _myId = "";                               // and so does the host's P2P address
    }

    // ---------- Week 9, Homework 5 (Notes 5.2 and 6): the same star on FishyEOS ----------
    private string _myId = "";        // the host shows it: its Product User ID, 32 characters
    private string _hostId = "";      // the guest pastes it
    private bool _forceRelay;         // HUD toggle "Force relay": ForceRelays instead of the default AllowRelays
    private ulong _peerNotify;        // handle of the [P2P] notification, so a second Host P2P does not log twice

    private bool IsEos() => _nm.TransportManager.Transport is FishyEOS;

    private void HostP2P()
    {
        ApplyRelayControl();                          // before anybody connects
        _nm.ServerManager.StartConnection();          // logs in with the Device ID, then listens on the socket
        _nm.ClientManager.StartConnection();          // the host's own client. No address
    }

    private void JoinP2P()
    {
        ApplyRelayControl();
        FishyEOS eos = _nm.TransportManager.GetTransport<FishyEOS>();
        eos.RemoteProductUserId = _hostId.Trim();     // BEFORE StartConnection
        _nm.ClientManager.StartConnection();
    }

    // Notes 6: the two SetRelayControl lines. Toggle off sets the default back, so off really means AllowRelays.
    private void ApplyRelayControl()
    {
        P2PInterface p2p = EOS.GetCachedP2PInterface();
        if (p2p == null) { Debug.LogWarning("[P2P] EOS is not ready yet, relay control not set."); return; }
        var relay = new SetRelayControlOptions { RelayControl = _forceRelay ? RelayControl.ForceRelays : RelayControl.AllowRelays };
        p2p.SetRelayControl(ref relay);
        Debug.Log($"[P2P] Relay control: {relay.RelayControl}");
    }

    // Notes 6: EOS tells us once per connection whether the road is direct or relayed. Ask after Started.
    private void WatchConnections()
    {
        StopWatching();
        P2PInterface p2p = EOS.GetCachedP2PInterface();
        var options = new AddNotifyPeerConnectionEstablishedOptions { LocalUserId = EOS.LocalProductUserId };
        _peerNotify = p2p.AddNotifyPeerConnectionEstablished(ref options, null, OnPeer);
    }

    private void StopWatching()
    {
        if (_peerNotify == 0) return;
        EOS.GetCachedP2PInterface()?.RemoveNotifyPeerConnectionEstablished(_peerNotify);
        _peerNotify = 0;
    }

    private void OnPeer(ref OnPeerConnectionEstablishedInfo info)
    {
        Debug.Log($"[P2P] {info.RemoteUserId}: {info.NetworkType}");      // DirectConnection or RelayedConnection
    }

    // ---------- Week 6, Step 6 (Notes 6.2): host and join through Unity Relay ----------
    private string _joinCode = "";    // what the guest types
    private string _relayCode = "";   // the code the host got; shown big while the server runs
    private bool _relayBusy;          // a Relay call is running: no buttons, so two clicks cannot book two rooms

    private async void HostViaRelay()
    {
        _relayBusy = true;
        try { _relayCode = await RelayLink.StartHostAsync(_nm); }
        catch (Exception e) { Debug.LogError($"[Relay] Host failed: {e.Message}"); }
        finally { _relayBusy = false; }
    }

    private async void JoinViaRelay()
    {
        _relayBusy = true;
        try { await RelayLink.StartGuestAsync(_nm, _joinCode); }
        catch (Exception e) { Debug.LogError($"[Relay] Join failed: {e.Message}"); }
        finally { _relayBusy = false; }
    }

    private void OnGUI()
    {
        if (_nm == null) return;

        // read once per OnGUI call, so a click that changes the state cannot change the layout halfway
        bool bothStopped = _serverState == LocalConnectionState.Stopped && _clientState == LocalConnectionState.Stopped;
        bool bothStarted = _serverState == LocalConnectionState.Started && _clientState == LocalConnectionState.Started;

        // the box grows with its content: on a host the server lines and the client lines are all here at once
        GUILayout.BeginArea(new Rect(10, 10, 300, Screen.height - 20));
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("<b>PONG — Week 9: P2P (FishyEOS)</b>", Rich());

        // --- the host went away while we were its guest ---
        if (_hostLeft && _clientState == LocalConnectionState.Stopped)
        {
            GUILayout.Label("<b>HOST LEFT</b>", Big());
            GUILayout.Label("The host stopped, the match is over. Join again with a new id.", Wrap());
            GUILayout.Space(6);
        }

        // --- Week 9: the host's Product User ID, while the server runs on FishyEOS ---
        if (_myId != "" && _serverState == LocalConnectionState.Started)
        {
            GUILayout.Label("<b>MY ID:</b>", Rich());
            GUILayout.Label($"<b>{_myId}</b>", Wrap());             // 32 characters on their own line, never cut
            if (GUILayout.Button("Copy")) GUIUtility.systemCopyBuffer = _myId;
            GUILayout.Space(6);
        }

        // --- Week 9: host or join on Epic's road, only when nothing is running ---
        if (bothStopped && !_relayBusy && IsEos())
        {
            _forceRelay = GUILayout.Toggle(_forceRelay, " Force relay");
            if (GUILayout.Button("Host P2P")) HostP2P();
            _hostId = GUILayout.TextField(_hostId, 64);
            if (GUILayout.Button("Join P2P")) JoinP2P();
            GUILayout.Space(6);
        }

        // --- the join code, big, while this process hosts a Relay room ---
        if (_relayCode != "" && _serverState == LocalConnectionState.Started)
            GUILayout.Label($"<b>JOIN CODE: {_relayCode}</b>", Big());

        // --- Relay: host a room or join one with a code ---
        if (bothStopped && !_relayBusy)
        {
            if (GUILayout.Button("Host via Relay")) HostViaRelay();
            GUILayout.BeginHorizontal();
            _joinCode = GUILayout.TextField(_joinCode, 6, GUILayout.Width(110));
            if (GUILayout.Button("Join via Relay")) JoinViaRelay();
            GUILayout.EndHorizontal();
            GUILayout.Space(6);
        }
        if (_relayBusy) GUILayout.Label("Relay: asking Unity's servers…");

        // --- server, and the host buttons next to it ---
        GUILayout.BeginHorizontal();
        if (_serverState == LocalConnectionState.Stopped)
        {
            if (GUILayout.Button("Start Server")) _nm.ServerManager.StartConnection();
        }
        else if (GUILayout.Button($"Stop Server  [{_serverState}]"))
        {
            _leavingOnPurpose = true;                 // on a host this also ends our own client
            _nm.ServerManager.StopConnection(true);
        }
        if (bothStopped && !_relayBusy && GUILayout.Button("Start Host")) StartHost();
        if (bothStarted && GUILayout.Button("Stop Host")) StopHost();
        GUILayout.EndHorizontal();

        // --- client ---
        GUILayout.BeginHorizontal();
        GUILayout.Label("Server address", GUILayout.Width(100));
        address = GUILayout.TextField(address);
        GUILayout.EndHorizontal();

        if (_clientState == LocalConnectionState.Stopped)
        {
            if (GUILayout.Button("Start Client")) _nm.ClientManager.StartConnection(address, port);
        }
        else if (GUILayout.Button($"Stop Client  [{_clientState}]"))
        {
            _leavingOnPurpose = true;
            _nm.ClientManager.StopConnection();
        }

        // --- status ---
        GUILayout.Space(6);
        string stats = _traffic == null ? "  (statistics disabled: StatisticsManager ▸ Network Traffic ▸ Enable Mode)" : "";
        if (_serverState == LocalConnectionState.Started)
        {
            GUILayout.Label($"Server: {_nm.ServerManager.Clients.Count} client(s) {(IsEos() ? "on FishyEOS" : _relayCode != "" ? "through the Relay" : $"on UDP {port}")}");
            GUILayout.Label($"Server traffic: in {_srvInBytes} B/s, out {_srvOutBytes} B/s{stats}");
        }
        if (_clientState == LocalConnectionState.Started)
        {
            GUILayout.Label($"Client: my id = {_nm.ClientManager.Connection.ClientId}");
            GUILayout.Label($"RTT (ping): {_nm.TimeManager.RoundTripTime} ms");
            GUILayout.Label($"Client traffic: in {_inBytes} B/s, out {_outBytes} B/s{stats}");
        }
        GUILayout.Label($"Tick {_nm.TimeManager.Tick}  @ {_nm.TimeManager.TickRate} ticks/s");

        // --- your panels: score, serve, feed, whatever your scripts registered ---
        for (int i = 0; i < Panels.Count; i++)
        {
            string text;
            try { text = Panels[i]?.Invoke(); }
            catch (Exception) { Panels.RemoveAt(i); i--; continue; }     // the object behind it is gone: drop the panel
            if (string.IsNullOrEmpty(text)) continue;
            GUILayout.Space(6);
            GUILayout.Label(text, Rich());
        }

        if (Time.time < _flashUntil)
        {
            GUILayout.Space(6);
            GUILayout.Label($"<b><color=#ffcc55>{_flash}</color></b>", Rich());
        }
        GUILayout.EndVertical();
        GUILayout.EndArea();
    }

    private static GUIStyle Rich()
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { richText = true };
        return s;
    }

    private static GUIStyle Wrap()
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true, fontSize = 12 };
        return s;
    }

    private static GUIStyle Big()
    {
        GUIStyle s = new GUIStyle(GUI.skin.label) { richText = true, fontSize = 26 };
        s.normal.textColor = new Color(1f, 0.8f, 0.33f);
        return s;
    }
}
