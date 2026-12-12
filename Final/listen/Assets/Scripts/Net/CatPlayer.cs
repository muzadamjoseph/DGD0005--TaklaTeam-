// One cat = one player.
// The owner moves its cat on its own computer, so running and jumping feel instant.
// Every tick it tells the server "I am here". The server checks that the move is possible
// (not too far, not out of the arena) and only then copies it to everybody else.
// Fish, hits, score and the winner are decided in Match.cs, on the server only.
//
// Keys:  A/D or arrows = run, Space = jump, E = shuriken
//        F7 = 150 ms lag on/off, F8 / F9 / F10 = the three cheats from the video, R = restart (host only)
//        a hit cat is stunned 1.2 s (blinks white), then safe for 1.5 s; E can be thrown every 2 s
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;

public class CatPlayer : NetworkBehaviour
{
    public static readonly List<CatPlayer> All = new List<CatPlayer>();
    public static CatPlayer Local;

    public static readonly string[] Names  = { "Gato", "Miso", "Pamuk" };
    public static readonly Color[]  Colors = { Hex("#FFAA18"), Hex("#FF4D68"), Hex("#24B8FF") };   // name + score
    public static readonly Color[]  Tints  = { Color.white, Hex("#D98AFA"), Hex("#63D9C7") };     // so the three cats do not look the same

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString(h, out Color c); return c; }

    // written by the server only
    public readonly SyncVar<int>  Slot    = new SyncVar<int>(-1);
    public readonly SyncVar<int>  Fish    = new SyncVar<int>(0);
    public readonly SyncVar<bool> Stunned = new SyncVar<bool>(false);
    public readonly SyncVar<bool> Shielded = new SyncVar<bool>(false);   // right after a stun: shuriken pass through
    // the last position the server ACCEPTED. Unreliable and every tick: an old position is useless anyway.
    public readonly SyncVar<Vector2> Pos  = new SyncVar<Vector2>(Vector2.zero, new SyncTypeSettings(0f, Channel.Unreliable));
    public readonly SyncVar<bool> FacingLeft = new SyncVar<bool>(false, new SyncTypeSettings(0f, Channel.Unreliable));
    public readonly SyncVar<byte> Anim    = new SyncVar<byte>(0, new SyncTypeSettings(0f, Channel.Unreliable));   // 0 idle, 1 run, 2 air

    [Header("Movement (same numbers as the single player Gato)")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private Transform groundCheck;
    [SerializeField] private Transform firePoint;

    [Header("Server checks")]
    [SerializeField] private float maxRunSpeed = 6.5f;     // a cat runs 5 m/s
    [SerializeField] private float maxSpeed = 16f;         // up and down: faster than any real jump or fall
    [SerializeField] private float maxBurst = 3f;          // how much movement may be saved up (late packets, a frame hitch with several physics steps)
    [SerializeField] private float throwCooldown = 2f;

    [Header("Look and sound")]
    [SerializeField] private GameObject shurikenFx;
    [SerializeField] private AudioClip jumpSound, footstepSound, throwSound, readySound;

    // this computer's clock when the cat got stunned / protected: for the hit burst and the SAFE tag
    public float StunStartedAt { get; private set; } = -10f;
    public float ShieldStartedAt { get; private set; } = -10f;
    private bool _wasCooling;

    public string CatName => Slot.Value >= 0 ? Names[Slot.Value] : "?";
    public Color CatColor => Slot.Value >= 0 ? Colors[Slot.Value] : Color.white;
    public Vector2 Center => Pos.Value + new Vector2(0f, 0.1f);
    public bool CanBeHit => !Stunned.Value && !Shielded.Value;
    public float ThrowCooldown => throwCooldown;
    public float ThrowReadyIn => Mathf.Max(0f, _nextThrow - Time.time);

    public const float StunTime = 1.2f;
    public const float ShieldTime = 1.5f;   // longer than the 2 s cooldown minus the stun: one thrower can not stun-lock you

    private Rigidbody2D _rb;
    private SpriteRenderer _sprite;
    private Animator _animator;
    private AudioSource _audio;
    private Collider2D _col;
    private int _groundMask;

    private float _x;                  // owner: horizontal input this frame
    private bool _jump;
    private bool _grounded;
    private float _nextStep, _nextThrow;

    // server side bookkeeping
    private float _lastMoveTime;
    private float _lastRefuseFlash;
    private float _lastServerThrow = -10f;   // so the first throw right after start is not "too fast"
    private float _stunUntil, _shieldUntil;
    private MaterialPropertyBlock _mpb;
    private static readonly int FlashId = Shader.PropertyToID("_Flash");
    private float _placeGraceUntil;          // short quiet time after the server moved the cat
    private Vector2 _shownTarget;           // other cats: where we glide to (Pos, or a reliable new-round place)
    private float _budgetX, _budgetY;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _sprite = GetComponent<SpriteRenderer>();
        _animator = GetComponent<Animator>();
        _audio = GetComponent<AudioSource>();
        _col = GetComponent<Collider2D>();
        _groundMask = LayerMask.GetMask("Ground");
        Pos.OnChange += (prev, next, asServer) => _shownTarget = next;
        Stunned.OnChange += (prev, next, asServer) => { if (next && !prev) StunStartedAt = Time.time; };
        Shielded.OnChange += (prev, next, asServer) => { if (next && !prev) ShieldStartedAt = Time.time; };
    }

    public override void OnStartNetwork()
    {
        All.Add(this);
        TimeManager.OnTick += OnTick;
    }

    public override void OnStopNetwork()
    {
        All.Remove(this);
        if (Local == this) Local = null;
        if (TimeManager != null) TimeManager.OnTick -= OnTick;
    }

    public override void OnStartServer()
    {
        _rb.bodyType = RigidbodyType2D.Kinematic;     // the server never simulates a cat, it only checks
        _lastMoveTime = Time.realtimeSinceStartup;
    }

    public override void OnStopServer()
    {
        if (Match.Instance != null && Slot.Value >= 0) Match.Announce($"{CatName} left the arena");
    }

    public override void OnStartClient()
    {
        if (IsOwner)
        {
            Local = this;
            _rb.bodyType = RigidbodyType2D.Dynamic;  // only MY cat has real physics on my computer
            _rb.position = Pos.Value;
        }
        else
        {
            _rb.bodyType = RigidbodyType2D.Kinematic;
            _col.isTrigger = true;                    // other cats do not block me, they are only pictures
            transform.position = Pos.Value;           // a late joiner starts at the right place, no sliding in
            _shownTarget = Pos.Value;
        }
    }

    // ---------------- owner: input, physics, sending ----------------

    private void Update()
    {
        if (_sprite != null)
        {
            // stunned: blinks white. Protected after the stun: flickers see-through.
            Color tint = Slot.Value >= 0 ? Tints[Slot.Value] : Color.white;
            bool blink = Mathf.Repeat(Time.time * 8f, 1f) < 0.5f;
            if (Shielded.Value && !Stunned.Value) { tint = Color.Lerp(tint, UiSkin.Cyan, 0.3f); tint.a = blink ? 1f : 0.35f; }
            _sprite.color = tint;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _sprite.GetPropertyBlock(_mpb);
            _mpb.SetFloat(FlashId, Stunned.Value && blink ? 0.9f : 0f);
            _sprite.SetPropertyBlock(_mpb);
        }

        if (!IsOwner)
        {
            Follow();
            return;
        }

        bool canPlay = !Stunned.Value && (Match.Instance == null || !Match.Instance.Frozen);
        _x = canPlay ? Input.GetAxisRaw("Horizontal") : 0f;
        if (canPlay && Input.GetButtonDown("Jump") && _grounded) _jump = true;
        if (canPlay && Input.GetKeyDown(KeyCode.E)) Throw();

        bool cooling = ThrowReadyIn > 0f;
        if (_wasCooling && !cooling) Play(readySound, 0.42f);
        _wasCooling = cooling;

        if (Input.GetKeyDown(KeyCode.F8)) CheatClaimFish();
        if (Input.GetKeyDown(KeyCode.F9)) CheatTeleport();
        if (Input.GetKeyDown(KeyCode.F10)) GiveMeAFish();
        if (Input.GetKeyDown(KeyCode.R)) Restart();

        if (_x > 0.1f) SetFacing(false);
        else if (_x < -0.1f) SetFacing(true);

        if (_grounded && Mathf.Abs(_x) > 0.1f && Time.time >= _nextStep)
        {
            Play(footstepSound, 0.22f);
            _nextStep = Time.time + 0.35f;
        }

        if (_animator != null)
        {
            _animator.SetFloat("Speed", Mathf.Abs(_x));
            _animator.SetBool("IsJumping", !_grounded);
        }
    }

    private void FixedUpdate()
    {
        if (!IsOwner) return;

        float vy = _rb.linearVelocity.y;
        // moving up means not standing: on the way up through a platform the feet touch it, that is not a floor yet
        if (groundCheck != null) _grounded = vy <= 0.1f && Physics2D.OverlapCircle(groundCheck.position, 0.2f, _groundMask);

        if (_jump)
        {
            vy = jumpForce;
            _jump = false;
            Play(jumpSound, 0.38f);
        }
        _rb.linearVelocity = new Vector2(_x * moveSpeed, vy);
    }

    private void OnTick()
    {
        if (!IsOwner || !IsClientStarted) return;
        byte anim = (byte)(!_grounded ? 2 : Mathf.Abs(_x) > 0.1f ? 1 : 0);
        CmdMove(_rb.position, _sprite.flipX, anim);
    }

    private void SetFacing(bool left)
    {
        _sprite.flipX = left;
        if (firePoint != null)
        {
            Vector3 p = firePoint.localPosition;
            p.x = Mathf.Abs(p.x) * (left ? -1f : 1f);
            firePoint.localPosition = p;
        }
    }

    // ---------------- other people's cats: smooth to the server position ----------------

    private void Follow()
    {
        Vector2 target = _shownTarget;
        Vector2 now = transform.position;
        // teleport if very far (respawn), otherwise glide: hides the 33 ms steps between ticks
        transform.position = (target - now).sqrMagnitude > 9f ? target : Vector2.Lerp(now, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
        _sprite.flipX = FacingLeft.Value;

        if (_animator != null)
        {
            _animator.SetFloat("Speed", Anim.Value == 1 ? 1f : 0f);
            _animator.SetBool("IsJumping", Anim.Value == 2);
        }
    }

    // ---------------- server: is this move allowed? ----------------

    [ServerRpc]
    private void CmdMove(Vector2 p, bool left, byte anim, Channel channel = Channel.Unreliable)
    {
        // real time, not Time.time: after a frame hitch Time.time is capped and would refuse honest moves
        float now = Time.realtimeSinceStartup;
        // after the server moved the cat (new round), old moves are still on their way: skip them quietly.
        // Only for one second, after that a client that stays away is refused and snapped back as usual.
        if (now < _placeGraceUntil && Vector2.Distance(p, Pos.Value) > 1f) return;
        // A movement budget for each axis. It fills up with time at the fastest speed a real cat can have,
        // and every move spends from it. Packets that arrive together are fine (the budget was saved up),
        // but a speed hack or a teleport runs out of budget and is refused.
        float dt = now - _lastMoveTime;
        _lastMoveTime = now;
        _budgetX = Mathf.Min(_budgetX + maxRunSpeed * dt, maxBurst);
        _budgetY = Mathf.Min(_budgetY + maxSpeed * dt, maxBurst * 2f);
        Vector2 d = p - Pos.Value;

        string why = null;
        if (Mathf.Abs(d.x) > _budgetX || Mathf.Abs(d.y) > _budgetY)
            why = $"blink ({d.magnitude:0.0} m in {Mathf.Max(dt, (float)TimeManager.TickDelta):0.00} s)";
        else if (Match.Instance != null && !Match.Instance.InsideArena(p)) why = "past the arena edge";

        if (why != null)
        {
            // refused: the server keeps the old position and puts the cat back on the owner's screen too
            Debug.Log($"[Server] move check failed: d=({d.x:0.00},{d.y:0.00}) budget=({_budgetX:0.00},{_budgetY:0.00}) dt={dt:0.000} from={Pos.Value} to={p} host={IsHostStarted}");
            Refuse($"REFUSED: {why}", throttle: true);
            SnapBack(Owner, Pos.Value);
            return;
        }

        _budgetX -= Mathf.Abs(d.x);
        _budgetY -= Mathf.Abs(d.y);
        Pos.Value = p;
        FacingLeft.Value = left;
        Anim.Value = anim;
        // on the host this is also the player's own cat: moving it here would pull the real body back
        // to where it was a tick ago (lower jumps, cats hanging in the air). Only the server's copy follows.
        if (!IsOwner) transform.position = p;
    }

    [TargetRpc]
    public void SnapBack(NetworkConnection conn, Vector2 p)
    {
        _rb.position = p;
        transform.position = p;
        _rb.linearVelocity = Vector2.zero;
    }

    /// Server only. Called by Match for a new round.
    public void ServerPlaceAt(Vector2 p)
    {
        Pos.Value = p;
        transform.position = p;
        _lastMoveTime = Time.realtimeSinceStartup;
        _placeGraceUntil = _lastMoveTime + 1f;
        Stunned.Value = false;
        Shielded.Value = false;
        SnapBack(Owner, p);
        RpcPlace(p);
    }

    // Pos is sent unreliably (it changes every tick). A new-round place is sent once more, reliably,
    // so a lost packet can not leave a standing cat at its old spot on the other screens.
    [ObserversRpc(ExcludeOwner = true)]
    private void RpcPlace(Vector2 p)
    {
        if (IsServerStarted) return;
        _shownTarget = p;
        transform.position = p;
    }

    // ---------------- shuriken ----------------

    public void Throw()
    {
        if (Time.time < _nextThrow) return;
        _nextThrow = Time.time + throwCooldown;

        Vector2 from = firePoint != null ? (Vector2)firePoint.position : _rb.position;
        float dir = _sprite.flipX ? -1f : 1f;

        // shown at once on MY screen, so the throw never waits for the server.
        // Whether it hits anybody is still the server's decision.
        ShowShuriken(from, dir);
        CmdThrow(from, dir);
    }

    [ServerRpc]
    private void CmdThrow(Vector2 from, float dir)
    {
        if (Stunned.Value || (Match.Instance != null && Match.Instance.Frozen)) return;
        if (Time.time - _lastServerThrow < throwCooldown * 0.8f) { Refuse("REFUSED: shuriken recharging"); return; }
        if (Vector2.Distance(from, Pos.Value) > 2f) { Refuse("REFUSED: shuriken must start at your cat"); return; }

        _lastServerThrow = Time.time;
        Match.Instance.ServerShuriken(this, from, Mathf.Sign(dir));
        RpcThrow(from, Mathf.Sign(dir));
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void RpcThrow(Vector2 from, float dir) => ShowShuriken(from, dir);

    private void ShowShuriken(Vector2 from, float dir)
    {
        Play(throwSound, 0.45f);
        if (_animator != null && IsOwner) _animator.Play("Attack", -1, 0f);
        if (shurikenFx == null) return;
        GameObject fx = Instantiate(shurikenFx, from, Quaternion.identity);
        fx.GetComponent<ShurikenFx>().Launch(dir, this);
    }

    /// Server only.
    public void ServerStun()
    {
        Stunned.Value = true;
        Shielded.Value = false;
        _stunUntil = Time.time + StunTime;
    }

    private void LateUpdate()
    {
        if (!IsServerStarted) return;
        if (Stunned.Value && Time.time >= _stunUntil)
        {
            Stunned.Value = false;
            Shielded.Value = true;
            _shieldUntil = Time.time + ShieldTime;
        }
        else if (Shielded.Value && Time.time >= _shieldUntil) Shielded.Value = false;
    }

    // ---------------- the cheats we show in the videos ----------------

    // F8: "I took the fish" while standing far away from it.
    public void CheatClaimFish()
    {
        Match.Flash("Claiming fish...");
        CmdClaimFish();
    }

    [ServerRpc]
    private void CmdClaimFish()
    {
        Match m = Match.Instance;
        if (m == null || !m.FishOn.Value || m.Frozen) { Refuse("REFUSED: no fish to claim"); return; }
        if (Stunned.Value) { Refuse("REFUSED: you're stunned"); return; }
        float d = Vector2.Distance(Center, m.FishPos.Value);
        if (d > Match.PickupRadius) { Refuse($"REFUSED: fish is {d:0.0} m away"); return; }
        m.ServerAward(this, Match.Grabbed);
    }

    // F9: put my cat on the fish. My own screen shows it, then the server says no and puts me back.
    public void CheatTeleport()
    {
        if (Match.Instance == null) return;
        Match.Flash("Blinking to fish...");
        _rb.position = Match.Instance.FishPos.Value;
        transform.position = _rb.position;
    }

    // F10: "+1 fish for me". Only works where the code runs ON the server: the host.
    // On a guest or on a dedicated server client the same key only sends a request that is refused.
    public void GiveMeAFish()
    {
        if (IsServerStarted)
        {
            if (Match.Instance == null || Match.Instance.Frozen) return;
            Match.Instance.ServerAward(this, "grabbed a fish (host)");
            Match.Flash("HOST +1 FISH: server privilege");
        }
        else
        {
            Match.Flash("Requesting +1 fish...");
            CmdGiveMeAFish();
        }
    }

    [ServerRpc]
    private void CmdGiveMeAFish() => Refuse("REFUSED: server only");

    // R: start a new round. Again only the host can, because only the host is the server.
    public void Restart()
    {
        if (IsServerStarted) Match.Instance.ServerNewRound("host reset the round");
        else Match.Flash("REFUSED: host only");
    }

    /// Server only. Tells the owner why, and writes it in the server log.
    private void Refuse(string text, bool throttle = false)
    {
        // a refused teleport repeats every tick until the snap back arrives: say it once a second, not 30 times
        if (throttle)
        {
            if (Time.time - _lastRefuseFlash < 1f) return;
            _lastRefuseFlash = Time.time;
        }
        Debug.Log($"[Server] {CatName} (client {OwnerId}): {text}");
        Match.Announce($"{CatName}: {text}");
        TargetFlash(Owner, text);
    }

    [TargetRpc]
    private void TargetFlash(NetworkConnection conn, string text)
    {
        Match.Flash(text);
        Match.PlayRefused();
    }

    private void Play(AudioClip clip, float volume)
    {
        if (_audio != null && clip != null) _audio.PlayOneShot(clip, volume * GameAudio.Sfx);
    }
}
