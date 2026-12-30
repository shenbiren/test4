Shader "RainGarden/Botanical"
{
    Properties {
        [NoScaleOffset] _Pigments("Pigments and wetness",2D)="white"{}
        _Presence("Quiet / resolved",Vector)=(0,0,0,0)
        _Glow("Resonance",Range(0,1))=0
        [HideInInspector] _Bud("Fold of Pinguicula corolla",Range(0,1))=0
        [HideInInspector] _Hood("Hood pivot YZ and rotation",Vector)=(0,0,0,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass {
            Name "Botanical"
            Tags { "LightMode"="UniversalForward" }
            Cull Off ZWrite On
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Pigments); SAMPLER(sampler_Pigments);
            CBUFFER_START(UnityPerMaterial)
                float _Glow, _Bud;
                float4 _Presence;
                float4 _Hood;
            CBUFFER_END
            float _RGDay, _RGRain;
            float4 _RGPlantWind;
            struct Input {
                float4 position:POSITION; float3 normal:NORMAL; half4 pigment:COLOR; float2 uv:TEXCOORD0;
                float4 bend:TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Interpolators {
                float4 position:SV_POSITION;
                float2 uv:TEXCOORD0;
                half4 normalHeight:TEXCOORD1;
                float3 toEye:TEXCOORD2;
                half4 pigment:COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Interpolators Vert(Input v) {
                Interpolators o=(Interpolators)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Clamp at the baked bounds. Offset the tips before the
                // hood rotation, leaving its hinge and stationary lip fixed.
                // No vertex trigonometry or per-leaf update is needed here.
                float lag=v.bend.w;
                float breeze=lerp(_RGPlantWind.x,_RGPlantWind.y,lag)+_RGPlantWind.z;
                float q=saturate(1.84*(1-_Glow)-.32*lag);
                float accent=_Glow*q*(4.12-4.46*q)*_RGPlantWind.w;
                float opening=saturate(_Bud*(1.38-.73*lag));
                float deflection=lerp(breeze+accent,1,opening);
                v.position.xyz+=v.bend.xyz*clamp(deflection,-1.,1.);
                // Only Sarracenia receives a hinge. Flora.Trumpet packs its
                // hood in atlas tile (1,2) and the separate midrib in (0,0)
                // with a 0.35 response. Leave the lip and pearls stationary.
                if (_Hood.z > 0) {
                    bool bonnet = v.uv.x > .25 && v.uv.x < .5 && v.uv.y > .5 && v.uv.y < .75;
                    bool rib = v.uv.x < .25 && v.uv.y < .25 && v.pigment.a < .4h;
                    if (bonnet || rib) {
                        float2x2 hinge = float2x2(_Hood.z,-_Hood.w,_Hood.w,_Hood.z);
                        v.position.yz = _Hood.xy + mul(hinge,v.position.yz-_Hood.xy);
                        v.normal.yz = mul(hinge,v.normal.yz);
                    }
                }
                float3 p=TransformObjectToWorld(v.position.xyz);
                o.position=TransformWorldToHClip(p);
                o.toEye=GetCameraPositionWS()-p;
                o.normalHeight=half4(TransformObjectToWorldNormal(v.normal),v.position.y);
                o.pigment=v.pigment;o.uv=v.uv;
                return o;
            }
            half4 Frag(Interpolators i):SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 texel=SAMPLE_TEXTURE2D(_Pigments,sampler_Pigments,i.uv);
                half3 view=SafeNormalize(i.toEye);
                half3 n=SafeNormalize(i.normalHeight.xyz);
                n*=dot(n,view)<0?-1:1;
                const half3 sun=half3(.501,.791,-.352);
                half day=saturate(_RGDay);
                half wet=saturate(_RGRain);
                half ndl=dot(n,sun);
                half key=saturate(ndl*.61h+.48h);
                half rim=1-saturate(dot(n,view));rim=rim*rim;
                half3 pigment=texel.rgb*i.pigment.rgb;
                half3 base=pigment*pigment;
                half luma=dot(pigment,half3(.28,.55,.17));
                half wax=texel.a;
                half gem=saturate(i.pigment.a*8-7);
                // Two-sided wrapped skylight and a cool fill in the shadow of
                // the blade. Contact darkening is baked in the local colours.
                half3 sky=lerp(half3(.23,.30,.405),half3(.52,.666,.77),saturate(.54h+.46h*n.y));
                half3 light=sky+half3(.70,.60,.42)*key;
                light*=lerp(half3(.94,1.02,1.04),half3(1.10,1.04,.96),day);
                half through=saturate(-ndl)*(.55h+.45h*rim);
                half3 color=base*light+pigment*half3(.34,.20,.045)*through;
                half h=saturate(dot(n,SafeNormalize(view+sun)));
                half h2=h*h,h4=h2*h2,h8=h4*h4,h16=h8*h8,h32=h16*h16;
                // The distant wax highlight is wider and less intense, so
                // subpixel leaf veins are less likely to sparkle on a turn.
                half distanceFade=saturate((dot(i.toEye,i.toEye)-1.6h)*.129h);
                half gloss=lerp(h16,h32*h32,wax*(1-.63h*distanceFade));
                half3 reflection=lerp(half3(.67,.94,1),half3(1,.94,.67),day);
                half damp=lerp(.58h,1.h,wet);
                half highlight=gloss*(.021h+.45h*wax*wax)*damp*(1-.31h*distanceFade)+.070h*h8*wax;
                half edge=rim*(.045h+.18h*wax)*(.21h+.79h*key);
                color+=reflection*(highlight+edge)*saturate(luma*2.5h);
                // Small mucilage beads read through a compressed MR background.
                // Their highlight stays on the surface, with no transparent layers.
                // Warm transmitted lower rim and a narrow sky key make
                // small drops legible on both a dark and a bright window.
                half3 amber=base*(.39h+.53h*key+.53h*saturate(-n.y));
                amber+=half3(.22h,.115h,.025h)*saturate(-n.y)*rim;
                half3 window=reflection*(.47h*rim+1.08h*h32+.09h*h4);
                half bead=saturate(dot(n,SafeNormalize(view+half3(-.66,.51,.12))));
                bead*=bead;bead*=bead;bead*=bead;bead*=bead;
                color=lerp(color,amber+window+sun.y*bead*bead,gem);
                // Keep the physical depth and silhouette in all three states.
                half2 state=saturate(_Presence.xy)*(1.h-.83h*saturate(_Glow));
                half grey=dot(color,half3(.26,.65,.09));
                half3 dormant=lerp(grey*half3(.73,.94,1.01),color,.36h);
                dormant+=half3(.052,.129,.115)*(rim+.38h*wax*wax);
                color=lerp(color,dormant,state.x);
                half3 after=lerp(color,grey*half3(.89,1,.94),.43h)*.84h;
                color=lerp(color,after+half3(.033,.063,.055)*(.57h+rim),state.y);
                half resonance=saturate(_Glow)*saturate(i.pigment.a*1.65h);
                // Emphasise the actual edge and wet ribs on attack. Keep
                // the red cup and violet throat readable at peak gain.
                half3 warmth=half3(1,.48,.14)*(.066h+.25h*wax+.51h*rim)
                            +half3(1,.88,.48)*(.39h*h8+.16h*luma);
                // Run a brief cool reflection along the stem as the warm
                // attack subsides. Both eyes see the same object-space wave.
                half travel=abs(i.normalHeight.w-(1.h-saturate(_Glow))*.70h);
                half glint=1.h-smoothstep(.012h,.142h,travel);
                half3 echo=half3(.12h,.76h,.68h)*glint*(.115h+.39h*rim+.22h*wax);
                color+=resonance*(warmth+echo)*(1-.61h*saturate(color));
                color=lerp(color,color*half3(.84h,.9h,.93h),.56h*rim*(1.h-gem));
                #if defined(UNITY_COLORSPACE_GAMMA)
                color=sqrt(saturate(color));
                #endif
                return half4(saturate(color),1);
            }
            ENDHLSL
        }
    }
}
