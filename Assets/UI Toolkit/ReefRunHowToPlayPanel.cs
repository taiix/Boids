using System;
using System.Collections.Generic;
using FishGame;
using UnityEngine;
using UnityEngine.UIElements;

namespace ReefRun
{
    /// <summary>
    /// The main menu's How to Play overlay: the pitch, how a round runs, what the fish and the shark do, and
    /// why talking is dangerous. Built in code on the shared card (settings, JOIN, credits), so it takes the
    /// same look and the painted skin with it (ReefRunMainMenu.uss / MenuPainted.uss, "htp-" classes).
    /// Every control is a key tile bound to its <see cref="GameAction"/>, so it shows the player's own key, or
    /// the controller's button glyph when they're on a pad. ✕, B or a click outside the card closes it.
    /// The rules follow MatchManager, FishGuide and SharkGuide: keep this in step when they change.
    /// </summary>
    public class ReefRunHowToPlayPanel
    {
        readonly VisualElement _overlay;
        // Sentences that name a button ("tap SPACE on the heartbeat"): rewritten on open for the device in use.
        readonly List<(Label label, Func<string> text)> _live = new();
        static Texture2D s_roleFade;

        static string Key(GameAction a) => InputGlyphs.Name(a);

        public ReefRunHowToPlayPanel(VisualElement root)
        {
            _overlay = new VisualElement();
            _overlay.AddToClassList("mm-settings-overlay");
            _overlay.style.display = DisplayStyle.None;
            _overlay.RegisterCallback<ClickEvent>(e => { if (e.target == _overlay) Close(); });

            var card = Box(_overlay, "mm-settings-card", "mm-glass", "htp");
            card.style.maxHeight = new Length(92, LengthUnit.Percent);

            var head = Box(card, "mm-settings-head");
            Text(head, "HOW TO PLAY", "mm-settings-title");
            var close = new Button(Close) { name = "howto-close" };
            close.Add(new ReefGlyph(ReefGlyph.Kind.Cross, new Color(1f, 0.72f, 0.3f), 14));
            close.AddToClassList("mm-close-btn");
            head.Add(close);

            var scroll = new ScrollView(ScrollViewMode.Vertical) { verticalScrollerVisibility = ScrollerVisibility.Auto };
            scroll.AddToClassList("htp-scroll");
            card.Add(scroll);

            Text(scroll, "One of you is the shark, <color=#ffb84d>and it can hear you.</color>", "htp-pitch");
            Text(scroll, "Up to four players: one shark and the rest fish, drawn at random when the dive starts.", "htp-pitch-sub");

            // ---- the round, in three beats (the fish briefing's words) ----
            var beats = Box(scroll, "htp-beats");
            Beat(beats, "1", "DO TASKS", "Finish 10 tasks as a team and one wall of the arena lifts.");
            Beat(beats, "2", "OR SURVIVE THE HUNT", "Clock at zero first? For one minute the shark sees every fish not in a school. Then the wall lifts.");
            Beat(beats, "3", "GET OUT", "Swim out through the gap. The fish win if more than half of them escape.");

            // ---- the two roles ----
            var roles = Box(scroll, "htp-roles");

            var fish = Role(roles, "FISH", "Do tasks, stay hidden, get out.", false);
            Row(fish, GameInput.Interact, "Eat", () => "Food sinks from the surface. Go hungry and you lose health.");
            Row(fish, GameInput.FlockBlend, "Join a school", () => "Near a school, become one of its fish for a few seconds.");
            Row(fish, GameInput.Descend, "Hide in the sand",
                () => $"With the shark about, hold it on the seabed to bury yourself. Tap {Key(GameInput.Ascend)} on the heartbeat to stay calm.");
            Row(fish, GameInput.Interact, "Do tasks", () => "Start one where you find it. Some need two fish at once, so talk.");
            Row(fish, GameInput.ReefPulseKey, "Reef Pulse", () => "Once a round, shows your team every task. The shark sees where it started.");
            Row(fish, GameInput.Objectives, "Tasks Info", () => "The round's tasks and how far your team has got.");
            Row(fish, GameInput.Ascend, "Break free", () => "Caught? Mash it to tear loose. A fish still wounded from a graze can't.");

            var shark = Role(roles, "SHARK", "Stop at least half of the fish before they get out.", true);
            Row(shark, GameInput.Attack, "Bite", () => "A short dash. Whatever is in your mouth gets eaten.");
            Row(shark, GameInput.Lunge, "Lunge", () => "A long, fast dash that ends in a bite if it reaches a fish.");
            Row(shark, GameInput.Sonar, "Sonar", () => "Shows fish swimming within 40 m. One holding still stays hidden.");
            Row(shark, GameInput.LockTarget, "Lock on",
                () => $"Focus the fish nearest the middle of the screen; bites go for it. {Key(GameInput.CycleTarget)} picks another.");
            IconRow(shark, "htp-icon--heard", "Listen", "Voices show as rings where they came from. Finished tasks give fish away too.");
            IconRow(shark, "htp-icon--fin", "Stunned, not dead", "Orcas, the trawler's net or hunger can stun you for a few seconds. You always recover.");

            // ---- voice + swimming ----
            var foot = Box(scroll, "htp-foot");
            var voice = Box(foot, "htp-voice");
            Box(voice, "htp-voice-icon");
            var vw = Box(voice, "htp-words");
            Text(vw, "TALKING IS DANGEROUS", "htp-voice-title");
            Text(vw, "Voice chat works by distance: you hear players within 40 m, but the shark only hears fish within 20 m, and sees rings " +
                     "where a voice came from. When it does, your screen says SHARK HEARD YOU.", "htp-voice-desc");

            var swim = Box(foot, "htp-swim");
            Text(swim, "SWIMMING", "htp-swim-title");
            var keys = Box(swim, "htp-swim-keys");
            SwimKey(keys, GameInput.Move, "Swim");
            SwimKey(keys, GameInput.Look, "Look");
            SwimKey(keys, GameInput.Ascend, "Rise");
            SwimKey(keys, GameInput.Descend, "Dive");
            SwimKey(keys, GameInput.Boost, "Sprint");

            root.Add(_overlay);
            // Controller: B (or A on the cross) closes; up / down scrolls.
            UiPad.Register(_overlay, Close, () => close, priority: 10);
        }

