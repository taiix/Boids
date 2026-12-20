using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>
    /// A fish skill's mark: a disc with a drawn glyph for the skill, and a ring around it that drains while the
    /// skill cools down. Orange = ready (act on this), grey = cooling, dark = no charges left. Used by the dock
    /// and by the card dealt at the start of a round.
    /// </summary>
    public class SkillGlyph : VisualElement
    {
        static readonly Color Ready = new(1f, 0.72f, 0.30f), Cool = new(0.30f, 0.40f, 0.45f), Spent = new(0.14f, 0.2f, 0.23f);
        static readonly Color Ink = new(0.10f, 0.07f, 0.02f), InkCool = new(0.72f, 0.80f, 0.83f), Ring = new(0.56f, 0.69f, 0.73f);

        FishSkill _skill;
        bool _ready = true, _spent;
        float _cool;

        public SkillGlyph()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="cool">0 = ready to go, up to 1 = just used (the share of the cooldown still to run).</param>
        public void Set(FishSkill skill, bool ready, bool spent, float cool)
        {
            cool = Mathf.Round(cool * 60f) / 60f;       // repaint only when the ring moves a visible amount
            if (skill == _skill && ready == _ready && spent == _spent && Mathf.Approximately(cool, _cool)) return;
            _skill = skill; _ready = ready; _spent = spent; _cool = cool;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            float w = contentRect.width, h = contentRect.height;
            if (w < 4f || h < 4f) return;
            var p = ctx.painter2D;
            var c = new Vector2(w * 0.5f, h * 0.5f);
            float r = Mathf.Min(w, h) * 0.5f - 3f;
            bool lit = _ready && !_spent;

            p.fillColor = lit ? Ready : _spent ? Spent : Cool;
            p.BeginPath(); p.Arc(c, r, 0f, 360f); p.ClosePath(); p.Fill();

            if (_cool > 0.001f && !_spent)
            {
                p.strokeColor = Ring; p.lineWidth = 3f; p.lineCap = LineCap.Round;
                p.BeginPath(); p.Arc(c, r + 1.5f, -90f, -90f + 360f * _cool); p.Stroke();
            }

            var ink = lit ? Ink : InkCool;
            p.fillColor = ink; p.strokeColor = ink; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round;
            p.lineWidth = Mathf.Max(2f, r * 0.11f);
            float s = r * 0.58f;
            Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
            void Poly(bool fill, params float[] xy)
            {
                p.BeginPath(); p.MoveTo(P(xy[0], xy[1]));
                for (int i = 2; i < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
                p.ClosePath(); if (fill) p.Fill(); else p.Stroke();
            }
            void Circle(float x, float y, float rad, bool fill)
            {
                p.BeginPath(); p.Arc(P(x, y), rad * s, 0f, 360f); p.ClosePath(); if (fill) p.Fill(); else p.Stroke();
            }
            void Arc(float x, float y, float rad, float a0, float a1)
            {
                p.BeginPath(); p.Arc(P(x, y), rad * s, a0, a1); p.Stroke();
            }
            void Line(float x0, float y0, float x1, float y1)
            {
                p.BeginPath(); p.MoveTo(P(x0, y0)); p.LineTo(P(x1, y1)); p.Stroke();
            }

            switch (_skill)
            {
                case FishSkill.Survey:      // a map pin
                    Circle(0f, -0.3f, 0.5f, false); Circle(0f, -0.3f, 0.14f, true);
                    Line(-0.34f, 0.12f, 0f, 0.9f); Line(0.34f, 0.12f, 0f, 0.9f);
                    break;
                case FishSkill.Sweep:       // a radar sweep
                    Circle(0f, 0f, 0.85f, false); Circle(0f, 0f, 0.14f, true); Line(0f, 0f, 0.6f, -0.6f); Arc(0f, 0f, 0.45f, -80f, 10f);
                    break;
                case FishSkill.Shoal:       // three small fish
                    foreach (var f in new[] { new Vector2(-0.35f, -0.4f), new Vector2(0.4f, -0.05f), new Vector2(-0.2f, 0.5f) })
                    {
                        Circle(f.x, f.y, 0.2f, true);
                        Poly(true, f.x + 0.12f, f.y, f.x + 0.5f, f.y - 0.2f, f.x + 0.5f, f.y + 0.2f);
                    }
                    break;
                case FishSkill.Listen:      // sound arriving
                    Circle(0.55f, 0f, 0.14f, true);
                    Arc(0.55f, 0f, 0.5f, 140f, 220f); Arc(0.55f, 0f, 0.95f, 145f, 215f); Arc(0.55f, 0f, 1.4f, 150f, 210f);
                    break;
                case FishSkill.Echo:        // a ripple that is not yours
                    Circle(0f, 0f, 0.16f, true); Circle(0f, 0f, 0.5f, false); Circle(0f, 0f, 0.88f, false);
                    break;
                case FishSkill.Hush:        // muted
                    Circle(0f, 0f, 0.8f, false); Circle(0f, 0f, 0.14f, true); Line(-0.57f, 0.57f, 0.57f, -0.57f);
                    break;
                case FishSkill.Murk:        // an ink cloud
                    Circle(-0.4f, 0.15f, 0.45f, true); Circle(0.15f, -0.25f, 0.5f, true); Circle(0.5f, 0.25f, 0.4f, true);
                    break;
                case FishSkill.Surge:       // a bolt
                    Poly(true, 0.2f, -0.9f, -0.5f, 0.1f, -0.05f, 0.1f, -0.2f, 0.9f, 0.5f, -0.2f, 0.05f, -0.2f);
                    break;
                case FishSkill.Harden:      // a shield
                    Poly(false, 0f, -0.9f, 0.7f, -0.6f, 0.6f, 0.2f, 0f, 0.9f, -0.6f, 0.2f, -0.7f, -0.6f);
                    break;
                default:
                    Circle(0f, 0f, 0.3f, true);
                    break;
            }
        }
    }
}
