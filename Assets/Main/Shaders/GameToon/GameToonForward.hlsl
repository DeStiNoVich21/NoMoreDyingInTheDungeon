#ifndef GAME_TOON_FORWARD_INCLUDED
#define GAME_TOON_FORWARD_INCLUDED

#include "GameToonInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct ToonAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct ToonVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;
    float3 positionOS : TEXCOORD4;
    half fogFactor : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

ToonVaryings ToonVertex(ToonAttributes input)
{
    ToonVaryings output = (ToonVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
    VertexNormalInputs normal = GetVertexNormalInputs(input.normalOS, input.tangentOS);
    output.positionCS = position.positionCS;
    output.positionWS = position.positionWS;
    output.positionOS = input.positionOS.xyz;
    output.uv = input.uv;
    output.normalWS = normal.normalWS;
    output.tangentWS = half4(normal.tangentWS, input.tangentOS.w * GetOddNegativeScale());
    output.fogFactor = ComputeFogFactor(position.positionCS.z);
    return output;
}

half GameToonRamp(half intensity)
{
    half steps = max(1.0h, _RampLevels - 1.0h);
    half scaled = saturate(intensity) * steps;
    half level = floor(scaled);
    half w = max(_RampSmoothness, 0.001h);
    half step01 = smoothstep(0.5h - w, 0.5h + w, scaled - level);
    return saturate((level + step01) / steps);
}

half3 GameToonAdditionalLight(Light light, half3 albedo, half3 normalWS)
{
    half ndl = saturate(dot(normalWS, light.direction));
    half attenuation = light.distanceAttenuation * light.shadowAttenuation;
    half ramp = GameToonRamp(ndl * saturate(attenuation) * _LightScalar);
    return albedo * light.color * ramp;
}

half3 GameToonAdditionalLights(half3 albedo, float3 positionWS, half3 normalWS, float2 screenUV)
{
    half3 sum = 0;
#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = normalWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    half4 shadowMask = half4(1, 1, 1, 1);

    #if USE_CLUSTER_LIGHT_LOOP
    for (uint directionalIndex = 0; directionalIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); directionalIndex++)
    {
        Light directional = GetAdditionalLight(directionalIndex, positionWS, shadowMask);
        sum += GameToonAdditionalLight(directional, albedo, normalWS);
    }
    #endif

    uint pixelLightCount = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(pixelLightCount)
        Light light = GetAdditionalLight(lightIndex, positionWS, shadowMask);
        sum += GameToonAdditionalLight(light, albedo, normalWS);
    LIGHT_LOOP_END
#endif
    return sum * _AdditionalLightsStrength;
}

half4 ToonFragment(ToonVaryings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half edge = GameToonDissolve(input.positionOS);

    half faceSign = isFrontFace ? 1.0h : -1.0h;
    half3 vertexNormal = normalize(input.normalWS) * faceSign;
    half4 albedo = GameToonSampleBase(input.uv, input.positionWS, vertexNormal);
    GameToonAlphaClip(albedo.a);

#if defined(_NORMALMAP) && !defined(_TRIPLANAR)
    half3 tangentNormal = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw), _BumpScale);
    half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
    half3 normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(tangentNormal, half3x3(input.tangentWS.xyz, bitangent, input.normalWS))) * faceSign;
#else
    half3 normalWS = vertexNormal;
#endif

    float3 viewDirection = GetWorldSpaceNormalizeViewDir(input.positionWS);
#if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(input.positionWS));
#else
    float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
#endif
    Light light = GetMainLight(shadowCoord);

    half shadow = lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength) * light.distanceAttenuation;
    half intensity = saturate(dot(normalWS, light.direction) * _LightScalar) * shadow;
    half ramp = GameToonRamp(intensity);

    half3 band = lerp(_LowColor.rgb * _LowIntensity, _HighColor.rgb * _HighIntensity, ramp) * 0.5h;
    half3 color = albedo.rgb * band * lerp(half3(1, 1, 1), light.color, intensity);

    color += albedo.rgb * SampleSH(normalWS) * _AmbientStrength;
    color += GameToonAdditionalLights(albedo.rgb, input.positionWS, normalWS, GetNormalizedScreenSpaceUV(input.positionCS));

    if (_SpecularSize > 0.0h)
    {
        half3 halfDirection = normalize(light.direction + viewDirection);
        half threshold = 1.0h - _SpecularSize * _SpecularSize * 0.15h;
        half spec = smoothstep(threshold - 0.004h, threshold + 0.004h, saturate(dot(normalWS, halfDirection)));
        color += _SpecularColor.rgb * light.color * spec * shadow;
    }

    half facing = dot(viewDirection, normalWS);
    half fresnel = pow(saturate(1.0h - facing), max((1.0h - _FresnelPower) * 10.0h, 0.0001h));
    half fresnelDrop = 1.0h - (1.0h - ramp) * (1.0h - _FresnelShadowDropoff);
    color += _FresnelColor.rgb * (fresnel * _FresnelBrightness * 10.0h) * fresnelDrop;

    half rimAlpha = _RimAlpha * (1.0h - (1.0h - ramp) * (1.0h - _RimDropOff));
    if (facing <= _RimPower)
        color = lerp(color, _RimColor.rgb, rimAlpha);

#if defined(_EMISSION)
    color += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv * _BaseMap_ST.xy + _BaseMap_ST.zw).rgb * _EmissionColor.rgb;
#endif

    color = GameToonEffects(color, edge);
    color = MixFog(color, input.fogFactor);
    return half4(color, 1.0h);
}

struct OutlineVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionOS : TEXCOORD0;
    half fogFactor : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OutlineVaryings OutlineVertex(ToonAttributes input)
{
    OutlineVaryings output = (OutlineVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    output.positionOS = input.positionOS.xyz;
    if (_OutlineSize <= 0.0)
    {
        output.positionCS = float4(2.0, 2.0, 2.0, 1.0);
        return output;
    }

    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
    float distanceScale = lerp(1.0, distance(GetCameraPositionWS(), positionWS), _OutlineScreenSpace);
    positionWS += normalWS * (_OutlineSize * 0.001 * distanceScale);
    output.positionCS = TransformWorldToHClip(positionWS);
    output.fogFactor = ComputeFogFactor(output.positionCS.z);
    return output;
}

half4 OutlineFragment(OutlineVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    half edge = GameToonDissolve(input.positionOS);
    half3 color = lerp(_OutlineColor.rgb, _DissolveEdgeColor.rgb, edge);
    color = lerp(color, _FlashColor.rgb, _FlashAmount);
    color = MixFog(color, input.fogFactor);
    return half4(color, 1.0h);
}

#endif
