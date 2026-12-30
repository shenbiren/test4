Shader "RainGarden/SpiritOrb"
{
 SubShader {
 Tags { "Queue"="Transparent+6" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
 Pass {
    Cull Back ZWrite Off Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
    HLSLPROGRAM
    #pragma target 3.0
    #pragma vertex vert
    #pragma fragment frag
    #pragma multi_compile_instancing
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
    float4 _OrbPhase;
    CBUFFER_END
    struct In {float3 position:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID};
    struct Varyings {float4 position:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO};
    Varyings vert(In v) {
        Varyings o=(Varyings)0;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        o.world=TransformObjectToWorld(v.position);
        o.normal=TransformObjectToWorldNormal(v.normal);
        o.position=TransformWorldToHClip(o.world);
        return o;
    }
    half4 frag(Varyings i):SV_Target {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
        float3 n=normalize(i.normal);
        float3 view=GetWorldSpaceNormalizeViewDir(i.world);
        half v=saturate(dot(n,view));
        half wave=sin(dot(n,float3(3.1,4.4,2.7))+_OrbPhase.z*2.4)*.5+.5;
        half lobe=saturate(dot(n,normalize(float3(-.36,.74,-.26))));
        half edge=1-smoothstep(.06,.53,v);
        half aura=1-smoothstep(.10,.78,v);
        half heart=smoothstep(.48,1,v);
        half reveal=_OrbPhase.y;
        half3 honey=half3(1.0,.55,.14);
        half3 dawn=lerp(half3(.40,.94,.88),half3(1.0,.53,.82),wave);
        half3 tint=lerp(honey,dawn,.20+.6*aura+.13*wave);
        tint=lerp(tint,half3(1.15,1.06,.83),.88*heart*(1-reveal)+.14*lobe);
        tint+=half3(.57,.36,.18)*edge+.18*lobe*lobe;
        half interior=lerp(.58+.40*heart,.035,reveal);
        half opacity=saturate(interior+.40*edge+.19*aura)*_OrbPhase.x;
        return half4(tint*opacity,opacity);
    }
    ENDHLSL
 }
 }
}
