Shader "RainGarden/Glimmer"
{
 Properties { _Mode("Round",Float)=1 }
 SubShader {
 Tags { "Queue"="Transparent+12" "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" }
 Pass {
 ZWrite Off Cull Off Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 CBUFFER_START(UnityPerMaterial)
 float _Mode;
 CBUFFER_END
 struct In {float4 p:POSITION;half4 color:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 pos:SV_POSITION;half4 c:COLOR;float2 uv:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
 V vert(In a){V o=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.pos=TransformObjectToHClip(a.p.xyz);o.c=a.color;o.uv=a.uv;return o;}
 half4 frag(V i):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half k=1;
    half3 tint=i.c.rgb;
    float2 disc=float2(frac(i.uv.x),i.uv.y)*2-1;
    if(i.uv.x>17.5){
        half v=abs(disc.y);
        half glow=saturate(1-v);
        k=glow*glow*.61+.51*(1-smoothstep(.1,.45,v));
        tint=lerp(tint,half3(1.1,.93,.78),.78*(1-smoothstep(.025,.24,v)));
    }else if(i.uv.x>15.5){
        // Physical head, feathered tail. Reverse rain reuses the same
        // geometry with its tail below. Keep a subpixel coverage floor.
        float u=i.uv.x-16;
        half centre=1-smoothstep(.015,.94,abs(disc.y));
        half fall=saturate(1-u);
        half bead=1-smoothstep(.0,.20,length(float2((u-.086)*1.4,disc.y*.22)));
        k=saturate(centre*fall*(.56+.68*fall)+bead*.65);
        tint=lerp(tint,half3(1.14,1.2,1.17),bead);
    }else if(i.uv.x>13.5){
        float2 d=abs(disc);
        float h=max(d.x,d.y),m=min(d.x,d.y);
        float shape=m*(1+7*h)+h*.103;
        half sparkle=(1-smoothstep(.035,.166,shape))*(1-smoothstep(.22,1,h));
        half soft=saturate(1-dot(d,d));
        k=saturate(.29*soft*soft*soft+sparkle);
        tint=lerp(tint,half3(1.21,1.12,.96),sparkle*.79);
    }else if(i.uv.x>11.5){
        half edge=abs(i.uv.y*2-1);
        half aa=clamp(fwidth(edge)*.45h,.04h,.29h);
        half centre=1-smoothstep(.49h-aa,.49h+aa,edge);
        tint=lerp(half3(.015,.058,.061),1.13h*tint,centre);
        k=(.77h+.23h*centre)*(1-smoothstep(1-aa,1,edge));
    }else if(i.uv.x>9.5){
        half d=saturate(1-dot(disc,disc));
        k=d*d;
    }else if(i.uv.x>5.5){
        float r=length(disc);
        float aa=clamp(fwidth(r),.004,.114);
        float e=abs(r-.901);
        // A fine second crescent catches light above and below the target.
        float crescent=smoothstep(.41,.79,abs(disc.y))*(1-smoothstep(.005,.031+aa,abs(r-.793)));
        float bead=1-smoothstep(.02,.053+aa,length(float2(abs(disc.x)-.9,disc.y)));
        float w=max(.016,.61*aa);
        half ink=1-smoothstep(w+.005,w+aa*1.32+.009,e);
        half core=1-smoothstep(max(0.,w-aa*.65),w+aa*.54,e);
        tint=lerp(half3(.021,.088,.076),tint*1.24,core);
        tint=lerp(tint,half3(1.08,.90,.62),saturate(crescent+bead));
        k=saturate(.71*ink+.54*core+.62*crescent+bead);
    }else if(i.uv.x>3.5){
        float r=length((i.uv-float2(4,0))*2-1);
        float aa=clamp(.58*fwidth(r),.006,.12);
        float wave=1-smoothstep(.008,.052+aa,abs(r-.819));
        float echo=1-smoothstep(.003,.028+aa,abs(r-.617));
        k=.84*wave+.35*echo+.09*(1-smoothstep(.41,.97,r));
        tint=lerp(tint,half3(1,.96,.86),wave*saturate(.31+.52*disc.x-.37*disc.y));
    }else if(i.uv.x>1.5){
        float x=abs(i.uv.x-2.5)*2,y=i.uv.y;
        k=(1-smoothstep(0,1,x))*smoothstep(0,.32,y)*(1-smoothstep(.64,1,y));
    }else if(_Mode>.5){
        float r=length(i.uv*2-1);
        half fall=saturate(1-r);
        k=saturate(.32*fall*fall+1-smoothstep(.035,.25,r));
        tint*=1.24;
    }else{
        tint*=1.18;
    }
    half a=saturate(i.c.a*k);
    return half4(tint*a,a);
 }
 ENDHLSL
 }
 }
}
