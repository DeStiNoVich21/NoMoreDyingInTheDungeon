Shader "Game/Toon Selection"
{
    Properties
    {
        [HDR] _SelectColor("Selection Color", Color) = (0.5, 0.85, 1, 1)
        _SelectAmount("Selection Amount", Range(0, 1)) = 1
        _SelectWidth("Selection Width (over outline)", Float) = 9
        [ToggleUI] _SelectScreenSpace("Selection Constant On Screen", Float) = 1
        [NegativeBlend] _IsNegativeColor("Is Negative Color", Float) = 1
        [HideInInspector] _SrcBlend("Src Blend", Float) = 4
        [HideInInspector] _DstBlend("Dst Blend", Float) = 6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Selection"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend [_SrcBlend] [_DstBlend]
            Stencil
            {
                Ref 64
                ReadMask 64
                WriteMask 64
                Comp NotEqual
                Pass Replace
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SelectionVertex
            #pragma fragment SelectionFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SelectColor;
                half _SelectAmount;
                float _SelectWidth;
                half _SelectScreenSpace;
                half _IsNegativeColor;
                float _SrcBlend;
                float _DstBlend;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings SelectionVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float distanceScale = lerp(1.0, distance(GetCameraPositionWS(), positionWS), _SelectScreenSpace);
                positionWS += normalWS * (_SelectWidth * 0.001 * distanceScale);
                output.positionCS = TransformWorldToHClip(positionWS);
                return output;
            }

            half4 SelectionFragment(Varyings input) : SV_Target
            {
                half amount = saturate(_SelectAmount);
                if (amount <= 0.001h) discard;
                half3 color = _IsNegativeColor > 0.5h ? half3(amount, amount, amount) : _SelectColor.rgb;
                return half4(color, amount * _SelectColor.a);
            }
            ENDHLSL
        }
    }
}
