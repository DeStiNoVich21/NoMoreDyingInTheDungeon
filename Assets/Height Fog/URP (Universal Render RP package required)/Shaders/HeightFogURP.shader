Shader "SKGames/Height Fog (URP 7.4.X)"
{
    Properties
    {
		[Header(Fog properties)]
		[PerRendererData][Enum(World,1,Local,0)] _FogRelativeWorldOrLocal("Fog Simulation Space", Int) = 1
		[PerRendererData] _FogColor("Fog Color", Color) = (1,1,1,1)
		[PerRendererData][HDR] _FogEmissionColor("Fog Emission Color", Color) = (1,1,1,1)
		[PerRendererData] _FogMin("Height Fog Min", Float) = -20
		[PerRendererData] _FogMax("Height Fog Max", Float) = 0
        [PerRendererData] _EmissionPower("Emission Power", Range(0, 1)) = 1
		[PerRendererData][PowerSlider(3.0)] _FogEmissionPower("Fog Emission Power", Range(0, 100)) = 20
		[PerRendererData][PowerSlider(3.0)] _FogEmissionFalloff("Fog Emission Falloff", Range(0.01, 20)) = 0.5
		[PerRendererData][PowerSlider(3.0)] _FogFalloff("Fog Falloff", Range(0.01, 20)) = 1
		[Header(STANDARD fog properties overrides)]
		[PerRendererData] _STANDARD_FOG("Combine with STANDARD fog", Float) = 0
		[PerRendererData] _OVERRIDE_FOG_COLOR("Override STANDARD fog color (forward only)", Float) = 0
		[Header(Fog animation properties)]
		[PerRendererData] _ANIMATION("Use fog animation", Float) = 0
		[PerRendererData] _FogWaveSpeedX("Fog Wave Speed X", Range(-50, 50)) = 2
		[PerRendererData] _FogWaveSpeedZ("Fog Wave Speed Z", Range(-50, 50)) = 2
		[PerRendererData] _FogWaveAmplitudeX("Fog Wave Amplitude X", Range(0, 1)) = 0.3
		[PerRendererData] _FogWaveAmplitudeZ("Fog Wave Amplitude Z", Range(0, 1)) = 0.3
		[PerRendererData] _FogWaveFreqX("Fog Frequency X", Range(0, 20)) = 0.5
		[PerRendererData] _FogWaveFreqZ("Fog Frequency Z", Range(0, 20)) = 0.5

        // Specular vs Metallic workflow
        [HideInInspector] _WorkflowMode("WorkflowMode", Float) = 1.0

        _Color("Color", Color) = (0.5,0.5,0.5,1)
        _MainTex("Albedo", 2D) = "white" {}

        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.5

        _Glossiness("Smoothness", Range(0.0, 1.0)) = 0.5
        _GlossMapScale("Smoothness Scale", Range(0.0, 1.0)) = 1.0
        _SmoothnessTextureChannel("Smoothness texture channel", Float) = 0

        _Metallic("Metallic", Range(0.0, 1.0)) = 0.0
        _MetallicGlossMap("Metallic", 2D) = "white" {}

        _SpecColor("Specular", Color) = (0.2, 0.2, 0.2)
        _SpecGlossMap("Specular", 2D) = "white" {}

        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _GlossyReflections("Glossy Reflections", Float) = 1.0

        _BumpScale("Scale", Float) = 1.0
        _BumpMap("Normal Map", 2D) = "bump" {}

        _OcclusionStrength("Strength", Range(0.0, 1.0)) = 1.0
        _OcclusionMap("Occlusion", 2D) = "white" {}

        _EmissionColor("Color", Color) = (0,0,0)
        _EmissionMap("Emission", 2D) = "white" {}

        _ReceiveShadows("Receive Shadows", Float) = 1.0

        // Blending state
        [HideInInspector] _Surface("__surface", Float) = 0.0
        [HideInInspector] _Blend("__blend", Float) = 0.0
        [HideInInspector] _AlphaClip("__clip", Float) = 0.0
        [HideInInspector] _SrcBlend("__src", Float) = 1.0
        [HideInInspector] _DstBlend("__dst", Float) = 0.0
        [HideInInspector] _ZWrite("__zw", Float) = 1.0
        [HideInInspector] _Cull("__cull", Float) = 2.0
    }

    SubShader
    {
        Tags{"RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True"}
        LOD 300

        // ------------------------------------------------------------------
        // Forward pass. Shades GI, emission, fog and all lights in a single pass.
        // Compared to Builtin pipeline forward renderer, URP forward renderer will
        // render a scene with multiple lights with less drawcalls and less overdraw.
        Pass
        {
            Name "StandardLit"
            Tags{"LightMode" = "UniversalForwardOnly"}

            Blend[_SrcBlend][_DstBlend]
            ZWrite[_ZWrite]
            Cull[_Cull]

            HLSLPROGRAM
            // Required to compile gles 2.0 with standard SRP library
            // All shaders must be compiled with HLSLcc and currently only gles is not using HLSLcc by default
            #pragma prefer_hlslcc gles
            #pragma exclude_renderers d3d11_9x
            #pragma target 3.5

            // -------------------------------------
            // Material Keywords
            // unused shader_feature variants are stripped from build automatically
            #pragma shader_feature _NORMALMAP
            #pragma shader_feature _ALPHATEST_ON
            #pragma shader_feature _ALPHAPREMULTIPLY_ON
            #pragma shader_feature _EMISSION
            #pragma shader_feature _METALLICSPECGLOSSMAP
            #pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
            #pragma shader_feature _OCCLUSIONMAP

            #pragma shader_feature _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature _ENVIRONMENTREFLECTIONS_OFF
            #pragma shader_feature _SPECULAR_SETUP
            #pragma shader_feature _RECEIVE_SHADOWS_OFF

            // -------------------------------------
            // Universal Render Pipeline keywords
            // When doing custom shaders you most often want to copy and past these #pragmas
            // These multi_compile variants are stripped from the build depending on:
            // 1) Settings in the URP Asset assigned in the GraphicsSettings at build time
            // e.g If you disable AdditionalLights in the asset then all _ADDITIONA_LIGHTS variants
            // will be stripped from build
            // 2) Invalid combinations are stripped. e.g variants with _MAIN_LIGHT_SHADOWS_CASCADE
            // but not _MAIN_LIGHT_SHADOWS are invalid and therefore stripped.
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _MIXED_LIGHTING_SUBTRACTIVE

            // -------------------------------------
            // Unity defined keywords
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog

            //--------------------------------------
            // GPU Instancing
            #pragma multi_compile_instancing

            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Keep the property names used by existing materials and the custom inspector.
            #define _BaseMap _MainTex
            #define sampler_BaseMap sampler_MainTex
            #define _BaseMap_ST _MainTex_ST
            #define _BaseMap_TexelSize _MainTex_TexelSize
            #define _BaseColor _Color
            #define _Smoothness _Glossiness
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"

            CBUFFER_START(HeightFogProperties)
                float4 _FogColor, _FogEmissionColor;
                float _FogMin, _FogMax, _FogEmissionPower, _FogEmissionFalloff, _FogFalloff;
                float _FogRelativeWorldOrLocal, _STANDARD_FOG, _OVERRIDE_FOG_COLOR, _ANIMATION;
                float _FogWaveSpeedX, _FogWaveSpeedZ, _FogWaveAmplitudeX, _FogWaveAmplitudeZ;
                float _FogWaveFreqX, _FogWaveFreqZ;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
                float4 tangentOS    : TANGENT;
                float2 uv           : TEXCOORD0;
                float2 uvLM         : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float2 uv                       : TEXCOORD0;
                float2 uvLM                     : TEXCOORD1;
                float4 positionWSAndFogFactor   : TEXCOORD2; // xyx: positionWS, w: vertex fog factor
                half3  normalWS                 : TEXCOORD3;
                float3 positionOS                 : TEXCOORD4;

#if _NORMALMAP
                half3 tangentWS                 : TEXCOORD5;
                half3 bitangentWS               : TEXCOORD6;
#endif

#if defined(_ADDITIONAL_LIGHTS_VERTEX)
                half3 vertexLighting : TEXCOORD7;
#endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
                float4 positionCS               : SV_POSITION;
            };

            float3 waveCalc(float3 worldPos)
            {
                if (_ANIMATION > 0) {
                    float timeX = _Time.x * 20 * -_FogWaveSpeedX;
                    float timeZ = _Time.x * 20 * -_FogWaveSpeedZ;
                    float waveValueX = sin(timeX + worldPos.x * _FogWaveFreqX) * _FogWaveAmplitudeX;
                    float waveValueZ = sin(timeZ + worldPos.z * _FogWaveFreqZ) * _FogWaveAmplitudeZ;
                    float waveValue = (waveValueX + waveValueZ) / 2;
                    return float3(worldPos.x, worldPos.y + waveValue, worldPos.z);
                }
                else {
                    return worldPos;
                }
            }

            float3 DoHeightFogStuff(float3 color, Varyings input) {
                float3 localPos = waveCalc(input.positionOS);
                float3 wPos = waveCalc(input.positionWSAndFogFactor.xyz);
                float lerpValue = clamp((((localPos.y * clamp(1 - _FogRelativeWorldOrLocal, 0, 1)) + (wPos.y * clamp(0 + _FogRelativeWorldOrLocal, 0, 1))) - _FogMin) / max(_FogMax - _FogMin, 0.0001), 0, 1);
				lerpValue = 1 - pow(lerpValue, _FogFalloff);
                float3 emission = _FogColor + _FogEmissionColor * _FogEmissionPower;
                float3 fogEmissionColor = lerp(_FogColor, emission, pow(lerpValue, _FogEmissionFalloff));
                color = lerp(color, fogEmissionColor, lerpValue);
                return color;
            }

            Varyings LitPassVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // VertexPositionInputs contains position in multiple spaces (world, view, homogeneous clip space)
                // Our compiler will strip all unused references (say you don't use view space).
                // Therefore there is more flexibility at no additional cost with this struct.
                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);

                // Similar to VertexPositionInputs, VertexNormalInputs will contain normal, tangent and bitangent
                // in world space. If not used it will be stripped.
                VertexNormalInputs vertexNormalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                // Computes fog factor per-vertex.
                float fogFactor = ComputeFogFactor(vertexInput.positionCS.z);

                // TRANSFORM_TEX is the same as the old shader library.
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.uvLM = input.uvLM.xy * unity_LightmapST.xy + unity_LightmapST.zw;

                output.positionWSAndFogFactor = float4(vertexInput.positionWS, fogFactor);
                output.normalWS = vertexNormalInput.normalWS;

                // Here comes the flexibility of the input structs.
                // In the variants that don't have normal map defined
                // tangentWS and bitangentWS will not be referenced and
                // GetVertexNormalInputs is only converting normal
                // from object to world space
#ifdef _NORMALMAP
                output.tangentWS = vertexNormalInput.tangentWS;
                output.bitangentWS = vertexNormalInput.bitangentWS;
#endif

#if defined(_ADDITIONAL_LIGHTS_VERTEX)
                output.vertexLighting = VertexLighting(vertexInput.positionWS, vertexNormalInput.normalWS);
#endif
                output.positionOS = input.positionOS.xyz;
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            half4 LitPassFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeStandardLitSurfaceData(input.uv, surfaceData);

                InputData lightingInput = (InputData)0;
                lightingInput.positionWS = input.positionWSAndFogFactor.xyz;
                lightingInput.positionCS = input.positionCS;
            #if defined(_NORMALMAP)
                lightingInput.normalWS = TransformTangentToWorld(surfaceData.normalTS,
                    half3x3(input.tangentWS, input.bitangentWS, input.normalWS));
            #else
                lightingInput.normalWS = input.normalWS;
            #endif
                lightingInput.normalWS = NormalizeNormalPerPixel(lightingInput.normalWS);
                lightingInput.viewDirectionWS = GetWorldSpaceNormalizeViewDir(lightingInput.positionWS);
            #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                lightingInput.shadowCoord = ComputeScreenPos(TransformWorldToHClip(lightingInput.positionWS));
            #else
                lightingInput.shadowCoord = TransformWorldToShadowCoord(lightingInput.positionWS);
            #endif
                lightingInput.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            #if defined(LIGHTMAP_ON)
                lightingInput.bakedGI = SampleLightmap(input.uvLM, lightingInput.normalWS);
            #else
                lightingInput.bakedGI = SampleSH(lightingInput.normalWS);
            #endif
                lightingInput.shadowMask = SAMPLE_SHADOWMASK(input.uvLM);
            #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                lightingInput.vertexLighting = input.vertexLighting;
            #endif

                half4 color = UniversalFragmentPBR(lightingInput, surfaceData);
                color.rgb = DoHeightFogStuff(color.rgb, input);
                if (_STANDARD_FOG > 0.5)
                {
                    half3 fogColor = _OVERRIDE_FOG_COLOR > 0.5 ? _FogColor.rgb : unity_FogColor.rgb;
                    color.rgb = MixFogColor(color.rgb, fogColor, input.positionWSAndFogFactor.w);
                }
                return color;
            }
            ENDHLSL
        }

        // Used for rendering shadowmaps
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"

        // Used for depth prepass
        // If shadows cascade are enabled we need to perform a depth prepass. 
        // We also need to use a depth prepass in some cases camera require depth texture
        // (e.g, MSAA is enabled and we can't resolve with Texture2DMS
        UsePass "Universal Render Pipeline/Lit/DepthOnly"

        // Used for Baking GI. This pass is stripped from build.
        UsePass "Universal Render Pipeline/Lit/Meta"
    }

    FallBack "Hidden/InternalErrorShader"

    // Uses a custom shader GUI to display settings. Re-use the same from Lit shader as they have the
    // same properties.
    CustomEditor "HeightFogLWRPGUI"
}