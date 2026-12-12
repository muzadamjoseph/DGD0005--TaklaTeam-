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
    [SerializeField] private AudioClip pickupSound, hitSound, refusedSound, winSound;

    private class FlyingShuriken { public CatPlayer Thrower; public Vector2 Pos; public float Dir; public float Left; }
    private readonly List<FlyingShuriken> _flying = new List<FlyingShuriken>();
    private int _lastSpot = -1;
    private Vector3 _fishBase;

    private void Awake()
    {
        Instance = this;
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
        Announce("Server started. Waiting for cats.");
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
            Announce($"Client {conn.ClientId} is watching (arena full: {NetMode.MaxCats} cats)");
            return;
        }

        Vector2 at = spawnPoints[slot].position;
        NetworkObject cat = Instantiate(catPrefab, at, Quaternion.identity);
        CatPlayer cp = cat.GetComponent<CatPlayer>();
        cp.Slot.Value = slot;
        cp.Pos.Value = at;
        ServerManager.Spawn(cat, conn);
        Announce($"{CatPlayer.Names[slot]} joined (client {conn.ClientId})");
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
            foreach (CatPlayer c in CatPlayer.All) if (Vector2.Distance(c.Pos.Value, fishSpots[i].position) < 3.5f) near = true;   // further than the 3 m budget: F9 onto a new fish is always caught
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

        if (FishOn.Value && how == "took the fish")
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
            Announce($"{cat.CatName} WINS round {Round.Value}!");
            RpcWin();
            StartCoroutine(NewRoundLater(5f));
        }
    }

    private IEnumerator NewRoundLater(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        ServerNewRound("new round");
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
                    ServerAward(c, "took the fish");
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
                if (c != s.Thrower && !c.Stunned.Value && Vector2.Distance(c.Center, s.Pos) <= HitRadius) hit = c;

            if (hit != null)
            {
                hit.ServerStun(1.2f);
                string lost = "";
                if (hit.Fish.Value > 0) { hit.Fish.Value--; lost = $" ({hit.CatName} loses 1 fish)"; }
                Announce($"{s.Thrower.CatName} hit {hit.CatName}{lost}");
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
    private void RpcPickup(Vector2 at) => PlaySfx(pickupSound, 0.6f);

    [ObserversRpc]
    private void RpcHit(CatPlayer victim)
    {
        PlaySfx(hitSound, 0.6f);
        if (victim != null && victim.IsOwner) Flash("You were hit! Stunned for 1.2 s, and you lost a fish if you had one");
    }

    [ObserversRpc]
    private void RpcWin() => PlaySfx(winSound, 0.7f);

    private void PlaySfx(AudioClip clip, float volume)
    {
        if (sfx != null && clip != null) sfx.PlayOneShot(clip, volume);
    }

    public static void PlayRefused()
    {
        if (Instance != null) Instance.PlaySfx(Instance.refusedSound, 0.5f);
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

    private GUIStyle _nameStyle, _bannerStyle, _feedStyle;

    private void OnGUI()
    {
        if (!IsClientInitialized) return;
        Camera cam = Camera.main;
        if (cam == null) return;

        if (_nameStyle == null)
        {
            _nameStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold, richText = true };
            _bannerStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 46, fontStyle = FontStyle.Bold, richText = true };
            _feedStyle = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false, clipping = TextClipping.Clip };
        }

        // score in the middle of the top bar, the server's last messages on the right of it
        float barH = Screen.height * ConnectionHud.BarHeight;
        StringBuilder score = new StringBuilder($"<size=12>ROUND {Round.Value} - first to {TargetFish} fish</size>\n");
        foreach (CatPlayer c in CatPlayer.All)
            if (c.Slot.Value >= 0)
                score.Append($"<color=#{ColorUtility.ToHtmlStringRGB(c.CatColor)}><b>{c.CatName} {c.Fish.Value}</b></color>{(c.IsOwner ? "<size=11> (you)</size>" : "")}    ");
        GUI.Label(new Rect(Screen.width * 0.3f, 2, Screen.width * 0.4f, barH), score.ToString(), ConnectionHud.Center(20));

        StringBuilder feed = new StringBuilder("<size=12><i>server:</i>");
        for (int i = Mathf.Max(0, Feed.Count - 3); i < Feed.Count; i++) feed.Append("\n").Append(Feed[i]);
        feed.Append("</size>");
        GUI.Label(new Rect(Screen.width * 0.71f, 2, Screen.width * 0.29f - 6, barH), feed.ToString(), _feedStyle);

        GUI.Label(new Rect(8, Screen.height - 24, Screen.width - 250, 22), "<size=13><b>A/D or arrows</b> run   <b>Space</b> jump   <b>E</b> shuriken   <color=#aaaaaa>|  F7 lag test   F8 / F9 / F10 cheats (for the video)   R new round (host)</color></size>", _feedStyle);

        // names over the cats
        foreach (CatPlayer c in CatPlayer.All)
        {
            if (c.Slot.Value < 0) continue;
            Vector3 sp = cam.WorldToScreenPoint(c.transform.position + new Vector3(0f, 0.85f, 0f));
            Rect r = new Rect(sp.x - 80f, Screen.height - sp.y - 12f, 160f, 24f);
            string col = ColorUtility.ToHtmlStringRGB(c.CatColor);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), $"<color=#000000>{c.CatName}</color>", _nameStyle);
            GUI.Label(r, $"<color=#{col}>{c.CatName}</color>", _nameStyle);
            if (c.Stunned.Value)
            {
                Rect s = new Rect(r.x, r.y - 18f, r.width, r.height);
                GUI.Label(new Rect(s.x + 1, s.y + 1, s.width, s.height), "<color=#000000>STUNNED</color>", _nameStyle);
                GUI.Label(s, "<color=#ffd34d>STUNNED</color>", _nameStyle);
            }
        }

        if (Frozen)
        {
            Rect b = new Rect(0, Screen.height * 0.3f, Screen.width, 80f);
            GUI.Label(new Rect(b.x + 3, b.y + 3, b.width, b.height), $"<color=#000000>{Winner.Value} WINS!</color>", _bannerStyle);
            GUI.Label(b, $"<color=#ffd34d>{Winner.Value} WINS!</color>", _bannerStyle);
        }
    }
}
