using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;

namespace FishGame
{
    /// <summary>
    /// As a round starts, behind the loading screen: does ahead of time the work a first sight or sound would
    /// otherwise do in the middle of play. The first time a body broke the surface the game stalled on all of
    /// it at once - the graphics driver setting up the shaders for everything above the water (sky, clouds,
    /// the sea seen from above, the island, the gulls, the splash itself), the splash sound read from disk and
    /// decompressed, the splash's simulated frames copied out of their meshes (garbage enough to set off a
    /// collection) and its pieces built. So: a hidden camera looks around above the water for a few frames
    /// with a splash in front of it, the short sound effects load, and the splash pools and frames are made.
    /// The local player's controls start it (once per round's scene); LaunchOverlay waits for it.
    /// </summary>
    public class FirstUseWarmup : MonoBehaviour
    {
        const float GiveUpAfter = 6f;       // never hold the loading screen longer than this
        const float MaxClipSeconds = 12f;   // longer, decompressed whole, isn't worth holding in memory early
        const int ClipsPerFrame = 3, MeshesPerFrame = 6;

        // Shots of the hidden camera: round the horizon from just above the water, the nearest gull, then the
        // surface from just under and just over it (the waterline).
        const int RoundShots = 6, GullShot = RoundShots, UnderShot = RoundShots + 1, OverShot = RoundShots + 2,
                  Shots = RoundShots + 3;
        const float EyeHeight = 2.5f;

        static FirstUseWarmup s_running;
        static Scene s_doneFor;

        readonly List<AudioClip> _clips = new List<AudioClip>();
        readonly List<Mesh> _meshes = new List<Mesh>();
        int _clip, _mesh, _shot = -1;
        bool _pools;
        float _giveUpAt;
        Camera _cam;
        RenderTexture _target;

        /// <summary>True while it's still working (the loading screen stays up until it's done).</summary>
        public static bool Busy => s_running != null;

        /// <summary>Start it for the round in the active scene; does nothing if it already ran for it.</summary>
        public static void Run()
        {
            var scene = SceneManager.GetActiveScene();
            if (s_running != null || s_doneFor == scene) return;
            s_doneFor = scene;
            s_running = new GameObject("First-use warm-up").AddComponent<FirstUseWarmup>();
        }

        void Start()
        {
            _giveUpAt = Time.unscaledTime + GiveUpAfter;
            CollectClips();
            var lib = WaterFxLibrary.Get();
            if (lib != null)
            {
                if (lib.leapSplash != null) _meshes.AddRange(lib.leapSplash);
                if (lib.entrySplash != null) _meshes.AddRange(lib.entrySplash);
            }
        }

        void LateUpdate()
        {
            if (Time.unscaledTime > _giveUpAt) { Destroy(gameObject); return; }
            bool sounds = LoadSomeClips();
            bool splashes = PrepareSomeSplashes();
            bool sights = LookAround();
            if (sounds && splashes && sights) Destroy(gameObject);
        }

        // ------------------------------------------------------------------ sounds

        // Every short sound effect in the library. They're imported to load on first play, which reads and
        // decompresses them on the spot: a stall the first time anything splashes, bites or swishes.
        void CollectClips()
        {
            var lib = GameAudio.Lib;
            if (lib == null) return;
            foreach (var field in lib.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.FieldType == typeof(AudioClip)) Consider(field.GetValue(lib) as AudioClip);
                else if (field.FieldType == typeof(AudioClip[]) && field.GetValue(lib) is AudioClip[] clips)
                    foreach (var clip in clips) Consider(clip);
            }
        }

        // Short effects (decompressed whole as they load), and the long loops kept compressed in memory (loading
        // those just reads their compressed data: well under a megabyte each). Music streams by itself.
        void Consider(AudioClip clip)
        {
            if (clip == null || clip.loadType == AudioClipLoadType.Streaming || _clips.Contains(clip)) return;
            if (clip.length <= MaxClipSeconds || clip.loadType == AudioClipLoadType.CompressedInMemory)
                _clips.Add(clip);
        }

        bool LoadSomeClips()
        {
            for (int loaded = 0; loaded < ClipsPerFrame && _clip < _clips.Count; _clip++)
            {
                var clip = _clips[_clip];
                if (clip == null || clip.loadState != AudioDataLoadState.Unloaded) continue;
                clip.LoadAudioData();
                loaded++;
            }
            return _clip >= _clips.Count;
        }

