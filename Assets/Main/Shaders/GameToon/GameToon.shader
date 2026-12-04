Shader "Game/Toon"
{
    Properties
    {
        [Header(Surface)]
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        [Toggle(_NORMALMAP)] _UseNormalMap("Use Normal Map", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Strength", Range(0, 2)) = 1
        [Toggle(_EMISSION)] _UseEmission("Use Emission", Float) = 0
        _EmissionMap("Emission Map", 2D) = "white" {}
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clip", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2

        [Header(World Space Texture)]
        [Toggle(_TRIPLANAR)] _Triplanar("Triplanar (no UVs needed)", Float) = 0
        _TriplanarScale("Triplanar Scale", Float) = 0.25
        _TriplanarSharpness("Triplanar Blend Sharpness", Range(1, 16)) = 4

        [Header(Toon Lighting)]
        _RampLevels("Ramp Levels", Range(2, 8)) = 2
        _RampSmoothness("Ramp Softness", Range(0, 0.5)) = 0.02
        _LightScalar("Light Scalar", Range(0, 10)) = 1
        _HighColor("Lit Color", Color) = (1, 1, 1, 1)
        _HighIntensity("Lit Intensity", Range(0, 10)) = 1.5
        _LowColor("Shadow Color", Color) = (1, 1, 1, 1)
        _LowIntensity("Shadow Intensity", Range(0, 10)) = 1
        _AmbientStrength("Ambient (Environment) Strength", Range(0, 2)) = 0.25
        _ReceiveShadowStrength("Received Shadows Strength", Range(0, 1)) = 1
        _AdditionalLightsStrength("Point/Spot Lights Strength", Range(0, 4)) = 1

        [Header(Toon Specular)]
        _SpecularColor("Specular Color", Color) = (1, 1, 1, 1)
        _SpecularSize("Specular Size (0 = off)", Range(0, 1)) = 0

        [Header(Hard Rim)]
        _RimColor("Rim Color", Color) = (1, 1, 1, 1)
        _RimAlpha("Rim Brightness", Range(0, 1)) = 0
        _RimPower("Rim Size", Range(0, 1)) = 0
        _RimDropOff("Rim In Shadow", Range(0, 1)) = 0

        [Header(Soft Fresnel)]
        _FresnelColor("Fresnel Color", Color) = (1, 1, 1, 1)
        _FresnelBrightness("Fresnel Brightness", Range(0, 1)) = 0
        _FresnelPower("Fresnel Size", Range(0, 1)) = 0
        _FresnelShadowDropoff("Fresnel In Shadow", Range(0, 1)) = 0

        [Header(Outline)]
        _OutlineColor("Outline Color", Color) = (0, 0, 0, 1)
        _OutlineSize("Outline Size (0 = off)", Float) = 0
        [ToggleUI] _OutlineScreenSpace("Outline Constant On Screen", Float) = 0

        [Header(Runtime Effects)]
        [HDR] _FlashColor("Damage Flash Color", Color) = (1, 1, 1, 1)
        _FlashAmount("Damage Flash", Range(0, 1)) = 0
        _TintColor("Status Tint (A = strength)", Color) = (1, 1, 1, 0)
        _DissolveAmount("Dissolve", Range(0, 1)) = 0
        [HDR] _DissolveEdgeColor("Dissolve Edge Color", Color) = (4, 1.5, 0.3, 1)
        _DissolveEdgeWidth("Dissolve Edge Width", Range(0.001, 0.3)) = 0.06
        _DissolveScale("Dissolve Noise Scale", Float) = 6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "GameToonForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ToonVertex
            #pragma fragment ToonFragment
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_fragment _EMISSION
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "GameToonForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVertex
            #pragma fragment ShadowFragment
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "GameToonPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_instancing
            #include "GameToonPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVertex
            #pragma fragment DepthNormalsFragment
            #pragma shader_feature_local _TRIPLANAR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing
            #include "GameToonPasses.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
