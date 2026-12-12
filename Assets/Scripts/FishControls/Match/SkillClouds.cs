using UnityEngine;
using UnityEngine.Rendering.HighDefinition;

namespace FishGame
{
    /// <summary>
    /// The two clouds fish skills leave in the water, as runtime volumetric fog (like the reef conditions' hazes):
    ///   * Murk: dark ink that hides what's inside it, for everyone including the shark,
    ///   * Hush: a faint pale haze that marks where voices make no ripples, made only on fish machines.
    /// Each one fades out over its last second and removes itself.
    /// </summary>
    public class SkillClouds : MonoBehaviour
    {
        LocalVolumetricFog _fog;
        float _until, _mfp;

        /// <summary>Ink: a dense dark cloud of this radius.</summary>
        public static void Murk(Vector3 at, float radius, float seconds) =>
            Spawn("MurkCloud", at, radius, seconds, new Color(0.02f, 0.03f, 0.05f), 1.2f);

        /// <summary>The Hush bubble, drawn for fish only (never for the shark, even if it was sent here).</summary>
        public static void Hush(Vector3 at, float radius, float seconds)
        {
            var me = LocalFish();
            if (me != null && (me.IsSharkBody || me.IsOut)) return;
            Spawn("HushBubble", at, radius, seconds, new Color(0.55f, 0.9f, 0.95f), 14f);
            FishAllies.MarkZone(at, radius, seconds, "HUSH");
        }

        static FishPlayer LocalFish()
        {
            if (Mirror.NetworkClient.active)
                return Mirror.NetworkClient.localPlayer != null ? Mirror.NetworkClient.localPlayer.GetComponent<FishPlayer>() : null;
            foreach (var fp in FishPlayer.All) if (fp != null && fp.IsOfflineSandboxBody) return fp;
            return null;
        }

        static void Spawn(string name, Vector3 at, float radius, float seconds, Color albedo, float meanFreePath)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var fog = go.AddComponent<LocalVolumetricFog>();
            var p = fog.parameters;
            p.albedo = albedo;
            p.meanFreePath = meanFreePath;
            p.size = Vector3.one * radius * 2f;
            p.positiveFade = Vector3.one * 0.35f;
            p.negativeFade = Vector3.one * 0.35f;
            p.distanceFadeStart = 10000f;
            p.distanceFadeEnd = 10000f;
            fog.parameters = p;
            var c = go.AddComponent<SkillClouds>();
            c._fog = fog;
            c._mfp = meanFreePath;
            c._until = Time.time + seconds;
        }

        void Update()
        {
            float left = _until - Time.time;
            if (left <= 0f) { Destroy(gameObject); return; }
            if (left < 1.2f)
            {
                var p = _fog.parameters;
                p.meanFreePath = Mathf.Lerp(_mfp * 12f, _mfp, left / 1.2f);   // thins out as it ends
                _fog.parameters = p;
            }
        }
    }
}
