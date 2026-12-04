#ifndef GAME_TOON_PASSES_INCLUDED
#define GAME_TOON_PASSES_INCLUDED

#include "GameToonInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    float3 positionOS : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

DepthVaryings FillDepthVaryings(DepthAttributes input, out float3 positionWS, out float3 normalWS)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    positionWS = TransformObjectToWorld(input.positionOS.xyz);
    normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = input.uv;
    output.positionWS = positionWS;
    output.normalWS = normalWS;
    output.positionOS = input.positionOS.xyz;
    return output;
}

void ClipSurface(DepthVaryings input)
{
    GameToonDissolve(input.positionOS);
#if defined(_ALPHATEST_ON)
    GameToonAlphaClip(GameToonSampleBase(input.uv, input.positionWS, normalize(input.normalWS)).a);
#endif
}

DepthVaryings ShadowVertex(DepthAttributes input)
{
    float3 positionWS, normalWS;
    DepthVaryings output = FillDepthVaryings(input, positionWS, normalWS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirection = normalize(_LightPosition - positionWS);
#else
    float3 lightDirection = _LightDirection;
#endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
    output.positionCS = ApplyShadowClamping(positionCS);
    return output;
}

half4 ShadowFragment(DepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipSurface(input);
    return 0;
}

DepthVaryings DepthVertex(DepthAttributes input)
{
    float3 positionWS, normalWS;
    DepthVaryings output = FillDepthVaryings(input, positionWS, normalWS);
    output.positionCS = TransformWorldToHClip(positionWS);
    return output;
}

half DepthFragment(DepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ClipSurface(input);
    return input.positionCS.z;
}

half4 DepthNormalsFragment(DepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    ClipSurface(input);
    float3 normalWS = NormalizeNormalPerPixel(input.normalWS);
#if defined(_GBUFFER_NORMALS_OCT)
    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
    return half4(PackFloat2To888(remappedOctNormalWS), 0.0);
#else
    return half4(normalWS, 0.0);
#endif
}

#endif
