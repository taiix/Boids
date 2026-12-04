Shader "HDRP/Reef Pulse Wave"
{
    // The fish team's Reef Pulse (ReefPulse.cs): one sonar wave spreading out from where it was sent.
    // Drawn on a sphere a little bigger than the wave (back faces, so it still covers the screen once the
    // camera is inside it). Each pixel works the wave out exactly instead of trusting the sphere's facets:
    //   * a bright band where the wave front is sweeping over the seabed, rocks and coral (from scene depth),
    //     broken up by the kit's hand-painted caustic tile so it reads as paint, not a CG ring,
    //   * a soft glow on the water just behind the front,
    //   * the shell itself in open water, brightest edge-on, so the wave can be seen coming.
    // Additive, after the opaque reef; fades with distance like the jellyfish do.
    Properties
    {
        _Tint        ("Tint", Color) = (0.42, 0.95, 0.92, 1)
        _Glow        ("Band glow", Range(0, 8)) = 2.2
        _Shell       ("Shell glow", Range(0, 4)) = 0.55
        _Wake        ("Wake glow", Range(0, 2)) = 0.18
        _Width       ("Band width (m)", Float) = 2.4
        _Radius      ("Radius (m), set by script", Float) = 0
        _Fade        ("Fade 0-1, set by script", Float) = 1
        _Origin      ("Origin (world), set by script", Vector) = (0, 0, 0, 0)
        _PaintTex    ("Painted breakup (caustic tile)", 2D) = "white" {}
        _PaintScale  ("Paint scale (per m)", Float) = 0.06
        _FarFadeStart("Far Fade Start (m)", Float) = 45
        _FarFadeEnd  ("Far Fade End (m)", Float) = 130
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "HDRenderPipeline"
            "RenderType"     = "HDUnlitShader"
            "Queue"          = "Transparent"
        }

        Pass
        {
            Name "ForwardOnly"
            Tags { "LightMode" = "ForwardOnly" }

            Blend One One, Zero One
            ZWrite Off
            ZTest Always
            Cull Front

            HLSLPROGRAM
            #pragma target 4.5
            #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/ShaderPass/ShaderPass.cs.hlsl"
            #define SHADERPASS SHADERPASS_FORWARD_UNLIT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariables.hlsl"
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/ShaderLibrary/ShaderVariablesFunctions.hlsl"

            TEXTURE2D(_PaintTex);
            SAMPLER(sampler_PaintTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
                float  _Glow;
                float  _Shell;
                float  _Wake;
                float  _Width;
                float  _Radius;
                float  _Fade;
                float4 _Origin;
                float4 _PaintTex_ST;
                float  _PaintScale;
                float  _FarFadeStart;
                float  _FarFadeEnd;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 positionRWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionRWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionRWS);
                return output;
            }

            float Far(float metres)
            {
                return 1.0 - smoothstep(_FarFadeStart, max(_FarFadeEnd, _FarFadeStart + 1e-3), metres);
            }

            float Paint(float3 positionAWS)
            {
                // two drifting samples of the painted caustic tile, top-down and from the side
                float2 uv = positionAWS.xz * _PaintScale;
                float a = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, uv).r;
                float b = SAMPLE_TEXTURE2D(_PaintTex, sampler_PaintTex, positionAWS.xy * _PaintScale * 1.7 + 0.31).r;
                return 0.55 + 1.1 * saturate(a * 0.7 + b * 0.5);
            }

            float4 Frag(Varyings input) : SV_Target
            {
                float2 sp = input.positionCS.xy;
                float3 rd = normalize(input.positionRWS);          // camera-relative: the camera is at 0
                float3 o  = GetCameraRelativePositionWS(_Origin.xyz);
                float  r  = max(_Radius, 1e-3);

                // what the camera sees at this pixel (nothing = far away)
                float deviceDepth = LoadCameraDepth(uint2(sp));
                float3 scene = ComputeWorldSpacePosition((sp + 0.5) * _ScreenSize.zw, deviceDepth, UNITY_MATRIX_I_VP);
                float sceneDist = deviceDepth > 0.0 ? length(scene) : 1e6;

                float3 col = 0;

                // the front sweeping over whatever it meets
                if (deviceDepth > 0.0)
                {
                    float d = length(scene - o);
                    float x = (d - r) / max(_Width, 1e-3);
                    float band = exp(-x * x);
                    float wake = d < r ? exp(-(r - d) / (_Width * 5.0)) : 0.0;
                    float paint = Paint(GetAbsolutePositionWS(scene));
                    col += _Tint.rgb * (_Glow * band * paint + _Wake * wake) * Far(sceneDist);
                }

                // the shell in open water: where the view ray crosses the sphere in front of the reef
                float3 oc = -o;
                float b = dot(oc, rd);
                float c = dot(oc, oc) - r * r;
                float h = b * b - c;
                if (h > 0.0)
                {
                    float sq = sqrt(h);
                    float ts[2] = { -b - sq, -b + sq };
                    [unroll] for (int i = 0; i < 2; i++)
                    {
                        float t = ts[i];
                        if (t <= 0.0 || t >= sceneDist) continue;
                        float3 n = normalize(rd * t - o);
                        float rim = 1.0 - abs(dot(n, rd));
                        col += _Tint.rgb * _Shell * rim * rim * rim * Far(t);
                    }
                }

                return float4(col * _Fade, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
