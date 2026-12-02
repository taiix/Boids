// Reef Run HUD paint filter - GOUACHE.
// The ReefRun_UI_Kit painted shader, ported to a UI Toolkit filter: the bristle grooves catch a top-left
// light so the strokes read as thick paint, pigment pools darker inside each edge, Krita dry-brush grain,
// and soft sun ripples across the top of the big panels.
Shader "Hidden/ReefRun/HudFilter/Gouache"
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

            // paint thickness: coverage plus the value of the bristle marks (paint space)
            half Height(half4 c) { return Luma(PaintOf(c)) * c.a * 2.2 + c.a * 0.35; }

            half4 frag(v2f i) : SV_Target
            {
                Frag f = MakeFrag(i);
                half4 src = Tap(f, 0);
                half a = src.a;
                half3 rgb = PaintOf(src);

                // paint body: relief lit from top-left
                const float r = 1.25;
                half2 grad = half2(Height(Tap(f, float2(r, 0))) - Height(Tap(f, float2(-r, 0))),
                                   Height(Tap(f, float2(0, r))) - Height(Tap(f, float2(0, -r))));
                half body = -dot(grad, normalize(half2(-0.35, 1))) * 2.2 * _Amount;
                half val = Luma(rgb);
                half hi = saturate(body) * lerp(1.0, 0.45, val);
                half sh = saturate(-body) * lerp(0.55, 1.0, val);

                // wet edge: pigment pools just inside the painted edge
                half ring = Ring(f, 3.5);
                half edge = saturate((a - ring) * 2.2) * a;

                half g = Grain(f);
                rgb *= 1 - edge * 0.35 * _Amount;
                rgb *= 1 + g * 0.32 * _Amount * (1 - 0.6 * edge);
                rgb += g * 0.07 * _Amount;   // a little absolute grain too, or the dark abyss paint shows none
                rgb = rgb + hi * (0.22 + 0.5 * (1.0 - rgb)) * 0.5 - sh * rgb * 0.5;

                if (_Caustics > 0)
                {
                    half caus = smoothstep(0.12, 0.62, CausticNet(f, 0.035, 3.0));
                    caus *= saturate(0.55 + hi * 3 + g * 1.2);          // lands on the ridges of the brushwork
                    half fromTop = saturate((f.n.y - 0.4) / 0.6);
                    rgb += half3(0.62, 0.95, 0.93) * caus * fromTop * fromTop * _Caustics * 0.6 * (1 - 0.5 * edge);
                }

                half4 halo = Pulse(f, rgb, a, edge);
                half4 col = half4(FromPaint(rgb) * a, a);
                return col + halo * (1 - a);
            }
            ENDCG
        }
    }
}
