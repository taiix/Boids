using UnityEngine.UIElements;

namespace FishGame
{
    // HUD labels whose wording changes with what's going on. Each one's own text is how it usually reads; the
    // other wordings are set beside it in the layout (Resources/Hud/MatchHud.uxml - select the label in the UI
    // Builder and they're in its Inspector), so none of it lives in code. MatchHud picks which to show.

    /// <summary>The word over the survival clock: its text during the round, and these the rest of the time.
    /// The shark isn't surviving anything: it gets its own words for the round and for the final hunt.</summary>
    [UxmlElement]
    public partial class HudClockLabel : Label
    {
        [UxmlAttribute] public string warmupText = "DIVE STARTING";
        [UxmlAttribute] public string overText = "ROUND OVER";
        [UxmlAttribute] public string huntText = "HUNTED";
        [UxmlAttribute] public string noMatchText = "NO MATCH";
        [UxmlAttribute] public string sharkText = "HUNT";
        [UxmlAttribute] public string sharkHuntText = "FINAL HUNT";
    }

    /// <summary>The hunger bar's name: its text normally, these once hunger has run out / while it's paused
    /// for testing (Shift+H).</summary>
    [UxmlElement]
    public partial class HudHungerLabel : Label
    {
        [UxmlAttribute] public string starvingText = "STARVING";
        [UxmlAttribute] public string pausedText = "PAUSED";
    }

    /// <summary>The voice panel's word: its text while you're quiet, these the rest of the time.</summary>
    [UxmlElement]
    public partial class HudVoiceLabel : Label
    {
        [UxmlAttribute] public string talkingText = "TALKING";
        [UxmlAttribute] public string micOffText = "MIC OFF";
        [UxmlAttribute] public string noMicText = "NO MIC";
        [UxmlAttribute] public string sharkHeardText = "SHARK HEARD YOU";
        [UxmlAttribute] public string ghostText = "GHOST CHANNEL";
        [UxmlAttribute] public string ghostTalkingText = "TALKING TO GHOSTS";
    }
}