        // ------------------------------------------------------------------ splashes

        bool PrepareSomeSplashes()
        {
            if (!_pools)
            {
                WaterFx.PreparePools();
                _pools = true;
                return false;
            }
            // (frames already read in an earlier round cost nothing: only reading one counts)
            for (int read = 0; read < MeshesPerFrame && _mesh < _meshes.Count; _mesh++)
                if (MeshSplash.Prepare(_meshes[_mesh])) read++;
            return _mesh >= _meshes.Count;
        }

        // ------------------------------------------------------------------ sights

        // One shot a frame from a small hidden camera set up like the player's (same frame settings, so the
        // same shaders), into a tiny texture nobody sees. True once the last shot has been drawn.
        bool LookAround()
        {
            if (_shot >= Shots) return true;
            var view = WaterFx.ViewCamera;
            if (view == null) return false;     // no camera to copy yet
            if (_cam == null) MakeCamera(view);

            if (++_shot >= Shots)               // last frame's shot was the last one
            {
                _cam.enabled = false;           // (the sounds or splashes may still be going: stop drawing)
                return true;
            }

            float surface = WaterFx.SurfaceY;
            Vector3 p = view.transform.position;
            float yaw = view.transform.eulerAngles.y;
            Vector3 eye = new Vector3(p.x, surface + EyeHeight, p.z);
            Quaternion look = Quaternion.Euler(6f, yaw + _shot * (360f / RoundShots), 0f);
            if (_shot == GullShot && NearestGull(p) is Seagull gull)
            {
                Vector3 g = gull.transform.position;
                Vector3 away = new Vector3(eye.x - g.x, 0f, eye.z - g.z);
                away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.back;
                eye = new Vector3(g.x, surface + EyeHeight, g.z) + away * 10f;
                look = Quaternion.LookRotation(g - eye);
            }
            else if (_shot == UnderShot)
            {
                eye.y = surface - 0.15f;
                look = Quaternion.Euler(-12f, yaw, 0f);
            }
            else if (_shot == OverShot)
            {
                eye.y = surface + 0.2f;
                look = Quaternion.Euler(10f, yaw, 0f);
            }
            _cam.transform.SetPositionAndRotation(eye, look);

            // A leap's splash in front of the first shot (and of the waterline ones, still playing by then):
            // the 3D water, droplets, spray, ripples and the sea pushed about. Seen only up here - the player is
            // far below on the seabed and the 3D water only draws for cameras above the surface.
            if (_shot == 0)
            {
                Vector3 ahead = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 8f;
                WaterFx.Splash(new Vector3(p.x, surface, p.z) + ahead, Vector3.up * 6f, 1.2f);
            }
            return false;
        }

        void MakeCamera(Camera view)
        {
            _target = new RenderTexture(320, 180, 24) { name = "First-use warm-up" };
            var go = new GameObject("Warm-up camera");
            go.transform.SetParent(transform, false);
            _cam = go.AddComponent<Camera>();
            _cam.CopyFrom(view);
            if (view.TryGetComponent(out HDAdditionalCameraData from))
            {
                if (!go.TryGetComponent(out HDAdditionalCameraData to)) to = go.AddComponent<HDAdditionalCameraData>();
                from.CopyTo(to);
            }
            _cam.targetTexture = _target;   // off screen: WaterFx.ViewCamera and the rest never take it for the view
            _cam.depth = view.depth - 1f;
        }

        static Seagull NearestGull(Vector3 from)
        {
            var flock = FindAnyObjectByType<Seagulls>();
            if (flock == null) return null;
            Seagull best = null;
            float bestSq = float.MaxValue;
            foreach (var gull in flock.Gulls)
            {
                if (gull == null) continue;
                Vector3 d = gull.transform.position - from;
                d.y = 0f;
                if (d.sqrMagnitude < bestSq) { bestSq = d.sqrMagnitude; best = gull; }
            }
            return best;
        }

        void OnDestroy()
        {
            if (_cam != null) _cam.targetTexture = null;
            if (_target != null)
            {
                _target.Release();
                Destroy(_target);
            }
            if (s_running == this) s_running = null;
        }
    }
}
