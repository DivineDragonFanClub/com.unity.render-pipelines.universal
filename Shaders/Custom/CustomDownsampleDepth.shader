Shader "Hidden/Universal Render Pipeline/CustomDownsampleDepth"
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
            Name "DownsampleDepth"
            ZTest Always
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fragment _ __MINMAX_DOWNSAMPLE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D_FLOAT(_CameraDepthAttachment);
            SAMPLER(sampler_PointClamp);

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
                output.positionCS = float4(input.positionOS.xyz, 1.0);
                output.positionCS.y *= _ScaleBiasRt.x;
                output.uv = input.uv;
                return output;
            }

            float Frag(Varyings input) : SV_Depth
            {
                uint w, h;
                _CameraDepthAttachment.GetDimensions(w, h);
                float2 texel = 1.0 / float2(w, h);

                float4 d;
                d.x = SAMPLE_TEXTURE2D_LOD(_CameraDepthAttachment, sampler_PointClamp, input.uv + texel * float2(-0.5, -0.5), 0).r;
                d.y = SAMPLE_TEXTURE2D_LOD(_CameraDepthAttachment, sampler_PointClamp, input.uv + texel * float2( 0.5, -0.5), 0).r;
                d.z = SAMPLE_TEXTURE2D_LOD(_CameraDepthAttachment, sampler_PointClamp, input.uv + texel * float2(-0.5,  0.5), 0).r;
                d.w = SAMPLE_TEXTURE2D_LOD(_CameraDepthAttachment, sampler_PointClamp, input.uv + texel * float2( 0.5,  0.5), 0).r;

            #if defined(__MINMAX_DOWNSAMPLE)
                float nearest = max(max(d.x, d.y), max(d.z, d.w));
                float farthest = min(min(d.x, d.y), min(d.z, d.w));
            #if !UNITY_REVERSED_Z
                float tmp = nearest;
                nearest = farthest;
                farthest = tmp;
            #endif
                uint2 p = (uint2)input.positionCS.xy;
                return ((p.x + p.y) & 1) == 0 ? nearest : farthest;
            #else
                return dot(d, 0.25);
            #endif
            }
            ENDHLSL
        }
    }
}
