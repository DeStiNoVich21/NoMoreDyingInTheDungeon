Shader "Game/Environment/Stylized Water"
{
    Properties
    {
        [Header(Water Colors)]
        _ShallowColor("Shallow Color", Color) = (0.025, 0.55, 0.72, 1)
        _DeepColor("Deep Color", Color) = (0.015, 0.16, 0.4, 1)
        [HDR] _RippleColor("Ripple And Foam Color", Color) = (0.8, 0.98, 1, 1)
        _Opacity("Opacity", Range(0, 1)) = 0.94
        _Emission("Ripple Emission", Range(0, 4)) = 0.25
        [Header(Mapping)]
        [Enum(Object_Triplanar,0,World_Triplanar,1,Mesh_UV,2)] _Mapping("Mapping", Float) = 0
        _TileSize("World Tile Size (meters)", Float) = 1.8
        _TriplanarSharpness("Triplanar Blend Sharpness", Range(1, 12)) = 4
        _UVTiling("UV Tiling X Y", Vector) = (4, 4, 0, 0)
        _PatternOffset("Pattern Offset X Y Z", Vector) = (0, 0, 0, 0)
        [Header(Calm Flow)]
        _FlowDirection("Flow Direction X Y Z", Vector) = (1, 0, 0.3, 0)
        _FlowSpeed("Flow Speed (meters per second)", Range(0, 3)) = 0.15
        _RippleSpeed("Ripple Evolution Speed", Range(0, 1)) = 0.08
        _Distortion("Ripple Distortion", Range(0, 2)) = 0.45
        _RippleWidth("Ripple Line Width", Range(0.005, 0.2)) = 0.035
        _RippleStrength("Ripple Strength", Range(0, 1)) = 0.65
        [Header(Depth and Foam)]
        [Toggle] _UseDepth("Use Scene Depth", Float) = 1
        _DepthRange("Deep Color Depth (meters)", Float) = 2
        _FoamWidth("Intersection Foam Width (meters)", Range(0.01, 2)) = 0.08
        _FoamStrength("Intersection Foam Strength", Range(0, 1)) = 0.6
        _IntersectionFade("Intersection Fade (meters)", Range(0.001, 1)) = 0.025
        [Header(Highlights)]
        _RimStrength("Fresnel Highlight Strength", Range(0, 1)) = 0.22
        _RimPower("Fresnel Power", Range(1, 10)) = 4
        _SpecularStrength("Stylized Specular Strength", Range(0, 2)) = 0.2
        _SpecularPower("Stylized Specular Power", Range(8, 256)) = 80
        _HighlightDirection("Highlight Direction X Y Z", Vector) = (0.3, 1, 0.4, 0)
        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Face Culling", Float) = 2
        _DetailFadeStart("Detail Fade Start (meters)", Float) = 80
        _DetailFadeEnd("Detail Fade End (meters)", Float) = 300
        _AnimationSpeed("Animation Speed", Range(0, 3)) = 1
        _ManualTime("Manual Time (seconds, -1 automatic)", Float) = -1
        [PerRendererData] _InstanceData("Instance XYZ Offset W Time Phase", Vector) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "StylizedWater"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _ShallowColor, _DeepColor, _RippleColor;
                float4 _UVTiling, _PatternOffset, _FlowDirection, _HighlightDirection;
                float _Opacity, _Emission, _Mapping, _TileSize, _TriplanarSharpness;
                float _FlowSpeed, _RippleSpeed, _Distortion, _RippleWidth, _RippleStrength;
                float _UseDepth, _DepthRange, _FoamWidth, _FoamStrength, _IntersectionFade;
                float _RimStrength, _RimPower, _SpecularStrength, _SpecularPower, _Cull;
                float _DetailFadeStart, _DetailFadeEnd, _AnimationSpeed, _ManualTime;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(WaterInstances)
                UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceData)
            UNITY_INSTANCING_BUFFER_END(WaterInstances)
            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 mappingPosition : TEXCOORD2;
                float3 mappingNormal : TEXCOORD3;
                float2 uv : TEXCOORD4;
                float eyeDepth : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            float Hash(float2 p)
            {
                p = p - floor(p / 16.0) * 16.0;
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), f.x), f.y);
            }
            float Ripple(float2 p, float2 flow, float time)
            {
                float warp = Noise(p + time * _RippleSpeed) - 0.5;
                float first = Noise(p + flow + warp * _Distortion);
                float second = Noise(p * 2.0 - flow * 0.6 - warp * _Distortion);
                float field = first * 0.7 + second * 0.3;
                float width = max(fwidth(field), 0.001);
                float contourDistance = abs(field - 0.5);
                return 1.0 - smoothstep(_RippleWidth, _RippleWidth + width, contourDistance);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.eyeDepth = -TransformWorldToView(output.positionWS).z;
                float3 objectScale = float3(length(GetObjectToWorldMatrix()._m00_m10_m20),
                    length(GetObjectToWorldMatrix()._m01_m11_m21), length(GetObjectToWorldMatrix()._m02_m12_m22));
                output.mappingPosition = _Mapping < 0.5 ? input.positionOS.xyz * objectScale : output.positionWS;
                output.mappingNormal = _Mapping < 0.5 ? normalize(input.normalOS / max(objectScale, 0.0001)) : output.normalWS;
                output.uv = input.uv;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 instance = UNITY_ACCESS_INSTANCED_PROP(WaterInstances, _InstanceData);
                float time = (_ManualTime >= 0 ? _ManualTime : _Time.y) * _AnimationSpeed + instance.w;
                float tileSize = max(abs(_TileSize), 0.001);
                float3 p = (input.mappingPosition + _PatternOffset.xyz) / tileSize + instance.xyz;
                float3 direction = _FlowDirection.xyz / max(length(_FlowDirection.xyz), 0.001);
                float3 flow = direction * time * _FlowSpeed / tileSize;
                float ripple;
                if (_Mapping > 1.5)
                    ripple = Ripple(input.uv * _UVTiling.xy + _PatternOffset.xy, flow.xz, time);
                else
                {
                    float3 weights = pow(abs(normalize(input.mappingNormal)), _TriplanarSharpness);
                    weights /= max(weights.x + weights.y + weights.z, 0.0001);
                    ripple = Ripple(p.zy, flow.zy, time) * weights.x
                        + Ripple(p.xz, flow.xz, time) * weights.y
                        + Ripple(p.xy, flow.xy, time) * weights.z;
                }
                float distanceToCamera = distance(input.positionWS, GetCameraPositionWS());
                float detail = 1.0 - smoothstep(_DetailFadeStart, max(_DetailFadeEnd, _DetailFadeStart + 0.01), distanceToCamera);
                ripple *= detail * _RippleStrength;
                float3 normal = normalize(input.normalWS);
                float3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        rawDepth = 1.0 - rawDepth;
                    #endif
                    sceneDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                float depthDelta = max(sceneDepth - input.eyeDepth, 0.0);
                float projection = max(abs(dot(view, -GetViewForwardDir())), 0.1);
                float thickness = depthDelta * abs(dot(normal, view)) / projection;
                float depthMix = saturate(thickness / max(_DepthRange, 0.001)) * saturate(_UseDepth);
                float foam = (1.0 - smoothstep(0.0, max(_FoamWidth, 0.001), thickness)) * _FoamStrength * saturate(_UseDepth);
                foam *= 0.6 + ripple * 0.4;
                float rim = pow(1.0 - saturate(abs(dot(normal, view))), _RimPower) * _RimStrength;
                float3 halfDirection = normalize(normalize(_HighlightDirection.xyz + 0.0001) + view);
                float specular = pow(saturate(dot(normal, halfDirection)), _SpecularPower) * _SpecularStrength;
                float highlight = saturate(ripple + foam + rim);
                float3 color = lerp(lerp(_ShallowColor.rgb, _DeepColor.rgb, depthMix), _RippleColor.rgb, highlight);
                color += _RippleColor.rgb * (ripple * _Emission + specular);
                float softFade = lerp(1.0, saturate(depthDelta / max(_IntersectionFade, 0.001)), saturate(_UseDepth));
                float alpha = _Opacity * softFade;
                return half4(color * alpha, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
