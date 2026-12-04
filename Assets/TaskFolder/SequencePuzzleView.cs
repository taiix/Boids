using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// Draws the two-fish direction puzzle (<see cref="NetworkedSequenceTask"/>) in the minigame overlay,
    /// like the other stations: Resources/Hud/Minigames/Sequence.uxml on <see cref="MinigameHud"/>, painted
    /// pieces from the Waterline kit (mg_seq_board / slot / arrow / next, painted in Krita by
    /// plan_sequence.py). The task decides what to show; this only lays it out.
    /// </summary>
    public static class SequencePuzzleView
    {
        public enum Keys { None, Enter, Leave }

        static object s_owner;
        static Label s_job, s_round;
        static VisualElement s_slots, s_seats, s_seatYou, s_timer, s_timerFill, s_keys, s_keysEnter, s_keysLeave;

        // Clockwise from the painted arrow, which points up.
        static float Angle(Direction d) => d switch
        {
            Direction.Right => 90f,
            Direction.Down => 180f,
            Direction.Left => 270f,
            _ => 0f,
        };

        /// <summary>The overlay is up and still ours (another station opening the overlay replaces it).</summary>
        public static bool IsOpenFor(object owner) => s_owner == owner && s_slots != null && s_slots.panel != null;

        public static void Open(object owner)
        {
            if (IsOpenFor(owner)) return;
            var root = MinigameHud.Open("Sequence");
            if (root == null) return;
            s_owner = owner;
            s_job = root.Q<Label>("seq-job");
            s_round = root.Q<Label>("seq-round");
            s_slots = root.Q("seq-slots");
            s_seats = root.Q("seq-seats");
            s_seatYou = root.Q("seq-seat-you");
            s_timer = root.Q("seq-timer");
            s_timerFill = root.Q("seq-timer-fill");
            s_keys = root.Q("seq-keys");
            s_keysEnter = root.Q("seq-keys-enter");
            s_keysLeave = root.Q("seq-keys-leave");

            bool pad = GameInput.UsingPad;
            SetText(root, "k-up", pad ? "D-PAD" : MinigameHud.KeyText(GameInput.PuzzleUp));
            SetText(root, "k-left", MinigameHud.KeyText(GameInput.PuzzleLeft));
            SetText(root, "k-down", MinigameHud.KeyText(GameInput.PuzzleDown));
            SetText(root, "k-right", MinigameHud.KeyText(GameInput.PuzzleRight));
            foreach (var n in new[] { "k-left", "k-down", "k-right" })
                if (root.Q(n) is VisualElement e) e.style.display = pad ? DisplayStyle.None : DisplayStyle.Flex;
            SetText(root, "k-undo", MinigameHud.KeyText(GameInput.PuzzleDelete));
            SetText(root, "k-send", MinigameHud.KeyText(GameInput.PuzzleSubmit));
            SetText(root, "k-leave", MinigameHud.KeyText(GameInput.Interact));
            MinigameHud.SetHint("One of you reads the arrows out, the other enters them");
        }

        public static void Close(object owner)
        {
            if (s_owner != owner) return;
            bool ours = IsOpenFor(owner);
            s_owner = null;
            s_slots = null;
            if (ours) MinigameHud.Close();
        }

        /// <summary>Waiting at the station for a second fish. <paramref name="species"/>: your fish's species
        /// name, so your seat shows your own kind (the kit has clownfish and butterflyfish icons).</summary>
        public static void ShowWaiting(int joined, string species)
        {
            string kind = species == null ? "" : species.ToLowerInvariant();
            if (s_seats.Q("seq-seat-me") is VisualElement me)
            {
                me.EnableInClassList("mg-seq-seat--butterfly", kind.Contains("butterfly"));
                me.EnableInClassList("mg-seq-seat--other", !kind.Contains("butterfly") && !kind.Contains("clown") && kind.Length > 0);
            }
            if (s_slots == null) return;
            s_job.text = "WAITING FOR A PARTNER";
            s_round.text = "";
            s_slots.style.display = DisplayStyle.None;
            s_seats.style.display = DisplayStyle.Flex;
            s_seatYou.EnableInClassList("mg-seq-seat--in", joined >= 2);
            SetTimer(-1f);
            SetKeys(Keys.Leave);
        }

        /// <summary>One round: <paramref name="slots"/> slots, the arrows known so far (dimmed: a sequence you
        /// only see as a count), the amber ring on slot <paramref name="next"/> (-1: none).</summary>
        public static void ShowRound(string job, int round, int rounds, int slots, IReadOnlyList<Direction> arrows,
                                     int next, Keys keys)
        {
            if (s_slots == null) return;
            s_job.text = job;
            s_round.text = $"{round}/{rounds}";
            s_seats.style.display = DisplayStyle.None;
            s_slots.style.display = DisplayStyle.Flex;
            s_slots.Clear();
            for (int i = 0; i < slots; i++)
            {
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.AddToClassList("mg-seq-slot");
                if (arrows != null && i < arrows.Count)
                {
                    var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
                    arrow.AddToClassList("mg-seq-arrow");
                    arrow.style.rotate = new Rotate(Angle(arrows[i]));
                    slot.Add(arrow);
                }
                if (i == next)
                {
                    var ring = new VisualElement { pickingMode = PickingMode.Ignore };
                    ring.AddToClassList("mg-seq-next");
                    slot.Add(ring);
                }
                s_slots.Add(slot);
            }
            SetKeys(keys);
        }

        /// <summary>The reader's time left, 0-1; negative hides the bar.</summary>
        public static void SetTimer(float left01)
        {
            if (s_timer == null) return;
            s_timer.style.visibility = left01 < 0f ? Visibility.Hidden : Visibility.Visible;
            s_timerFill.style.width = Length.Percent(Mathf.Clamp01(left01) * 100f);
        }

        static void SetKeys(Keys keys)
        {
            s_keys.style.display = keys == Keys.None ? DisplayStyle.None : DisplayStyle.Flex;
            s_keysEnter.style.display = keys == Keys.Enter ? DisplayStyle.Flex : DisplayStyle.None;
            s_keysLeave.style.display = keys == Keys.Leave ? DisplayStyle.Flex : DisplayStyle.None;
        }

        static void SetText(VisualElement root, string name, string text)
        {
            if (root.Q<Label>(name) is Label l) l.text = text;
        }
    }
}
