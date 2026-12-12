using System.Collections.Generic;
using Mirror;
using ReefRun;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// What the shark needs to know, on the shark's own HUD (built into MatchHud's layout next to
    /// <see cref="FishGuide"/>, so it pauses, hides and paints with the rest of it). The fish's guide is calm and
    /// cooperative; this one is the hunt:
    ///   * the hunt panel (top left, a plate with a bite out of it): one pip per fish (in the water, eaten, got
    ///     out), what the shark has to do right now, how close the fish are to opening the exit, and the last few
    ///     things the shark sensed (a voice, a stirred seabed, a finished task, a Reef Pulse, a sonar sweep) with
    ///     how far and which way,
    ///   * two more rows on the ability panel: the bite (greyed while the jaws are full or dazed) and the lock,
    ///   * a briefing as each round starts (full for the first rounds, one line after that),
    ///   * hints the first time the shark meets each mechanic (none after a few rounds as the shark),
    ///   * the jaws: teeth close in from the screen's top and bottom when a catch lands, grip while it thrashes,
    ///     and snap open when it tears free.
    /// Fairness: everything here is something the shark is already shown (SharkTargeting's ripples and markers,
    /// MatchManager's synced roster and task count, ReefPulse's origin). Nothing is looked up that would place a
    /// fish the shark hasn't sensed, and a locked fish is never named or told apart from a school fish.
    /// Styles: Resources/Hud/SharkGuide.uss.
    /// </summary>
    public class SharkGuide
    {
        const string PrefRounds = "ReefRun.Guide.SharkRounds";
        const string PrefHint = "ReefRun.SharkHint.";
        const int FullBriefingRounds = 3;
        /// <summary>After this many rounds as the shark no hints show at all.</summary>
        const int HintRounds = 5;
        const float BriefSeconds = 10f, ShortBriefSeconds = 4.5f;
        const float HintSeconds = 7f, HintGap = 6f, QuietStart = 10f;
        const int IntelRows = 3;

        readonly VisualElement _hud;
        VisualElement _panel, _prey, _barFill, _intel, _brief, _hint, _hintText, _jawsTop, _jawsBottom, _jaws;
        Label _objective, _exitLabel, _hintTag;
        VisualElement _biteRow, _biteFill, _lockRow;
        Label _biteLabel, _lockLabel;
        readonly List<VisualElement> _pips = new List<VisualElement>();
        readonly IntelRow[] _rows = new IntelRow[IntelRows];

        class IntelRow { public VisualElement root, icon, arrow; public Label what, dist; }

        enum IntelKind { Voice, Noise, Task, Pulse, Sonar }

        class Intel
        {
            public IntelKind kind;
            public Vector3 at;
            public bool hasPos;
            public float error, born, until;
            public string label;
            public ReefTaskKind task;
        }

        readonly List<Intel> _feed = new List<Intel>();

        public SharkGuide(VisualElement hud)
        {
            _hud = hud;
            var sheet = Resources.Load<StyleSheet>("Hud/SharkGuide");
            if (sheet != null) hud.styleSheets.Add(sheet);
            BuildJaws();
            BuildPanel();
            BuildAbilityRows();
            BuildBrief();
            BuildHint();
            hud.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);

            SharkTargeting.Sensed += OnSensed;
            SharkTargeting.LockChanged += OnLockChanged;
            SharkTargeting.SonarDone += OnSonarDone;
            MatchManager.TaskDone += OnTaskDone;
        }

        /// <summary>MatchHud is going: stop listening.</summary>
        public void Dispose()
        {
            SharkTargeting.Sensed -= OnSensed;
            SharkTargeting.LockChanged -= OnLockChanged;
            SharkTargeting.SonarDone -= OnSonarDone;
            MatchManager.TaskDone -= OnTaskDone;
        }

        // ------------------------------------------------------------------ layout

        static VisualElement Box(VisualElement parent, params string[] cls)
        {
            var v = new VisualElement();
            foreach (var c in cls) v.AddToClassList(c);
            parent.Add(v);
            return v;
        }

        static ReefSlab Slab(VisualElement parent, string name, params string[] cls)
        {
            var s = new ReefSlab { name = name };
            s.AddToClassList("slab");
            foreach (var c in cls) s.AddToClassList(c);
            parent.Add(s);
            return s;
        }

        static Label Text(VisualElement parent, string text, params string[] cls)
        {
            var l = new Label(text);
            foreach (var c in cls) l.AddToClassList(c);
            parent.Add(l);
            return l;
        }

        void BuildJaws()
        {
            // under every panel: the first thing in the HUD
            _jaws = new VisualElement { name = "jaws" };
            _jaws.AddToClassList("sg-jaws");
            _hud.Insert(0, _jaws);
            _jawsTop = Box(_jaws, "sg-jaws-strip", "sg-jaws-top");
            _jawsBottom = Box(_jaws, "sg-jaws-strip", "sg-jaws-bottom");
        }

        void BuildPanel()
        {
            _panel = Slab(_hud, "hunt", "slab--from-left", "sg-panel");
            var head = Box(_panel, "sg-head");
            _prey = Box(head, "sg-prey");
            _objective = Text(_panel, "", "sg-objective");
            var exit = Box(_panel, "sg-exit");
            _exitLabel = Text(exit, "", "sg-exit-label", "cb");
            var bar = Box(exit, "sg-bar");
            _barFill = Box(bar, "sg-bar-fill");
            _intel = Box(_panel, "sg-intel");
            for (int i = 0; i < IntelRows; i++)
            {
                var r = new IntelRow { root = Box(_intel, "sg-intel-row") };
                r.icon = Box(r.root, "sg-intel-icon");
                r.what = Text(r.root, "", "sg-intel-what", "cb");
                r.arrow = Box(r.root, "sg-intel-arrow");
                r.dist = Text(r.root, "", "sg-intel-dist", "xb");
                _rows[i] = r;
            }
        }

        // The bite and the lock join the lunge and the sonar on the ability panel, in the same row form.
        void BuildAbilityRows()
        {
            var panel = _hud.Q("abilities");
            if (panel == null) return;
            _biteRow = AbilityRow(GameInput.Attack, "BITE", "sg-aicon--bite", out _biteFill, out _biteLabel);
            panel.Insert(0, _biteRow);
            _lockRow = AbilityRow(GameInput.LockTarget, "LOCK", "sg-aicon--lock", out _, out _lockLabel);
            _lockRow.AddToClassList("sg-arow--lock");
            panel.Add(_lockRow);
            // the layout's rows get their painted icons too
            AddIcon(panel.Q("lunge-row"), "sg-aicon--lunge");
            AddIcon(panel.Q("sonar-row"), "sg-aicon--sonar");
            panel.AddToClassList("sg-abilities");
        }

        static VisualElement AbilityRow(GameAction action, string name, string icon, out VisualElement fill, out Label label)
        {
            var row = new VisualElement();
            row.AddToClassList("arow");
            var bar = Box(row, "abar");
            fill = Box(bar, "afill");
            row.Add(InputGlyphs.Tile(action, InputSet.Shark, "akey"));
            label = Text(row, name, "alabel", "cb");
            AddIcon(row, icon);
            return row;
        }

        static void AddIcon(VisualElement row, string cls)
        {
            if (row == null) return;
            var i = new VisualElement();
            i.AddToClassList("sg-aicon");
            i.AddToClassList(cls);
            row.Add(i);
        }

        void BuildBrief() => _brief = Slab(_hud, "sbrief", "sg-brief");

        void BuildHint()
        {
            _hint = Slab(_hud, "shint", "slab--from-left", "sg-hint");
            _hintTag = Text(_hint, "", "sg-hint-tag", "cb");
            _hintText = Box(_hint, "sg-hint-text");
        }

        // ------------------------------------------------------------------ per frame

        /// <summary>Every frame the HUD shows (MatchHud.LateUpdate).</summary>
        public void Tick()
        {
            var me = LocalPlayer();
            var m = MatchManager.Instance;
            bool shark = me != null && me.IsSharkBody && !me.IsOut && m != null;
            _panel.EnableInClassList("hidden", !shark || m.Phase == MatchPhase.Warmup);
            if (!shark)
            {
                _brief.EnableInClassList("hidden", true);
                _hint.EnableInClassList("hidden", true);
                _hintShown = false;
                _jaws.EnableInClassList("hidden", true);
                return;
            }
            var jaws = me.GetComponent<SharkAbilities>();
            var aim = me.GetComponent<SharkTargeting>();
            float now = Time.unscaledTime;

            RefreshPrey(m, me);
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + 0.2f;
                RefreshObjective(m);
            }
            RefreshIntel(me);
            UpdateAbilityRows(jaws, aim);
            UpdateCatch(jaws, me);
            UpdateBrief(me, m);
            UpdateHints(m, jaws, aim, now);
        }

        float _nextRefresh;

        // ------------------------------------------------------------------ the prey

        enum Pip : byte { Alive, Gone, Out }
        readonly List<Pip> _pipState = new List<Pip>();
        readonly List<Pip> _scratch = new List<Pip>();
        readonly List<float> _pipPopAt = new List<float>();
        int _fish, _stopped, _escaped;

        /// <summary>Every fish's state, from the synced roster (offline: the bodies in the sandbox).</summary>
        void CountFish(MatchManager m, FishPlayer me)
        {
            _scratch.Clear();
            if (m.Roster.Count > 0)
            {
                foreach (var p in m.Roster)
                {
                    if (p.role == FishRole.Shark || p.outcome == PlayerOutcome.Left) continue;
                    _scratch.Add(p.outcome == PlayerOutcome.Alive ? Pip.Alive
                               : p.outcome == PlayerOutcome.Escaped || p.outcome == PlayerOutcome.Survived ? Pip.Out : Pip.Gone);
                }
            }
            else
                foreach (var fp in FishPlayer.All)
                    if (fp != null && fp != me && !fp.IsSharkBody)
                        _scratch.Add(fp.Outcome == PlayerOutcome.Alive ? Pip.Alive : fp.Outcome == PlayerOutcome.Escaped ? Pip.Out : Pip.Gone);
            _fish = _scratch.Count;
            _stopped = _escaped = 0;
            foreach (var s in _scratch)
            {
                if (s == Pip.Gone) _stopped++;
                else if (s == Pip.Out) _escaped++;
            }
        }

        /// <summary>How many fish the shark must stop to win: the fish win only if more than half get out.</summary>
        static int NeedToStop(int fish) => (fish + 1) / 2;

        void RefreshPrey(MatchManager m, FishPlayer me)
        {
            CountFish(m, me);
            while (_pips.Count < _scratch.Count)
            {
                var pip = Box(_prey, "sg-pip");
                pip.pickingMode = PickingMode.Ignore;
                _pips.Add(pip);
                _pipState.Add(Pip.Alive);
                _pipPopAt.Add(-10f);
            }
            float now = Time.unscaledTime;
            for (int i = 0; i < _pips.Count; i++)
            {
                bool shown = i < _scratch.Count;
                _pips[i].EnableInClassList("hidden", !shown);
                if (!shown) continue;
                var s = _scratch[i];
                if (s != _pipState[i])
                {
                    // a fish just went: tell the shark how it went
                    if (_pipState[i] == Pip.Alive && _hadRoster) OnFishGone(s);
                    _pipState[i] = s;
                    _pipPopAt[i] = now;
                }
                _pips[i].EnableInClassList("sg-pip--gone", s == Pip.Gone);
                _pips[i].EnableInClassList("sg-pip--out", s == Pip.Out);
                MatchHud.Pop(_pips[i], now - _pipPopAt[i], 0.45f, 0.5f);
            }
            _hadRoster = _scratch.Count > 0;
        }

        bool _hadRoster;

        void OnFishGone(Pip how)
        {
            int left = Mathf.Max(0, NeedToStop(_fish) - _stopped);
            var lib = GameAudio.Lib;
            if (how == Pip.Out)
            {
                MatchHud.Flash("ONE GOT OUT", 1.8f);
                if (lib != null) GameAudio.PlayPitched(lib.uiBack, 0.5f, 0.55f);
            }
            else
            {
                MatchHud.Flash(left == 0 ? "THE REEF IS YOURS" : left == 1 ? "ONE DOWN. ONE MORE" : $"ONE DOWN. {left} MORE", 2f);
                if (lib != null) GameAudio.PlayPitched(lib.uiConfirm, 0.45f, 0.7f);
            }
        }

        void RefreshObjective(MatchManager m)
        {
            int need = NeedToStop(_fish), left = Mathf.Max(0, need - _stopped);
            bool lost = _fish > 0 && _escaped * 2 > _fish;
            string line;
            if (_fish == 0) line = "No fish in this round";
            else if (lost) line = "Too many got out. Take the rest anyway";
            else if (left == 0) line = "The reef is yours. Hunt the rest";
            else
            {
                string n = left == 1 ? "1 more" : $"{left}";
                line = m.Phase switch
                {
                    MatchPhase.Hunt => $"They're exposed. Stop {n} before the wall lifts",
                    MatchPhase.Escape => $"The wall is up. Stop {n} at the gap",
                    _ => _stopped == 0 ? $"Stop {left} before they open the exit" : $"Stop {n} before they open the exit",
                };
            }
            if (_objective.text != line) _objective.text = line;

            // how close the fish are to opening the exit (the synced count, the same the fish see)
            bool open = m.Phase == MatchPhase.Escape;
            int done = m.TasksDone, needed = m.TasksNeeded;
            string exit = open ? "EXIT OPEN" : m.Phase == MatchPhase.Hunt ? "HUNT" : needed > 0 ? $"EXIT  {Mathf.Min(done, needed)}/{needed}" : "EXIT";
            if (_exitLabel.text != exit) _exitLabel.text = exit;
            float frac = open ? 1f : m.Phase == MatchPhase.Hunt ? (m.HuntDuration > 0f ? m.RemainingSeconds / m.HuntDuration : 0f)
                       : needed > 0 ? Mathf.Clamp01((float)done / needed) : 0f;
            _barFill.style.width = Length.Percent(100f * frac);
            _barFill.EnableInClassList("sg-bar-fill--hot", frac >= 0.7f || open);
        }

        // ------------------------------------------------------------------ intel

        void OnSensed(SharkTargeting.Sense kind, Vector3 at, float error)
        {
            if (!IAmShark()) return;
            switch (kind)
            {
                case SharkTargeting.Sense.Voice:
                    Add(IntelKind.Voice, at, true, error, 8f, "VOICE");
                    Offer("voice", "THEY TALKED", "Rings mark the voice. Tight rings: close and exact. Wide faint ones: somewhere in there. A fish heard close by can be locked for a moment", 9f, null);
                    break;
                case SharkTargeting.Sense.Noise:
                    Add(IntelKind.Noise, at, true, error, 6f, "SAND STIRRED");
                    Offer("noise", "SAND STIRRED", "Something buried moved. It's under the sand where the rings start", 7f, null);
                    break;
                case SharkTargeting.Sense.Pulse:
                    Add(IntelKind.Pulse, at, true, 0f, ReefPulse.SharkOriginSeconds, "REEF PULSE");
                    Offer("pulse", "REEF PULSE", "A fish sent that wave. Swim back along it to the marker where it started", 9f, null, force: true);
                    break;
            }
        }

        void OnTaskDone(Vector3 where, string what)
        {
            if (!IAmShark()) return;
            var me = LocalPlayer();
            float hold = me != null && me.TryGetComponent(out SharkTargeting t) ? t.TaskMarkerSeconds : 12f;
            var e = Add(IntelKind.Task, where, true, 0f, hold, string.IsNullOrEmpty(what) ? "TASK" : what.ToUpperInvariant());
            e.task = TaskKindOf(what);
            Offer("task", "TASK DONE", "Finishing a task gives a fish away. The marker holds for a few seconds: get there first", 8f, null, force: true);
        }

        void OnSonarDone(int found)
        {
            if (!IAmShark()) return;
            Add(IntelKind.Sonar, Vector3.zero, false, 0f, 5f, found == 0 ? "SONAR  NOTHING MOVING" : found == 1 ? "SONAR  1 MOVING" : $"SONAR  {found} MOVING");
            Offer("sonar", "SONAR", "It shows fish that are swimming within 40 m of you. One holding still stays hidden", 8f, null);
            _sonarUsed = true;
        }

        void OnLockChanged(GameObject now, bool lost)
        {
            if (now != null) _lockPopAt = Time.unscaledTime;
            else if (lost) _lockLostAt = Time.unscaledTime;
        }

        float _lockPopAt = -10f, _lockLostAt = -10f;

        Intel Add(IntelKind kind, Vector3 at, bool hasPos, float error, float seconds, string label)
        {
            // the same voice heard again a moment later: one line, refreshed
            float now = Time.unscaledTime;
            foreach (var old in _feed)
                if (old.kind == kind && hasPos && (old.at - at).sqrMagnitude < 8f * 8f && now < old.until)
                {
                    old.at = at;
                    old.error = error;
                    old.until = now + seconds;
                    old.born = now;
                    _feed.Remove(old);
                    _feed.Insert(0, old);
                    return old;
                }
            var e = new Intel { kind = kind, at = at, hasPos = hasPos, error = error, born = now, until = now + seconds, label = label };
            _feed.Insert(0, e);
            if (_feed.Count > IntelRows) _feed.RemoveAt(_feed.Count - 1);
            return e;
        }

        // The task's name as the station reports it ("Leak sealed", "Coral cleaned", "Turtle freed" ...).
        static ReefTaskKind TaskKindOf(string what)
        {
            string w = (what ?? "").ToLowerInvariant();
            if (w.Contains("turtle")) return ReefTaskKind.Turtle;
            if (w.Contains("trash") || w.Contains("sinkhole")) return ReefTaskKind.Trash;
            if (w.Contains("puzzle")) return ReefTaskKind.Puzzle;
            if (w.Contains("leak") || w.Contains("drum")) return ReefTaskKind.Leak;
            if (w.Contains("coral")) return ReefTaskKind.Coral;
            if (w.Contains("line") || w.Contains("tangle")) return ReefTaskKind.Line;
            return (ReefTaskKind)255;
        }

        static readonly string[] IntelIcon = { "sg-intel-icon--voice", "sg-intel-icon--noise", "sg-intel-icon--task", "sg-intel-icon--pulse", "sg-intel-icon--sonar" };

        void RefreshIntel(FishPlayer me)
        {
            float now = Time.unscaledTime;
            _feed.RemoveAll(e => now > e.until);
            _intel.EnableInClassList("hidden", _feed.Count == 0);
            var cam = WaterFx.ViewCamera != null ? WaterFx.ViewCamera : Camera.main;
            for (int i = 0; i < IntelRows; i++)
            {
                var r = _rows[i];
                bool on = i < _feed.Count;
                r.root.EnableInClassList("hidden", !on);
                if (!on) continue;
                var e = _feed[i];
                for (int k = 0; k < IntelIcon.Length; k++) r.icon.EnableInClassList(IntelIcon[k], k == (int)e.kind && !(e.kind == IntelKind.Task && (int)e.task < ReefTasks.KindCount));
                for (int k = 0; k < ReefTasks.KindCount; k++)
                    r.icon.EnableInClassList(RoundScreen.TaskIconClass((ReefTaskKind)k), e.kind == IntelKind.Task && (int)e.task == k);
                r.icon.EnableInClassList("task-icon", e.kind == IntelKind.Task && (int)e.task < ReefTasks.KindCount);
                if (r.what.text != e.label) r.what.text = e.label;
                r.root.EnableInClassList("sg-intel-row--voice", e.kind == IntelKind.Voice);
                r.root.EnableInClassList("sg-intel-row--pulse", e.kind == IntelKind.Pulse);

                r.arrow.EnableInClassList("hidden", !e.hasPos || cam == null);
                if (e.hasPos && cam != null)
                {
                    Vector3 d = e.at - me.transform.position;
                    float metres = d.magnitude;
                    string dist = e.error > 1.5f ? $"~{metres:0} m" : $"{metres:0} m";
                    if (r.dist.text != dist) r.dist.text = dist;
                    // which way, from where the camera looks: up = ahead
                    Vector3 fwd = cam.transform.forward; fwd.y = 0f;
                    d.y = 0f;
                    float ang = fwd.sqrMagnitude > 1e-4f && d.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(fwd, d, Vector3.up) : 0f;
                    r.arrow.style.rotate = new Rotate(new Angle(ang + 90f, AngleUnit.Degree));   // the chevron points left
                }
                else if (r.dist.text != "") r.dist.text = "";
                // a new line flashes in, and everything fades in its last seconds
                float age = now - e.born, life = e.until - now;
                r.root.style.opacity = Mathf.Clamp01(life / 2f) * (age < 0.15f ? 0.4f + age * 4f : 1f);
                r.root.EnableInClassList("sg-intel-row--new", age < 0.6f);
            }
        }

        // ------------------------------------------------------------------ abilities

        void UpdateAbilityRows(SharkAbilities jaws, SharkTargeting aim)
        {
            if (_biteRow == null || jaws == null) return;
            float now = Time.unscaledTime;
            _biteFill.style.width = Length.Percent(jaws.BiteCharge * 100f);
            _biteRow.EnableInClassList("arow--ready", jaws.BiteReady);
            string bite = jaws.IsHolding ? "HOLDING" : jaws.DazedFor > 0.05f ? "DAZED" : "BITE";
            if (_biteLabel.text != bite) _biteLabel.text = bite;

            bool locked = aim != null && aim.LockedTarget != null;
            _lockRow.EnableInClassList("arow--ready", locked);
            _lockRow.EnableInClassList("sg-arow--lost", !locked && now - _lockLostAt < 0.6f);
            string l = locked ? "LOCKED" : now - _lockLostAt < 0.6f ? "LOST" : "LOCK";
            if (_lockLabel.text != l) _lockLabel.text = l;
            MatchHud.Pop(_lockRow, now - _lockPopAt, 0.3f, 0.12f);
        }

        // ------------------------------------------------------------------ the catch

        bool _wasHolding;
        float _jawsShut, _jawsSnapAt = -10f;

        // The teeth close in from the top and bottom of the screen as the catch lands, grip tighter as the fish
        // tires, and snap back open if it tears free.
        void UpdateCatch(SharkAbilities jaws, FishPlayer me)
        {
            float now = Time.unscaledTime, dt = Time.unscaledDeltaTime;
            bool holding = jaws != null && jaws.IsHolding;
            if (holding && !_wasHolding)
            {
                MatchHud.Flash("GOT ONE!", 1.4f);
                Offer("bite", "GOT ONE", "It can still tear free by thrashing, and you'll be dazed. A fish you grazed first can't", 8f, null, force: true);
            }
            if (!holding && _wasHolding)
            {
                if (jaws != null && jaws.DazedFor > 0.1f)
                {
                    _jawsSnapAt = now;
                    MatchHud.Flash("IT TORE FREE", 1.6f);
                    Offer("freed", "IT GOT LOOSE", "It's hurt and bleeding. Stay on it before it finds a school", 7f, null, force: true);
                }
            }
            _wasHolding = holding;

            // how hard the jaws close: on the catch, eased by how hard the fish is fighting
            float target = 0f;
            if (holding)
            {
                float fight = 0f;
                foreach (var fp in FishPlayer.All)
                    if (fp != null && fp != me && fp.IsHeld) { fight = Mathf.Max(fight, fp.StruggleMeter); }
                target = Mathf.Lerp(1f, 0.45f, fight);
            }
            _jawsShut = Mathf.MoveTowards(_jawsShut, target, dt * (target > _jawsShut ? 7f : 3f));
            float snap = now - _jawsSnapAt < 0.35f ? 1f - (now - _jawsSnapAt) / 0.35f : 0f;
            bool show = _jawsShut > 0.01f || snap > 0f;
            _jaws.EnableInClassList("hidden", !show);
            if (!show) return;
            // shut = the strip's full height of teeth in from each edge; a thrash jitters them
            const float strip = 120f;
            float jitter = holding ? Mathf.Sin(now * 37f) * 6f * (1f - target) : 0f;
            float off = strip * (1f - _jawsShut) + snap * 50f - jitter;
            _jawsTop.style.translate = new Translate(0f, -off);
            _jawsBottom.style.translate = new Translate(0f, off);
            _jaws.style.opacity = Mathf.Clamp01(_jawsShut * 2f + snap);
        }

        // ------------------------------------------------------------------ briefing

        FishPlayer _briefShownFor;
        float _briefAt = -100f, _briefFor, _roundStartedAt = -100f;
        const float BriefTopPct = 31f;   // .sg-brief's top in SharkGuide.uss
        float _briefTop = BriefTopPct;
        int _roundsAsShark;
        bool _sonarUsed;

        void UpdateBrief(FishPlayer me, MatchManager m)
        {
            if (me != _briefShownFor && m.IsPlaying && me.RoundLive)
            {
                _briefShownFor = me;
                _roundsAsShark = PlayerPrefs.GetInt(PrefRounds, 0);
                PlayerPrefs.SetInt(PrefRounds, _roundsAsShark + 1);
                bool full = _roundsAsShark < FullBriefingRounds;
                _briefFor = full ? BriefSeconds : ShortBriefSeconds;
                _briefAt = Time.unscaledTime + 1.2f;   // just after the role banner lands
                _roundStartedAt = Time.unscaledTime;
                _sonarUsed = false;
                _feed.Clear();
                FillBrief(full, m);
            }
            float t = Time.unscaledTime - _briefAt;
            // starting the hunt puts it away
            if (t > 1.5f && t < _briefFor && (GameInput.Attack.WasPressedThisFrame() || GameInput.Lunge.WasPressedThisFrame() || GameInput.Sonar.WasPressedThisFrame()))
                _briefFor = t + 0.01f;
            float a = t < 0f ? 0f : t < 0.35f ? t / 0.35f : t < _briefFor ? 1f : 1f - (t - _briefFor) / 0.6f;
            a = Mathf.Clamp01(a);
            _brief.EnableInClassList("hidden", a <= 0f);
            _brief.style.opacity = a;
            MatchHud.BelowBanner(_brief, BriefTopPct, ref _briefTop, a > 0f);
            _brief.style.scale = new Scale(Vector3.one * Mathf.Lerp(1.06f, 1f, Mathf.Clamp01(t / 0.35f)));
        }

        void FillBrief(bool full, MatchManager m)
        {
            CountFish(m, _briefShownFor);
            int fish = Mathf.Max(_fish, 1), need = NeedToStop(fish);
            _brief.Clear();
            _brief.EnableInClassList("sg-brief--short", !full);
            if (m.Mutator != RoundMutatorKind.None)
            {
                var mline = Box(_brief, "fg-keys", "sg-brief-line");
                MatchHud.FillKeys(mline, $"THIS ROUND: {RoundMutator.Title(m.Mutator)}. {RoundMutator.Blurb(m.Mutator)}", "fg-keys-text");
            }
            if (!full)
            {
                var line = Box(_brief, "fg-keys", "sg-brief-line");
                MatchHud.FillKeys(line, $"Stop {need} of {fish}. Listen, lock on, bite.  {{lock_target}} Lock  {{sonar}} Sonar", "fg-keys-text");
                return;
            }
            Text(_brief, "THE HUNT", "sg-brief-title", "xbi");
            var beats = Box(_brief, "sg-beats");
            string prey = fish == 1 ? "One fish is" : fish == 3 ? "Three fish are" : $"{fish} fish are";
            Beat(beats, "HUNT", $"{prey} out there. Stop {need} and they lose");
            Beat(beats, "LISTEN", "Voices and finished tasks give them away. Follow the rings");
            Beat(beats, "STRIKE", "Lock on, then bite or lunge. Sonar finds fish on the move");
            var foot = Box(_brief, "sg-brief-foot");
            foreach (var k in new[] { "{attack} Bite", "{lunge} Lunge", "{lock_target} Lock", "{sonar} Sonar" })
            {
                var line = Box(foot, "fg-keys", "sg-brief-line");
                MatchHud.FillKeys(line, k, "fg-keys-text");
            }
            _brief.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        static void Beat(VisualElement parent, string title, string sub)
        {
            var b = Box(parent, "sg-beat");
            Box(b, "sg-beat-mark");
            var words = Box(b, "sg-beat-words");
            Text(words, title, "sg-beat-title", "xbi");
            Text(words, sub, "sg-beat-sub");
        }

        // ------------------------------------------------------------------ hints

        float _lastHintEnd = -100f, _hintAt, _hintFor, _nextScan;
        bool _hintShown;
        string _hintId, _hintBuilt, _hintBody;
        System.Func<bool> _hintDone;

        static bool Seen(string id) => PlayerPrefs.GetInt(PrefHint + id, 0) >= 1;
        static void MarkSeen(string id) => PlayerPrefs.SetInt(PrefHint + id, PlayerPrefs.GetInt(PrefHint + id, 0) + 1);

        void UpdateHints(MatchManager m, SharkAbilities jaws, SharkTargeting aim, float now)
        {
            if (_hintShown)
            {
                bool done = _hintDone != null && _hintDone();
                if (done || now - _hintAt > _hintFor) DismissHint();
            }
            DrawHint(now);

            // things the shark goes looking for: the lock when a fish is in reach, the sonar if it's never used
            if (_hintShown || !m.RoundRunning || PauseMenu.IsOpen || jaws == null || jaws.IsHolding) return;
            if (now - _roundStartedAt < QuietStart || now - _lastHintEnd < HintGap || now < _nextScan) return;
            _nextScan = now + 0.5f;
            if (aim != null && aim.LockedTarget == null && !Seen("lock") && aim.HasLockableNearCentre())
            {
                var a = aim;
                if (Offer("lock", "LOCK ON", "{lock_target} locks the fish nearest your aim, and your bites go for it. {cycle_target} picks the next one", 8f,
                          () => a != null && a.LockedTarget != null)) return;
            }
            if (!_sonarUsed && now - _roundStartedAt > 55f && jaws.SonarReady)
                Offer("sonar_idle", "LOST THEM?", "{sonar} Sonar shows any fish swimming within 40 m", 7f, () => _sonarUsed);
        }

        /// <summary>Show a hint unless it's been seen, or this player has been the shark often enough not to
        /// need any. <paramref name="force"/>: over one already up.</summary>
        bool Offer(string id, string tag, string body, float seconds, System.Func<bool> done, bool force = false)
        {
            if (_roundsAsShark >= HintRounds || Seen(id)) return false;
            if (_hintShown && !force) return false;
            MarkSeen(id);
            _hintShown = true;
            _hintId = id;
            _hintTag.text = tag;
            _hintBody = body;
            _hintBuilt = null;
            _hintAt = Time.unscaledTime;
            _hintFor = seconds;
            _hintDone = done;
            if (GameAudio.Lib != null) GameAudio.PlayPitched(GameAudio.Lib.uiAnnounce, 0.2f, 0.8f);
            return true;
        }

        void DismissHint()
        {
            if (!_hintShown) return;
            _hintShown = false;
            _hintDone = null;
            _lastHintEnd = Time.unscaledTime;
        }

        void DrawHint(float now)
        {
            if (_hintShown && _hintBuilt != _hintBody)
            {
                _hintBuilt = _hintBody;
                MatchHud.FillKeys(_hintText, _hintBody, "sg-hint-words");
                _hintText.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
            }
            float a = _hintShown ? Mathf.Clamp01((now - _hintAt) / 0.25f) : 1f - Mathf.Clamp01((now - _lastHintEnd) / 0.4f);
            _hint.EnableInClassList("hidden", a <= 0f);
            _hint.style.opacity = a;
            _hint.style.translate = new Translate(Mathf.Lerp(-40f, 0f, a), 0f);
        }

        // ------------------------------------------------------------------ helpers

        static bool IAmShark()
        {
            var me = LocalPlayer();
            return me != null && me.IsSharkBody && !me.IsOut;
        }

        static FishPlayer LocalPlayer()
        {
            if (NetworkClient.active)
                return NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.IsOfflineSandboxBody) return fp;
            return null;
        }

        /// <summary>Testing: forget the shark's hints and briefing count.</summary>
        public static void ResetForNewPlayer()
        {
            PlayerPrefs.DeleteKey(PrefRounds);
            foreach (var id in new[] { "lock", "voice", "noise", "pulse", "task", "sonar", "sonar_idle", "bite", "freed" })
                PlayerPrefs.DeleteKey(PrefHint + id);
        }
    }
}
