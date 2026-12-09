using System.Collections.Generic;
using FishGame;
using UnityEngine;
using UnityEngine.UIElements;

namespace ReefRun
{
    /// <summary>
    /// The HUD's moving paint looks (FishGame.HudPaint: Gouache, Caustic Light, Through Water) on the painted
    /// menus. Same idea as the HUD: every painted panel or button gets a "paint-plate" child behind its
    /// content that carries the sprite (MenuPainted.uss / LobbyPainted.uss) and the shader filter, so text
    /// stays crisp. The menus follow HudPaint.Look, so the whole game shares one look.
    /// Small controls (keys, tags, toggles, slider handles) keep their sprite without a filter.
    /// Screens rebuild parts of themselves (lobby cards, browser rows), so the plates are re-checked often.
    /// Started by PaintedSkin.Apply.
    /// </summary>
    public sealed class MenuPaint
    {
        const string PlateClass = "paint-plate";
        static readonly int TimeId = Shader.PropertyToID("_ReefRunUITime");

        // painted hosts by class, with how hard the look works on them: (amount, caustics)
        static readonly (string cls, float amount, float caustics)[] Hosts =
        {
            // big panels: full look, but only a light sun net - these carry dense text, and at the HUD's
            // strength the net reads as cracked marble behind it
            ("mm-settings-card", 1f, 0.2f), ("settings", 1f, 0.3f), ("role", 1f, 0.3f), ("friends", 1f, 0.3f),
            ("pc", 0.9f, 0.3f), ("open", 0.8f, 0.3f), ("htp-role", 1f, 0.3f),
            // loud buttons and tags
            ("mm-host-slab", 0.9f, 0f), ("mm-apply-slab", 0.9f, 0f), ("btn-slab", 0.9f, 0f),
            // chips and strips
            ("mm-more", 0.8f, 0f), ("mm-player", 0.8f, 0f), ("mm-mic-status", 0.8f, 0f), ("mm-lb-row", 0.7f, 0f),
            ("leave-slab", 0.8f, 0f),
            // pause menu
            ("pause-primary-slab", 0.9f, 0f), ("pause-more", 0.8f, 0f),
            // round screen: banners, break-free, spectating, results
            ("rs-banner-loud", 0.9f, 0f), ("rs-banner-body", 0.8f, 0f), ("rs-struggle-loud", 0.9f, 0f),
            ("rs-struggle-note", 0.8f, 0f), ("rs-spectate-card", 0.9f, 0.2f), ("rs-res-you-slab", 0.9f, 0f),
            ("rs-board", 1f, 0.3f), ("rs-primary-slab", 0.9f, 0f), ("rs-buttons", 0.8f, 0f),
            // station + trash minigames
            ("mg-tab", 0.9f, 0f), ("mg-keys", 0.8f, 0f), ("tm-tab", 0.9f, 0f), ("tm-keys", 0.8f, 0f), ("flash-slab", 0.9f, 0f),
            // loading screen
            ("ov-load", 0.8f, 0f),
        };

        static readonly Dictionary<VisualElement, MenuPaint> s_screens = new();

        readonly VisualElement _root;
        readonly Dictionary<VisualElement, HudPaintLook> _plates = new();
        readonly List<VisualElement> _scratch = new();
        float _nextScan;

        MenuPaint(VisualElement root) { _root = root; }

        /// <summary>Run the look on a painted screen (once per root).</summary>
        public static void Attach(VisualElement root)
        {
            if (root == null || s_screens.ContainsKey(root)) return;
            var m = new MenuPaint(root);
            s_screens[root] = m;
            m.Scan(HudPaint.Look);   // plates from the first frame, so nothing shows unpainted
            m._nextScan = Time.unscaledTime + 0.25f;
            root.schedule.Execute(m.Tick).Every(16);
            root.RegisterCallback<DetachFromPanelEvent>(_ => s_screens.Remove(root));
        }

        /// <summary>Plate anything new on this painted screen now (the screens also pick it up within ~0.25 s).</summary>
        public static void Refresh(VisualElement root)
        {
            if (root != null && s_screens.TryGetValue(root, out var m)) m.Scan(HudPaint.Look);
        }

        void Tick()
        {
            if (_root.panel == null) return;
            Shader.SetGlobalFloat(TimeId, Time.unscaledTime);
            var look = HudPaint.Look;
            if (Time.unscaledTime >= _nextScan)
            {
                _nextScan = Time.unscaledTime + 0.25f;
                Scan(look);
            }
            // the looks are still paint now (no idle sway), so nothing needs a per-frame redraw
        }

        // Find painted hosts (new lobby cards, browser rows ...), give each a plate, and (re)apply the filter.
        void Scan(HudPaintLook look)
        {
            // forget plates whose host was rebuilt away
            _scratch.Clear();
            foreach (var p in _plates.Keys) if (p.panel == null) _scratch.Add(p);
            foreach (var p in _scratch) _plates.Remove(p);

            foreach (var (cls, amount, caustics) in Hosts)
                _root.Query(className: cls).ForEach(host =>
                {
                    var plate = EnsurePlate(host);
                    if (_plates.TryGetValue(plate, out var had) && had == look) return;
                    _plates[plate] = look;
                    var f = HudPaint.PlateFilter(amount, caustics);
                    plate.style.filter = f.HasValue
                        ? new List<FilterFunction> { f.Value }
                        : new StyleList<FilterFunction>(StyleKeyword.Null);
                });
        }

        static VisualElement EnsurePlate(VisualElement host)
        {
            if (host.childCount > 0 && host[0].ClassListContains(PlateClass)) return host[0];
            var plate = new VisualElement { name = "paint-plate", pickingMode = PickingMode.Ignore };
            plate.AddToClassList(PlateClass);
            host.Insert(0, plate);
            return plate;
        }
    }
}
