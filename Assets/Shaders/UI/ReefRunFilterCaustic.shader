// Reef Run HUD paint filter - CAUSTIC LIGHT.
// The HUD sits in the same water as the reef: the sharp sun net from the seabed drifts over every plate,
// brightest at the top where the light comes in, and the plate's upper rim catches the surface light.
// The bottom of each plate sinks a little deeper into blue.
Shader "Hidden/ReefRun/HudFilter/Caustic"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _GrainTex ("Grain tile (painted)", 2D) = "gray" {}
        _CausticTex ("Caustic tile (painted)", 2D) = "black" {}
        _GrainScale ("Grain px per tile", Float) = 256
        _CausticScale ("Caustic px per tile", Float) = 300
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
                half4 src = Tap(f, 0);
                half a = src.a;
                half3 rgb = PaintOf(src);
                half val = Luma(rgb);
                half g = Grain(f);

                // sun ripples: soft pools of light from blurred mips (thin lines read as cracks in the paint),
                // broken up by the dry-brush grain. Every plate gets some; the big panels get the most.
                // (the painted net is sparse: blurred, two crossed copies sum to ~0.1-0.5)
                half net = CausticNet(f, 0.045, 2.2);
                half caus = smoothstep(0.12, 0.5, net) * saturate(0.6 + g * 1.6);
                half up = f.n.y;
                half fall = lerp(0.3, 1.0, up * up);
                half strength = _Amount * (0.5 + 0.5 * _Caustics);
                // light paint (amber tags, keys) shows it as a gentle lift, dark paint as clear light
                rgb += half3(0.45, 0.85, 0.82) * caus * fall * strength * lerp(0.9, 0.3, val);

                // surface light on the upper rim: coverage that has open water just above it
                half above = Tap(f, float2(0, 3)).a;
                half rim = saturate(a - above) * a;
                rgb += half3(0.6, 0.95, 0.92) * rim * 0.45 * _Amount;

                // deeper water toward the bottom of the plate
                rgb *= lerp(half3(0.86, 0.93, 0.98), half3(1, 1, 1), lerp(1, saturate(up * 1.4), _Amount));

                rgb *= 1 + g * 0.18 * _Amount;

                half ring = Ring(f, 3.5);
                half edge = saturate((a - ring) * 2.2) * a;
                half4 halo = Pulse(f, rgb, a, edge);
                half4 col = half4(FromPaint(rgb) * a, a);
                return col + halo * (1 - a);
            }
            ENDCG
        }
    }
}
