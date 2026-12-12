using Mirror;
using ReefRun;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// What a fish needs to know, on the fish's own HUD (built into MatchHud's layout, so it pauses, hides and
    /// paints with the rest of it):
    ///   * the objectives panel (top left): the round's tasks with the team's shared progress, read from the
    ///     tasks' own synced state (<see cref="ReefTasks.Progress"/>). Compact by default; the objectives key
    ///     opens it to say how each task works, list the station minigames one by one, and give a short
    ///     survival guide,
    ///   * the Reef Pulse chip (bottom right): the team's one pulse a round, ready or used and by whom,
    ///   * a briefing as each round starts (full for the first rounds, one line after that),
    ///   * hints (bottom left, above the vitals) the first times a player meets food, a school, a task, the
    ///     shark, their own voice and each world event. Each is shown at most a couple of times ever
    ///     (PlayerPrefs), one at a time, and goes when the player does the thing, after a few seconds, or on the
    ///     objectives key.
    /// The shark sees none of it. Nothing here is sent anywhere; the pulse key asks <see cref="ReefPulse"/>.
    /// Styles: Resources/Hud/FishGuide.uss (+ TaskIcons.uss).
    /// </summary>
    public class FishGuide
    {
        const string PrefExpanded = "ReefRun.Guide.Expanded";
        const string PrefRounds = "ReefRun.Guide.FishRounds";
        const string PrefHint = "ReefRun.Hint.";
        /// <summary>Rounds as a fish after which the briefing shrinks to one line.</summary>
        const int FullBriefingRounds = 3;
        const float BriefSeconds = 11f, ShortBriefSeconds = 5f;
        const float HintSeconds = 7f, HintGap = 9f, QuietStart = 12f;

        readonly VisualElement _hud;
        VisualElement _panel, _rows, _more, _stations, _guide, _bar, _barFill, _pulse, _brief, _hint, _hintText;
        Label _headCount, _pulseLabel, _pulseBy, _hintTag;
        readonly Row[] _row = new Row[4];             // turtle, trash, puzzle, stations
        readonly Row[] _stationRow = new Row[3];      // leak, coral, line
        readonly ReefTasks.Tally[] _tally = new ReefTasks.Tally[ReefTasks.KindCount];
        bool _expanded;
        float _nextRefresh;

        class Row
        {
            public VisualElement root, icon, how;
            public Label name, count;
        }

        readonly FishSkillHud _skills;

        public FishGuide(VisualElement hud)
        {
            _hud = hud;
            var sheet = Resources.Load<StyleSheet>("Hud/FishGuide");
            var icons = Resources.Load<StyleSheet>("Hud/TaskIcons");
            if (sheet != null) hud.styleSheets.Add(sheet);
            if (icons != null) hud.styleSheets.Add(icons);
            _expanded = PlayerPrefs.GetInt(PrefExpanded, 0) == 1;
            BuildPanel();
            BuildPulse();
            BuildBrief();
            BuildHint();
            _skills = new FishSkillHud(hud);
            _skills.BuildPanelBlock(_more);
            hud.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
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

        // Words and key tiles in a row ("{interact}" = that action's button).
        static VisualElement Keys(VisualElement parent, string text, string cls)
        {
            var line = Box(parent, "fg-keys", cls);
            MatchHud.FillKeys(line, text, "fg-keys-text");
            return line;
        }

        void BuildPanel()
        {
            _panel = Slab(_hud, "objectives", "slab--from-left", "fg-panel");
            var head = Box(_panel, "fg-head");
            Text(head, "TASKS INFO", "fg-head-title", "cb");
            _headCount = Text(head, "", "fg-head-count", "xb");
            head.Add(InputGlyphs.Tile(GameInput.Objectives, InputSet.Fish, "fg-head-key"));
            _bar = Box(_panel, "fg-bar");
            _barFill = Box(_bar, "fg-bar-fill");

            _rows = Box(_panel, "fg-rows");
            _row[0] = MakeRow(_rows, ReefTaskKind.Turtle, "Turtle rescue",
                "Two fish bite paired knots at once. Read out the word you see.");
            _row[1] = MakeRow(_rows, ReefTaskKind.Trash, "Trash clean-up",
                "Push trash into the glowing sinkholes. The net ball needs two.");
            _row[2] = MakeRow(_rows, ReefTaskKind.Puzzle, "Reef puzzles",
                "Two fish: one reads the arrows out, the other enters them.");
            _row[3] = MakeRow(_rows, ReefTaskKind.Leak, "Stations",
                "Solo minigames. Press {interact} at one to play.");
            _row[3].root.AddToClassList("fg-row--group");
            _stations = Box(_rows, "fg-stations");
            _stationRow[0] = MakeRow(_stations, ReefTaskKind.Leak, "Leaking drums", null);
            _stationRow[1] = MakeRow(_stations, ReefTaskKind.Coral, "Bleached coral", null);
            _stationRow[2] = MakeRow(_stations, ReefTaskKind.Line, "Tangled lines", null);
            foreach (var r in _stationRow) r.root.AddToClassList("fg-row--sub");

            _more = Box(_panel, "fg-more");
            Text(_more, "Finish enough tasks and a wall lifts. If the clock runs out first, the shark sees you all for a minute (not in a school), then it lifts. More than half of you must swim out.", "fg-goal");
            _guide = Box(_more, "fg-guide");
            Text(_guide, "STAY ALIVE", "fg-guide-title", "cb");
            Keys(_guide, "{interact} Eat the food sinking from the surface", "fg-guide-line");
            Keys(_guide, "{flock_blend} Hide in a school for a few seconds", "fg-guide-line");
            Keys(_guide, "{descend} Hold on the seabed to bury yourself", "fg-guide-line");
            Keys(_guide, "{ascend} Mash it to tear free if you're caught", "fg-guide-line");
            var voice = Box(_guide, "fg-keys", "fg-guide-line");
            voice.Add(new ReefGlyph(ReefGlyph.Kind.Mic, new Color(0.17f, 0.76f, 0.77f), 20f) { name = "fg-mic" });
            Text(voice, "The shark hears voices within 20 m", "fg-keys-text");
            Keys(_guide, "{reef_pulse} Reef Pulse shows every task to the team, once. The shark hears where", "fg-guide-line");
            Keys(_guide, "Wall up: follow the EXIT marker out", "fg-guide-line");
            ApplyExpanded();
        }

        Row MakeRow(VisualElement parent, ReefTaskKind kind, string name, string how)
        {
            var r = new Row { root = Box(parent, "fg-row") };
            var line = Box(r.root, "fg-row-line");
            r.icon = Box(line, "task-icon", "fg-row-icon", RoundScreen.TaskIconClass(kind));
            r.name = Text(line, name, "fg-row-name");
            r.count = Text(line, "", "fg-row-count", "xb");
            if (how != null) r.how = Keys(r.root, how, "fg-row-how");
            return r;
        }

        void BuildPulse()
        {
            _pulse = Slab(_hud, "pulse", "slab--from-right", "fg-pulse");
            Box(_pulse, "fg-pulse-icon");
            _pulse.Add(InputGlyphs.Tile(GameInput.ReefPulseKey, InputSet.Fish, "fg-pulse-key"));
            var words = Box(_pulse, "fg-pulse-words");
            _pulseLabel = Text(words, "REEF PULSE", "fg-pulse-label", "cb");
            _pulseBy = Text(words, "", "fg-pulse-by");
        }

        void BuildBrief()
        {
            _brief = Slab(_hud, "brief", "fg-brief");
        }

        void FillBrief(bool full)
        {
            _brief.Clear();
            _brief.EnableInClassList("fg-brief--short", !full);
            var mut = MatchManager.Instance != null ? MatchManager.Instance.Mutator : RoundMutatorKind.None;
            if (mut != RoundMutatorKind.None)
                Keys(_brief, $"THIS ROUND: {RoundMutator.Title(mut)}. {RoundMutator.Blurb(mut)}", "fg-brief-line");
            if (!full)
            {
                Keys(_brief, "Do tasks, stay hidden, get out.  {reef_pulse} Reef Pulse  {objectives} Tasks Info", "fg-brief-line");
                return;
            }
            var beats = Box(_brief, "fg-beats");
            Beat(beats, "1", "DO TASKS", $"Finish {Goal()} and the exit opens");
            Beat(beats, "2", "STAY HIDDEN", "Eat, school up, go quiet when it's near");
            Beat(beats, "3", "GET OUT", "Clock at zero: the shark sees you. Last a minute");
            var foot = Box(_brief, "fg-brief-foot");
            Keys(foot, "{reef_pulse} Reef Pulse: every task shown to the team, once. The shark hears where", "fg-brief-line");
            Keys(foot, "{objectives} Tasks Info", "fg-brief-line");
            _brief.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
        }

        static string Goal()
        {
            int n = MatchManager.Instance != null ? MatchManager.Instance.TasksNeeded : 10;
            return n == 1 ? "1 task" : $"{n} tasks";
        }

        static void Beat(VisualElement parent, string n, string title, string sub)
        {
            var b = Box(parent, "fg-beat");
            Text(b, n, "fg-beat-n", "xbi");
            var words = Box(b, "fg-beat-words");
            Text(words, title, "fg-beat-title", "xb");
            Text(words, sub, "fg-beat-sub");
        }

        void BuildHint()
        {
            _hint = Slab(_hud, "hint", "slab--from-left", "fg-hint");
            _hintTag = Text(_hint, "", "fg-hint-tag", "cb");
            _hintText = Box(_hint, "fg-hint-text");
            _hint.Add(InputGlyphs.Tile(GameInput.Objectives, InputSet.Fish, "fg-hint-key"));
        }

        void ApplyExpanded()
        {
            _panel.EnableInClassList("fg-panel--open", _expanded);
            _more.EnableInClassList("hidden", !_expanded);
            _stations.EnableInClassList("hidden", !_expanded);
            foreach (var r in _row) r.how?.EnableInClassList("hidden", !_expanded);
        }

        // ------------------------------------------------------------------ per frame

        /// <summary>Every frame the HUD shows (MatchHud.LateUpdate).</summary>
        public void Tick()
        {
            var me = LocalPlayer();
            var m = MatchManager.Instance;
            bool fish = me != null && !me.IsSharkBody && !me.IsOut && m != null;
            bool running = fish && m.RoundRunning;

            _panel.EnableInClassList("hidden", !fish);
            _pulse.EnableInClassList("hidden", !fish || !m.IsPlaying && !m.PulseUsed);
            if (!fish)
            {
                _brief.EnableInClassList("hidden", true); HideHint();
                if (me != null && !me.IsSharkBody && me.IsOut && m != null)
                    _skills.TickGhost(me, m, !PauseMenu.IsOpen && !RoundScreen.ShowingResults);
                else _skills.Hide();
                return;
            }

            // (key tiles inside sentences follow the device on their own: InputGlyphs binds them)
            bool free = !PauseMenu.IsOpen && !RoundScreen.ShowingResults && !MinigameHud.IsOpen && !TrashMinigameUI.IsOpen;
            if (free && GameInput.Objectives.WasPressedThisFrame())
            {
                if (_hintShown) DismissHint(remember: true);
                else
                {
                    _expanded = !_expanded;
                    PlayerPrefs.SetInt(PrefExpanded, _expanded ? 1 : 0);
                    ApplyExpanded();
                    if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.uiClick, 0.4f);
                }
            }
            if (free && running && !me.IsHeld && GameInput.ReefPulseKey.WasPressedThisFrame())
                ReefPulse.Request(me);
            _skills.Tick(me, m, free, running);

            if (Time.unscaledTime >= _nextRefresh)
            {
                _nextRefresh = Time.unscaledTime + 0.25f;
                RefreshObjectives();
            }
            UpdatePulse(m);
            UpdateBrief(me, m);
            UpdateHints(me, m, free);
        }

        void RefreshObjectives()
        {
            ReefTasks.Progress(_tally);
            // co-op tasks: one row each; the trash clean-up counts pieces sunk, the turtle rope pairs cut
            SetRow(_row[0], _tally[(int)ReefTaskKind.Turtle]);
            SetRow(_row[1], _tally[(int)ReefTaskKind.Trash]);
            SetRow(_row[2], _tally[(int)ReefTaskKind.Puzzle]);
            var stations = default(ReefTasks.Tally);
            for (int i = 0; i < 3; i++)
            {
                var t = _tally[(int)ReefTaskKind.Leak + i];
                SetRow(_stationRow[i], t);
                stations.total += t.total;
                stations.done += t.done;
            }
            SetRow(_row[3], stations);
            _row[3].count.text = stations.Present ? (stations.Complete ? "" : $"{stations.done}/{stations.total}") + (_expanded ? "" : "  ›") : "";

            // Team progress toward the exit: whole tasks finished (the server's count) against the goal.
            ReefTasks.Whole(_tally, out int total, out _);
            var m = MatchManager.Instance;
            int done = m != null ? m.TasksDone : 0, need = m != null ? m.TasksNeeded : 0;
            _headCount.text = need > 0 ? $"{Mathf.Min(done, need)}/{need}" : "";
            _barFill.style.width = Length.Percent(need > 0 ? 100f * Mathf.Min(done, need) / need : 0f);
            _rows.EnableInClassList("hidden", total == 0);
        }

        static void SetRow(Row r, ReefTasks.Tally t)
        {
            // only tasks this round actually has
            r.root.EnableInClassList("hidden", !t.Present);
            if (!t.Present) return;
            r.root.EnableInClassList("fg-row--done", t.Complete);
            r.count.text = t.Complete ? "" : $"{t.done}/{t.total}";
            r.count.EnableInClassList("fg-row-count--done", t.Complete);
        }

        void UpdatePulse(MatchManager m)
        {
            bool used = m.PulseUsed;
            _pulse.EnableInClassList("fg-pulse--used", used);
            _pulse.EnableInClassList("fg-pulse--ready", !used && m.IsPlaying);
            string by = used ? (string.IsNullOrEmpty(m.PulseBy) ? "USED" : $"USED BY {m.PulseBy.ToUpperInvariant()}") : "ONCE PER TEAM";
            if (_pulseBy.text != by) _pulseBy.text = by;
            // just used: a short pop
            if (used && !_pulseWasUsed) _pulsePopAt = Time.unscaledTime;
            _pulseWasUsed = used;
            float since = Time.unscaledTime - _pulsePopAt;
            _pulse.style.scale = since < 0.45f ? new Scale(Vector3.one * (1f + 0.16f * Mathf.Sin(since / 0.45f * Mathf.PI))) : new StyleScale(StyleKeyword.Null);
        }
        bool _pulseWasUsed;
        float _pulsePopAt = -10f;

        // ------------------------------------------------------------------ briefing

        FishPlayer _briefShownFor;
        bool _briefFull;
        float _briefAt = -100f, _briefFor;

        void UpdateBrief(FishPlayer me, MatchManager m)
        {
            if (me != _briefShownFor && m.IsPlaying && me.RoundLive)
            {
                _briefShownFor = me;
                int rounds = PlayerPrefs.GetInt(PrefRounds, 0);
                PlayerPrefs.SetInt(PrefRounds, rounds + 1);
                _briefFull = rounds < FullBriefingRounds;
                _briefFor = _briefFull ? BriefSeconds : ShortBriefSeconds;
                _briefAt = Time.unscaledTime + 1.2f;   // just after the role banner lands
                FillBrief(_briefFull);
                _roundStartedAt = Time.unscaledTime;
            }
            float t = Time.unscaledTime - _briefAt;
            // the objectives key or swimming into a task puts it away early
            if (t > 1.5f && t < _briefFor && (GameInput.Objectives.WasPressedThisFrame() || MinigameHud.IsOpen))
                _briefFor = t + 0.01f;
            float a = t < 0f ? 0f : t < 0.4f ? t / 0.4f : t < _briefFor ? 1f : 1f - (t - _briefFor) / 0.7f;
            a = Mathf.Clamp01(a);
            _brief.EnableInClassList("hidden", a <= 0f);
            _brief.style.opacity = a;
            MatchHud.BelowBanner(_brief, BriefTopPct, ref _briefTop, a > 0f);
        }

        const float BriefTopPct = 33f;   // .fg-brief's top in FishGuide.uss
        float _briefTop = BriefTopPct;

        // ------------------------------------------------------------------ hints

        float _roundStartedAt = -100f, _lastHintEnd = -100f, _hintAt, _hintFor;
        bool _hintShown;
        string _hintId, _hintBuilt, _hintBody;
        System.Func<bool> _hintDone;
        float _nextScan, _hungerAtHint;
        WorldEventKind _lastEvent;
        MatchPhase _lastPhase;
        bool _talked;

        static bool Seen(string id, int times = 1) => PlayerPrefs.GetInt(PrefHint + id, 0) >= times;
        static void MarkSeen(string id) => PlayerPrefs.SetInt(PrefHint + id, PlayerPrefs.GetInt(PrefHint + id, 0) + 1);

        void UpdateHints(FishPlayer me, MatchManager m, bool free)
        {
            float now = Time.unscaledTime;
            if (_hintShown)
            {
                // the player did it, or time's up
                bool done = _hintDone != null && _hintDone();
                if (done || now - _hintAt > _hintFor) DismissHint(remember: false);
            }
            DrawHint(now);

            // world events and the open exit explain themselves even during the briefing
            if (m.Event != _lastEvent)
            {
                _lastEvent = m.Event;
                if (m.Event != WorldEventKind.None && m.RoundRunning) EventHint(m.Event);
            }
            if (m.Phase != _lastPhase)
            {
                if (m.Phase == MatchPhase.Escape)
                    Offer("escape", "WAY OUT", "Follow the EXIT marker. More than half of the fish must get out", 8f, null, force: true);
                _lastPhase = m.Phase;
            }

            if (_hintShown || !free || me.IsHeld || !m.IsPlaying) return;
            if (now - _roundStartedAt < QuietStart || now - _lastHintEnd < HintGap || now < _nextScan) return;
            _nextScan = now + 0.4f;
            ScanForHints(me, m);
        }

        void ScanForHints(FishPlayer me, MatchManager m)
        {
            Vector3 p = me.transform.position;
            me.TryGetComponent(out FishVitals vitals);

            // the shark is close
            foreach (var other in FishPlayer.All)
                if (other != null && other.IsSharkBody && !other.IsOut && (other.transform.position - p).sqrMagnitude < 30f * 30f)
                {
                    if (Offer("shark", "SHARK NEARBY", "Keep still, bury yourself with {descend} on the seabed, or join a school with {flock_blend}", 7f, null)) return;
                    break;
                }

            // the voice: talking, or the shark heard it
            var mic = ProximityVoice.LocalMic;
            if (Time.unscaledTime < ProximityVoice.HeardBySharkUntil &&
                Offer("heard", "IT HEARD YOU", "The shark saw where your voice came from. Swim off and go quiet", 6f, null)) return;
            if (mic != null && mic.IsSpeaking) _talked = true;
            if (_talked && Offer("voice", "VOICE", "The shark hears voices within 20 m. Keep it short when it's close", 7f, null)) return;

            // food, when getting hungry
            if (vitals != null && vitals.HungerNorm < 0.7f)
                foreach (var pellet in FoodPellet.All)
                    if (pellet != null && (pellet.transform.position - p).sqrMagnitude < 16f * 16f)
                    {
                        _hungerAtHint = vitals.HungerNorm;
                        var v = vitals;
                        if (Offer("food", "FOOD", "Food sinks from the surface. Swim into it and press {interact}", 7f,
                                  () => v != null && v.HungerNorm > _hungerAtHint + 0.05f)) return;
                        break;
                    }

            // a school to hide in (looking for one walks every schooling fish: only while the hint is still to come)
            if (!Seen("school") && me.TryGetComponent(out FishFlockBlend blend) && blend.FlockInReach)
                if (Offer("school", "SCHOOL", "Press {flock_blend} to hide in this school for a few seconds", 6f, () => blend != null && blend.IsBlending)) return;

            // a task close by: what it is and how it works
            ReefTasks.Collect(s_near);
            foreach (var e in s_near)
            {
                if ((e.at - p).sqrMagnitude > 14f * 14f) continue;
                string how = e.kind switch
                {
                    ReefTaskKind.Turtle => "Needs two fish biting paired knots at the same time. Tell each other the word you see",
                    ReefTaskKind.Trash => "Push trash into the glowing sinkhole. The big net ball needs two fish pushing together",
                    ReefTaskKind.Puzzle => "Needs two fish: one reads the arrows out loud, the other enters them",
                    _ => "A solo task. Press {interact} here to play it",
                };
                if (Offer("task." + e.kind, ReefTasks.Label(e.kind).ToUpperInvariant(), how + ". Every task brings the exit closer", 8f,
                          () => MinigameHud.IsOpen || TrashMinigameUI.IsOpen)) return;
            }

            // lost, a while in: the pulse
            if (!m.PulseUsed && Time.unscaledTime - _roundStartedAt > 50f && Time.time - ReefPulse.LastSeenAt > 30f)
                Offer("pulse", "REEF PULSE", "Lost? {reef_pulse} shows every task to your team, once a round. The shark hears where", 8f,
                      () => MatchManager.Instance != null && MatchManager.Instance.PulseUsed);
        }

        static readonly System.Collections.Generic.List<ReefTasks.Entry> s_near = new System.Collections.Generic.List<ReefTasks.Entry>();

        void EventHint(WorldEventKind kind)
        {
            string tip = kind switch
            {
                WorldEventKind.Current => "Everyone is pushed one way. Swim across it, or shelter behind rock",
                WorldEventKind.Trawler => "Its net hangs part way down. Dive under it before it reaches you",
                WorldEventKind.Nightfall => "Anything moving leaves a glowing trail. Keep still to vanish",
                WorldEventKind.Storm => "The water churns near the surface. Stay low",
                WorldEventKind.ColdLayer => "Cold water slows everyone inside it, the shark too",
                WorldEventKind.Jellyfish => "Jellyfish sting fish and shark alike. Keep clear of them",
                WorldEventKind.SandSlide => "Sand clouds are rising along the seabed",
                WorldEventKind.RedTide => "Toxic water: inside it you lose health and see little. Go around",
                WorldEventKind.Orcas => "Orcas are hunting the shark. A good time to work on tasks",
                _ => null,
            };
            if (tip == null) return;
            string title = kind switch
            {
                WorldEventKind.Current => "STRONG CURRENT",
                WorldEventKind.ColdLayer => "COLD LAYER",
                WorldEventKind.SandSlide => "SAND SLIDE",
                WorldEventKind.RedTide => "RED TIDE",
                WorldEventKind.Storm => "LIGHTNING STORM",
                _ => kind.ToString().ToUpperInvariant(),
            };
            // explained the first two times a player meets each one
            Offer("event." + kind, title, tip, 7f, null, force: true, times: 2);
        }

        /// <summary>Show a hint unless it's been seen enough. <paramref name="force"/>: over one already up.</summary>
        bool Offer(string id, string tag, string body, float seconds, System.Func<bool> done, bool force = false, int times = 1)
        {
            if (Seen(id, times)) return false;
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
            if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.uiAnnounce, 0.25f);
            return true;
        }

        void DismissHint(bool remember)
        {
            if (!_hintShown) return;
            _hintShown = false;
            _hintDone = null;
            _lastHintEnd = Time.unscaledTime;
            // putting one away with the key: this player doesn't need hints like it again either
            if (remember && _hintId != null && _hintId.StartsWith("event.")) PlayerPrefs.SetInt(PrefHint + _hintId, 9);
        }

        void HideHint()
        {
            _hintShown = false;
            _hint.EnableInClassList("hidden", true);
        }

        void DrawHint(float now)
        {
            if (_hintShown && _hintBuilt != _hintBody)
            {
                _hintBuilt = _hintBody;
                MatchHud.FillKeys(_hintText, _hintBody, "fg-hint-words");
                _hintText.Query<VisualElement>().ForEach(e => e.pickingMode = PickingMode.Ignore);
            }
            float a;
            if (_hintShown) a = Mathf.Clamp01((now - _hintAt) / 0.3f);
            else a = 1f - Mathf.Clamp01((now - _lastHintEnd) / 0.45f);
            _hint.EnableInClassList("hidden", a <= 0f);
            _hint.style.opacity = a;
            _hint.style.translate = new Translate(Mathf.Lerp(-40f, 0f, a), 0f);
        }

        static FishPlayer LocalPlayer()
        {
            if (NetworkClient.active)
                return NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.IsOfflineSandboxBody) return fp;
            return null;
        }

        /// <summary>Testing: forget every hint and the briefing count, so a new player's first round shows again.</summary>
        public static void ResetForNewPlayer()
        {
            PlayerPrefs.DeleteKey(PrefRounds);
            PlayerPrefs.DeleteKey(PrefExpanded);
            foreach (var id in new[] { "shark", "heard", "voice", "food", "school", "pulse", "escape" }) PlayerPrefs.DeleteKey(PrefHint + id);
            for (int k = 0; k < ReefTasks.KindCount; k++) PlayerPrefs.DeleteKey(PrefHint + "task." + (ReefTaskKind)k);
            for (int k = 1; k <= (int)WorldEventKind.Orcas; k++) PlayerPrefs.DeleteKey(PrefHint + "event." + (WorldEventKind)k);
        }
    }
}
