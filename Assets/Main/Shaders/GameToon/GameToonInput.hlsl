#ifndef GAME_TOON_INPUT_INCLUDED
#define GAME_TOON_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);
TEXTURE2D(_BumpMap);
SAMPLER(sampler_BumpMap);
TEXTURE2D(_EmissionMap);
SAMPLER(sampler_EmissionMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half _BumpScale;
    half4 _EmissionColor;
    half _Cutoff;
    float _TriplanarScale;
    half _TriplanarSharpness;

    half _RampLevels;
    half _RampSmoothness;
    half _LightScalar;
    half4 _HighColor;
    half _HighIntensity;
    half4 _LowColor;
    half _LowIntensity;
    half _AmbientStrength;
    half _ReceiveShadowStrength;
    half _AdditionalLightsStrength;

    half4 _SpecularColor;
    half _SpecularSize;

    half4 _RimColor;
    half _RimAlpha;
    half _RimPower;
    half _RimDropOff;
    half4 _FresnelColor;
    half _FresnelBrightness;
    half _FresnelPower;
    half _FresnelShadowDropoff;

    half4 _OutlineColor;
    float _OutlineSize;
    half _OutlineScreenSpace;

    half4 _FlashColor;
    half _FlashAmount;
    half4 _TintColor;
    half _DissolveAmount;
    half4 _DissolveEdgeColor;
    half _DissolveEdgeWidth;
    float _DissolveScale;
CBUFFER_END

float GameToonHash(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float GameToonNoise(float3 x)
{
    float3 i = floor(x);
    float3 f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(GameToonHash(i), GameToonHash(i + float3(1, 0, 0)), f.x);
    float b = lerp(GameToonHash(i + float3(0, 1, 0)), GameToonHash(i + float3(1, 1, 0)), f.x);
    float c = lerp(GameToonHash(i + float3(0, 0, 1)), GameToonHash(i + float3(1, 0, 1)), f.x);
    float d = lerp(GameToonHash(i + float3(0, 1, 1)), GameToonHash(i + float3(1, 1, 1)), f.x);
    return lerp(lerp(a, b, f.y), lerp(c, d, f.y), f.z);
}

half GameToonDissolve(float3 positionOS)
{
    if (_DissolveAmount <= 0.0)
        return 0.0;
    float3 p = positionOS * _DissolveScale;
    float n = GameToonNoise(p) * 0.65 + GameToonNoise(p * 2.7) * 0.35;
    float d = n - _DissolveAmount * 1.02;
    clip(d);
    return 1.0 - saturate(d / max(_DissolveEdgeWidth, 1e-4));
}

half4 GameToonSampleBase(float2 uv, float3 positionWS, half3 normalWS)
{
#if defined(_TRIPLANAR)
    half3 w = pow(abs(normalWS), _TriplanarSharpness);
    w /= (w.x + w.y + w.z + 1e-5);
    float3 p = positionWS * _TriplanarScale;
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.zy * _BaseMap_ST.xy + _BaseMap_ST.zw) * w.x
            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xz * _BaseMap_ST.xy + _BaseMap_ST.zw) * w.y
            + SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, p.xy * _BaseMap_ST.xy + _BaseMap_ST.zw) * w.z;
#else
    half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv * _BaseMap_ST.xy + _BaseMap_ST.zw);
#endif
    return c * _BaseColor;
}

void GameToonAlphaClip(half alpha)
{
#if defined(_ALPHATEST_ON)
    clip(alpha - _Cutoff);
#endif
}

half3 GameToonEffects(half3 color, half edge)
{
    color = lerp(color, color * _TintColor.rgb * 2.0, _TintColor.a);
    color = lerp(color, _DissolveEdgeColor.rgb, edge);
    return lerp(color, _FlashColor.rgb, _FlashAmount);
}

#endif
