using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace FishGame
{
    /// <summary>The shader look on the painted HUD (MatchHud with <see cref="MatchHud.PaintedSkin"/>).</summary>
    public enum HudPaintLook
    {
        /// <summary>The Krita sprites as they are, no shader.</summary>
        Flat,
        /// <summary>Thick paint: bristle relief, wet edges, dry-brush grain, soft ripples on the big panels.</summary>
        Gouache,
        /// <summary>The reef's sharp sun net drifts over every plate; the top rims catch the surface light.</summary>
        CausticLight,
        /// <summary>The plates sway under a moving surface, with a colour split, a glint and a soft shadow.</summary>
        ThroughWater,
    }

    /// <summary>
    /// Runs the painted HUD's shader looks. HDRP has no UI Shader Graph, so the shaders reach UI Toolkit as
    /// custom filters (Assets/Shaders/UI/ReefRunFilter*.shader, materials in Resources/Hud/Paint).
    /// A filter reshades a whole subtree, text included, so every painted panel gets a "paint-plate" child
    /// behind its content: the plate carries the sprite (MatchHudPainted.uss) and the filter, and the text
    /// on top stays crisp. Bars have no text, so they're filtered directly.
    /// </summary>
    public static class HudPaint
    {
        /// <summary>The look the HUD uses. Change it any time; the HUD picks it up next frame.</summary>
        public static HudPaintLook Look = HudPaintLook.ThroughWater;

        const string PlateClass = "paint-plate";
        enum Role { Panel, Tag, Chip, Bar }

        // panels (by element name) and what kind of paint they are
        static readonly (string name, Role role)[] Plates =
        {
            ("clock", Role.Panel), ("vitals", Role.Panel), ("abilities", Role.Panel),
            ("event", Role.Tag), ("voice", Role.Chip), ("prompt-pill", Role.Chip), ("status", Role.Chip),
            // FishGuide's: the objectives panel, the round's briefing, the Reef Pulse chip and the hint
            ("objectives", Role.Panel), ("brief", Role.Panel), ("pulse", Role.Chip), ("hint", Role.Chip),
            // FishSkillHud's: the skill chip and the card dealt at the start of a round
            ("skill", Role.Chip), ("skilldock", Role.Chip), ("skillcard", Role.Panel),
            // SharkGuide's: the hunt panel, the shark's briefing and its hint
            ("hunt", Role.Panel), ("sbrief", Role.Panel), ("shint", Role.Chip),
        };
        static readonly string[] BarClasses = { "clock-bar", "vbar", "abar", "progress", "fg-bar", "sg-bar" };

        static readonly Color SharkRed = new(0.94f, 0.32f, 0.35f);
        static readonly Color Amber = new(1f, 0.71f, 0.28f);
        static readonly int TimeId = Shader.PropertyToID("_ReefRunUITime");

        static readonly Dictionary<HudPaintLook, FilterFunctionDefinition> s_defs = new();

        class Target
        {
            public VisualElement host;     // the panel or bar
            public VisualElement painted;  // what the filter goes on (the plate, or the bar itself)
            public Role role;
            public HudPaintLook look = (HudPaintLook)(-1);
            public bool danger;
        }

        static readonly List<Target> s_targets = new();
        static VisualElement s_hud;

        /// <summary>Called by MatchHud once the painted layout is built.</summary>
        public static void Attach(VisualElement hud)
        {
            s_hud = hud;
            s_targets.Clear();
            foreach (var (name, role) in Plates)
            {
                var host = hud.Q(name);
                if (host != null) s_targets.Add(new Target { host = host, role = role });
            }
            // the flash slab has no name
            var flash = hud.Q(className: "flash-slab");
            if (flash != null) s_targets.Add(new Target { host = flash, role = Role.Tag });
            foreach (var cls in BarClasses)
                hud.Query(className: cls).ForEach(b => s_targets.Add(new Target { host = b, painted = b, role = Role.Bar }));
            foreach (var t in s_targets)
                if (t.painted == null) t.painted = EnsurePlate(t.host);
        }

        /// <summary>Every frame while the HUD shows: keeps the plates in place (the prompt pill is rebuilt
        /// when its text changes), swaps filters when the look or a danger state changes, and moves time.</summary>
        public static void Tick()
        {
            if (s_hud == null) return;
            Shader.SetGlobalFloat(TimeId, Time.unscaledTime);
            foreach (var t in s_targets)
            {
                if (t.role != Role.Bar && (t.host.childCount == 0 || !t.host[0].ClassListContains(PlateClass)))
                {
                    t.painted = EnsurePlate(t.host);
                    t.look = (HudPaintLook)(-1);
                }
                bool danger = IsDanger(t.host);
                if (t.look != Look || t.danger != danger)
                {
                    t.look = Look;
                    t.danger = danger;
                    t.painted.style.filter = Look == HudPaintLook.Flat
                        ? new StyleList<FilterFunction>(StyleKeyword.Null)
                        : new List<FilterFunction> { Filter(Look, t.role, danger, t.host) };
                }
                // the looks are still; only the danger heartbeat needs a redraw every frame
                if (danger && Look != HudPaintLook.Flat && t.painted.resolvedStyle.display != DisplayStyle.None)
                    t.painted.MarkDirtyRepaint();
            }
        }

        static bool IsDanger(VisualElement host) =>
            host.ClassListContains("voice--heard") || host.ClassListContains("voice--heard-blink")
            || (host.ClassListContains("clock-bar") && host.childCount > 0 && host[0].ClassListContains("clock-fill--low"));

        static VisualElement EnsurePlate(VisualElement host)
        {
            if (host.childCount > 0 && host[0].ClassListContains(PlateClass)) return host[0];
            var plate = new VisualElement { name = "paint-plate", pickingMode = PickingMode.Ignore };
            plate.AddToClassList(PlateClass);
            host.Insert(0, plate);
            return plate;
        }

        static FilterFunction Filter(HudPaintLook look, Role role, bool danger, VisualElement host)
        {
            float amount = role switch { Role.Panel => 1f, Role.Tag => 0.9f, Role.Chip => 0.8f, _ => 0.6f };
            float caustics = role == Role.Panel ? 0.8f : 0f;
            var f = new FilterFunction(Definition(look));
            f.AddParameter(new FilterParameter(amount));
            f.AddParameter(new FilterParameter(caustics));
            f.AddParameter(new FilterParameter(danger ? 0.9f : 0f));
            f.AddParameter(new FilterParameter(host.ClassListContains("event") ? Amber : SharkRed));
            return f;
        }

        /// <summary>The current look's filter for a painted plate outside the HUD (the menus: ReefRun.MenuPaint).
        /// amount 0-1 = how strongly it reshades the paint; caustics 0-1 = the sun net on big panels.
        /// Null when the look is Flat.</summary>
        public static FilterFunction? PlateFilter(float amount, float caustics)
        {
            if (Look == HudPaintLook.Flat) return null;
            var f = new FilterFunction(Definition(Look));
            f.AddParameter(new FilterParameter(amount));
            f.AddParameter(new FilterParameter(caustics));
            f.AddParameter(new FilterParameter(0f));
            f.AddParameter(new FilterParameter(SharkRed));
            return f;
        }

        static FilterFunctionDefinition Definition(HudPaintLook look)
        {
            if (s_defs.TryGetValue(look, out var def) && def != null) return def;
            var mat = Resources.Load<Material>("Hud/Paint/HudPaint" + look);
            if (mat == null) Debug.LogWarning($"[HUD] Resources/Hud/Paint/HudPaint{look}.mat is missing - that look draws flat.");
            def = ScriptableObject.CreateInstance<FilterFunctionDefinition>();
            def.name = "HudPaint" + look;
            def.hideFlags = HideFlags.DontSave;
            def.filterName = "reef-" + look.ToString().ToLowerInvariant();
            def.parameters = new[]
            {
                new FilterParameterDeclaration { name = "amount", interpolationDefaultValue = new FilterParameter(0f) },
                new FilterParameterDeclaration { name = "caustics", interpolationDefaultValue = new FilterParameter(0f) },
                new FilterParameterDeclaration { name = "pulse", interpolationDefaultValue = new FilterParameter(0f) },
                new FilterParameterDeclaration { name = "pulse-color", interpolationDefaultValue = new FilterParameter(SharkRed) },
            };
            // room around the element for the danger halo and the under-shadow
            var margin = new PostProcessingMargins { left = 14, right = 14, top = 14, bottom = 14 };
            def.passes = new[]
            {
                new PostProcessingPass
                {
                    material = mat,
                    passIndex = 0,
                    parameterBindings = new[]
                    {
                        new ParameterBinding { index = 0, name = "_Amount" },
                        new ParameterBinding { index = 1, name = "_Caustics" },
                        new ParameterBinding { index = 2, name = "_Pulse" },
                        new ParameterBinding { index = 3, name = "_PulseColor" },
                    },
                    writeMargins = margin,
                    computeRequiredReadMarginsCallback = _ => margin,
                },
            };
            s_defs[look] = def;
            return def;
        }
    }
}
