Shader "PostProcess/RadialBlur"
{
    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    // Используем макрос Blit для совместимости с Unity 6
    #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

    float _BlurSamples;
    float _BlurStrength;
    float2 _BlurCenter;

    half4 Frag(Varyings input) : SV_Target
    {
        float2 uv = input.texcoord;
        float2 dir = uv - _BlurCenter;
        float4 color = 0;

        for (int i = 0; i < (int)_BlurSamples; i++)
        {
            // Смещаем UV к центру с каждой итерацией
            float scale = 1.0 - _BlurStrength * (i / _BlurSamples);
            color += SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, _BlurCenter + dir * scale);
        }

        return color / _BlurSamples;
    }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline" = "UniversalPipeline"}
        LOD 100
        ZTest Always ZWrite Off Cull Off

        Pass
        {
            Name "RadialBlurPass"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDHLSL
        }
    }
}
