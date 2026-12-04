Shader "Game/Environment/Cavern Skybox"
{
    Properties
    {
        [NoScaleOffset] _MainTex("Cavern Panorama (Grayscale)", 2D) = "gray" {}
        _RockTint("Rock Tint", Color) = (0.14, 0.18, 0.26, 1)
        [HDR] _GlowColor("Glow Color", Color) = (0.08, 0.4, 1, 1)
        _GlowStrength("Glow Strength", Range(0, 8)) = 2
        _GlowThreshold("Glow Detail Threshold", Range(0, 1)) = 0.12
        _GlowHeight("Glow Upper Height", Range(-1, 1)) = 0.2
        _GlowSoftness("Glow Height Softness", Range(0.01, 1)) = 0.35
        [HDR] _FogColor("Low Fog Color", Color) = (0.08, 0.3, 0.7, 1)
        _FogStrength("Low Fog Strength", Range(0, 2)) = 0.35
        _FogHeight("Low Fog Height", Range(-1, 1)) = -0.05
        _FogWidth("Low Fog Spread", Range(0.01, 1)) = 0.18
        _Exposure("Exposure", Range(0, 4)) = 1
        _Rotation("Horizontal Rotation", Range(0, 360)) = 0
        _VerticalOffset("Vertical Offset (positive moves image up)", Range(-0.5, 0.5)) = 0
        [HideInInspector] _VerticalRotation("Vertical Rotation", Range(-180, 180)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _RockTint;
                float4 _GlowColor;
                float4 _FogColor;
                float _GlowStrength;
                float _GlowThreshold;
                float _GlowHeight;
                float _GlowSoftness;
                float _FogStrength;
                float _FogHeight;
                float _FogWidth;
                float _Exposure;
                float _Rotation;
                float _VerticalRotation;
                float _VerticalOffset;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                float3 panoramaDirection : TEXCOORD1;
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
                float yawSin, yawCos, pitchSin, pitchCos;
                sincos(radians(_Rotation), yawSin, yawCos);
                sincos(radians(_VerticalRotation), pitchSin, pitchCos);
                float3 yawDirection = float3(
                    yawCos * input.positionOS.x + yawSin * input.positionOS.z,
                    input.positionOS.y,
                    -yawSin * input.positionOS.x + yawCos * input.positionOS.z);
                output.panoramaDirection = float3(yawDirection.x,
                    pitchCos * yawDirection.y - pitchSin * yawDirection.z,
                    pitchSin * yawDirection.y + pitchCos * yawDirection.z);
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                float3 panoramaDirection = normalize(input.panoramaDirection);
                float2 uv = float2(atan2(panoramaDirection.x, panoramaDirection.z) / TWO_PI + 0.5,
                    asin(clamp(panoramaDirection.y, -1.0, 1.0)) / PI + 0.5);
                uv.y = saturate(uv.y - _VerticalOffset);
                float luminance = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).r;
                float lowRegion = 1.0 - smoothstep(_GlowHeight, _GlowHeight + _GlowSoftness, direction.y);
                float highlights = smoothstep(_GlowThreshold, 1.0, luminance);
                float fogBand = exp2(-pow((direction.y - _FogHeight) / _FogWidth, 2.0));
                float3 rock = luminance * _RockTint.rgb;
                float3 glow = highlights * lowRegion * _GlowColor.rgb * _GlowStrength;
                float3 fog = _FogColor.rgb * fogBand * _FogStrength * lerp(0.25, 1.0, highlights);
                return half4((rock + glow + fog) * _Exposure, 1.0);
            }
            ENDHLSL
        }
    }
}
