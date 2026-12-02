// Reef Run HUD paint filter - THROUGH WATER.
// The plates float a little below a moving surface: their painted edges sway with a slow refraction,
// the edges split faintly into colour like light through a wave, a glint slides along the top, and a soft
// abyss-blue shadow sits under each plate (drawn into the filter's write margin).
Shader "Hidden/ReefRun/HudFilter/ThroughWater"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _GrainTex ("Grain tile (painted)", 2D) = "gray" {}
        _CausticTex ("Caustic tile (painted)", 2D) = "black" {}
        _GrainScale ("Grain px per tile", Float) = 256
        _CausticScale ("Caustic px per tile", Float) = 520
        _Amount ("Amount", Range(0, 1)) = 1
        _Caustics ("Caustics", Range(0, 1)) = 0
        _Pulse ("Pulse", Range(0, 1)) = 0
        _PulseColor ("Pulse colour", Color) = (0.94, 0.32, 0.35, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Blend One Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "ReefRunUIFilter.cginc"

            half4 frag(v2f i) : SV_Target
            {
                Frag f = MakeFrag(i);

                // refraction: two slow crossing swells, in element pixels, so a big panel and a chip sway alike
                float2 p = f.px;
                float2 sway = float2(sin(p.y * 0.045 + f.t * 1.3) + 0.5 * sin(p.y * 0.11 - f.t * 2.1),
                                     sin(p.x * 0.035 - f.t * 1.1) + 0.5 * sin(p.x * 0.09 + f.t * 1.7)) * 1.4 * _Amount;
                half4 src = Tap(f, sway);
                // a faint colour split along the sway, strongest on the edges
                half4 r = Tap(f, sway * 1.6);
                half4 b = Tap(f, sway * 0.4);
                half a = src.a;
                half3 rgb = PaintOf(src);
                half split = 0.5 * _Amount;
                rgb.r = lerp(rgb.r, PaintOf(r).r, split * saturate(1 - r.a + a));
                rgb.b = lerp(rgb.b, PaintOf(b).b, split * saturate(1 - b.a + a));
                a = max(a, max(r.a, b.a) * 0.6 * _Amount);

                // a glint sliding along the top edge, broken by the caustic net
                half above = Tap(f, sway + float2(0, 3)).a;
                half rim = saturate(src.a - above);
                half glint = smoothstep(0.12, 0.5, CausticNet(f, 0.06, 2.0));
                rgb += half3(0.8, 1.0, 1.0) * rim * (0.25 + glint) * 0.6 * _Amount;

                if (_Caustics > 0)
                {
                    half caus = smoothstep(0.2, 0.7, CausticNet(f, 0.03, 3.0));
                    rgb += half3(0.55, 0.95, 0.93) * caus * saturate(f.n.y) * _Caustics * 0.35;
                }

                rgb *= 1 + Grain(f) * 0.15 * _Amount;

                half ring = Ring(f, 3.5);
                half edge = saturate((src.a - ring) * 2.2) * src.a;
                half4 halo = Pulse(f, rgb, a, edge);

                // soft shadow under the plate, down and a touch right
                half sh = (Tap(f, float2(3, -7)).a + Tap(f, float2(7, -9)).a + Tap(f, float2(-1, -9)).a
                         + Tap(f, float2(3, -12)).a) * 0.25;
                half4 shadow = half4(0.01, 0.06, 0.10, 1) * sh * 0.45 * _Amount;

                half4 col = half4(FromPaint(rgb) * a, a);
                return col + (halo + shadow * (1 - halo.a)) * (1 - a);
            }
            ENDCG
        }
    }
}
