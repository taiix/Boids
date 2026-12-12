using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;

namespace FishGame
{
    /// <summary>
    /// Reef colour pass for the coral pack, applied at runtime so the pack's materials stay untouched
    /// (the menu reef shares them).
    ///
    /// Palette: some pack materials carry a blue-boosted tint (blue above 1), which turns their purple
    /// textures neon blue. Every coral using one of those gets a colour from <see cref="palette"/>,
    /// picked from its world position, so each coral is a single colour and every client sees the same reef.
    /// Variants are a handful of shared runtime materials (one per source material and palette entry),
    /// so the SRP batcher keeps working.
    ///
    /// Fill light: a soft warm spot on the active camera, the way a diver's lamp brings back the reds
    /// the water ate. It never touches the volumetric fog, so the water looks the same.
    ///
    /// Disable or remove the component to get the original look back.
    /// </summary>
    [DisallowMultipleComponent]
    public class ReefColour : MonoBehaviour
    {
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        [Header("Coral palette")]
        [SerializeField] bool recolourCorals = true;
        [Tooltip("Only materials whose name starts with this are considered.")]
        [SerializeField] string materialPrefix = "M_Seabed";
        [Tooltip("A material's tint counts as blue-boosted when its blue channel is at least this.")]
        [SerializeField] float blueBoostThreshold = 1.2f;
        [Tooltip("Tints handed out to the blue-boosted corals. Values above 1 are fine: the textures are dark.")]
        [SerializeField] Color[] palette =
        {
            new Color(2.00f, 0.90f, 1.15f), // pink
            new Color(2.10f, 1.05f, 0.50f), // coral orange
            new Color(2.00f, 0.72f, 0.62f), // red
            new Color(1.35f, 1.15f, 1.45f), // lavender
            new Color(1.90f, 1.55f, 0.60f), // yellow
            new Color(1.80f, 0.75f, 1.45f), // magenta
        };

        [Header("Camera fill light")]
        [SerializeField] bool fillLight = true;
        [SerializeField] float fillLumen = 1500000f;
        [SerializeField] float fillRange = 16f;
        [SerializeField] float fillTemperature = 4800f;
        [SerializeField] float fillSpotAngle = 110f;
        [Tooltip("Offset from the camera, in camera space.")]
        [SerializeField] Vector3 fillOffset = new Vector3(0f, 0.6f, 0f);

        readonly Dictionary<(Material, int), Material> _variants = new Dictionary<(Material, int), Material>();
        readonly Dictionary<Renderer, Material[]> _originals = new Dictionary<Renderer, Material[]>();
        Light _light;
        Camera _lightCamera;

        void OnEnable()
        {
            if (recolourCorals)
            {
                Recolour();
                // The reefs are grown from the terrain's seed once the seabed is ready, often after this.
                CoralReefs.Rebuilt += Recolour;
            }
        }

        void OnDisable()
        {
            CoralReefs.Rebuilt -= Recolour;
            foreach (var kv in _originals)
                if (kv.Key) kv.Key.sharedMaterials = kv.Value;
            _originals.Clear();
            foreach (var m in _variants.Values) Destroy(m);
            _variants.Clear();
            if (_light) Destroy(_light.gameObject);
            _light = null;
            _lightCamera = null;
        }

        void Recolour()
        {
            if (palette == null || palette.Length == 0) return;
            _originals.Keys.Where(r => !r).ToList().ForEach(r => _originals.Remove(r)); // rebuilt reefs
            var renderers = FindObjectsByType<MeshRenderer>();
            foreach (var r in renderers)
            {
                if (_originals.ContainsKey(r)) continue;
                var mats = r.sharedMaterials;
                Material[] swapped = null;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!IsBlueBoosted(m)) continue;
                    swapped ??= (Material[])mats.Clone();
                    swapped[i] = Variant(m, PaletteIndex(r));
                }
                if (swapped == null) continue;
                _originals[r] = mats;
                r.sharedMaterials = swapped;
            }
        }

        bool IsBlueBoosted(Material m)
        {
            if (!m || !m.name.StartsWith(materialPrefix)) return false;
            int id = m.HasProperty(BaseColorId) ? BaseColorId : m.HasProperty(ColorId) ? ColorId : -1;
            return id != -1 && m.GetColor(id).b >= blueBoostThreshold;
        }

        // One colour per coral: all LODs and parts share the LODGroup's position.
        int PaletteIndex(Renderer r)
        {
            var group = r.GetComponentInParent<LODGroup>();
            var p = group ? group.transform.position : r.transform.position;
            unchecked
            {
                int h = Mathf.RoundToInt(p.x * 10f) * 73856093
                      ^ Mathf.RoundToInt(p.y * 10f) * 19349663
                      ^ Mathf.RoundToInt(p.z * 10f) * 83492791;
                return (int)((uint)h % (uint)palette.Length);
            }
        }

        Material Variant(Material source, int index)
        {
            if (_variants.TryGetValue((source, index), out var v)) return v;
            v = new Material(source) { name = source.name + " (reef " + index + ")" };
            var c = palette[index];
            if (v.HasProperty(BaseColorId)) v.SetColor(BaseColorId, c);
            if (v.HasProperty(ColorId)) v.SetColor(ColorId, c);
            _variants[(source, index)] = v;
            return v;
        }

        void LateUpdate()
        {
            if (!fillLight) return;
            var cam = Camera.main;
            if (!cam) return;
            if (!_light) CreateLight();
            if (cam != _lightCamera)
            {
                _light.transform.SetParent(cam.transform, false);
                _light.transform.localPosition = fillOffset;
                _light.transform.localRotation = Quaternion.identity;
                _lightCamera = cam;
            }
        }

        void CreateLight()
        {
            var go = new GameObject("Reef Fill Light");
            _light = go.AddComponent<Light>();
            var hd = go.AddComponent<HDAdditionalLightData>();
            _light.type = LightType.Spot;
            _light.spotAngle = fillSpotAngle;
            _light.innerSpotAngle = fillSpotAngle * 0.35f;
            _light.range = fillRange;
            _light.shadows = LightShadows.None;
            _light.useColorTemperature = true;
            _light.colorTemperature = fillTemperature;
            _light.color = Color.white;
            _light.lightUnit = LightUnit.Lumen;
            _light.intensity = fillLumen;
            hd.affectsVolumetric = false; // keep the water and fog exactly as they are
            hd.volumetricDimmer = 0f;
        }
    }
}
