Shader "RainGarden/TitleInk"
{
    Properties { [PerRendererData] _MainTex("Glyph or plate",2D)="white" {} }
    SubShader {
        Tags { "Queue"="Transparent+20" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
        Pass {
            // Keep the canvas at its stereo distance, clear of nearby leaves and glow.
            ZTest Always ZWrite Off Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Attributes {
                float3 positionOS:POSITION;
                half4 color:COLOR;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings {
                float4 positionCS:SV_POSITION;
                half4 color:COLOR;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings vert(Attributes v){
                Varyings o=(Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS=TransformObjectToHClip(v.positionOS);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target{
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                // Negative UVs mark solid vector art, independent of the dynamic font atlas.
                half a=i.color.a*(i.uv.x<0?1.0h:SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a);
                return half4(i.color.rgb*a,a);
            }
            ENDHLSL
        }
    }
}
