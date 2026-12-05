Shader "Game/TriggerBand"
{
    Properties
    {
        _MainTex ("Text", 2D) = "black" {}
        _Color ("Text Color", Color) = (0.2, 0.75, 1, 1)
        _BackColor ("Back Color", Color) = (0.02, 0.08, 0.12, 0.55)
        _Speed ("Scroll Speed", Float) = 0.15
        _Glow ("Glow", Range(1, 8)) = 2.5
        _StripeAlpha ("Stripe Alpha", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half4 _BackColor;
                float _Speed;
                half _Glow;
                half _StripeAlpha;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float4 uv : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float scroll = _Time.y * _Speed * input.uv.z;
                float u = input.uv.x + scroll;
                float v = input.uv.y;

                half text = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, float2(u, v)).a;

                float stripe = step(0.5, frac((input.uv.x * input.uv.w + v) * 2.0 - scroll * input.uv.w * 2.0));
                float edge = step(v, 0.07) + step(0.93, v);

                half4 color = _BackColor;
                color.rgb = lerp(color.rgb, _Color.rgb * 0.6, stripe * _StripeAlpha);
                color = lerp(color, half4(_Color.rgb * 1.5, 1), saturate(edge));
                color = lerp(color, half4(_Color.rgb * _Glow, 1), text);

                color.rgb = MixFog(color.rgb, input.fog);
                return color;
            }
            ENDHLSL
        }
    }
}
