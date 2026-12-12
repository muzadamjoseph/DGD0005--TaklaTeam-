// Gato: Fish Grab - starts the server by itself when this program is the dedicated server.
// (Same script as in our Pong project, only the start call changed so it listens on 0.0.0.0.)
// Put it on the NetworkManager object. It decides it IS a server if any of these is true:
//   1. the build was made with the Dedicated Server target      (UNITY_SERVER define)
//   2. the game was launched with -batchmode                    (headless normal build)
//   3. the game was launched with the -server argument
//   4. (editor only) this Multiplayer Play Mode instance has the tag "Server"
// Optional argument: -port 7777   (default 7770)
//
// Untick ServerManager > "Start On Headless" so this script is the only thing starting the server.
//
// The Multiplayer Play Mode check is done through reflection so that this file compiles whether
// or not the com.unity.multiplayer.playmode package is installed. With the package, a Play Mode
// instance tagged "Server" starts the server; without it, the check simply returns false.
using System;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using FishNet.Managing;
using UnityEngine;

[RequireComponent(typeof(NetworkManager))]
public class ServerBootstrap : MonoBehaviour
{
    [SerializeField] private int headlessTargetFrameRate = 60;   // don't let a headless server spin at 1000 fps

    private void Start()
    {
        if (NetMode.Listen) return;                // listen version: there is no server program, the host is the server
        NetworkManager nm = GetComponent<NetworkManager>();
        string reason = WhyAmIAServer();
        if (reason == null) return;                 // a normal client instance: do nothing, the HUD takes over

        ushort port = ReadPortArg(nm.TransportManager.Transport.GetPort());
        nm.TransportManager.Transport.SetPort(port);

        // through FishNet: its ServerManager sets the frame rate again when the server starts
        if (Application.isBatchMode) nm.ServerManager.SetFrameRate((ushort)headlessTargetFrameRate);

        // a server has nobody listening: no music, no sound effects
        AudioListener.pause = true;

        if (!nm.ServerManager.Started) ConnectionHud.StartServer(nm, port);
        UnityEngine.Debug.Log($"[Server] Auto-started ({reason}) on UDP port {port}.");

        // StartServer.bat runs us inside a black window. Closing that window kills the window only,
        // a windowless server would keep running in the background. So: when the window's program is gone, quit too.
        _parent = ParentProcessId();
        // only when StartServer.bat (a cmd window) started us: closing that window then stops the server too.
        // Started any other way (a terminal, a shortcut) the server runs until it is stopped by hand.
        if (_parent > 0 && Application.isBatchMode && ParentIsCmd()) InvokeRepeating(nameof(QuitIfParentGone), 2f, 1f);
    }

    private int _parent;

    private bool ParentIsCmd()
    {
        try { return Process.GetProcessById(_parent).ProcessName.Equals("cmd", StringComparison.OrdinalIgnoreCase); }
        catch (Exception) { return false; }
    }

    private void QuitIfParentGone()
    {
        bool gone;
        try { gone = Process.GetProcessById(_parent).HasExited; }
        catch (Exception) { gone = true; }          // no process with that id any more
        if (!gone) return;
        UnityEngine.Debug.Log("[Server] The server window was closed, stopping.");
        Application.Quit();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct BasicInfo { public IntPtr ExitStatus, Peb, Affinity, Priority, Pid, ParentPid; }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryInformationProcess(IntPtr process, int infoClass, ref BasicInfo info, int size, out int returned);

    private static int ParentProcessId()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        try
        {
            BasicInfo info = new BasicInfo();
            if (NtQueryInformationProcess(Process.GetCurrentProcess().Handle, 0, ref info, Marshal.SizeOf(info), out _) == 0)
                return info.ParentPid.ToInt32();
        }
        catch (Exception) { }
#endif
        return 0;
    }

    private static string WhyAmIAServer()
    {
#if UNITY_SERVER
        return "Dedicated Server build";
#else
        string[] args = Environment.GetCommandLineArgs();
        if (Application.isBatchMode)                          return "-batchmode";
        if (args.Contains("-server"))                          return "-server argument";
#if UNITY_EDITOR
        if (HasPlayModeTag("Server"))                          return "Multiplayer Play Mode tag 'Server'";
#endif
        return null;
#endif
    }

    /// Editor only. True if this Multiplayer Play Mode instance carries the tag. Uses reflection so the
    /// script compiles without the package: Unity.Multiplayer.PlayMode.CurrentPlayer.ReadOnlyTags().
    private static bool HasPlayModeTag(string tag)
    {
        try
        {
            Type currentPlayer = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("Unity.Multiplayer.PlayMode.CurrentPlayer", throwOnError: false))
                .FirstOrDefault(t => t != null);
            if (currentPlayer == null) return false;                          // package not installed

            MethodInfo readOnlyTags = currentPlayer.GetMethod("ReadOnlyTags", BindingFlags.Public | BindingFlags.Static);
            if (readOnlyTags == null) return false;

            object tags = readOnlyTags.Invoke(null, null);
            if (tags is System.Collections.IEnumerable list)
                foreach (object t in list) if (t as string == tag) return true;
        }
        catch (Exception) { /* any API change: behave as "no tag" */ }
        return false;
    }

    private static ushort ReadPortArg(ushort fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-port" && ushort.TryParse(args[i + 1], out ushort p)) return p;
        return fallback;
    }
}
