using System.Collections.Generic;
using Mirror;
using UnityEngine;
using UnityEngine.Rendering;

namespace FishGame
{
    /// <summary>
    /// Tasks are hard to spot on the seabed: every open task gives a soft warm glint now and then, so a fish
    /// swimming past catches the twinkle from afar. Fish only (the shark never gets task positions), seen only
    /// on this machine, nothing is sent. Reads <see cref="ReefTasks"/>; spawns itself in any scene with a seabed.
    ///
    /// The same twinkle, in cool white-blue, marks the schools of the local fish's own species: the ones it can
    /// blend into to hide (F), so a fish knows where its cover is.
    /// </summary>
    public class TaskGlints : MonoBehaviour
    {
        const float Every = 2.6f;          // seconds between a task's glints (randomised a little)
        const float Life = 1.5f;
        const float ReachM = 70f;          // glints further off than this are skipped
        static readonly Color Warm = new Color(1f, 0.82f, 0.38f, 1f);
        static readonly Color Cool = new Color(0.6f, 0.95f, 1f, 1f);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (_, __) => Ensure();
            Ensure();
        }

        static void Ensure()
        {
            if (FindAnyObjectByType<TaskGlints>() != null || FindAnyObjectByType<TestTerrain>() == null) return;
            new GameObject("TaskGlints").AddComponent<TaskGlints>();
        }

        ParticleSystem _ps;
        Material _material;
        readonly List<ReefTasks.Entry> _entries = new List<ReefTasks.Entry>();
        readonly Dictionary<Object, float> _next = new Dictionary<Object, float>();
        float _nextScan;
        readonly Dictionary<Object, float> _nextSchool = new Dictionary<Object, float>();

        void Build()
        {
            var baseMat = Resources.Load<Material>("WaterMotes");
            if (baseMat == null) { enabled = false; return; }
            _material = new Material(baseMat) { name = "TaskGlint" };
            _material.SetFloat("_Gain", 40f);
            _material.SetFloat("_NearFade", 1.5f);
            _material.SetFloat("_FarFadeStart", 50f);
            _material.SetFloat("_FarFadeEnd", 85f);

            var go = new GameObject("Glints");
            go.transform.SetParent(transform, false);
            _ps = go.AddComponent<ParticleSystem>();
            _ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 64;
            main.startSpeed = 0f;
            var emission = _ps.emission; emission.enabled = false;
            var shape = _ps.shape; shape.enabled = false;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _material;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortMode = ParticleSystemSortMode.None;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.minParticleSize = 0f;
            r.maxParticleSize = 0.6f;
            // Layout the mote shader expects: UV in TEXCOORD0.xy, a per-particle random in .z, age in .w.
            r.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
            {
                ParticleSystemVertexStream.Position,
                ParticleSystemVertexStream.Color,
                ParticleSystemVertexStream.UV,
                ParticleSystemVertexStream.StableRandomX,
                ParticleSystemVertexStream.AgePercent,
            });
            _ps.Play();
        }

        void OnDestroy() { if (_material != null) Destroy(_material); }

        // Schools of the same species as this fish (Species is 1 + the library index, 0 the original fish; a
        // school's SpeciesIndex is -1 for the original): a cool twinkle over each one in reach.
        void GlintSchools(FishPlayer me, Vector3 eye)
        {
            int mine = me.Species - 1;
            foreach (var school in BoidsManager.All)
            {
                if (school == null || !school.isActiveAndEnabled || school.SpeciesIndex != mine || school.FishCapacity <= 0) continue;
                if (!_nextSchool.TryGetValue(school, out float due)) due = Time.time + Random.value * Every;
                if (Time.time < due) { _nextSchool[school] = due; continue; }
                _nextSchool[school] = Time.time + Every * Random.Range(0.9f, 1.3f);

                Vector3 at = school.SchoolCenter;
                float dist = Vector3.Distance(eye, at);
                if (dist > ReachM) continue;
                _ps.Emit(new ParticleSystem.EmitParams
                {
                    position = at,
                    velocity = Vector3.zero,
                    startSize = Mathf.Clamp(dist * 0.09f, 2.4f, 6f),
                    startLifetime = Life,
                    startColor = Cool,
                    rotation = 0f,
                    applyShapeToPosition = false,
                }, 1);
            }
        }

        void Update()
        {
            if (_ps == null) { Build(); if (_ps == null) return; }
            var cam = WaterFx.ViewCamera;
            var m = MatchManager.Instance;
            var local = NetworkClient.localPlayer;
            var me = local != null ? local.GetComponent<FishPlayer>() : null;
            if (cam == null || m == null || !m.RoundRunning || me == null || me.IsSharkBody || me.IsOut)
                return;

            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.5f;
                ReefTasks.Collect(_entries);
            }

            Vector3 eye = cam.transform.position;
            GlintSchools(me, eye);
            foreach (var e in _entries)
            {
                if (e.task == null || e.done) continue;
                if (!_next.TryGetValue(e.task, out float due)) due = Time.time + Random.value * Every;
                if (Time.time < due) { _next[e.task] = due; continue; }
                _next[e.task] = Time.time + Every * Random.Range(0.8f, 1.25f);

                float dist = Vector3.Distance(eye, e.at);
                if (dist > ReachM) continue;
                _ps.Emit(new ParticleSystem.EmitParams
                {
                    position = e.at + Vector3.up * 0.9f,
                    velocity = Vector3.zero,
                    startSize = Mathf.Clamp(dist * 0.07f, 1.4f, 4.5f),
                    startLifetime = Life,
                    startColor = Warm,
                    rotation = 0f,
                    applyShapeToPosition = false,
                }, 1);
            }
        }
    }
}
