// PHD_Noise.hlsl  —  髒污版用的便宜雜訊（值雜訊，Quest 友善）。全部用世界座標，不需要 UV。
#ifndef PHD_NOISE_INCLUDED
#define PHD_NOISE_INCLUDED

float PHD_Hash21(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float PHD_Noise2(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    float a = PHD_Hash21(i);
    float b = PHD_Hash21(i + float2(1, 0));
    float c = PHD_Hash21(i + float2(0, 1));
    float d = PHD_Hash21(i + float2(1, 1));
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}

// 3 層分形雜訊，回傳約 0..1
float PHD_Fbm2(float2 p)
{
    float v = 0.5 * PHD_Noise2(p);
    v += 0.25 * PHD_Noise2(p * 2.03 + 17.1);
    v += 0.125 * PHD_Noise2(p * 4.01 + 41.7);
    return v / 0.875;
}

float PHD_Noise1(float x)
{
    float i = floor(x);
    float f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(PHD_Hash21(float2(i, 7.13)), PHD_Hash21(float2(i + 1.0, 7.13)), f);
}

// 牆面用的 2D 座標：沿牆方向（x+z）和高度（y），東西向、南北向、斜牆都能用
float2 PHD_WallUV(float3 positionWS)
{
    return float2(positionWS.x + positionWS.z, positionWS.y);
}

#endif
