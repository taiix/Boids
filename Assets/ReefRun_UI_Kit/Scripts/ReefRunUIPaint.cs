// Reef Run - per-element settings for the "ReefRun/UI Painted" shader.
// Add to any Image / RawImage that shows a ReefRun_UI_Kit sprite and pick a Look.
//  * Elements with the same settings share one material, so the canvas still batches.
//  * Writes the element's 0..1 rect position into UV1 (caustics fade, sheen sweep, danger rim).
//  * Hover / select can switch on the sheen; an attached Selectable greys the paint when not interactable.
//  * Animation runs on unscaled time, so it keeps moving in pause menus (timeScale = 0).
// Needs Resources/ReefRunUIPainted.mat (Tools > Reef Run > Create Painted UI Material makes it).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(Graphic))]
[AddComponentMenu("UI/Effects/Reef Run Paint")]
public class ReefRunUIPaint : BaseMeshEffect, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
{
    public enum Look { Panel, Card, Button, HeroButton, Key, Tag, Bar, Badge, Icon, Danger, Custom }

    [System.Serializable]
    public struct Settings
    {
        [Range(0, 2)] public float relief;
        [Range(0, 1)] public float wetEdge;
        [Range(0, 1)] public float grain;
        [Range(0, 1)] public float caustics;
        [Range(0, 1)] public float sheen;
        [Range(0, 1)] public float pulse;
        [Range(0, 1)] public float disabled;
        public Color pulseColor;
    }

    static readonly Color SharkRed = new Color(0.94f, 0.32f, 0.35f);
    static readonly Color Amber = new Color(1f, 0.71f, 0.28f);

    public static Settings Preset(Look look)
    {
        switch (look)
        {
            case Look.Panel:      return S(1.00f, 0.35f, 0.35f, 0.45f, 0, 0);
            case Look.Card:       return S(1.00f, 0.35f, 0.35f, 0.35f, 0, 0);
            case Look.Button:     return S(1.10f, 0.30f, 0.30f, 0, 0, 0);
            case Look.HeroButton: return S(1.10f, 0.30f, 0.30f, 0, 0.75f, 0);
            case Look.Key:        return S(1.00f, 0.22f, 0.15f, 0, 0, 0);
            case Look.Tag:        return S(1.00f, 0.30f, 0.30f, 0, 0, 0);
            case Look.Bar:        return S(0.80f, 0.20f, 0.20f, 0, 0, 0);
            case Look.Badge:      return S(0.90f, 0.25f, 0.20f, 0, 0, 0);
            case Look.Icon:       return S(0.50f, 0.12f, 0.10f, 0, 0, 0);
            case Look.Danger:     return S(1.00f, 0.40f, 0.30f, 0, 0, 0.85f);
            default:              return S(0.65f, 0.30f, 0.20f, 0, 0, 0);
        }
    }

    static Settings S(float relief, float edge, float grain, float caustics, float sheen, float pulse)
    {
        return new Settings { relief = relief, wetEdge = edge, grain = grain, caustics = caustics, sheen = sheen,
                              pulse = pulse, pulseColor = SharkRed };
    }

    [SerializeField] Look look = Look.Panel;
    [Tooltip("Only used when Look = Custom")]
    [SerializeField] Settings custom = S(0.65f, 0.30f, 0.20f, 0, 0, 0);
    [Tooltip("Sweep a sheen across while hovered / selected (buttons, cards)")]
    [SerializeField] bool sheenOnHover = false;
    [Tooltip("Grey the paint when the Selectable on this object is not interactable")]
    [SerializeField] bool followSelectable = true;
    [Tooltip("Pulse amber instead of shark red (e.g. job pins)")]
    [SerializeField] bool amberPulse = false;

    bool hovered, selected, wasInteractable = true;
    Selectable selectable;

    public Look CurrentLook { get => look; set { look = value; Apply(); } }

    // ---------------------------------------------------------------- shared materials
    const string BaseMaterialPath = "ReefRunUIPainted";
    static Material baseMaterial;
    static readonly Dictionary<long, Material> cache = new Dictionary<long, Material>();
    static readonly int RelId = Shader.PropertyToID("_BodyStrength"), EdgeId = Shader.PropertyToID("_EdgePool"),
        GrainId = Shader.PropertyToID("_GrainStrength"), CausId = Shader.PropertyToID("_CausticStrength"),
        SheenId = Shader.PropertyToID("_SheenStrength"), PulseId = Shader.PropertyToID("_PulseStrength"),
        PulseColId = Shader.PropertyToID("_PulseColor"), DisId = Shader.PropertyToID("_Disabled"),
        TimeId = Shader.PropertyToID("_ReefRunUITime");

