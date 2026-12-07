using UnityEngine;
using UnityEngine.UIElements;

namespace ReefRun
{
    /// <summary>
    /// The hand-painted Waterline skin for the menus: the same layouts, restyled with the Krita-painted
    /// sprites in Assets/ReefRun_UI_Kit. Each screen's skin is a stylesheet in UI Toolkit/Resources/Menu
    /// whose rules only apply under the "painted" class, so the original look comes back by turning
    /// <see cref="Enabled"/> off. The in-game HUD has its own switch, FishGame.MatchHud.PaintedSkin.
    ///   MenuPainted.uss  - main menu, plus the shared card: settings (also in the pause menu), JOIN, how to play, credits
    ///   LobbyPainted.uss - the lobby
    /// </summary>
    public static class PaintedSkin
    {
        /// <summary>Use the painted skin on screens built from now on.</summary>
        public static bool Enabled = true;

        public const string ClassName = "painted";

        /// <summary>Add a skin (Resources/Menu/&lt;sheet&gt;) to a screen's root, once.</summary>
        public static void Apply(VisualElement root, string sheet)
        {
            if (!Enabled || root == null) return;
            var ss = Resources.Load<StyleSheet>("Menu/" + sheet);
            if (ss == null) { Debug.LogWarning($"[UI] Resources/Menu/{sheet}.uss is missing - that screen stays flat."); return; }
            if (!root.styleSheets.Contains(ss)) root.styleSheets.Add(ss);
            root.AddToClassList(ClassName);
            MenuPaint.Attach(root);   // the HUD's moving paint look (FishGame.HudPaint.Look) on these plates
        }
    }
}
