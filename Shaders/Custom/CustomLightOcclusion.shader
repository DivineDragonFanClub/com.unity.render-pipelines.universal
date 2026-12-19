Shader "Hidden/Universal Render Pipeline/CustomLightOcclusion"
{
    Properties
    {
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "LightOcclusion"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_FLOAT(_CameraDepthTexture);
            SAMPLER(sampler_PointClamp);

            float4x4 _MatrixVP;
            float4 _LightAxisX;
            float4 _LightAxisY;
            float4 _LightAxisZ;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float Tap(float3 posWS)
            {
                float4 clip = mul(_MatrixVP, float4(posWS, 1.0));
                float rcpW = 1.0 / clip.w;
                float2 ndc = float2(clip.x, clip.y * _ProjectionParams.x) * rcpW;
                float z = clip.z * rcpW;
                float inside = (abs(ndc.x) < 1.0 && abs(ndc.y) < 1.0 && abs(z) < 1.0) ? 1.0 : 0.0;
                float sceneDepth = SAMPLE_TEXTURE2D_LOD(_CameraDepthTexture, sampler_PointClamp, ndc * 0.5 + 0.5, 0).r;
                return inside * (sceneDepth < z ? 1.0 : 0.0);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                const float ringRadius = 17.4524059;
                float3 center = _LightAxisZ.xyz * 1000.0;
                float3 ax = _LightAxisX.xyz * ringRadius;
                float3 ay = _LightAxisY.xyz * ringRadius;
                float3 dp = (ax + ay) * 0.707;
                float3 dm = (ax - ay) * 0.707;

                float sum = Tap(center) * 2.0;
                sum += Tap(center + ax);
                sum += Tap(center - ax);
                sum += Tap(center + ay);
                sum += Tap(center - ay);
                sum += Tap(center + dp);
                sum += Tap(center - dp);
                sum += Tap(center + dm);
                sum += Tap(center - dm);

                float v = sum * 0.1;
                return half4(v, v, v, v);
            }
            ENDHLSL
        }
    }
}
