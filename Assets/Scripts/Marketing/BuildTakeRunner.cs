// Marketing only: records gameplay takes from a standalone build, so the footage runs at the build's frame rate
// (the Editor tops out around 40 fps). Inert unless the exe is started with -reefrun-takes:
//
//   "Reef Run.exe" -reefrun-takes -screen-width 1920 -screen-height 1080 -window-mode borderless
//
// It plays the way a player does (main menu -> HOST A GAME -> Ready -> Start), stages each shot with the same
// helpers as kickstarter/tools/takes/prelude.cs, records it with GameplayClip at up to 60 fps, then quits.
// Frames land in <build>/Marketing/Clips/frames/<name>/ (capture.mkv + frames.txt); encode with
// kickstarter/tools/encode_clip.py --fps 60. A log is written next to them (takes_log.txt).
using System.Collections;
using System.IO;
using System.Reflection;
using FishGame;
using Mirror;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

public partial class BuildTakeRunner : MonoBehaviour
{
    const string Flag = "-reefrun-takes";
    const BindingFlags BF = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
    static string _log;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isEditor || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), Flag) < 0) return;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Marketing"));
        Directory.CreateDirectory(dir);
        _log = Path.Combine(dir, "takes_log.txt");
        File.WriteAllText(_log, "");
        var go = new GameObject("BuildTakeRunner (marketing)");
        DontDestroyOnLoad(go);
        go.AddComponent<BuildTakeRunner>();
    }

    static void Log(string s)
    {
        Debug.Log("[Takes] " + s);
        File.AppendAllText(_log, $"{System.DateTime.Now:HH:mm:ss} {s}\n");
    }

    IEnumerator Start()
    {
        Application.runInBackground = true;
        // Lock to exactly 60. Uncapped (65-90 fps here) the recorder, which keeps at most one frame per 1/60 s,
        // skipped every other frame and ended up near 40. Vsync off so a missed refresh can't halve the rate.
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        Log($"start; quality={QualitySettings.names[QualitySettings.GetQualityLevel()]} screen={Screen.width}x{Screen.height}");

        // ---- into a match the way a player gets there ----
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "01 - MainMenu", 120, "main menu");
        yield return new WaitForSecondsRealtime(8f);
        yield return Press("play-btn");
        yield return WaitFor(() => SceneManager.GetActiveScene().name == "02 - ReefRunLobby", 60, "lobby");
        yield return new WaitForSecondsRealtime(4f);
        yield return Press("ready-btn");
        yield return new WaitForSecondsRealtime(2f);
        yield return Press("start-btn");
        yield return WaitFor(() => MatchManager.Instance != null && MatchManager.Instance.Phase == MatchPhase.Playing, 240, "round start");
        yield return new WaitForSecondsRealtime(12f);   // the "YOU ARE A FISH" banner
        Log("in the round as " + (Me() != null && Me().IsSharkBody ? "shark" : "fish"));

        // ---- second set (-reefrun-takes2): the minigames played through real input, then shark chases ----
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-reefrun-takes2") >= 0)
        {
            yield return MinigameTakes();
            Log("all takes done; quitting");
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit();
            yield break;
        }

        // ---- fish shots (a solo lobby always deals a fish) ----
        if (Me() != null && Me().IsSharkBody) yield return Swap();
        yield return Take("b60_54_fish_hides", 8f, 0.6f, new Vector3(-6f, 0.5f, 5f), c =>
        {
            c.hunt = true; c.throttle = 0.8f; c.boost = true; c.blendAt = 1.1f; c.turnRate = 60f;
            c.freeYawFrom = 0f; c.freeYawTo = 60f; c.freePitch = 10f;
        });
        yield return Take("b60_55_fish_in_school", 8f, 0.6f, new Vector3(3f, 0.5f, -3f), c =>
        {
            c.hunt = true; c.throttle = 0.5f; c.boost = false; c.turnRate = 40f; c.blendAt = 0.05f;
            c.freeYawFrom = 160f; c.freeYawTo = 40f; c.freePitch = 12f;
        });

        // ---- shark shots (the game's F8 role swap) ----
        yield return Swap();
        yield return Take("b60_50_shark_eyes_school", 10f, 0.6f, new Vector3(-12f, 2f, -12f), c =>
        {
            c.hunt = true; c.throttle = 0.3f; c.boost = false; c.lungeRange = 0f; c.turnRate = 22f; c.sonarAt = 1.2f;
            c.freeYawFrom = 0f; c.freeYawTo = -80f; c.freePitch = 6f;
        });
        yield return Take("b60_51_shark_eats", 8f, 0.4f, new Vector3(-13f, 1.5f, -8f), c =>
        {
            c.hunt = true; c.boost = true; c.throttle = 1f; c.lungeRange = 8f; c.turnRate = 80f;
        });

        Log("all takes done; quitting");
        yield return new WaitForSecondsRealtime(2f);
        Application.Quit();
    }

    // ---- one shot: hold the round, place the body next to the biggest school, record ----
    IEnumerator Take(string name, float seconds, float warmup, Vector3 offset, System.Action<GameplayClip> setup)
    {
        Calm(); Extend();
        var s = BigSchool(out int n);
        Put(s + offset, s);
        Feed();
        yield return new WaitForSecondsRealtime(0.3f);
        var c = GameplayClip.Record(name, seconds, warmup, 60, true);
        c.hunt = false; c.boost = false; c.throttle = 0.6f; c.lungeRange = 0f;
        setup(c);
        float t0 = Time.realtimeSinceStartup;
        int frames0 = Time.frameCount;
        yield return WaitFor(() => c == null || c.Done, seconds + warmup + 60f, name);
        float secs = Time.realtimeSinceStartup - t0;
        Log($"{name}: school n={n}, {c?.Status}, game ran {(Time.frameCount - frames0) / secs:0.0} fps during the take");
        yield return new WaitForSecondsRealtime(1f);
    }

    IEnumerator Swap()
    {
        var before = Me();
        ((CustomNetworkManager)NetworkManager.singleton).ServerSwitchRole(NetworkServer.localConnection);
        yield return WaitFor(() => Me() != null && Me() != before, 10, "role swap");
        yield return new WaitForSecondsRealtime(2f);
        Log("now " + (Me().IsSharkBody ? "shark" : "fish"));
    }

    // ---- UI: run the handlers a click would run (a synthetic submit event no longer reaches them) ----
    IEnumerator Press(string button)
    {
        float until = Time.realtimeSinceStartup + 30f;
        while (Time.realtimeSinceStartup < until)
        {
            foreach (var doc in FindObjectsByType<UIDocument>(FindObjectsSortMode.None))
            {
                if (doc == null || doc.rootVisualElement == null) continue;
                var btn = doc.rootVisualElement.Q<Button>(button);
                if (btn == null || !btn.enabledInHierarchy || btn.resolvedStyle.display == DisplayStyle.None) continue;
                var handlers = typeof(Clickable).GetField("clicked", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(btn.clickable) as System.Action;
                if (handlers == null) continue;
                handlers.Invoke();
                Log("pressed " + button);
                yield break;
            }
            yield return new WaitForSecondsRealtime(0.5f);
        }
        Log("could not press " + button + "; giving up");
        Application.Quit();
    }

    IEnumerator WaitFor(System.Func<bool> ok, float seconds, string what)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (!ok())
        {
            if (Time.realtimeSinceStartup > until) { Log("timed out waiting for " + what + "; quitting"); Application.Quit(); yield break; }
            yield return null;
        }
    }

    // ---- staging helpers (same as kickstarter/tools/takes/prelude.cs) ----
    static FishPlayer Me()
    {
        foreach (var fp in FishPlayer.All) if (fp != null && fp.isLocalPlayer) return fp;
        return null;
    }

    static object Get(object o, string f)
    {
        var t = o.GetType();
        var fi = t.GetField(f, BF); if (fi != null) return fi.GetValue(o);
        var pi = t.GetProperty(f, BF); if (pi != null) return pi.GetValue(o);
        return null;
    }

    static void Set(object o, string f, object v) => o.GetType().GetField(f, BF)?.SetValue(o, v);

    // Move the body (transform AND rigidbody, or the interpolated body snaps back) and aim the orbit camera.
    static void Put(Vector3 pos, Vector3 look)
    {
        var me = Me(); if (me == null) return;
        var d = look - pos; if (d.sqrMagnitude < 0.01f) d = me.transform.forward;
        var rot = Quaternion.LookRotation(d.normalized, Vector3.up);
        me.transform.SetPositionAndRotation(pos, rot);
        if (me.TryGetComponent(out Rigidbody rb)) { rb.position = pos; rb.rotation = rot; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
        var cam = me.GetComponentInChildren<FishOrbitCamera>(true);
        if (cam == null) cam = FindAnyObjectByType<FishOrbitCamera>();
        if (cam != null) { var e = rot.eulerAngles; Set(cam, "_yaw", e.y); Set(cam, "_pitch", Mathf.Clamp(Mathf.DeltaAngle(0f, e.x), -40f, 40f)); }
    }

    static void Feed()
    {
        var me = Me(); if (me == null || !me.TryGetComponent(out FishVitals v)) return;
        Set(v, "_hunger", Get(v, "maxHunger")); Set(v, "_health", Get(v, "maxHealth"));
    }

    // The biggest school: most fish within 12 m of each other, sampling every 7th fish as a seed.
    static Vector3 BigSchool(out int count)
    {
        var all = new System.Collections.Generic.List<Vector3>();
        foreach (var bm in BoidsManager.All)
            if (bm != null && bm.allFish != null)
                foreach (var f in bm.allFish) if (f != null && f.activeInHierarchy) all.Add(f.transform.position);
        count = 0; var at = Vector3.zero;
        for (int i = 0; i < all.Count; i += 7)
        {
            var sum = Vector3.zero; int n = 0;
            foreach (var f in all) if ((f - all[i]).sqrMagnitude < 144f) { sum += f; n++; }
            if (n > count) { count = n; at = sum / n; }
        }
        return at;
    }

    // End whatever world event is on and hold the scheduler off, so random events don't land in a take.
    static void Calm()
    {
        var m = MatchManager.Instance; if (m == null) return;
        double now = MatchManager.Now;
        m.ServerStartEvent(WorldEventKind.None, now, now, Vector3.zero, 0);
        var we = typeof(WorldEvents).GetField("s_instance", BF)?.GetValue(null);
        if (we != null) Set(we, "_nextAt", now + 100000.0);
    }

    // Keep the survival clock from running out mid-session.
    static void Extend()
    {
        var m = MatchManager.Instance;
        if (m != null && m.Phase == MatchPhase.Playing) Set(m, "_roundEndTime", MatchManager.Now + 540.0);
    }
}
