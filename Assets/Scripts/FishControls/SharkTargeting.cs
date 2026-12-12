using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FishGame
{
    /// <summary>
    /// Client-side shark "focus" system. Press <b>Lock</b> (F) to focus the fish nearest the middle of
    /// your screen; press <b>Cycle</b> (Tab) to step through the other fish in view; press Lock again to
    /// drop it. The focused fish is tinted and bracketed on screen, and <see cref="SharkAbilities"/>
    /// bites THAT fish specifically - even if others are closer to the mouth. Purely local (the flock is
    /// client-side), so it works offline and in multiplayer without any networking.
    ///
    /// Picking is done in screen space rather than with a physics raycast: flock fish have no colliders,
    /// and a fish-sized ray target would be near impossible to hit anyway.
    ///
    /// During the hunt and once the exit opens (MatchManager.FishRevealed) every player fish still in the
    /// water is revealed, except one hiding in a school:
    /// tinted and marked on screen at any distance, through rocks and fog, with arrows at the screen edge
    /// for those off to the side or behind - and any of them can be locked, however far away.
    ///
    /// The shark also hears fish talk (<see cref="ProximityVoice.SharkHeard"/>): a ripple spreads where
    /// the voice came from - a tight one on a fish close by, a wide one over the rough area of a far one,
    /// held at the screen edge when it's off to the side. A fish heard close by is tinted and can be
    /// locked for <see cref="heardSeconds"/>, through rocks and fog.
    /// </summary>
    public class SharkTargeting : MonoBehaviour
    {
        [Header("Aim / range")]
        [Tooltip("Camera whose view defines 'what you're looking at'. Auto-found if empty.")]
        [SerializeField] Camera aimCam;
        [Tooltip("Fish farther than this from the SHARK can't be focused.")]
        [SerializeField] float maxRange = 30f;
        [Tooltip("How far from the centre of the screen a fish may be and still get picked by Lock, " +
                 "as a fraction of the screen height.")]
        [Range(0.02f, 0.5f)][SerializeField] float pickRadius = 0.25f;
        [Tooltip("Layers that block line of sight (the seabed). Fish hidden behind them are skipped.")]
        [SerializeField] LayerMask occluders = 1 << 3; // Terrain

        [Header("Highlight")]
        [SerializeField] Color glowColor = new Color(1f, 0.35f, 0.15f);
        [Tooltip("Brightness of the tint on the locked fish. Above 1 glows through bloom.")]
        [SerializeField] float tintStrength = 3f;
        [Tooltip("Paint the locked fish a solid glow colour. Off = only tint its texture, which on the " +
                 "dark-blue flock fish comes out too dark to read.")]
        [SerializeField] bool solidTint = true;
        [Tooltip("Draw corner brackets around the locked fish on screen.")]
        [SerializeField] bool showMarker = true;

        [Header("Exit open: every player fish revealed")]
        [Tooltip("Tint and marker colour of the player fish once the exit opens.")]
        [SerializeField] Color revealColor = new Color(1f, 0.2f, 0.25f);

        [Header("Hearing fish talk")]
        [Tooltip("Colour of the ripples where a voice came from, and the tint on a fish heard close by.")]
        [SerializeField] Color heardColor = new Color(0.65f, 0.92f, 1f);
        [Tooltip("Brightness of the tint on a fish heard talking (or caught by the sonar). Kept well under the " +
                 "lock's: at that strength a fish close to the shark blew out to white through bloom.")]
        [SerializeField] float heardTintStrength = 0.7f;
        [Tooltip("How long a fish heard close by stays tinted and lockable (seconds).")]
        [SerializeField] float heardSeconds = 2f;
        [Tooltip("How long one ripple lasts on screen (seconds).")]
        [SerializeField] float rippleSeconds = 1.6f;

        [Header("Fish finished a task")]
        [Tooltip("Colour of the marker where the fish just finished a task.")]
        [SerializeField] Color taskColor = new Color(1f, 0.72f, 0.3f);
        [Tooltip("How long that marker stays up (seconds).")]
        [SerializeField] float taskMarkerSeconds = 12f;

        /// <summary>The fish the shark is focused on (or null). SharkAbilities reads this.</summary>
        public GameObject LockedTarget { get; private set; }

        Collider[] _body;   // the shark's own colliders, so fish hidden behind its body aren't picked
        readonly Highlight _fx = new Highlight();
        readonly List<GameObject> _candidates = new List<GameObject>();
        readonly HashSet<GameObject> _seen = new HashSet<GameObject>();
        readonly List<Pick> _visible = new List<Pick>();
        // Player fish revealed by the open exit (tinted with revealColor while they are).
        readonly HashSet<GameObject> _revealed = new HashSet<GameObject>();
        readonly List<GameObject> _revealScratch = new List<GameObject>();
        GUIStyle _revealStyle;
        string _flash;
        float _flashUntil;
        GUIStyle _flashStyle;
        // Fish heard talking close by: tinted and lockable until the time stored (Time.time).
        readonly Dictionary<GameObject, float> _heard = new Dictionary<GameObject, float>();
        readonly List<GameObject> _dropScratch = new List<GameObject>();   // fish losing a reveal or a hearing
        // Ripples where voices came from, newest last.
        readonly List<Ripple> _ripples = new List<Ripple>();
        static Texture2D s_ring;

        /// <summary>What a ripple on the shark's screen is: each has its own look, so a voice never reads as a
        /// sonar ring or the water moving.</summary>
        public enum Sense : byte { Voice, Noise, Sonar, Pulse }

        struct Ripple { public Vector3 pos; public float error; public float born; public Sense kind; }

        /// <summary>The local shark sensed something (for SharkGuide's intel and hints): what, where, how rough.</summary>
        public static event System.Action<Sense, Vector3, float> Sensed;
        /// <summary>The local shark's lock changed: the new target (null = none) and whether the old one was lost
        /// (eaten, escaped, out of range) rather than let go.</summary>
        public static event System.Action<GameObject, bool> LockChanged;
        /// <summary>A sonar sweep finished counting: how many moving fish it caught.</summary>
        public static event System.Action<int> SonarDone;

        // Lock feedback: when it landed, and where / when a lost one let go.
        float _lockedAt = -10f, _lostAt = -10f;
        Vector3 _lostPos;
        float _lastPreyCue = -10f;
        SharkAbilities _jaws;
        // Sonar contacts, shown as the pulse's front reaches them.
        readonly List<(FishPlayer fp, float at)> _sonarPending = new List<(FishPlayer, float)>();
        float _sonarSummaryAt = -1f;
        int _sonarFound;
        const float SonarFrontSpeed = 60f;   // m/s: how fast the pulse's front seems to travel

        // How fast each player fish is moving, measured here from frame to frame (remote bodies have no
        // velocity of their own), for the sonar.
        readonly Dictionary<FishPlayer, Motion> _motion = new Dictionary<FishPlayer, Motion>();
        readonly List<FishPlayer> _motionDrop = new List<FishPlayer>();
        struct Motion { public Vector3 last; public float speed; }

        // Where the fish finished tasks lately, until when (Time.time).
        readonly List<TaskMark> _tasks = new List<TaskMark>();
        struct TaskMark { public Vector3 pos; public string what; public float until; }

        struct Pick { public GameObject go; public float screenDist; }

        // The camera is detached from the body on spawn and can be destroyed with the player, so fall
        // back to whatever is rendering.
        Camera Cam => aimCam != null ? aimCam : Camera.main;

        void Awake()
        {
            if (aimCam == null) aimCam = GetComponentInChildren<Camera>(true);
            _body = GetComponents<Collider>();
            TryGetComponent(out _jaws);
        }

        void OnEnable()
        {
            ProximityVoice.SharkHeard += OnHeard;
            MatchManager.TaskDone += OnTaskDone;
        }

        void OnDisable()
        {
            ProximityVoice.SharkHeard -= OnHeard;
            MatchManager.TaskDone -= OnTaskDone;
            ClearLock();
            _sonarPending.Clear();
            _blips.Clear();
            _sonarSummaryAt = -1f;
            foreach (var f in _revealed) _fx.Remove(f);
            _revealed.Clear();
            foreach (var f in _heard.Keys) _fx.Remove(f);
            _heard.Clear();
            _ripples.Clear();
            _tasks.Clear();
        }

        void Update()
        {
            RefreshRevealed();
            RefreshHeard();
            TrackMotion();

            // Drop the lock if the fish was eaten, destroyed, or got away.
            if (LockedTarget != null && !StillValid(LockedTarget)) ClearLock(lost: true);
            TickSonar();

            if (GameInput.LockTarget.WasPressedThisFrame())
            {
                if (LockedTarget != null) ClearLock(lost: false);
                else LockNearestToCentre();
            }

            if (GameInput.CycleTarget.WasPressedThisFrame())
            {
                if (LockedTarget != null) CycleTarget();
                else LockNearestToCentre();
            }
        }

        // ---- selection ----
        void LockNearestToCentre()
        {
            GatherVisible(requireNearCentre: true);
            if (_visible.Count > 0) SetLock(_visible[0].go);
            else
            {
                Flash("Nothing in reach to lock");
                if (GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.uiBack, 0.35f, 0.8f);
            }
        }

        void CycleTarget()
        {
            GatherVisible(requireNearCentre: false);
            if (_visible.Count == 0) return;
            int i = _visible.FindIndex(p => p.go == LockedTarget);
            SetLock(_visible[(i + 1) % _visible.Count].go); // i == -1 (lock left view) -> nearest to centre
        }

        /// <summary>Fish in range, on screen and in line of sight, nearest the screen centre first.
        /// With <paramref name="requireNearCentre"/>, only those within <see cref="pickRadius"/>.</summary>
        void GatherVisible(bool requireNearCentre)
        {
            _visible.Clear();
            var cam = Cam;
            if (cam == null) return;
            GatherCandidates();

            Vector3 shark = transform.position, eye = cam.transform.position, look = cam.transform.forward;
            float range2 = maxRange * maxRange, aspect = cam.aspect;
            foreach (var f in _candidates)
            {
                Vector3 p = f.transform.position;
                bool revealed = _revealed.Contains(f) || _heard.ContainsKey(f); // any distance, seen through rocks and fog
                if (!revealed && (Buried(f) || InCover(f))) continue;
                if (!revealed && (p - shark).sqrMagnitude > range2) continue;
                // The camera sits behind the shark: fish between the two are behind you, not targets.
                if (Vector3.Dot(p - shark, look) <= 0f) continue;

                Vector3 vp = cam.WorldToViewportPoint(p);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) continue; // behind / off screen

                // Distance from the centre in screen-height units, so the pick area is round.
                float dx = (vp.x - 0.5f) * aspect, dy = vp.y - 0.5f;
                float sd = Mathf.Sqrt(dx * dx + dy * dy);
                if (requireNearCentre && sd > pickRadius) continue;

                if (!revealed && occluders != 0 && Physics.Linecast(eye, p, occluders, QueryTriggerInteraction.Ignore)) continue;
                // Deep in a sand cloud or a red tide, a fish can't be picked out from afar.
                if (!revealed && ReefConditions.Hides(p, Vector3.Distance(eye, p) * (f.TryGetComponent(out FishPlayer dark) && dark.DarkScalesOn ? 1.1f : 1f))) continue;
                if (!revealed && HiddenBehindBody(eye, p)) continue;
                _visible.Add(new Pick { go = f, screenDist = sd });
            }
            _visible.Sort((a, b) => a.screenDist.CompareTo(b.screenDist));
        }

        // The shark fills the middle of the screen, so a fish "nearest the centre" is often right
        // behind its body. Only checks our own colliders (Collider.Raycast), not the whole scene.
        bool HiddenBehindBody(Vector3 eye, Vector3 p)
        {
            if (_body == null) return false;
            var ray = new Ray(eye, p - eye);
            float dist = Vector3.Distance(eye, p);
            foreach (var c in _body)
                if (c != null && c.enabled && !c.isTrigger && c.Raycast(ray, out _, dist)) return true;
            return false;
        }

        void GatherCandidates()
        {
            _candidates.Clear();
            _seen.Clear();
            // Ambient flock fish (no colliders) — enumerated straight from the schools.
            for (int m = 0; m < BoidsManager.All.Count; m++)
            {
                var mgr = BoidsManager.All[m];
                if (mgr == null || mgr.allFish == null) continue;
                foreach (var f in mgr.allFish) if (f != null && _seen.Add(f)) _candidates.Add(f);
            }
            // Player prey fish (they carry an Edible). Flock fish may carry one too, so _seen keeps
            // each fish single — otherwise Cycle would "advance" onto a duplicate of the same fish.

            foreach (var e in FindObjectsByType<Edible>())
                if (e != null && !e.IsEaten && e.gameObject != gameObject && _seen.Add(e.gameObject))
                    _candidates.Add(e.gameObject);
        }

        // A player fish that escaped or died is gone from the reef (its body stays, hidden).
        static bool OutOfRound(GameObject f) => f.TryGetComponent(out FishPlayer fp) && (fp.IsOut || fp.IsBeingEaten);

        bool StillValid(GameObject f)
        {
            if (f == null || !f.activeInHierarchy) return false;
            if (f.TryGetComponent(out Edible e) && e.IsEaten) return false;
            if (OutOfRound(f)) return false;
            if (_revealed.Contains(f)) return true; // no running out of range once revealed
            if (!_heard.ContainsKey(f) && InCover(f)) return false; // slipped into the kelp: the lock breaks
            float grace = maxRange * 1.5f; // some slack so a fleeing fish isn't dropped instantly
            return (f.transform.position - transform.position).sqrMagnitude <= grace * grace;
        }

        // ---- lock + highlight ----
        void SetLock(GameObject fish)
        {
            if (fish == LockedTarget) return;
            var was = LockedTarget;
            LockedTarget = null;
            if (was != null) Retint(was);
            LockedTarget = fish;
            _lockedAt = Time.unscaledTime;
            _fx.Remove(fish); // a revealed fish swaps its reveal tint for the lock's
            _fx.Apply(fish, glowColor, tintStrength, solidTint);
            // the jaws set on it: a hard, low click
            var lib = GameAudio.Lib;
            if (lib != null)
            {
                GameAudio.PlayPitched(lib.uiConfirm, 0.45f, 0.62f);
                GameAudio.PlayPitched(GameAudio.Pick(lib.bites), 0.18f, 1.5f);
            }
            GameFeel.FovKick(-1.5f);
            LockChanged?.Invoke(fish, false);
        }

        /// <summary>Let go of the lock. <paramref name="lost"/>: the fish got away (or was eaten) rather than
        /// being let go, so the brackets burst off where it was.</summary>
        void ClearLock(bool lost = false)
        {
            var was = LockedTarget;
            LockedTarget = null;
            if (was == null) return;
            Retint(was);
            if (!isActiveAndEnabled) return;
            if (lost)
            {
                _lostAt = Time.unscaledTime;
                _lostPos = was.transform.position;
                if (GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.uiBack, 0.4f, 0.7f);
            }
            else if (GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.uiClick, 0.3f, 0.75f);
            LockChanged?.Invoke(null, lost);
        }

        /// <summary>How long ago (unscaled seconds) the current lock landed.</summary>
        public float LockAge => Time.unscaledTime - _lockedAt;

        /// <summary>Is any fish (a school fish or a player, the shark can't tell which) near the middle of the
        /// screen and lockable right now? For SharkGuide's first hint. Not cheap: a few times a second at most.</summary>
        public bool HasLockableNearCentre()
        {
            GatherVisible(requireNearCentre: true);
            return _visible.Count > 0;
        }

        /// <summary>Give a fish the tint it should have now: the lock's, the open exit's, a heard fish's, or none.</summary>
        void Retint(GameObject f)
        {
            if (f == null) return;
            _fx.Remove(f);
            if (f == LockedTarget) _fx.Apply(f, glowColor, tintStrength, solidTint);
            else if (_revealed.Contains(f)) _fx.Apply(f, revealColor, tintStrength, solidTint);
            else if (_heard.ContainsKey(f)) _fx.Apply(f, heardColor, heardTintStrength, solidTint);
        }

        // ---- hearing ----
        void OnHeard(Vector3 heardAt, float error, GameObject fish) => Reveal(heardAt, error, fish, heardSeconds, Sense.Voice);

        /// <summary>Every shark on this machine hears a noise (e.g. a fish twitching in the sand): a ripple at
        /// <paramref name="at"/>, and the fish tinted and lockable for a moment.</summary>
        public static void HearNoise(Vector3 at, float error, GameObject fish)
        {
            foreach (var t in FindObjectsByType<SharkTargeting>(FindObjectsInactive.Exclude))
                if (t.isActiveAndEnabled) t.Reveal(at, error, fish, t.heardSeconds, Sense.Noise);
        }

        /// <summary>Every shark on this machine is shown where a Reef Pulse was sent from (its own ripple look).</summary>
        public static void HearPulse(Vector3 origin)
        {
            foreach (var t in FindObjectsByType<SharkTargeting>(FindObjectsInactive.Exclude))
                if (t.isActiveAndEnabled) t.Reveal(origin, 0f, null, 0f, Sense.Pulse);
        }

        // Buried in the sand and not heard (or revealed): the shark doesn't see it.
        // A player fish down in a kelp forest can't be locked (unless sonar or a noise gave it away).
        static bool InCover(GameObject f) => f.TryGetComponent(out FishPlayer fp) && KelpForests.InCover(fp.transform.position);

        static bool Buried(GameObject f) => f.TryGetComponent(out FishPlayer fp) && fp.IsBuried;

        // A ripple at heardAt; a named fish is also tinted and lockable for `seconds`.
        void Reveal(Vector3 at, float error, GameObject fish, float seconds, Sense kind)
        {
            _ripples.Add(new Ripple { pos = at, error = error, born = Time.time, kind = kind });
            if (_ripples.Count > 16) _ripples.RemoveAt(0);
            if (kind != Sense.Sonar) Sensed?.Invoke(kind, at, error);
            if (fish == null || fish == gameObject) return;
            bool fresh = !_heard.ContainsKey(fish);
            float until = Time.time + seconds;
            if (fresh || _heard[fish] < until) _heard[fish] = until;
            if (fresh)
            {
                Retint(fish);
                PreyCue();
            }
        }

        // A fish has just given itself away: a low double beat, felt more than heard (not too often).
        void PreyCue()
        {
            if (Time.unscaledTime - _lastPreyCue < 2.5f || GameAudio.Lib == null) return;
            _lastPreyCue = Time.unscaledTime;
            GameAudio.PlayPitched(GameAudio.Lib.heartbeat, 0.35f, 0.8f);
        }

        // ---- sonar ----
        /// <summary>The shark's pulse: every player fish within <paramref name="radius"/> of <paramref name="from"/>
        /// moving faster than <paramref name="movingSpeed"/> is revealed (a ripple on it, tinted and lockable) for
        /// <paramref name="seconds"/>. A fish keeping still stays hidden. Returns how many were caught.</summary>
        public int SonarSweep(Vector3 from, float radius, float movingSpeed, float seconds)
        {
            // The pulse itself: one wide ring spreading from the shark.
            _ripples.Add(new Ripple { pos = from, error = radius * 0.5f, born = Time.time, kind = Sense.Sonar });
            // Who it caught is decided now; each one lights up as the pulse's front reaches it.
            _sonarPending.Clear();
            int found = 0;
            foreach (var kv in _motion)
            {
                var fp = kv.Key;
                if (fp == null || !IsHuntable(fp)) continue;
                float d = Vector3.Distance(fp.transform.position, from);
                if (d > radius) continue;
                if (kv.Value.speed < movingSpeed) continue;
                _sonarPending.Add((fp, Time.unscaledTime + d / SonarFrontSpeed));
                found++;
            }
            _sonarFound = found;
            _sonarSeconds = seconds;
            _sonarSummaryAt = Time.unscaledTime + radius / SonarFrontSpeed + 0.1f;
            return found;
        }

        float _sonarSeconds;

        // The sweep's contacts, one by one as its front passes them, each with a ping; then the count.
        void TickSonar()
        {
            float now = Time.unscaledTime;
            for (int i = _sonarPending.Count - 1; i >= 0; i--)
            {
                var (fp, at) = _sonarPending[i];
                if (now < at) continue;
                _sonarPending.RemoveAt(i);
                if (fp == null || !IsHuntable(fp)) continue;
                Reveal(fp.transform.position, 0f, fp.gameObject, _sonarSeconds, Sense.Sonar);
                _blips.Add((fp.transform.position, now));
                if (GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.sonar, 0.35f, 1.9f + 0.15f * _blips.Count);
            }
            if (_sonarSummaryAt > 0f && now >= _sonarSummaryAt && _sonarPending.Count == 0)
            {
                _sonarSummaryAt = -1f;
                int n = _sonarFound;
                Flash(n == 0 ? "Nothing moving" : n == 1 ? "1 fish moving" : $"{n} fish moving");
                if (n == 0 && GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.uiBack, 0.3f, 0.6f);
                SonarDone?.Invoke(n);
            }
            _blips.RemoveAll(b => now - b.at > 1.2f);
        }

        // Sonar contacts on screen: a hard red ping where each one was caught.
        readonly List<(Vector3 pos, float at)> _blips = new List<(Vector3, float)>();

        bool IsHuntable(FishPlayer fp) =>
            fp.gameObject != gameObject && fp.isActiveAndEnabled && !fp.IsSharkBody && !fp.IsOut && !fp.IsBeingEaten && !fp.IsBuried;

        void TrackMotion()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            foreach (var fp in FishPlayer.All)
            {
                if (fp == null || !IsHuntable(fp)) continue;
                Vector3 p = fp.transform.position;
                if (!_motion.TryGetValue(fp, out var m)) { _motion[fp] = new Motion { last = p }; continue; }
                // Smoothed over ~0.3 s, so the jitter of network updates doesn't read as swimming.
                float now = Vector3.Distance(p, m.last) / dt;
                m.speed = Mathf.Lerp(m.speed, now, 1f - Mathf.Exp(-dt / 0.3f));
                m.last = p;
                _motion[fp] = m;
            }
            _motionDrop.Clear();
            foreach (var fp in _motion.Keys) if (fp == null || !IsHuntable(fp)) _motionDrop.Add(fp);
            foreach (var fp in _motionDrop) _motion.Remove(fp);
        }

        // ---- the fish finished a task: show the shark where ----
        void OnTaskDone(Vector3 where, string what)
        {
            _tasks.Add(new TaskMark { pos = where, what = what, until = Time.time + taskMarkerSeconds });
            Flash($"Task done: {what}");
        }

        /// <summary>Where the fish finished tasks lately (for SharkGuide's intel).</summary>
        public float TaskMarkerSeconds => taskMarkerSeconds;

        // Heard fish stop being lockable once the time runs out (or they leave the water).
        void RefreshHeard()
        {
            _ripples.RemoveAll(r => Time.time - r.born > rippleSeconds);
            _tasks.RemoveAll(t => Time.time > t.until);
            if (_heard.Count == 0) return;
            _dropScratch.Clear();
            foreach (var kv in _heard)
                if (kv.Key == null || Time.time > kv.Value || !kv.Key.activeInHierarchy || OutOfRound(kv.Key))
                    _dropScratch.Add(kv.Key);
            foreach (var f in _dropScratch)
            {
                _heard.Remove(f);
                Retint(f);
            }
        }

        // During the hunt and the escape, every player fish still in the water is revealed to the shark, except
        // those hiding in a school: they drop off the shark's screen until they swim out of it.
        void RefreshRevealed()
        {
            _revealScratch.Clear();
            var match = MatchManager.Instance;
            if (match != null && match.FishRevealed)
                foreach (var fp in FishPlayer.All)
                    if (fp != null && fp.gameObject != gameObject && fp.gameObject.activeInHierarchy && !fp.IsSharkBody
                        && !fp.IsOut && !fp.IsBeingEaten && !fp.InSchool)
                        _revealScratch.Add(fp.gameObject);

            _dropScratch.Clear();
            _revealed.RemoveWhere(f =>
            {
                if (f != null && _revealScratch.Contains(f)) return false;
                _dropScratch.Add(f);
                return true;
            });
            foreach (var f in _dropScratch) Retint(f);
            foreach (var f in _revealScratch)
                if (_revealed.Add(f)) Retint(f);
        }

        // ---- on-screen feedback ----
        void Flash(string msg) => MatchHud.Flash(msg);   // shown by the HUD

        void OnGUI()
        {
            if (MatchHud.RoundOver) return;   // the results are up: no more in-round markers
            if (ScreenshotMode.Hidden) return;   // F1: the UI's hidden for a screenshot
            var cam = Cam;
            HudMarkers.Begin();
            if (cam != null && _ripples.Count > 0) DrawRipples(cam);
            if (cam != null && _tasks.Count > 0) DrawTasks(cam);
            if (cam != null && _revealed.Count > 0) DrawRevealed(cam);
            if (cam != null && _blips.Count > 0) DrawBlips(cam);
            if (showMarker && cam != null) DrawLock(cam);
        }

        GUIStyle _lockStyle;

        // The lock: brackets that snap in from wide when it lands, tighten and turn white-hot while the fish is in
        // lunge reach, with the distance under them. A lost lock's brackets burst outward and fade where it was.
        void DrawLock(Camera cam)
        {
            float now = Time.unscaledTime;
            if (_lockStyle == null)
                _lockStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            if (LockedTarget != null)
            {
                Vector3 pos = LockedTarget.transform.position;
                Vector3 sp = cam.WorldToScreenPoint(pos);
                float dist = Vector3.Distance(transform.position, pos);
                if (sp.z > 0f)
                {
                    // Brackets shrink with distance, but never below a readable size.
                    float size = Mathf.Clamp(600f / sp.z, 28f, 90f);
                    float t = Mathf.Clamp01((now - _lockedAt) / 0.18f);
                    size *= Mathf.Lerp(2.4f, 1f, 1f - (1f - t) * (1f - t));
                    bool reach = _jaws != null && _jaws.LungeReady && dist <= _jaws.LungeReach;
                    var col = glowColor;
                    if (t < 1f) col = Color.Lerp(Color.white, glowColor, t);
                    else if (reach)
                    {
                        size *= 0.82f + 0.05f * Mathf.Sin(now * 14f);
                        col = Color.Lerp(glowColor, new Color(1f, 0.9f, 0.8f), 0.5f);
                    }
                    // brackets with the distance under them, as one box kept off the HUD's panels
                    var c = HudMarkers.Place(new Vector2(sp.x, Screen.height - sp.y + 12f), new Vector2(size, size + 24f), false) - new Vector2(0f, 12f);
                    DrawBrackets(c, size, col, reach ? 3f : 2f);
                    _lockStyle.normal.textColor = col;
                    GUI.Label(new Rect(c.x - 50f, c.y + size * 0.5f + 3f, 100f, 20f), $"{dist:0} m", _lockStyle);
                }
                else
                {
                    // behind us: a marker held at the screen's edge
                    var at = HudMarkers.Place(EdgePoint(sp, Mathf.Min(Screen.width, Screen.height) * 0.06f), new Vector2(32f, 32f), true);
                    DrawBrackets(at, 26f, glowColor, 2f);
                }
            }

            float lost = now - _lostAt;
            if (LockedTarget == null && lost < 0.5f)
            {
                Vector3 sp = cam.WorldToScreenPoint(_lostPos);
                if (sp.z > 0f)
                {
                    float a = 1f - lost / 0.5f;
                    float size = Mathf.Clamp(600f / sp.z, 28f, 90f) * (1f + lost * 2.5f);
                    var c = HudMarkers.Place(new Vector2(sp.x, Screen.height - sp.y), new Vector2(size, size), false);
                    DrawBrackets(c, size, new Color(glowColor.r, glowColor.g, glowColor.b, a), 2f);
                    _lockStyle.normal.textColor = new Color(1f, 1f, 1f, a);
                    GUI.Label(new Rect(c.x - 50f, c.y - 9f, 100f, 20f), "LOST", _lockStyle);
                }
            }
        }

        // Sonar contacts: a red diamond that punches in and shrinks away where each fish was caught moving.
        void DrawBlips(Camera cam)
        {
            float now = Time.unscaledTime, inset = Mathf.Min(Screen.width, Screen.height) * 0.06f;
            foreach (var (pos, at) in _blips)
            {
                float t = Mathf.Clamp01((now - at) / 1.2f);
                Vector3 sp = cam.WorldToScreenPoint(pos);
                bool on = sp.z > 0f && sp.x > inset && sp.x < Screen.width - inset && sp.y > inset && sp.y < Screen.height - inset;
                Vector2 c = on ? HudMarkers.Place(new Vector2(sp.x, Screen.height - sp.y), new Vector2(40f, 40f), false)
                               : HudMarkers.Place(EdgePoint(sp, inset), new Vector2(40f, 40f), true);
                float s = Mathf.Lerp(34f, 12f, t);
                DrawDiamond(c, s, new Color(revealColor.r, revealColor.g, revealColor.b, 1f - t));
                if (on) DrawBrackets(c, Mathf.Lerp(20f, 70f, t), new Color(1f, 1f, 1f, 0.8f * (1f - t)), 2f);
            }
        }

        // A small bracket and distance on every revealed fish; those off screen or behind get a marker held
        // at the edge of the screen, in their direction.
        void DrawRevealed(Camera cam)
        {
            if (_revealStyle == null)
                _revealStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            _revealStyle.normal.textColor = revealColor;
            float w = Screen.width, h = Screen.height, inset = Mathf.Min(w, h) * 0.06f;

            foreach (var f in _revealed)
            {
                if (f == null || f == LockedTarget) continue;
                Vector3 pos = f.transform.position;
                Vector3 sp = cam.WorldToScreenPoint(pos);
                string metres = $"{Vector3.Distance(transform.position, pos):0} m";
                bool onScreen = sp.z > 0f && sp.x > inset && sp.x < w - inset && sp.y > inset && sp.y < h - inset;
                if (onScreen)
                {
                    float size = Mathf.Clamp(500f / sp.z, 20f, 70f);
                    var gui = HudMarkers.Place(new Vector2(sp.x, h - sp.y + 11f), new Vector2(Mathf.Max(size, 60f), size + 22f), false) - new Vector2(0f, 11f);
                    DrawBrackets(gui, size, revealColor);
                    GUI.Label(new Rect(gui.x - 50f, gui.y + size * 0.5f + 2f, 100f, 20f), metres, _revealStyle);
                    continue;
                }

                // diamond with the distance under it, as one box clear of the HUD and the other edge markers
                var at = HudMarkers.Place(EdgePoint(sp, inset) + new Vector2(0f, 10f), new Vector2(64f, 44f), true) - new Vector2(0f, 10f);
                DrawDiamond(at, 14f, revealColor);
                GUI.Label(new Rect(at.x - 50f, at.y + 10f, 100f, 20f), metres, _revealStyle);
            }
        }

        // A pulsing diamond where each task was finished, with what it was and how far; held at the screen edge
        // when it's off to the side or behind.
        void DrawTasks(Camera cam)
        {
            if (_revealStyle == null)
                _revealStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 13, fontStyle = FontStyle.Bold };
            var prevText = _revealStyle.normal.textColor;
            _revealStyle.normal.textColor = taskColor;
            float w = Screen.width, h = Screen.height, inset = Mathf.Min(w, h) * 0.06f;
            float pulse = 1f + 0.25f * Mathf.Sin(Time.time * 6f);
            foreach (var t in _tasks)
            {
                Vector3 sp = cam.WorldToScreenPoint(t.pos);
                bool onScreen = sp.z > 0f && sp.x > inset && sp.x < w - inset && sp.y > inset && sp.y < h - inset;
                string label = $"{t.what.ToUpperInvariant()}  {Vector3.Distance(transform.position, t.pos):0} m";
                // diamond with the label under it, as one box: off the HUD, fully on screen, and (held at the
                // edge) clear of the other edge markers
                float lw = Mathf.Max(_revealStyle.CalcSize(new GUIContent(label)).x + 8f, 30f);
                Vector2 box = new Vector2(lw, 48f), lift = new Vector2(0f, 10f);
                Vector2 at = HudMarkers.Place((onScreen ? new Vector2(sp.x, h - sp.y) : EdgePoint(sp, inset)) + lift, box, !onScreen) - lift;
                DrawDiamond(at, 16f * pulse, taskColor);
                GUI.Label(new Rect(at.x - lw * 0.5f, at.y + 12f, lw, 20f), label, _revealStyle);
            }
            _revealStyle.normal.textColor = prevText;
        }

        /// <summary>For a point off screen or behind: slide out from the centre toward it until the edge
        /// (GUI coordinates, y down).</summary>
        internal static Vector2 EdgePoint(Vector3 sp, float inset)
        {
            float w = Screen.width, h = Screen.height;
            var centre = new Vector2(w * 0.5f, h * 0.5f);
            Vector2 d = new Vector2(sp.x, sp.y) - centre;
            if (sp.z < 0f) d = -d;
            if (d.sqrMagnitude < 1f) d = Vector2.down;
            float k = Mathf.Min((centre.x - inset) / Mathf.Max(Mathf.Abs(d.x), 1e-3f),
                                (centre.y - inset) / Mathf.Max(Mathf.Abs(d.y), 1e-3f));
            Vector2 edge = centre + d * k;
            return new Vector2(edge.x, h - edge.y);
        }

        // A voice: rings spreading from where it came from, as wide as the guess is rough - a tight pulse on
        // a fish close by, a broad one over the area a far one is somewhere in. Off screen, a smaller pulse
        // held at the edge, in its direction.
        void DrawRipples(Camera cam)
        {
            var ring = RingTexture();
            var waves = SoundTexture();
            float h = Screen.height, inset = Mathf.Min(Screen.width, h) * 0.06f;
            float pxPerMetreAt1 = h / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            var prev = GUI.color;
            foreach (var r in _ripples)
            {
                float age = Mathf.Clamp01((Time.time - r.born) / Mathf.Max(0.05f, rippleSeconds));
                Vector3 sp = cam.WorldToScreenPoint(r.pos);
                bool onScreen = sp.z > 0f && sp.x > inset && sp.x < Screen.width - inset && sp.y > inset && sp.y < h - inset;
                Vector2 c;
                float radius;
                if (onScreen)
                {
                    c = new Vector2(sp.x, h - sp.y);
                    radius = Mathf.Clamp(Mathf.Max(r.error, 1.2f) * pxPerMetreAt1 / sp.z, 22f, h * 0.45f);
                }
                else
                {
                    c = HudMarkers.Place(EdgePoint(sp, inset), new Vector2(56f, 56f), true);
                    radius = 26f;
                }

                Color col = RippleColor(r.kind);
                // The rough area, faint and steady, so a far voice reads as "somewhere in here".
                if (onScreen && r.error > 1.5f && r.kind != Sense.Sonar)
                {
                    GUI.color = new Color(col.r, col.g, col.b, 0.22f * (1f - age));
                    GUI.DrawTexture(new Rect(c.x - radius, c.y - radius, radius * 2f, radius * 2f), ring);
                }
                // A voice is drawn as sound, not water: arcs thrown out to both sides, three beats, and a solid
                // dot where it came from. Everything else spreads as rings (sonar one hard ring, a noise two).
                bool voice = r.kind == Sense.Voice;
                int beats = voice ? 3 : r.kind == Sense.Sonar ? 1 : 2;
                for (int i = 0; i < beats; i++)
                {
                    float t = Mathf.Clamp01((age - i * (voice ? 0.18f : 0.25f)) / 0.75f);
                    if (t <= 0f) continue;
                    float s = radius * Mathf.Lerp(voice ? 0.25f : 0.15f, 1f, 1f - (1f - t) * (1f - t));
                    GUI.color = new Color(col.r, col.g, col.b, 0.95f * (1f - t));
                    GUI.DrawTexture(new Rect(c.x - s, c.y - s, s * 2f, s * 2f), voice ? waves : ring);
                }
                if (voice)
                {
                    GUI.color = new Color(col.r, col.g, col.b, 1f - age);
                    float d = Mathf.Lerp(9f, 6f, age);
                    GUI.DrawTexture(new Rect(c.x - d * 0.5f, c.y - d * 0.5f, d, d), DotTexture());
                }
            }
            GUI.color = prev;
        }

        Color RippleColor(Sense kind) => kind switch
        {
            Sense.Voice => heardColor,
            Sense.Noise => new Color(0.93f, 0.82f, 0.6f),   // sand
            Sense.Sonar => revealColor,
            _ => new Color(0.17f, 0.76f, 0.77f),            // the fish's pulse teal
        };

        static Texture2D s_sound, s_dot;

        // Sound arcs: a pair of thick arcs opening left and right, like the voice glyph, made once.
        static Texture2D SoundTexture()
        {
            if (s_sound != null) return s_sound;
            const int size = 128;
            const float outer = size * 0.5f - 2f, width = 3.5f;
            s_sound = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Vector2 v = new Vector2(x + 0.5f - size * 0.5f, y + 0.5f - size * 0.5f);
                    float d = v.magnitude;
                    float ang = Mathf.Abs(Mathf.Atan2(v.y, Mathf.Abs(v.x))) * Mathf.Rad2Deg;   // 0 = straight out to a side
                    float arc = Mathf.Clamp01((48f - ang) / 8f);
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - (outer - width)) / width) * arc;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            s_sound.SetPixels32(px);
            s_sound.Apply();
            return s_sound;
        }

        static Texture2D DotTexture()
        {
            if (s_dot != null) return s_dot;
            const int size = 32;
            s_dot = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(size * 0.5f - 1f - d) * 255f));
                }
            s_dot.SetPixels32(px);
            s_dot.Apply();
            return s_dot;
        }

        // A thin white ring with soft edges, made once.
        static Texture2D RingTexture()
        {
            if (s_ring != null) return s_ring;
            const int size = 128;
            const float outer = size * 0.5f - 1f, width = 2.5f;
            s_ring = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size * 0.5f, size * 0.5f));
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - (outer - width)) / width);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            s_ring.SetPixels32(px);
            s_ring.Apply();
            return s_ring;
        }

        internal static void DrawDiamond(Vector2 c, float size, Color col)
        {
            var prevColor = GUI.color;
            var prevMatrix = GUI.matrix;
            GUI.color = col;
            GUIUtility.RotateAroundPivot(45f, c);
            GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), Texture2D.whiteTexture);
            GUI.matrix = prevMatrix;
            GUI.color = prevColor;
        }

        internal static void DrawBrackets(Vector2 c, float size, Color col, float t = 2f)
        {
            float h = size * 0.5f, len = size * 0.3f;
            var tex = Texture2D.whiteTexture;
            var prev = GUI.color;
            GUI.color = col;
            GUI.DrawTexture(new Rect(c.x - h, c.y - h, len, t), tex);            // top-left
            GUI.DrawTexture(new Rect(c.x - h, c.y - h, t, len), tex);
            GUI.DrawTexture(new Rect(c.x + h - len, c.y - h, len, t), tex);      // top-right
            GUI.DrawTexture(new Rect(c.x + h - t, c.y - h, t, len), tex);
            GUI.DrawTexture(new Rect(c.x - h, c.y + h - t, len, t), tex);        // bottom-left
            GUI.DrawTexture(new Rect(c.x - h, c.y + h - len, t, len), tex);
            GUI.DrawTexture(new Rect(c.x + h - len, c.y + h - t, len, t), tex);  // bottom-right
            GUI.DrawTexture(new Rect(c.x + h - t, c.y + h - len, t, len), tex);
            GUI.color = prev;
        }

        // ================================================================= highlight helper
        /// <summary>Paints a fish's renderers in the glow colour via a MaterialPropertyBlock, so no
        /// materials are created or permanently changed. Sets the colour (and, for a solid tint, swaps the
        /// texture for white) on every shader we use - the flock fish are HDRP/Unlit (_UnlitColor), player
        /// fish HDRP/Lit (_BaseColor); properties a shader doesn't have are simply ignored. Emission isn't
        /// used: HDRP scales it by camera exposure, so it's invisible at sensible values underwater.</summary>
        class Highlight
        {
            static readonly int UnlitColor = Shader.PropertyToID("_UnlitColor");
            static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
            static readonly int LegacyColor = Shader.PropertyToID("_Color");
            static readonly int UnlitColorMap = Shader.PropertyToID("_UnlitColorMap");
            static readonly int BaseColorMap = Shader.PropertyToID("_BaseColorMap");
            static readonly int MainTex = Shader.PropertyToID("_MainTex");
            readonly Dictionary<GameObject, Renderer[]> _on = new Dictionary<GameObject, Renderer[]>();

            public void Apply(GameObject fish, Color color, float tint, bool solid)
            {
                if (fish == null || _on.ContainsKey(fish)) return;
                var tinted = new Color(color.r * tint, color.g * tint, color.b * tint, 1f);
                var rends = fish.GetComponentsInChildren<Renderer>();
                var mpb = new MaterialPropertyBlock();
                foreach (var r in rends)
                {
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor(UnlitColor, tinted);
                    mpb.SetColor(BaseColor, tinted);
                    mpb.SetColor(LegacyColor, tinted);
                    if (solid)
                    {
                        // colour = texture x tint, so a white texture lets the tint show at full strength.
                        mpb.SetTexture(UnlitColorMap, Texture2D.whiteTexture);
                        mpb.SetTexture(BaseColorMap, Texture2D.whiteTexture);
                        mpb.SetTexture(MainTex, Texture2D.whiteTexture);
                    }
                    r.SetPropertyBlock(mpb);
                }
                _on[fish] = rends;
            }

            public void Remove(GameObject fish)
            {
                if (fish == null || !_on.TryGetValue(fish, out var rends)) { _on.Remove(fish); return; }
                var empty = new MaterialPropertyBlock();
                foreach (var r in rends) if (r != null) r.SetPropertyBlock(empty);
                _on.Remove(fish);
            }
        }
    }
}
