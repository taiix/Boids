using System.Collections.Generic;
using FishGame;
using UnityEngine;

namespace ReefRun
{
    /// <summary>
    /// Main-menu backdrop: a fixed camera on a coral garden. Every so often a few of the playable fish
    /// burst through the open water in front of it with the shark right behind them, closing in, and
    /// the fish scatter as it lunges. Between chases the reef is calm; sometimes the shark patrols past
    /// alone, slow and far back.
    ///
    /// Each pass is a child object whose own children are the points of an open Catmull-Rom path
    /// (2+ points, in order). Name it "Patrol ..." for a shark-only pass. Passes play in shuffled order,
    /// never the same one twice in a row.
    ///
    /// The fish are the same shader-swim meshes players get (<see cref="FishSpecies"/>), built at Start;
    /// the shark is a model with no gameplay scripts (mesh + Animator).
    /// </summary>
    public class MenuChase : MonoBehaviour
    {
        [Header("Camera")]
        [SerializeField] Camera menuCamera;
        [Tooltip("Where the camera sits. It only breathes a little around this pose.")]
        [SerializeField] Transform cameraSpot;
        [Tooltip("Slow drift around the spot: metres, and degrees.")]
        [SerializeField] float swayDistance = 0.06f;
        [SerializeField] float swayAngle = 0.35f;

        [Header("Passes")]
        [Tooltip("Parent of the passes. Leave empty to use this object.")]
        [SerializeField] Transform passRoot;
        [Tooltip("Quiet seconds between passes (random within the range).")]
        [SerializeField] Vector2 pause = new(4f, 8f);
        [Tooltip("Seconds before the first pass.")]
        [SerializeField] float firstPassDelay = 2.5f;
        [Tooltip("Never closer to the ground than this (m).")]
        [SerializeField] float minClearance = 0.8f;
        [SerializeField] LayerMask groundMask = ~0;

        [Header("Fish")]
        [SerializeField] int fishCount = 5;
        [Tooltip("Body length of each fish (m).")]
        [SerializeField] float fishLength = 0.7f;
        [Tooltip("How fast the fish flee (m/s).")]
        [SerializeField] float fleeSpeed = 6f;
        [Tooltip("How far apart the group spreads: along the path, sideways, up/down (m).")]
        [SerializeField] Vector3 groupSpread = new(0.8f, 0.7f, 0.45f);
        [Tooltip("How much wider the group flares when the shark lunges.")]
        [SerializeField] float scatter = 2.2f;
        [SerializeField] float weaveAmount = 0.25f;
        [SerializeField] float weaveRate = 1.4f;
        [SerializeField] float fishTurnSmoothing = 10f;
        [SerializeField] float fishMaxBank = 35f;

        [Header("Shark")]
        [SerializeField] Transform shark;
        [Tooltip("Forward axis correction if the model doesn't face +Z.")]
        [SerializeField] Vector3 sharkEulerOffset;
        [SerializeField] Animator sharkAnimator;
        [SerializeField] string speedParam = "Speed";
        [Tooltip("Gap to the last fish (m): as the pass starts, and at the lunge.")]
        [SerializeField] Vector2 chaseGap = new(7f, 1.6f);
        [Tooltip("Where along the pass (0..1) the shark lunges.")]
        [SerializeField] float lungeAt = 0.62f;
        [Tooltip("Animator speed: patrolling, chasing, lunging.")]
        [SerializeField] Vector3 sharkAnimSpeed = new(0.45f, 1f, 1.6f);
        [Tooltip("Shark speed on a patrol pass (m/s).")]
        [SerializeField] float patrolSpeed = 2.2f;
        [SerializeField] float sharkTurnSmoothing = 5f;
        [SerializeField] float sharkMaxBank = 22f;
        [Tooltip("How quickly actors rise over coral and settle back (1/s). Lower = smoother.")]
        [SerializeField] float liftSmoothing = 3f;

