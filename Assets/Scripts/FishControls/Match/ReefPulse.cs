using System.Collections.Generic;
using Mirror;
using UnityEngine;

namespace FishGame
{
    /// <summary>
    /// The fish team's Reef Pulse: once a round, any living fish can send a sonar wave through the reef
    /// (<see cref="GameInput.ReefPulseKey"/>). Every living fish is then shown where every task still to do is,
    /// a marker on each with its kind and distance that fades out. The price: everyone sees the wave, and the
    /// shark is shown exactly where it was sent from.
    ///
    /// Authority is the host's (<see cref="MatchManager.ServerClaimPulse"/>: one per round, first come first
    /// served, so two fish pressing together get one pulse). What goes where:
    ///   * every machine: where the wave started and when (<see cref="FishPlayer"/>'s RpcReefPulse) - the shark
    ///     needs no more than this,
    ///   * each living fish's own connection only: the task list (TargetRpc). The shark's connection, and
    ///     players already out, are never sent it, so a shark client has no pulse data to read.
    /// The markers are drawn by <see cref="RoundScreen"/>; the wave is <see cref="ReefPulseWave"/>.
    /// Offline (the sandbox) it all runs on this machine.
    /// </summary>
    public static class ReefPulse
    {
        /// <summary>How fast the wave spreads, m/s.</summary>
        public const float WaveSpeed = 48f;
        /// <summary>How far it goes before it has faded out, m.</summary>
        public const float WaveRange = 190f;
        /// <summary>How long a task's marker stays once the wave has reached it (the last <see cref="FadeSeconds"/> fading).</summary>
        public const float MarkerSeconds = 22f;
        public const float FadeSeconds = 7f;
        /// <summary>How long the shark is shown the pulse's origin.</summary>
        public const float SharkOriginSeconds = 9f;

        /// <summary>One task, as sent to a fish: where, what, and its network id (0 offline) so the marker can
        /// go as soon as the task is done.</summary>
        public struct Spot
        {
            public Vector3 at;
            public byte kind;
            public uint netId;
        }

        /// <summary>A pulse marker on this (fish's) machine.</summary>
        public class Marker
        {
            public Object task;   // null if it isn't spawned here: the marker then stays on its spot
            public bool hadTask;  // it had one: once that's gone (despawned), so is the marker
            public ReefTaskKind kind;
            public Vector3 at;
            public float shownAt; // when the wave gets there (Time.time)
            public float until;
        }

        static readonly List<Marker> s_markers = new List<Marker>();
        static readonly List<ReefTasks.Entry> s_entries = new List<ReefTasks.Entry>();
        static MatchManager s_round;   // the markers belong to this round's MatchManager

        /// <summary>This fish's pulse markers (empty for the shark, ever).</summary>
        public static IReadOnlyList<Marker> Markers => s_markers;

        /// <summary>The shark's view: where the last pulse came from and until when (Time.time).</summary>
        public static Vector3 SharkOrigin { get; private set; }
        public static float SharkOriginUntil { get; private set; } = -1f;

        /// <summary>Local player, any machine: true for the frame a pulse was set off on this machine (the guide
        /// stops nagging about it).</summary>
        public static float LastSeenAt { get; private set; } = -100f;

        // ------------------------------------------------------------------ asking

        /// <summary>Why this fish can't send the pulse now, or null if it can. Same check on both ends: the
        /// client to say no at once, the host to decide.</summary>
        public static string Refusal(FishPlayer who)
        {
            var m = MatchManager.Instance;
            if (who == null || m == null) return "";
            if (who.IsSharkBody || who.IsOut) return "";
            if (m.PulseUsed) return string.IsNullOrEmpty(m.PulseBy) ? "The reef pulse is used up" : $"{m.PulseBy} already used the reef pulse";
            if (!m.IsPlaying) return "No reef pulse now";
            if (who.IsBeingEaten) return "";
            if (who.TryGetComponent(out FishVitals v) && v.IsDead) return "";
            return null;
        }

        /// <summary>Local fish pressed the key.</summary>
        public static void Request(FishPlayer me)
        {
            string why = Refusal(me);
            if (why != null)
            {
                if (why.Length > 0) MatchHud.Flash(why.ToUpperInvariant(), 1.8f);
                return;
            }
            me.RequestReefPulse();
        }

