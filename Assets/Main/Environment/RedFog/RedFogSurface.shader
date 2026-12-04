Shader "Game/Environment/Red Fog Surface"
{
    Properties
    {
        _DeepColor("Deep Color", Color) = (0.16, 0.005, 0.015, 1)
        _CloudColor("Cloud Color", Color) = (0.65, 0.025, 0.045, 1)
        _NoiseScale("Cloud Scale", Range(0.01, 1)) = 0.06
        _Flow("Flow X Z", Vector) = (0.035, 0.02, 0, 0)
        _Opacity("Opacity", Range(0, 1)) = 0.8
        _Contrast("Cloud Contrast", Range(0.1, 4)) = 0.85
        _DepthFade("Intersection Softness", Range(0.01, 10)) = 1.5
        _DistanceHaze("Distance Haze", Range(10, 2000)) = 1500
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "RedFog"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _CloudColor;
                float4 _Flow;
                float _NoiseScale;
                float _Opacity;
                float _Contrast;
                float _DepthFade;
                float _DistanceHaze;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float eyeDepth : TEXCOORD1;
            };
            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }
            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1.0), f.x), f.y);
            }
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.eyeDepth = -TransformWorldToView(output.positionWS).z;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.positionWS.xz * _NoiseScale;
                float2 flow = _Time.y * _Flow.xy;
                float cloud = Noise(uv + flow) * 0.58;
                cloud += Noise(uv * 2.03 - flow * 0.7) * 0.28;
                cloud += Noise(uv * 4.07 + flow * 0.4) * 0.14;
                cloud = saturate((cloud - 0.5) * _Contrast + 0.5);
                float haze = saturate(distance(input.positionWS.xz, _WorldSpaceCameraPos.xz) / _DistanceHaze);
                cloud = lerp(cloud, 0.5, smoothstep(0.25, 1.0, haze));
                float rawDepth = SampleSceneDepth(GetNormalizedScreenSpaceUV(input.positionCS));
                float sceneDepth = LinearEyeDepth(rawDepth, _ZBufferParams);
                if (unity_OrthoParams.w > 0.5)
                {
                    #if UNITY_REVERSED_Z
                        rawDepth = 1.0 - rawDepth;
                    #endif
                    sceneDepth = lerp(_ProjectionParams.y, _ProjectionParams.z, rawDepth);
                }
                float fade = saturate((sceneDepth - input.eyeDepth) / max(_DepthFade, 0.001));
                return half4(lerp(_DeepColor.rgb, _CloudColor.rgb, cloud),
                    _Opacity * lerp(0.35, 1.0, cloud) * fade);
            }
            ENDHLSL
        }
    }
}