        [Header("Bite attempts")]
        [Tooltip("Bite attempts per chase (random within the range). 0 = the shark just follows the school.")]
        [SerializeField] Vector2Int bites = new(0, 0);
        [Tooltip("Seconds one attempt takes: lunge, snap, fall back.")]
        [SerializeField] float biteDuration = 1.05f;
        [Tooltip("Gap to the target fish (m) when the jaws close.")]
        [SerializeField] float biteGap = 0.35f;
        [Tooltip("How far the targeted fish jinks away: sideways, up, forward (m).")]
        [SerializeField] Vector3 dodge = new(1.1f, 0.45f, 0.9f);
        [SerializeField] string biteTrigger = "Bite";
        [SerializeField] string boostParam = "Boosting";

        // -------------------------------------------------------------------
        sealed class PathData
        {
            public bool patrol;
            public readonly List<Vector3> pts = new();
            public readonly List<float> lut = new();
            public float length;
        }

        struct Fish
        {
            public Transform body;
            public Vector3 slot;     // along, side, up
            public float phase, rate;
            public Quaternion rot;
            public Vector3 lastPos;
            public float lift, bank;
            public Vector3 jink, jinkTarget;   // dodge offset: side, up, along
        }

        struct Bite
        {
            public float startU;   // where along the pass (0..1) it starts
            public float startTime;
            public int fish;
            public float side;     // which way the fish jinks
            public bool started, snapped, done;
        }

        const int SamplesPerSegment = 24;
        readonly List<PathData> _passes = new();
        Fish[] _fish;
        PathData _pass;
        int _lastPass = -1;
        float _d;                  // the lead fish's distance along the pass (patrol: the shark's)
        float _nextAt;
        bool _running;
        Quaternion _sharkRot;
        Vector3 _sharkLastPos;
        bool _sharkFresh;
        float _sharkLift, _sharkBank;
        int _speedId, _biteId, _boostId;
        readonly List<Bite> _bites = new();
        float _afterBitesU = 1f;  // the school flares out once the last attempt has missed

        void Start()
        {
            _speedId = Animator.StringToHash(speedParam);
            _biteId = Animator.StringToHash(biteTrigger);
            _boostId = Animator.StringToHash(boostParam);
            BuildPasses();
            SpawnFish();
            ShowActors(false, false);
            _nextAt = Time.time + firstPassDelay;
            LateUpdate();
        }

        // ===================================================================
        //  ACTORS
        // ===================================================================

        // One of each playable species, then round again.
        void SpawnFish()
        {
            var lib = FishSpecies.Instance;
            var kinds = new List<FishSpecies.Species>();
            if (lib != null)
                foreach (var sp in lib.species)
                    if (sp.playable && sp.swimMesh != null && sp.swimMaterial != null) kinds.Add(sp);
            if (kinds.Count == 0) { _fish = new Fish[0]; return; }

            var rng = new System.Random(7);
            _fish = new Fish[fishCount];
            for (int i = 0; i < fishCount; i++)
            {
                var sp = kinds[i % kinds.Count];
                var body = new GameObject("Menu fish " + sp.name).transform;
                body.SetParent(transform, false);

                var model = new GameObject("Model");
                var mt = model.transform;
                mt.SetParent(body, false);
                mt.localScale = Vector3.one * fishLength * Mathf.Max(0.5f, sp.playerSize);
                model.AddComponent<MeshFilter>().sharedMesh = sp.swimMesh;
                var mr = model.AddComponent<MeshRenderer>();
                var mats = new Material[Mathf.Max(1, sp.swimMesh.subMeshCount)];
                for (int m = 0; m < mats.Length; m++) mats[m] = sp.swimMaterial;
                mr.sharedMaterials = mats;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                model.AddComponent<SpeciesSwimDriver>().Init(mr, body, sp.swimMesh);

                float R() => (float)rng.NextDouble() * 2f - 1f;
                _fish[i] = new Fish
                {
                    body = body,
                    // The first fish leads; the rest trail in a loose bunch.
                    slot = new Vector3(-i * groupSpread.x + R() * 0.3f, R() * groupSpread.y, R() * groupSpread.z),
                    phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    rate = weaveRate * (0.75f + 0.5f * (float)rng.NextDouble()),
                };
            }
        }

