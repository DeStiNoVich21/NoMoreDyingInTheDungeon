// Made with Amplify Shader Editor v1.9.7.1
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "/_Vefects_/SH_Vefects_Grid_01"
{
	Properties
	{
		_Masks("Masks", 2D) = "white" {}
		_Texture("Texture", 2D) = "white" {}
		_TileOverall("Tile Overall", Float) = 200
		_TileX("Tile X", Float) = 1
		_TileY("Tile Y", Float) = 1
		_ParallaxScale("Parallax Scale", Float) = 1
		_TextureTileOverall("Texture Tile Overall", Float) = 1
		_Normal("Normal", 2D) = "bump" {}
		_NormalIntensity("Normal Intensity", Float) = 1
		_RoughnessMin("Roughness Min", Float) = 0
		_RoughnessMax("Roughness Max", Float) = 1
		_Specular("Specular", Float) = 0.01
		_ColorOverall("Color Overall", Color) = (1,1,1,0)
		_Color01("Color 01", Color) = (1,1,1,0)
		_Color02("Color 02", Color) = (1,1,1,0)
		_MasksTileOverall("Masks Tile Overall", Float) = 1
		_RandomTileColorsMax("Random Tile Colors Max", Float) = 1
		[HideInInspector] _texcoord( "", 2D ) = "white" {}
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

            TEXTURE2D(_Normal);
            SAMPLER(sampler_Normal);
            TEXTURE2D(_Texture);
            SAMPLER(sampler_Texture);
            TEXTURE2D(_Masks);
            SAMPLER(sampler_Masks);

            CBUFFER_START(UnityPerMaterial)
                float _TileOverall, _TileX, _TileY, _NormalIntensity;
                float _TextureTileOverall, _MasksTileOverall, _RandomTileColorsMax;
                float _RoughnessMin, _RoughnessMax, _Specular;
                float4 _Color01, _Color02, _ColorOverall;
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
                float3 bitangentWS : TEXCOORD4;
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
                output.bitangentWS = basis.bitangentWS;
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
                float2 uv = input.uv * _TileOverall * float2(_TileX, _TileY);
                half3 normalSample = UnpackNormal(SAMPLE_TEXTURE2D(_Normal, sampler_Normal, uv));
                half3 normalTS = lerp(half3(0, 0, 1), normalSample, _NormalIntensity);
                half3 normalWS = TransformTangentToWorld(normalTS,
                    half3x3(input.tangentWS, input.bitangentWS, input.normalWS));

                half2 textureSample = SAMPLE_TEXTURE2D(_Texture, sampler_Texture, uv * _TextureTileOverall).rg;
                half3 masks = SAMPLE_TEXTURE2D(_Masks, sampler_Masks, uv * _MasksTileOverall).rgb;
                half tintFactor = saturate(masks.r) * saturate(masks.b) * _RandomTileColorsMax;
                half3 tint = lerp(_Color01.rgb, _Color02.rgb, tintFactor) * _ColorOverall.rgb;
                half smoothness = lerp(_RoughnessMin, _RoughnessMax, textureSample.g);
                return Shade(input, normalWS, textureSample.r * tint, smoothness, _Specular, 0);
            }

            ENDHLSL
        }
    }
}
