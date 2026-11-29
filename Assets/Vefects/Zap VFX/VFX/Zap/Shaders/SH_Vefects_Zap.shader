// Made with Amplify Shader Editor v1.9.7.1
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "/_Vefects_/SH_Vefects_Zap"
{
	Properties
	{
		[Space(33)][Header(Zap)][Space(13)]_ZapTexture("Zap Texture", 2D) = "white" {}
		_EmissiveIntensity("Emissive Intensity", Float) = 1
		_ErosionSmoothness("Erosion Smoothness", Float) = 0.01
		_TextureMultiply("Texture Multiply", Float) = 0
		[Space(33)][Header(LUT)][Space(13)]_LUT("LUT", 2D) = "white" {}
		_LUTAmplitude("LUT Amplitude", Float) = 1
		_LUTOffset("LUT Offset", Float) = 0
		_LUTErosion("LUT Erosion", Float) = 0
		_LUTErosionOffset("LUT Erosion Offset", Float) = 0
		_LUTErosionSmoothness("LUT Erosion Smoothness", Float) = 0.3
		[Space(33)][Header(AR)][Space(13)]_Cull("Cull", Float) = 2
		_Src("Src", Float) = 5
		_Dst("Dst", Float) = 10
		_ZWrite("ZWrite", Float) = 0
		_ZTest("ZTest", Float) = 2
		[HideInInspector] _texcoord( "", 2D ) = "white" {}
		[HideInInspector] __dirty( "", Int ) = 1
	}

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }
        Cull [_Cull]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Blend [_Src] [_Dst]

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForwardOnly" }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"


            TEXTURE2D(_ZapTexture);
            SAMPLER(sampler_ZapTexture);
            TEXTURE2D(_LUT);
            SAMPLER(sampler_LUT);

            CBUFFER_START(UnityPerMaterial)
                float4 _ZapTexture_ST;
                float _EmissiveIntensity, _ErosionSmoothness, _TextureMultiply;
                float _LUTAmplitude, _LUTOffset, _LUTErosion;
                float _LUTErosionOffset, _LUTErosionSmoothness;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 color : COLOR;
                float3 uvAndErosion : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                output.uvAndErosion = float3(input.uv.xy, input.uv.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndErosion.xy * _ZapTexture_ST.xy + _ZapTexture_ST.zw;
                float mask = SAMPLE_TEXTURE2D(_ZapTexture, sampler_ZapTexture, uv).g;
                float erosion = input.uvAndErosion.z;
                float opacity = smoothstep(erosion, erosion + max(_ErosionSmoothness, 0.0001), mask);
                float lutStart = erosion + _LUTErosionOffset;
                float lutErosion = smoothstep(lutStart, lutStart + max(_LUTErosionSmoothness, 0.0001), mask);
                float lutPosition = lerp(lutErosion, opacity, _LUTErosion) * _LUTAmplitude + _LUTOffset;
                float3 tint = SAMPLE_TEXTURE2D(_LUT, sampler_LUT, lutPosition.xx).rgb * input.color.rgb;
                float3 emission = tint * lerp(1.0, opacity, _TextureMultiply) * _EmissiveIntensity;
                return half4(emission, saturate(opacity * input.color.a));
            }

            ENDHLSL
        }
    }
}
