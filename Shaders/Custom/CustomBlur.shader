Shader "Hidden/Universal Render Pipeline/CustomBlur"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
    }

    HLSLINCLUDE
        #pragma target 3.0
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_MainTex);
        SAMPLER(sampler_LinearClamp);
        float4 _MainTex_TexelSize;

        float4 _CustomBlurParams;
        float4 _CustomBlurParams2;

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

        half4 Fetch(float2 uv)
        {
            return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_LinearClamp, uv, 0);
        }

        half4 Gaussian(float2 uv, float2 dir)
        {
            half4 c = Fetch(uv) * 0.2270270270;
            float2 o1 = dir * 1.3846153846;
            float2 o2 = dir * 3.2307692308;
            c += (Fetch(uv + o1) + Fetch(uv - o1)) * 0.3162162162;
            c += (Fetch(uv + o2) + Fetch(uv - o2)) * 0.0702702703;
            return c;
        }

        half4 FragH(Varyings input) : SV_Target
        {
            return Gaussian(input.uv, float2(_MainTex_TexelSize.x, 0.0));
        }

        half4 FragV(Varyings input) : SV_Target
        {
            return Gaussian(input.uv, float2(0.0, _MainTex_TexelSize.y));
        }

        half4 FragHeatHaze(Varyings input) : SV_Target
        {
            float2 uv = input.uv;
            float t = _Time.y * _CustomBlurParams.z;
            float2 wobble = float2(sin(uv.y * _CustomBlurParams.y + t), cos(uv.x * _CustomBlurParams.x + t));
            float amount = saturate((uv.y - _CustomBlurParams2.x) * _CustomBlurParams2.y);
            uv += wobble * (_CustomBlurParams.w * 0.001 * amount);
            return Fetch(uv);
        }

        half4 FragRadial(Varyings input) : SV_Target
        {
            float2 uv = input.uv;
            float2 dir = (_CustomBlurParams.xy - uv) * _CustomBlurParams.w;
            int count = (int)clamp(_CustomBlurParams2.z, 2.0, 16.0);
            half4 sum = 0;
            half weightSum = 0;
            for (int i = 0; i < 16; i++)
            {
                if (i >= count)
                    break;
                float t = i * _CustomBlurParams2.w;
                half w = lerp(_CustomBlurParams2.x, _CustomBlurParams2.y, t);
                sum += Fetch(uv + dir * t) * w;
                weightSum += w;
            }
            return sum / max(weightSum, 1e-4);
        }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "BlurH"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragH
            ENDHLSL
        }

        Pass
        {
            Name "BlurV"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragV
            ENDHLSL
        }

        Pass
        {
            Name "HeatHaze"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragHeatHaze
            ENDHLSL
        }

        Pass
        {
            Name "RadialBlur"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragRadial
            ENDHLSL
        }
    }
}
