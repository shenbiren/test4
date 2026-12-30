Shader "RainGarden/PetalGlass"{
 SubShader {
 Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Geometry+42" "RenderType"="Opaque"}
 Pass{
 Cull Off ZWrite On
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct A{float3 p:POSITION; half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct B{float4 p:SV_POSITION;float3 w:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
 B vert(A a){
    B o=(B)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.w=TransformObjectToWorld(a.p);o.p=TransformWorldToHClip(o.w);o.color=a.color;return o;
 }
 half4 frag(B i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 n=SafeNormalize(cross(ddy(i.w),ddx(i.w)));
    float3 v=SafeNormalize(GetCameraPositionWS()-i.w);
    if(dot(n,v)<0)n=-n;
    float3 l=normalize(float3(-.38,.94,-.26));
    float light=saturate(dot(n,l)*.45+.55);
    float rim=pow(1-saturate(dot(v,n)),3);
    float gloss=pow(saturate(dot(n,normalize(v+l))),22);
    half3 c=i.color.rgb*(.49+.58*light);
    c+=half3(.82,1,.88)*(.053+.26*i.color.a)*(rim+gloss);
    c+=i.color.a*(.074+.16*light)*i.color.rgb;
    return half4(c,1);
 }
 ENDHLSL
 }
 }
}