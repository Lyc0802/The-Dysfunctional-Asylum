// 會閃爍的發光材質（壞掉的燈管、螢幕、LED）。每個位置閃的節奏不一樣。只會讓發光面閃，真的 Light 元件不會跟著閃。
Shader "Art Shader/Hospital Dirty/Flicker Emissive"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission 發光顏色 (HDR)", Color) = (2, 2, 2, 1)
        _FlickerAmount ("Flicker Amount 熄滅頻率 (0 = 不閃)", Range(0, 1)) = 0.3
        _FlickerSpeed ("Flicker Speed 閃爍速度", Float) = 6
        _MinBrightness ("Min Brightness 熄滅時亮度", Range(0, 1)) = 0.08
        _Buzz ("Buzz 細微抖動", Range(0, 1)) = 0.15
        _Scanlines ("Scanlines 掃描線 (螢幕用)", Range(0, 1)) = 0
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PHD_Noise.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half4 _EmissionColor;
        half _FlickerAmount;
        float _FlickerSpeed;
        half _MinBrightness;
        half _Buzz;
        half _Scanlines;
        half _Smoothness;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            // 用所在位置（每 3 公尺一格）當種子，每盞燈閃法不同；靜態合併後也有效
            float seed = PHD_Hash21(floor(positionWS.xz / 3.0)) * 100.0;
            float t = _Time.y * _FlickerSpeed + seed;
            float n = PHD_Noise1(t);
            half off = step(n, _FlickerAmount * 0.6) * step(0.001, _FlickerAmount);
            half buzz = 1.0 - _Buzz * PHD_Noise1(_Time.y * 60.0 + seed);
            half k = lerp(1.0, _MinBrightness, off) * buzz;
            half scan = 1.0 - _Scanlines * 0.5 * (0.5 + 0.5 * sin(positionWS.y * 400.0 - _Time.y * 20.0));
            albedo = _BaseColor.rgb;
            emission = _EmissionColor.rgb * k * scan;
            alpha = 1;
            smoothness = _Smoothness;
            metallic = 0;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_ForwardVert
            #pragma fragment PH_ForwardFrag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #define PH_PASS_FORWARD
            #include "PH_Common.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_ShadowVert
            #pragma fragment PH_ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #define PH_PASS_SHADOW
            #include "PH_Common.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            Cull Back
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_DepthVert
            #pragma fragment PH_DepthFrag
            #pragma multi_compile_instancing
            #define PH_PASS_DEPTH
            #include "PH_Common.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex PH_DepthVert
            #pragma fragment PH_DepthNormalsFrag
            #pragma multi_compile_instancing
            #define PH_PASS_DEPTHNORMALS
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
