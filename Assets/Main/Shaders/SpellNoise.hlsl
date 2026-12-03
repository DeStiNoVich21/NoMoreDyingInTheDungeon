#ifndef SPELL_NOISE_INCLUDED
#define SPELL_NOISE_INCLUDED

float3 SpellHash33(float3 p)
{
    p = float3(dot(p, float3(127.1, 311.7, 74.7)),
               dot(p, float3(269.5, 183.3, 246.1)),
               dot(p, float3(113.5, 271.9, 124.6)));
    return frac(sin(p) * 43758.5453123);
}

float SpellValueNoise(float3 p)
{
    float3 i = floor(p);
    float3 f = frac(p);
    float3 u = f * f * (3.0 - 2.0 * f);

    float n000 = SpellHash33(i + float3(0, 0, 0)).x;
    float n100 = SpellHash33(i + float3(1, 0, 0)).x;
    float n010 = SpellHash33(i + float3(0, 1, 0)).x;
    float n110 = SpellHash33(i + float3(1, 1, 0)).x;
    float n001 = SpellHash33(i + float3(0, 0, 1)).x;
    float n101 = SpellHash33(i + float3(1, 0, 1)).x;
    float n011 = SpellHash33(i + float3(0, 1, 1)).x;
    float n111 = SpellHash33(i + float3(1, 1, 1)).x;

    float x00 = lerp(n000, n100, u.x);
    float x10 = lerp(n010, n110, u.x);
    float x01 = lerp(n001, n101, u.x);
    float x11 = lerp(n011, n111, u.x);
    return lerp(lerp(x00, x10, u.y), lerp(x01, x11, u.y), u.z);
}

float SpellFbm(float3 p, int octaves)
{
    float sum = 0.0;
    float amplitude = 0.5;
    for (int o = 0; o < octaves; o++)
    {
        sum += SpellValueNoise(p) * amplitude;
        p = p * 2.03 + 17.1;
        amplitude *= 0.5;
    }
    return sum;
}

float2 SpellVoronoi(float3 p, float time)
{
    float3 cell = floor(p);
    float3 local = frac(p);
    float f1 = 8.0;
    float f2 = 8.0;
    for (int z = -1; z <= 1; z++)
    for (int y = -1; y <= 1; y++)
    for (int x = -1; x <= 1; x++)
    {
        float3 offset = float3(x, y, z);
        float3 h = SpellHash33(cell + offset);
        float3 jitter = 0.5 + 0.4 * sin(time + 6.2831 * h);
        float d = length(offset + jitter - local);
        if (d < f1)
        {
            f2 = f1;
            f1 = d;
        }
        else if (d < f2)
        {
            f2 = d;
        }
    }
    return float2(f1, f2);
}

#endif
