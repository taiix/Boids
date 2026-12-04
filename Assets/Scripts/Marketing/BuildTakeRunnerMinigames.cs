// Marketing only, second take set: "Reef Run.exe" -reefrun-takes -reefrun-takes2 ...
// Plays each minigame the way a player would, by queueing keyboard / mouse events into the Input System
// (the same path real keys take), then records a few shark chases. The untangle board is the exception:
// its knots are dragged with the mouse through UI Toolkit, so here the knots are moved along the same
// path a drag would take. Nothing else about the minigames is changed or skipped.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using FishGame;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public partial class BuildTakeRunner
{
    IEnumerator MinigameTakes()
    {
        if (Me() != null && Me().IsSharkBody) yield return Swap();

        yield return StationTake<LeakStation>("b60_70_leak", 14f, PlayLeak);
        yield return StationTake<CoralScrubStation>("b60_71_coral", 13f, PlayCoral);
        yield return StationTake<UntangleStation>("b60_72_untangle", 9f, PlayUntangle);
        yield return TrashTake("b60_73_netball", 11f);
        yield return SandTake("b60_74_sandhide", 9f);

        yield return Swap();
        yield return Take("b60_80_shark_chase", 10f, 0.4f, new Vector3(-22f, 2f, -16f), c =>
        {
            c.hunt = true; c.boost = true; c.throttle = 1f; c.lungeRange = 7f; c.turnRate = 75f; c.sonarAt = 0.6f;
        });
        yield return Take("b60_81_shark_chase_side", 10f, 0.4f, new Vector3(-18f, 1f, 14f), c =>
        {
            c.hunt = true; c.boost = true; c.throttle = 1f; c.lungeRange = 9f; c.turnRate = 80f;
            c.freeYawFrom = 70f; c.freeYawTo = 35f; c.freePitch = 6f;
        });
        yield return Take("b60_82_shark_lunge_front", 8f, 0.4f, new Vector3(16f, 1.5f, -14f), c =>
        {
            c.hunt = true; c.boost = true; c.throttle = 1f; c.lungeRange = 10f; c.turnRate = 90f;
            c.freeYawFrom = 150f; c.freeYawTo = 120f; c.freePitch = 4f;
        });
    }

    // ------------------------------------------------------------------ input

    static readonly HashSet<Key> s_held = new HashSet<Key>();

    static void SendKeys()
    {
        if (Keyboard.current == null) return;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(s_held.ToArray()));
    }

    static void Hold(Key k, bool down)
    {
        if (down ? s_held.Add(k) : s_held.Remove(k)) SendKeys();
    }

    // A tap: down for two frames, then up (one queued event is read on the next frame's update).
    IEnumerator Tap(Key k)
    {
        Hold(k, true);
        yield return null; yield return null;
        Hold(k, false);
    }

    static void MouseMove(Vector2 delta)
    {
        if (Mouse.current != null) InputSystem.QueueDeltaStateEvent(Mouse.current.delta, delta);
    }

    static float F(object o, string f) => o == null ? 0f : System.Convert.ToSingle(Get(o, f));

    // ------------------------------------------------------------------ stations

    IEnumerator StationTake<T>(string name, float seconds, System.Func<T, float, IEnumerator> play) where T : MinigameStation
    {
        Calm(); Extend(); Feed();
        var me = Me();
        T st = null; float best = float.MaxValue;
        foreach (var s in MinigameStation.All)
            if (s is T t && !t.Done)
            {
                float d = (t.transform.position - me.transform.position).sqrMagnitude;
                if (d < best) { best = d; st = t; }
            }
        if (st == null) { Log($"{name}: no {typeof(T).Name} in this round; skipped"); yield break; }

        Vector3 dir = Vector3.ProjectOnPlane(me.transform.position - st.transform.position, Vector3.up);
        if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
        Put(st.transform.position + dir.normalized * 2.3f + Vector3.up * 0.9f, st.transform.position + Vector3.up * 0.9f);
        yield return new WaitForSecondsRealtime(0.5f);

        var c = GameplayClip.Record(name, seconds, 0.6f, 60, false);
        float t0 = Time.realtimeSinceStartup;
        yield return new WaitForSecondsRealtime(1.4f);   // the fish at the station, the prompt up
        st.Interact();
        yield return null;
        yield return play(st, t0 + seconds + 0.6f);
        s_held.Clear(); SendKeys();
        yield return WaitFor(() => c == null || c.Done, 60f, name);
        Log($"{name}: {c?.Status}, solved={st.Done}");
        yield return new WaitForSecondsRealtime(1f);
    }

    // Keep the needle in the band: tap toward the middle when the needle's coasting point (where its
    // velocity will carry it) is more than half a tap away from it.
    IEnumerator PlayLeak(LeakStation st, float until)
    {
        while (Time.realtimeSinceStartup < until && !st.Done)
        {
            float v = F(st, "_value"), vel = F(st, "_vel");
            float coast = v + vel * 2.2f / 1.6f;
            if (coast > 0.62f) yield return Tap(Key.A);       // one tap moves the coasting point 0.22
            else if (coast < 0.38f) yield return Tap(Key.D);
            else yield return null;
            for (int i = 0; i < 4; i++) yield return null;   // a human-ish tap rate
        }
    }

    // Circle the mouse at a steady pace inside the green speed band.
    IEnumerator PlayCoral(CoralScrubStation st, float until)
    {
        float gain = 1f;
        while (Time.realtimeSinceStartup < until && !st.Done)
        {
            var cur = (Vector2)Get(st, "_cursor");
            float speed = F(st, "_speed01");
            gain = Mathf.Clamp(gain * (1f + 0.04f * (0.46f - speed) / 0.46f), 0.2f, 5f);
            Vector2 tangent = new Vector2(-cur.y, cur.x);
            float step = 0.1f * gain;                    // radians per frame at 60 fps
            MouseMove(new Vector2(tangent.x, -tangent.y) * step / 0.012f);
            yield return null;
        }
    }

    // Drag each knot in turn to its spot round a circle (the board's untangled layout).
    IEnumerator PlayUntangle(UntangleStation st, float until)
    {
        var board = Get(st, "_board");
        if (board == null) yield break;
        var nodes = (Vector2[])Get(board, "nodes");
        var mark = board.GetType().GetMethod("MarkDirtyRepaint");
        yield return new WaitForSecondsRealtime(0.8f);   // look at the mess first
        int n = nodes.Length;
        for (int i = 0; i < n && Time.realtimeSinceStartup < until && !st.Done; i++)
        {
            float a = -Mathf.PI / 2f + i * Mathf.PI * 2f / n;
            Vector2 to = new Vector2(0.5f + 0.36f * Mathf.Cos(a), 0.5f + 0.36f * Mathf.Sin(a));
            Vector2 from = nodes[i];
            Set(board, "selected", i);
            float dur = Mathf.Lerp(0.3f, 0.6f, Vector2.Distance(from, to));
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / dur);
                nodes[i] = Vector2.Lerp(from, to, k) + new Vector2(0f, Mathf.Sin(k * Mathf.PI) * 0.03f);
                mark?.Invoke(board, null);
                yield return null;
            }
            nodes[i] = to; mark?.Invoke(board, null);
            yield return new WaitForSecondsRealtime(0.12f);
        }
        while (Time.realtimeSinceStartup < until && !st.Done) yield return null;
    }

    // ------------------------------------------------------------------ net ball

    IEnumerator TrashTake(string name, float seconds)
    {
        Calm(); Extend(); Feed();
        var me = Me();
        TrashMinigame ball = null; float best = float.MaxValue;
        foreach (var t in FindObjectsByType<TrashMinigame>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (t.CanInteract && t.TryGetComponent(out PushableTrash pt) && pt.FishNeeded > 1)
            {
                float d = (t.transform.position - me.transform.position).sqrMagnitude;
                if (d < best) { best = d; ball = t; }
            }
        if (ball == null)
            foreach (var t in FindObjectsByType<TrashMinigame>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (t.CanInteract) { ball = t; break; }
        if (ball == null) { Log($"{name}: no trash to push; skipped"); yield break; }

        var hole = Sinkhole.Nearest(ball.transform.position, out _);
        Vector3 toHole = hole != null ? hole.Centre - ball.transform.position : Vector3.forward;
        toHole.y = 0f;
        float r = ball.TryGetComponent(out PushableTrash p) ? p.Radius : 1f;
        Put(ball.transform.position - toHole.normalized * (r + 1.2f) + Vector3.up * 0.3f, ball.transform.position + Vector3.up * 0.3f);
        yield return new WaitForSecondsRealtime(0.5f);

        var c = GameplayClip.Record(name, seconds, 0.6f, 60, false);
        float until = Time.realtimeSinceStartup + seconds + 0.6f;
        yield return new WaitForSecondsRealtime(1.0f);
        ball.Interact();
        yield return null;

        // Press SPACE when the needle will be near the middle of the box it's sweeping through.
        var ui = typeof(TrashMinigameUI).GetField("s_instance", BF)?.GetValue(null);
        int lastPress = -10;
        while (Time.realtimeSinceStartup < until && TrashMinigameUI.IsOpen)
        {
            float needle = F(ui, "_needle"), dir = F(ui, "_dir"), speed = F(ui, "_speed");
            float rate = 2f / Mathf.Max(0.2f, F(ui, "sweepSeconds")) * (1f + F(ui, "speedUpAtFull") * speed);
            float next = needle + dir * rate * (1f / 60f) * 2f;
            int side = next > 0f ? 1 : -1;
            float centre = side < 0 ? F(ui, "_leftPos") : F(ui, "_rightPos");
            var gauge = Get(ui, "_gauge");
            string state = Get(gauge, side < 0 ? "leftState" : "rightState")?.ToString();
            if (state == "Ready" && Mathf.Abs(next - centre) < F(ui, "Half") * 0.3f && Time.frameCount - lastPress > 6)
            {
                lastPress = Time.frameCount;
                yield return Tap(Key.Space);
            }
            else yield return null;
        }
        s_held.Clear(); SendKeys();
        yield return WaitFor(() => c == null || c.Done, 60f, name);
        Log($"{name}: {c?.Status}");
        yield return new WaitForSecondsRealtime(1f);
    }

    // ------------------------------------------------------------------ sand hide

    IEnumerator SandTake(string name, float seconds)
    {
        Calm(); Extend(); Feed();
        SandHide.RequireShark = false;   // solo round: no shark to hide from, so allow the prompt anyway
        var me = Me();
        var terrain = FindAnyObjectByType<TestTerrain>();
        if (terrain == null || !terrain.TryGetComponent(out MeshCollider seabed)) { Log($"{name}: no seabed; skipped"); yield break; }
        var s = BigSchool(out _);
        Vector3 at = s + new Vector3(6f, 0f, 6f);
        if (!seabed.Raycast(new Ray(new Vector3(at.x, seabed.bounds.max.y + 5f, at.z), Vector3.down), out var hit, seabed.bounds.size.y + 10f))
        { Log($"{name}: no sand under the school; skipped"); yield break; }
        Put(hit.point + Vector3.up * 0.9f, s);
        yield return new WaitForSecondsRealtime(0.5f);

        var c = GameplayClip.Record(name, seconds, 0.6f, 60, false);
        float until = Time.realtimeSinceStartup + seconds + 0.6f;
        yield return new WaitForSecondsRealtime(1.0f);
        Hold(Key.C, true);                                   // hold C on the seabed: dig in
        yield return WaitFor(() => SandHide.LocalBuried, 4f, "bury");
        Hold(Key.C, false);

        var hide = FindAnyObjectByType<SandHide>();
        float lastBeat = -1f;
        while (Time.realtimeSinceStartup < until && SandHide.LocalBuried && hide != null)
        {
            float clock = F(hide, "_beatClock") + 2f / 60f;    // where the beat clock will be when the tap lands
            float phase = clock / 1.1f;
            float beat = Mathf.Round(phase);
            if (beat >= 1f && beat > lastBeat && Mathf.Abs(phase - beat) * 1.1f < 0.03f)
            {
                lastBeat = beat;
                yield return Tap(Key.Space);
            }
            else yield return null;
        }
        s_held.Clear(); SendKeys();
        SandHide.RequireShark = true;
        yield return WaitFor(() => c == null || c.Done, 60f, name);
        Log($"{name}: {c?.Status}");
        yield return new WaitForSecondsRealtime(1f);
    }
}