        // ------------------------------------------------------------------ the host decides

        /// <summary>Server (or offline): <paramref name="who"/> asked for the pulse.</summary>
        public static void ServerActivate(FishPlayer who)
        {
            bool offline = MatchManager.Offline;
            if (!offline && !NetworkServer.active) return;
            var m = MatchManager.Instance;
            string why = Refusal(who);
            if (why != null || m == null || !m.ServerClaimPulse(who.PlayerName))
            {
                if (!offline && who != null && !string.IsNullOrEmpty(why)) who.ServerReefPulseRefused(why);
                return;
            }

            Vector3 origin = who.transform.position;
            double at = MatchManager.Now;
            string by = who.PlayerName;
            MatchLog.Write("reef_pulse", by, -1f, $"at={origin.x:0}/{origin.z:0}");

            // Everyone: the wave and where it came from.
            if (offline) ShowWave(origin, at, by, who);
            else who.ServerReefPulseWave(origin, at, by);

            // Living fish only: where the tasks are.
            var spots = ServerSpots();
            if (offline) { ShowTasks(spots, origin, at); return; }
            foreach (var fp in FishPlayer.All)
                if (ReceivesTasks(fp)) fp.ServerReefPulseTasks(spots, origin, at);
        }

        // A fish still in the round, with a connection to send to. Never the shark, never a ghost.
        static bool ReceivesTasks(FishPlayer fp) =>
            fp != null && fp.netId != 0 && fp.connectionToClient != null && !fp.IsSharkBody && !fp.IsOut;

        public static Spot[] ServerSpots()
        {
            ReefTasks.Collect(s_entries);
            var spots = new Spot[s_entries.Count];
            for (int i = 0; i < spots.Length; i++)
            {
                var e = s_entries[i];
                var id = e.task is Component c ? c.GetComponent<NetworkIdentity>() : null;
                spots[i] = new Spot { at = e.at, kind = (byte)e.kind, netId = id != null ? id.netId : 0 };
            }
            return spots;
        }

        // ------------------------------------------------------------------ every machine

        /// <summary>Every machine: a pulse went off at <paramref name="origin"/> at <paramref name="at"/>
        /// (MatchManager.Now), sent by <paramref name="by"/>. The wave, its sound and the news.</summary>
        public static void ShowWave(Vector3 origin, double at, string by, FishPlayer sender)
        {
            ReefPulseWave.Spawn(origin, at);
            LastSeenAt = Time.time;

            var me = LocalPlayer();
            bool mine = me != null && me == sender;
            if (me != null && me.IsSharkBody && !me.IsOut)
            {
                // The shark hears exactly where it came from.
                SharkOrigin = origin;
                SharkOriginUntil = Time.time + SharkOriginSeconds;
                SharkTargeting.HearPulse(origin);
                MatchHud.Flash("REEF PULSE! FOLLOW THE WAVE BACK", 2.6f);
            }
            else if (mine) MatchHud.Flash("REEF PULSE! THE SHARK HEARD WHERE YOU ARE", 2.6f);
            else
            {
                string who = string.IsNullOrEmpty(by) ? "A fish" : by.ToUpperInvariant();
                MatchHud.Flash($"{who} SENT A REEF PULSE", 2.2f);
            }
        }

        /// <summary>A living fish's machine: the tasks the pulse found. Each marker shows as the wave reaches it.</summary>
        public static void ShowTasks(Spot[] spots, Vector3 origin, double at)
        {
            var me = LocalPlayer();
            if (me == null || me.IsSharkBody || me.IsOut || spots == null) return;   // never shown to the shark
            NewRound();
            s_markers.Clear();
            float sentAgo = Mathf.Max(0f, (float)(MatchManager.Now - at));
            foreach (var s in spots)
            {
                Object task = MatchManager.Offline ? FindOffline(s) : ReefTasks.Find(s.netId);
                float reach = Vector3.Distance(origin, s.at) / WaveSpeed - sentAgo;
                float shown = Time.time + Mathf.Clamp(reach, 0f, WaveRange / WaveSpeed);
                s_markers.Add(new Marker
                {
                    task = task,
                    hadTask = task != null,
                    kind = (ReefTaskKind)s.kind,
                    at = s.at,
                    shownAt = shown,
                    until = shown + MarkerSeconds,
                });
            }
        }

