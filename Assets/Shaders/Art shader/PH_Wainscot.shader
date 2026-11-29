// 醫院護牆板：依世界座標高度（Y）分上下兩色，中間一條色帶。不需要 UV。
Shader "Art Shader/Hospital/Wainscot Wall"
{
    Properties
    {
        _UpperColor ("Upper Color 上半部", Color) = (0.94, 0.95, 0.92, 1)
        _LowerColor ("Lower Color 下半部護牆", Color) = (0.77, 0.87, 0.82, 1)
        _StripeColor ("Stripe Color 色帶", Color) = (0.49, 0.65, 0.67, 1)
        _WainscotHeight ("Wainscot Height 護牆頂端高度 (世界 Y, 公尺)", Float) = 4.3
        _StripeWidth ("Stripe Width 色帶寬 (公尺)", Float) = 0.24
        _UpperSmoothness ("Upper Smoothness", Range(0, 1)) = 0.4
        _LowerSmoothness ("Lower Smoothness (亮光漆)", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _UpperColor;
        half4 _LowerColor;
        half4 _StripeColor;
        float _WainscotHeight;
        float _StripeWidth;
        half _UpperSmoothness;
        half _LowerSmoothness;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            float y = positionWS.y;
            float aa = max(fwidth(y), 1e-4);
            half above   = smoothstep(_WainscotHeight - aa, _WainscotHeight + aa, y);
            half inBand  = above * (1.0 - smoothstep(_WainscotHeight + _StripeWidth - aa, _WainscotHeight + _StripeWidth + aa, y));
            albedo = lerp(_LowerColor.rgb, _UpperColor.rgb, above);
            albedo = lerp(albedo, _StripeColor.rgb, inBand);
            emission = 0;
            alpha = 1;
            smoothness = lerp(_LowerSmoothness, _UpperSmoothness, above);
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
