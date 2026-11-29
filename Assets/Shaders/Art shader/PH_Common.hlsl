// PH_Common.hlsl  —  精神病院場景共用的 URP 光照程式碼（Unity 6 / URP 17，Quest 友善）
// 用法：在 .shader 的 HLSLINCLUDE 裡先宣告 CBUFFER 和下面這個函式，再在每個 Pass 裡
//       #define 一個 PH_PASS_xxx 然後 #include "PH_Common.hlsl"
//
// void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
//                 out half alpha, out half smoothness, out half metallic);
//
// 所有圖案都用世界座標算，所以模型不需要 UV。

#ifndef PH_COMMON_INCLUDED
#define PH_COMMON_INCLUDED

// ---------------------------------------------------------------- Forward
#if defined(PH_PASS_FORWARD)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

struct PH_Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    float2 uv1        : TEXCOORD1;   // 光照貼圖 UV（Generate Lightmap UVs）
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct PH_Varyings
{
    float4 positionCS  : SV_POSITION;
    float3 positionWS  : TEXCOORD0;
    half3  normalWS    : TEXCOORD1;
    float2 lightmapUV  : TEXCOORD2;
    half4  fogAndVertexLight : TEXCOORD3;   // x = fog, yzw = 頂點光
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

PH_Varyings PH_ForwardVert(PH_Attributes input)
{
    PH_Varyings o = (PH_Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

    VertexPositionInputs p = GetVertexPositionInputs(input.positionOS.xyz);
    o.positionCS = p.positionCS;
    o.positionWS = p.positionWS;
    o.normalWS   = TransformObjectToWorldNormal(input.normalOS);
    o.lightmapUV = input.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
    o.fogAndVertexLight.x = ComputeFogFactor(p.positionCS.z);
#if defined(_ADDITIONAL_LIGHTS_VERTEX)
    o.fogAndVertexLight.yzw = VertexLighting(p.positionWS, o.normalWS);
#endif
    return o;
}

half4 PH_ForwardFrag(PH_Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half3 albedo, emission; half alpha, smoothness, metallic;
    PH_Surface(input.positionWS, albedo, emission, alpha, smoothness, metallic);

    float3 n = normalize((float3)input.normalWS);

    InputData d = (InputData)0;
    d.positionWS = input.positionWS;
    d.positionCS = input.positionCS;
    d.normalWS = n;
    d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    d.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    d.fogCoord = input.fogAndVertexLight.x;
    d.vertexLighting = input.fogAndVertexLight.yzw;
    d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
#if defined(LIGHTMAP_ON)
    d.bakedGI = SampleLightmap(input.lightmapUV, n);
#else
    d.bakedGI = SampleSH(n);
#endif
    d.shadowMask = SAMPLE_SHADOWMASK(input.lightmapUV);

    SurfaceData s = (SurfaceData)0;
    s.albedo = albedo;
    s.metallic = metallic;
    s.smoothness = smoothness;
    s.specular = half3(0, 0, 0);
    s.normalTS = half3(0, 0, 1);
    s.occlusion = 1;
    s.emission = emission;
    s.alpha = alpha;

    half4 c = UniversalFragmentPBR(d, s);
    c.rgb = MixFog(c.rgb, d.fogCoord);
    return c;
}
#endif // PH_PASS_FORWARD

// ---------------------------------------------------------------- ShadowCaster
#if defined(PH_PASS_SHADOW)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float3 _LightDirection;
float3 _LightPosition;

struct PH_ShadowAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct PH_ShadowVaryings
{
    float4 positionCS : SV_POSITION;
};

PH_ShadowVaryings PH_ShadowVert(PH_ShadowAttributes input)
{
    PH_ShadowVaryings o;
    UNITY_SETUP_INSTANCE_ID(input);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS   = TransformObjectToWorldNormal(input.normalOS);
#if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
    float3 lightDirWS = normalize(_LightPosition - positionWS);
#else
    float3 lightDirWS = _LightDirection;
#endif
    o.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirWS));
#if UNITY_REVERSED_Z
    o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
#else
    o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return o;
}

half4 PH_ShadowFrag(PH_ShadowVaryings input) : SV_Target { return 0; }
#endif // PH_PASS_SHADOW

// ---------------------------------------------------------------- DepthOnly / DepthNormals
#if defined(PH_PASS_DEPTH) || defined(PH_PASS_DEPTHNORMALS)
struct PH_DepthAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS   : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct PH_DepthVaryings
{
    float4 positionCS : SV_POSITION;
    half3  normalWS   : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

PH_DepthVaryings PH_DepthVert(PH_DepthAttributes input)
{
    PH_DepthVaryings o = (PH_DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
    o.normalWS = TransformObjectToWorldNormal(input.normalOS);
    return o;
}

#if defined(PH_PASS_DEPTH)
half PH_DepthFrag(PH_DepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    return input.positionCS.z;
}
#else
half4 PH_DepthNormalsFrag(PH_DepthVaryings input) : SV_Target
{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    return half4(normalize((float3)input.normalWS), 0.0);
}
#endif
#endif // PH_PASS_DEPTH || PH_PASS_DEPTHNORMALS

// ---------------------------------------------------------------- Meta（烘焙光照貼圖用）
#if defined(PH_PASS_META)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

struct PH_MetaAttributes
{
    float4 positionOS : POSITION;
    float2 uv1        : TEXCOORD1;
    float2 uv2        : TEXCOORD2;
};

struct PH_MetaVaryings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
};

PH_MetaVaryings PH_MetaVert(PH_MetaAttributes input)
{
    PH_MetaVaryings o;
    o.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2,
                                           unity_LightmapST, unity_DynamicLightmapST);
    o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
    return o;
}

half4 PH_MetaFrag(PH_MetaVaryings input) : SV_Target
{
    half3 albedo, emission; half alpha, smoothness, metallic;
    PH_Surface(input.positionWS, albedo, emission, alpha, smoothness, metallic);
    UnityMetaInput m = (UnityMetaInput)0;
    m.Albedo = albedo * alpha;
    m.Emission = emission;
    return UnityMetaFragment(m);
}
#endif // PH_PASS_META

#endif // PH_COMMON_INCLUDED
