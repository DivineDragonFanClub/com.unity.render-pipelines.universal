Shader "Hidden/Universal Render Pipeline/CustomHalfResoComposite"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        float4 _MainTex_TexelSize;
        float4 _MainTex_ST;

        TEXTURE2D(_EdgeTexture);
        SAMPLER(sampler_LinearClamp);
        TEXTURE2D_FLOAT(__HighDepthTexture);
        TEXTURE2D_FLOAT(__LowDepthTexture);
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
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv * _MainTex_ST.xy + _MainTex_ST.zw;
            return output;
        }

        Varyings VertClip(Attributes input)
        {
            Varyings output;
            output.positionCS = float4(input.positionOS.xy, 0.0, 1.0);
            float2 uv = input.positionOS.xy * 0.5 + 0.5;
        #if UNITY_UV_STARTS_AT_TOP
            uv.y = 1.0 - uv.y;
        #endif
            output.uv = uv;
            return output;
        }

        float LowDepth(float2 uv)
        {
            return LinearEyeDepth(SAMPLE_TEXTURE2D_LOD(__LowDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams);
        }

        float HighDepth(float2 uv)
        {
            return LinearEyeDepth(SAMPLE_TEXTURE2D_LOD(__HighDepthTexture, sampler_PointClamp, uv, 0).r, _ZBufferParams);
        }

        half4 Upsample(float2 uv)
        {
        #if defined(__BILATERAL_4X) || defined(__BILATERAL_2X)
            float2 texel = _MainTex_TexelSize.xy;
            float2 base = (floor(uv * _MainTex_TexelSize.zw - 0.5) + 0.5) * texel;
            float2 f = frac(uv * _MainTex_TexelSize.zw - 0.5);
            float highD = HighDepth(uv);

            #if defined(__BILATERAL_4X)
                const int count = 4;
            #else
                const int count = 2;
            #endif
            float2 offsets[4];
            offsets[0] = float2(0, 0);
            offsets[1] = float2(1, 1);
            offsets[2] = float2(1, 0);
            offsets[3] = float2(0, 1);

            half4 sum = 0;
            float wSum = 0;
            for (int i = 0; i < count; i++)
            {
                float2 o = offsets[i];
                float2 suv = base + o * texel;
                float2 bw2 = lerp(1.0 - f, f, o);
                float w = bw2.x * bw2.y * 0.99 + 0.01;
                w *= 1.0 / (abs(LowDepth(suv) - highD) + 0.0001);
                sum += SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_PointClamp, suv, 0) * w;
                wSum += w;
            }
            return sum / wSum;
        #else
            return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
        #endif
        }

        half4 FragComposite(Varyings input) : SV_Target
        {
        #if defined(__MIX_HALF_AND_FULL)
            if (SAMPLE_TEXTURE2D_LOD(_EdgeTexture, sampler_LinearClamp, input.uv, 0).r > 0.5)
                discard;
        #endif
            return Upsample(input.uv);
        }

        half4 FragEdge(Varyings input) : SV_Target
        {
            float low = LowDepth(input.uv);
            uint w, h;
            __HighDepthTexture.GetDimensions(w, h);
            float2 hTexel = 1.0 / float2(w, h);
            float edge = 0.0;
            for (int i = 0; i < 4; i++)
            {
                float2 o = float2((i & 1) ? 0.5 : -0.5, (i & 2) ? 0.5 : -0.5);
                float high = HighDepth(input.uv + o * hTexel);
                edge = max(edge, abs(high - low) > 0.05 * low ? 1.0 : 0.0);
            }
            return half4(edge, edge, edge, edge);
        }

        half4 FragStencil(Varyings input) : SV_Target
        {
            if (SAMPLE_TEXTURE2D_LOD(_EdgeTexture, sampler_LinearClamp, input.uv, 0).r <= 0.5)
                discard;
            return 0;
        }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100

        Pass
        {
            Name "Composite"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend One SrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            #pragma multi_compile_fragment _ __BILATERAL_4X __BILATERAL_2X
            #pragma multi_compile_fragment _ __MIX_HALF_AND_FULL
            ENDHLSL
        }

        Pass
        {
            Name "Edge"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragEdge
            ENDHLSL
        }

        Pass
        {
            Name "EdgeStencil"
            ZTest Always
            ZWrite Off
            Cull Off
            ColorMask 0
            Stencil
            {
                Ref 128
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex VertClip
            #pragma fragment FragStencil
            ENDHLSL
        }
    }
}
