using System.Collections.Generic;
using Mirror;
using ReefRun;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// The round's on-screen moments, drawn with UI Toolkit in the lobby's style:
    ///   * at the start, what you are and what to do ("Survive and escape" / "Hunt down all other players"),
    ///   * when the clock runs out, which wall has lifted, plus a marker pointing to the way out,
    ///   * for a fish, a name tag and distance on every other fish (FishAllies adds a glow on their bodies),
    ///   * caught in the shark's jaws: mash to break free (meter, and how long before it swallows),
    ///   * your own outcome (escaped / eaten / died) and, while you spectate, who you're watching,
    ///   * at the end, the results: who escaped, who was eaten, and which side won - with Play again /
    ///     Back to lobby for the host and Leave for everyone.
    ///
    /// Created by the local player's body in the game scene (alongside MatchHud), so it goes with the scene.
    /// Everything here is read from MatchManager and the local player; it sends nothing.
    /// Styles: Resources/RoundScreen.uss. Panel: Resources/RoundScreenPanel (drawn under the launch overlay).
    /// </summary>
    public class RoundScreen : MonoBehaviour
    {
        /// <summary>The results are up: the mouse belongs to their buttons, not the camera.</summary>
        public static bool ShowingResults { get; private set; }

        /// <summary>Bottom of the role / alert banner while it's up (fading in, held or fading out), as a fraction
        /// of the screen's height from the top; -1 when there's none.</summary>
        public static float BannerBottom01
        {
            get
            {
                var s = s_instance;
                if (s == null || s._banner == null || s._root == null || s._bannerShownAt < 0f || ShowingResults) return -1f;
                Rect r = s._root.worldBound, b = s._banner.worldBound;
                if (!(r.height > 0f) || !(b.height > 0f)) return -1f;
                return (b.yMax - r.y) / r.height;
            }
        }

        static RoundScreen s_instance;

        /// <summary>Show the round screen in the current (game) scene, once.</summary>
        public static void Show()
        {
            if (s_instance != null) return;
            s_instance = new GameObject("RoundScreen").AddComponent<RoundScreen>();
        }

        const string MainMenuScene = "01 - MainMenu";
        const string FallbackLobbyScene = "02 - ReefRunLobby";

        UIDocument _doc;
        VisualElement _root;
        VisualElement _banner, _marker, _spectate, _results, _columns, _buttons;
        VisualElement _struggle, _struggleFill, _struggleTimeFill;
        Label _struggleSub;
        VisualElement _allyLayer;
        readonly List<Mark> _allyTags = new List<Mark>();
        VisualElement _tagLayer;
        readonly List<Mark> _taskTags = new List<Mark>();
        VisualElement _pulseLayer, _pulseOrigin;
        Label _pulseOriginLabel;
        readonly List<Mark> _pulseMarks = new List<Mark>();
        int _markerMetres = int.MinValue, _pulseOriginMetres = int.MinValue;

        // A marker over something in the world, and what its labels last said: a frame only writes text when
        // it changes (a new string, a re-layout and a redraw of the panel each time).
        class Mark
        {
            public VisualElement root, icon;
            public Label label, distance;
            public int metres = int.MinValue;
            public int kind = -1;
            public string text;
            public bool caught;
        }

        // Pulse markers made up front, so the pulse's frame doesn't build them (one per task; more are made if
        // a map has more).
        const int PulseMarksReady = 24;
        float _struggleShown;
        bool _wasHeld;
        Label _bannerEyebrow, _bannerTitle, _bannerSub, _markerLabel, _spectateName, _spectateHint;
        Label _resTitle, _resYou, _resSub, _resShark, _resLeft, _resWait;
        VisualElement _resYouSlab;
        Button _playAgain, _toLobby, _leave;

        float _bannerShownAt = -1f, _bannerHold;
        FishPlayer _introFor, _outcomeFor;
        PlayerOutcome _lastOutcome;
        MatchPhase _lastPhase = MatchPhase.Warmup;
        float _nextResultsRefresh;
        bool _leaving;
        int _spectateHintGlyphs = -1;
        const string SpectateKeysHint = "Left click: next player. Right click: previous";

        void Awake()
        {
            _doc = gameObject.AddComponent<UIDocument>();
            _doc.panelSettings = Resources.Load<PanelSettings>("RoundScreenPanel");
        }

        void OnDestroy()
        {
            if (s_instance == this) s_instance = null;
            ShowingResults = false;
        }

        void Start() => Build();

        // ------------------------------------------------------------------ layout

        void Build()
        {
            _root = _doc.rootVisualElement;
            if (_root == null) return;
            var sheet = Resources.Load<StyleSheet>("RoundScreen");
            if (sheet != null) _root.styleSheets.Add(sheet);
            _root.AddToClassList("rs-root");
            _root.pickingMode = PickingMode.Ignore;

            // Banner: the headline on a block in the role's colour, the goal on a navy block under it.
            _banner = Box(_root, "rs-banner");
            _bannerEyebrow = Text(Slab(_banner, "rs-banner-loud"), "rs-eyebrow");
            var bannerBody = Slab(_banner, "rs-banner-body");
            _bannerTitle = Text(bannerBody, "rs-title");
            _bannerSub = Text(bannerBody, "rs-sub");

            _allyLayer = Box(_root, "rs-ally-layer");
            _allyLayer.pickingMode = PickingMode.Ignore;

            _tagLayer = Box(_root, "rs-tag-layer");
            _tagLayer.pickingMode = PickingMode.Ignore;

            // Reef Pulse: a fish's markers on every task, and the shark's marker on where the pulse came from.
            var icons = Resources.Load<StyleSheet>("Hud/TaskIcons");
            if (icons != null) _root.styleSheets.Add(icons);
            _pulseLayer = Box(_root, "rs-tag-layer");
            _pulseLayer.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < PulseMarksReady; i++) _pulseMarks.Add(NewPulseMark());
            _pulseOrigin = Box(_root, "rs-pulse-origin");
            Box(_pulseOrigin, "rs-pulse-origin-ring");
            _pulseOriginLabel = Text(Slab(_pulseOrigin, "rs-pulse-origin-slab"), "rs-pulse-origin-label");
            SetPickingIgnore(_pulseOrigin);
            _pulseOrigin.style.display = DisplayStyle.None;

            _marker = Box(_root, "rs-marker");
            Box(_marker, "rs-diamond");
            _markerLabel = Text(Slab(_marker, "rs-marker-slab"), "rs-marker-label");

            _spectate = Box(_root, "rs-spectate");
            var card = Slab(_spectate, "rs-spectate-card");
            Text(card, "rs-spec-eyebrow", "SPECTATING");
            _spectateName = Text(card, "rs-spec-name");
            _spectateHint = Text(card, "rs-spec-hint", SpectateKeysHint);

            _struggle = Box(_root, "rs-struggle");
            Text(Slab(_struggle, "rs-struggle-loud"), "rs-struggle-title", "BREAK FREE!");
            var keys = Box(_struggle, "rs-struggle-keys");
            Text(keys, "rs-struggle-key", "MASH");
            // SPACE on keyboard; on a controller, the glyph of whatever button "ascend" is on.
            InputGlyphs.Bind(Text(keys, "rs-key", "SPACE"), GameInput.Ascend, InputSet.Fish, "SPACE");
            var bar = Box(_struggle, "rs-struggle-bar");
            _struggleFill = Box(bar, "rs-struggle-fill");
            var time = Box(_struggle, "rs-struggle-time");
            _struggleTimeFill = Box(time, "rs-struggle-time-fill");
            _struggleSub = Text(Slab(_struggle, "rs-struggle-note"), "rs-struggle-sub");

            // Results: the main menu's skeleton - a big title top-left, who ended up where on a navy block,
            // and the host's next step as the one orange block bottom-left.
            _results = Box(_root, "rs-results");
            var top = Box(_results, "rs-top");
            _resTitle = Text(top, "rs-res-title");
            var line = Box(top, "rs-res-line");
            _resYouSlab = Slab(line, "rs-res-you-slab");
            _resYou = Text(_resYouSlab, "rs-res-you");
            _resSub = Text(line, "rs-res-sub");

            var board = Slab(_results, "rs-board");
            _columns = Box(board, "rs-columns");
            _resShark = Text(board, "rs-shark-line");
            _resLeft = Text(board, "rs-left-line");

            var nav = Box(_results, "rs-nav");
            _playAgain = new Button(PlayAgain);
            _playAgain.AddToClassList("rs-btn-primary");
            var playSlab = Slab(_playAgain, "rs-primary-slab");
            playSlab.pickingMode = PickingMode.Ignore;
            Text(playSlab, "rs-primary-label", "PLAY AGAIN").pickingMode = PickingMode.Ignore;
            nav.Add(_playAgain);
            _buttons = Slab(nav, "rs-buttons");
            _toLobby = Btn(_buttons, "BACK TO LOBBY", BackToLobby);
            _leave = Btn(_buttons, "LEAVE GAME", Leave);
            _resWait = Text(nav, "rs-wait", "Waiting for the host to start the next round...");

            foreach (var e in new[] { _banner, _marker, _spectate, _struggle })
                SetPickingIgnore(e);
            _struggle.style.display = DisplayStyle.None;
            _results.style.display = DisplayStyle.None;
            // Controller: move between the results' buttons, A presses.
            UiPad.Register(_results, null, () => _playAgain, priority: 5);
            _marker.style.display = DisplayStyle.None;
            _spectate.style.display = DisplayStyle.None;
            _banner.style.opacity = 0f;

            PaintedSkin.Apply(_root, "RoundPainted");   // the hand-painted look (off: PaintedSkin.Enabled)
        }

        static VisualElement Box(VisualElement parent, string cls)
        {
            var v = new VisualElement();
            v.AddToClassList(cls);
            parent.Add(v);
            return v;
        }

        // The menus' leaning navy block (ReefSlab), coloured and sized from RoundScreen.uss.
        static ReefSlab Slab(VisualElement parent, string cls)
        {
            var s = new ReefSlab();
            s.AddToClassList("slab");
            s.AddToClassList(cls);
            parent.Add(s);
            return s;
        }

        static Label Text(VisualElement parent, string cls, string text = "")
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        static Button Btn(VisualElement parent, string text, System.Action onClick, string extra = null)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("rs-btn");
            if (extra != null) b.AddToClassList(extra);
            parent.Add(b);
            return b;
        }

        static void SetPickingIgnore(VisualElement e)
        {
            e.pickingMode = PickingMode.Ignore;
            foreach (var child in e.Children()) SetPickingIgnore(child);
        }

        Mark NewPulseMark()
        {
            var k = new Mark { root = Box(_pulseLayer, "rs-pulse") };
            k.icon = Box(Box(k.root, "rs-pulse-badge"), "task-icon");
            var slab = Slab(k.root, "rs-pulse-slab");
            k.label = Text(slab, "rs-pulse-label");
            k.distance = Text(slab, "rs-pulse-distance");
            SetPickingIgnore(k.root);
            k.root.style.display = DisplayStyle.None;
            return k;
        }

        // "12 m" on a marker, written only when the whole metres change.
        static void ShowMetres(Mark k, float metres)
        {
            int m = Mathf.RoundToInt(metres);
            if (m == k.metres) return;
            k.metres = m;
            k.distance.text = m + " m";
        }

        /// <summary>This machine's fish is in the shark's jaws (struggling, or being swallowed): the break-free
        /// meter is all it sees - no task markers, tags, exit marker or HUD panels.</summary>
        public static bool Caught(FishPlayer me) =>
            me != null && !me.IsSharkBody && !me.IsOut && (me.IsHeld || me.IsBeingEaten);

        // ------------------------------------------------------------------ per frame

        void Update()
        {
            if (_root == null) return;
            var m = MatchManager.Instance;
            var me = LocalPlayer();

            if (m != null)
            {
                WatchForMoments(m, me);
                _lastPhase = m.Phase;
            }

            UpdateStruggle(me);
            UpdateBanner();
            UpdateMarker(m, me);
            UpdateAllies(me);
            TaskTags.Tick(me, ViewCamera(me));
            UpdateTaskTags(me);
            ReefPulse.Tick(me);
            UpdatePulseMarkers(me);
            UpdatePulseOrigin(me);
            UpdateSpectating(me);
            UpdateResults(m, me);
        }

        void WatchForMoments(MatchManager m, FishPlayer me)
        {
            if (m.Phase != MatchPhase.Playing) _introFor = null;      // a new round gets its jingle again
            // Your role and goal, as the round starts (and again if F8 hands you the other body mid-round).
            if (me != null && me != _introFor && m.Phase == MatchPhase.Playing && me.RoundLive && !me.IsOut)
            {
                bool first = _introFor == null;                 // the jingle marks the start, not an F8 body swap
                _introFor = me;
                if (first && GameAudio.Lib != null) GameAudio.Jingle(GameAudio.Lib.jingleRoundStart);
                if (me.IsSharkBody)
                    Banner("YOU ARE THE SHARK", "HUNT DOWN ALL OTHER PLAYERS",
                           "Catch the fish before they finish their tasks and escape", "shark", 6f);
                else
                    Banner("YOU ARE A FISH", "SURVIVE AND ESCAPE",
                           "Finish tasks to lift a wall, then swim through it to escape", "fish", 6f);
            }

            // The clock ran out before the tasks were done: the hunt.
            if (m.Phase == MatchPhase.Hunt && _lastPhase != MatchPhase.Hunt)
            {
                int secs = Mathf.RoundToInt(m.HuntDuration);
                string span = secs % 60 == 0 ? (secs == 60 ? "ONE MINUTE" : $"{secs / 60} MINUTES") : $"{secs} SECONDS";
                string sub = me != null && me.IsSharkBody
                    ? "Every fish is revealed to you. Catch them before the wall lifts"
                    : me != null && !me.IsOut
                        ? "The shark can see you, unless you hide in a school. Stay alive and the wall lifts"
                        : "The shark can see every fish";
                Banner("TIME'S UP", $"SURVIVE {span}", sub, "alert", 6f);
                if (GameAudio.Lib != null) GameAudio.Play(GameAudio.Lib.rumble, 0.8f);
            }

            // The exit opened (enough tasks, or the hunt is over): say which wall lifted.
            if (m.Phase == MatchPhase.Escape && _lastPhase != MatchPhase.Escape)
            {
                string wall = ArenaWalls.Instance != null ? ArenaWalls.Instance.NameOf(m.ExitWall) : "";
                string title = string.IsNullOrEmpty(wall) ? "THE WAY OUT IS OPEN" : $"THE {wall.ToUpperInvariant()} WALL HAS LIFTED";
                string sub = me != null && me.IsSharkBody
                    ? "Every fish is revealed to you - don't let them escape!"
                    : me != null && !me.IsOut
                        ? "Swim through the gap to escape!"
                        : "The fish are making a run for it";
                Banner(_lastPhase == MatchPhase.Hunt ? "HUNT OVER" : "TASKS DONE", title, sub, "alert", 7f);
                if (GameAudio.Lib != null)
                {
                    GameAudio.Play(GameAudio.Lib.exitOpen, 0.9f);
                    GameAudio.Play(GameAudio.Lib.rumble, 0.8f);
                }
            }

            // We're out of the round.
            if (me != _outcomeFor) { _outcomeFor = me; _lastOutcome = me != null ? me.Outcome : PlayerOutcome.Alive; }
            if (me != null && me.Outcome != _lastOutcome)
            {
                _lastOutcome = me.Outcome;
                PlayOutcome(me);
                const string watch = "You can watch the others until the round ends";
                switch (me.Outcome)
                {
                    case PlayerOutcome.Escaped: Banner("YOU MADE IT", "YOU ESCAPED!", watch, "fish", 5f); break;
                    case PlayerOutcome.Eaten: Banner("CAUGHT", "YOU WERE EATEN", watch, "shark", 5f); break;
                    case PlayerOutcome.Died:
                        if (me.IsSharkBody) Banner("OUT OF STRENGTH", "YOU STARVED", "The fish still in the water survive", "alert", 5f);
                        else Banner("OUT OF STRENGTH", "YOU DIED", watch, "shark", 5f);
                        break;
                    case PlayerOutcome.Survived: Banner("THE SHARK IS GONE", "YOU SURVIVED!", "Nothing left to hunt you", "fish", 5f); break;
                }
            }
        }

        // Caught: the break-free meter, how long until the shark swallows, and how fast to mash (faster when
        // hurt). Tearing free gets a banner.
        void UpdateStruggle(FishPlayer me)
        {
            bool held = me != null && me.IsHeld && !ShowingResults;
            if (_wasHeld && me != null && !me.IsHeld && !me.IsBeingEaten && !me.IsOut)
                Banner("TORE FREE", "YOU BROKE FREE!", "You're hurt and bleeding - swim for it!", "fish", 3f);
            if (held && !_wasHeld) _struggleShown = 0f;
            _wasHeld = me != null && me.IsHeld;

            _struggle.style.display = held ? DisplayStyle.Flex : DisplayStyle.None;
            if (!held) return;
            if (GameAudio.Lib != null) GameAudio.Loop("heartbeat", GameAudio.Lib.heartbeat, 0.75f);

            // The meter comes from the host a few times a second; ease toward it so it doesn't step.
            _struggleShown = Mathf.MoveTowards(_struggleShown, me.StruggleMeter, Time.unscaledDeltaTime * 2.5f);
            _struggleFill.style.width = Length.Percent(_struggleShown * 100f);
            float left = me.StruggleSeconds > 0f ? me.StruggleSecondsLeft / me.StruggleSeconds : 0f;
            _struggleTimeFill.style.width = Length.Percent(Mathf.Clamp01(left) * 100f);
            _struggle.EnableInClassList("pressed", Time.unscaledTime - me.LastStrugglePress < 0.07f);

            int health = me.TryGetComponent(out FishVitals v) ? Mathf.RoundToInt(v.HealthNorm * 100f) : 100;
            _struggleSub.text = me.CanBreakFree
                ? $"Health {health}%. Mash faster than {me.StruggleHoldRate:0.#} a second"
                : $"Health {health}%. Still wounded from the last bite, too weak to tear free";
        }

        // Your own fate gets a sting: a bright one for making it, a sad one (and a ghostly breath) for not.
        static void PlayOutcome(FishPlayer me)
        {
            var lib = GameAudio.Lib;
            if (lib == null) return;
            switch (me.Outcome)
            {
                case PlayerOutcome.Escaped:
                case PlayerOutcome.Survived:
                    GameAudio.Jingle(lib.jingleEscaped);
                    break;
                case PlayerOutcome.Eaten:
                case PlayerOutcome.Died:
                    GameAudio.Jingle(lib.jingleLost);
                    GameAudio.Play(lib.ghost, 0.6f);
                    break;
            }
        }

        void Banner(string eyebrow, string title, string sub, string tone, float hold)
        {
            _bannerEyebrow.text = eyebrow;
            _bannerTitle.text = title;
            _bannerSub.text = sub;
            _banner.EnableInClassList("fish", tone == "fish");
            _banner.EnableInClassList("shark", tone == "shark");
            _banner.EnableInClassList("alert", tone == "alert");
            _bannerShownAt = Time.unscaledTime;
            _bannerHold = hold;
        }

        // Fade in, hold, fade out.
        void UpdateBanner()
        {
            float a = 0f;
            if (_bannerShownAt >= 0f && !ShowingResults)
            {
                float t = Time.unscaledTime - _bannerShownAt;
                a = t < 0.4f ? t / 0.4f : t < 0.4f + _bannerHold ? 1f : 1f - (t - 0.4f - _bannerHold) / 0.8f;
                // Done only once it has faded out - it also starts at 0, on the frame it's shown.
                if (t >= 0.4f + _bannerHold + 0.8f) _bannerShownAt = -1f;
            }
            _banner.style.opacity = Mathf.Clamp01(a);
        }

        // A marker on the way out: on the open wall, level with you, the nearest stretch of the gap. Held at
        // the edge of the screen when it's off to the side or behind.
        void UpdateMarker(MatchManager m, FishPlayer me)
        {
            var walls = ArenaWalls.Instance;
            var cam = ViewCamera(me);
            bool show = m != null && walls != null && cam != null && m.ExitWall >= 0 && !m.IsOver
                        && me != null && !me.IsOut && !Caught(me) && !ShowingResults;
            _marker.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;

            Vector3 eye = cam.transform.position;
            Vector3 exit = walls.ExitPointNear(m.ExitWall, eye);
            Place(_marker, cam, exit, 0.08f);
            int metres = Mathf.RoundToInt(Vector3.Distance(eye, exit));
            if (metres != _markerMetres) { _markerMetres = metres; _markerLabel.text = $"EXIT  {metres} m"; }
        }

        // Put a marker over a world point; when that's off to the side or behind, hold it at the edge of the
        // screen in its direction. Returns false when it had to be held at the edge.
        bool Place(VisualElement marker, Camera cam, Vector3 world, float insetFraction)
        {
            Vector3 sp = cam.WorldToScreenPoint(world);
            float w = Screen.width, h = Screen.height, inset = Mathf.Min(w, h) * insetFraction;
            var p = new Vector2(sp.x, sp.y);
            bool behind = sp.z < 0f;
            bool onScreen = !behind && p.x >= inset && p.x <= w - inset && p.y >= inset && p.y <= h - inset;
            if (!onScreen)
            {
                var c = new Vector2(w * 0.5f, h * 0.5f);
                Vector2 d = p - c;
                if (behind) d = -d;
                if (d.sqrMagnitude < 1f) d = Vector2.down;
                float k = Mathf.Min((c.x - inset) / Mathf.Max(Mathf.Abs(d.x), 1e-3f),
                                    (c.y - inset) / Mathf.Max(Mathf.Abs(d.y), 1e-3f));
                p = c + d * (behind ? k : Mathf.Min(k, 1f));
            }

            float scale = _root.resolvedStyle.width > 0f ? _root.resolvedStyle.width / w : 1f;
            marker.style.left = p.x * scale;
            marker.style.top = (h - p.y) * scale;
            return onScreen;
        }

        // A name tag and distance over every other fish still in the water (the fish's screen only), held at
        // the edge of the screen when they're out of view, so a scattered group can find each other.
        void UpdateAllies(FishPlayer me)
        {
            var cam = ViewCamera(me);
            bool show = cam != null && me != null && !me.IsSharkBody && !me.IsOut && !Caught(me) && !ShowingResults;
            int n = show ? FishAllies.Marked.Count : 0;

            while (_allyTags.Count < n)
            {
                var a = new Mark { root = Box(_allyLayer, "rs-ally") };
                Box(a.root, "rs-ally-pip");
                var tagSlab = Slab(a.root, "rs-ally-slab");
                a.label = Text(tagSlab, "rs-ally-name");
                a.distance = Text(tagSlab, "rs-ally-distance");
                SetPickingIgnore(a.root);
                _allyTags.Add(a);
            }

            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < _allyTags.Count; i++)
            {
                var a = _allyTags[i];
                if (i >= n) { a.root.style.display = DisplayStyle.None; continue; }
                var fish = FishAllies.Marked[i];
                a.root.style.display = DisplayStyle.Flex;
                Vector3 above = fish.transform.position + Vector3.up * 0.8f;
                bool inView = Place(a.root, cam, above, 0.08f);
                a.root.EnableInClassList("edge", !inView);
                bool caught = fish.IsBeingEaten;
                a.root.EnableInClassList("caught", caught);
                string who = fish.PlayerName;
                if (caught != a.caught || a.text != who)
                {
                    a.caught = caught;
                    a.text = who;
                    a.label.text = caught ? $"{who}  CAUGHT!" : who;
                }
                ShowMetres(a, Vector3.Distance(eye, fish.transform.position));
            }
        }

        // The tasks this fish has tagged (TaskTags - its screen only): a marker on each with how far off it is,
        // held at the edge of the screen when it's out of view, fading out over its last few seconds.
        void UpdateTaskTags(FishPlayer me)
        {
            var cam = ViewCamera(me);
            bool show = cam != null && me != null && !me.IsSharkBody && !me.IsOut && !Caught(me) && !ShowingResults;
            var tags = TaskTags.Active;
            int n = show ? tags.Count : 0;

            while (_taskTags.Count < n)
            {
                var t = new Mark { root = Box(_tagLayer, "rs-tag") };
                Box(t.root, "rs-tag-diamond");
                t.label = Text(Slab(t.root, "rs-tag-slab"), "rs-tag-label");
                SetPickingIgnore(t.root);
                _taskTags.Add(t);
            }

            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < _taskTags.Count; i++)
            {
                var t = _taskTags[i];
                if (i >= n || !TaskTags.Where(tags[i].task, out Vector3 at)) { t.root.style.display = DisplayStyle.None; continue; }
                t.root.style.display = DisplayStyle.Flex;
                bool inView = Place(t.root, cam, at + Vector3.up * 1.5f, 0.08f);
                t.root.EnableInClassList("edge", !inView);
                int metres = Mathf.RoundToInt(Vector3.Distance(eye, at));
                if (metres != t.metres || t.text != tags[i].label)
                {
                    t.metres = metres;
                    t.text = tags[i].label;
                    t.label.text = $"{t.text.ToUpperInvariant()}  {metres} m";
                }
                t.root.style.opacity = Mathf.Clamp01((tags[i].until - Time.time) / 5f);
            }
        }

        // The Reef Pulse's markers (a living fish's screen only - the shark is never sent them): the task's
        // painted icon, what it is and how far, held at the screen's edge when it's out of view. Each one
        // appears as the wave reaches it and fades over its last seconds.
        void UpdatePulseMarkers(FishPlayer me)
        {
            var cam = ViewCamera(me);
            bool show = cam != null && me != null && !me.IsSharkBody && !me.IsOut && !Caught(me) && !ShowingResults;
            var marks = ReefPulse.Markers;
            int n = show ? marks.Count : 0;

            while (_pulseMarks.Count < n) _pulseMarks.Add(NewPulseMark());

            Vector3 eye = cam != null ? cam.transform.position : Vector3.zero;
            for (int i = 0; i < _pulseMarks.Count; i++)
            {
                var p = _pulseMarks[i];
                float a = i < n ? ReefPulse.Alpha(marks[i]) : 0f;
                if (a <= 0f) { p.root.style.display = DisplayStyle.None; continue; }
                var k = marks[i];
                Vector3 at = k.task != null && ReefTasks.Where(k.task, out Vector3 live) ? live : k.at;
                p.root.style.display = DisplayStyle.Flex;
                bool inView = Place(p.root, cam, at + Vector3.up * 1.6f, 0.07f);
                p.root.EnableInClassList("edge", !inView);
                if (p.kind != (int)k.kind)
                {
                    p.kind = (int)k.kind;
                    TaskIcon(p.icon, k.kind);
                    p.label.text = ReefTasks.Label(k.kind).ToUpperInvariant();
                }
                ShowMetres(p, Vector3.Distance(eye, at));
                p.root.style.opacity = a;
            }
            if (n > 0) SpreadEdgeMarks();
        }

        readonly List<VisualElement> _edgeMarks = new List<VisualElement>();
        readonly List<Vector2> _edgeAt = new List<Vector2>(), _edgeSize = new List<Vector2>();
        readonly List<Rect> _hudBlocks = new List<Rect>();

        // Tasks that lie the same way off screen all land on one spot of the edge, and the corners are taken by
        // the HUD's panels. Slide the edge-held pulse markers along their edge until they clear each other and
        // the HUD. Markers in view stay exactly over their task.
        void SpreadEdgeMarks()
        {
            float pw = _root.resolvedStyle.width, ph = _root.resolvedStyle.height;
            if (!(pw > 0f) || !(ph > 0f)) return;
            _edgeMarks.Clear(); _edgeAt.Clear(); _edgeSize.Clear();
            foreach (var mark in _pulseMarks)
            {
                var root = mark.root;
                if (root.style.display != DisplayStyle.Flex || !root.ClassListContains("edge")) continue;
                _edgeMarks.Add(root);
                _edgeAt.Add(new Vector2(root.style.left.value.value, root.style.top.value.value));
                Rect l = root.layout;
                _edgeSize.Add(new Vector2(l.width > 1f ? l.width : 72f, l.height > 1f ? l.height : 72f) + new Vector2(6f, 6f));
            }
            if (_edgeMarks.Count == 0) return;
            MatchHud.Blocks(_hudBlocks);
            float inset = Mathf.Min(pw, ph) * 0.07f;

            for (int pass = 0; pass < 12; pass++)
            {
                for (int i = 0; i < _edgeAt.Count; i++)
                {
                    Vector2 p = _edgeAt[i], s = _edgeSize[i];
                    // On the left or right edge a marker slides up and down; on the top or bottom, sideways.
                    bool side = Mathf.Min(p.x, pw - p.x) <= Mathf.Min(p.y, ph - p.y);
                    for (int j = 0; j < _edgeAt.Count; j++)
                    {
                        if (j == i) continue;
                        Vector2 d = p - _edgeAt[j], lim = (s + _edgeSize[j]) * 0.5f;
                        if (Mathf.Abs(d.x) >= lim.x || Mathf.Abs(d.y) >= lim.y) continue;
                        float along = side ? d.y : d.x, need = (side ? lim.y : lim.x) - Mathf.Abs(along);
                        float dir = along > 0f || (along == 0f && i > j) ? 1f : -1f;
                        if (side) p.y += dir * need * 0.5f; else p.x += dir * need * 0.5f;
                    }
                    foreach (var f in _hudBlocks)
                    {
                        var b = new Rect(f.x * pw - s.x * 0.5f, f.y * ph - s.y * 0.5f, f.width * pw + s.x, f.height * ph + s.y);
                        if (!b.Contains(p)) continue;
                        if (side) p.y = Clear(p.y, b.yMin, b.yMax, inset, ph - inset);
                        else p.x = Clear(p.x, b.xMin, b.xMax, inset, pw - inset);
                    }
                    p.x = Mathf.Clamp(p.x, inset, pw - inset);
                    p.y = Mathf.Clamp(p.y, inset, ph - inset);
                    _edgeAt[i] = p;
                }
            }
            for (int i = 0; i < _edgeMarks.Count; i++)
            {
                _edgeMarks[i].style.left = _edgeAt[i].x;
                _edgeMarks[i].style.top = _edgeAt[i].y;
            }
        }

        // Out of [min, max] by the nearer way that stays on screen (lo..hi).
        internal static float Clear(float v, float min, float max, float lo, float hi)
        {
            bool toMin = v - min <= max - v;
            if (toMin && min < lo) toMin = false;
            else if (!toMin && max > hi) toMin = true;
            return toMin ? min : max;
        }

        /// <summary>Show <paramref name="kind"/>'s painted icon on an element (TaskIcons.uss).</summary>
        public static void TaskIcon(VisualElement icon, ReefTaskKind kind)
        {
            for (int k = 0; k < ReefTasks.KindCount; k++)
                icon.EnableInClassList(TaskIconClass((ReefTaskKind)k), k == (int)kind);
        }

        public static string TaskIconClass(ReefTaskKind kind) => s_iconClasses[(int)kind];

        static readonly string[] s_iconClasses = IconClasses();
        static string[] IconClasses()
        {
            var names = new string[ReefTasks.KindCount];
            for (int k = 0; k < names.Length; k++) names[k] = "task-icon--" + ((ReefTaskKind)k).ToString().ToLowerInvariant();
            return names;
        }

        // The shark: where the last Reef Pulse came from, for a few seconds (the wave itself shows it too).
        void UpdatePulseOrigin(FishPlayer me)
        {
            var cam = ViewCamera(me);
            float left = ReefPulse.SharkOriginUntil - Time.time;
            bool show = cam != null && me != null && me.IsSharkBody && !me.IsOut && !ShowingResults && left > 0f;
            _pulseOrigin.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            Vector3 at = ReefPulse.SharkOrigin;
            bool inView = Place(_pulseOrigin, cam, at, 0.08f);
            _pulseOrigin.EnableInClassList("edge", !inView);
            int metres = Mathf.RoundToInt(Vector3.Distance(cam.transform.position, at));
            if (metres != _pulseOriginMetres) { _pulseOriginMetres = metres; _pulseOriginLabel.text = $"PULSE  {metres} m"; }
            _pulseOrigin.style.opacity = Mathf.Clamp01(left / 2f);
        }

        void UpdateSpectating(FishPlayer me)
        {
            var spec = Spectator.Active;
            bool show = spec != null && me != null && me.IsOut && !ShowingResults;
            _spectate.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (!show) return;
            var who = spec.Watching;
            string side = who != null && who.IsSharkBody ? "<color=#ff6b6b>SHARK</color>" : "<color=#2cc3c4>FISH</color>";
            _spectateName.text = who == null ? "Nobody left in the water" : $"{who.PlayerName}   {side}";
            _spectateHint.style.display = who != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (_spectateHintGlyphs != GameInput.GlyphVersion)
            {
                _spectateHintGlyphs = GameInput.GlyphVersion;
                _spectateHint.text = GameInput.UsingPad
                    ? $"{InputGlyphs.Name(GameInput.SpectateNext)}: next player. {InputGlyphs.Name(GameInput.SpectatePrevious)}: previous"
                    : SpectateKeysHint;
            }
        }

        // ------------------------------------------------------------------ results

        void UpdateResults(MatchManager m, FishPlayer me)
        {
            bool over = m != null && m.IsOver;
            if (over != ShowingResults)
            {
                ShowingResults = over;
                _results.style.display = over ? DisplayStyle.Flex : DisplayStyle.None;
                _results.EnableInClassList("shown", false);
                if (over) _results.schedule.Execute(() => _results.AddToClassList("shown")).StartingIn(30);
                if (over && GameAudio.Lib != null)
                {
                    // Won or lost, from this player's side: fish win together, the shark wins alone.
                    bool fishWin = m.Phase == MatchPhase.FishWin;
                    bool won = me != null && (me.IsSharkBody ? !fishWin : fishWin);
                    GameAudio.Jingle(!won ? GameAudio.Lib.jingleLost : fishWin ? GameAudio.Lib.jingleFishWin : GameAudio.Lib.jingleSharkWin);
                }
                _nextResultsRefresh = 0f;
            }
            if (!over) return;

            // The buttons need the mouse.
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;

            if (Time.unscaledTime < _nextResultsRefresh) return;
            _nextResultsRefresh = Time.unscaledTime + 0.5f;
            FillResults(m, me);
        }

        void FillResults(MatchManager m, FishPlayer me)
        {
            bool fishWin = m.Phase == MatchPhase.FishWin;
            _resTitle.text = fishWin ? "THE FISH WIN" : "THE SHARK WINS";
            _resTitle.EnableInClassList("fish", fishWin);
            _resTitle.EnableInClassList("shark", !fishWin);

            var escaped = new List<string>();
            var survived = new List<string>();
            var eaten = new List<string>();
            var died = new List<string>();
            var sharks = new List<string>();
            var left = new List<string>();
            string myName = me != null ? me.PlayerName : null;
            int fish = 0;
            bool sharkStarved = false, sharkLeft = false;
            foreach (var p in m.Roster)
            {
                string name = p.name == myName ? $"{p.name}  <color=#8fb0bb>(you)</color>" : p.name;
                if (p.role == FishRole.Shark)
                {
                    if (p.outcome == PlayerOutcome.Died) sharkStarved = true;
                    if (p.outcome == PlayerOutcome.Left) { sharkLeft = true; left.Add(p.name); }
                    else sharks.Add(name);
                    continue;
                }
                if (p.outcome == PlayerOutcome.Left) { left.Add(p.name); continue; }
                fish++;
                if (p.outcome == PlayerOutcome.Escaped) escaped.Add(name);
                else if (p.outcome == PlayerOutcome.Survived) survived.Add(name);
                else if (p.outcome == PlayerOutcome.Eaten) eaten.Add(name);
                else died.Add(name);
            }

            // The round ended early because no shark was left: say why, then how the fish did.
            int madeIt = escaped.Count + survived.Count;
            string why = sharkStarved ? "The shark starved" : sharkLeft && sharks.Count == 0 ? "The shark left the game" : null;
            string tally = fishWin ? $"{madeIt} of {fish} fish made it"
                         : madeIt == 0 ? (fish == 1 ? "The fish didn't make it" : "No fish made it")
                         : $"Only {madeIt} of {fish} fish made it - more than half had to";
            if (why == null && survived.Count == 0)
                tally = fishWin ? $"{escaped.Count} of {fish} fish escaped"
                      : escaped.Count == 0 ? (fish == 1 ? "The fish didn't escape" : "No fish escaped")
                      : $"Only {escaped.Count} of {fish} fish escaped - more than half had to";
            _resSub.text = (why != null ? $"{why}: {tally.Substring(0, 1).ToLowerInvariant()}{tally.Substring(1)}" : tally).ToUpperInvariant();

            // Did *you* win? Fish win together, the shark wins alone.
            bool known = me != null;
            bool won = known && (me.IsSharkBody ? !fishWin : fishWin);
            _resYouSlab.style.display = known ? DisplayStyle.Flex : DisplayStyle.None;
            _resYou.text = won ? "YOU WON" : "YOU LOST";
            _resYouSlab.EnableInClassList("won", won);
            _resYouSlab.EnableInClassList("lost", !won);

            _columns.Clear();
            if (escaped.Count > 0 || survived.Count == 0) Column("ESCAPED", "escaped", escaped, "Nobody escaped");
            if (survived.Count > 0) Column("SURVIVED", "escaped", survived, null);
            Column("EATEN BY THE SHARK", "eaten", eaten, "Nobody was eaten");
            if (died.Count > 0) Column("DIDN'T SURVIVE", "died", died, null);

            _resShark.text = sharks.Count == 0 ? "" : $"THE SHARK  <color=#ff6b6b>{string.Join(", ", sharks)}</color>";
            _resShark.style.display = sharks.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _resLeft.text = left.Count == 0 ? "" : $"Left the game: {string.Join(", ", left)}";
            _resLeft.style.display = left.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;

            // The host picks what happens next; everyone else can leave.
            bool host = NetworkServer.active || MatchManager.Offline;
            _playAgain.style.display = host ? DisplayStyle.Flex : DisplayStyle.None;
            _toLobby.style.display = NetworkServer.active ? DisplayStyle.Flex : DisplayStyle.None;
            _resWait.style.display = host ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Column(string heading, string cls, List<string> names, string empty)
        {
            var col = Box(_columns, "rs-col");
            col.AddToClassList(cls);
            Text(col, "rs-col-head", heading);
            if (names.Count == 0 && empty != null) Text(col, "rs-empty", empty);
            foreach (var n in names)
            {
                var row = Box(col, "rs-row");
                Box(row, "rs-dot");
                Text(row, "rs-row-name", n);
            }
        }

        // ------------------------------------------------------------------ buttons

        void PlayAgain()
        {
            if (_leaving) return;
            if (NetworkServer.active && NetworkManager.singleton is CustomNetworkManager nm)
            {
                _leaving = true;
                nm.ServerChangeScene(nm.GameSceneName); // everyone reloads; a new shark is drawn
            }
            else if (MatchManager.Offline)
            {
                _leaving = true;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            }
        }

        void BackToLobby()
        {
            if (_leaving || !NetworkServer.active) return;
            _leaving = true;
            string lobby = SteamLobby.instance != null && !string.IsNullOrEmpty(SteamLobby.instance.LobbySceneName)
                ? SteamLobby.instance.LobbySceneName
                : FallbackLobbyScene;
            NetworkManager.singleton.ServerChangeScene(lobby); // pulls every client along
        }

        void Leave()
        {
            if (_leaving) return;
            _leaving = true;
            SteamLobby.instance?.LeaveLobby();
            SceneManager.LoadScene(MainMenuScene);
        }

        // ------------------------------------------------------------------ helpers

        static FishPlayer LocalPlayer()
        {
            if (NetworkClient.active)
                return NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.IsOfflineSandboxBody) return fp;
            return null;
        }

        static Camera ViewCamera(FishPlayer me)
        {
            if (me != null && me.camera != null && me.camera.TryGetComponent(out Camera cam) && cam.isActiveAndEnabled)
                return cam;
            return Camera.main;
        }
    }
}
