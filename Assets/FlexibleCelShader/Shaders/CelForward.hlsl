#ifndef FLEXIBLE_CEL_FORWARD_INCLUDED
#define FLEXIBLE_CEL_FORWARD_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

TEXTURE2D(_MainTex);
SAMPLER(sampler_MainTex);
TEXTURE2D(_NormalTex);
SAMPLER(sampler_NormalTex);
TEXTURE2D(_EmmisTex);
SAMPLER(sampler_EmmisTex);

CBUFFER_START(UnityPerMaterial)
    float4    _Color;
    float4 _MainTex_ST;
    float4 _NormalTex_ST;
    float4 _EmmisTex_ST;
    float     _RampLevels;
    float     _LightScalar;
    float     _HighIntensity;
    float4    _HighColor;
    float     _LowIntensity;
    float4    _LowColor;
    float     _RimPower;
    float      _RimAlpha;
    float4    _RimColor;
    float     _RimDropOff;
    float     _FresnelBrightness;
    float     _FresnelPower;
    float4    _FresnelColor;
    float     _FresnelShadowDropoff;
    float4 _OutlineColor;
    float _OutlineSize;
CBUFFER_END

struct CelAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
};

struct CelVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 worldPos : TEXCOORD1;
    half3 worldNormal : TEXCOORD2;
    half3 worldTangent : TEXCOORD3;
    half3 worldBitangent : TEXCOORD4;
};

CelVaryings vert(CelAttributes input)
{
    CelVaryings output;
    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = position.positionCS;
    output.worldPos = position.positionWS;
    output.uv = input.uv;
    output.worldNormal = normal.normalWS;
    output.worldTangent = normal.tangentWS;
    output.worldBitangent = normal.bitangentWS;
    return output;
}

float4 OutlineVertex(CelAttributes input) : SV_POSITION
{
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    return TransformWorldToHClip(positionWS + normalWS * (_OutlineSize * 0.001));
}

half4 OutlineFragment() : SV_Target
{
    return _OutlineColor;
}

half4 frag(CelVaryings i) : SV_Target
{
    float rampSteps = max(1.0, _RampLevels - 1.0);

    // Get view direction && light direction for rim lighting
    float3 viewDirection = GetWorldSpaceNormalizeViewDir(i.worldPos);
    #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
        float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.worldPos));
    #else
        float4 shadowCoord = TransformWorldToShadowCoord(i.worldPos);
    #endif
    Light light = GetMainLight(shadowCoord);
    float3 lightDirection = light.direction;

    // Sample textures
    half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv * _MainTex_ST.xy + _MainTex_ST.zw);
    half3 tangentNormal = UnpackNormal(SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, i.uv * _NormalTex_ST.xy + _NormalTex_ST.zw));
    half4 emission = SAMPLE_TEXTURE2D(_EmmisTex, sampler_EmmisTex, i.uv * _EmmisTex_ST.xy + _EmmisTex_ST.zw);

    // Get normal
    float3 worldNormal = NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal,
        half3x3(i.worldTangent, i.worldBitangent, i.worldNormal)));

    // Rim Lighting
    half factor = dot(viewDirection, worldNormal);
    half fresnel = pow(saturate(1 - factor), max((1 - _FresnelPower) * 10, 0.0001));

    // Get shadow attenuation
    half shadow = light.shadowAttenuation * light.distanceAttenuation;

    // Calculate light intensity
    float intensity = dot(worldNormal, lightDirection);
    intensity = clamp(intensity * _LightScalar, 0, 1);

    // Factor in the shadow
    intensity *= shadow;

    // Determine level
    float rampLevel = round(intensity * rampSteps);

    // Get light multiplier based on level
    float lightMultiplier = _LowIntensity + ((_HighIntensity - _LowIntensity) / rampSteps) * rampLevel;

    // Get color multiplier based on level
    float4 highColor = (rampLevel / rampSteps) * _HighColor;
    float4 lowColor = ((rampSteps - rampLevel) / rampSteps) * _LowColor;
    float4 mixColor = (highColor + lowColor) / 2;

    // Apply light multiplier and color
    col *= lightMultiplier;
    col *= _Color * mixColor;
    col.rgb *= lerp(half3(1, 1, 1), light.color, intensity);

    // Apply soft Fresnel
    float rampPercentSoftFresnel = 1 - ((1 - rampLevel / rampSteps) * (1 - _FresnelShadowDropoff));
    col.rgb = col.rgb + _FresnelColor.rgb * (fresnel * _FresnelBrightness * 10) * rampPercentSoftFresnel;

    // Apply hard rim lighting
    float rimAlpha = _RimAlpha * (1 - ((1 - rampLevel / rampSteps) * (1 - _RimDropOff)));
    if (factor <= _RimPower)
    {
        col.rgb = _RimColor.rgb * rimAlpha + col.rgb * (1 - rimAlpha);
    }

    // Apply emission lighting
    half eIntensity = max(emission.r, emission.g);
    eIntensity = max(eIntensity, emission.b);
    col = emission * eIntensity + col * (1 - eIntensity);

    return col;
}

#endif
