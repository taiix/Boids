// Reef Run - shared code for the HUD's paint filters (UI Toolkit custom filters, see HudPaint.cs).
// HDRP has no UI Shader Graph, so the painted look reaches UI Toolkit as a post pass: UI Toolkit draws the
// element (a painted plate or a bar) into an atlas render texture, then runs one of these shaders over it.
//
// Every look shares the same four filter parameters (bound by the FilterFunctionDefinition assets in
// Resources/Hud/Paint):
//   _Amount     0..1  how much of the look (bars and chips get less than panels)
//   _Caustics   0..1  sun ripples (big panels only)
//   _Pulse      0..1  danger heartbeat (shark heard you, last minute)
//   _PulseColor       red for danger, amber for jobs
// _MainTex arrives premultiplied (it's the previous pass's output), and the project is linear without
// force-gamma, so the shaders work in linear space and output premultiplied colour.
#ifndef REEFRUN_UI_FILTER_INCLUDED
#define REEFRUN_UI_FILTER_INCLUDED

#include "UnityCG.cginc"
#include "UnityUIEFilter.cginc"

sampler2D _MainTex;
float4 _MainTex_TexelSize;
sampler2D _GrainTex;
sampler2D _CausticTex;
float _GrainScale;
float _CausticScale;

half _Amount;
half _Caustics;
half _Pulse;
half4 _PulseColor;

float _ReefRunUITime;   // unscaled time, pushed by HudPaint (keeps moving while paused)

struct v2f
{
    float4 vertex : SV_POSITION;
    float2 uv : TEXCOORD0;
    float rectIndex : TEXCOORD1;
};

v2f vert(FilterVertexInput v)
{
    v2f o;
    o.vertex = UnityObjectToClipPos(v.vertex);
    o.uv = v.uv;
    o.rectIndex = GetFilterRectIndex(v);
    return o;
}

// Where this fragment sits in the element. The filtered element lives in a sub-rect of an atlas, so the
// atlas UV is turned into 0..1 across the element (n) and into element pixels (px).
struct Frag
{
    float2 uv;      // atlas uv
    float4 rect;    // the element's rect in the atlas (xy origin, zw size)
    float2 n;       // 0..1 across the element, y = 1 at the top
    float2 px;      // pixels from the element's bottom-left: locks grain/caustics to the element
    float2 ts;      // one texel
    float t;
};

Frag MakeFrag(v2f i)
{
    Frag f;
    f.uv = i.uv;
    f.rect = GetFilterUVRect((uint)(i.rectIndex + 0.5));
    f.ts = _MainTex_TexelSize.xy;
    f.n = (i.uv - f.rect.xy) / f.rect.zw;
    f.px = f.n * abs(f.rect.zw) / f.ts;
    // idle motion (sway, drifting light) is frozen at one fixed moment: plates read as still paint.
    // Only the danger heartbeat in Pulse() runs on real time.
    f.t = 7.3;
    return f;
}

// One tap, offset in element pixels (+y = up). Clamped to the element's rect so a neighbour in the
// atlas never bleeds in.
half4 Tap(Frag f, float2 offPx)
{
    float2 uv = f.uv + offPx * f.ts * sign(f.rect.zw);
    float2 lo = f.rect.xy + f.ts * 0.5 * sign(f.rect.zw);
    float2 hi = f.rect.xy + f.rect.zw - f.ts * 0.5 * sign(f.rect.zw);
    uv = clamp(uv, min(lo, hi), max(lo, hi));
    return tex2D(_MainTex, uv);
}

half3 Unpremul(half4 c) { return c.a > 1e-4 ? c.rgb / c.a : half3(0, 0, 0); }
half Luma(half3 c) { return dot(c, half3(0.30, 0.59, 0.11)); }

// The looks are tuned on the painted values as Krita shows them (gamma), not on linear light: in linear,
// the dark abyss paint has almost no value range left for the brush marks to catch light with.
half3 ToPaint(half3 lin) { return LinearToGammaSpace(max(lin, 0)); }
half3 FromPaint(half3 paint) { return GammaToLinearSpace(saturate(paint)); }
// A tap's colour in paint space (unpremultiplied).
half3 PaintOf(half4 premul) { return ToPaint(Unpremul(premul)); }

// Krita dry-brush grain, -0.5..0.5, locked to the element.
half Grain(Frag f) { return tex2D(_GrainTex, f.px / _GrainScale).r - 0.5; }

// Two drifting copies of the painted light net, crossed. blur = mip bias: high = soft ripples,
// low = the sharp net you see on the seabed.
half CausticNet(Frag f, float speed, float blur)
{
    float2 p = f.px / _CausticScale;
    half c1 = tex2Dbias(_CausticTex, float4(p + float2(f.t * speed, f.t * speed * 0.4), 0, blur)).r;
    half c2 = tex2Dbias(_CausticTex, float4(p * 1.31 + float2(-f.t * speed * 0.7, f.t * speed * 0.9) + 0.37, 0, blur + 0.5)).r;
    return c1 + c2;
}

// Average coverage on a ring of 8 taps, radius r px: < own alpha just inside an edge.
half Ring(Frag f, float r)
{
    float d = r * 0.7071;
    return (Tap(f, float2(r, 0)).a + Tap(f, float2(-r, 0)).a + Tap(f, float2(0, r)).a + Tap(f, float2(0, -r)).a
          + Tap(f, float2(d, d)).a + Tap(f, float2(-d, -d)).a + Tap(f, float2(d, -d)).a + Tap(f, float2(-d, d)).a) * 0.125;
}

// Danger heartbeat: a warm lift along the painted rim and a soft halo breathing out past the edge
// (into the filter's write margin). Returns the premultiplied halo to put under the paint; rgb is lit in place.
half4 Pulse(Frag f, inout half3 rgb, half a, half edge)
{
    if (_Pulse <= 0) return 0;
    float now = _ReefRunUITime > 0 ? _ReefRunUITime : _Time.y;
    half beat = 0.5 + 0.5 * sin(now * 1.1 * 6.2832);
    beat = beat * beat * _Pulse;
    half3 pc = ToPaint(_PulseColor.rgb);    // bound colours arrive linear; rgb here is paint space
    half3 warm = lerp(pc, half3(1, 0.86, 0.78), 0.55);
    rgb += warm * saturate(edge * 1.8) * beat * 0.45;
    half near = Ring(f, 4);
    half far = Ring(f, 10);
    half halo = saturate(near * 1.1 + far * 0.8 - a) * beat;   // strong enough to read over sunlit sand
    return half4(_PulseColor.rgb * halo, halo);   // premultiplied, linear
}

#endif
