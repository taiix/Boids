using System.Collections.Generic;
using FishGame;
using Mirror;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(FishController))]
public class FishPlayer : NetworkBehaviour
{
    private FishController _fishController;
    private FishFlockBlend _flockBlend;
    public GameObject camera;

    // Assigned by MatchManager on the server at round start. The hook is where the shark
    // milestone will swap abilities/visuals; for now it just carries the role.
    [SyncVar(hook = nameof(OnRoleChanged))]
    public FishRole Role = FishRole.Fish;

    public bool IsShark => Role == FishRole.Shark;

    /// <summary>What this body can do, regardless of the Role value (the offline sandbox shark keeps its
    /// authored role).</summary>
    public bool IsSharkBody => TryGetComponent(out SharkAbilities _);

    /// <summary>
    /// How this player's round is going. Set by the server (MatchManager) when they escape, get eaten or
    /// die. Everyone then hides the body; the player themselves starts spectating the others.
    /// </summary>
    [SyncVar(hook = nameof(OnOutcomeChanged))]
    public PlayerOutcome Outcome = PlayerOutcome.Alive;

    /// <summary>Out of the round: escaped, eaten or dead.</summary>
    public bool IsOut => Outcome != PlayerOutcome.Alive;

    /// <summary>The name shown on the results screen and when spectating: their Steam name, else "Player n".</summary>
    [SyncVar] public string PlayerName = "";
    /// <summary>The Dark Scales passive: the shark picks this fish out of murky water from 10% closer.</summary>
    [SyncVar] public bool DarkScalesOn;

    // Server: each connection's name, kept across new bodies (F8 swaps) and rounds.
    private static readonly Dictionary<int, string> s_Names = new Dictionary<int, string>();

    /// <summary>Which fish this player is: 1 + an index into <see cref="FishSpecies"/>, or 0 for the original
    /// model (sharks, and anything spawned before a species was picked). Chosen at random by the server when
    /// the body spawns, then kept for that connection until the next game.</summary>
    [SyncVar(hook = nameof(OnSpeciesChanged))] public byte Species;

    // Server: each connection's species, kept across new bodies like the name; cleared for a new game.
    private static readonly Dictionary<int, byte> s_Species = new Dictionary<int, byte>();

    // Every body in the scene (players and their copies), for the round, the spectator and the shark.
    private static readonly List<FishPlayer> s_All = new List<FishPlayer>();
    public static IReadOnlyList<FishPlayer> All => s_All;

    // How long a dead fish (starved, cut) or a swallowed one stays in view before it goes.
    private const float DeadBodySeconds = 2f;
    private const float SwallowSeconds = 1.2f;

    [Header("Eating")]
    [Tooltip("How close a food pellet must be to the mouth to be eaten.")]
    [SerializeField] float eatRange = 1.6f;
    [Tooltip("Forward distance from the fish pivot to its 'mouth'.")]
    [SerializeField] float mouthOffset = 1.0f;
    [Tooltip("Extra reach the host allows a remote player's bite: that player sees the pellet (and the " +
             "host sees their fish) a moment late, so an exact check would miss bites that looked fine.")]
    [SerializeField] float remoteEatSlack = 1.5f;

    private CreatureVision _vision;

    // Whether this machine's input currently drives this body: local player AND the round is live.
    private bool _controlsLive;

    // Offline sandbox: no host/client is running and DevHost re-enabled this scene-placed body, so we
    // self-drive as the local player here (Mirror's OnStart* callbacks never fire offline).
    private bool _offlineLocal;

    // In the shark's jaws: controls stay off and the body rides its mouth - while it struggles to break
    // free, and after it's swallowed. Set on the server when it accepts the bite and on clients by the RPC.
    private bool _eaten;
    public bool IsBeingEaten => _eaten;

    [Header("Caught by the shark")]
    [Tooltip("How long the shark shakes a caught fish before swallowing it (seconds) - the time it has to break free.")]
    [SerializeField] float struggleSeconds = 4.5f;
    [Tooltip("How much one press fills the break-free meter (free at 1).")]
    [SerializeField] float struggleGainPerPress = 0.1f;
    [Tooltip("Presses per second that only just hold the meter where it is: x at full health, y near death. " +
             "Mash faster than that to fill it - the weaker the fish, the faster it has to mash.")]
    [SerializeField] Vector2 struggleHoldRate = new Vector2(3.5f, 9f);
    [Tooltip("Damage taken tearing free of the jaws (it bleeds as well). It never kills on its own: at least " +
             "Break Free Min Health is left.")]
    [SerializeField] float breakFreeDamage = 30f;
    [SerializeField] float breakFreeMinHealth = 5f;
    [Tooltip("How fast a fish that breaks free shoots out of the jaws (m/s).")]
    [SerializeField] float breakFreeSpeed = 10f;
    [Tooltip("Seconds the shark is dazed (can't swim or bite) after a fish breaks free, so the fish gets away. " +
             "Only blocking bites wasn't enough: the shark just followed and bit again (Balance/README.md).")]
    [SerializeField] float sharkStunSeconds = 3f;

    [Tooltip("How long the shark shakes a fish caught while still wounded from a graze before swallowing it. " +
             "It can't tear free.")]
    [SerializeField] float woundedSwallowSeconds = 1.5f;

    // The shark holding us (server: who to swallow into / release from), and the break-free meter, 0..1.
    [SyncVar] private uint _heldBy;
    [SyncVar] private float _struggle;
    // Caught while wounded from a graze: no tearing free this time.
    [SyncVar] private bool _noEscape;
    private double _woundedUntil;       // server, shared clock: until when a graze leaves us too weak to tear free
    private float _nextGrazeTime;       // server, on the shark: one graze per bite at most
    private double _swallowAt;          // shared clock; set by the host, everyone gets it with the catch
    private bool _inJaws;               // every machine: caught and still struggling (not yet swallowed)
    private float _lastStrugglePress;   // server: presses are capped at ~20 a second
    private const float MinStruggleGap = 0.05f;
    private float _nextSeabedCheck;
    private float _underSince = -1f;   // when the body was first found under the seabed (-1: it isn't)

    /// <summary>Caught and struggling in the shark's jaws (until it's swallowed or breaks free).</summary>
    public bool IsHeld => _inJaws;
    /// <summary>The break-free meter, 0..1 (free when full).</summary>
    public float StruggleMeter => _struggle;
    /// <summary>Seconds left before the shark swallows.</summary>
    public float StruggleSecondsLeft => _inJaws ? Mathf.Max(0f, (float)(_swallowAt - NetworkTime.time)) : 0f;
    public float StruggleSeconds => _noEscape ? woundedSwallowSeconds : struggleSeconds;
    /// <summary>False when we were caught still wounded from a graze: mashing does nothing.</summary>
    public bool CanBreakFree => !_noEscape;
    /// <summary>Local: when we last mashed (for the UI's kick).</summary>
    public float LastStrugglePress { get; private set; } = -10f;

    /// <summary>Presses per second that only hold the meter steady - more the weaker this fish is.</summary>
    public float StruggleHoldRate
    {
        get
        {
            float health = TryGetComponent(out FishVitals v) ? v.HealthNorm : 1f;
            return Mathf.Lerp(struggleHoldRate.y, struggleHoldRate.x, Mathf.Clamp01(health));
        }
    }

    // Parked at a task (e.g. the comms puzzle): controls off until the task lets go. Local only.
    private bool _taskLocked;

    /// <summary>Local player: park the body at a task (controls off) or let it swim again.</summary>
    public void SetTaskLocked(bool locked) => _taskLocked = locked;

    // How far apart shark and fish may be on the server for a bite to count (lag allowance).
    private const float MaxBiteDistance = 6f;
    private bool IsOffline => !NetworkServer.active && !NetworkClient.active;

    /// <summary>
    /// Server-side only: this player's client has spawned its body and got past the heavy first frames
    /// of the game scene. The round is held until every player reports this, so a fast machine doesn't
    /// start swimming while a slow one is still on the loading overlay.
    /// </summary>
    public bool ClientLoaded { get; private set; }

    /// <summary>
    /// Set by the server on every player at once when the last one finishes loading. Controls and the
    /// launch overlay wait on the local player's copy. Spawns after that point start live.
    /// </summary>
    [SyncVar] public bool RoundLive;

    /// <summary>
    /// Which school this player is blended into (FishFlockBlend): 0 = none, else that school's
    /// NetId + 1. Synced so every player's flock sim reacts to them the same way - the host's above
    /// all, since it's the one everyone is corrected toward; if it ignored a hiding player, their
    /// school would be pulled off them. (Position and the shrink to school size travel with the
    /// NetworkTransform, which syncs scale on PlayerFish.)
    /// </summary>
    [SyncVar(hook = nameof(OnBlendFlockChanged))] public byte BlendFlock;

