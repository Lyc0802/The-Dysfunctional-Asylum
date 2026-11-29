// 髒污版棋盤地板：發黃磁磚、黑縫、污漬、積水反光、破掉露出水泥的磁磚。世界座標，不需要 UV。
Shader "Art Shader/Hospital Dirty/Dirty Checker Floor"
{
    Properties
    {
        _ColorA ("Tile Color A (淺色)", Color) = (0.75, 0.73, 0.64, 1)
        _ColorB ("Tile Color B (深色)", Color) = (0.36, 0.46, 0.45, 1)
        _CellSize ("Tile Size 每格大小 (公尺)", Float) = 1.875
        _Offset ("Grid Offset 格線位移 (X, Z)", Vector) = (0, 0, 0, 0)
        _GroutColor ("Grout 磁磚縫顏色", Color) = (0.12, 0.1, 0.08, 1)
        _GroutWidth ("Grout Width 縫寬 (佔一格比例)", Range(0, 0.1)) = 0.025
        _DirtColor ("Dirt 污漬顏色", Color) = (0.24, 0.2, 0.14, 1)
        _DirtAmount ("Dirt Amount 污漬量", Range(0, 1)) = 0.55
        _DirtScale ("Dirt Scale 污漬大小 (公尺)", Float) = 4
        _PuddleAmount ("Puddle Amount 積水量", Range(0, 1)) = 0.3
        _PuddleScale ("Puddle Scale 積水大小 (公尺)", Float) = 9
        _BrokenTiles ("Broken Tiles 破磁磚比例", Range(0, 0.5)) = 0.06
        _ConcreteColor ("Concrete 破洞水泥色", Color) = (0.4, 0.39, 0.36, 1)
        _Smoothness ("Smoothness 光滑度", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "PHD_Noise.hlsl"

        CBUFFER_START(UnityPerMaterial)
        half4 _ColorA;
        half4 _ColorB;
        float _CellSize;
        float4 _Offset;
        half4 _GroutColor;
        half _GroutWidth;
        half4 _DirtColor;
        half _DirtAmount;
        float _DirtScale;
        half _PuddleAmount;
        float _PuddleScale;
        half _BrokenTiles;
        half4 _ConcreteColor;
        half _Smoothness;
        CBUFFER_END

        void PH_Surface(float3 positionWS, out half3 albedo, out half3 emission,
                        out half alpha, out half smoothness, out half metallic)
        {
            float2 wp = positionWS.xz;
            float2 p = (wp - _Offset.xy) / max(_CellSize, 0.001);
            float2 w = max(fwidth(p), 1e-4);
            float2 i = 2.0 * (abs(frac((p - 0.5 * w) * 0.5) - 0.5) - abs(frac((p + 0.5 * w) * 0.5) - 0.5)) / w;
            half t = saturate(0.5 - 0.5 * i.x * i.y);
            half3 c = lerp(_ColorA.rgb, _ColorB.rgb, t);

            // 每塊磁磚色差 + 破掉的磁磚
            float2 cell = floor(p);
            float h = PHD_Hash21(cell + 3.7);
            c *= lerp(0.82, 1.05, PHD_Hash21(cell));
            half broken = step(h, _BrokenTiles);
            c = lerp(c, _ConcreteColor.rgb * lerp(0.7, 1.0, PHD_Noise2(wp * 6.0)), broken);

            // 磁磚縫（遠處自動淡掉，避免閃爍）
            float2 e = abs(frac(p) - 0.5);
            float edge = 0.5 - max(e.x, e.y);
            float gw = _GroutWidth + max(w.x, w.y);
            half grout = (1.0 - smoothstep(_GroutWidth, gw, edge)) * saturate(1.0 - max(w.x, w.y) * 4.0);
            c = lerp(c, _GroutColor.rgb, grout * (1.0 - broken));

            // 大片污漬
            float n = PHD_Fbm2(wp / max(_DirtScale, 0.01));
            half dirt = smoothstep(1.0 - _DirtAmount, 1.0 - _DirtAmount + 0.35, n);
            c = lerp(c, _DirtColor.rgb, dirt * 0.85);

            // 積水：變暗、很亮的反光
            float pn = PHD_Noise2(wp / max(_PuddleScale, 0.01) + 31.0);
            half puddle = smoothstep(1.0 - _PuddleAmount, 1.0 - _PuddleAmount + 0.05, pn);
            c *= lerp(1.0, 0.55, puddle);

            albedo = c;
            emission = 0;
            alpha = 1;
            smoothness = lerp(_Smoothness * (1.0 - dirt * 0.6) * (1.0 - grout), 0.95, puddle);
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
