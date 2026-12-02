// Reef Run - painted UI shader (uGUI).
// Drop-in replacement for UI/Default on any Image/RawImage that uses the ReefRun_UI_Kit sprites.
// Works with Screen Space Overlay / Camera / World canvases, Mask, RectMask2D, Sprite Atlases,
// and in Built-in, URP and HDRP (UI is drawn unlit, like UI/Default).
//
// What it adds, all kept subtle so the brushwork stays the star:
//   Paint body   - the bristle grooves catch a top light, so strokes read as thick gouache, not a flat PNG
//   Wet edge     - pigment pools a little darker just inside the painted edge
//   Paper grain  - a Krita-painted dry-brush tile, locked to the element (it moves with it, never swims)
//   Caustics     - sun ripples drifting over the top of panels, from above the waterline
//   Sheen        - a broken, hand-feeling light pass across a button (Ready Up, ability ready, focus)
//   Pulse        - a slow heartbeat glow at the edge for shark / danger elements
//   Disabled     - pigment goes chalky and grey
// Rect-space effects (caustics fade, sheen, pulse) need the ReefRunUIPaint component, which writes
// the element's normalised rect position into UV1 and picks per-element settings.
Shader "ReefRun/UI Painted"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)

        [Header(Paint body)]
        _BodyStrength ("Bristle relief", Range(0, 2)) = 0.7
        _BodyRadius ("Relief radius (texels)", Range(0.5, 4)) = 1.4
        _LightDir ("Light direction (xy)", Vector) = (-0.35, 1, 0, 0)
        _EdgePool ("Wet edge darkening", Range(0, 1)) = 0.35
        _EdgeWidth ("Wet edge width (texels)", Range(1, 12)) = 5

        [Header(Paper grain)]
        _GrainTex ("Grain tile (painted)", 2D) = "gray" {}
        _GrainScale ("Grain px per tile", Float) = 256
        _GrainStrength ("Grain strength", Range(0, 1)) = 0.3

        [Header(Caustics)]
        _CausticTex ("Caustic tile (painted)", 2D) = "black" {}
        _CausticColor ("Caustic colour", Color) = (0.62, 0.95, 0.93, 1)
        _CausticStrength ("Caustic strength", Range(0, 1)) = 0.0
        _CausticScale ("Caustic px per tile", Float) = 520
        _CausticSpeed ("Caustic speed", Float) = 0.035
        _CausticDepth ("Fade from top (0-1 of height)", Range(0.05, 1)) = 0.6

        [Header(Sheen)]
        _SheenColor ("Sheen colour", Color) = (1, 1, 0.94, 1)
        _SheenStrength ("Sheen strength", Range(0, 1)) = 0.0
        _SheenWidth ("Sheen width", Range(0.02, 0.6)) = 0.16
        _SheenPeriod ("Sheen period (s)", Float) = 3.2
        _SheenAngle ("Sheen slant", Range(-1, 1)) = 0.35

        [Header(Pulse)]
        _PulseColor ("Pulse colour", Color) = (0.94, 0.32, 0.35, 1)
        _PulseStrength ("Pulse strength", Range(0, 1)) = 0.0
        _PulseSpeed ("Pulse beats per second", Float) = 1.1

        [Header(State)]
        _Disabled ("Disabled", Range(0, 1)) = 0

        [Header(UI)]
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                float2 rectUV   : TEXCOORD1;   // written by ReefRunUIPaint (0..1 across the rect); 0 if absent
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 uv       : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                float2 rectUV   : TEXCOORD2;
                float2 localPx  : TEXCOORD3;
                half4  mask     : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _UIMaskSoftnessX;
            float _UIMaskSoftnessY;

            half _BodyStrength, _BodyRadius, _EdgePool, _EdgeWidth;
            float4 _LightDir;
            sampler2D _GrainTex;   float _GrainScale;   half _GrainStrength;
            sampler2D _CausticTex; float _CausticScale, _CausticSpeed; half _CausticStrength, _CausticDepth; fixed4 _CausticColor;
            fixed4 _SheenColor; half _SheenStrength, _SheenWidth, _SheenAngle; float _SheenPeriod;
            fixed4 _PulseColor; half _PulseStrength; float _PulseSpeed;
            half _Disabled;
            float _ReefRunUITime;   // unscaled time, set globally by ReefRunUIPaint (keeps animating in pause menus)

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 vPosition = UnityObjectToClipPos(v.vertex);
                o.worldPosition = v.vertex;
                o.vertex = vPosition;

                float2 pixelSize = vPosition.w;
                pixelSize /= float2(1, 1) * abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                float4 clampedRect = clamp(_ClipRect, -2e10, 2e10);
                o.mask = half4(v.vertex.xy * 2 - clampedRect.xy - clampedRect.zw,
                               0.25 / (0.25 * half2(_UIMaskSoftnessX, _UIMaskSoftnessY) + abs(pixelSize.xy)));

                o.uv = v.texcoord;
                o.rectUV = v.rectUV;
                o.localPx = v.vertex.xy;     // canvas units, local to this element: grain moves with it
                o.color = v.color * _Color;
                return o;
            }

            inline half lumaOf(half4 c) { return dot(c.rgb, half3(0.30, 0.59, 0.11)) * c.a; }

            fixed4 frag(v2f IN) : SV_Target
            {
                float t = _ReefRunUITime > 0 ? _ReefRunUITime : _Time.y;
                float2 ts = _MainTex_TexelSize.xy;
                half4 c = tex2D(_MainTex, IN.uv) + _TextureSampleAdd;
                half a = c.a;

                // ---- paint body: height = paint thickness (alpha) + a touch of value from the bristle marks
                float2 r = ts * _BodyRadius;
                // value differences inside a stroke are small on dark paint, so they are weighted up
                half hL = lumaOf(tex2D(_MainTex, IN.uv - float2(r.x, 0))) * 2.2 + tex2D(_MainTex, IN.uv - float2(r.x, 0)).a * 0.35;
                half hR = lumaOf(tex2D(_MainTex, IN.uv + float2(r.x, 0))) * 2.2 + tex2D(_MainTex, IN.uv + float2(r.x, 0)).a * 0.35;
                half hD = lumaOf(tex2D(_MainTex, IN.uv - float2(0, r.y))) * 2.2 + tex2D(_MainTex, IN.uv - float2(0, r.y)).a * 0.35;
                half hU = lumaOf(tex2D(_MainTex, IN.uv + float2(0, r.y))) * 2.2 + tex2D(_MainTex, IN.uv + float2(0, r.y)).a * 0.35;
                half2 grad = half2(hR - hL, hU - hD);
                half2 L = normalize(_LightDir.xy + 1e-4);
                half lit = -dot(grad, L);                       // slopes that fall toward the light face it
                half body = lit * _BodyStrength;
                // light paint shows shadow more than highlight and vice versa, like real gouache
                half val = dot(c.rgb, half3(0.30, 0.59, 0.11));
                half hi = saturate(body) * lerp(1.0, 0.45, val);
                half sh = saturate(-body) * lerp(0.55, 1.0, val);

                // ---- wet edge: average coverage in a ring; inside-but-near-edge pixels get darker pigment
                float2 e = ts * _EdgeWidth;
                half ring = tex2D(_MainTex, IN.uv + float2( e.x, 0)).a + tex2D(_MainTex, IN.uv + float2(-e.x, 0)).a
                          + tex2D(_MainTex, IN.uv + float2(0,  e.y)).a + tex2D(_MainTex, IN.uv + float2(0, -e.y)).a
                          + tex2D(_MainTex, IN.uv + e * 0.7).a + tex2D(_MainTex, IN.uv - e * 0.7).a
                          + tex2D(_MainTex, IN.uv + float2(e.x, -e.y) * 0.7).a + tex2D(_MainTex, IN.uv + float2(-e.x, e.y) * 0.7).a;
                half edge = saturate((a - ring / 8) * 2.2) * a;

                // ---- paper grain, locked to the element
                half g = tex2D(_GrainTex, IN.localPx / _GrainScale).r - 0.5;

                half3 rgb = c.rgb;                              // sprites are straight-alpha PNGs
                rgb *= 1 - edge * _EdgePool;
                rgb *= 1 + g * _GrainStrength * (1 - 0.6 * edge);   // relative, so dark paint isn't speckled
                rgb = rgb + hi * (0.22 + 0.5 * (1.0 - rgb)) * 0.5 - sh * rgb * 0.5;

                // ---- rect-space effects (needs ReefRunUIPaint for rectUV)
                float2 ru = IN.rectUV;
                if (_CausticStrength > 0)
                {
                    float2 p = IN.localPx / _CausticScale;
                    // sampled from blurry mips: soft ripples of light, never thin lines that read as cracks
                    half c1 = tex2Dbias(_CausticTex, float4(p + float2(t * _CausticSpeed, t * _CausticSpeed * 0.4), 0, 3.0)).r;
                    half c2 = tex2Dbias(_CausticTex, float4(p * 1.31 + float2(-t * _CausticSpeed * 0.7, t * _CausticSpeed * 0.9) + 0.37, 0, 3.5)).r;
                    half caus = smoothstep(0.12, 0.62, c1 + c2);    // light gathers where the two nets overlap
                    caus *= saturate(0.55 + hi * 3 + g * 1.2);     // it lands on the ridges of the brushwork
                    half fromTop = saturate((ru.y - (1 - _CausticDepth)) / _CausticDepth);
                    fromTop *= fromTop;
                    rgb += _CausticColor.rgb * caus * fromTop * _CausticStrength * 0.6 * (1 - 0.5 * edge);
                }
                if (_SheenStrength > 0)
                {
                    float phase = frac(t / max(_SheenPeriod, 0.1));
                    float pos = lerp(-0.4, 1.4, saturate(phase * 1.6));   // sweep, then rest
                    float x = ru.x + (ru.y - 0.5) * _SheenAngle;
                    half band = 1 - saturate(abs(x - pos) / _SheenWidth);
                    band = band * band * (3 - 2 * band);
                    band *= saturate(0.55 + g * 2.2 + hi * 1.5);          // broken by grain and bristles
                    rgb = lerp(rgb, _SheenColor.rgb, band * _SheenStrength * 0.75);
                }
                half beat = 0;
                half halo = 0;
                if (_PulseStrength > 0)
                {
                    beat = 0.5 + 0.5 * sin(t * _PulseSpeed * 6.2832);
                    beat = beat * beat * _PulseStrength;
                    // warm light along the painted rim (the chip itself is often red already, so lift, don't tint)
                    half3 warm = lerp(_PulseColor.rgb, half3(1, 0.86, 0.78), 0.55);
                    rgb += warm * saturate(edge * 1.8) * beat * 0.45;
                    // halo breathing out into the sprite's transparent margin
                    float2 hw = ts * _EdgeWidth * 2.6;
                    half far = tex2D(_MainTex, IN.uv + float2( hw.x, 0)).a + tex2D(_MainTex, IN.uv + float2(-hw.x, 0)).a
                             + tex2D(_MainTex, IN.uv + float2(0,  hw.y)).a + tex2D(_MainTex, IN.uv + float2(0, -hw.y)).a;
                    halo = saturate((ring / 8) * 0.9 + far * 0.18 - a) * beat;
                }

                // ---- disabled: chalky, grey pigment
                half grey = dot(rgb, half3(0.30, 0.59, 0.11));
                rgb = lerp(rgb, lerp(grey.xxx, half3(0.55, 0.62, 0.64), 0.35), _Disabled);
                a *= lerp(1, 0.75, _Disabled);

                half4 col = half4(saturate(rgb), a) * IN.color;
                col.rgb *= col.a;                               // blend mode is premultiplied
                half ha = halo * 0.55 * IN.color.a * (1 - _Disabled);
                col += half4(_PulseColor.rgb * ha, ha);         // glow sits behind/around the paint

                #ifdef UNITY_UI_CLIP_RECT
                half2 m = saturate((_ClipRect.zw - _ClipRect.xy - abs(IN.mask.xy)) * IN.mask.zw);
                col *= m.x * m.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
        ENDCG
        }
    }
    Fallback "UI/Default"
}
