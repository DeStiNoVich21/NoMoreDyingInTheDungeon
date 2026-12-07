Shader "Game/VFX/Enemy Attack Flare"
{
    Properties
    {
        [PerRendererData] _MainTex ("Flare Mask", 2D) = "black" {}
        [HDR] _Tint ("Tint", Color) = (2.8, 0.035, 0.02, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "DisableBatching" = "True"
            "CanUseSpriteAtlas" = "False"
        }

        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off
            ColorMask RGB

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _Tint;
            CBUFFER_END

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 centerVS = TransformWorldToView(TransformObjectToWorld(float3(0, 0, 0)));
                // Offset toward the camera so the muzzle or eyelid does not cover the center of the flare.
                centerVS.z += min(0.18, max(0.0, -centerVS.z - _ProjectionParams.y));
                float2 scale = float2(length(TransformObjectToWorldDir(float3(1, 0, 0), false)),
                                      length(TransformObjectToWorldDir(float3(0, 1, 0), false)));
                centerVS.xy += input.positionOS.xy * scale;
                output.positionCS = mul(UNITY_MATRIX_P, float4(centerVS, 1));
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 mask = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half star = mask.r * mask.a;
                half halo = saturate(1 - length(input.uv - 0.5) * 2);
                return half4(_Tint.rgb * (star + halo * halo * 0.25), 0);
            }
            ENDHLSL
        }
    }
}
