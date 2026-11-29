// 髒污版玻璃：一塊一塊的手印和灰塵，髒的地方比較不透明、反光比較霧。
Shader "Art Shader/Hospital Dirty/Dirty Glass"
{
    Properties
    {
        _BaseColor ("Tint 顏色", Color) = (0.36, 0.38, 0.36, 1)
        _Opacity ("Opacity 乾淨處不透明度", Range(0, 1)) = 0.4
        _DirtColor ("Dirt 髒污顏色", Color) = (0.42, 0.38, 0.3, 1)
        _DirtAmount ("Dirt Amount 髒污量", Range(0, 1)) = 0.6
        _DirtScale ("Dirt Scale 髒污大小 (公尺)", Float) = 0.8
        _Smoothness ("Smoothness 光滑度", Range(0, 1)) = 0.9
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PHD_Noise.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Opacity;
        half4 _DirtColor;
        half _DirtAmount;
        float _DirtScale;
        half _Smoothness;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            float2 uv = PHD_WallUV(positionWS) / max(_DirtScale, 0.01);
            float n = PHD_Fbm2(uv);
            half d = smoothstep(1.0 - _DirtAmount, 1.0 - _DirtAmount + 0.4, n);
            // 由下往上的雨痕狀髒污
            d = saturate(d + PHD_Noise1(uv.x * 4.0) * 0.25 * _DirtAmount);
            albedo = lerp(_BaseColor.rgb, _DirtColor.rgb, d);
            emission = 0;
            alpha = lerp(_Opacity, 0.85, d);
            smoothness = lerp(_Smoothness, 0.35, d);
            metallic = 0;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_ForwardVert
            #pragma fragment PH_ForwardFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            // 預乘 alpha：反光不會跟著透明度變淡，看起來像真的玻璃
            #define _ALPHAPREMULTIPLY_ON 1
            #define PH_PASS_FORWARD
            #include "PH_Common.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_MetaVert
            #pragma fragment PH_MetaFrag
            #define PH_PASS_META
            #include "PH_Common.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
