#ifndef TEMPORAL_SLASH_NOIR_GRAPH_STYLE
#define TEMPORAL_SLASH_NOIR_GRAPH_STYLE

float4 _NoirStyleA;
float4 _NoirStyleB;
float4 _NoirStyleC;
float4 _NoirStyleD;
float4 _NoirStyleE;
float4 _NoirStyleFalloff;
float4 _NoirStyleRim;

void NoirResolveStyle_float(
    float OverrideGlobal,
    float LocalshadowThreshold,
    float LocallightCutoff,
    float LocalcoreStart,
    float LocalcoreEnd,
    float LocalhalftoneLightBand,
    float LocalhalftoneEdgePixels,
    float LocalrimGrazingThreshold,
    float LocalminimumRimLight,
    float LocalenableEdgeTint,
    float LocaltintWhiteLightsOnly,
    float LocalwhiteLightTolerance,
    float LocalrimBrightness,
    float LocalouterAlpha,
    float LocalinnerAlpha,
    float LocalsurfaceBrightness,
    float4 LocalfalloffTint,
    float4 LocalrimTint,
    float LocalcoloredOuterAlpha,
    float LocalcoloredInnerAlpha,
    float LocalouterFadeWidth,
    out float shadowThreshold,
    out float lightCutoff,
    out float coreStart,
    out float coreEnd,
    out float halftoneLightBand,
    out float halftoneEdgePixels,
    out float rimGrazingThreshold,
    out float minimumRimLight,
    out float enableEdgeTint,
    out float tintWhiteLightsOnly,
    out float whiteLightTolerance,
    out float rimBrightness,
    out float outerAlpha,
    out float innerAlpha,
    out float surfaceBrightness,
    out float4 falloffTint,
    out float4 rimTint,
    out float coloredOuterAlpha,
    out float coloredInnerAlpha,
    out float outerFadeWidth)
{
    float useVolume = _NoirStyleA.x * (1.0 - step(0.5, OverrideGlobal));
    shadowThreshold = lerp(LocalshadowThreshold, _NoirStyleA.y, useVolume);
    lightCutoff = lerp(LocallightCutoff, _NoirStyleA.z, useVolume);
    coreStart = lerp(LocalcoreStart, _NoirStyleA.w, useVolume);
    coreEnd = lerp(LocalcoreEnd, _NoirStyleB.x, useVolume);
    halftoneLightBand = lerp(LocalhalftoneLightBand, _NoirStyleB.y, useVolume);
    halftoneEdgePixels = lerp(LocalhalftoneEdgePixels, _NoirStyleB.z, useVolume);
    rimGrazingThreshold = lerp(LocalrimGrazingThreshold, _NoirStyleB.w, useVolume);
    minimumRimLight = lerp(LocalminimumRimLight, _NoirStyleC.x, useVolume);
    enableEdgeTint = lerp(LocalenableEdgeTint, _NoirStyleC.y, useVolume);
    tintWhiteLightsOnly = lerp(LocaltintWhiteLightsOnly, _NoirStyleC.z, useVolume);
    whiteLightTolerance = lerp(LocalwhiteLightTolerance, _NoirStyleC.w, useVolume);
    rimBrightness = lerp(LocalrimBrightness, _NoirStyleD.x, useVolume);
    outerAlpha = lerp(LocalouterAlpha, _NoirStyleD.y, useVolume);
    innerAlpha = lerp(LocalinnerAlpha, _NoirStyleD.z, useVolume);
    surfaceBrightness = lerp(LocalsurfaceBrightness, _NoirStyleD.w, useVolume);
    falloffTint = lerp(LocalfalloffTint, _NoirStyleFalloff, useVolume);
    rimTint = lerp(LocalrimTint, _NoirStyleRim, useVolume);
    coloredOuterAlpha = lerp(LocalcoloredOuterAlpha, _NoirStyleE.x, useVolume);
    coloredInnerAlpha = lerp(LocalcoloredInnerAlpha, _NoirStyleE.y, useVolume);
    outerFadeWidth = lerp(LocalouterFadeWidth, _NoirStyleE.z, useVolume);
}

#endif
