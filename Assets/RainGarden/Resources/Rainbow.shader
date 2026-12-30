Shader "RainGarden/Rainbow"
{
 Properties {
    _Progress("Unfurl",Range(0,1))=0
    _Alpha("Radiance",Range(0,1))=0
    _MistTime("Mist drift",Float)=0
 }
 SubShader {
    Tags { "Queue"="Transparent+8" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
    Pass {
        ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        HLSLPROGRAM
        #pragma target 3.0
        #pragma vertex vert
        #pragma fragment frag
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Progress, _Alpha, _MistTime;
        CBUFFER_END
        struct Attributes {
            float3 positionOS:POSITION;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        struct Varyings {
            float4 positionCS:SV_POSITION;
            float2 uv:TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };
        Varyings vert(Attributes a){
            Varyings o=(Varyings)0;
            UNITY_SETUP_INSTANCE_ID(a);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            o.positionCS=TransformObjectToHClip(a.positionOS);
            o.uv=a.uv;
            return o;
        }
        float gaussian(float x){return exp2(-x*x);}
        // Overlapping wavelength envelopes run in opposite directions across the two bows.
        half3 spectrum(float x){
            float red=gaussian((x-.92)*5.1)+.48*gaussian((x-.03)*8);
            float green=gaussian((x-.54)*4.6)+.34*gaussian((x-.74)*8);
            float blue=gaussian((x-.20)*4.5)+.31*gaussian((x-.38)*8);
            return half3(red,green,blue)+.045;
        }
        half4 frag(Varyings i):SV_Target{
            UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
            float x=i.uv.x,y=i.uv.y;
            float t=.87*_MistTime;
            // Mist travels along the arch only. Radial falloff stays monotonic.
            float haze=sin(29*x+t+1.2*sin(8*x-t))+.44*cos(57*x-t);
            float feet=smoothstep(0,.14,x)*(1-smoothstep(.86,1,x));
            float reach=1.11*sqrt(saturate(_Progress));
            float front=1-smoothstep(reach-.11,reach,abs(2*x-1));
            // UV.y grows outward. Violet is inside the primary and outside
            // the reversed secondary. Only the two Gaussian tails enter the gap.
            float primary=(y-.18)/.32;
            float secondary=(.89-y)/.19;
            float p=gaussian(2.28*(primary-.5));
            float s=.31*gaussian(2.22*(secondary-.5));
            float weight=p+s;
            half3 light=(p*spectrum(primary)+s*spectrum(secondary))/max(.0001,weight);
            // Alpha-composited pigment survives the white roof of the greenhouse.
            // Only a very narrow pearl edge follows the emergence front.
            float delta=abs(abs(2*x-1)-reach+.071);
            half rim=1-smoothstep(.002,.034,delta);
            light=lerp(light,half3(1,.91,.73),.51*rim+.047);
            float alpha=_Alpha*front*feet*weight*(.46+.027*haze+.24*rim);
            return half4(light,saturate(alpha));
        }
        ENDHLSL
    }
 }
}
