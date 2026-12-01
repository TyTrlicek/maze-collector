// A glowing hexagonal energy bubble: honeycomb lines on a sphere, a rim glow, a slow scanning band,
// and a ripple that blooms toward whatever touches it. Drawn from the inside by the player's camera.
Shader "MazeCollector/ForceField"
{
    Properties
    {
        [HDR] _Tint ("Tint", Color) = (1.0, 0.82, 0.42, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _HexScale ("Hex Scale", Float) = 5
        _Hit ("Hit", Range(0, 1)) = 0
        _HitDir ("Hit Direction (world)", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+10"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Field"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Strength;
                half _HexScale;
                half _Hit;
                float4 _HitDir;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float fogFactor : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.positionOS = input.positionOS.xyz;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // 1 on the lines of a honeycomb, 0 inside the cells.
            float HexLine(float2 p)
            {
                p += 100.0;
                const float2 r = float2(1.0, 1.7320508);
                const float2 h = r * 0.5;
                float2 a = fmod(p, r) - h;
                float2 b = fmod(p + h, r) - h;
                float2 gv = dot(a, a) < dot(b, b) ? a : b;
                float2 q = abs(gv);
                float c = max(dot(q, float2(0.5, 0.8660254)), q.x);
                return 1.0 - smoothstep(0.0, 0.035, 0.5 - c);
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 d = normalize(input.positionOS);

                // Triplanar honeycomb so it wraps the sphere without a pole.
                float3 w = pow(abs(d), 4.0);
                w /= (w.x + w.y + w.z);
                float s = _HexScale;
                float lines = w.x * HexLine(d.yz * s) + w.y * HexLine(d.xz * s) + w.z * HexLine(d.xy * s);

                // A soft band that drifts upward.
                float sweep = pow(saturate(1.0 - abs(frac(d.y * 0.5 + _Time.y * 0.30) - 0.5) * 7.0), 2.0);

                float3 nWS = normalize(TransformObjectToWorldDir(d));
                float3 posWS = TransformObjectToWorld(input.positionOS);
                float3 v = normalize(GetCameraPositionWS() - posWS);
                float rim = pow(1.0 - abs(dot(v, nWS)), 2.5);

                float ripple = pow(saturate(dot(nWS, normalize(_HitDir.xyz))), 9.0) * _Hit;

                float a = (0.02 + lines * (0.16 + rim * 0.9) + sweep * (0.05 + lines * 0.25) + rim * 0.22 + ripple * (0.45 + lines * 0.8)) * _Strength;
                half3 col = _Tint.rgb * a;
                col = MixFogColor(col, half3(0, 0, 0), input.fogFactor);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
