Shader "AfterRain/Sylph"
{
 Properties
 {
  [MainTexture] _MainTex("Original atlas", 2D)="white"{}
  [NoScaleOffset] _Lace("Wing filigree",2D)="black"{}
  [HideInInspector] _Surface("Finish",Float)=0
  _Teal("Silk hue",Range(0,1))=0
  _Skin("Contact shadows",Float)=0
  _Wing("Transparent wings",Float)=0
  _Shade("Diffuse softness",Range(0,1))=0.8
  _Ink("Water sheen",Range(0,.003))=.001
  _Stroke("Rim contrast",Range(0,1))=0.54
  [Enum(UnityEngine.Rendering.CullMode)] _Cull("Faces",Float)=2
  [HideInInspector] _Src("Source",Float)=1
  [HideInInspector] _Dst("Destination",Float)=0
  [HideInInspector] _ZW("Write Z",Float)=1
 }
 SubShader
 {
  Tags {"RenderType"="Opaque" "Queue"="Geometry" "RenderPipeline"="UniversalPipeline"}
  // Inverted hull, drawn through the stereo URP opaque list. The projection
  // scales the line with distance, within a bounded physical envelope.
  Pass
  {
   Name "Contour"
   Tags { "LightMode"="SRPDefaultUnlit" }
   Cull Front
   ZWrite On
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vs
   #pragma fragment ps
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
    float _Teal, _Wing, _Shade, _Stroke, _Ink, _Skin, _Surface;
   CBUFFER_END
   struct Source {float3 vertex:POSITION; float3 normal:NORMAL; float4 bind:TEXCOORD1;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Projected {float4 position:SV_POSITION;half3 ink:COLOR;UNITY_VERTEX_OUTPUT_STEREO};
   float _RGDissolve;
   Projected vs(Source a){
      Projected o=(Projected)0;
      UNITY_SETUP_INSTANCE_ID(a);
      UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
      bool face=_Surface==2,hair=_Surface==3,body=_Surface==1;
      bool clipPetal=hair&&a.bind.y<-.5&&a.bind.y>-2.5;
      if((!hair&&!body&&!face)||clipPetal||_RGDissolve>.01){
          o.position=float4(0,0,0,1);
          return o;
      }
      float3 w=TransformObjectToWorld(a.vertex);
      float3 normal=TransformObjectToWorldNormal(a.normal);
      float3 eye=GetCameraPositionWS()-w;
      float scale=length(float3(UNITY_MATRIX_M._m00,UNITY_MATRIX_M._m10,UNITY_MATRIX_M._m20));
      float width=clamp(length(eye)*.00061,.00039*scale,.00112*scale);
      width*=face?1.08:(body?.65:.834);
      if(face&&a.bind.w>.1&&abs(a.bind.w-6)>.1)width=0;
      if(hair&&a.bind.y<-.5)width*=.5;
      float3 shift=normal*width-SafeNormalize(eye)*(width*1.4);
      o.position=TransformWorldToHClip(w+shift);
      o.ink=hair?half3(.378,.299,.454):half3(.486,.246,.278);
      #if !defined(UNITY_COLORSPACE_GAMMA)
      o.ink*=o.ink;
      #endif
      return o;
   }
   half4 ps(Projected i):SV_Target{
      UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
      return half4(i.ink,1);
   }
   ENDHLSL
  }

  Pass
  {
   Name "Silk"
   Tags {"LightMode"="UniversalForward"}
   Cull [_Cull]
   ZWrite [_ZW]
   Blend [_Src] [_Dst], One OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma target 3.0
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct InS {
    float4 pos:POSITION;float3 n:NORMAL;float2 uv:TEXCOORD0;float4 bind:TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct OutS {
    float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 n:TEXCOORD1;float3 v:TEXCOORD2;
    float4 bind:TEXCOORD3;UNITY_VERTEX_OUTPUT_STEREO
   };
   CBUFFER_START(UnityPerMaterial)
    float _Teal, _Wing, _Shade, _Stroke, _Ink, _Skin, _Surface;
   CBUFFER_END
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
   TEXTURE2D(_Lace);SAMPLER(sampler_Lace);
   float _RGDay,_RGDissolve;
   half4 _RGFlourish;
   float4 _RGCloth[16];
   float3 clearance(float3 p,int k){
    float3 d=(p-_RGCloth[k].xyz)*_RGCloth[k].w;
    float along=dot(d,_RGCloth[k+1].xyz);
    float lateral=abs(dot(d,_RGCloth[k+2].xyz));
    float height=dot(d,_RGCloth[k+3].xyz);
    float radius=lerp(.091,.059,smoothstep(.12,.315,along));
    float reach=smoothstep(.016,.089,along)*(1-smoothstep(.04,.185,along-_RGCloth[k+1].w));
    float across=1-smoothstep(.018,radius+.074,lateral);
    float correct=clamp(radius-height,0,.134)*smoothstep(-.181,-.037,height);
    return _RGCloth[k+3].xyz*(correct*reach*across*_RGCloth[k+2].w);
   }
   // Retain the choreographed panel lift. Resolve residual contact on
   // every side of the opaque lining, knee and calf after skinning.
   float3 fabricPush(float3 d,float4 segment,float2 radii,float2 taper){
    float along=clamp(dot(d,segment.xyz),0,segment.w);
    float3 offset=d-segment.xyz*along;
    float radius=lerp(radii.x,radii.y,smoothstep(taper.x,taper.y,along));
    // Soften the near-axis limit and bound stretching on tight folds.
    float len=sqrt(max(.000064,dot(offset,offset)));
    return offset*(clamp(radius-len,0,.034)/len);
   }
   float3 fitHem(float3 p,int k,int shinIndex,float weight){
    float3 d=(p-_RGCloth[k].xyz)*_RGCloth[k].w;
    float4 thigh=_RGCloth[k+1];
    // Reserve 6 mm for the chord between neighbouring hem vertices.
    float3 push=weight*fabricPush(d,thigh,float2(.089,.068),float2(.105,.32));
    float3 calf=d+push-thigh.xyz*thigh.w;
    push+=weight*fabricPush(calf,_RGCloth[shinIndex],float2(.068,.050),float2(.064,.34));
    return p+push/max(_RGCloth[k].w,.001);
   }
   float3 fitBelt(float3 p,float weight){
    float3 right=_RGCloth[14].xyz,front=_RGCloth[15].xyz;
    float3 d=(p-_RGCloth[13].xyz)*_RGCloth[0].w;
    float y=dot(d,cross(front,right));
    float taper=smoothstep(.01,.14,y);
    float2 q=float2(dot(d,right),dot(d,front)-lerp(-.003,.032,taper));
    float2 r=q/lerp(float2(.144,.09),float2(.098,.072),taper);
    float band=smoothstep(-.092,-.022,y)*(1-smoothstep(.102,.147,y));
    float expansion=clamp(rsqrt(max(.01,dot(r,r)))-1,0,.18);
    return p+(right*q.x+front*q.y)*(expansion*band*weight*_RGCloth[13].w);
   }
   OutS vert(InS input){
    OutS o=(OutS)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    float3 p=TransformObjectToWorld(input.pos.xyz);
    if(_Surface==5&&input.bind.x>.001){
        p+=input.bind.x*(clearance(p,0)+clearance(p,4));
        if(_RGCloth[8].w>0){
            float3 d=(p-_RGCloth[4].xyz)*_RGCloth[4].w-_RGCloth[5].xyz*_RGCloth[5].w;
            float height=dot(d,_RGCloth[8].xyz);
            float gap=dot(d,_RGCloth[9].xyz);
            float lat=abs(dot(d,_RGCloth[10].xyz));
            float zone=smoothstep(-.08,.025,height)*(1-smoothstep(.40,.46,height))*(1-smoothstep(.041,.135,lat));
            p+=_RGCloth[9].xyz*(input.bind.x*_RGCloth[8].w*zone*clamp(.079-gap,0,.19)*smoothstep(-.195,-.084,gap));
        }
        float3 start=p;
        // Keep the seam pinned. Let the first flexible row separate from
        // the lining before it reaches the original lift's full weight.
        float contact=max(input.bind.x,smoothstep(.002,.19,input.bind.x));
        p=fitBelt(p,contact);
        p=fitHem(p,0,11,contact);
        p=fitHem(p,4,12,contact);
        // Revisit only displaced points. A bent shin can push the same
        // vertex back toward the thigh. Bound total travel in model units.
        float3 moved=(p-start)*_RGCloth[0].w;
        [branch] if(dot(moved,moved)>1e-8){
            p=fitHem(p,0,11,contact);
            p=fitHem(p,4,12,contact);
            float3 shift=(p-start)*_RGCloth[0].w;
            p=start+(p-start)*min(1,.062*contact*rsqrt(max(1e-8,dot(shift,shift))));
        }
    }
    o.pos=TransformWorldToHClip(p);
    o.n=TransformObjectToWorldNormal(input.n);
    o.v=GetCameraPositionWS()-p;
    o.uv=input.uv;o.bind=input.bind;
    return o;
   }
   half3 lagoon(half3 rgb){
    half k=dot(rgb,half3(.30,.49,.21));
    half tint=smoothstep(.029,.154,rgb.b-rgb.g+.009)*smoothstep(.0,.104,rgb.r-rgb.g+.012);
    half3 dye=lerp(half3(.065,.11,.225),half3(.093,.235,.343),smoothstep(.08,.372,k));
    dye=lerp(dye,half3(.088,.496,.532),smoothstep(.33,.553,k));
    dye=lerp(dye,half3(.354,.808,.744),smoothstep(.52,.725,k));
    dye=lerp(dye,half3(.756,.964,.827),smoothstep(.67,.935,k));
    return lerp(rgb,dye,tint*_Teal);
   }
   half3 shorts(float2 uv,half key,half rim,half sheen){
    float y=uv.y;
    float aa=clamp(fwidth(y)*.65,.0006,.008);
    float cuff=1-smoothstep(.027-aa,.027+aa,y);
    float piping=1-smoothstep(.0011,.0024+aa,abs(y-.022));
    float binding=1-smoothstep(.0021,.0034+aa,abs(y-.006));
    half3 ink=lerp(half3(.211,.112,.308),half3(.428,.245,.529),.22+.73*key);
    ink=lerp(ink,half3(.583,.338,.638)*(.7+.32*key),cuff);
    ink=lerp(ink,half3(.78,.677,.39),.77*piping+.33*binding);
    return ink+half3(.51,.32,.57)*(.24*rim+.17*sheen);
   }
   // Bind-space masks stay fixed across both eyes, the eyelid shapes and the
   // moving pupil. No screen-space outlines or extra passes on the headset.
   half spot(float2 v,float2 centre,float2 invSize){
      float2 d=(v-centre)*invSize;
      return 1-smoothstep(.25,1.0,dot(d,d));
   }
   half3 portrait(float2 uv,float4 bind,half3 src,half3 lit,half key,half edge){
      if(bind.y<1.19)return lit;
      float2 p=float2(abs(bind.x),bind.y-1.29);
      int region=(int)(bind.w+.5);
      if(region==1){
          // Iris only. A violet lid shadow falls into a muted lake-blue
          // gradient. The lifted lower edge reflects the light from the water.
          float2 q=(uv-float2(.212,.757))*float2(5.42,4.46);
          float d=length(q);
          float aa=clamp(fwidth(d)*.47,.012,.19);
          half shade=smoothstep(-.10,.28,q.y+.21*q.x*q.x);
          half3 iris=lerp(half3(.59,.786,.822),half3(.349,.478,.622),smoothstep(-.83,.18,q.y));
          iris=lerp(iris,half3(.265,.305,.438),shade);
          iris*=1-half3(.21,.22,.16)*smoothstep(.26,.91,q.y);
          half crescent=spot(q,float2(-.06,-.643),float2(1.51,3.54));
          iris+=half3(.111,.108,.083)*crescent;
          half rim=smoothstep(.735-aa,.892+aa,d);
          iris=lerp(iris,half3(.153,.153,.245),rim*.89);
          half arc=1-smoothstep(.018,.06+aa,abs(length(q*float2(1.12,1)-float2(.015,.038))-.687));
          iris-=half3(.061,.076,.085)*arc*saturate(1-abs(q.y+.12)*1.52);
          iris+=half3(.138,.139,.153)*spot(q,float2(.39,.51),float2(3.01,4.63));
          half glint=spot(q,float2(-.42,-.38),float2(8,8))+.71*spot(q,float2(.15,-.71),float2(11,14));
          return iris+glint*half3(.35,.294,.252);
      }
      if(region==2){
          float2 q=(uv-float2(.44,.916))*float2(18.5,14.1);
          half rim=smoothstep(.51,.96,length(q));
          // A solid, softly graded pupil. The catchlights are separate islands.
          return lerp(half3(.115,.123,.201),half3(.194,.239,.324),saturate(.58*rim-.39*q.y));
      }
      if(region==3)return bind.y>1.29?half3(1.08,1.07,.989):half3(1.01,.865,.798);
      if(region==4)return half3(.704,.382,.438);
      if(region==5)return half3(.693,.563,.588)*(.923+.13*key);
      if(region==7)return lerp(half3(.141,.052,.094),half3(.364,.103,.182),saturate(.26+.31*key+.32*edge));
      if(region==8)return half3(.427,.15,.189);
      if(region==9)return half3(.634,.323,.332);
      if(region==10)return lerp(half3(1,.974,.93),half3(.875,.775,.84),smoothstep(1.291,1.301,bind.y));
      if(region==6){
          half3 ear=src*half3(1.025,.988,.978);
          return lerp(ear,half3(.482,.205,.286),.64*edge);
      }
      if(uv.x<.45 && uv.y<.533 && bind.z>.007){
          half cheek=spot(p,float2(.040,-.023),float2(41,63));
          half base=smoothstep(.40,.804,src.g);
          half3 skin=lerp(half3(1.013,.924,.89),src*half3(1.023,1.003,1.018),.32);
          half shade=1-smoothstep(.08,.30,key);
          skin-=half3(.011,.043,.034)*shade;
          skin-=half3(.004,.047,.037)*cheek;
          skin+=half3(.056,.079,.075)*spot(p,float2(.044,-.022),float2(283,728));
          half shadow=smoothstep(.038,.05,p.y);
          skin-=half3(.038,.124,.111)*shadow;
          lit=lerp(lit,skin,base);
          half contour=smoothstep(.033,.062,p.x)+(1-smoothstep(-.07,-.054,p.y));
          lit=lerp(lit,half3(.364,.119,.195),.81*edge*edge*saturate(contour));
          half nose=spot(p,float2(0,-.016),float2(140,72));
          lit=lerp(lit,half3(.951,.679,.652),nose*(1-base)*.97);
          lit+=spot(p,float2(.001,-.013),float2(640,842))*half3(.012,.014,.013);
      }
      return lit;
   }
   half4 frag(OutS i):SV_Target {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    half3 N=SafeNormalize(i.n),V=SafeNormalize(i.v);
    N*=dot(N,V)<0?-1:1;
    half facing=saturate(dot(N,V));
    half day=saturate(_RGDay);
    const half3 L=half3(.501,.791,-.352);
    half ndl=dot(N,L);
    half key=smoothstep(-.56,.80,ndl);
    half edge=1-facing;edge*=edge;
    half shine=saturate(dot(N,SafeNormalize(V+L)));
    half h2=shine*shine,h4=h2*h2,h8=h4*h4,h16=h8*h8,h32=h16*h16;
    half3 sun=lerp(half3(.78,.91,1),half3(1,.93,.79),day);
    half3 pearl=lerp(half3(.41,.89,.94),half3(1,.82,.48),day*(.25+.72*key));
    half3 src=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).rgb;
    #if !defined(UNITY_COLORSPACE_GAMMA)
      src=sqrt(saturate(src));
    #endif
    half alpha=1;
    half3 c=src;
    if(_Surface==7){
        c=shorts(i.uv,key,edge,h16);
    }else if(_Wing>.5){
        // Contour, interior veins, points of dew and span are baked from the
        // four wing islands. High opacity along both rims survives passthrough.
        float2 laceUV=(i.uv-float2(.19,-.012))*float2(2,3.333333);
        half4 lace=SAMPLE_TEXTURE2D(_Lace,sampler_Lace,laceUV);
        half mainLine=1-smoothstep(.603,.753,src.r);
        half span=lace.a;
        half iridescence=saturate(span+.19*(1-facing)+.13*N.y);
        half3 glass=lerp(half3(.366,.326,.50),half3(.684,.647,.806),smoothstep(.22,.76,iridescence));
        glass=lerp(glass,half3(.86,.742,1.015),smoothstep(.63,.975,iridescence));
        half3 foil=lerp(half3(.697,.69,.937),half3(.997,.857,1),smoothstep(.19,.94,span));
        c=glass*(.918+.079*key)+half3(.094,.087,.123)*(h8+edge);
        c=lerp(c,half3(.356,.224,.58),.45*mainLine);
        half response=saturate(_RGFlourish.a);
        half details=saturate(.17*lace.r+.27*lace.b+.19*lace.g);
        c=lerp(c,foil,details*(.85+.57*response));
        half gleam=(.52*lace.g+.46*lace.b+.17*edge)*response;
        c+=_RGFlourish.rgb*gleam;
        alpha=saturate(.136+.476*span+.095*edge+.12*mainLine+.275*lace.r+.18*lace.b+.096*lace.g+.15*gleam);
    }else if(_Skin>.5||_Surface==2){
        bool face=_Surface==2;
        // Preserve ink, blush and eyes, while keeping a cool, readable shadow
        // under the face. The bind attribute keeps the leg hem still in flight.
        half3 halfTone=lerp(half3(.909,.728,.755),half3(1.045,1.013,.998),key);
        halfTone=lerp(halfTone,half3(.981,.934,.926),face?.46:.085);
        half pigment=smoothstep(.41,.93,src.g);
        c=src*halfTone;
        if(face)c*=lerp(half3(1,1,1),half3(.988,1.065,.998),pigment);
        else c*=half3(1.005,1.047,1.018);
        c=lerp(c,c*half3(.999,.99,.996),pigment*.62);
        c+=half3(.052,.012,.006)*saturate(-ndl)*pigment;
        c+=sun*h16*(face?.018:.035)*pigment;
        c=lerp(c,half3(.47,.229,.329),edge*edge*(face?.27:.16));
        c+=pearl*edge*(.044+.029*key);
        if(face)c=portrait(i.uv,i.bind,src,c,key,edge);
        else{
            float y=i.bind.y;
            float arm=abs(i.bind.x);
            if(arm>.237&&arm<.392&&y>.95)c=half3(.74,.39,.79)*(.74+.26*key);
            half contact=smoothstep(.448,.55,y)*(1-smoothstep(.57,.59,y));
            c*=1-half3(.089,.163,.134)*contact;
            // Opaque lining at the two overlap strips, even if an extreme leg
            // turn places a covered seam on the visible side of the shell.
            if(y>.57&&y<.931)c=half3(.29,.16,.38)*(.7+.3*key);
        }
    }else if(_Surface==3){
        half fall=saturate(.55+.5*N.y);
        half band=1-abs(dot(N,V)-.68)*3.4;band=saturate(band);
        // Cold silver bases, warm crown, clear-cut lavender reflected light.
        half value=saturate(.54*src.g+.24*src.r+.22*src.b);
        half level=saturate(.20*fall+.34*key+.46*value);
        half3 silver=lerp(half3(.509,.464,.666),half3(.779,.746,.889),smoothstep(.13,.655,level));
        silver=lerp(silver,half3(.975,.961,.994),smoothstep(.59,.822,level));
        c=silver*lerp(.82,1.025,value);
        if(i.bind.y< -2.5){
            half r=abs(i.bind.x);
            c=lerp(half3(.624,.562,.755),half3(1,.958,.993),.18+.54*key+.26*(1-r));
            c+=sun*(.043*h16+.06*band*band*fall);
            c=lerp(c,half3(.37,.264,.479),.57*smoothstep(.72,.99,r));
        }else if(i.bind.y<-.5){
            half gilded=saturate(-i.bind.y-1);
            half width=abs(i.bind.x);
            half3 orchid=lerp(half3(.697,.109,.395),half3(1.037,.612,.829),saturate(.62*i.bind.z+.34*key));
            orchid+=half3(.134,.068,.047)*(1-smoothstep(.003,.148,width));
            orchid=lerp(orchid,half3(.494,.126,.348),.70*smoothstep(.73,.98,width));
            c=lerp(orchid,half3(1.04,.868,.562)*(.99-.25*i.bind.z),gilded)+sun*h16*.14;
        }else if(i.bind.y>.9){
            // A broken band across the crown, painted in bind space.
            float u=abs(i.bind.x),h=i.bind.y-1.37;
            float path=h-.982*u*u+.0016*sin(322*u);
            half light=spot(float2(path,0),float2(0,0),float2(179,1));
            half fringe=smoothstep(.018,.063,i.bind.z)*smoothstep(.51,.8,src.g);
            c=lerp(c,half3(1.1,1.039,.973),light*fringe*(.58+.3*band));
            c+=half3(.045,.033,.048)*smoothstep(.53,.76,src.g)*(1-key);
        }
        c+=sun*(.032*h16+.022*band*band*fall)*smoothstep(.34,.87,src.g);
        c=lerp(c,half3(.27,.204,.36),.782*edge);
        c+=pearl*edge*.028;
    }else{
        half white=smoothstep(.826,.979,src.g);
        if(_Teal>.001)c=lagoon(c);
        half3 cool=lerp(half3(.574,.601,.742),half3(.971,.998,1.01),key);
        c*=lerp(1,cool,_Shade);
        if(_Surface==6){
            c*=half3(.95,.88,1.02);
            c+=sun*(.073*h8+.19*h32)+pearl*edge*.14;
            if(i.bind.y< -2.5)c=lerp(half3(.64,.30,.09),half3(1.05,.93,.58),i.bind.x)+sun*.23*h16;
        }else if(_Surface==8){
            c*=half3(1,.84,.96);
            c+=sun*(.072*h8+.017)+pearl*edge*.077;
            if(i.bind.y<-.5)c=lerp(c,c*half3(.59,.36,.54),.71*smoothstep(.80,1,-i.bind.y-1));
        }else{
            half satin=(.86*h16+.14*h4)*(.44+.56*key);
            c+=sun*(.076*satin);
            c+=half3(.031,.114,.144)*saturate(-N.y);
            c=lerp(c,half3(1.011,.911,.893)*(.91+.10*key),white*.39);
            c+=pearl*edge*(.12+.062*_Stroke);
            if(_Surface==5){
                half4 trim=SAMPLE_TEXTURE2D(_Lace,sampler_Lace,i.uv);
                half hem=saturate(i.bind.x);
                half3 gold=lerp(half3(.82,.582,.331),half3(1,.93,.683),.28+.72*key);
                half dyed=smoothstep(.067,.26,src.b-src.g);
                half3 bloom=lerp(half3(.506,.239,.637),half3(1.0,.544,.769),saturate(hem*.91+.28*trim.b));
                c=lerp(c,bloom*(.826+.225*key),.35*dyed*(1-_Teal));
                c*=1-hem*(.026+.075*(1-trim.b));
                c=lerp(c,half3(.322,.128,.368),.46*edge*edge);
                c=lerp(c,half3(.558,.231,.467),.378*trim.r*hem);
                c*=1-.048*hem*(1-key);
                c+=pearl*hem*(.167*trim.g+.025*trim.r);
                c+=half3(.106,.048,.091)*h4*trim.b*hem;
                c+=_RGFlourish.rgb*(_RGFlourish.a*hem*(.39*trim.g+.21*trim.r));
            }
        }
    }
    c*=lerp(half3(.951,.973,1.0),half3(1,.996,.993),day);
    if(_RGDissolve>0){
      float2 grain=floor(i.uv*801.);
      float3 h=frac(grain.xyx*float3(.1031,.1030,.0973));
      h+=dot(h,h.yzx+33.33);
      float sparkle=frac((h.x+h.y)*h.z);
      float remaining=sparkle-_RGDissolve;
      clip(remaining);
      c=lerp(c,half3(1.,.79,.36),smoothstep(0.,.18,_RGDissolve)*(1.-smoothstep(.02,.29,remaining)));
    }
    c=saturate(c);
    #if !defined(UNITY_COLORSPACE_GAMMA)
      c*=c;
    #endif
    return half4(c,alpha);
   }
   ENDHLSL
  }
 }
}