        void ShowActors(bool fish, bool sharkOn)
        {
            if (_fish != null)
                foreach (var f in _fish) if (f.body != null) f.body.gameObject.SetActive(fish);
            if (shark != null) shark.gameObject.SetActive(sharkOn);
        }

        float TrailLength => _fish == null || _fish.Length == 0 ? 0f : -_fish[_fish.Length - 1].slot.x;

        // ===================================================================
        //  PASSES
        // ===================================================================
        void StartPass()
        {
            if (_passes.Count == 0) return;
            int i = Random.Range(0, _passes.Count);
            if (_passes.Count > 1 && i == _lastPass) i = (i + 1 + Random.Range(0, _passes.Count - 1)) % _passes.Count;
            _lastPass = i;
            _pass = _passes[i];
            _running = true;
            _sharkFresh = true;
            _d = 0f;
            _bites.Clear();
            _afterBitesU = 1f;

            if (_pass.patrol) ShowActors(false, true);
            else
            {
                PlanBites();
                for (int f = 0; f < _fish.Length; f++)
                {
                    _fish[f].lift = 0f;
                    _fish[f].bank = 0f;
                    _fish[f].jink = _fish[f].jinkTarget = Vector3.zero;
                    _fish[f].lastPos = FishPosition(ref _fish[f], 0f, Time.time, 0f);
                    _fish[f].rot = Quaternion.LookRotation(TangentAt(_pass, _fish[f].slot.x), Vector3.up);
                    _fish[f].body.SetPositionAndRotation(_fish[f].lastPos, _fish[f].rot);
                }
                ShowActors(true, true);
            }
        }

        // Attempts are spread over the visible middle of the pass, each at one of the stragglers.
        void PlanBites()
        {
            if (_fish.Length < 2 || bites.y <= 0) return;
            int n = Random.Range(Mathf.Max(0, bites.x), bites.y + 1);
            if (n == 0) return;
            const float from = 0.22f, to = 0.84f;
            float slot = (to - from) / n;
            int lastTarget = -1;
            for (int k = 0; k < n; k++)
            {
                int target = _fish.Length - 1 - Random.Range(0, Mathf.Min(3, _fish.Length - 1));
                if (target == lastTarget) target = target == _fish.Length - 1 ? target - 1 : target + 1;
                lastTarget = target;
                _bites.Add(new Bite
                {
                    startU = from + k * slot + Random.Range(0f, slot * 0.35f),
                    fish = target,
                    side = Random.value < 0.5f ? -1f : 1f,
                });
            }
            _afterBitesU = _bites[^1].startU + 0.1f;
        }

        void EndPass()
        {
            _running = false;
            ShowActors(false, false);
            _nextAt = Time.time + Random.Range(pause.x, pause.y);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (!_running)
            {
                if (Time.time >= _nextAt) StartPass();
                if (!_running) return;
            }

            if (_pass.patrol) UpdatePatrol(dt);
            else UpdateChase(dt, Time.time);
        }

        void UpdatePatrol(float dt)
        {
            _d += patrolSpeed * dt;
            if (_d > _pass.length) { EndPass(); return; }
            MoveShark(PointAt(_pass, _d), dt, sharkAnimSpeed.x, false);
        }

