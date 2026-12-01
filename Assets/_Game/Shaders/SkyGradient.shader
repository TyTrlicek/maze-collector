// A calm night sky: vertical gradient, soft moon with halo, and a field of twinkling stars.
Shader "MazeCollector/SkyGradient"
{
    Properties
    {
        _Zenith ("Zenith", Color) = (0.03, 0.03, 0.12, 1)
        _Horizon ("Horizon", Color) = (0.20, 0.17, 0.36, 1)
        _Ground ("Ground", Color) = (0.08, 0.07, 0.16, 1)
        _MoonDir ("Moon Direction", Vector) = (0.4, 0.5, 0.7, 0)
        [HDR] _MoonColor ("Moon Colour", Color) = (1.6, 1.6, 1.9, 1)
        _StarIntensity ("Star Intensity", Float) = 1.2
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }
        Cull Off
        ZWrite Off

        Pass
        {
            Name "Sky"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Zenith;
                half4 _Horizon;
                half4 _Ground;
                float4 _MoonDir;
                half4 _MoonColor;
                half _StarIntensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.dir = input.positionOS.xyz;
                return output;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.dir);
                float h = d.y;

                half3 col = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(h), 0.5));
                col = lerp(col, _Ground.rgb, smoothstep(0.0, -0.25, h));

                // Stars: a hashed 3D grid on the sphere, each cell holds at most one star.
                float3 p = d * 140.0;
                float3 id = floor(p);
                float3 f = frac(p) - 0.5;
                float r = Hash31(id);
                float star = step(0.9965, r) * smoothstep(0.34, 0.0, length(f));
                float twinkle = 0.65 + 0.35 * sin(_Time.y * (1.5 + r * 6.0) + r * 40.0);
                col += star * twinkle * _StarIntensity * smoothstep(0.02, 0.45, h);

                // Moon disc plus a wide soft halo.
                float m = dot(d, normalize(_MoonDir.xyz));
                float disc = smoothstep(0.99905, 0.9993, m);
                float halo = pow(saturate(m), 220.0) * 0.55 + pow(saturate(m), 24.0) * 0.12;
                col += _MoonColor.rgb * (disc + halo);

                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
