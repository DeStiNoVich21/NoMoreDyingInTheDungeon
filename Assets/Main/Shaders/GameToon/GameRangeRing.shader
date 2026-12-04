Shader "Game/Range Ring"
{
    Properties
    {
        [HDR] _Color("Ring Color", Color) = (0.5, 0.8, 2, 1)
        _Center("Center (World)", Vector) = (0, 0, 0, 0)
        _Radius("Radius", Float) = 25
        _Width("Line Width (m)", Float) = 0.12
        _MinPixelWidth("Min Line Width (px)", Float) = 1.5
        _InnerGlow("Inner Glow", Range(0, 1)) = 0.25
        _InnerGlowWidth("Inner Glow Width (m)", Float) = 1.5
        _Alpha("Alpha", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+40" "IgnoreProjector" = "True" }

        Pass
        {
            Name "RangeRing"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            ZTest Always
            Blend One One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex RingVertex
            #pragma fragment RingFragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float4 _Center;
                float _Radius;
                float _Width;
                float _MinPixelWidth;
                half _InnerGlow;
                float _InnerGlowWidth;
                half _Alpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings RingVertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 RingFragment(Varyings input) : SV_Target
            {
                if (_Alpha <= 0.001h) discard;
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float raw = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                if (raw <= 0.000001) discard;
            #else
                if (raw >= 0.999999) discard;
                raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
                float3 positionWS = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float d = distance(positionWS, _Center.xyz);
                float width = max(_Width, fwidth(d) * _MinPixelWidth);
                float ring = 1.0 - smoothstep(0.0, width, abs(d - _Radius));
                float inner = d < _Radius ? saturate(1.0 - (_Radius - d) / max(_InnerGlowWidth, 0.001)) * _InnerGlow : 0.0;
                half3 color = _Color.rgb * (ring + inner * inner) * _Alpha;
                return half4(color, 1.0h);
            }
            ENDHLSL
        }
    }
}