        void UpdateChase(float dt, float time)
        {
            float trail = TrailLength;
            // The pass runs from the lead fish at the start until the shark has left the far end.
            float end = _pass.length + trail + chaseGap.y + 2f;
            _d += fleeSpeed * dt;
            if (_d > end) { EndPass(); return; }

            float u = Mathf.Clamp01(_d / _pass.length);
            // The shark closes in early, then hangs on the school's tail between attempts.
            float close = Mathf.SmoothStep(0f, 1f, u / 0.3f);
            float gap = Mathf.Lerp(chaseGap.x, chaseGap.y, close);
            float flare = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - _afterBitesU) / 0.15f));

            // --- bite attempts: the shark lunges at one fish, the jaws snap shut, the fish jinks away
            float reach = 0f;             // 0 = on the school's tail, 1 = jaws at the target
            int target = -1;
            for (int b = 0; b < _bites.Count; b++)
            {
                var bite = _bites[b];
                if (bite.done) continue;
                if (!bite.started)
                {
                    if (u < bite.startU) break;
                    bite.started = true;
                    bite.startTime = time;
                }
                float p = (time - bite.startTime) / biteDuration;
                ref var f = ref _fish[bite.fish];
                if (!bite.snapped && p >= 0.2f)
                {
                    // The eat clip closes its jaws ~0.3 s in: fire early so they shut at the closest point.
                    bite.snapped = true;
                    if (sharkAnimator != null && _biteId != 0) sharkAnimator.SetTrigger(_biteId);
                }
                // The fish breaks away just as the shark arrives; it settles back later.
                f.jinkTarget = p >= 0.4f && p < 0.85f
                    ? new Vector3(bite.side * dodge.x, dodge.y * (bite.side > 0 ? 1f : -0.4f), dodge.z)
                    : Vector3.zero;
                if (p >= 1f) { bite.done = true; f.jinkTarget = Vector3.zero; }
                else
                {
                    // Smooth bell: in over the first half, back out over the second.
                    reach = p < 0.5f ? Mathf.SmoothStep(0f, 1f, p / 0.5f) : Mathf.SmoothStep(1f, 0f, (p - 0.5f) / 0.5f);
                    target = bite.fish;
                }
                _bites[b] = bite;
                break;
            }

            for (int i = 0; i < _fish.Length; i++)
            {
                ref var f = ref _fish[i];
                float rate = f.jinkTarget.sqrMagnitude > f.jink.sqrMagnitude ? 9f : 2.2f;
                f.jink = Vector3.Lerp(f.jink, f.jinkTarget, 1f - Mathf.Exp(-rate * dt));

                Vector3 pos = FishPosition(ref f, flare, time, dt);
                Vector3 vel = (pos - f.lastPos) / dt;
                f.lastPos = pos;
                if (vel.sqrMagnitude > 1e-4f)
                {
                    Vector3 fwd = vel.normalized;
                    float yawRate = Vector3.SignedAngle(f.rot * Vector3.forward, fwd, Vector3.up) / dt;
                    var look = Quaternion.LookRotation(fwd, Vector3.up);
                    f.rot = Quaternion.Slerp(f.rot, look, 1f - Mathf.Exp(-fishTurnSmoothing * dt));
                    float bank = Mathf.Clamp(-yawRate * 0.5f, -fishMaxBank, fishMaxBank);
                    f.bank = Mathf.Lerp(f.bank, bank, 1f - Mathf.Exp(-6f * dt));
                    f.body.SetPositionAndRotation(pos, f.rot * Quaternion.AngleAxis(f.bank, Vector3.forward));
                }
                else f.body.position = pos;
            }

            // Where the shark is: on the tail of the school, or lunging along a straggler's line.
            float along = _d - trail - gap;
            Vector2 offset = Vector2.zero;
            if (target >= 0)
            {
                var tf = _fish[target];
                float spread = 1f + flare * scatter;
                along = Mathf.Lerp(along, _d + tf.slot.x - biteGap, reach);
                // It aims where the fish was, not where it jinks to: a near miss.
                offset = new Vector2(tf.slot.y * spread, tf.slot.z * spread) * reach;
            }
            Vector3 t = TangentAt(_pass, along);
            Vector3 side = Vector3.Cross(Vector3.up, t).normalized;
            Vector3 sharkPos = PointAt(_pass, along) + side * offset.x + Vector3.up * offset.y;

            float anim = Mathf.Lerp(sharkAnimSpeed.y, sharkAnimSpeed.z, reach);
            MoveShark(sharkPos, dt, anim, target >= 0 && reach > 0.05f);
        }

        void MoveShark(Vector3 pos, float dt, float animSpeed, bool boosting)
        {
            if (shark == null) return;
            if (_sharkFresh) _sharkLift = Lift(pos, minClearance + 0.6f);
            else _sharkLift = SmoothLift(_sharkLift, Lift(pos, minClearance + 0.6f), dt);
            pos.y += _sharkLift;
            if (_sharkFresh)
            {
                _sharkFresh = false;
                _sharkLastPos = pos;
                _sharkBank = 0f;
                _sharkRot = Quaternion.LookRotation(TangentAt(_pass, 0f), Vector3.up);
                shark.SetPositionAndRotation(pos, _sharkRot * Quaternion.Euler(sharkEulerOffset));
            }
            Vector3 vel = (pos - _sharkLastPos) / dt;
            _sharkLastPos = pos;
            if (vel.sqrMagnitude > 1e-4f)
            {
                Vector3 fwd = vel.normalized;
                float yawRate = Vector3.SignedAngle(_sharkRot * Vector3.forward, fwd, Vector3.up) / dt;
                _sharkRot = Quaternion.Slerp(_sharkRot, Quaternion.LookRotation(fwd, Vector3.up), 1f - Mathf.Exp(-sharkTurnSmoothing * dt));
                float bank = Mathf.Clamp(-yawRate * 1.2f, -sharkMaxBank, sharkMaxBank);
                _sharkBank = Mathf.Lerp(_sharkBank, bank, 1f - Mathf.Exp(-4f * dt));
                shark.SetPositionAndRotation(pos, _sharkRot * Quaternion.AngleAxis(_sharkBank, Vector3.forward) * Quaternion.Euler(sharkEulerOffset));
            }
            else shark.position = pos;
            if (sharkAnimator != null)
            {
                sharkAnimator.SetFloat(_speedId, animSpeed);
                if (_boostId != 0) sharkAnimator.SetBool(_boostId, boosting);
            }
        }

        Vector3 FishPosition(ref Fish f, float flare, float time, float dt)
        {
            float d = _d + f.slot.x + f.jink.z;
            Vector3 t = TangentAt(_pass, d);
            Vector3 side = Vector3.Cross(Vector3.up, t).normalized;
            float spread = 1f + flare * scatter;
            float weave = Mathf.Sin(time * f.rate * Mathf.PI * 2f + f.phase) * weaveAmount;
            float bob = Mathf.Sin(time * f.rate * 1.3f * Mathf.PI * 2f + f.phase * 2f) * weaveAmount * 0.4f;
            Vector3 p = PointAt(_pass, d) + side * (f.slot.y * spread + weave + f.jink.x) + Vector3.up * (f.slot.z * spread + bob + f.jink.y);
            f.lift = dt > 0f ? SmoothLift(f.lift, Lift(p, minClearance), dt) : Lift(p, minClearance);
            p.y += f.lift;
            return p;
        }

        // How far p must rise to clear the reef just under it. The ray starts only a little above p:
        // cast from high up, it hit the tall coral and kelp overhead and lifted the shark onto them,
        // and snapped straight to that, it jumped up and down near the big coral. SmoothLift eases it.
        float Lift(Vector3 p, float clearance)
        {
            float above = clearance + 0.5f;
            return Physics.Raycast(p + Vector3.up * above, Vector3.down, out var hit, above + 20f, groundMask, QueryTriggerInteraction.Ignore)
                ? Mathf.Max(0f, hit.point.y + clearance - p.y)
                : 0f;
        }

        // Rises a little faster than it settles, so actors ease over coral and glide back down.
        float SmoothLift(float current, float target, float dt)
        {
            float rate = target > current ? liftSmoothing * 1.6f : liftSmoothing * 0.7f;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-rate * dt));
        }

        // ===================================================================
        //  CAMERA
        // ===================================================================
        void LateUpdate()
        {
            if (menuCamera == null || cameraSpot == null) return;
            float t = Time.time;
            Vector3 drift = new(Mathf.Sin(t * 0.21f), Mathf.Sin(t * 0.17f + 1.3f), Mathf.Sin(t * 0.13f + 2.1f));
            Vector3 tilt = new(Mathf.Sin(t * 0.19f + 0.7f), Mathf.Sin(t * 0.15f + 2.4f), 0f);
            menuCamera.transform.SetPositionAndRotation(
                cameraSpot.position + cameraSpot.rotation * drift * swayDistance,
                cameraSpot.rotation * Quaternion.Euler(tilt * swayAngle));
        }

        // ===================================================================
        //  PATHS (open Catmull-Rom, arc-length parametrised)
        // ===================================================================
        void BuildPasses()
        {
            _passes.Clear();
            var root = passRoot != null ? passRoot : transform;
            foreach (Transform p in root)
            {
                if (!p.gameObject.activeSelf || p.childCount < 2) continue;
                var data = new PathData { patrol = p.name.StartsWith("Patrol") };
                foreach (Transform c in p) data.pts.Add(c.position);
                Build(data);
                if (data.length > 0f) _passes.Add(data);
            }
        }

        static void Build(PathData p)
        {
            p.lut.Clear();
            p.length = 0f;
            int segs = p.pts.Count - 1;
            Vector3 prev = Spline(p, 0f);
            p.lut.Add(0f);
            for (int i = 1; i <= segs * SamplesPerSegment; i++)
            {
                Vector3 q = Spline(p, i / (float)SamplesPerSegment);
                p.length += Vector3.Distance(prev, q);
                p.lut.Add(p.length);
                prev = q;
            }
        }

        static Vector3 Pt(PathData p, int i)
        {
            int n = p.pts.Count;
            if (i < 0) return 2f * p.pts[0] - p.pts[1];
            if (i >= n) return 2f * p.pts[n - 1] - p.pts[n - 2];
            return p.pts[i];
        }

        static Vector3 Spline(PathData p, float u)
        {
            int segs = p.pts.Count - 1;
            int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, segs - 1);
            float t = u - i;
            Vector3 p0 = Pt(p, i - 1), p1 = Pt(p, i), p2 = Pt(p, i + 1), p3 = Pt(p, i + 2);
            float t2 = t * t, t3 = t2 * t;
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
        }

        // Beyond either end the path carries straight on, so actors can enter and leave off screen.
        static Vector3 PointAt(PathData p, float distance)
        {
            int n = p.pts.Count - 1;
            if (distance <= 0f) return p.pts[0] + (Spline(p, 0.05f) - p.pts[0]).normalized * distance;
            if (distance >= p.length) return p.pts[n] + (p.pts[n] - Spline(p, n - 0.05f)).normalized * (distance - p.length);
            int lo = 0, hi = p.lut.Count - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (p.lut[mid] < distance) lo = mid; else hi = mid;
            }
            float seg = p.lut[hi] - p.lut[lo];
            float f = seg > 1e-5f ? (distance - p.lut[lo]) / seg : 0f;
            return Spline(p, (lo + f) / SamplesPerSegment);
        }

        static Vector3 TangentAt(PathData p, float distance)
        {
            Vector3 d = PointAt(p, distance + 0.5f) - PointAt(p, distance - 0.5f);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.forward;
        }

        void OnDrawGizmosSelected()
        {
            var root = passRoot != null ? passRoot : transform;
            foreach (Transform p in root)
            {
                if (p.childCount < 2) continue;
                var data = new PathData { patrol = p.name.StartsWith("Patrol") };
                foreach (Transform c in p) data.pts.Add(c.position);
                Build(data);
                Gizmos.color = data.patrol ? new Color(1f, 0.4f, 0.3f) : new Color(0.4f, 0.9f, 1f);
                Vector3 prev = PointAt(data, 0f);
                for (float d = 0.5f; d <= data.length; d += 0.5f)
                {
                    Vector3 q = PointAt(data, d);
                    Gizmos.DrawLine(prev, q);
                    prev = q;
                }
            }
        }
    }
}
