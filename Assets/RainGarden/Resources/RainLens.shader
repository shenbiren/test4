Shader "RainGarden/RainLens"{
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent+5" "RenderType"="Transparent"}
 Pass{
 Cull Back ZWrite Off Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float3 pos:POSITION;float3 n:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct B{float4 pos:SV_POSITION;float3 normal:TEXCOORD0;float3 p:TEXCOORD1;UNITY_VERTEX_OUTPUT_STEREO};
 B vert(A v){
    B o=(B)0;UNITY_SETUP_INSTANCE_ID(v);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float wobble=.016*sin(9.7*_Time.y+v.pos.y*4.2)+.009*sin(13.1*_Time.y+v.pos.x*5.8);
    float3 strain=float3(1-wobble*.5,1+wobble,1-wobble*.5);
    o.normal=TransformObjectToWorldNormal(v.n/strain);o.p=TransformObjectToWorld(v.pos*strain);
    o.pos=TransformWorldToHClip(o.p);return o;
 }
 half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=normalize(i.normal),v=SafeNormalize(GetCameraPositionWS()-i.p);
    float3 x=SafeNormalize(cross(v,float3(0,1,0))), y=cross(x,v);
    float2 p=float2(dot(n,x),dot(n,y));
    float ndv=saturate(dot(n,v)), fresnel=pow(1-ndv,2.1);
    float3 reflected=reflect(-v,n);
    float3 c=lerp(float3(.045,.25,.26),float3(.28,.97,.83),saturate(.32-p.y));
    float d=length(p);
    float aa=clamp(fwidth(d),.009,.12);
    float rim=smoothstep(.979-aa,.99,d);
    float rimInk=smoothstep(.80-aa,.87,d)*(1-smoothstep(.94,.96+aa,d));
    p+=.046*float2(sin(_Time.y*2.1+p.y*2),cos(_Time.y*1.75+p.x*3));
    float caustic=pow(saturate(1-abs(length(p-float2(.02,-.09))-.72)*9),3)*saturate(-2*p.y);
    float curve=abs(length((p-float2(-.025,.045))*float2(1,1.03))-.81);
    float glass=(1-smoothstep(.0,.084,curve))*saturate(2*p.y-.6*p.x);
    float lobe=1-smoothstep(.075,.16,length((p-float2(-.31,.45))*float2(.86,1.23)));
    float white=lobe+(1-smoothstep(.024,.062,length(p-float2(-.112,.55))));
    float opposite=1-smoothstep(.03,.12,length(p-float2(.43,-.54)));
    c+=.25*smoothstep(-.38,.5,reflected.y)*float3(.86,.98,.82);
    c+=float3(.99,1,.82)*(glass*.62+white*1.43+opposite*.73+rim*.28);
    c+=float3(1,.72,.27)*(caustic+.43*pow(saturate(.7-p.y),4));
    c+=fresnel*float3(.32,.65,.62);
    c=lerp(c,float3(.015,.14,.19),.56*rimInk*(1-saturate(white+glass+opposite)));
    return half4(c,saturate(.32+.36*fresnel+.22*rim+.29*rimInk+.62*glass+white+opposite+caustic));
 }
 ENDHLSL
 }
 }
}
