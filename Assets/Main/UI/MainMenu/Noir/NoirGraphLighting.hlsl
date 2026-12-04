#ifndef TEMPORAL_SLASH_NOIR_GRAPH_LIGHTING
#define TEMPORAL_SLASH_NOIR_GRAPH_LIGHTING

struct NoirLightSample
{
    float strength;
    float3 color;
    float facing;
    float weight;
};

#ifndef SHADERGRAPH_PREVIEW
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

void NoirBlendSample(NoirLightSample candidate, inout NoirLightSample accumulated)
{
    if (candidate.strength <= 0.0)
        return;

    // Normalize by the peak before taking powers so large HDR lights stay stable.
    float peak = max(accumulated.strength, candidate.strength);
    float2 ratio = float2(accumulated.strength, candidate.strength) / peak;
    float2 weight = ratio * ratio;
    weight *= weight;
    accumulated.color = accumulated.color * weight.x + candidate.color * weight.y;
    accumulated.facing = accumulated.facing * weight.x + candidate.facing * weight.y;
    accumulated.weight = accumulated.weight * weight.x + weight.y;
    accumulated.strength = peak;
}

void NoirEvaluateLight(Light light, float3 normalWS, float shadowCutoff, float whiteTolerance,
                       inout NoirLightSample white, inout NoirLightSample colored)
{
    NoirLightSample candidate = (NoirLightSample)0;
    float peak = max(light.color.r, max(light.color.g, light.color.b));
    candidate.facing = saturate(dot(normalWS, light.direction));
    candidate.color = light.color / max(peak, 0.0001);
    candidate.strength = step(max(shadowCutoff, 0.0001), candidate.facing) * light.distanceAttenuation * peak;

    float lowestChannel = min(candidate.color.r, min(candidate.color.g, candidate.color.b));
    if (lowestChannel >= 1.0 - whiteTolerance)
        NoirBlendSample(candidate, white);
    else
        NoirBlendSample(candidate, colored);
}
#endif

void NoirLighting_float(float3 PositionWS, float3 NormalWS, float4 Screen, float ShadowCutoff, float WhiteTolerance,
                        out float Strength, out float3 LightColor, out float Facing, out float Grazing,
                        out float ColoredStrength, out float3 ColoredLightColor, out float ColoredFacing)
{
    float3 normalWS = normalize(NormalWS);
    NoirLightSample white = (NoirLightSample)0;
    NoirLightSample colored = (NoirLightSample)0;
    Grazing = 0;
#ifdef SHADERGRAPH_PREVIEW
    white.facing = saturate(dot(normalWS, normalize(float3(0.5, 1, 0.6))));
    white.strength = white.facing;
    white.color = 1;
    white.weight = 1;
#else
    InputData inputData = (InputData)0;
    inputData.positionWS = PositionWS;
    inputData.normalizedScreenSpaceUV = Screen.xy;

    NoirEvaluateLight(GetMainLight(), normalWS, ShadowCutoff, WhiteTolerance, white, colored);
#if defined(_ADDITIONAL_LIGHTS) || USE_CLUSTER_LIGHT_LOOP
    #if USE_CLUSTER_LIGHT_LOOP
        UNITY_LOOP for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); ++lightIndex)
        {
            NoirEvaluateLight(GetAdditionalLight(lightIndex, PositionWS), normalWS, ShadowCutoff, WhiteTolerance, white, colored);
        }
    #endif
    uint lightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(lightCount)
        NoirEvaluateLight(GetAdditionalLight(lightIndex, PositionWS), normalWS, ShadowCutoff, WhiteTolerance, white, colored);
    LIGHT_LOOP_END
#endif

    Grazing = 1.0 - saturate(dot(normalWS, GetWorldSpaceNormalizeViewDir(PositionWS)));
#endif

    Strength = white.strength;
    LightColor = white.color / max(white.weight, 1.0);
    Facing = white.facing / max(white.weight, 1.0);
    ColoredStrength = colored.strength;
    ColoredLightColor = colored.color / max(colored.weight, 1.0);
    ColoredFacing = colored.facing / max(colored.weight, 1.0);
}
#endif
