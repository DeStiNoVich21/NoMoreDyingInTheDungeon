Shader "Game/Projected Decal"
{
    Properties
    {
        _MainTex("Texture", 2D) = "white" {}
        _Color("Color", Color) = (1, 1, 1, 1)
        _AngleFade("Angle Fade (start, end)", Vector) = (0.35, 0.6, 0, 0)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-60" "IgnoreProjector" = "True" "DisableBatching" = "True" }

        Pass
        {
            Name "ProjectedDecal"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DecalVertex
            #pragma fragment DecalFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                float4 _AngleFade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings DecalVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 DecalFragment(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (raw <= 0.000001) discard;
            #else
                if (raw >= 0.999999) discard;
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 positionWS = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float3 positionOS = TransformWorldToObject(positionWS);
                float3 inside = 0.5 - abs(positionOS);
                if (min(inside.x, min(inside.y, inside.z)) < 0.0) discard;

                float3 surfaceNormal = normalize(cross(ddy(positionWS), ddx(positionWS)));
                float3 decalUp = normalize(TransformObjectToWorldDir(float3(0, 1, 0)));
                float facing = abs(dot(surfaceNormal, decalUp));
                float angleFade = smoothstep(_AngleFade.x, _AngleFade.y, facing);
                float depthFade = saturate(inside.y * 6.0);

                half4 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, positionOS.xz + 0.5) * _Color;
                color.a *= angleFade * depthFade;
                if (color.a <= 0.002h) discard;
                return color;
            }
            ENDHLSL
        }
    }
}
