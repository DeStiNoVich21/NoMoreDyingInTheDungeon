// Made with Amplify Shader Editor v1.9.7.1
// Available at the Unity Asset Store - http://u3d.as/y3X 
Shader "/_Vefects_/SH_Vefects_Extra_Particles"
{
	Properties
	{
		_EmissiveIntensity("Emissive Intensity", Float) = 1
		_TextureLerp("Texture Lerp", Float) = 0
		_ErosionSmoothness("Erosion Smoothness", Float) = 1
		_ParticleTexture("Particle Texture", 2D) = "white" {}
		[Space(33)][Header(AR)][Space(13)]_Cull("Cull", Float) = 2
		_Src("Src", Float) = 5
		_Dst("Dst", Float) = 10
		_ZWrite("ZWrite", Float) = 0
		_ZTest("ZTest", Float) = 2
		[HideInInspector] _texcoord2( "", 2D ) = "white" {}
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


            TEXTURE2D(_ParticleTexture);
            SAMPLER(sampler_ParticleTexture);

            CBUFFER_START(UnityPerMaterial)
                float4 _ParticleTexture_ST;
                float _EmissiveIntensity, _TextureLerp, _ErosionSmoothness;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float4 color : COLOR;
                float4 uv : TEXCOORD0;
                float4 custom : TEXCOORD1;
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
                output.uvAndErosion = float3(input.uv.xy, input.custom.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uvAndErosion.xy * _ParticleTexture_ST.xy + _ParticleTexture_ST.zw;
                float3 mask = SAMPLE_TEXTURE2D(_ParticleTexture, sampler_ParticleTexture, uv).rgb;
                float erosion = input.uvAndErosion.z;
                float3 opacity = smoothstep(erosion, erosion + max(_ErosionSmoothness, 0.0001), mask);
                float3 emission = input.color.rgb * lerp(1.0, opacity, _TextureLerp) * _EmissiveIntensity;
                return half4(emission, saturate(opacity.r * input.color.a));
            }

            ENDHLSL
        }
    }
}
