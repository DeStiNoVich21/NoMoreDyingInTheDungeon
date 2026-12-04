Shader "Game/Environment/Calm Flow Surface"
{
    Properties
    {
        [Header(Colors)]
        _DeepColor("Deep Color", Color) = (0.008, 0.02, 0.04, 1)
        [HDR] _MistColor("Mist Color", Color) = (0.07, 0.25, 0.42, 1)
        [HDR] _WaveColor("Wave Highlight Color", Color) = (0.15, 0.45, 0.65, 1)
        _Emission("Emission", Range(0, 5)) = 0.25
        [Header(Mapping)]
        [Enum(World_XZ,0,Mesh_UV,1)] _Mapping("Mapping", Float) = 0
        _WorldTileSize("World Tile Size X Z (meters)", Vector) = (32, 32, 0, 0)
        _UVTiling("Mesh UV Tiling X Y", Vector) = (4, 4, 0, 0)
        _PatternOffset("Pattern Offset X Y (tiles)", Vector) = (0, 0, 0, 0)
        [Header(Flow and Smoke)]
        _FlowDirection("Flow Direction X Z", Vector) = (1, 0.35, 0, 0)
        _FlowSpeed("Flow Speed (meters per second)", Range(0, 5)) = 0.35
        _SecondLayerSpeed("Second Layer Speed", Range(-2, 2)) = -0.6
        _SwirlStrength("Swirl Strength", Range(0, 2)) = 0.55
        _EvolutionSpeed("Smoke Evolution Speed", Range(0, 1)) = 0.08
        _Density("Mist Density", Range(0, 2)) = 1
        _Contrast("Mist Contrast", Range(0.1, 4)) = 1.1
        [Header(Waves)]
        _WaterBlend("Water And Wave Blend", Range(0, 1)) = 0.35
        _WaveLength("World Wave Length (meters)", Range(0.5, 100)) = 18
        _UVWaveCount("Mesh UV Waves Per Tile", Range(1, 16)) = 2
        _WaveSpeed("Wave Speed (cycles per second)", Range(0, 1)) = 0.05
        _WaveStrength("Wave Highlight Strength", Range(0, 2)) = 0.3
        [Header(Transparency and Softness)]
        _Opacity("Overall Opacity", Range(0, 1)) = 1
        _BaseOpacity("Base Opacity (0 for smoke only)", Range(0, 1)) = 0.88
        _MistOpacity("Mist Opacity", Range(0, 1)) = 0.55
        [Toggle] _SoftIntersections("Soft Intersections (requires depth)", Float) = 1
        _DepthFade("Intersection Fade (meters)", Range(0.01, 20)) = 2
        _NearFade("Near Camera Fade (meters)", Range(0.01, 5)) = 0.3
        _EdgeFade("Mesh UV Edge Fade (0 disables)", Range(0, 0.5)) = 0
        [Header(Distance and Animation)]
        _DetailFadeStart("Detail Fade Start (meters)", Float) = 300
        _DetailFadeEnd("Detail Fade End (meters)", Float) = 1500
        _AnimationSpeed("Animation Speed", Range(0, 3)) = 1
        _ManualTime("Manual Time (seconds, -1 automatic)", Float) = -1
        [PerRendererData] _InstanceData("Instance XY Offset Z Time W Density", Vector) = (0, 0, 0, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "CalmFlow"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor, _MistColor, _WaveColor;
                float4 _WorldTileSize, _UVTiling, _PatternOffset, _FlowDirection;
                float _Emission, _Mapping, _FlowSpeed, _SecondLayerSpeed;
                float _SwirlStrength, _EvolutionSpeed, _Density, _Contrast;
                float _WaterBlend, _WaveLength, _UVWaveCount, _WaveSpeed, _WaveStrength;
                float _Opacity, _BaseOpacity, _MistOpacity, _SoftIntersections;
                float _DepthFade, _NearFade, _EdgeFade;
                float _DetailFadeStart, _DetailFadeEnd, _AnimationSpeed, _ManualTime;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(FlowInstances)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceData)
            UNITY_INSTANCING_BUFFER_END(FlowInstances)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 cell)
            {
                cell = cell - floor(cell / 8.0) * 8.0;
                float3 p = frac(float3(cell.xyx) * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 blend = frac(p);
                blend = blend * blend * (3.0 - 2.0 * blend);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), blend.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), blend.x), blend.y);
            }

            float FractalNoise(float2 p)
            {
                return Noise(p) * 0.57 + Noise(p * 2.0 + 2.7) * 0.29 + Noise(p * 4.0 + 5.1) * 0.14;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.eyeDepth = -TransformWorldToView(output.positionWS).z;
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 instance = UNITY_ACCESS_INSTANCED_PROP(FlowInstances, _InstanceData);
                float time = (_ManualTime >= 0.0 ? _ManualTime : _Time.y) * _AnimationSpeed + instance.z;
                float2 tileSize = max(abs(_WorldTileSize.xy), 0.01);
                float2 tiles = _Mapping < 0.5 ? input.positionWS.xz / tileSize : input.uv * _UVTiling.xy;
                float2 p = (tiles + _PatternOffset.xy + instance.xy) * 8.0;
                float2 direction = _FlowDirection.xy / max(length(_FlowDirection.xy), 0.001);
                float2 flow = direction * time * _FlowSpeed / tileSize * 8.0;
                float2 evolution = float2(time * _EvolutionSpeed, -time * _EvolutionSpeed * 0.73);
                float2 warp = float2(Noise(p + flow + evolution), Noise(p + flow - evolution + 3.7)) - 0.5;
                float first = FractalNoise(p + flow + warp * _SwirlStrength * 3.0);
                float2 crossFlow = float2(-p.y, p.x) - flow * _SecondLayerSpeed;
                float second = FractalNoise(crossFlow - warp.yx * _SwirlStrength * 2.0 + 2.3);
                float mist = saturate(((first * 0.6 + second * 0.4) - 0.5) * _Contrast + 0.5);

                float cameraDistance = distance(input.positionWS, GetCameraPositionWS());
                float distanceDetail = 1.0 - smoothstep(_DetailFadeStart, max(_DetailFadeEnd, _DetailFadeStart + 0.01), cameraDistance);
                float footprintDetail = 1.0 - smoothstep(0.25, 1.0, max(length(ddx(p)), length(ddy(p))));
                float detail = distanceDetail * footprintDetail;
                mist = lerp(0.5, mist, detail);
                mist = saturate(mist * _Density * max(instance.w, 0.0));

                float2 worldWaves = input.positionWS.xz / max(_WaveLength, 0.01);
                float2 uvWaves = tiles * max(round(_UVWaveCount), 1.0);
                float2 waves = _Mapping < 0.5 ? worldWaves : uvWaves;
                float phase = time * _WaveSpeed;
                float waveA = sin(TWO_PI * (waves.x - phase));
                float waveB = sin(TWO_PI * (waves.y + phase * 0.63));
                float crest = smoothstep(0.15, 0.95, (waveA + waveB) * 0.25 + 0.5);
                crest *= detail * _WaterBlend * _WaveStrength;
                float cloudLight = smoothstep(0.15, 0.85, mist);
                float3 color = lerp(_DeepColor.rgb, _MistColor.rgb, cloudLight);
                color += _WaveColor.rgb * crest;
                color *= 1.0 + _Emission * cloudLight;

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float rawDepth = SampleSceneDepth(screenUV);
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        rawDepth = 1.0 - rawDepth;
                    #endif
                    sceneDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                float intersection = saturate((sceneDepth - input.eyeDepth) / max(_DepthFade, 0.001));
                float softFade = lerp(1.0, intersection, saturate(_SoftIntersections));
                float nearFade = saturate(input.eyeDepth / max(_NearFade, 0.001));
                float2 edgeDistance = min(input.uv, 1.0 - input.uv);
                float edgeFade = _EdgeFade > 0.0 ? smoothstep(0.0, max(_EdgeFade, 0.0001), min(edgeDistance.x, edgeDistance.y)) : 1.0;
                float alpha = (1.0 - (1.0 - _BaseOpacity) * (1.0 - mist * _MistOpacity)) * _Opacity;
                alpha *= softFade * nearFade * edgeFade;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
