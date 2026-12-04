using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Plays the Player Settings splash (Unacite / presents / Reef Run logos) while the main menu loads
/// behind it.
///
/// Build scene 0 is the empty "Splash" scene, so the first frame comes up at once. Unity's own splash
/// is stopped before it starts and redrawn here every frame. Meanwhile "01 - MainMenu" loads
/// additively in the background, becomes the active scene and renders under the logos: its UI is
/// built and its shaders compiled. When the last logo fades, the menu is already running.
///
/// The menu scene used to be scene 0. Loading it then blocked the main thread for ~3 s at startup,
/// the splash could not draw, and its timer ate the whole first logo.
///
/// In the Editor there is no splash: playing the Splash scene just loads the menu.
/// </summary>
public static class SplashUnderMenu
{
    public const string SplashSceneName = "Splash";
    public const string MenuSceneName = "01 - MainMenu";

    /// <summary>True while the splash is drawing over the game.</summary>
    public static bool Showing { get; private set; }

    /// <summary>True once the splash is gone (always true in the Editor and with the splash off).</summary>
    public static bool Done => !Showing;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void BeforeSplash()
    {
        if (Application.isEditor) return;
        Showing = true;
        // Stop has to run off the main thread here, or the built-in splash still plays first.
        System.Threading.Tasks.Task.Run(() => SplashScreen.Stop(SplashScreen.StopBehavior.StopImmediate));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AfterFirstSceneLoad()
    {
        bool fromSplashScene = SceneManager.GetActiveScene().name == SplashSceneName;
        if (!Showing && !fromSplashScene) return;
        var go = new GameObject("SplashUnderMenu") { hideFlags = HideFlags.HideAndDontSave };
        Object.DontDestroyOnLoad(go);
        go.AddComponent<Runner>().loadMenu = fromSplashScene;
    }

    sealed class Runner : MonoBehaviour
    {
        public bool loadMenu;

        IEnumerator Start()
        {
            if (Showing) SplashScreen.Begin();

            AsyncOperation load = null;
            var priority = Application.backgroundLoadingPriority;
            if (loadMenu)
            {
                // Small slices of main-thread time per frame keep the logos smooth while loading.
                Application.backgroundLoadingPriority = ThreadPriority.BelowNormal;
                load = SceneManager.LoadSceneAsync(MenuSceneName, LoadSceneMode.Additive);
            }

            bool swapped = false;
            while ((Showing && !SplashScreen.isFinished) || (load != null && !swapped))
            {
                if (load != null && load.isDone && !swapped)
                {
                    swapped = true;
                    Application.backgroundLoadingPriority = priority;
                    SceneManager.SetActiveScene(SceneManager.GetSceneByName(MenuSceneName));
                    SceneManager.UnloadSceneAsync(SplashSceneName);
                }
                if (Showing && !SplashScreen.isFinished) SplashScreen.Draw();
                yield return null;
            }

            Showing = false;
            Destroy(gameObject);
        }
    }
}
