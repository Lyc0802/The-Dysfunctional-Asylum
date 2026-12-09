Shader "Asylum/Vent Fire Particles"
{
    Properties { _BaseColor ("Tint", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
            CBUFFER_END
            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float phase : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.phase = dot(world.xz, float2(2.7, 1.3));
                output.color = input.color * _BaseColor;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float y = saturate(input.uv.y);
                float sway = sin(y * 11 + _Time.y * 7 + input.phase) * .10 * y;
                float width = max(.025, .47 * (1 - y));
                float core = 1 - smoothstep(width * .35, width, abs(input.uv.x - .5 + sway));
                float fade = smoothstep(0, .08, y) * (1 - smoothstep(.7, 1, y));
                float flicker = .8 + .2 * sin(y * 21 - _Time.y * 9 + input.phase);
                return half4(input.color.rgb * 1.8, input.color.a * core * fade * flicker);
            }
            ENDHLSL
        }
    }
}
