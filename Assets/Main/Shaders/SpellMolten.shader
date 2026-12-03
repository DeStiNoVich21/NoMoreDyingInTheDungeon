Shader "Game/Spell Molten"
{
    Properties
    {
        _CrustColor ("Crust Color", Color) = (0.12, 0.06, 0.04, 1)
        [HDR] _LavaColor ("Lava Color", Color) = (4, 1.1, 0.15, 1)
        [HDR] _HotColor ("Hot Core Color", Color) = (6, 4, 1.2, 1)
        _CellScale ("Plate Scale", Float) = 3
        _CrackWidth ("Crack Width", Range(0.01, 0.6)) = 0.18
        _FlowSpeed ("Flow Speed", Float) = 1.5
        _Displace ("Plate Height", Range(0, 0.4)) = 0.12
        _Pulse ("Pulse", Range(0, 1)) = 0.35
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _RimStrength ("Rim Glow", Range(0, 3)) = 1.2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "SpellNoise.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CrustColor;
            half4 _LavaColor;
            half4 _HotColor;
            float _CellScale;
            float _CrackWidth;
            float _FlowSpeed;
            float _Displace;
            float _Pulse;
            float _RimPower;
            float _RimStrength;
        CBUFFER_END

        float CrackMask(float3 positionOS)
        {
            float time = _Time.y * _FlowSpeed;
            float3 p = positionOS * _CellScale + SpellFbm(positionOS * 2.5 + time * 0.2, 2) * 0.8;
            float2 v = SpellVoronoi(p, time);
            return 1.0 - smoothstep(0.0, _CrackWidth, v.y - v.x);
        }

        float3 DisplaceMolten(float3 positionOS, float3 normalOS)
        {
            return positionOS + normalOS * (1.0 - CrackMask(positionOS)) * _Displace;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs positions = GetVertexPositionInputs(DisplaceMolten(input.positionOS.xyz, input.normalOS));
                output.positionCS = positions.positionCS;
                output.positionWS = positions.positionWS;
                output.positionOS = input.positionOS.xyz;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(positions.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float crack = CrackMask(input.positionOS);
                float3 faceted = normalize(cross(ddy(input.positionWS), ddx(input.positionWS)));
                float3 viewDir = normalize(GetWorldSpaceViewDir(input.positionWS));
                float3 smoothNormal = normalize(input.normalWS);

                Light light = GetMainLight();
                half ndl = saturate(dot(faceted, light.direction));
                float grain = SpellFbm(input.positionOS * 12.0, 3);
                half3 crust = _CrustColor.rgb * (0.6 + grain * 0.8);
                half3 crustLit = crust * (light.color * ndl + SampleSH(faceted));

                float pulse = 1.0 + sin(_Time.y * 7.0 + grain * 6.2831) * _Pulse;
                float core = smoothstep(0.55, 1.0, crack);
                half3 lava = lerp(_LavaColor.rgb, _HotColor.rgb, core) * pulse;

                float rim = pow(1.0 - saturate(dot(smoothNormal, viewDir)), _RimPower) * _RimStrength;

                half3 color = lerp(crustLit, lava, crack) + _LavaColor.rgb * rim;
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                return TransformObjectToHClip(DisplaceMolten(input.positionOS.xyz, input.normalOS));
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
