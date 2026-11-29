// 髒污版護牆板牆面：發黃的漆、牆腳污垢、從上面流下來的水漬鏽痕、霉斑、剝落露出水泥、暗紅污痕。世界座標，不需要 UV。
Shader "Art Shader/Hospital Dirty/Dirty Wainscot Wall"
{
    Properties
    {
        _UpperColor ("Upper Color 上半部 (發黃)", Color) = (0.78, 0.76, 0.66, 1)
        _LowerColor ("Lower Color 下半部護牆 (褪色綠)", Color) = (0.52, 0.6, 0.53, 1)
        _StripeColor ("Stripe Color 色帶", Color) = (0.3, 0.38, 0.38, 1)
        _WainscotHeight ("Wainscot Height 護牆頂端高度 (世界 Y)", Float) = 4.3
        _StripeWidth ("Stripe Width 色帶寬 (公尺)", Float) = 0.24
        _FloorHeight ("Floor Height 地板高度 (世界 Y)", Float) = 1
        _GrimeColor ("Grime 牆腳污垢顏色", Color) = (0.2, 0.17, 0.12, 1)
        _GrimeHeight ("Grime Height 牆腳污垢高度 (公尺)", Float) = 2.5
        _StreakColor ("Streak 水漬鏽痕顏色", Color) = (0.38, 0.27, 0.16, 1)
        _StreakAmount ("Streak Amount 水漬量", Range(0, 1)) = 0.5
        _StreakTop ("Streak Top 水漬起點 (世界 Y)", Float) = 21
        _StreakLength ("Streak Length 水漬長度 (公尺)", Float) = 12
        _MoldColor ("Mold 霉斑顏色", Color) = (0.1, 0.12, 0.08, 1)
        _MoldAmount ("Mold Amount 霉斑量", Range(0, 1)) = 0.35
        _PeelColor ("Peel 剝落水泥色", Color) = (0.48, 0.47, 0.44, 1)
        _PeelAmount ("Peel Amount 剝落量", Range(0, 1)) = 0.3
        _StainColor ("Stain 暗紅污痕", Color) = (0.3, 0.06, 0.04, 1)
        _StainAmount ("Stain Amount 暗紅污痕量 (0 = 不要)", Range(0, 1)) = 0.15
        _Smoothness ("Smoothness 光滑度", Range(0, 1)) = 0.3
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PHD_Noise.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _UpperColor;
        half4 _LowerColor;
        half4 _StripeColor;
        float _WainscotHeight;
        float _StripeWidth;
        float _FloorHeight;
        half4 _GrimeColor;
        float _GrimeHeight;
        half4 _StreakColor;
        half _StreakAmount;
        float _StreakTop;
        float _StreakLength;
        half4 _MoldColor;
        half _MoldAmount;
        half4 _PeelColor;
        half _PeelAmount;
        half4 _StainColor;
        half _StainAmount;
        half _Smoothness;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            float2 uv = PHD_WallUV(positionWS);
            float y = positionWS.y;
            float aa = max(fwidth(y), 1e-4);

            // 原本的護牆板
            half above  = smoothstep(_WainscotHeight - aa, _WainscotHeight + aa, y);
            half inBand = above * (1.0 - smoothstep(_WainscotHeight + _StripeWidth - aa, _WainscotHeight + _StripeWidth + aa, y));
            half3 c = lerp(_LowerColor.rgb, _UpperColor.rgb, above);
            c = lerp(c, _StripeColor.rgb, inBand);
            half wet = 0;

            // 漆面不均勻
            float big = PHD_Fbm2(uv * 0.35);
            c *= lerp(0.8, 1.05, big);

            // 剝落：露出水泥，邊緣一圈深色
            float pn = PHD_Fbm2(uv * 0.9 + 11.0);
            half peel = smoothstep(1.0 - _PeelAmount * 0.6, 1.0 - _PeelAmount * 0.6 + 0.03, pn);
            half peelEdge = smoothstep(1.0 - _PeelAmount * 0.6 - 0.04, 1.0 - _PeelAmount * 0.6, pn) * (1.0 - peel);
            c = lerp(c, _PeelColor.rgb * lerp(0.75, 1.0, PHD_Noise2(uv * 8.0)), peel);
            c *= 1.0 - peelEdge * 0.45;

            // 從上方往下流的水漬鏽痕（橫向很細、直向拉很長）
            float col = PHD_Noise1(uv.x * 3.0) * 0.6 + PHD_Noise1(uv.x * 11.0 + 5.0) * 0.4;
            float len = _StreakLength * lerp(0.3, 1.0, PHD_Noise1(uv.x * 1.7 + 2.0));
            half fromTop = saturate(1.0 - (_StreakTop - y) / max(len, 0.01));
            half streak = smoothstep(1.0 - _StreakAmount * 0.5, 1.0, col) * fromTop;
            streak *= lerp(0.6, 1.0, PHD_Noise2(float2(uv.x * 6.0, y * 0.4)));
            c = lerp(c, _StreakColor.rgb, saturate(streak * 1.2));
            wet = max(wet, streak);

            // 霉斑：一團一團、邊緣不規則
            float mn = PHD_Fbm2(uv * 0.5 + 73.0) + (PHD_Noise2(uv * 5.0) - 0.5) * 0.15;
            half mold = smoothstep(1.0 - _MoldAmount * 0.55, 1.0 - _MoldAmount * 0.55 + 0.12, mn);
            mold *= lerp(0.5, 1.0, 1.0 - saturate((y - _FloorHeight) / 14.0));   // 越低越多
            c = lerp(c, _MoldColor.rgb, mold * 0.9);
            wet = max(wet, mold * 0.5);

            // 牆腳污垢（高度有起伏）
            float gh = _GrimeHeight * lerp(0.4, 1.0, PHD_Fbm2(float2(uv.x * 0.6, 3.0)));
            half grime = 1.0 - smoothstep(_FloorHeight, _FloorHeight + gh, y);
            c = lerp(c, _GrimeColor.rgb, grime * 0.85);

            // 暗紅污痕：少量、大塊、在人的高度附近
            float sn = PHD_Fbm2(uv * 0.25 + 151.0);
            half human = 1.0 - saturate(abs(y - (_FloorHeight + 3.5)) / 4.0);
            half stain = smoothstep(1.0 - _StainAmount * 0.35, 1.0 - _StainAmount * 0.35 + 0.08, sn) * human;
            stain *= lerp(0.5, 1.0, PHD_Noise2(uv * 4.0 + 9.0));
            c = lerp(c, _StainColor.rgb, stain);

            albedo = c;
            emission = 0;
            alpha = 1;
            smoothness = saturate(_Smoothness * (1.0 - peel) * (1.0 - grime * 0.5) + wet * 0.35);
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