        /// <summary>A living fish's machine, for a skill (Survey): the tasks, marked at once for
        /// <paramref name="seconds"/>, added to any Reef Pulse markers already up.</summary>
        public static void ShowTasksNow(Spot[] spots, float seconds)
        {
            var me = LocalPlayer();
            if (me == null || me.IsSharkBody || me.IsOut || spots == null) return;   // never shown to the shark
            NewRound();
            foreach (var s in spots)
            {
                Object task = MatchManager.Offline ? FindOffline(s) : ReefTasks.Find(s.netId);
                s_markers.Add(new Marker
                {
                    task = task,
                    hadTask = task != null,
                    kind = (ReefTaskKind)s.kind,
                    at = s.at,
                    shownAt = Time.time,
                    until = Time.time + seconds,
                });
            }
        }

        // Offline nothing is spawned: the task at that spot.
        static Object FindOffline(Spot s)
        {
            ReefTasks.Collect(s_entries);
            foreach (var e in s_entries)
                if ((byte)e.kind == s.kind && (e.at - s.at).sqrMagnitude < 0.01f) return e.task;
            return null;
        }

        /// <summary>Every frame (RoundScreen): drop markers that ran out, whose task is done, or that belong to
        /// another round; forget everything for a shark or a player out of the round.</summary>
        public static void Tick(FishPlayer me)
        {
            NewRound();
            var m = MatchManager.Instance;
            if (me == null || me.IsSharkBody || me.IsOut || m == null || !m.RoundRunning) s_markers.Clear();
            // (a marker whose task isn't spawned here just runs its time out)
            s_markers.RemoveAll(k => Time.time > k.until || (k.hadTask && (k.task == null || !ReefTasks.Where(k.task, out _))));
            if (me == null || !me.IsSharkBody || (m != null && m.IsOver)) SharkOriginUntil = -1f;
        }

        // A new MatchManager (scene reloaded for the next round): nothing carries over.
        static void NewRound()
        {
            var m = MatchManager.Instance;
            if (m == s_round) return;
            s_round = m;
            s_markers.Clear();
            SharkOriginUntil = -1f;
            if (m != null) ReefPulseWave.Prepare();
        }

        /// <summary>How visible a marker is now, 0-1 (0 before the wave gets there).</summary>
        public static float Alpha(Marker k)
        {
            float t = Time.time;
            if (t < k.shownAt) return 0f;
            float fadeIn = Mathf.Clamp01((t - k.shownAt) / 0.35f);
            return fadeIn * Mathf.Clamp01((k.until - t) / FadeSeconds);
        }

        static FishPlayer LocalPlayer()
        {
            if (NetworkClient.active)
                return NetworkClient.localPlayer != null ? NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
            foreach (var fp in FishPlayer.All)
                if (fp != null && fp.IsOfflineSandboxBody) return fp;
            return null;
        }
    }

    /// <summary>
    /// The Reef Pulse's wave on this machine: a sphere around where it was sent, drawn with ReefPulseWave.shader
    /// (Resources/WorldEvents/ReefPulseWave.mat), spreading at <see cref="ReefPulse.WaveSpeed"/> and fading out
    /// by <see cref="ReefPulse.WaveRange"/>. A deep boom at the start; when the front passes this machine's
    /// camera, a soft shake. Cosmetic, nothing networked.
    /// </summary>
    public class ReefPulseWave : MonoBehaviour
    {
        static Material s_material;
        static Mesh s_sphere;

        Vector3 _origin;
        double _start;
        Material _mat;
        bool _passed;
        static readonly int RadiusId = Shader.PropertyToID("_Radius");
        static readonly int FadeId = Shader.PropertyToID("_Fade");
        static readonly int OriginId = Shader.PropertyToID("_Origin");
        static readonly int WidthId = Shader.PropertyToID("_Width");

        static ReefPulseWave s_warming;
        int _warmFrames;          // > 0: the warm-up copy (Prepare), drawn at no strength for this many frames
        float _warmGiveUpAt;

        static bool LoadParts()
        {
            if (s_material == null) s_material = Resources.Load<Material>("WorldEvents/ReefPulseWave");
            if (s_sphere == null) s_sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            return s_material != null && s_sphere != null;
        }

