Shader "Game/VFX/Ghost Replay Rim"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.18, 0.74, 1, 1)
        _Visibility ("Visibility", Range(0, 1)) = 0.65
        _UseRim ("Use Rim", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha One
        ZWrite Off
        Cull Back

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _Visibility;
                half _UseRim;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half alpha : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.alpha = input.color.a;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half opacity = input.alpha;
                if (_UseRim > 0.5)
                {
                    float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                    half rim = pow(saturate(1.0 - abs(dot(normalize(input.normalWS), view))), 2.4);
                    opacity = lerp(0.035, 1.0, rim);
                }

                return half4(_Tint.rgb * 1.6, opacity * _Visibility);
            }
            ENDHLSL
        }
    }
}
