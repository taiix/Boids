using System.Collections.Generic;
using UnityEngine;

namespace FishGame
{
    /// <summary>Keeps markers drawn over the view (OnGUI: the shark's lock, task, sonar and voice markers, the
    /// fish's shark marker) off the HUD's panels and fully on screen. Call <see cref="Begin"/> once at the top of
    /// an OnGUI, then <see cref="Place"/> for each marker.</summary>
    public static class HudMarkers
    {
        static readonly List<Rect> s_frac = new List<Rect>();
        static readonly List<Rect> s_hud = new List<Rect>();    // the HUD's showing panels, GUI pixels
        static readonly List<Rect> s_edge = new List<Rect>();   // edge markers already placed this pass

        public static void Begin()
        {
            s_edge.Clear();
            s_hud.Clear();
            MatchHud.Blocks(s_frac);
            float w = Screen.width, h = Screen.height;
            foreach (var f in s_frac) s_hud.Add(new Rect(f.x * w - 4f, f.y * h - 4f, f.width * w + 8f, f.height * h + 8f));
        }

        /// <summary>Where to draw a marker of <paramref name="size"/> wanted centred at <paramref name="p"/> (GUI
        /// pixels): fully on screen and off every HUD panel. An edge-held one (<paramref name="edge"/>) also keeps
        /// clear of the edge markers placed before it, sliding along its edge.</summary>
        public static Vector2 Place(Vector2 p, Vector2 size, bool edge)
        {
            float w = Screen.width, h = Screen.height;
            Vector2 half = size * 0.5f;
            // Near the left or right edge a marker slides up and down; near the top or bottom, sideways.
            bool side = Mathf.Min(p.x, w - p.x) <= Mathf.Min(p.y, h - p.y);
            // Everything in its way along that line, as spans; panels that touch or overlap merge into one, so
            // a marker can't get stuck bouncing in the gap between two of them.
            s_spans.Clear();
            AddSpans(p, half, side, s_hud);
            if (edge) AddSpans(p, half, side, s_edge);
            s_spans.Sort((x, y) => x.x.CompareTo(y.x));
            float v = side ? p.y : p.x, lo = side ? half.y : half.x, hi = (side ? h - half.y : w - half.x);
            for (int i = 0; i < s_spans.Count; i++)
            {
                float min = s_spans[i].x, max = s_spans[i].y;
                while (i + 1 < s_spans.Count && s_spans[i + 1].x <= max + 1f) max = Mathf.Max(max, s_spans[++i].y);
                if (v > min && v < max) { v = RoundScreen.Clear(v, min, max, lo, hi); break; }
            }
            if (side) p.y = v; else p.x = v;
            p.x = Mathf.Clamp(p.x, half.x, Mathf.Max(half.x, w - half.x));
            p.y = Mathf.Clamp(p.y, half.y, Mathf.Max(half.y, h - half.y));
            if (edge) s_edge.Add(new Rect(p - half, size));
            return p;
        }

        static readonly List<Vector2> s_spans = new List<Vector2>();

        // The stretch along the slide line each rect blocks for a marker of half-size half at p.
        static void AddSpans(Vector2 p, Vector2 half, bool side, List<Rect> rects)
        {
            foreach (var r in rects)
            {
                var b = new Rect(r.x - half.x, r.y - half.y, r.width + half.x * 2f, r.height + half.y * 2f);
                if (side ? (p.x <= b.xMin || p.x >= b.xMax) : (p.y <= b.yMin || p.y >= b.yMax)) continue;
                s_spans.Add(side ? new Vector2(b.yMin, b.yMax) : new Vector2(b.xMin, b.xMax));
            }
        }
    }
}
