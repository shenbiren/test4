Shader "RainGarden/Conservatory"
{
 Properties {
    _MainTex("Glasshouse",2D)="white"{}
    _Kind("Surface",Float)=0
    _Glow("Resonance",Float)=0
    _Tint("Tone",Color)=(1,1,1,1)
 }
 SubShader{
 Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
 Pass {
 Cull Off
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_instancing
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 CBUFFER_START(UnityPerMaterial)
 float4 _Tint; float _Kind,_Glow;
 CBUFFER_END
 float _RGDay,_RGRain,_RGFloor,_RGWaterTime,_RGWeather;
 float3 waterHash(float2 cell){
    float3 h=frac(cell.xyx*float3(.1031,.1030,.0973));
    h+=dot(h,h.yzx+33.33);
    return frac((h.xxy+h.yzz)*h.zyx);
 }
 float ripple(float2 p,float t,float rain){
    // Random centres stay far enough inside the cell for a seamless decay.
    float3 seed=waterHash(floor(p));
    float age=frac(t*(.83+.49*seed.x)+seed.z);
    float d=length(frac(p)-.5-(seed.xy-.5)*.31);
    float r=age*.32;
    float crest=1-smoothstep(.002,.021,abs(d-r));
    float wake=1-smoothstep(.002,.016,abs(d-r+.052));
    return (crest+.38*wake)*smoothstep(0,.09,age)*(1-smoothstep(.32,1,age))
        *smoothstep(seed.z*.89,seed.z*.89+.1,rain);
 }
 half3 poolLight(float2 p,half3 view,half day,float rim){
    float t=_RGWaterTime;
    float2 drift=sin(p.yx*float2(4.7,6.3)+float2(.56,-.71)*t);
    float2 swell=sin(float2(dot(p,float2(10.3,6.7)),dot(p,float2(-5.1,14.6)))+drift*1.8+t*.82);
    float2 chop=cos(float2(dot(p,float2(23.7,-18.1)),dot(p,float2(11.9,32.3)))+1.36*swell-t*1.27);
    float2 slope=.053*swell+.032*chop;
    float3 n=normalize(float3(slope.x,1,slope.y));
    float grazing=1-saturate(dot(n,view));
    float sky=.038+.30*grazing*grazing*grazing;
    half3 water=lerp(half3(.018,.132,.126),half3(.055,.246,.208),saturate(.5+.22*drift.x+.18*swell.y+.09*chop.x));
    half3 tint=lerp(half3(.46,.83,.87),half3(1,.91,.63),day);
    water=lerp(water,tint,sky)*(1-.28*smoothstep(.87,.985,rim));
    if(day>.001){
        // Broken reflections below the shafts over the crescent.
        float stripe=p.x+.77+.10*(p.y-1.19)+.037*drift.x+.019*chop.y;
        float beam=abs(frac(stripe/.54+.5)-.5);
        float light=(1-smoothstep(.03,.38,beam))*(1-smoothstep(.9,1.32,abs(p.x-.04)));
        float glint=smoothstep(.18,.98,dot(slope,float2(9,7))+.18*chop.x);
        water+=half3(1,.77,.36)*day*(.07*glint+light*(.075+.23*glint+.03*swell.y));
    }
    if(_RGRain>.001){
        float2 q=p*4.3;
        float drops=ripple(q,t,_RGRain)+.68*ripple(float2(q.x+q.y,q.x-q.y)+13.47,t+2.6,_RGRain);
        water+=tint*(.34*drops);
    }
    return water;
 }
 struct In {float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID};
 struct V {float4 pos:SV_POSITION; float3 worldPos:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; float2 uv:TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO};
 V vert(In a){
    V o=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.worldPos=TransformObjectToWorld(a.p.xyz);o.pos=TransformWorldToHClip(o.worldPos);
    o.n=TransformObjectToWorldNormal(a.n);o.c=a.c;o.uv=a.uv;return o;
 }
 half4 frag(V i,FRONT_FACE_TYPE face:FRONT_FACE_SEMANTIC):SV_Target{
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    float3 w=i.worldPos;float2 uv=i.uv;half day=saturate(_RGDay);
    half3 c=i.c.rgb;
    half3 Vw=SafeNormalize(GetCameraPositionWS()-w);
    half3 N=SafeNormalize(i.n);N*=dot(N,Vw)<0?-1:1;
    half3 L=normalize(half3(.53,.79,-.36));
    half wrapped=saturate(dot(L,N)*.57+.53);
    half edge=pow(1-saturate(dot(N,Vw)),2.8);
    float s=w.x*.82+w.z*.45-w.y*.3;
    float foliage=sin(6.31*s+sin(w.z*6.3))+cos(w.z*4.6-w.x*4.7+sin(w.y*7));
    half sun=smoothstep(-.6,1.9,foliage);
    half3 a=half3(.47,.61,.60)+wrapped*half3(.52,.46,.29)+sun*half3(.14,.115,.068);
    half vein=0;
    if(_Kind==1){
        float x=abs(uv.x-.5)*2;
        float ribs=abs(frac((uv.y-.24*x)*13)-.5);
        vein=max(1-smoothstep(.012,.067,x),.57*(1-smoothstep(.02,.13,ribs)));
        c*=.94+.09*smoothstep(.04,.14,ribs);
        c+=half3(.23,.20,.073)*(1-smoothstep(.006,.04,x))+.07*smoothstep(.9,1,x);
        c*=.79+.26*uv.y;
    }
    if(_Kind==2){
        float2 r=uv*float2(25,17);
        r+=.42*sin(r.yx*1.4)+.16*cos(r.xy*4.3);
        float veins=1-smoothstep(.01,.075,min(abs(frac(r.x)-.5),abs(frac(r.y)-.5)));
        vein=veins*smoothstep(.19,.87,uv.y);
        c=lerp(c,c*half3(.7,.22,.28),veins*smoothstep(.23,.96,uv.y)*.88);
        c+=.09*smoothstep(.87,1,uv.y);
    }
    half3 wetLight=0;
    if(_Kind==3){
        float2 g=abs(frac(float2(w.x/.65,w.z/.82))-.5);
        c*=1-.19*smoothstep(.494,.499,max(g.x,g.y));
        c*=.69+.38*smoothstep(.54,1.06,abs(abs(w.z)-1.41)+max(0,abs(w.x)-1.98));
        c+=half3(.13,.17,.12)*sun*wrapped;
        float wet=saturate(_RGRain);
        if(wet>.001){
            float2 q=w.xz;
            float pools=smoothstep(-.46,.88,sin(q.x*3.6+cos(q.y*4.2))+.57*cos(q.y*6.9-q.x*1.8)+.2*foliage);
            float film=wet*(.26+.74*pools);
            float drops=ripple(q*3.2,_RGWaterTime,wet)+.43*ripple(q.yx*4.7+17.9,_RGWaterTime+.61,wet);
            float2 slope=.021*sin(q.yx*float2(32,24)+foliage)+drops*.04;
            float3 slate=normalize(float3(slope.x,1,slope.y));
            float shine=pow(saturate(dot(slate,SafeNormalize(Vw+L))),78);
            float fresnel=pow(1-saturate(dot(slate,Vw)),3);
            c*=1-.19*film;
            wetLight=half3(.57,.84,.91)*film*(.56*shine+.22*fresnel+.24*drops);
        }
    }
    half gloss=pow(saturate(dot(N,SafeNormalize(L+Vw))),38);
    half3 color=c*a+edge*.074+gloss*(_Kind==0?.042:.15);
    float inGarden=smoothstep(.56,.85,abs(w.z))*(1-smoothstep(1.77,2.22,abs(w.z)));
    float ao=lerp(.45,1,smoothstep(.676,.90,w.y));
    color*=lerp(half3(1,1,1),half3(.78,.91,.84)*ao,inGarden*(1-smoothstep(.95,1.23,w.y)));
    color*=lerp(1,.60,smoothstep(1.78,2.38,abs(w.z)));
    if(_Kind==1)color=lerp(color,half3(.056,.23,.19),.18);
    if(_Kind==3)color+=wetLight;
    if(_Kind==4)color=poolLight(w.xz,Vw,day,uv.y);
    if(_Kind==5){
        half3 photo=pow(max(.0001,SAMPLE_TEXTURE2D_LOD(_MainTex,sampler_MainTex,uv,2.5).rgb),.45454);
        color=lerp(photo*half3(.48,.59,.59),half3(.08,.19,.19),.32);
        color+=day*half3(.27,.21,.1)*uv.y;
    }
    if(_Kind==6)color=c*(.94+.14*sun)+edge*.13;
    if(_Kind==1||_Kind==2||_Kind==6){
        float baseHeight=w.y-_RGFloor;
        half root=1-smoothstep(.73,1.06,baseHeight);
        half occlusion=root*(1-smoothstep(.12,.81,uv.y));
        color*=1-.29*occlusion;
        half back=saturate(-dot(N,L));
        half glow=pow(saturate(dot(-Vw,L)),3);
        half thin=saturate(.24+.52*uv.y+.23*edge-.15*vein);
        color+=half3(1,.65,.29)*day*thin*(.24*back+.22*glow)*(.49+.51*c);
    }
    if(_Kind==7)color=lerp(c,half3(1,.97,.73),.46*gloss+.24*edge)+.16*wrapped;
    if(_Kind==8){
        color=half3(.21,.43,.46)+half3(.17,.21,.21)*saturate(w.y-1.3)+day*half3(.12,.085,.06);
        color+=sun*.073;
    }
    float fog=smoothstep(2.4,6.8,distance(w,GetCameraPositionWS()));
    color*=lerp(half3(.86,.96,1),half3(1.15,1.08,.94),day);
    color=lerp(color,half3(.36,.56,.53)+day*.3,.38*fog);
    if(_Glow>.001){
        half tip=smoothstep(.71,1,uv.y);
        half through=(.11+.31*vein+.14*tip)*(.66+.56*(1-wrapped));
        half3 warm=half3(1,.59,.21)*through+half3(1,.87,.47)*(.52*edge+.24*tip+.27*gloss);
        color+=saturate(_Glow)*(warm*(1-.57*saturate(color))+.095*c);
    }
    half haze=saturate(-_RGWeather);
    color=lerp(color,dot(color,half3(.26,.65,.09))*half3(.84,.99,1.08),haze*.26h);
    color*=1+half3(.074,.036,-.025)*_RGWeather;
    return half4(pow(saturate(color),2.2)*_Tint.rgb,1);
 }
 ENDHLSL
 }
 }
}
