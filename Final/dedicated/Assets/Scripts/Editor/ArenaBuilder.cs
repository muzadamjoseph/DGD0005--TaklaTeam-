// Builds the Arena scene and the two prefabs from the single player Gato art, so the scene can be
// rebuilt the same way every time (menu: Gato > Build Arena Scene). Also makes the Windows build.
// Command line:  Unity -batchmode -quit -projectPath . -executeMethod ArenaBuilder.BuildAll -buildPath D:/GatoBuild
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Object;
using FishNet.Transporting.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ArenaBuilder
{
    private const string Gato = "Assets/The Journey of Gato/";
    private const string Out = "Assets/Game/";
    private const string ScenePath = Out + "Arena.unity";

    [MenuItem("Gato/Build Arena Scene")]
    public static void BuildScene()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Game")) AssetDatabase.CreateFolder("Assets", "Game");
        if (!AssetDatabase.IsValidFolder(Out + "Prefabs")) AssetDatabase.CreateFolder("Assets/Game", "Prefabs");

        GameObject shurikenFx = MakeShurikenPrefab();
        GameObject cat = MakeCatPrefab(shurikenFx);
        RefreshSpawnablePrefabs();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        int ground = LayerMask.NameToLayer("Ground");

        // camera: the whole arena is on one screen, so both players always see the same picture
        GameObject camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        Camera cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 6.5f;                   // ArenaCamera zooms out more if the window is narrow
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.07f);
        camGo.transform.position = new Vector3(0f, 0f, -10f);
        camGo.AddComponent<AudioListener>();
        // the top bar and the key bar at the bottom are for the HUD, not the arena
        cam.rect = new Rect(0f, ConnectionHud.BottomBarHeight, 1f, 1f - ConnectionHud.BarHeight - ConnectionHud.BottomBarHeight);
        camGo.AddComponent<ArenaCamera>();

        // a second camera that only paints the two bars dark (nothing else clears those parts of the screen)
        GameObject barGo = new GameObject("Bar Camera");
        Camera bar = barGo.AddComponent<Camera>();
        bar.depth = cam.depth - 1;
        bar.cullingMask = 0;
        bar.clearFlags = CameraClearFlags.SolidColor;
        ColorUtility.TryParseHtmlString("#17151B", out Color barColor);
        bar.backgroundColor = barColor;

        // background
        Sprite bg = FirstSprite(Gato + "Sprites/city/underground/underground_bg.png");
        GameObject bgGo = SpriteObject("Background", bg, Vector2.zero, -20);
        FitTo(bgGo, bg, 26.4f, 13.6f);
        ColorUtility.TryParseHtmlString("#BEB8B2", out Color bgTint);
        bgGo.GetComponent<SpriteRenderer>().color = bgTint;

        // floor: a row of Gato's stone blocks, one collider for all of them
        Sprite block = FirstSprite(Gato + "Sprites/platform/platform.png");
        GameObject floor = new GameObject("Floor") { layer = ground };
        float bw = 1.6f;
        for (float x = -12.6f + bw / 2f; x < 12.7f; x += bw * 0.56f)   // the stone fills only 57% of its picture, so step by that and they touch
        {
            GameObject b = SpriteObject("Block", block, new Vector2(x, -5.9f), 0);
            FitTo(b, block, bw + 0.02f, -1f);
            b.transform.SetParent(floor.transform, true);
        }
        // the stone starts 301 px below the top of its 1024 px picture (the rest is see-through)
        float stoneTop = TopOf(floor) - (TopOf(floor) - BottomOf(floor)) * 301f / 1024f;
        BoxCollider2D floorCol = floor.AddComponent<BoxCollider2D>();
        floorCol.size = new Vector2(25.4f, stoneTop - BottomOf(floor));
        floorCol.offset = new Vector2(0f, (stoneTop + BottomOf(floor)) / 2f);
        float floorTop = stoneTop;

        // floating platforms (the hover platform sprite from the city level)
        Sprite fly = FirstSprite(Gato + "Sprites/platform/platformfly.png");
        // x and "floor" number: every floor is 1.8 m higher than the one below. A jump is about 2.5 m high,
        // so each platform can be reached from the floor or from a platform one step lower.
        const float Step = 1.8f;
        Vector2[] plats =
        {
            new Vector2(-9.6f, 1), new Vector2(9.6f, 1),
            new Vector2(-4.6f, 2), new Vector2(4.6f, 2),
            new Vector2(-9.6f, 3), new Vector2(0f, 3), new Vector2(9.6f, 3),
            new Vector2(-4.6f, 4), new Vector2(4.6f, 4),
            new Vector2(0f, 5),
        };
        GameObject platRoot = new GameObject("Platforms");
        List<Vector2> platTops = new List<Vector2>();
        foreach (Vector2 p in plats)
        {
            float top = floorTop + p.y * Step;
            GameObject g = SpriteObject("Platform", fly, new Vector2(p.x, top), 0);
            FitTo(g, fly, 3.4f, -1f);
            g.layer = ground;
            BoxCollider2D c = g.AddComponent<BoxCollider2D>();
            // only the metal top of the picture is solid (its sides slope in, the glow below is air)
            Vector2 size = fly.bounds.size;
            c.size = new Vector2(size.x * 0.88f, size.y * 0.3f);
            c.offset = new Vector2(fly.bounds.center.x, fly.bounds.max.y - size.y * 0.03f - c.size.y / 2f);
            // one-way: from below you jump through it (no head bump), from above you stand on it
            c.usedByEffector = true;
            PlatformEffector2D eff = g.AddComponent<PlatformEffector2D>();
            eff.useOneWay = true;
            eff.surfaceArc = 160f;
            eff.useSideFriction = false;
            eff.useSideBounce = false;
            // move it so that the top of the collider is exactly at "top"
            float localTop = c.offset.y + c.size.y / 2f;
            g.transform.position = new Vector3(p.x, top - localTop * g.transform.localScale.y, 0f);
            g.transform.SetParent(platRoot.transform, true);
            platTops.Add(new Vector2(p.x, top));
        }

        // walls and ceiling: not "Ground", so you cannot jump off them
        GameObject walls = new GameObject("Walls");
        AddWall(walls, new Vector2(-13.1f, 0f), new Vector2(1f, 16f));
        AddWall(walls, new Vector2(13.1f, 0f), new Vector2(1f, 16f));
        AddWall(walls, new Vector2(0f, 7.1f), new Vector2(27f, 1f));

        // spawn points and fish spots
        float onFloor = floorTop + 0.55f;
        Transform[] spawns = Points("SpawnPoints", new Vector2(-8f, onFloor), new Vector2(8f, onFloor), new Vector2(0f, onFloor));
        List<Vector2> fishAt = new List<Vector2>
        {
            new Vector2(-10.5f, onFloor + 0.2f), new Vector2(-4f, onFloor + 0.2f), new Vector2(4f, onFloor + 0.2f), new Vector2(10.5f, onFloor + 0.2f),
        };
        foreach (Vector2 t in platTops) fishAt.Add(t + new Vector2(0f, 0.75f));
        Transform[] spots = Points("FishSpots", fishAt.ToArray());

        Sprite fishSprite = FirstSprite(Gato + "Sprites/keys/holo1.png");
        GameObject fish = SpriteObject("Fish", fishSprite, Vector2.zero, 15);
        FitTo(fish, fishSprite, 0.95f, -1f);
        fish.SetActive(false);   // Match shows it once the server has put a fish somewhere

        // the network manager with UTP (direct IP, and Relay in the listen version)
        GameObject nmGo = new GameObject("NetworkManager");
        NetworkManager nm = nmGo.AddComponent<NetworkManager>();
        UnityTransport utp = nmGo.AddComponent<UnityTransport>();
        TransportManager tm = Need<TransportManager>(nmGo);
        tm.Transport = utp;
        utp.SetConnectionData("127.0.0.1", NetMode.DefaultPort, "0.0.0.0");
        utp.DisconnectTimeoutMS = 5000;   // a guest notices in 5 s (not 30) that the server is gone
        utp.HeartbeatTimeoutMS = 500;
        utp.ConnectTimeoutMS = 1000;      // a wrong IP gives up after 10 s (not 60) and says so
        utp.MaxConnectAttempts = 10;
        var sm = Need<FishNet.Managing.Server.ServerManager>(nmGo);
        SetField(sm, "_startOnHeadless", false);   // ServerBootstrap starts it (and only in the dedicated version)
        SetField(nm, "_spawnablePrefabs", AssetDatabase.LoadAssetAtPath<FishNet.Managing.Object.PrefabObjects>("Assets/DefaultPrefabObjects.asset"));
        nmGo.AddComponent<ServerBootstrap>();
        ConnectionHud hud = nmGo.AddComponent<ConnectionHud>();
        if (AssetImporter.GetAtPath(Out + "UI/logo.png") is TextureImporter ti)
        {
            // pixel art: no smoothing, no compression, no power-of-two stretching
            ti.textureType = TextureImporterType.GUI;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.SaveAndReimport();
        }
        Texture2D logo = AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "UI/logo.png");
        if (logo != null) SetField(hud, "logo", logo);

        // fonts and frames of all the screens (the art and the list of fonts come from our design doc)
        UiSkin skin = nmGo.AddComponent<UiSkin>();
        const string Fonts = "Assets/TextMesh Pro/Examples & Extras/Fonts/";
        skin.anton = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Anton.ttf");
        skin.bangers = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Bangers.ttf");
        skin.digits = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Electronic Highway Sign.TTF");
        skin.oswald = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Oswald-Bold.ttf");
        skin.roboto = AssetDatabase.LoadAssetAtPath<Font>(Fonts + "Roboto-Bold.ttf");
        skin.panel = PixelArt("panel");
        skin.button = PixelArt("button");
        skin.keycap = PixelArt("keycap");
        skin.hitburst = PixelArt("hitburst");
        skin.winBanner = PixelArt("winbanner");
        skin.cooldown = PixelArt("cooldown");
        EditorUtility.SetDirty(skin);

        // the match (a scene NetworkObject, so it exists on the server and on every client)
        GameObject matchGo = new GameObject("Match");
        matchGo.AddComponent<NetworkObject>();
        Match match = matchGo.AddComponent<Match>();
        AudioSource sfx = matchGo.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        SetField(match, "catPrefab", cat.GetComponent<NetworkObject>());
        SetField(match, "fishView", fish.transform);
        SetField(match, "spawnPoints", spawns);
        SetField(match, "fishSpots", spots);
        SetField(match, "arena", new Rect(-12.8f, -7f, 25.6f, 14.5f));
        SetField(match, "sfx", sfx);
        SetField(match, "pickupSound", Clip("Game/Audio/pickup", Gato + "Sounds&Musics/item_collected.mp3"));
        SetField(match, "hitSound", Clip("Game/Audio/hit", Gato + "Sounds&Musics/door_entry_sound.mp3"));
        SetField(match, "refusedSound", Clip("Game/Audio/refused", Gato + "Sounds&Musics/glitch_effect.mp3"));
        SetField(match, "winSound", Clip("Game/Audio/win", Gato + "Sounds&Musics/item_collected.mp3"));
        SetField(match, "roundSound", Clip("Game/Audio/round", Gato + "Sounds&Musics/door_entry_sound.mp3"));

        GameObject music = new GameObject("Music");
        AudioSource m = music.AddComponent<AudioSource>();
        m.clip = Clip("Game/Audio/music", Gato + "Sounds&Musics/BLADE-Song.mp3");
        m.loop = true;
        m.volume = 0.12f;
        m.playOnAwake = true;
        music.AddComponent<GameMusic>();

        EditorSceneManager.SaveScene(scene, ScenePath);
        GiveSceneIds(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        PlayerSettings.productName = "Gato Fish Grab";
        PlayerSettings.companyName = "TaklaTeam";
        PlayerSettings.runInBackground = true;           // the game must not pause when the other window has focus
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        AssetDatabase.SaveAssets();
        Debug.Log("[ArenaBuilder] Arena scene built: " + ScenePath);
    }

    /// -executeMethod ArenaBuilder.BuildAll -buildPath D:/GatoBuild
    public static void BuildAll()
    {
        BuildScene();
        BuildPlayer();
    }

    public static void BuildPlayer()
    {
        string path = ArgAfter("-buildPath") ?? "Builds/Windows";
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = path + "/GatoFishGrab.exe",
            target = BuildTarget.StandaloneWindows64,
            options = ArgAfter("-dev") != null ? BuildOptions.Development : BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[ArenaBuilder] Build {report.summary.result}: {options.locationPathName}");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // ---------------- prefabs ----------------

    private static GameObject MakeCatPrefab(GameObject shurikenFx)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(Gato + "Prefabs/TheCat.prefab");
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "NetCat";
        go.transform.position = Vector3.zero;

        var old = go.GetComponent("PlayerController") as MonoBehaviour;
        SerializedObject oldSo = new SerializedObject(old);
        AudioClip jump = (AudioClip)oldSo.FindProperty("jumpSound").objectReferenceValue;
        AudioClip step = (AudioClip)oldSo.FindProperty("footstepSound").objectReferenceValue;
        AudioClip thr = (AudioClip)oldSo.FindProperty("throwSound").objectReferenceValue;
        UnityEngine.Object.DestroyImmediate(old);

        // no friction: with friction a cat running into a wall or a platform side hangs there in the air
        if (!AssetDatabase.IsValidFolder(Out + "Physics")) AssetDatabase.CreateFolder("Assets/Game", "Physics");
        PhysicsMaterial2D slip = new PhysicsMaterial2D("NoFriction") { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(slip, Out + "Physics/NoFriction.physicsMaterial2D");
        CapsuleCollider2D body = go.GetComponent<CapsuleCollider2D>();
        body.sharedMaterial = slip;
        // the old circle ended 0.17 m above the paws, so the cat sank into the floor:
        // move it down so the paws touch the ground (the head bumps a little lower too)
        body.offset = new Vector2(body.offset.x, -0.5f + body.size.y / 2f);

        // a material that can turn the cat white when it is hit
        if (!AssetDatabase.IsValidFolder(Out + "Materials")) AssetDatabase.CreateFolder("Assets/Game", "Materials");
        Material flash = new Material(Shader.Find("Gato/SpriteFlash")) { name = "CatFlash" };
        AssetDatabase.CreateAsset(flash, Out + "Materials/CatFlash.mat");
        go.GetComponent<SpriteRenderer>().sharedMaterial = flash;

        Rigidbody2D rb = go.GetComponent<Rigidbody2D>();
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        go.AddComponent<NetworkObject>();
        CatPlayer cp = go.AddComponent<CatPlayer>();
        SetField(cp, "groundCheck", go.transform.Find("GroundCheck"));
        SetField(cp, "firePoint", go.transform.Find("FirePoint"));
        SetField(cp, "shurikenFx", shurikenFx);
        // our own sounds when they are there, the single player ones otherwise
        SetField(cp, "jumpSound", Clip("Game/Audio/jump", AssetDatabase.GetAssetPath(jump)));
        SetField(cp, "footstepSound", Clip("Game/Audio/step", AssetDatabase.GetAssetPath(step)));
        SetField(cp, "throwSound", Clip("Game/Audio/throw", AssetDatabase.GetAssetPath(thr)));
        SetField(cp, "readySound", Clip("Game/Audio/ready", ""));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Out + "Prefabs/NetCat.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject MakeShurikenPrefab()
    {
        Sprite s = FirstSprite(Gato + "Sprites/weapons/shuriken.png");
        GameObject go = SpriteObject("ShurikenFx", s, Vector2.zero, 25);
        FitTo(go, s, 0.55f, -1f);
        go.AddComponent<ShurikenFx>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, Out + "Prefabs/ShurikenFx.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    /// FishNet keeps a list of prefabs it may spawn (DefaultPrefabObjects). Regenerate it so NetCat is in.
    private static void RefreshSpawnablePrefabs()
    {
        Type gen = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("FishNet.Editing.PrefabCollectionGenerator.Generator", false)).FirstOrDefault(t => t != null);
        MethodInfo full = gen?.GetMethod("GenerateFull", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (full == null) { Debug.LogWarning("[ArenaBuilder] FishNet prefab generator not found."); return; }
        full.Invoke(null, new object[] { null, true, true });
    }

    /// Scene NetworkObjects need a SceneId. FishNet makes them on save in the editor; in batch mode we ask directly.
    private static void GiveSceneIds(Scene scene)
    {
        MethodInfo m = typeof(NetworkObject).GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
            .FirstOrDefault(x => x.Name == "CreateSceneId" && x.GetParameters().Length == 3);
        if (m == null) { Debug.LogWarning("[ArenaBuilder] CreateSceneId not found."); return; }
        object[] args = { scene, true, 0 };
        m.Invoke(null, args);

        // FishNet picks random ids, so two builds of the same scene would not match and the client never gets
        // the match object. Use a hash of each object's place in the scene instead: same scene = same ids, every build.
        foreach (NetworkObject nob in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NetworkObject>(true)))
        {
            string path = nob.name;
            for (Transform t = nob.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
            ulong id = 14695981039346656037UL;   // FNV-1a
            foreach (char ch in path) { id ^= ch; id *= 1099511628211UL; }
            nob.SetSceneId(id == 0 || id == ulong.MaxValue ? 1 : id);
            EditorUtility.SetDirty(nob);
            Debug.Log($"[ArenaBuilder] SceneId {path} = {id}");
        }
        Debug.Log($"[ArenaBuilder] SceneIds set, changed {args[2]}");
    }

    // ---------------- small helpers ----------------

    private static Sprite FirstSprite(string path)
    {
        Sprite s = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().OrderByDescending(x => x.rect.width * x.rect.height).FirstOrDefault();
        if (s == null) throw new Exception("No sprite in " + path);
        return s;
    }

    private static GameObject SpriteObject(string name, Sprite s, Vector2 pos, int order)
    {
        GameObject go = new GameObject(name);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = s;
        r.sortingOrder = order;
        go.transform.position = pos;
        return go;
    }

    /// Scale to a width (and a height, or keep the aspect when height < 0).
    private static void FitTo(GameObject go, Sprite s, float width, float height)
    {
        Vector2 size = s.bounds.size;
        float sx = width / size.x;
        float sy = height > 0 ? height / size.y : sx;
        if (height > 0) sx = sy = Mathf.Max(sx, sy);  // cover, keep aspect
        go.transform.localScale = new Vector3(sx, sy, 1f);
    }

    private static float TopOf(GameObject root) => root.GetComponentsInChildren<SpriteRenderer>().Max(r => r.bounds.max.y);
    private static float BottomOf(GameObject root) => root.GetComponentsInChildren<SpriteRenderer>().Min(r => r.bounds.min.y);

    private static void AddWall(GameObject parent, Vector2 pos, Vector2 size)
    {
        GameObject w = new GameObject("Wall");
        w.transform.position = pos;
        w.AddComponent<BoxCollider2D>().size = size;
        w.transform.SetParent(parent.transform, true);
    }

    private static Transform[] Points(string rootName, params Vector2[] ps)
    {
        GameObject root = new GameObject(rootName);
        Transform[] t = new Transform[ps.Length];
        for (int i = 0; i < ps.Length; i++)
        {
            GameObject p = new GameObject($"{rootName}_{i}");
            p.transform.position = ps[i];
            p.transform.SetParent(root.transform, true);
            t[i] = p.transform;
        }
        return t;
    }

    /// Our own sound if we made one (Assets/Game/Audio/name.wav or .mp3), otherwise a Gato sound.
    /// A pixel art picture for the HUD: no smoothing, no compression, keep its exact size.
    private static Texture2D PixelArt(string name)
    {
        string path = Out + "UI/" + name + ".png";
        if (AssetImporter.GetAtPath(path) is TextureImporter ti)
        {
            ti.textureType = TextureImporterType.GUI;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaIsTransparency = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static AudioClip Clip(string ours, string fallback)
    {
        foreach (string ext in new[] { ".wav", ".mp3", ".ogg" })
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/" + ours + ext);
            if (c != null) return c;
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(fallback);
    }

    private static T Need<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : go.AddComponent<T>();
    }

    private static void SetField(UnityEngine.Object target, string field, object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new Exception($"{target.GetType().Name} has no field {field}");
        if (value is bool b) p.boolValue = b;
        else if (value is Rect rect) p.rectValue = rect;
        else if (value is Transform[] arr)
        {
            p.arraySize = arr.Length;
            for (int i = 0; i < arr.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
        }
        else p.objectReferenceValue = (UnityEngine.Object)value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static string ArgAfter(string name)
    {
        string[] a = Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++)
            if (a[i] == name) return i + 1 < a.Length ? a[i + 1] : "";
        return null;
    }
}