        public void Open()
        {
            foreach (var (label, text) in _live) label.text = text();
            _overlay.style.display = DisplayStyle.Flex;
            _overlay.BringToFront();
            _overlay.schedule.Execute(() => _overlay.AddToClassList("show")).StartingIn(16);
        }

        public void Close()
        {
            _overlay.RemoveFromClassList("show");
            // hide after the fade, unless it was opened again meanwhile
            _overlay.schedule.Execute(() => { if (!_overlay.ClassListContains("show")) _overlay.style.display = DisplayStyle.None; })
                    .StartingIn(240);
        }

        // ===================================================================
        //  BUILDING BLOCKS
        // ===================================================================

        static void Beat(VisualElement into, string n, string title, string sub)
        {
            var beat = Box(into, "htp-beat");
            Text(beat, n, "htp-beat-n");
            var words = Box(beat, "htp-words");
            Text(words, title, "htp-beat-title");
            Text(words, sub, "htp-beat-sub");
        }

        // A role block: the lobby's role art with the name on it, the goal, then the rows.
        static VisualElement Role(VisualElement into, string name, string goal, bool shark)
        {
            var role = Box(into, "htp-role");
            if (shark) role.AddToClassList("htp-role--shark");
            var head = Box(role, "htp-role-head", shark ? "htp-role-head--shark" : "htp-role-head--fish");
            var fade = Box(head, "htp-role-fade");
            s_roleFade ??= RoleFade();
            fade.style.backgroundImage = new StyleBackground(s_roleFade);
            var label = Text(head, name, "htp-role-name");
            if (shark) label.AddToClassList("htp-role-name--shark");
            Text(role, goal, "htp-role-goal");
            return role;
        }

        void Row(VisualElement role, GameAction action, string title, Func<string> desc)
        {
            var row = Box(role, "htp-row");
            Box(row, "htp-slot").Add(InputGlyphs.Tile(action, null, "htp-key"));
            var words = Box(row, "htp-words");
            Text(words, title, "htp-row-title");
            _live.Add((Text(words, desc(), "htp-row-desc"), desc));
        }

        static void IconRow(VisualElement role, string icon, string title, string desc)
        {
            var row = Box(role, "htp-row");
            Box(Box(row, "htp-slot"), "htp-icon", icon);
            var words = Box(row, "htp-words");
            Text(words, title, "htp-row-title");
            Text(words, desc, "htp-row-desc");
        }

        static void SwimKey(VisualElement into, GameAction action, string word)
        {
            var pair = Box(into, "htp-swim-pair");
            pair.Add(InputGlyphs.Tile(action, null, "htp-key"));
            Text(pair, word, "htp-swim-word");
        }

        // Boxes stay pickable: a click on the card has to land on it, not fall through to the overlay (which closes).
        static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var e = new VisualElement();
            foreach (var c in classes) e.AddToClassList(c);
            parent.Add(e);
            return e;
        }

        static Label Text(VisualElement parent, string text, string cls)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList(cls);
            parent.Add(l);
            return l;
        }

        // The lobby's role-header shade: navy on the left behind the name, clearing to the right (UI Toolkit
        // has no gradients, so it's a baked strip).
        static Texture2D RoleFade()
        {
            const int w = 64;
            var navy = new Color(0.02f, 0.09f, 0.16f);
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int x = 0; x < w; x++)
            {
                float t = x / (float)(w - 1);
                float a = t < 0.6f ? Mathf.Lerp(0.92f, 0.35f, t / 0.6f) : Mathf.Lerp(0.35f, 0.08f, (t - 0.6f) / 0.4f);
                tex.SetPixel(x, 0, new Color(navy.r, navy.g, navy.b, a));
            }
            tex.Apply();
            return tex;
        }
    }
}
