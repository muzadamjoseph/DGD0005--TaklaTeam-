// The match: everything important in Gato: Fish Grab is decided here, ON THE SERVER.
//   - who gets a cat (max 3) and where it starts
//   - where the fish appears, and who touched it first
//   - where every shuriken flies, and who it hits
//   - the score (Fish on every cat) and the winner (first to TargetFish)
// Clients only show what the server wrote into the SyncVars / SyncList below. Because those are
// synced state (not one-time messages), a player who joins in the middle sees the right score,
// the fish at the right place and the cats where they are.
using System.Collections;
using System.Collections.Generic;
using System.Text;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public class Match : NetworkBehaviour
{
    public static Match Instance;

    public const float PickupRadius = 0.9f;
    public const float HitRadius = 0.75f;        // a bit generous: the thrower sees the target a little in the past
    public const float ShurikenSpeed = 13f;
    public const float ShurikenRange = 11f;
    public const int TargetFish = 5;
    public const string Grabbed = "grabbed a fish";
    public const float NextRoundDelay = 5f;

    public readonly SyncVar<Vector2> FishPos = new SyncVar<Vector2>();
    public readonly SyncVar<bool> FishOn = new SyncVar<bool>(false);
    public readonly SyncVar<string> Winner = new SyncVar<string>("");
    public readonly SyncVar<int> Round = new SyncVar<int>(1);
    public readonly SyncList<string> Feed = new SyncList<string>();

    public bool Frozen => !string.IsNullOrEmpty(Winner.Value);

    [SerializeField] private NetworkObject catPrefab;
    [SerializeField] private Transform fishView;
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField] private Transform[] fishSpots;
    [SerializeField] private Rect arena = new Rect(-9.5f, -6f, 19f, 13f);

    [Header("Sound")]
    [SerializeField] private AudioSource sfx;
    [SerializeField] private AudioClip pickupSound, hitSound, refusedSound, winSound, roundSound;

    private class FlyingShuriken { public CatPlayer Thrower; public Vector2 Pos; public float Dir; public float Left; }
    private readonly List<FlyingShuriken> _flying = new List<FlyingShuriken>();
    private int _lastSpot = -1;
    private Vector3 _fishBase;

    private float _wonAt;   // this computer's clock when the winner was shown, for the "next round in" count

    private void Awake()
    {
        Instance = this;
        Winner.OnChange += (prev, next, asServer) => { if (!string.IsNullOrEmpty(next)) _wonAt = Time.time; };
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    public bool InsideArena(Vector2 p) => arena.Contains(p);

    // ---------------- joining ----------------

    public override void OnStartServer()
    {
        SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
        Feed.Clear();
        Announce("Arena live. Waiting for cats.");
        ServerNextFish();
    }

    public override void OnStopServer()
    {
        SceneManager.OnClientLoadedStartScenes -= OnClientLoaded;
        // Stop Host and Start Host again: nothing from the old match may run in the new one
        StopAllCoroutines();
        _flying.Clear();
        _lastSpot = -1;
    }

    // the fish picture is not networked: hide it ourselves when this computer leaves the game
    public override void OnStopNetwork()
    {
        if (fishView != null) fishView.gameObject.SetActive(false);
    }

    private void OnClientLoaded(NetworkConnection conn, bool asServer)
    {
        if (!asServer) return;

        int slot = FreeSlot();
        if (slot < 0)
        {
            Announce($"Client {conn.ClientId} watching. Arena full ({NetMode.MaxCats} cats).");
            return;
        }

        Vector2 at = spawnPoints[slot].position;
        NetworkObject cat = Instantiate(catPrefab, at, Quaternion.identity);
        CatPlayer cp = cat.GetComponent<CatPlayer>();
        cp.Slot.Value = slot;
        cp.Pos.Value = at;
        ServerManager.Spawn(cat, conn);
        Announce($"{CatPlayer.Names[slot]} joined. Client {conn.ClientId}.");
    }

    private static int FreeSlot()
    {
        for (int s = 0; s < NetMode.MaxCats; s++)
        {
            bool taken = false;
            foreach (CatPlayer c in CatPlayer.All) if (c.Slot.Value == s) taken = true;
            if (!taken) return s;
        }
        return -1;
    }

    // ---------------- fish ----------------

    private void ServerNextFish()
    {
        // a random spot, not the last one and not right under a cat, so nobody just stands and waits
        List<int> ok = new List<int>();
        for (int i = 0; i < fishSpots.Length; i++)
        {
            if (i == _lastSpot) continue;
            bool near = false;
            // the move check counts each axis on its own (3 m sideways, 6 m up or down saved up),
            // so a spot is "near" when it is inside both: then F9 onto a new fish is always caught
            foreach (CatPlayer c in CatPlayer.All)
            {
                Vector2 d = (Vector2)fishSpots[i].position - c.Pos.Value;
                if (Mathf.Abs(d.x) < 3.5f && Mathf.Abs(d.y) < 6.5f) near = true;
            }
            if (!near) ok.Add(i);
        }
        if (ok.Count == 0) for (int i = 0; i < fishSpots.Length; i++) if (i != _lastSpot) ok.Add(i);

        _lastSpot = ok[Random.Range(0, ok.Count)];
        FishPos.Value = fishSpots[_lastSpot].position;
        FishOn.Value = true;
    }

    private IEnumerator FishLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (!Frozen) ServerNextFish();
    }

    /// Server only. The one place where a fish is given.
    public void ServerAward(CatPlayer cat, string how)
    {
        if (!IsServerStarted || Frozen) return;

        cat.Fish.Value++;
        Announce($"{cat.CatName} {how}: {cat.Fish.Value}/{TargetFish}");

        if (FishOn.Value && how == Grabbed)
        {
            FishOn.Value = false;
            RpcPickup(FishPos.Value);
            StartCoroutine(FishLater(0.8f));
        }

        if (cat.Fish.Value >= TargetFish)
        {
            Winner.Value = cat.CatName;
            FishOn.Value = false;
            _flying.Clear();
            Announce($"{cat.CatName} takes round {Round.Value}");
            RpcWin();
            StartCoroutine(NewRoundLater(NextRoundDelay));
        }
    }

    private IEnumerator NewRoundLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        ServerNewRound("fresh round");
    }

    /// Server only.
    public void ServerNewRound(string why)
    {
        if (!IsServerStarted) return;
        StopAllCoroutines();
        _flying.Clear();
        Round.Value++;
        Winner.Value = "";
        foreach (CatPlayer c in CatPlayer.All)
        {
            c.Fish.Value = 0;
            if (c.Slot.Value >= 0) c.ServerPlaceAt(spawnPoints[c.Slot.Value].position);
        }
        Announce($"Round {Round.Value}: {why}");
        RpcRound();
        ServerNextFish();
    }

    // ---------------- the server's own simulation ----------------

    private void Update()
    {
        // every computer: the fish picture follows the synced spot and floats a little
        if (fishView != null)
        {
            fishView.gameObject.SetActive(FishOn.Value && (IsClientStarted || IsServerStarted));
            fishView.position = (Vector3)FishPos.Value + new Vector3(0f, Mathf.Sin(Time.time * 3f) * 0.12f, 0f);
        }

        if (!IsServerStarted || Frozen) return;

        // fish: first cat close enough gets it. With equal distance the cat whose last move
        // arrived first wins, which is why a host (0 ms) is a little faster than its guests.
        if (FishOn.Value)
        {
            foreach (CatPlayer c in CatPlayer.All)
            {
                if (c.Stunned.Value || c.Slot.Value < 0) continue;
                if (Vector2.Distance(c.Center, FishPos.Value) <= PickupRadius)
                {
                    ServerAward(c, Grabbed);
                    break;
                }
            }
        }

        // shuriken: flown again here, with the positions the server accepted
        for (int i = _flying.Count - 1; i >= 0; i--)
        {
            FlyingShuriken s = _flying[i];
            float step = ShurikenSpeed * Time.deltaTime;
            s.Pos.x += s.Dir * step;
            s.Left -= step;

            CatPlayer hit = null;
            foreach (CatPlayer c in CatPlayer.All)
                if (c != s.Thrower && c.CanBeHit && Vector2.Distance(c.Center, s.Pos) <= HitRadius) hit = c;

            if (hit != null)
            {
                hit.ServerStun();
                string lost = "";
                if (hit.Fish.Value > 0) { hit.Fish.Value--; lost = $" ({hit.CatName} drops 1 fish)"; }
                Announce($"{s.Thrower.CatName} tagged {hit.CatName}{lost}");
                RpcHit(hit);
                _flying.RemoveAt(i);
            }
            else if (s.Left <= 0f || !InsideArena(s.Pos)) _flying.RemoveAt(i);
        }
    }

    /// Server only. Called by CatPlayer after it checked the throw.
    public void ServerShuriken(CatPlayer thrower, Vector2 from, float dir)
    {
        _flying.Add(new FlyingShuriken { Thrower = thrower, Pos = from, Dir = dir, Left = ShurikenRange });
    }

    // ---------------- effects (events, not state) ----------------

    [ObserversRpc]
    private void RpcPickup(Vector2 at) => PlaySfx(pickupSound, 0.55f);

    [ObserversRpc]
    private void RpcRound() => PlaySfx(roundSound, 0.55f);

    [ObserversRpc]
    private void RpcHit(CatPlayer victim)
    {
        PlaySfx(hitSound, 0.6f);
        if (victim != null && victim.IsOwner) Flash($"Tagged! Stunned for {CatPlayer.StunTime:0.0} s. Fish dropped if carried.");
    }

    [ObserversRpc]
    private void RpcWin() => PlaySfx(winSound, 0.7f);

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfx != null && clip != null) sfx.PlayOneShot(clip, volume * GameAudio.Sfx);
    }

    public static void PlayRefused()
    {
        if (Instance != null) Instance.PlaySfx(Instance.refusedSound, 0.48f);
    }

    // ---------------- text ----------------

    public static void Flash(string text) => ConnectionHud.Flash(text);

    /// Server only. One line in the feed everybody sees (the last 6).
    public static void Announce(string line)
    {
        Debug.Log($"[Match] {line}");
        if (Instance == null || !Instance.IsServerStarted) return;
        Instance.Feed.Add(line);
        while (Instance.Feed.Count > 6) Instance.Feed.RemoveAt(0);
    }

    // ---------------- drawing (layout and words from our design doc, 1280 x 720 virtual screen) ----------------

    private void OnGUI()
    {
        if (!IsClientInitialized) return;
        Camera cam = Camera.main;
        if (cam == null) return;
        UiSkin k = UiSkin.I;
        float w = UiSkin.Begin();
        float barH = UiSkin.H * ConnectionHud.BarHeight;

        // top bar, middle: round and the three scores
        UiSkin.Shadow(new Rect(250, 6, w - 630, 22), $"ROUND {Round.Value} · FIRST TO {TargetFish}", UiSkin.Txt(k?.oswald, 15, TextAnchor.MiddleCenter), UiSkin.Gold, 1f);
        StringBuilder score = new StringBuilder();
        foreach (CatPlayer c in CatPlayer.All)
            if (c.Slot.Value >= 0)
                score.Append($"<color=#{UiSkin.Rgb(c.CatColor)}>{c.CatName.ToUpper()} {c.Fish.Value}{(c.IsOwner ? " (YOU)" : "")}</color>      ");
        UiSkin.Shadow(new Rect(250, 30, w - 630, barH - 36), score.ToString().TrimEnd(), UiSkin.Txt(k?.digits, 24, TextAnchor.MiddleCenter), Color.white);

        // top bar, right: the arena feed (the server's last three lines)
        float fx = w - 372;
        UiSkin.Shadow(new Rect(fx, 4, 360, 18), "ARENA FEED", UiSkin.Txt(k?.oswald, 12), UiSkin.Cyan, 1f);
        GUIStyle feedStyle = UiSkin.Txt(k?.roboto, 13);
        int first = Mathf.Max(0, Feed.Count - 3);
        for (int i = first; i < Feed.Count; i++)
            UiSkin.Shadow(new Rect(fx, 22 + (i - first) * 17, 368, 18), Feed[i], feedStyle, i == Feed.Count - 1 ? UiSkin.Text : UiSkin.Dim, 1f);

        // over every cat: its name, and STUNNED / SAFE
        GUIStyle nameStyle = UiSkin.Txt(k?.oswald, 15, TextAnchor.MiddleCenter);
        GUIStyle tagStyle = UiSkin.Txt(k?.bangers, 16, TextAnchor.MiddleCenter);
        foreach (CatPlayer c in CatPlayer.All)
        {
            if (c.Slot.Value < 0) continue;
            Vector2 p = UiSkin.FromScreen(cam.WorldToScreenPoint(c.transform.position + new Vector3(0f, 0.85f, 0f)));
            UiSkin.Shadow(new Rect(p.x - 56, p.y - 13, 112, 26), c.CatName.ToUpper(), nameStyle, c.CatColor, 1f);
            if (c.Stunned.Value)
            {
                float since = Time.time - c.StunStartedAt;
                if (since < 0.35f && k != null && k.hitburst != null)
                {
                    Vector2 m = UiSkin.FromScreen(cam.WorldToScreenPoint(c.transform.position));
                    float sz = Mathf.Lerp(56f, 96f, since / 0.35f);
                    Color old = GUI.color;
                    GUI.color = new Color(1f, 1f, 1f, 1f - since / 0.35f);
                    GUI.DrawTexture(new Rect(m.x - sz / 2f, m.y - sz / 2f, sz, sz), k.hitburst);
                    GUI.color = old;
                }
                UiSkin.Shadow(new Rect(p.x - 56, p.y - 34, 112, 24), "STUNNED", tagStyle, UiSkin.Gold, 1f);
            }
            else if (c.Shielded.Value && Time.time - c.ShieldStartedAt < 0.8f)
                UiSkin.Shadow(new Rect(p.x - 56, p.y - 34, 112, 24), "SAFE", tagStyle, UiSkin.Cyan, 1f);
        }

        // the winner: a banner in the winner's colour and a count down to the next round
        if (Frozen)
        {
            Color wc = Color.white;
            foreach (CatPlayer c in CatPlayer.All) if (c.CatName == Winner.Value) wc = c.CatColor;
            Rect b = new Rect(w / 2f - 260, 190, 520, 124);
            UiSkin.Banner(b, Color.Lerp(Color.white, wc, 0.45f));
            UiSkin.Shadow(new Rect(b.x, b.y + 14, b.width, 64), $"{Winner.Value.ToUpper()} TAKES THE ROUND", UiSkin.Txt(k?.anton, 36, TextAnchor.MiddleCenter), wc, 3f);
            int left = Mathf.Max(1, Mathf.CeilToInt(NextRoundDelay - (Time.time - _wonAt)));
            UiSkin.Shadow(new Rect(b.x, b.y + 76, b.width, 26), $"NEXT ROUND IN {left}", UiSkin.Txt(k?.oswald, 16, TextAnchor.MiddleCenter), UiSkin.Text, 1f);
        }

        KeyBar(w);
        GUI.matrix = Matrix4x4.identity;
    }

    // bottom bar: the normal keys on the left, the keys for the video in grey, the shuriken cool down next to E
    private void KeyBar(float w)
    {
        float y = UiSkin.H - UiSkin.H * ConnectionHud.BottomBarHeight / 2f;
        float x = 12f;
        x = UiSkin.KeyHint(x, y, "A/D", "RUN");
        x = UiSkin.KeyHint(x, y, "SPACE", "JUMP");
        x = UiSkin.KeyHint(x, y, "E", "SHURIKEN") - 10f;

        CatPlayer me = CatPlayer.Local;
        if (me != null)
        {
            Rect t = new Rect(x, y - 12, 86, 24);
            UiSkin.Trough(t);
            float left = me.ThrowReadyIn;
            float fill = left > 0f ? 1f - left / me.ThrowCooldown : 1f;
            if (Event.current.type == EventType.Repaint)
            {
                Color old = GUI.color;
                GUI.color = left > 0f ? Color.Lerp(UiSkin.Gold, UiSkin.Cyan, fill) : UiSkin.Cyan;
                GUI.DrawTexture(new Rect(t.x + 4, t.y + 6, (t.width - 8) * fill, t.height - 12), Texture2D.whiteTexture);
                GUI.color = old;
            }
            UiSkin.Shadow(t, left > 0f ? "RECHARGING" : "READY", UiSkin.Txt(UiSkin.I?.bangers, 13, TextAnchor.MiddleCenter), left > 0f ? UiSkin.Text : Color.white, 1f);
            x += 104f;
        }
        x = UiSkin.KeyHint(x, y, "M", "MUTE");

        x += 14f;
        UiSkin.Shadow(new Rect(x, y - 10, 80, 20), "TEST KEYS", UiSkin.Txt(UiSkin.I?.oswald, 11), UiSkin.Gold, 1f);
        x += 64f;
        x = UiSkin.KeyHint(x, y, "F7", "LAG", true);
        x = UiSkin.KeyHint(x, y, "F8", "CLAIM", true);
        x = UiSkin.KeyHint(x, y, "F9", "BLINK", true);
        x = UiSkin.KeyHint(x, y, "F10", "+FISH", true);
        UiSkin.KeyHint(x, y, "R", "RESET (HOST)", true);
    }
}
