using System;
using UnityEngine;

/// <summary>
/// Makes the game open in borderless fullscreen at the monitor's native resolution.
///
/// Player Settings already ask for that, but Unity only uses them on the very first launch: after
/// that it restores whatever the last session ended in (saved in the registry). One Alt+Enter, or a
/// run with "-screen-fullscreen 0", and every later launch opened windowed.
///
/// The player can still choose windowed in Settings (rr_fullscreen = 0), and launch options
/// (-screen-fullscreen, -window-mode, -popupwindow, -screen-width) still win, so the marketing take
/// runner keeps its fixed 1920x1080.
/// </summary>
public static class StartFullscreen
{
    const string K_FULLSCREEN = "rr_fullscreen";   // same key as ReefRunSettingsPanel

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void Apply()
    {
        if (Application.isEditor) return;
        if (LaunchedWithScreenArgs()) return;
        if (PlayerPrefs.GetInt(K_FULLSCREEN, 1) == 0) return;

        var mode = Screen.fullScreenMode;
        if (mode == FullScreenMode.FullScreenWindow || mode == FullScreenMode.ExclusiveFullScreen) return;

        var display = Screen.mainWindowDisplayInfo;
        int w = display.width > 0 ? display.width : Screen.currentResolution.width;
        int h = display.height > 0 ? display.height : Screen.currentResolution.height;
        Screen.SetResolution(w, h, FullScreenMode.FullScreenWindow);
        Debug.Log($"[StartFullscreen] {mode} -> FullScreenWindow {w}x{h}");
    }

    static bool LaunchedWithScreenArgs()
    {
        foreach (var a in Environment.GetCommandLineArgs())
        {
            if (a.Equals("-screen-fullscreen", StringComparison.OrdinalIgnoreCase)
                || a.Equals("-window-mode", StringComparison.OrdinalIgnoreCase)
                || a.Equals("-popupwindow", StringComparison.OrdinalIgnoreCase)
                || a.Equals("-screen-width", StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