    /// <summary>Hiding in a school right now, on every machine (our own copy knows first).</summary>
    public bool InSchool => BlendFlock != 0 || (_flockBlend != null && _flockBlend.enabled && _flockBlend.IsBlending);
    private byte _sentBlendFlock;
    private BoidsManager _influencedFlock; // other players' copies of us: the school we registered with

    // Server-side, per game scene: the round has gone live. CustomNetworkManager resets it.
    private static bool s_RoundLive;

    /// <summary>Server: every player has loaded into the game scene (the round's clock may start).</summary>
    public static bool ServerRoundLive => s_RoundLive;

    private void OnRoleChanged(FishRole previous, FishRole current)
    {
        // TODO (shark milestone): enable SharkAbilities / swap model when current == Shark.

        // Only the local player has a camera, so this is a no-op on remotes.
        ApplyRoleVision(current);
    }

    private void OnBlendFlockChanged(byte _, byte now)
    {
        // Our own copy registers itself in FishFlockBlend; this is everyone else's view of us.
        if (isLocalPlayer) return;
        StopInfluencing();
        if (now == 0) return;
        _influencedFlock = BoidsManager.ById((byte)(now - 1));
        if (_influencedFlock != null) _influencedFlock.RegisterInfluencer(transform);
    }

    private void StopInfluencing()
    {
        if (_influencedFlock != null) _influencedFlock.UnregisterInfluencer(transform);
        _influencedFlock = null;
    }

    /// <summary>Point the local camera's post-processing and view range at the current role.</summary>
    private void ApplyRoleVision(FishRole role)
    {
        // Deliberately not routed through the `camera` field: it is not assigned on every prefab,
        // and OnStartLocalPlayer may already have detached the camera from us. _vision is cached in
        // Awake, while the camera is still a child, so it is valid either way.
        if (!isLocalPlayer || _vision == null) return;

        _vision.ApplyRole(role);
    }

    private void Awake()
    {
        s_All.Add(this);
        _fishController = GetComponent<FishController>();
        //_fishController.enabled = false;

        // Local-player-only ability; disabled on remotes so they don't react to the key.
        if (TryGetComponent(out _flockBlend))
            _flockBlend.enabled = false;

        // Fish bodies must be edible for the shark's bite to find them (the prefab doesn't carry one).
        if (!TryGetComponent(out SharkAbilities _) && !TryGetComponent(out Edible _))
            gameObject.AddComponent<Edible>();

        // The water's reactions, on every copy so everyone sees them: bubbles and a wake when swimming
        // fast, splashes in and out of the surface, and the shark's violent eating.
        if (!TryGetComponent(out SwimTrail _)) gameObject.AddComponent<SwimTrail>();
        if (!TryGetComponent(out SurfaceSplash _)) gameObject.AddComponent<SurfaceSplash>();
        if (TryGetComponent(out SharkAbilities _) && !TryGetComponent(out SharkEatFx _)) gameObject.AddComponent<SharkEatFx>();
        if (TryGetComponent(out SharkAbilities _) && !TryGetComponent(out SharkCondition _)) gameObject.AddComponent<SharkCondition>();
        if (!TryGetComponent(out BodyBumps _)) gameObject.AddComponent<BodyBumps>();

        // Offline (a fish placed in a sandbox scene, no network): be a random species straight away, before
        // anything measures the body. Networked bodies get theirs from the server (OnStartServer/OnStartClient).
        if (!NetworkServer.active && !NetworkClient.active && !IsSharkBody && FishSpecies.Instance != null)
        {
            int pick = FishSpecies.Instance.PickPlayerSpecies(null);
            if (pick >= 0) FishSpecies.ApplyToPlayer(transform, pick);
        }

        // Cache now, before OnStartLocalPlayer can unparent the camera.
        _vision = GetComponentInChildren<CreatureVision>(true);
        if (_vision == null && camera != null) _vision = camera.GetComponent<CreatureVision>();

        // Both player prefabs carry their own child camera but leave this field empty. Without it,
        // every spawned copy's camera stays on, so another player's camera renders over ours and
        // its orbit script reads our mouse.
        if (camera == null)
        {
            var cam = GetComponentInChildren<Camera>(true);
            if (cam != null) camera = cam.gameObject;
        }
    }

    /// <summary>
    /// Runs for every networked copy, including the host's view of other players. The camera,
    /// FishController and SharkAbilities all read this machine's mouse/keyboard, so left on in a
    /// remote copy they hijack our view and steer someone else's body. The motor goes off and the body
    /// kinematic so local physics doesn't fight the owner-authoritative NetworkTransform.
    /// OnStartLocalPlayer (which runs after this) turns it all back on for the one copy we own.
    /// Offline scene-placed creatures never get either callback.
    /// </summary>
    public override void OnStartServer()
    {
        base.OnStartServer();
        // Late joiner (or a respawn) after the round went live: nothing to wait for. Set here so it
        // ships in the spawn payload.
        if (s_RoundLive) RoundLive = true;

        // Who this is (kept per connection, so a new body keeps the name), then their line in the round.
        if (connectionToClient != null)
        {
            int id = connectionToClient.connectionId;
            if (!s_Names.TryGetValue(id, out string name))
            {
                name = $"Player {s_Names.Count + 1}";
                s_Names[id] = name;
            }
            PlayerName = name;
        }
        ServerPickSpecies();
        if (MatchManager.Instance != null) MatchManager.Instance.ServerTrackPlayer(this);
    }

    // A random fish for this player (the one fewest others are wearing), kept for the connection so a new
    // body or the next round doesn't change it. Set here so it ships in the spawn payload, before any client
    // builds the body.
    [Server]
    private void ServerPickSpecies()
    {
        var lib = FishSpecies.Instance;
        if (IsSharkBody || lib == null) return;
        int conn = connectionToClient != null ? connectionToClient.connectionId : int.MinValue;
        if (!s_Species.TryGetValue(conn, out byte species) || lib.Get(species - 1) == null)
        {
            var taken = new List<int>();
            foreach (var kv in s_Species)
                if (kv.Key != conn && NetworkServer.connections.ContainsKey(kv.Key)) taken.Add(kv.Value - 1);
            int pick = lib.PickPlayerSpecies(taken);
            if (pick < 0) return;
            species = (byte)(pick + 1);
            if (connectionToClient != null) s_Species[conn] = species;
        }
        Species = species;
        FishSpecies.ApplyToPlayer(transform, species - 1);
    }

    private void OnSpeciesChanged(byte oldSpecies, byte newSpecies)
    {
        if (!IsSharkBody) FishSpecies.ApplyToPlayer(transform, newSpecies - 1);
    }

    // Our Steam name, for the results screen; the server makes one up when there's no Steam (editor tests).
    [Command]
    private void CmdSetName(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        name = name.Replace("<", "").Replace(">", "").Trim();
        if (name.Length > 24) name = name.Substring(0, 24);
        if (name.Length == 0) return;
        if (connectionToClient != null) s_Names[connectionToClient.connectionId] = name;
        PlayerName = name;
        if (MatchManager.Instance != null) MatchManager.Instance.ServerRenamePlayer(this);
    }

    private static string LocalSteamName()
    {
        try { return SteamManager.Initialized ? Steamworks.SteamFriends.GetPersonaName() : null; }
        catch { return null; }
    }

    /// <summary>Server: forget the previous round's "live" state (new game scene / new host).</summary>
    public static void ServerResetRound()
    {
        s_RoundLive = false;
        s_Species.Clear(); // a new game: everyone draws a new fish
    }

    /// <summary>
    /// Server: make every player's round live once all connections have a body whose client reported
    /// it has loaded. <paramref name="force"/> skips that check (timeout for a client that never loads).
    /// </summary>
    public static void ServerTryStartRound(bool force = false)
    {
        if (!NetworkServer.active || s_RoundLive) return;

        var players = new System.Collections.Generic.List<FishPlayer>();
        foreach (var conn in NetworkServer.connections.Values)
        {
            if (conn == null) continue;
            // No identity yet = still loading the scene, which holds the round too.
            bool loaded = conn.identity != null && conn.identity.TryGetComponent(out FishPlayer p) && p.ClientLoaded;
            if (!loaded && !force) return;
            if (conn.identity != null && conn.identity.TryGetComponent(out FishPlayer fp)) players.Add(fp);
        }
        if (players.Count == 0) return;

        s_RoundLive = true;
        foreach (var fp in players) fp.RoundLive = true;
        Debug.Log(force ? $"[Net] Round started without waiting for every player ({players.Count} spawned)."
                        : $"[Net] All {players.Count} players loaded; round started.");
    }