        static ReefPulseWave Make(string name, Vector3 at)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            go.AddComponent<MeshFilter>().sharedMesh = s_sphere;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var w = go.AddComponent<ReefPulseWave>();
            w._mat = new Material(s_material);
            mr.sharedMaterial = w._mat;
            return w;
        }

        /// <summary>
        /// As a round starts (behind the loading screen): load the wave and its sounds, and draw the wave once
        /// around the camera at no strength (it adds nothing to the picture). The first real pulse then doesn't
        /// stall on reading them from disk or on the graphics driver building the wave's shader - that stall
        /// was the pulse's hitch in builds.
        /// </summary>
        public static void Prepare()
        {
            var lib = GameAudio.Lib;
            if (lib != null)
            {
                if (lib.sonar != null) lib.sonar.LoadAudioData();
                if (lib.rumble != null) lib.rumble.LoadAudioData();
            }
            if (s_warming != null || !LoadParts()) return;
            s_warming = Make("ReefPulseWave (warm-up)", Vector3.zero);
            s_warming._warmFrames = 3;
            s_warming._warmGiveUpAt = Time.unscaledTime + 60f;
            s_warming._mat.SetFloat(FadeId, 0f);
        }

        public static void Spawn(Vector3 origin, double start)
        {
            LoadParts();
            var lib = GameAudio.Lib;
            if (lib != null)
            {
                // a deep sonar thump where it went off, and a low swell everyone feels
                GameAudio.PlayAtPitched(lib.sonar, origin, 1f, 160f, 0.5f);
                GameAudio.PlayPitched(lib.sonar, 0.35f, 0.42f);
                GameAudio.Play(lib.rumble, 0.4f, 0.05f);
            }
            if (s_material == null || s_sphere == null)
            {
                Debug.LogWarning("[ReefPulse] Resources/WorldEvents/ReefPulseWave.mat is missing - no wave drawn.");
                return;
            }
            var w = Make("ReefPulseWave", origin);
            w._origin = origin;
            w._start = start;
            w.Tick();
            WaterFx.Shockwave(origin, 6f, 0.6f);
            WaterFx.BubbleBurst(origin, 14, 0.6f, 1.6f, new Vector2(0.05f, 0.14f));
        }

        void Update() => Tick();

        void Tick()
        {
            if (_warmFrames > 0) { Warm(); return; }
            float t = Mathf.Max(0f, (float)(MatchManager.Now - _start));
            float radius = t * ReefPulse.WaveSpeed;
            float life = radius / ReefPulse.WaveRange;
            if (life >= 1f) { Destroy(gameObject); return; }

            // bright at first, thinning and dimming as it spreads
            float fade = Mathf.Clamp01(t / 0.12f) * (1f - life) * (1f - life);
            _mat.SetFloat(RadiusId, radius);
            _mat.SetFloat(FadeId, fade);
            _mat.SetFloat(WidthId, Mathf.Lerp(1.8f, 5f, life));
            _mat.SetVector(OriginId, _origin);
            // the mesh is a unit-diameter sphere: just bigger than the front, so every pixel the front can
            // touch is drawn
            float size = (radius + 8f) * 2f;
            transform.localScale = new Vector3(size, size, size);

            var cam = Camera.main;
            if (!_passed && cam != null && Vector3.Distance(cam.transform.position, _origin) <= radius)
            {
                _passed = true;
                GameFeel.Shake(Mathf.Lerp(0.32f, 0.12f, life));
            }
        }

        // The warm-up copy: a small sphere around the camera (every pixel runs the shader) with no strength,
        // for a few frames once there's a camera to draw for, then gone.
        void Warm()
        {
            var cam = WaterFx.ViewCamera;
            if (cam == null)
            {
                if (Time.unscaledTime > _warmGiveUpAt) Destroy(gameObject);
                return;
            }
            transform.position = cam.transform.position;
            transform.localScale = new Vector3(6f, 6f, 6f);
            _mat.SetFloat(FadeId, 0f);
            _mat.SetFloat(RadiusId, 1f);
            _mat.SetFloat(WidthId, 1.8f);
            _mat.SetVector(OriginId, cam.transform.position);
            if (--_warmFrames <= 0) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
            if (s_warming == this) s_warming = null;
        }
    }
}
