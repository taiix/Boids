using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// A killer whale hunting the shark (the orca world event, <see cref="WorldEvents"/>). They hunt as a pod
    /// that takes turns: between attacks each stalks round the shark at a spot of its own - its own distance and
    /// depth, well apart from the other's - drifting round, weaving, now and then moving to another. One attacks
    /// at a time, mostly turn and turn about, each run coming in from a different way to the last (sometimes
    /// from below); only now and then (<see cref="pincerChance"/>) do they come at it together, from opposite
    /// sides. An attack run is a committed charge - faster than the shark can swim, but turning badly - that
    /// ends in a lunging bite or a bite-and-shake if it gets its nose to the shark; a shark that dodges aside as
    /// it comes past gets the tail instead (a slap to that side), one that boosts away makes it miss, and the
    /// orca peels off. Some runs (<see cref="whipChance"/>) are a tail whip instead: it sweeps past the shark,
    /// rolls onto its side and whips its flukes across into it - less of a wound than a bite, but it sends the
    /// shark flying and slows it right down for a while. A hit hurts the shark, shoves it, slows it and shakes
    /// loose any fish in its jaws (<see cref="FishPlayer.ServerOrcaHit"/>). Once the shark is out cold they
    /// circle it until it comes round, and give it a moment before they start again. Fish they ignore.
    ///
    /// The server (or this machine, offline) swims them; everyone else follows the NetworkTransform. Every
    /// machine animates its own copy: the swim cycle at the pace they're going, the body bending into turns,
    /// and the attacks (announced by <see cref="_attackSeq"/>).
    /// </summary>
    [RequireComponent(typeof(NetworkIdentity))]
    public class OrcaHunter : NetworkBehaviour
    {
        public enum Attack : byte { Bite, RollBite, TailSlapLeft, TailSlapRight, TailWhipLeft, TailWhipRight }

        public static readonly List<OrcaHunter> All = new List<OrcaHunter>();

        [Header("Model (set by FishGame > Build Orca Assets)")]
        [SerializeField] Animator animator;
        [Tooltip("Bent into its turns: from the middle of the body back to the tail.")]
        [SerializeField] Transform[] tail;
        [Tooltip("Bent into its turns: from the middle of the body forward to the head.")]
        [SerializeField] Transform[] front;
        [Tooltip("Nose to tail (metres) at the size it's drawn.")]
        [SerializeField] float bodyLength = 6f;

        [Header("Speeds (m/s; the shark cruises at 6, boosts at 11)")]
        [SerializeField] float cruiseSpeed = 8.5f;
        [Tooltip("Catching up when it's well behind.")]
        [SerializeField] float chaseSpeed = 10.5f;
        [Tooltip("An attack run.")]
        [SerializeField] float chargeSpeed = 14f;
        [SerializeField] float circleSpeed = 6f;
        [SerializeField] float leaveSpeed = 9f;

        [Header("Turning (degrees a second)")]
        [SerializeField] float turnRate = 75f;
        [Tooltip("Mid-charge it's committed: it can barely turn - dodging aside makes it miss.")]
        [SerializeField] float chargeTurnRate = 34f;

        [Header("Hunting")]
        [Tooltip("It starts an attack run from this far out (metres).")]
        [SerializeField] float attackRange = 22f;
        [Tooltip("How far its strike reaches from its nose to the shark's body (metres).")]
        [SerializeField] float strikeReach = 3.2f;
        [Tooltip("Longest an attack run lasts before it gives up (seconds).")]
        [SerializeField] float chargeSeconds = 3f;
        [Tooltip("Seconds from one attack to the next, by either orca - they take turns (min - max).")]
        [SerializeField] Vector2 attackGap = new Vector2(4.5f, 8f);
        [Tooltip("Chance the next attack is both orcas at once, from opposite sides (else one at a time).")]
        [Range(0f, 1f)][SerializeField] float pincerChance = 0.15f;
        [Tooltip("Chance an attack run is a tail whip as it sweeps past, rather than a bite.")]
        [Range(0f, 1f)][SerializeField] float whipChance = 0.35f;
        [Tooltip("Seconds it peels off for after an attack (min - max).")]
        [SerializeField] Vector2 recoverSeconds = new Vector2(2.5f, 4f);
        [Tooltip("How far out it circles a stunned shark (metres).")]
        [SerializeField] float circleRadius = 12f;
        [Tooltip("Seconds it gives the shark after it comes round, before attacking again.")]
        [SerializeField] float graceAfterStun = 4f;

        [Header("Stalking (between attacks)")]
        [Tooltip("How far from the shark it keeps while it isn't attacking (metres, min - max).")]
        [SerializeField] Vector2 stalkDistance = new Vector2(14f, 26f);
        [Tooltip("Seconds it keeps to one spot round the shark before moving to another (min - max).")]
        [SerializeField] Vector2 stalkHold = new Vector2(3f, 7f);
        [Tooltip("How far apart round the shark the orcas keep their spots (degrees).")]
        [SerializeField] float stalkSeparation = 80f;

        [Header("Tail whip")]
        [Tooltip("A tail whip's damage, as a share of a bite's.")]
        [Range(0f, 1f)][SerializeField] float whipDamage = 0.45f;
        [Tooltip("How hard a tail whip sends the shark flying (m/s).")]
        [SerializeField] float whipKnockback = 15f;
        [Tooltip("Seconds the shark is slowed after a tail whip.")]
        [SerializeField] float whipSlowSeconds = 3.5f;
        [Tooltip("The shark's speed for those seconds (1 = not slowed).")]
        [Range(0.1f, 1f)][SerializeField] float whipSlowFactor = 0.3f;

        [Header("Hits")]
        [SerializeField] float damage = 20f;
        [SerializeField] float bleedSeconds = 8f;
        [Tooltip("How hard a hit shoves the shark (m/s).")]
        [SerializeField] float knockback = 9f;
        [SerializeField] float hitSlowSeconds = 1.5f;
        [Tooltip("A tail slap over the coral a shark is hiding down in: the shockwave's share of a full hit.")]
        [Range(0f, 1f)][SerializeField] float coverSlapDamage = 0.4f;
        [Tooltip("The shark's speed for those seconds after a hit (1 = not slowed).")]
        [Range(0.1f, 1f)][SerializeField] float hitSlowFactor = 0.45f;

        [Header("Bodies")]
        [Tooltip("Half the orca's girth (metres): its body is a capsule this thick from nose to tail.")]
        [SerializeField] float bodyRadius = 1.15f;
        [Tooltip("Half the shark's girth (metres), dorsal fin included.")]
        [SerializeField] float sharkRadius = 1f;
        [Tooltip("How much of the orca's speed into the shark a body contact passes on to it as a shove.")]
        [Range(0f, 1.5f)][SerializeField] float contactShove = 0.8f;

        // The animator states of each attack, where in it to start (seconds), and when (seconds after) the blow
        // lands. The bite starts at its big lunge (its first, small snap skipped), the bite-and-shake lands on its
        // first head swing, the slaps and whips as the tail comes through.
        static readonly string[] AttackStates = { "BiteAttack", "AlternativeAttack", "TailSlapLeft", "TailSlapRight", "TailWhipLeft", "TailWhipRight" };
        static readonly float[] StartAt = { 0.45f, 0f, 0f, 0f, 0f, 0f };
        static readonly float[] ImpactAt = { 0.32f, 0.22f, 0.47f, 0.47f, 0.58f, 0.58f };
        static readonly int SwimSpeedId = Animator.StringToHash("SwimSpeed");

        // ---- shared ----
        // Which attack before the count that announces it: clients read them in this order, and the count's hook
        // looks at the kind.
        [SyncVar] byte _attackKind;
        [SyncVar(hook = nameof(OnAttackChanged))] byte _attackSeq;

        // ---- server (or offline) ----
        enum Mode { Hunt, Charge, Strike, Recover, Circle, Leave }
        Mode _mode;
        int _role;                          // which way round it circles a stunned shark
        float _modeUntil, _impactTime, _speed, _yaw, _pitch, _roll, _circleAngle, _leaveBy;
        bool _struck, _coverSlap;
        Attack _strikeKind;
        Vector3 _exit, _peelTo;
        FishPlayer _shark;
        float _shoveAt;                     // next body-contact shove allowed (they'd flood the network otherwise)
        // Stalking: its spot round the shark (degrees round it, metres out, metres above it), drifting round.
        float _stalkBearing, _stalkDist, _stalkDepth, _stalkDrift, _stalkUntil, _weavePhase, _pace01 = 1f;
        // Its turn to attack: getting round to where its run starts, the way it comes in from, how far above or
        // below the shark, whether it's a tail whip (and from which side it passes the shark).
        bool _lining, _whip, _hadGo;
        float _liningSince, _attackBearing, _attackDepth, _lastAttackAt = -99f;
        Vector3 _whipOffset;
        // The pod's turns, shared by the orcas: whose go it is (null in a pincer: both), not before when, whether
        // it's both at once, and the way the last attack came in from (the next comes from elsewhere).
        static OrcaHunter s_turn;
        static float s_nextAttack, s_lastHit = -99f, s_lastBearing = float.NaN;
        static bool s_pincer;

        // ---- every machine ----
        Vector3 _lastPos;
        Quaternion _lastRot;
        float _pace, _bend;

        bool Authority => isServer || !NetworkClient.active;
        public bool Leaving => _mode == Mode.Leave;

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Server / offline, before it's spawned: which part it plays, and where it goes when it leaves.</summary>
        public void ServerBegin(int role, Vector3 exit)
        {
            _role = role;
            _exit = exit;
            _mode = Mode.Hunt;
            _speed = cruiseSpeed;
            _stalkUntil = 0f;
            _weavePhase = Random.value * 10f;
            _pace01 = Random.Range(0.9f, 1.1f);
            Vector3 e = transform.eulerAngles;
            _yaw = e.y;
            _pitch = Mathf.DeltaAngle(0f, e.x);
            // A new hunt: nobody's had a go yet, and they size the shark up for a moment first.
            if (role == 0)
            {
                s_turn = null;
                s_pincer = false;
                s_lastBearing = float.NaN;
                s_nextAttack = Time.time + Random.Range(2.5f, 4.5f);
            }
        }

        /// <summary>Server / offline: the hunt's over - swim off (out past <paramref name="exit"/>) and go.</summary>
        public void ServerLeave(Vector3 exit)
        {
            if (_mode == Mode.Leave) return;
            _mode = Mode.Leave;
            _exit = exit;
            _leaveBy = Time.time + 20f;
        }

        void Start()
        {
            _lastPos = transform.position;
            _lastRot = transform.rotation;
            if (animator != null) animator.Play("Swim", 0, Random.value);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            if (Authority)
            {
                Hunt(dt);
                KeepOffShark();
                KeepOffPod();
            }
            Animate(dt);
        }

        void LateUpdate() => BendBody();

        // ================================================================= hunting (server / offline)

        static FishPlayer FindShark()
        {
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.isActiveAndEnabled && fp.IsSharkBody && !fp.IsOut) return fp;
            return null;
        }

        void Hunt(float dt)
        {
            if (_mode != Mode.Leave) _shark = FindShark();
            FishVitals vitals = null;
            if (_shark != null) _shark.TryGetComponent(out vitals);
            bool stunned = vitals != null && vitals.IsStunned;

            // Out cold: circle it till it comes round, then give it a moment.
            if (_mode != Mode.Leave && _shark != null)
            {
                if (stunned && _mode != Mode.Circle)
                {
                    _mode = Mode.Circle;
                    _circleAngle = Mathf.Atan2(transform.position.z - _shark.transform.position.z, transform.position.x - _shark.transform.position.x);
                }
                else if (!stunned && _mode == Mode.Circle)
                {
                    _mode = Mode.Hunt;
                    _lining = false;
                    s_nextAttack = Mathf.Max(s_nextAttack, Time.time + graceAfterStun);
                }
            }

            Vector3 pos = transform.position;
            Vector3 goal = pos + transform.forward * 10f;
            float speed = cruiseSpeed, turn = turnRate;
            Vector3 sharkPos = _shark != null ? _shark.transform.position : pos;
            Vector3 sharkFwd = _shark != null ? _shark.transform.forward : transform.forward;
            Vector3 sharkVel = SharkVelocity();

            switch (_mode)
            {
                case Mode.Hunt:
                {
                    if (_shark == null) break;
                    float dist = Vector3.Distance(pos, sharkPos);
                    // Not while it's getting its strength back after a stun: that's its chance to get away.
                    bool recovering = vitals != null && vitals.IsRecovering;
                    if (!s_pincer && (s_turn == null || s_turn.Leaving || !s_turn.isActiveAndEnabled)) s_turn = this;
                    bool myGo = !recovering && Time.time >= s_nextAttack && (s_pincer ? !_hadGo : s_turn == this);

                    if (!myGo)
                    {
                        // Stalking: off at its own spot round the shark, drifting round it, weaving as it goes.
                        _lining = false;
                        if (Time.time >= _stalkUntil) PickStalkSpot(pos, sharkPos);
                        _stalkBearing += _stalkDrift * dt;
                        Vector3 spot = sharkPos + Bearing(_stalkBearing) * _stalkDist + Vector3.up * _stalkDepth;
                        Vector3 toSpot = spot - pos;
                        toSpot.y = 0f;
                        Vector3 across = toSpot.sqrMagnitude > 1f ? Vector3.Cross(Vector3.up, toSpot.normalized) : transform.right;
                        goal = spot + across * (Mathf.Sin(Time.time * 0.55f + _weavePhase) * 4f);
                        speed = (toSpot.magnitude > 25f ? chaseSpeed : cruiseSpeed * (0.8f + 0.2f * Mathf.Sin(Time.time * 0.3f + _weavePhase))) * _pace01;
                        break;
                    }

                    // Its go: round to where its run starts - out that way from the shark - then turn in and charge.
                    if (!_lining) BeginLining(pos, sharkPos);
                    Vector3 start = sharkPos + Bearing(_attackBearing) * attackRange + Vector3.up * _attackDepth;
                    if (SceneryIndex.FloorAt(start, 1.6f, 4f, 3f, out float startFloor)) start.y = Mathf.Max(start.y, startFloor);
                    start.y = Mathf.Min(start.y, WaterFx.SurfaceY - 4f);
                    bool there = (start - pos).magnitude < 9f || Time.time - _liningSince > 7f;
                    goal = there ? sharkPos + sharkVel * 0.8f : start;
                    speed = chaseSpeed * _pace01;

                    // Hiding down in the coral, where it can't get its jaws to it: it comes over the top and
                    // tail-slaps the reef - orcas stun fish that way - and the shockwave knocks the shark about.
                    if (dist < attackRange * 1.6f && Covered(sharkPos, out float overY))
                    {
                        goal = new Vector3(sharkPos.x, overY, sharkPos.z);
                        Vector3 flat = goal - pos;
                        flat.y = 0f;
                        if (flat.magnitude < 4f && pos.y - sharkPos.y < 12f)
                        {
                            _coverSlap = true;
                            StartStrike(Random.value < 0.5f ? Attack.TailSlapLeft : Attack.TailSlapRight);
                        }
                        break;
                    }
                    if (there && dist < attackRange * 1.6f && Vector3.Angle(transform.forward, sharkPos - pos) < 35f)
                        StartCharge(pos, sharkPos);
                    else if (Time.time - _liningSince > 12f)
                        EndGo();   // couldn't get round to it: the other one has a try
                    break;
                }

                case Mode.Charge:
                {
                    if (_shark == null) { Recover(); break; }
                    speed = chargeSpeed;
                    turn = chargeTurnRate;
                    if (_whip)
                    {
                        // A tail whip: sweep past it a few metres off to one side, and as the shark comes alongside
                        // the back half of the body (allowing for the moment the whip takes to come through), whip.
                        goal = sharkPos + sharkVel * 0.5f + _whipOffset;
                        Vector3 rel = transform.InverseTransformPoint(sharkPos);
                        float closing = _speed - Vector3.Dot(sharkVel, transform.forward);
                        float atImpact = rel.z - closing * ImpactAt[(int)Attack.TailWhipLeft];
                        if (atImpact < -bodyLength * 0.2f && atImpact > -bodyLength * 0.8f && Mathf.Abs(rel.x) < 6.5f && Mathf.Abs(rel.y) < 4f)
                            StartStrike(rel.x > 0f ? Attack.TailWhipRight : Attack.TailWhipLeft);
                        else if (Time.time > _modeUntil || rel.z < -bodyLength * 0.8f)
                            Recover();
                        break;
                    }
                    goal = sharkPos + sharkVel * 0.5f;
                    // Dodged aside as it comes past: it gets the tail. Otherwise close enough to bite (allowing for
                    // the moment the blow takes to land), or it got away.
                    Vector3 local = transform.InverseTransformPoint(sharkPos);
                    if (local.z < bodyLength * 0.15f && local.z > -bodyLength * 0.75f && Mathf.Abs(local.x) < 5f && Mathf.Abs(local.y) < 3.5f)
                        StartStrike(local.x > 0f ? Attack.TailSlapRight : Attack.TailSlapLeft);
                    else if (DistanceToShark(Nose(), sharkPos, sharkFwd) < strikeReach + _speed * 0.25f)
                        StartStrike(Random.value < 0.6f ? Attack.Bite : Attack.RollBite);
                    else if (Time.time > _modeUntil || Vector3.Angle(transform.forward, sharkPos - pos) > 80f)
                        Recover();
                    break;
                }

                case Mode.Strike:
                {
                    bool slap = IsSlap(_strikeKind) || IsWhip(_strikeKind);
                    // A bite follows the shark in, and once it lands rides up and over it (not on into it); a slap
                    // or a whip carries straight on while the tail comes round.
                    if (slap) goal = pos + transform.forward * 10f;
                    else if (_struck) goal = pos + (transform.forward + Vector3.up * 0.7f) * 10f;
                    else goal = sharkPos + sharkVel * 0.3f;
                    speed = slap || _struck ? cruiseSpeed * 0.8f : Mathf.Lerp(chargeSpeed, cruiseSpeed, 0.5f);
                    turn = chargeTurnRate;
                    if (!_struck && Time.time >= _impactTime)
                    {
                        _struck = true;
                        Vector3 from = slap ? TailSweep(_strikeKind) : Nose();
                        float reach = IsWhip(_strikeKind) ? 5f : slap ? 4f : strikeReach * 1.5f;
                        Vector3 across = from - sharkPos;
                        across.y = 0f;
                        bool reaches = _coverSlap
                            ? across.magnitude < 6f && from.y - sharkPos.y < 12f   // the shockwave, down through the coral
                            : DistanceToShark(from, sharkPos, sharkFwd) < reach;
                        // (Not at the very same moment as the other's hit, even when they come together.)
                        if (_shark != null && !stunned && Time.time - s_lastHit > 0.5f && reaches)
                            Hit(sharkPos, from, _strikeKind, _coverSlap ? coverSlapDamage : 1f);
                    }
                    if (Time.time > _modeUntil) Recover();
                    break;
                }

                case Mode.Recover:
                    goal = _peelTo;
                    speed = cruiseSpeed;
                    if (Time.time > _modeUntil)
                    {
                        _mode = Mode.Hunt;
                        _stalkUntil = 0f;   // off to a new spot
                    }
                    break;

                case Mode.Circle:
                    _circleAngle += circleSpeed / circleRadius * dt * (_role == 0 ? 1f : -1f);
                    goal = sharkPos + new Vector3(Mathf.Cos(_circleAngle), 0.15f, Mathf.Sin(_circleAngle)) * circleRadius;
                    speed = circleSpeed;
                    break;

                case Mode.Leave:
                    goal = _exit;
                    speed = leaveSpeed;
                    if (Time.time > _leaveBy || (pos - _exit).sqrMagnitude < 25f) { Despawn(); return; }
                    break;
            }
            Steer(goal, speed, turn, dt);
        }

        void StartStrike(Attack kind)
        {
            _strikeKind = kind;
            _attackKind = (byte)kind;
            _attackSeq++;
            if (!NetworkClient.active) PlayAttack(kind);   // offline: no hook
            _mode = Mode.Strike;
            _struck = false;
            _impactTime = Time.time + ImpactAt[(int)kind];
            _modeUntil = Time.time + ImpactAt[(int)kind] + (IsSlap(kind) ? 0.8f : 0.5f);
        }

        static bool IsSlap(Attack kind) => kind == Attack.TailSlapLeft || kind == Attack.TailSlapRight;
        static bool IsWhip(Attack kind) => kind == Attack.TailWhipLeft || kind == Attack.TailWhipRight;

        // Where the tail sweeps through on a slap (or, further out, a whip): back along the body, out to the side.
        Vector3 TailSweep(Attack kind)
        {
            bool right = kind == Attack.TailSlapRight || kind == Attack.TailWhipRight;
            bool whip = IsWhip(kind);
            return transform.position - transform.forward * (bodyLength * (whip ? 0.42f : 0.35f))
                   + transform.right * ((right ? 1f : -1f) * (whip ? 3f : 2f));
        }

        // A direction round the shark (degrees, as a compass: 0 = +z, 90 = +x), and back.
        static Vector3 Bearing(float degrees)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        static float BearingOf(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        // Somewhere new to keep to round the shark: near where it is now, well apart from the other orcas' spots.
        void PickStalkSpot(Vector3 pos, Vector3 sharkPos)
        {
            float b = BearingOf(pos - sharkPos) + Random.Range(-70f, 70f);
            for (int pass = 0; pass < 2; pass++)
                foreach (var o in All)
                {
                    if (o == this || o == null || o.Leaving) continue;
                    float d = Mathf.DeltaAngle(o._stalkBearing, b);
                    if (Mathf.Abs(d) < stalkSeparation) b = o._stalkBearing + (d >= 0f ? 1f : -1f) * stalkSeparation;
                }
            _stalkBearing = b;
            _stalkDist = Random.Range(stalkDistance.x, stalkDistance.y);
            _stalkDepth = Random.Range(-5f, 6f);
            _stalkDrift = Random.Range(-14f, 14f);
            _stalkUntil = Time.time + Random.Range(stalkHold.x, stalkHold.y);
            _pace01 = Random.Range(0.88f, 1.12f);
        }

        // Its go: which way it comes in from - not the way the last attack did, and in a pincer from the other
        // side to the other orca - how far above or below (now and then from beneath, as orcas do), and whether
        // it's a bite or a tail whip.
        void BeginLining(Vector3 pos, Vector3 sharkPos)
        {
            _lining = true;
            _liningSince = Time.time;
            float b = BearingOf(pos - sharkPos) + Random.Range(-60f, 60f);
            if (!float.IsNaN(s_lastBearing) && Mathf.Abs(Mathf.DeltaAngle(b, s_lastBearing)) < 70f)
                b = s_lastBearing + (Random.value < 0.5f ? 1f : -1f) * Random.Range(80f, 150f);
            if (s_pincer)
                foreach (var o in All)
                {
                    if (o == this || o == null || o.Leaving) continue;
                    if (o._lining) b = o._attackBearing + 180f + Random.Range(-25f, 25f);   // the other side to it
                    else
                    {
                        // First to line up: of the ways that put the two on opposite sides, the one nearest to both
                        // of them as they are now (else one swims all the way round the shark first).
                        float mine = BearingOf(pos - sharkPos), theirs = BearingOf(o.transform.position - sharkPos);
                        b = mine + Mathf.DeltaAngle(mine, theirs + 180f) * 0.5f + Random.Range(-15f, 15f);
                    }
                }
            _attackBearing = b;
            _attackDepth = Random.value < 0.35f ? Random.Range(-7f, -3f) : Random.Range(-1.5f, 4f);
            _whip = Random.value < whipChance;
        }

        void StartCharge(Vector3 pos, Vector3 sharkPos)
        {
            _mode = Mode.Charge;
            _modeUntil = Time.time + chargeSeconds;
            _lining = false;
            if (_whip)
            {
                // Pass it with the shark off whichever side it's already on.
                Vector3 to = sharkPos - pos;
                to.y = 0f;
                Vector3 right = Vector3.Cross(Vector3.up, to.normalized);
                float side = Vector3.Dot(transform.right, to) >= 0f ? 1f : -1f;
                _whipOffset = -right * side * 3.5f;
            }
        }

        // Its go is over (it attacked, or couldn't get round): the next is someone else's, after a gap.
        void EndGo()
        {
            _lining = false;
            _lastAttackAt = Time.time;
            s_lastBearing = _attackBearing;
            if (s_pincer)
            {
                _hadGo = true;
                foreach (var o in All)
                    if (o != null && !o.Leaving && !o._hadGo) return;   // the other's still coming
            }
            else if (s_turn != this) return;
            NextGo();
        }

        void NextGo()
        {
            s_nextAttack = Time.time + Random.Range(attackGap.x, attackGap.y);
            int hunters = 0;
            OrcaHunter longest = null;
            foreach (var o in All)
            {
                if (o == null || o.Leaving) continue;
                o._hadGo = false;
                hunters++;
                if (longest == null || o._lastAttackAt < longest._lastAttackAt) longest = o;
            }
            s_pincer = hunters > 1 && Random.value < pincerChance;
            // Turn and turn about, mostly: whoever went longest ago - now and then the same one again.
            s_turn = s_pincer ? null : (Random.value < 0.15f ? this : longest);
        }

        // Is the shark down in the coral, deeper than it can reach? (Where it can swim over it, if so.)
        bool Covered(Vector3 sharkPos, out float overY) =>
            SceneryIndex.FloorAt(sharkPos, 1.6f, 2.5f, 1.9f, out overY) && overY - sharkPos.y > strikeReach + 0.5f;

        void Recover()
        {
            _coverSlap = false;
            _mode = Mode.Recover;
            _modeUntil = Time.time + Random.Range(recoverSeconds.x, recoverSeconds.y);
            EndGo();
            // Peel away off to its side, then come round again.
            Vector3 side = Vector3.Cross(Vector3.up, transform.forward) * (Random.value < 0.5f ? 1f : -1f);
            _peelTo = transform.position + (transform.forward + side).normalized * 25f;
        }

        void Hit(Vector3 sharkPos, Vector3 from, Attack kind, float share = 1f)
        {
            s_lastHit = Time.time;
            bool whip = IsWhip(kind), slap = IsSlap(kind) || whip;
            // A bite shoves it on the way the orca's going; a slap knocks it away to the side, harder; a whip sends
            // it flying - off to the side and on the way the orca's going - and leaves it slow for a good while.
            Vector3 push = sharkPos - from;
            push.y *= 0.3f;
            if (whip)
            {
                push = (push.normalized + transform.forward * 0.35f).normalized * whipKnockback;
                _shark.ServerOrcaHit(damage * whipDamage * share, bleedSeconds * 0.3f, push, whipSlowSeconds, whipSlowFactor);
            }
            else
            {
                push = slap ? push.normalized * knockback * 1.25f : (push.normalized + transform.forward).normalized * knockback;
                _shark.ServerOrcaHit(damage * share, slap ? bleedSeconds * 0.5f : bleedSeconds, push, hitSlowSeconds, hitSlowFactor);
            }
            Vector3 at = Vector3.Lerp(from, sharkPos, 0.5f);
            if (NetworkServer.active) RpcStruck(at, _shark.netIdentity, slap);
            else Struck(at, _shark, slap);
        }

        // Whales aren't ghosts. Where its body meets the shark's it stops short against it rather than swimming on
        // through, and whatever speed it had into the shark shoves the shark away instead.
        void KeepOffShark()
        {
            if (_shark == null || _mode == Mode.Leave) return;
            Vector3 pos = transform.position, fwd = transform.forward;
            Vector3 sharkPos = _shark.transform.position, sharkFwd = _shark.transform.forward;
            ClosestPoints(pos - fwd * (bodyLength * 0.45f), pos + fwd * (bodyLength * 0.45f),
                          sharkPos - sharkFwd * 1.8f, sharkPos + sharkFwd * 1.8f, out Vector3 onOrca, out Vector3 onShark);
            Vector3 gap = onOrca - onShark;
            float dist = gap.magnitude, reach = bodyRadius + sharkRadius;
            if (dist >= reach) return;

            Vector3 away = dist > 1e-4f ? gap / dist : Vector3.Cross(Vector3.up, fwd).normalized;   // shark -> orca
            transform.position = pos + away * (reach - dist);

            float closing = Vector3.Dot(fwd * _speed - SharkVelocity(), -away);
            if (closing <= 0f) return;
            _speed = Mathf.Max(0f, _speed - closing * Mathf.Max(0f, Vector3.Dot(fwd, -away)));
            if (Time.time < _shoveAt) return;
            _shoveAt = Time.time + 0.2f;
            Vector3 push = -away;
            push.y *= 0.6f;   // one riding over it presses it down, but mostly it's knocked aside
            _shark.ServerOrcaShove(push.normalized * (closing * contactShove));
        }

        // Nor do they swim through each other: two bodies that meet are pushed apart, each orca moving its own
        // half (every orca runs this), and whatever speed it had into the other is lost against it.
        void KeepOffPod()
        {
            Vector3 pos = transform.position, fwd = transform.forward;
            float half = bodyLength * 0.45f, reach = bodyRadius * 2f;
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (o == null || o == this) continue;
                Vector3 op = o.transform.position, of = o.transform.forward;
                ClosestPoints(pos - fwd * half, pos + fwd * half, op - of * (o.bodyLength * 0.45f), op + of * (o.bodyLength * 0.45f),
                              out Vector3 onMe, out Vector3 onOther);
                Vector3 gap = onMe - onOther;
                float dist = gap.magnitude, r = bodyRadius + o.bodyRadius;
                if (dist >= r) continue;
                Vector3 away = dist > 1e-4f ? gap / dist
                             : (All.IndexOf(this) < i ? 1f : -1f) * Vector3.Cross(Vector3.up, fwd).normalized;
                pos += away * ((r - dist) * 0.5f);
                float into = Vector3.Dot(fwd, -away);
                if (into > 0f) _speed *= 1f - into * 0.5f;
            }
            transform.position = pos;
        }

        // Steering that keeps the pod apart before they ever touch: veer from any orca close by, hardest from one
        // right in the way. A bite or a charge barely turns, so this works on the heading it wants, and
        // KeepOffPod catches the rest.
        Vector3 PodAvoidance(Vector3 pos, Vector3 heading)
        {
            Vector3 avoid = Vector3.zero;
            float half = bodyLength * 0.45f, range = bodyRadius * 2f + bodyLength * 0.6f;
            for (int i = 0; i < All.Count; i++)
            {
                var o = All[i];
                if (o == null || o == this) continue;
                Vector3 op = o.transform.position, of = o.transform.forward;
                // Where we'll be in half a second, against where it will be.
                Vector3 me = pos + heading * (_speed * 0.5f), them = op + of * (o._speed * 0.5f);
                ClosestPoints(me - heading * half, me + heading * half, them - of * (o.bodyLength * 0.45f), them + of * (o.bodyLength * 0.45f),
                              out Vector3 onMe, out Vector3 onOther);
                Vector3 gap = onMe - onOther;
                float dist = gap.magnitude;
                if (dist >= range) continue;
                Vector3 away = dist > 1e-4f ? gap / dist : Vector3.Cross(Vector3.up, heading).normalized;
                float ahead = Mathf.Clamp01(Vector3.Dot(heading, (op - pos).normalized));   // it's in our way
                avoid += away * ((1f - dist / range) * (1.2f + 1.5f * ahead));
            }
            return avoid;
        }

        // The closest points between segments p1-q1 and p2-q2 (Ericson, Real-Time Collision Detection 5.1.9).
        static void ClosestPoints(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2, out Vector3 c1, out Vector3 c2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float c = Vector3.Dot(d1, r), b = Vector3.Dot(d1, d2), denom = a * e - b * b;
            float s = denom > 1e-6f ? Mathf.Clamp01((b * f - c * e) / denom) : 0f;
            float t = (b * s + f) / e;
            if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); }
            else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
            c1 = p1 + d1 * s;
            c2 = p2 + d2 * t;
        }

        void Despawn()
        {
            if (NetworkServer.active && netId != 0) NetworkServer.Destroy(gameObject);
            else Destroy(gameObject);
        }

        Vector3 Nose() => transform.position + transform.forward * (bodyLength * 0.48f);

        // From a point to the shark's body (a line along it, the shark being long).
        static float DistanceToShark(Vector3 p, Vector3 sharkPos, Vector3 sharkFwd)
        {
            Vector3 a = sharkPos - sharkFwd * 1.8f, b = sharkPos + sharkFwd * 1.8f;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector3.Distance(p, a + ab * t);
        }

        Vector3 _sharkLast;
        float _sharkLastAt = -1f;
        Vector3 _sharkVel;
        Vector3 SharkVelocity()
        {
            if (_shark == null) return Vector3.zero;
            Vector3 p = _shark.transform.position;
            if (_sharkLastAt > 0f && Time.time > _sharkLastAt)
                _sharkVel = Vector3.Lerp(_sharkVel, (p - _sharkLast) / (Time.time - _sharkLastAt), 0.2f);
            _sharkLast = p;
            _sharkLastAt = Time.time;
            return _sharkVel;
        }

        // Turn toward the goal no faster than it can, bank into the turn, keep off the seabed and under the
        // surface (it's a whale: it doesn't burst out of the water here), and swim on.
        void Steer(Vector3 goal, float speed, float turn, float dt)
        {
            Vector3 pos = transform.position;
            Vector3 want = goal - pos;
            if (want.sqrMagnitude < 0.01f) want = transform.forward;
            want.Normalize();
            if (_mode != Mode.Leave) want = (want + PodAvoidance(pos, transform.forward)).normalized;

            // Over the seabed and over the reef - coral, sponges, rocks (SceneryIndex) - never through them:
            // look along the way it's going (further the faster it goes) and climb in good time.
            const float seabedClear = 2.5f, reefClear = 1.9f, halfWidth = 1.6f;
            Vector3 heading = Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
            float look = 4f + _speed * 1.1f, climb = 0f;
            for (int i = 1; i <= 4; i++)
            {
                float d = look * i / 4f;
                Vector3 ahead = pos + heading * d;
                if (SceneryIndex.FloorAt(ahead, halfWidth, seabedClear, reefClear, out float floorAhead) && ahead.y < floorAhead)
                    climb = Mathf.Max(climb, Mathf.Clamp01((floorAhead - ahead.y) / d + 0.3f));
            }
            if (climb > 0f) want.y = Mathf.Max(want.y, Mathf.Lerp(0.35f, 0.9f, climb));
            bool floored = SceneryIndex.FloorAt(pos, halfWidth, seabedClear, reefClear, out float floor);
            if (floored && pos.y < floor) want.y = Mathf.Max(want.y, 0.8f);
            else if (floored && pos.y < floor + 1.5f) want.y = Mathf.Max(want.y, 0f);   // skimming it: don't dive in
            if (pos.y > WaterFx.SurfaceY - 3f) want.y = Mathf.Min(want.y, -0.4f);
            want.Normalize();

            float wantYaw = Mathf.Atan2(want.x, want.z) * Mathf.Rad2Deg;
            float wantPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(want.y, -1f, 1f)) * Mathf.Rad2Deg, -40f, 40f);
            float yawStep = Mathf.Clamp(Mathf.DeltaAngle(_yaw, wantYaw), -turn * dt, turn * dt);
            _yaw += yawStep;
            // Even mid-charge it pulls up over something in its way.
            _pitch = Mathf.MoveTowards(_pitch, wantPitch, Mathf.Max(turn, climb > 0f ? 75f : 0f) * 0.7f * dt);
            _roll = Mathf.Lerp(_roll, Mathf.Clamp(-yawStep / dt * 0.45f, -35f, 35f), 1f - Mathf.Exp(-3f * dt));
            _speed = Mathf.MoveTowards(_speed, speed, (speed > _speed ? 9f : 6f) * dt);
            Vector3 next = pos + Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward * (_speed * dt);
            // And if it's still caught low (came round a corner onto a coral head), lift it clear.
            if (floored && next.y < floor - 0.8f) next.y = Mathf.MoveTowards(next.y, floor - 0.8f, 5f * dt);
            transform.SetPositionAndRotation(next, Quaternion.Euler(_pitch, _yaw, _roll));
        }

        // ================================================================= every machine: looks

        void OnAttackChanged(byte _, byte __) => PlayAttack((Attack)_attackKind);

        void PlayAttack(Attack kind)
        {
            if (animator != null) animator.CrossFadeInFixedTime(AttackStates[(int)kind], 0.12f, 0, StartAt[(int)kind]);
            var lib = GameAudio.Lib;
            if (lib != null && lib.swishes != null && lib.swishes.Length > 0)
                GameAudio.PlayAt(lib.swishes[Random.Range(0, lib.swishes.Length)], transform.position, 1f, 60f, 0.1f);
            WaterFx.BubbleBurst(IsSlap(kind) || IsWhip(kind) ? TailSweep(kind) : Nose(), IsWhip(kind) ? 45 : 25, 0.8f, 1.5f, new Vector2(0.02f, 0.06f), transform.forward * 2f);
        }

        [ClientRpc]
        void RpcStruck(Vector3 at, NetworkIdentity shark, bool slap) => Struck(at, shark != null ? shark.GetComponent<FishPlayer>() : null, slap);

        // The blow landing: blood in the water (a bite), the water buckling, a crunch, and the shark flinching.
        void Struck(Vector3 at, FishPlayer shark, bool slap)
        {
            if (!slap) BloodInWater.Spill(at, null, Random.Range(1, 9999), linger: true);
            WaterFx.Shockwave(at, slap ? 9f : 7f, 0.5f);
            WaterFx.BubbleBurst(at, slap ? 70 : 45, 1.2f, 2.5f, new Vector2(0.02f, 0.07f));
            var lib = GameAudio.Lib;
            if (lib != null && lib.bites != null && lib.bites.Length > 0)
                GameAudio.PlayAt(lib.bites[Random.Range(0, lib.bites.Length)], at, 1f, 70f, 0.1f);
            if (shark != null && shark.TryGetComponent(out SharkCondition condition)) condition.PlayHit();
        }

        // The swim cycle at the pace it's going.
        void Animate(float dt)
        {
            Vector3 pos = transform.position;
            float pace = (pos - _lastPos).magnitude / dt;
            _pace = Mathf.Lerp(_pace, pace, 1f - Mathf.Exp(-4f * dt));
            _lastPos = pos;
            if (animator != null) animator.SetFloat(SwimSpeedId, Mathf.Clamp(_pace / 7f, 0.5f, 2.2f));
        }

        // Its body curving into a turn (tail swinging round), on top of whatever the animation is doing.
        void BendBody()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 was = _lastRot * Vector3.forward, now = transform.forward;
            was.y = now.y = 0f;
            float yawRate = was.sqrMagnitude > 1e-4f && now.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(was, now, Vector3.up) / dt : 0f;
            _lastRot = transform.rotation;
            _bend = Mathf.Lerp(_bend, Mathf.Clamp(yawRate * 0.12f, -14f, 14f), 1f - Mathf.Exp(-5f * dt));
            if (Mathf.Abs(_bend) < 0.05f) return;
            Vector3 up = transform.up;
            if (tail != null)
                for (int i = 0; i < tail.Length; i++)
                    if (tail[i] != null) tail[i].rotation = Quaternion.AngleAxis(-_bend * (0.6f + 0.4f * i / Mathf.Max(1, tail.Length - 1)), up) * tail[i].rotation;
            if (front != null)
                foreach (var b in front)
                    if (b != null) b.rotation = Quaternion.AngleAxis(_bend * 0.5f, up) * b.rotation;
        }
    }
}