    public override void OnStartClient()
    {
        base.OnStartClient();
        // The spawn payload carried the species; dress the body before anything measures it (Start).
        if (!IsSharkBody) FishSpecies.ApplyToPlayer(transform, Species - 1);
        if (camera != null) camera.SetActive(false);
        SetLocallyControlled(false);
    }

    // Tracks the state it sets, so whoever turns control off last (OnStartClient can run a frame
    // after Update already turned it on - e.g. after a role swap on the host) is noticed and
    // Update switches it back on.
    private void SetLocallyControlled(bool local)
    {
        _controlsLive = local;
        if (_flockBlend != null) _flockBlend.enabled = local;
        _fishController.enabled = local;
        if (TryGetComponent(out FishMotor motor)) motor.enabled = local;
        if (TryGetComponent(out SharkAbilities shark)) shark.enabled = local;
        if (TryGetComponent(out FishGame.SharkTargeting targeting)) targeting.enabled = local;
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = !local;
    }

    public override void OnStartLocalPlayer()
    {
        base.OnStartLocalPlayer();
        // Controls stay off (and the body held still) until the round starts; Update switches them on.
        StartCoroutine(ReportLoadedWhenSettled());
        PrepareLocalControl();

        string steamName = LocalSteamName();
        if (!string.IsNullOrEmpty(steamName) && steamName != PlayerName) CmdSetName(steamName);

        // Our shark's bites have to reach the host so the fish goes for everyone.
        if (TryGetComponent(out SharkAbilities shark))
        {
            shark.CaughtFlockFish += OnCaughtFlockFish;
            shark.CaughtPrey += OnCaughtPrey;
            shark.GrazedPrey += OnGrazedPrey;
            shark.Attacked += CmdShowAttack;
            shark.Sonared += CmdSonar;
        }
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        StopInfluencing();
    }

    /// <summary>
    /// Camera, view grading, orbit follow and the eat action for the copy this machine drives. Shared
    /// by the networked local player (OnStartLocalPlayer) and the offline sandbox (Start), so pressing
    /// Play in a game scene with no host still yields a fully controllable body.
    /// </summary>
    private void PrepareLocalControl()
    {
        if (camera != null)
        {
            // Detach from the fish so the camera follows purely by script. Parenting it to the
            // interpolated Rigidbody causes jitter on fast turns; following via FishOrbitCamera
            // (in LateUpdate) is smooth. The prefab still carries the camera for easy spawning.
            camera.transform.SetParent(null, true);
            camera.SetActive(true);
        }

        // The Role SyncVar usually arrives before this point, when there was no local camera to
        // grade yet, so apply it here too rather than relying on the hook alone.
        ApplyRoleVision(Role);

        var orbit = camera != null ? camera.GetComponent<FishOrbitCamera>() : null;
        if (orbit == null && Camera.main != null) orbit = Camera.main.GetComponent<FishOrbitCamera>();
        if (orbit != null) orbit.SetTarget(transform);

        // Health / hunger / round clock for whoever we are (fish or shark).
        MatchHud.Show();
        GameFeel.Ensure();
        // Behind the loading screen: the first trip above the water, its splash and the first sounds made ready.
        FirstUseWarmup.Run();
    }

    /// <summary>
    /// Offline sandbox entry point. With no host or client running, Mirror's OnStart* callbacks never
    /// fire, so a scene-placed body (which DevHost re-enables) would just sit there inert. Set it up as
    /// the local player here. Networked play skips this - the server/client is active by spawn time.
    /// </summary>
    private void Start()
    {
        if (!IsOffline) return;
        _offlineLocal = true;
        PrepareLocalControl();
        // Update turns controls on via the _controlsLive transition (live is always true offline).
    }

    private void Update()
    {
        if (isServer && _heldBy != 0) ServerStruggleTick();
        if (!isLocalPlayer && !_offlineLocal) return;

        // Which controls this body has right now: picks the controller's action set (swim / shark / puzzle arrows).
        GameInput.ReportLocalBody(IsSharkBody, _taskLocked);

        if (_controlsLive && Time.time >= _nextSeabedCheck)
        {
            _nextSeabedCheck = Time.time + 0.1f;
            KeepAboveSeabed();
        }

        // In the jaws: mash to break free.
        if (_inJaws && !_offlineLocal)
        {
            if (GameInput.Ascend.WasPressedThisFrame() && !PauseMenu.IsOpen && CanBreakFree)
            {
                LastStrugglePress = Time.unscaledTime;
                CmdStruggle();
                if (GameAudio.Lib != null)
                    GameAudio.PlayPitched(GameAudio.Pick(GameAudio.Lib.bubbles), 0.7f, 0.85f + 0.6f * Mathf.Clamp01(StruggleMeter));
                GameFeel.Shake(0.12f);
            }
        }

        // Offline we're always live; networked, controls wait for the round to start. Never while
        // we're in the shark's jaws, out of the round, parked at a task, or have a menu / the results open.
        var match = MatchManager.Instance;
        bool live = (_offlineLocal || RoundLive) && !_eaten && !IsOut && !_taskLocked && !PauseMenu.IsOpen
                    && !(match != null && match.IsOver);
        if (live != _controlsLive)
            SetLocallyControlled(live);

        // Fish only (pellets are fish food): prompt when a pellet is in reach - unless we're next to a
        // task, where E joins it (or bites the turtle's rope) instead.
        bool taskOwnsE = NetworkedSequenceTask.LocalNearAnyTask || TangledTurtle.LocalAtRope || TrashMinigame.LocalNearAny
                        || FishGame.MinigameStation.LocalNearAny;
        if (_controlsLive && !IsSharkBody && !taskOwnsE && PelletInReach() != null)
            MatchHud.ShowPrompt($"Press {GameInput.Interact.Token} to eat");

        // E eats — unless we're next to a task, where E joins it instead (the task handles that press).
        if (_controlsLive && GameInput.Interact.WasPressedThisFrame() && !taskOwnsE)
        {
            var bite = PelletInReach(_offlineLocal ? 0f : remoteEatSlack);
            if (bite != null)
            {
                if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.pellet, 0.6f, 0.1f); // instant, on our own screen
                Vector3 at = bite.transform.position;
                WaterFx.BubbleBurst(at, 14, 0.12f, 1.6f, new Vector2(0.015f, 0.04f));
                WaterFx.Shockwave(at, 1.2f, 0.3f);
            }
            if (_offlineLocal) ServerEatNearestPellet(); // offline: eat directly (no Command/server)
            else CmdEat();
        }

        // A shark lunging past pushes the water, and us with it (never toward its jaws).
        if (_controlsLive && !IsSharkBody && TryGetComponent(out FishMotor wakeMotor))
        {
            Vector3 push = SharkAbilities.LungeWakeAt(transform.position, transform);
            if (push.sqrMagnitude > 0f) wakeMotor.SetVelocity(wakeMotor.Velocity + push * Time.deltaTime);
        }

        // Tell everyone when we blend into / out of a school, so their flock sims react to us too.
        if (!_offlineLocal && _flockBlend != null)
        {
            var flock = _flockBlend.ActiveFlock;
            byte blendFlock = flock != null ? (byte)(flock.NetId + 1) : (byte)0;
            if (blendFlock != _sentBlendFlock)
            {
                _sentBlendFlock = blendFlock;
                CmdSetBlendFlock(blendFlock);
            }
        }

        // F8 swaps this player between fish and shark (the server re-spawns us as the other; everyone
        // sees it). The server decides whether that's allowed. Offline there's no server, so we swap here.
        if (_controlsLive && Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame)
        {
            if (_offlineLocal) SwapBodyOffline();
            else CmdSwitchRole();
        }

