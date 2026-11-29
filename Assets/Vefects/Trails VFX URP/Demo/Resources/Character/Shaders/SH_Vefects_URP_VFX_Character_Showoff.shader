// Made with Amplify Shader Editor v1.9.7.1
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "Vefects/SH_Vefects_URP_VFX_Character_Showoff"
{
	Properties
	{
		_BaseColor("Base Color", Color) = (1,1,1,0)
		_EdgesColor("Edges Color", Color) = (1,1,1,0)
		_EmissionIntensity("Emission Intensity", Float) = 1
		_Smoothness("Smoothness", Float) = 0
		_Specular("Specular", Float) = 0
		_EdgesPower("Edges Power", Float) = 1
		_EdgesMultiply("Edges Multiply", Float) = 1
		_EdgesBias("Edges Bias", Float) = 0
		_BaseColorEdgesLerp("Base Color Edges Lerp", Float) = 0
		_WorldNoiseTiling("World Noise Tiling", Vector) = (1,1,0,0)
		_WorldNoiseSpeed("World Noise Speed", Vector) = (0,0,0,0)
		_NoiseEdgesTexture("Noise Edges Texture", 2D) = "white" {}
		_NoiseDepth("Noise Depth", Float) = 0
		[HideInInspector] __dirty( "", Int ) = 1
	}

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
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


            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #define _SPECULAR_SETUP 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_NoiseEdgesTexture);
            SAMPLER(sampler_NoiseEdgesTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EdgesColor;
                float4 _WorldNoiseTiling, _WorldNoiseSpeed;
                float _EdgesPower, _EdgesMultiply, _EdgesBias, _NoiseDepth;
                float _BaseColorEdgesLerp, _EmissionIntensity, _Smoothness, _Specular;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 localOffsetWS : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS);
                VertexNormalInputs basis = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = basis.normalWS;
                output.tangentWS = basis.tangentWS;
                output.localOffsetWS = position.positionWS - TransformObjectToWorld(float3(0, 0, 0));
                output.uv = input.uv;
                return output;
            }

            half4 Shade(Varyings input, half3 normalWS, half3 albedo, half smoothness,
                        half specular, half3 emission)
            {
                InputData lightingInput = (InputData)0;
                lightingInput.positionWS = input.positionWS;
                lightingInput.positionCS = input.positionCS;
                lightingInput.normalWS = NormalizeNormalPerPixel(normalWS);
                lightingInput.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    lightingInput.shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
                #else
                    lightingInput.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                lightingInput.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                lightingInput.bakedGI = SampleSH(lightingInput.normalWS);
                lightingInput.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surface = (SurfaceData)0;
                surface.albedo = albedo;
                surface.specular = specular.xxx;
                surface.smoothness = smoothness;
                surface.emission = emission;
                surface.occlusion = 1;
                surface.alpha = 1;
                return UniversalFragmentPBR(lightingInput, surface);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float averageEdge = pow(max(0.0001, 1.0 - saturate(dot(normalize(input.normalWS), viewDirection))), _EdgesPower);
                float edge = saturate(saturate(averageEdge * _EdgesMultiply) + _EdgesBias);
                float2 uv = (input.localOffsetWS.xy + edge * _NoiseDepth) * _WorldNoiseTiling.xy
                    + _Time.y * _WorldNoiseSpeed.xy;
                float noisyEdge = edge * SAMPLE_TEXTURE2D(_NoiseEdgesTexture, sampler_NoiseEdgesTexture, uv).r;

                half3 albedo = lerp(_BaseColor.rgb, _EdgesColor.rgb, noisyEdge * _BaseColorEdgesLerp);
                half3 emission = _EdgesColor.rgb * noisyEdge * _EmissionIntensity;
                return Shade(input, input.normalWS, albedo, _Smoothness, _Specular, emission);
            }

            ENDHLSL
        }
    }
}
