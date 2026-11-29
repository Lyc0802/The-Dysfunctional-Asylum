// 棋盤格地板：用世界座標 XZ 算格子，不需要 UV。邊緣有反鋸齒，VR 遠處不會閃。
Shader "Art Shader/Hospital/World Checker Floor"
{
    Properties
    {
        _ColorA ("Tile Color A (淺色)", Color) = (0.95, 0.95, 0.93, 1)
        _ColorB ("Tile Color B (深色)", Color) = (0.51, 0.65, 0.67, 1)
        _CellSize ("Tile Size 每格大小 (公尺)", Float) = 1.875
        _Offset ("Grid Offset 格線位移 (X, Z)", Vector) = (0, 0, 0, 0)
        _Smoothness ("Smoothness 光滑度", Range(0, 1)) = 0.65
        _Metallic ("Metallic", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _ColorA;
        half4 _ColorB;
        float _CellSize;
        float4 _Offset;
        half _Smoothness;
        half _Metallic;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            float2 p = (positionWS.xz - _Offset.xy) / max(_CellSize, 0.001);
            // 有濾波的棋盤格（box-filtered checker）：遠處自動混成平均色，不會出現摩爾紋
            float2 w = max(fwidth(p), 1e-4);
            float2 i = 2.0 * (abs(frac((p - 0.5 * w) * 0.5) - 0.5) - abs(frac((p + 0.5 * w) * 0.5) - 0.5)) / w;
            half t = saturate(0.5 - 0.5 * i.x * i.y);
            albedo = lerp(_ColorA.rgb, _ColorB.rgb, t);
            emission = 0;
            alpha = 1;
            smoothness = _Smoothness;
            metallic = _Metallic;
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
