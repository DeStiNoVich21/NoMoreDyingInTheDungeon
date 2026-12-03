Shader "Game/Spell Rock"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.55, 0.52, 0.48, 1)
        _DarkColor ("Crevice Color", Color) = (0.22, 0.2, 0.18, 1)
        _MossColor ("Speckle Color", Color) = (0.7, 0.66, 0.6, 1)
        _NoiseScale ("Shape Scale", Float) = 1.6
        _Displace ("Lumpiness", Range(0, 0.6)) = 0.28
        _DetailScale ("Detail Scale", Float) = 9
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.5
        _Seed ("Seed", Float) = 0
        _Ambient ("Ambient", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SpellNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _DarkColor;
            half4 _MossColor;
            float _NoiseScale;
            float _Displace;
            float _DetailScale;
            float _DetailStrength;
            float _Seed;
            float _Ambient;
        CBUFFER_END

        float RockShape(float3 positionOS)
        {
            float3 p = positionOS * _NoiseScale + _Seed * 13.7;
            float n = SpellFbm(p, 3);
            float2 v = SpellVoronoi(p * 0.9, 0.0);
            return (n - 0.5) * 1.6 + (v.x - 0.5) * 0.8;
        }

        float3 DisplaceRock(float3 positionOS, float3 normalOS)
        {
            return positionOS + normalOS * RockShape(positionOS) * _Displace;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 displaced = DisplaceRock(input.positionOS.xyz, input.normalOS);
                VertexPositionInputs positions = GetVertexPositionInputs(displaced);
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.fog = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));

                float3 p = input.positionOS * _DetailScale + _Seed * 7.3;
                float detail = SpellFbm(p, 4);
                float crevice = saturate(SpellVoronoi(p * 0.5, 0.0).x * 1.4);
                float speckle = step(0.82, SpellValueNoise(p * 3.1));

                half3 albedo = lerp(_DarkColor.rgb, _BaseColor.rgb, saturate(lerp(1.0, detail * 1.6, _DetailStrength)));
                albedo = lerp(albedo, _DarkColor.rgb, (1.0 - crevice) * _DetailStrength * 0.8);
                albedo = lerp(albedo, _MossColor.rgb, speckle * 0.35);

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light light = GetMainLight(shadowCoord);
                half ndl = saturate(dot(normalWS, light.direction));
                half3 lit = albedo * light.color * ndl * light.shadowAttenuation * light.distanceAttenuation;
                half3 ambient = albedo * SampleSH(normalWS) * _Ambient;

                half3 color = lit + ambient;
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(DisplaceRock(input.positionOS.xyz, input.normalOS));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirection = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirection = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                return TransformObjectToHClip(DisplaceRock(input.positionOS.xyz, input.normalOS));
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