        // Shift+H stops this body's hunger going down (and starts it again), for testing without starving.
        // The server keeps the stats, so a client asks it.
        var keys = Keyboard.current;
        if (_controlsLive && keys != null && keys.hKey.wasPressedThisFrame
            && (keys.leftShiftKey.isPressed || keys.rightShiftKey.isPressed) && TryGetComponent(out FishVitals v))
        {
            bool pause = !v.HungerPaused;
            if (_offlineLocal || isServer) v.SetHungerPaused(pause);
            else CmdPauseHunger(pause);
            MatchHud.Flash(pause ? "HUNGER PAUSED  (Shift+H to turn it back on)" : "HUNGER BACK ON", 2.5f);
        }
    }

    [Command]
    private void CmdPauseHunger(bool pause)
    {
        if (TryGetComponent(out FishVitals v)) v.SetHungerPaused(pause);
    }

    /// <summary>True for a body driven by the offline sandbox (no host or client running).</summary>
    public bool IsOfflineSandboxBody => _offlineLocal;

    // Offline sandbox F8: what the server does online - a fresh copy of the other body (fresh vitals)
    // in our place, and this one goes (its OnDestroy takes our detached camera with it).
    private void SwapBodyOffline()
    {
        if (!(NetworkManager.singleton is CustomNetworkManager nm)) return;
        FishRole next = IsSharkBody ? FishRole.Fish : FishRole.Shark;
        GameObject prefab = nm.PrefabFor(next);
        if (prefab == null) return;

        var body = Instantiate(prefab, transform.position, transform.rotation);
        if (body.TryGetComponent(out FishPlayer fp)) fp.Role = next; // before its Start sets up the view
        Destroy(gameObject);
    }

    // The spawn lands during the scene's first, very long frames; waiting a few more means "loaded" is
    // reported when this machine is actually rendering, which is also when its overlay starts fading.
    private System.Collections.IEnumerator ReportLoadedWhenSettled()
    {
        for (int i = 0; i < 5; i++) yield return null;
        CmdReportLoaded();
    }

    [Command]
    private void CmdReportLoaded()
    {
        ClientLoaded = true;
        ServerTryStartRound();
    }

    // Server validates that a pellet is actually in mouth range before consuming it.
    [Command]
    private void CmdEat() => ServerEatNearestPellet(isLocalPlayer ? 0f : remoteEatSlack);

    // Eat the nearest pellet in mouth range. Runs on the server for a networked player, or directly on
    // the offline sandbox body (FoodPellet.Consume is offline-capable).
    private void ServerEatNearestPellet(float extraReach = 0f)
    {
        if (IsSharkBody) return; // pellets are fish food; the shark eats fish
        var best = PelletInReach(extraReach);
        if (best != null)
            best.Consume(GetComponent<FishVitals>());
    }

    // The pellet a bite would take right now, or null. Shared by the eat itself and its prompt, so
    // "Press E to eat" only shows when E would actually eat.
    private FoodPellet PelletInReach(float extraReach = 0f)
    {
        Vector3 mouth = transform.position + transform.forward * mouthOffset;
        FoodPellet best = null;
        float reach = eatRange + extraReach;
        float bestSqr = reach * reach;
        foreach (var pellet in FoodPellet.All)
        {
            if (pellet == null || pellet.IsEaten) continue;
            float d = (pellet.transform.position - mouth).sqrMagnitude;
            if (d <= bestSqr) { bestSqr = d; best = pellet; }
        }
        return best;
    }

    [Command]
    private void CmdSetBlendFlock(byte blendFlock) => BlendFlock = blendFlock;

    // Our shark just devoured a flock fish locally; make it disappear for everyone else too.
    private void OnCaughtFlockFish(BoidsManager flock, int fishId)
    {
        if (flock == null) return;
        if (isServer)
        {
            FlockNetSync.ServerAnnounceEaten(flock.NetId, (ushort)fishId, netId); // host: already gone here
            if (TryGetComponent(out SharkAbilities shark)) shark.FeedFor(playerFish: false);
        }
        else CmdEatFlockFish(flock.NetId, (ushort)fishId);
    }

    // Our shark attacked or lunged: everyone else sees the swing and the dash's bubbles (we already did).
    [Command]
    private void CmdShowAttack(bool lunge) => RpcShowAttack(lunge);

    [ClientRpc(includeOwner = false)]
    private void RpcShowAttack(bool lunge)
    {
        if (TryGetComponent(out SharkAbilities shark)) shark.PlayAttackFx(lunge);
    }

    // Our shark sent a sonar pulse (it already saw what it caught): everyone else sees the pulse, and fish it
    // swept over are warned.
    [Command]
    private void CmdSonar() => RpcSonar();

    [ClientRpc(includeOwner = false)]
    private void RpcSonar()
    {
        if (!TryGetComponent(out SharkAbilities shark)) return;
        shark.PlaySonarFx();
        var me = NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
        if (me == null || me.IsSharkBody || me.IsOut) return;
        if ((me.transform.position - transform.position).sqrMagnitude <= shark.SonarRadius * shark.SonarRadius)
            MatchHud.Flash("SONAR! The shark sees fish that move - keep still", 2.5f);
    }

    [Command]
    private void CmdEatFlockFish(byte flock, ushort fishId) =>
        FlockNetSync.ServerEatRequest(flock, fishId, netIdentity);

    // Our shark bit something edible. Another player goes through the server (it checks the bite,
    // then everyone sees it); anything else is just eaten here.
    private void OnCaughtPrey(Edible prey)
    {
        if (prey == null) return;
        var victim = prey.GetComponentInParent<FishPlayer>();
        if (victim != null && victim != this) CmdEatPlayer(victim.netId);
        else if (TryGetComponent(out SharkAbilities shark)) prey.Devour(gameObject, shark.MouthAnchor);
    }

    [Command]
    private void CmdEatPlayer(uint victimNetId)
    {
        if (_eaten || !NetworkServer.spawned.TryGetValue(victimNetId, out var identity) ||
            !identity.TryGetComponent(out FishPlayer victim)) return;
        if (victim == this || victim._eaten || victim.IsOut || victim.TryGetComponent(out SharkAbilities _)) return; // only fish in the water
        if ((victim.transform.position - transform.position).sqrMagnitude > MaxBiteDistance * MaxBiteDistance) return;
        var match = MatchManager.Instance;
        if (match != null && match.IsOver) return;
        if (PreyOf(netId) != null) return; // one fish in the jaws at a time

        victim.ServerCatch(this);
    }

    // ---- Trawl net (WorldEvents): caught, we're hurt and carried along for a moment, then it drops us behind it ----

    /// <summary>Authority: the trawl net swept into us. Hurts (fish and shark alike) and tangles us for
    /// <paramref name="seconds"/>, carried at <paramref name="carry"/>; then we're dropped behind the net.</summary>
    // ---- Orcas (WorldEvents): a hit knocks the shark about, slows it right down, and shakes loose any fish it holds ----

    /// <summary>Server: an orca hit this shark - <paramref name="damage"/> (at zero it's stunned, FishVitals),
    /// shoved by <paramref name="push"/>, slowed to <paramref name="slowFactor"/> for <paramref name="slowSeconds"/>.</summary>
    public void ServerOrcaHit(float damage, float bleedSeconds, Vector3 push, float slowSeconds, float slowFactor)
    {
        if (!NetworkServer.active && !IsOffline) return;   // the server's (or, offline, this machine's) call
        if (TryGetComponent(out FishVitals vitals)) vitals.Damage(damage, bleedSeconds);
        if (NetworkServer.active) ServerReleasePrey();   // the fish in its jaws gets away
        if (IsOffline) OrcaHit(push, slowSeconds, slowFactor);
        else if (connectionToClient != null) TargetOrcaHit(connectionToClient, push, slowSeconds, slowFactor);
    }

    [TargetRpc]
    private void TargetOrcaHit(NetworkConnectionToClient target, Vector3 push, float slowSeconds, float slowFactor) =>
        OrcaHit(push, slowSeconds, slowFactor);

    // The machine driving this body.
    private void OrcaHit(Vector3 push, float slowSeconds, float slowFactor)
    {
        if (!TryGetComponent(out FishMotor motor)) return;
        motor.SetVelocity(push);
        motor.SlowFor(slowSeconds, slowFactor);
        MatchHud.Flash("HIT BY AN ORCA!", 1.5f);
        GameFeel.HitStop(0.08f, gameObject);
        GameFeel.Shake(0.9f);
        var lib = GameAudio.Lib;
        if (lib != null)
        {
            GameAudio.PlayPitched(GameAudio.Pick(lib.bites), 0.9f, 0.7f);
            GameAudio.Play(lib.rumble, 0.7f, 0.05f);
        }
    }

    /// <summary>Server: an orca's body ran into this shark (no bite). It's shoved by <paramref name="push"/>.</summary>
    public void ServerOrcaShove(Vector3 push)
    {
        if (!NetworkServer.active && !IsOffline) return;
        if (IsOffline) OrcaShove(push);
        else if (connectionToClient != null) TargetOrcaShove(connectionToClient, push);
    }

    [TargetRpc]
    private void TargetOrcaShove(NetworkConnectionToClient target, Vector3 push) => OrcaShove(push);

    // The machine driving this body: brought up to the push's speed that way (a shove, not a stack of them).
    private void OrcaShove(Vector3 push)
    {
        if (!TryGetComponent(out FishMotor motor)) return;
        Vector3 v = motor.Velocity, dir = push.normalized;
        float along = Vector3.Dot(v, dir);
        if (along < push.magnitude) motor.SetVelocity(v + dir * (push.magnitude - along));
    }

    public void ServerNetCaught(float damage, float seconds, Vector3 carry)
    {
        if (TryGetComponent(out FishVitals vitals)) vitals.Damage(damage);
        if (IsOffline) Entangled(seconds, carry);
        else if (connectionToClient != null) TargetEntangled(connectionToClient, seconds, carry);
    }

    [TargetRpc]
    private void TargetEntangled(NetworkConnectionToClient target, float seconds, Vector3 carry) => Entangled(seconds, carry);

    // The machine driving this body.
    private void Entangled(float seconds, Vector3 carry)
    {
        if (!TryGetComponent(out FishMotor motor)) return;
        motor.Entangle(seconds, carry);
        if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.netCatch, 0.9f, 0.05f);
        MatchHud.Flash(IsSharkBody ? "CAUGHT IN THE NET!" : "CAUGHT IN THE NET! You're hurt", 2.5f);
        GameFeel.Shake(0.55f);
        StartCoroutine(DropBehindNet(seconds, carry));
    }

    private System.Collections.IEnumerator DropBehindNet(float seconds, Vector3 carry)
    {
        yield return new WaitForSeconds(seconds);
        if (IsOut || _eaten || carry.sqrMagnitude < 1e-4f) yield break;
        // The net sweeps on; we slip out under its back.
        Vector3 p = transform.position - carry.normalized * 3.5f + Vector3.down * 0.5f;
        p = AboveSeabed(p);
        transform.position = p;
        if (TryGetComponent(out Rigidbody rb)) rb.position = p;
    }

    /// <summary>Authority: a jellyfish stung us (fish and shark alike): hurt, and slowed for a moment.</summary>
    public void ServerStung(float damage, float slowSeconds, float slowFactor)
    {
        if (TryGetComponent(out FishVitals vitals)) vitals.Damage(damage, 6f);
        if (IsOffline) Stung(slowSeconds, slowFactor);
        else if (connectionToClient != null) TargetStung(connectionToClient, slowSeconds, slowFactor);
    }

    [TargetRpc]
    private void TargetStung(NetworkConnectionToClient target, float seconds, float factor) => Stung(seconds, factor);

    private void Stung(float seconds, float factor)
    {
        if (TryGetComponent(out FishMotor motor)) motor.SlowFor(seconds, factor);
        if (GameAudio.Lib != null)
        {
            GameAudio.Play(GameAudio.Lib.sting, 0.8f, 0.05f);
            GameAudio.Play(GameAudio.Lib.stingHit, 0.6f, 0.05f);
        }
        MatchHud.Flash("STUNG BY A JELLYFISH!", 1.8f);
        GameFeel.Shake(0.3f);
    }

    // ---- Ghost hint: an eaten or dead fish can, once a round, show the shark to the fish still in the water ----

    [Header("Ghost hint")]
    [Tooltip("How long the living fish see the shark (through rocks and fog) when a ghost reveals it.")]
    [SerializeField] float ghostHintSeconds = 3f;
    // ---- hiding in the sand (FishGame.SandHide drives it on the fish's own machine) ----
    [SyncVar] private bool _buried;
    /// <summary>Buried in the sand: the shark can't see or lock this fish unless it hears it.</summary>
    public bool IsBuried => _buried;

    /// <summary>Local fish: bury / unbury (offline it's set straight away).</summary>
    public void SetBuried(bool buried)
    {
        if (IsOffline) _buried = buried;
        else if (_buried != buried) CmdSetBuried(buried);
    }

    [Command] private void CmdSetBuried(bool buried) => _buried = buried;

    /// <summary>Local fish: a noise the shark can hear (a twitch in the sand) - a ripple where we are.</summary>
    public void MakeNoise(float error)
    {
        if (IsOffline) FishGame.SharkTargeting.HearNoise(transform.position, error, gameObject);
        else CmdNoise(error);
    }

    [Command] private void CmdNoise(float error) => RpcNoise(transform.position, Mathf.Clamp(error, 0f, 10f));
    [ClientRpc] private void RpcNoise(Vector3 at, float error) => FishGame.SharkTargeting.HearNoise(at, error, gameObject);

    // ---- Reef Pulse: the fish team's one sonar wave a round (FishGame.ReefPulse decides and draws it) ----

    /// <summary>Local fish: ask the host for the team's Reef Pulse (offline it goes off here).</summary>
    public void RequestReefPulse()
    {
        if (IsOffline) FishGame.ReefPulse.ServerActivate(this);
        else CmdReefPulse();
    }

    [Command] private void CmdReefPulse() => FishGame.ReefPulse.ServerActivate(this);

    /// <summary>Server: tell every machine the wave went off from <paramref name="origin"/> (all the shark gets).</summary>
    [Server] public void ServerReefPulseWave(Vector3 origin, double at, string by) => RpcReefPulseWave(origin, at, by);

    [ClientRpc] private void RpcReefPulseWave(Vector3 origin, double at, string by) =>
        FishGame.ReefPulse.ShowWave(origin, at, by, this);

    /// <summary>Server: send this fish - and only its own connection - where the tasks are.</summary>
    [Server]
    public void ServerReefPulseTasks(FishGame.ReefPulse.Spot[] spots, Vector3 origin, double at)
    {
        if (connectionToClient == null || IsSharkBody || IsOut) return;   // never to the shark or a ghost
        TargetReefPulseTasks(connectionToClient, spots, origin, at);
    }

    [TargetRpc] private void TargetReefPulseTasks(NetworkConnectionToClient target, FishGame.ReefPulse.Spot[] spots, Vector3 origin, double at) =>
        FishGame.ReefPulse.ShowTasks(spots, origin, at);

    /// <summary>Server: this fish's pulse was turned down (another fish beat it to it).</summary>
    [Server]
    public void ServerReefPulseRefused(string why)
    {
        if (connectionToClient != null) TargetReefPulseRefused(connectionToClient, why);
    }

    [TargetRpc] private void TargetReefPulseRefused(NetworkConnectionToClient target, string why) =>
        MatchHud.Flash(why.ToUpperInvariant(), 1.8f);

    // ---- Fish skills: what the host dealt this fish (FishGame.FishSkills decides; only this fish is told) ----

    /// <summary>Host only: this fish's skill and passive for the round, and the state of the skill.</summary>
    [System.NonSerialized] public FishGame.FishSkill ServerSkill;
    [System.NonSerialized] public FishGame.FishPassive ServerPassive;
    [System.NonSerialized] public int ServerSkillCharges;
    [System.NonSerialized] public float ServerSkillReadyAt;

    /// <summary>Local fish pressed the skill key (offline it is used here).</summary>
    public void RequestUseSkill()
    {
        if (IsOffline) FishGame.FishSkills.ServerUse(this);
        else CmdUseSkill();
    }

    [Command] private void CmdUseSkill() => FishGame.FishSkills.ServerUse(this);

    /// <summary>Host only: Time.time when this ghost can act again (ghost actions share one team pool).</summary>
    [System.NonSerialized] public float ServerGhostReadyAt;

    /// <summary>A ghost spends a pool charge on an action (<see cref="FishGame.FishSkills.GhostAct"/>), from where its camera is.</summary>
    public void RequestGhostAct(byte act, Vector3 at, Vector3 forward)
    {
        if (!IsOffline) CmdGhostAct(act, at, forward);
    }

    [Command] private void CmdGhostAct(byte act, Vector3 at, Vector3 forward) => FishGame.FishSkills.ServerGhostAct(this, act, at, forward);

    /// <summary>Server: tell this fish - and only its own connection - what it was dealt.</summary>
    [Server]
    public void ServerSkillDealt(FishGame.FishSkill skill, FishGame.FishPassive passive, int charges)
    {
        if (connectionToClient != null) TargetSkillDealt(connectionToClient, (byte)skill, (byte)passive, charges);
    }

    [TargetRpc] private void TargetSkillDealt(NetworkConnectionToClient target, byte skill, byte passive, int charges) =>
        FishGame.FishSkills.OnDealt((FishGame.FishSkill)skill, (FishGame.FishPassive)passive, charges);

    /// <summary>Server: how the skill stands after a use (<paramref name="refused"/> non-empty: it was turned down).</summary>
    [Server]
    public void ServerSkillState(int charges, float cooldownLeft, string refused)
    {
        if (connectionToClient != null) TargetSkillState(connectionToClient, charges, cooldownLeft, refused);
    }

    [TargetRpc] private void TargetSkillState(NetworkConnectionToClient target, int charges, float cooldownLeft, string refused)
    {
        FishGame.FishSkills.OnState(charges, cooldownLeft);
        if (!string.IsNullOrEmpty(refused)) MatchHud.Flash(refused.ToUpperInvariant(), 1.4f);
    }

    /// <summary>Host only: until when (Time.time) a bite on this fish only grazes it (the Harden skill).</summary>
    [System.NonSerialized] public float ServerHardenUntil;

    [Server] public void ServerSkillSurge(float seconds, float factor)
    {
        if (connectionToClient != null) TargetSkillSurge(connectionToClient, seconds, factor);
    }
    [TargetRpc] private void TargetSkillSurge(NetworkConnectionToClient target, float seconds, float factor)
    {
        if (TryGetComponent(out FishMotor motor)) motor.SurgeFor(seconds, factor);
    }

    [Server] public void ServerSkillHush(Vector3 at, float radius, float seconds)
    {
        if (connectionToClient != null) TargetSkillHush(connectionToClient, at, radius, seconds);
    }
    [TargetRpc] private void TargetSkillHush(NetworkConnectionToClient target, Vector3 at, float radius, float seconds) =>
        FishGame.SkillClouds.Hush(at, radius, seconds);

    /// <summary>Server: an ink cloud for everyone (the shark sees it too).</summary>
    [Server] public void ServerSkillMurk(Vector3 at, float radius, float seconds) => RpcSkillMurk(at, radius, seconds);
    [ClientRpc] private void RpcSkillMurk(Vector3 at, float radius, float seconds) =>
        FishGame.SkillClouds.Murk(at, radius, seconds);

    /// <summary>Host only: until when (Time.time) this fish's Listen skill shows it the ripples the shark gets.</summary>
    [System.NonSerialized] public float ServerListenUntil;

    [Server] public void ServerSkillSurvey(FishGame.ReefPulse.Spot[] spots, float seconds)
    {
        if (connectionToClient != null) TargetSkillSurvey(connectionToClient, spots, seconds);
    }
    [TargetRpc] private void TargetSkillSurvey(NetworkConnectionToClient target, FishGame.ReefPulse.Spot[] spots, float seconds) =>
        FishGame.ReefPulse.ShowTasksNow(spots, seconds);

    [Server] public void ServerSkillSweep(float seconds)
    {
        if (connectionToClient != null) TargetSkillSweep(connectionToClient, seconds);
    }
    [TargetRpc] private void TargetSkillSweep(NetworkConnectionToClient target, float seconds) =>
        FishGame.FishAllies.SweepSharks(seconds);

    [Server] public void ServerSkillShoal(float seconds)
    {
        if (connectionToClient != null) TargetSkillShoal(connectionToClient, seconds);
    }
    [TargetRpc] private void TargetSkillShoal(NetworkConnectionToClient target, float seconds) =>
        FishGame.FishAllies.ShoalLocal(seconds);

    [Server] public void ServerSkillRipple(Vector3 at, string who)
    {
        if (connectionToClient != null) TargetSkillRipple(connectionToClient, at, who);
    }
    [TargetRpc] private void TargetSkillRipple(NetworkConnectionToClient target, Vector3 at, string who) =>
        FishGame.FishAllies.ListenRipple(at, who);

    [Server] public void ServerSkillNote(string text)
    {
        if (connectionToClient != null) TargetSkillNote(connectionToClient, text);
    }
    [TargetRpc] private void TargetSkillNote(NetworkConnectionToClient target, string text) =>
        MatchHud.Flash(text.ToUpperInvariant(), 2f);

    /// <summary>Every machine: a ghost revealed this shark to the fish - for how long, and who did it.</summary>
    public static event System.Action<FishPlayer, float, string> GhostRevealed;

    /// <summary>Local player: eaten or dead, the round still on, and the team's ghost pool can pay for the hint.</summary>
    public bool CanGhostHint
    {
        get
        {
            var match = MatchManager.Instance;
            return (Outcome == PlayerOutcome.Eaten || Outcome == PlayerOutcome.Died) &&
                   match != null && match.RoundRunning && !IsOffline && match.GhostPool >= FishGame.FishSkills.ShowSharkCost;
        }
    }

    /// <summary>Local ghost: use the hint (costs <see cref="FishGame.FishSkills.ShowSharkCost"/> pool charges).</summary>
    public void RequestGhostHint()
    {
        if (CanGhostHint) CmdGhostHint();
    }

    [Command]
    private void CmdGhostHint()
    {
        var match = MatchManager.Instance;
        if ((Outcome != PlayerOutcome.Eaten && Outcome != PlayerOutcome.Died) || match == null || !match.RoundRunning) return;
        if (Time.time < ServerGhostReadyAt || !match.ServerSpendGhost(FishGame.FishSkills.ShowSharkCost)) return;
        ServerGhostReadyAt = Time.time + FishGame.FishSkills.GhostCooldown * 0.9f;
        foreach (var fp in s_All)
            if (fp != null && fp.netId != 0 && fp.IsSharkBody && !fp.IsOut)
                fp.RpcGhostRevealed(ghostHintSeconds, PlayerName);
    }

    [ClientRpc]
    private void RpcGhostRevealed(float seconds, string by) => GhostRevealed?.Invoke(this, seconds, by);

    // Our shark's bite caught nothing but passed close to a player fish: the host grazes it.
    private void OnGrazedPrey(Edible prey)
    {
        var victim = prey != null ? prey.GetComponentInParent<FishPlayer>() : null;
        if (victim != null && victim != this) CmdGrazePlayer(victim.netId);
    }

    [Command]
    private void CmdGrazePlayer(uint victimNetId)
    {
        if (_eaten || Time.time < _nextGrazeTime || !NetworkServer.spawned.TryGetValue(victimNetId, out var identity) ||
            !identity.TryGetComponent(out FishPlayer victim)) return;
        if (victim == this || victim._eaten || victim.IsOut || victim.TryGetComponent(out SharkAbilities _)) return;
        if (!TryGetComponent(out SharkAbilities jaws)) return;
        if ((victim.transform.position - transform.position).sqrMagnitude > MaxBiteDistance * MaxBiteDistance) return;
        var match = MatchManager.Instance;
        if (match != null && match.IsOver) return;
        if (PreyOf(netId) != null) return;
        _nextGrazeTime = Time.time + 0.4f; // at most once per bite (the quick bite's cooldown is 0.6 s)

        victim.ServerGraze(jaws.GrazeDamage, jaws.GrazeWoundSeconds);
    }

    /// <summary>Server: the shark's teeth raked us. Hurt and bleeding (never killed outright), and too weak to
    /// tear free if it catches us before the wound closes.</summary>
    [Server]
    private void ServerGraze(float damage, float woundSeconds)
    {
        if (ServerPassive == FishGame.FishPassive.Tough) { damage *= 0.8f; woundSeconds *= 0.8f; }   // Tough Hide
        if (TryGetComponent(out FishVitals vitals))
            vitals.Damage(Mathf.Max(0.01f, Mathf.Min(damage, vitals.Health - breakFreeMinHealth)), woundSeconds);
        _woundedUntil = NetworkTime.time + woundSeconds;
        RpcGrazed(BloodInWater.SeedFor((int)netId, Random.Range(1, int.MaxValue)));
    }

    // Everyone: a puff of blood where the teeth caught us. We get told we're wounded.
    [ClientRpc]
    private void RpcGrazed(int bloodSeed)
    {
        BloodInWater.Spill(transform.position, null, bloodSeed);
        var lib = GameAudio.Lib;
        if (lib != null) GameAudio.PlayAt(lib.graze, transform.position, 0.9f, 30f);
        if (isLocalPlayer)
        {
            MatchHud.Flash("GRAZED! You're bleeding - one more bite and you can't break free", 3f);
            GameFeel.HitStop(0.06f, gameObject);
            GameFeel.Shake(0.45f);
        }
    }

    // ---- Caught: the shark shakes us while we mash to break free; then we're swallowed or we tear loose ----

    /// <summary>The fish this shark is holding, if any (server).</summary>
    private static FishPlayer PreyOf(uint sharkNetId)
    {
        foreach (var fp in s_All)
            if (fp != null && fp._heldBy == sharkNetId) return fp;
        return null;
    }

    [Server]
    private void ServerCatch(FishPlayer shark)
    {
        // Hardened (the Harden skill): the bite only grazes.
        if (Time.time < ServerHardenUntil && shark.TryGetComponent(out SharkAbilities hardJaws))
        {
            ServerGraze(hardJaws.GrazeDamage, hardJaws.GrazeWoundSeconds);
            return;
        }
        _eaten = true;
        _heldBy = shark.netId;
        _struggle = 0f;
        _lastStrugglePress = 0f;
        // Still wounded from a graze: too weak to tear free, and swallowed quickly.
        _noEscape = NetworkTime.time < _woundedUntil;
        _swallowAt = NetworkTime.time + (_noEscape ? woundedSwallowSeconds : struggleSeconds);
        // The host picks the blood's seed and hands it to everyone, so every player sees the same cloud.
        RpcCaught(shark.netIdentity, BloodInWater.SeedFor((int)netId, (int)shark.netId), _swallowAt);
    }

    /// <summary>
    /// Everyone: this fish was caught by <paramref name="shark"/>. Its control and position syncing stop, it's
    /// pulled into the jaws and the shark starts shaking it. The victim watches from behind the shark and
    /// mashes to break free before <paramref name="swallowAt"/>.
    /// </summary>
    [ClientRpc]
    private void RpcCaught(NetworkIdentity shark, int bloodSeed, double swallowAt)
    {
        _eaten = true;
        _inJaws = true;
        _swallowAt = swallowAt;
        SetLocallyControlled(false);
        if (TryGetComponent(out NetworkTransformBase netTransform)) netTransform.enabled = false; // the jaws move us now

        var jaws = shark != null ? shark.GetComponent<SharkAbilities>() : null;
        if (!TryGetComponent(out Edible edible)) edible = gameObject.AddComponent<Edible>();
        edible.Devour(shark != null ? shark.gameObject : null, jaws != null ? jaws.MouthAnchor : null, despawn: false, bloodSeed);
        if (jaws != null) jaws.SetHolding(true);
        var lib = GameAudio.Lib;
        if (lib != null) GameAudio.PlayAt(lib.scream, transform.position, 0.8f, 30f, 0.1f);
        // The shark's own player already felt the bite land (SharkAbilities); everyone else sees the jaws freeze on it.
        if (shark != null && !shark.isLocalPlayer) GameFeel.HitStop(0.09f, shark.gameObject, gameObject);

        if (isLocalPlayer && shark != null)
        {
            var orbit = LocalOrbit();
            if (orbit != null) orbit.Spectate(shark.transform);
            GameFeel.Shake(0.8f);
            MatchHud.HurtFlash(0.9f);
        }
    }

    // A press of the break-free button. The meter drains on its own (ServerStruggleTick), faster the weaker we are.
    [Command]
    private void CmdStruggle()
    {
        if (_heldBy == 0 || _noEscape || Time.unscaledTime - _lastStrugglePress < MinStruggleGap) return;
        _lastStrugglePress = Time.unscaledTime;
        _struggle = Mathf.Min(1f, _struggle + struggleGainPerPress);
        if (_struggle >= 1f) ServerBreakFree(hurt: true);
    }

    [Server]
    private void ServerStruggleTick()
    {
        var shark = Holder();
        if (shark == null) { ServerBreakFree(hurt: false); return; } // the shark left the game
        _struggle = Mathf.Max(0f, _struggle - StruggleHoldRate * struggleGainPerPress * Time.deltaTime);
        if (NetworkTime.time >= _swallowAt) ServerSwallow(shark);
    }

    private FishPlayer Holder()
    {
        if (_heldBy == 0) return null;
        var spawned = NetworkServer.active ? NetworkServer.spawned : NetworkClient.spawned;
        return spawned.TryGetValue(_heldBy, out var id) && id != null ? id.GetComponent<FishPlayer>() : null;
    }

    /// <summary>Server: let go of whatever this shark holds (it's leaving the game or changing body).</summary>
    public void ServerReleasePrey()
    {
        var prey = PreyOf(netId);
        if (prey != null) prey.ServerBreakFree(hurt: false);
    }

    // Time's up: the shark swallows. Out of the round.
    [Server]
    private void ServerSwallow(FishPlayer shark)
    {
        _heldBy = 0;
        _struggle = 0f;
        _noEscape = false;
        RpcSwallowed(shark.netIdentity);
        if (shark.TryGetComponent(out SharkAbilities jaws)) jaws.FeedFor(playerFish: true);
        // Out of the round: they watch from here on (no respawn), and it may have been the last fish.
        if (MatchManager.Instance != null) MatchManager.Instance.ServerSetOutcome(this, PlayerOutcome.Eaten);
    }

    [ClientRpc]
    private void RpcSwallowed(NetworkIdentity shark)
    {
        _inJaws = false;
        var jaws = shark != null ? shark.GetComponent<SharkAbilities>() : null;
        if (jaws != null)
        {
            jaws.SetHolding(false);
            jaws.PlayDevour(); // the violent gulp
        }
        var lib = GameAudio.Lib;
        if (lib != null) GameAudio.PlayAt(lib.devour, transform.position, 1f, 35f);
        if (shark != null && shark.isLocalPlayer) GameFeel.Shake(0.55f);
        if (isLocalPlayer)
        {
            GameFeel.Shake(0.6f);
            MatchHud.HurtFlash(1f);
        }
        // Once it's swallowed the body goes, so it doesn't ride in the shark's jaws for the rest of the round.
        StartCoroutine(VanishAfter(SwallowSeconds, leaveJaws: true));
    }

    // Mashed hard enough (or the shark is gone): out of the jaws, hurt and bleeding, flung clear.
    [Server]
    private void ServerBreakFree(bool hurt)
    {
        var shark = Holder();
        _heldBy = 0;
        // the shark is dazed: the same stunned state as running out of health, just shorter
        if (shark != null && shark.TryGetComponent(out FishVitals sharkVitals)) sharkVitals.Daze(sharkStunSeconds);
        _struggle = 0f;
        _noEscape = false;

        if (hurt && TryGetComponent(out FishVitals vitals))
        {
            // Hurts, and bleeds (any damage starts the bleeding), but never kills by itself.
            float damage = Mathf.Min(breakFreeDamage, Mathf.Max(0f, vitals.Health - breakFreeMinHealth));
            vitals.Damage(Mathf.Max(damage, 0.01f));
        }

        // Out to one side of the jaws, a little forward and up, so it isn't bitten again straight away.
        Vector3 fling = Vector3.up * 0.2f;
        if (shark != null)
        {
            Transform t = shark.transform;
            float side = Random.value < 0.5f ? -1f : 1f;
            fling = (t.right * side + t.forward * 0.5f + Vector3.up * 0.25f).normalized;
        }
        fling *= breakFreeSpeed;

        // Out of the shark's hierarchy now, on the server too: it may be destroyed this very frame.
        LeaveJaws(shark != null ? shark.netIdentity : null, fling);
        RpcBrokeFree(shark != null ? shark.netIdentity : null, fling);
    }

    [ClientRpc]
    private void RpcBrokeFree(NetworkIdentity shark, Vector3 fling) => LeaveJaws(shark, fling);

    // Every machine (twice on the host, so it's safe to repeat): out of the jaws and swimming again.
    private void LeaveJaws(NetworkIdentity shark, Vector3 fling)
    {
        bool wasInJaws = _inJaws;
        _inJaws = false;
        _eaten = false;

        var jaws = shark != null ? shark.GetComponent<SharkAbilities>() : null;
        if (jaws != null)
        {
            jaws.SetHolding(false);
            jaws.Stun(sharkStunSeconds);
        }
        if (wasInJaws && GameAudio.Lib != null)
        {
            GameAudio.PlayAt(GameAudio.Lib.breakFree, transform.position, 0.9f, 30f);
            GameAudio.PlayAt(GameAudio.Pick(GameAudio.Lib.bubbles), transform.position, 0.8f, 25f);
        }
        if (wasInJaws)
        {
            // Tearing loose: a ring of bubbles and the water buckling around the jaws.
            Vector3 at = jaws != null && jaws.MouthAnchor != null ? jaws.MouthAnchor.position : transform.position;
            WaterFx.BubbleBurst(at, 40, 0.5f, 4f, new Vector2(0.03f, 0.09f));
            WaterFx.Shockwave(at, 6f, 0.45f);
            if (shark != null && shark.isLocalPlayer) GameFeel.Shake(0.3f);
        }
        if (!TryGetComponent(out Edible edible) || !edible.IsEaten) return; // already out
        edible.Release();
        if (TryGetComponent(out NetworkTransformBase netTransform)) netTransform.enabled = true;

        if (!isLocalPlayer || !wasInJaws) return;
        // We drive this body: pop clear of the teeth and shoot away; Update puts the controls back. Out and a
        // little up, never down - and never left under the seabed: shaking its catch on the bottom, the shark's
        // head (and our body with it) can be dragged into the sand, whose surface only stops things from above.
        Vector3 dir = fling.sqrMagnitude > 1e-4f ? fling.normalized : Vector3.up;
        if (dir.y < 0.3f) { dir.y = 0.3f; dir.Normalize(); }
        fling = dir * fling.magnitude;
        Vector3 from = jaws != null && jaws.MouthAnchor != null ? jaws.MouthAnchor.position : transform.position;
        transform.position = AboveSeabed(from + dir * 1.5f);
        transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
        if (TryGetComponent(out Rigidbody rb))
        {
            rb.position = transform.position;
            rb.rotation = transform.rotation;
        }
        SetLocallyControlled(true);
        var orbit = LocalOrbit();
        if (orbit != null) orbit.SetTarget(transform);
        // The motor owns the velocity, so the burst out of the jaws is a short dash, not a push.
        if (TryGetComponent(out FishMotor motor)) motor.BeginDash(fling.magnitude, 0.45f, 0.4f);
        // A beat of stillness, then the burst: a white pop, the view punching out, the body stretching away.
        GameFeel.HitStop(0.07f, gameObject);
        GameFeel.Shake(0.5f);
        GameFeel.FovKick(10f);
        MatchHud.WhiteFlash(0.5f);
    }

    // ---- Never under the seabed ----

    // Its mesh surface only stops things coming from above: a body that ends up beneath it (released from the
    // jaws inside the sand, a dash clipping through) would just sink out of the world. Put it back on top.
    private void KeepAboveSeabed()
    {
        // The body, not the pivot: a fish's pivot sits under its body (0.4 m below the middle of its capsule),
        // so swimming along the bottom it's in the sand while the fish is fine. Under the world means all of
        // it is below the seabed - and still is a moment later, not just for one physics step.
        Vector3 p = transform.position;
        Bounds body = TryGetComponent(out Collider solid) ? solid.bounds : new Bounds(p, Vector3.one * 0.4f);
        bool under = !WaterFx.GroundBelow(body.center)
                     && WaterFx.SeabedHeight(body.center, out float ground)      // (none: off the edge, not under it)
                     && body.max.y < ground - 0.05f;
        if (!under) { _underSince = -1f; return; }
        if (_underSince < 0f) _underSince = Time.time;
        if (Time.time - _underSince < 0.3f) return;
        _underSince = -1f;

        Vector3 safe = AboveSeabed(p);
        transform.position = safe;
        if (TryGetComponent(out Rigidbody rb))
        {
            rb.position = safe;
            if (!rb.isKinematic) rb.linearVelocity = Vector3.zero;
        }
        if (TryGetComponent(out FishMotor motor)) motor.SetVelocity(Vector3.zero);
        Debug.Log($"[FishPlayer] {name} was under the seabed at {p}; moved back on top ({safe}).");
    }

    // The point, lifted clear of the seabed by the body's own height if it's below it.
    private Vector3 AboveSeabed(Vector3 p)
    {
        if (!WaterFx.SeabedHeight(p, out float ground)) return p;
        float clearance = 0.5f;
        if (TryGetComponent(out Collider body)) clearance += body.bounds.extents.y;
        if (p.y < ground + clearance) p.y = ground + clearance;
        return p;
    }

    // ---- Out of the round ----

    private void OnOutcomeChanged(PlayerOutcome _, PlayerOutcome now) => ApplyOutcome(now);

    /// <summary>
    /// Every machine: this player is out. An escaped fish is simply gone from the reef; a dead one lingers a
    /// moment first; an eaten one is handled by the swallow (RpcSwallowed). Our own player starts spectating.
    /// </summary>
    private void ApplyOutcome(PlayerOutcome outcome)
    {
        if (outcome == PlayerOutcome.Alive) return;
        SetLocallyControlled(false);

        if (outcome == PlayerOutcome.Escaped) Vanish();
        else if (outcome == PlayerOutcome.Died) StartCoroutine(VanishAfter(DeadBodySeconds, leaveJaws: false));

        if (isLocalPlayer) StartSpectating();
    }

    private void StartSpectating()
    {
        var orbit = LocalOrbit();
        if (orbit == null) return;
        if (!orbit.TryGetComponent(out Spectator spectator)) spectator = orbit.gameObject.AddComponent<Spectator>();
        spectator.Begin(this, orbit, _vision);
    }

    private FishOrbitCamera LocalOrbit()
    {
        var orbit = camera != null ? camera.GetComponent<FishOrbitCamera>() : null;
        if (orbit == null && Camera.main != null) orbit = Camera.main.GetComponent<FishOrbitCamera>();
        return orbit;
    }

    private System.Collections.IEnumerator VanishAfter(float seconds, bool leaveJaws)
    {
        yield return new WaitForSeconds(seconds);
        if (leaveJaws) transform.SetParent(null, true);
        Vanish();
    }

    // Hidden and inert for the rest of the round (the object stays: it's this player's connection and
    // carries their camera). Nothing can see, bite, push or be pushed by it.
    private void Vanish()
    {
        foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>(true)) c.enabled = false;
        foreach (var p in GetComponentsInChildren<VegetationPusher>(true)) p.enabled = false;
        if (TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
    }

    // ---- Networked comms task relays (the task is server-owned, so its client code routes
    //      Commands through us, the local player, which has authority). ----

    [Command]
    public void CmdJoinSequenceTask(uint taskNetId)
    {
        if (NetworkServer.spawned.TryGetValue(taskNetId, out var id) &&
            id.TryGetComponent(out NetworkedSequenceTask task))
            task.ServerJoin(this);
    }

    [Command]
    public void CmdLeaveSequenceTask(uint taskNetId)
    {
        if (NetworkServer.spawned.TryGetValue(taskNetId, out var id) &&
            id.TryGetComponent(out NetworkedSequenceTask task))
            task.ServerLeave(this);
    }

    [Command]
    public void CmdSubmitSequence(uint taskNetId, int[] dirs)
    {
        if (NetworkServer.spawned.TryGetValue(taskNetId, out var id) &&
            id.TryGetComponent(out NetworkedSequenceTask task))
            task.ServerSubmit(this, dirs);
    }

    [Command]
    public void CmdResetSequenceTask(uint taskNetId)
    {
        if (NetworkServer.spawned.TryGetValue(taskNetId, out var id) &&
            id.TryGetComponent(out NetworkedSequenceTask task))
            task.ServerResetForTesting();
    }

    /// <summary>Shift + F6 (WorldEvents): ask the host to call the orcas in now.</summary>
    [Command]
    public void CmdSummonOrcas() => FishGame.WorldEvents.ServerSummonOrcas();

    [Command]
    private void CmdSwitchRole()
    {
        if (NetworkManager.singleton is CustomNetworkManager nm)
            nm.ServerSwitchRole(connectionToClient);
    }

    public override void OnStopLocalPlayer()
    {
        base.OnStopLocalPlayer();

        if (TryGetComponent(out SharkAbilities shark))
        {
            shark.CaughtFlockFish -= OnCaughtFlockFish;
            shark.CaughtPrey -= OnCaughtPrey;
            shark.GrazedPrey -= OnGrazedPrey;
            shark.Attacked -= CmdShowAttack;
            shark.Sonared -= CmdSonar;
        }

        // The camera was detached from this fish, so it won't be destroyed with us. Clean it up.
        if (camera != null)
            Destroy(camera);
    }
    private void OnDestroy()
    {
        s_All.Remove(this);
        // Gone while in the jaws (left the game): the shark stops shaking nothing.
        if (_inJaws && Holder() is FishPlayer holder && holder.TryGetComponent(out SharkAbilities jaws))
            jaws.SetHolding(false);
        // An offline-sandbox body detached its camera to follow it (PrepareLocalControl) and never gets
        // OnStopLocalPlayer - e.g. when it's removed so F9 can host - so take the camera with us.
        if (_offlineLocal && camera != null) Destroy(camera);
    }

    void OnDisable()
    {
        Debug.Log($"{gameObject.name} was disabled.", this);
        Debug.Log(System.Environment.StackTrace);
    }
}