    static long Key(Settings s)
    {
        long q(float v) => (long)Mathf.Clamp(Mathf.RoundToInt(v * 40), 0, 80);
        long k = q(s.relief);
        k = k * 81 + q(s.wetEdge); k = k * 81 + q(s.grain); k = k * 81 + q(s.caustics);
        k = k * 81 + q(s.sheen); k = k * 81 + q(s.pulse); k = k * 81 + q(s.disabled);
        k = k * 2 + (s.pulseColor.g > 0.5f ? 1 : 0);
        return k;
    }

    static Material MaterialFor(Settings s)
    {
        if (baseMaterial == null)
        {
            baseMaterial = Resources.Load<Material>(BaseMaterialPath);
            if (baseMaterial == null) return null;
        }
        long key = Key(s);
        if (cache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(baseMaterial) { name = "ReefRunUIPainted (" + key + ")", hideFlags = HideFlags.DontSave };
        m.SetFloat(RelId, s.relief); m.SetFloat(EdgeId, s.wetEdge); m.SetFloat(GrainId, s.grain);
        m.SetFloat(CausId, s.caustics); m.SetFloat(SheenId, s.sheen); m.SetFloat(PulseId, s.pulse);
        m.SetColor(PulseColId, s.pulseColor); m.SetFloat(DisId, s.disabled);
        cache[key] = m;
        return m;
    }

    Settings Current()
    {
        var s = look == Look.Custom ? custom : Preset(look);
        if (amberPulse) s.pulseColor = Amber;
        if (sheenOnHover && (hovered || selected)) s.sheen = Mathf.Max(s.sheen, 0.8f);
        if (followSelectable && selectable != null && !selectable.IsInteractable()) s.disabled = 1;
        return s;
    }

    public void Apply()
    {
        if (graphic == null) return;
        var m = MaterialFor(Current());
        if (m != null && graphic.material != m) graphic.material = m;
    }

    // ---------------------------------------------------------------- lifecycle
    protected override void OnEnable()
    {
        base.OnEnable();
        selectable = GetComponent<Selectable>();
        var canvas = graphic != null ? graphic.canvas : null;
        if (canvas != null) canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        Apply();
    }

    protected override void OnDisable()
    {
        if (graphic != null) graphic.material = null;
        base.OnDisable();
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        if (isActiveAndEnabled) Apply();
    }
#endif

    void Update()
    {
        if (!followSelectable || selectable == null) return;
        bool now = selectable.IsInteractable();
        if (now != wasInteractable) { wasInteractable = now; Apply(); }
    }

    public void OnPointerEnter(PointerEventData e) { hovered = true; if (sheenOnHover) Apply(); }
    public void OnPointerExit(PointerEventData e) { hovered = false; if (sheenOnHover) Apply(); }
    public void OnSelect(BaseEventData e) { selected = true; if (sheenOnHover) Apply(); }
    public void OnDeselect(BaseEventData e) { selected = false; if (sheenOnHover) Apply(); }

    // ---------------------------------------------------------------- rect position into UV1
    static readonly List<UIVertex> verts = new List<UIVertex>();

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive()) return;
        var r = graphic.rectTransform.rect;
        float w = Mathf.Max(r.width, 1e-3f), h = Mathf.Max(r.height, 1e-3f);
        verts.Clear();
        vh.GetUIVertexStream(verts);
        for (int i = 0; i < verts.Count; i++)
        {
            var v = verts[i];
            v.uv1 = new Vector4((v.position.x - r.xMin) / w, (v.position.y - r.yMin) / h, 0, 0);
            verts[i] = v;
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }

    // ---------------------------------------------------------------- unscaled time for every painted element
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookTime()
    {
        Canvas.willRenderCanvases -= PushTime;
        Canvas.willRenderCanvases += PushTime;
    }

    static void PushTime() => Shader.SetGlobalFloat(TimeId, Time.unscaledTime);
}
