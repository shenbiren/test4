using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    readonly float[] launch=new float[6],opening=new float[6],returnAt=new float[6];
    readonly V[] steer=new V[6],launchPush=new V[6],flowerLook=new V[6],rosetteScale=new V[6];
    readonly float[] nodAt=new float[6],nodForce=new float[6];
    float gazeAt;
    V gazeTarget;
    readonly float[] windForce=new float[6];
    readonly float[] chimeAt=new float[6],landingAt=new float[6];
    readonly float[] pipeLean=new float[6],leanRate=new float[6],windGuide=new float[6];
    readonly float[] hoodAt=new float[6];
    readonly Renderer[] horns=new Renderer[6];
    readonly int[] hoodPose=new int[6],hoodGlow=new int[6];
    MaterialPropertyBlock hornProperties;
    static readonly int Hood=Shader.PropertyToID("_Hood"),HornGlow=Shader.PropertyToID("_Glow");
    public int Landings{get;private set;}
#if UNITY_EDITOR
    public float PipeBend(int i)=>pipeLean[i];
    public float BloomTime(int i)=>landingAt[i];
    public float WindGuide(int i)=>windGuide[i];
    public float HoodOpen(int i)=>Clamp01(hoodPose[i]/512f);
    public float FlowerLook(int i)=>flowerLook[i].magnitude;
    public bool FlowerWave(int i)=>time>=nodAt[i]&&time-nodAt[i]<.83f;
    public int Ribbons{get;private set;}
    public int Returns{get;private set;}
#endif
    V LeafPoint(int i)=>w.rosettes[i].TransformPoint(new V(.014f,.078f,-.018f));
    void ResetPetals(){
        System.Array.Fill(launch,-1);System.Array.Clear(opening,0,6);
        System.Array.Clear(steer,0,6);System.Array.Clear(windForce,0,6);
        System.Array.Clear(pipeLean,0,6);System.Array.Clear(leanRate,0,6);
        System.Array.Clear(windGuide,0,6);
        System.Array.Fill(chimeAt,-10);System.Array.Fill(landingAt,-10);
        System.Array.Fill(nodAt,-10);gazeAt=-10;System.Array.Clear(flowerLook,0,6);
        for(int i=0;i<6;i++){
            if(rosetteScale[i]==V.zero)rosetteScale[i]=w.rosettes[i].localScale;
            w.rosettes[i].localScale=rosetteScale[i];
            w.petals[i].localRotation=Quaternion.identity;
            w.rosettes[i].localRotation=Quaternion.identity;
        }
        System.Array.Fill(returnAt,-1);Landings=0;
#if UNITY_EDITOR
        Ribbons=Returns=0;
#endif
    }
    static int PipeFor(int j)=>j;
    void Dispatch(int j,V motion,float at){
        launch[j]=at;launchPush[j]=motion*.32f;
    }
    static V AlongWind(V a,V b,V c,float t)=>V.Lerp(V.Lerp(a,b,t),V.Lerp(b,c,t),t);
    V WindBend(V a,V b,V push){
        return (a+b)*.5f+w.beds[1].TransformVector(new V(push.x*.81f,.32f+push.y*.38f,-.079f));
    }
    void WindRibbon(V a,V b,V push,float strength){
#if UNITY_EDITOR
        Ribbons++;
#endif
        var m=WindBend(a,b,push);
        for(int strand=-1;strand<=1;strand++){
            V prev=a;
            for(int k=1;k<=24;k++){
                float u=k/24f,alpha=Sin(PI*u);
                float theta=9*u-time*6+strand*2.09f;
                V p=AlongWind(a,m,b,u)+(eye.right*Cos(theta)+eye.up*Sin(theta))*(.034f*alpha);
                fx.Line(prev,p,(strand==0?.006f:.0023f)*alpha,Fade(strand==0?mint:Color.white,strength*alpha));
                fx.Dot(p,.029f,Fade(mint,strength*alpha*.38f));
                prev=p;
            }
        }
    }
    void Pollen(V p,float radius,float strength,int index){
        Color hue=index%3==0?mint:gold;
        fx.Dot(p,radius*2.4f,Fade(hue,.59f*strength));
        fx.Dot(p,radius*.89f,Fade(pearl,strength));
        if(index%4==0)fx.Ring(p,radius*.79f,Fade(hue,.75f*strength));
    }
    // The bonnet is part of the tube mesh. Its live hinge is the base
    // of the baked midrib from Flora.Trumpet, in the pipe's local space.
    // Reuse the plant material and restore batching once the lid settles.
    void SetHood(int i,float open,float light){
        int pose=RoundToInt(open*512),glow=RoundToInt(Clamp01(light)*512);
        if(horns[i]&&pose==hoodPose[i]&&glow==hoodGlow[i])return;
        if(!horns[i])horns[i]=w.pipes[i].GetComponent<Renderer>();
        hoodPose[i]=pose;hoodGlow[i]=glow;
        if(pose==512&&glow==0){horns[i].SetPropertyBlock(null);return;}
        hornProperties??=new MaterialPropertyBlock();
        V lip=w.mouths[i].localPosition;
        float angle=(open-1)*57*Deg2Rad;
        hornProperties.SetVector(Hood,new Vector4(lip.y+.02028f,lip.z+.05226f,Cos(angle),Sin(angle)));
        hornProperties.SetFloat(HornGlow,glow/512f);
        horns[i].SetPropertyBlock(hornProperties);
    }
    void GuideMouth(int i,V mouth){
        if(phase!=Moment.Wind)return;
        bool closed=(WindMask&(1<<i))==0;
        bool active=closed&&i==NextPipe;
        float intensity=windGuide[i]=active?MoveTowards(windGuide[i],1,dt*8):0;
        if(fx.Behind(mouth))return;
        float breath=.5f+.5f*Sin(3.6f*time-.45f*i);
        float scale=w.beds[1].lossyScale.x;
        V right=w.beds[1].right,front=-w.beds[1].forward;
        if(closed){
            var lip=w.mouths[i].position;
            Color mist=Color.Lerp(mint,pearl,breath*.49f);
            fx.Dot(lip+scale*(front*.063f-Y(.013f)),scale*.082f,Fade(mist,.21f+.18f*breath));
            for(int k=0;k<8;k++){
                float a=k*2.4f+time*1.1f;
                V puff=lip+scale*(front*(.047f+.024f*Cos(a))+right*(.041f*Sin(a))
                    -Y(.032f-.025f*Sin(2*a+time)));
                fx.Dot(puff,scale*.031f,Fade(mist,.19f+.14f*Cos(a)));
            }
        }
        if(intensity<.01f)return;
        V centre=mouth+front*(.068f*scale);
        fx.Ring(centre,scale*(.081f+.013f*breath),Fade(gold,intensity*(.68f+.30f*breath)));
        fx.Ring(centre,scale*.074f,Fade(mint,.77f*intensity),true);
        fx.Dot(centre,.089f*scale,Fade(mint,intensity*(.21f+.15f*breath)));
        // Twin arcs curl up from the lip and meet at the tip of a moving
        // chevron. No stream points toward the flowers until the release.
        float t=Repeat(time*.93f,1);
        float lift=.121f+Ease(0,.91f,t)*.084f;
        V apex=centre+Y(scale*lift);
        for(int side=-1;side<=1;side+=2){
            V root=centre+scale*(Y(.032f)+right*(side*.064f));
            V bend=centre+scale*(Y(.142f)+right*(side*.096f));
            fx.Stream(root,bend,apex,time,gold,.0026f*scale,.84f*intensity);
            V seed=AlongWind(root,bend,apex,t);
            fx.Dot(seed,.021f*scale,Fade(pearl,intensity*Sin(PI*t)));
            fx.CueLine(apex,apex+scale*(right*(side*.032f)-Y(.042f)),.004f*scale,Fade(pearl,intensity));
        }
        fx.Dot(apex,.037f*scale,Fade(mint,.75f*intensity));
    }
    void PollenFlight(int j,V leaf){
        int pipe=PipeFor(j);
        float t=(time-launch[j])/.82f;
        if(t<0)return;
        if(t>=1){
            launch[j]=-1;Landings++;opening[j]=.025f;landingAt[j]=time;
            audioTrack.violetMask|=1<<j;
            audioTrack.Bloom(j,Landings);audioTrack.Petal(j);
            if(phase==Moment.Wind&&PlayingHand)Haptic(HapticKind.Petal,.17f);
            fx.Burst(leaf,1,pearl);
            returnAt[j]=audioTrack.GridAfter(audioTrack.GridTime+.09f,2);
            if(phase==Moment.Wind&&j==FirstBloom)fx.Burst(leaf,.52f,gold);
            return;
        }
        V a=Mouth(pipe),push=launchPush[j]+steer[pipe]*(.22f*(1-t));
        V bend=WindBend(a,leaf,push);
        if(t>.54f){
            float arrival=Ease(.54f,1,t);
            fx.Ring(leaf,.128f-.083f*arrival,Fade(pearl,.88f*arrival),true);
        }
        WindRibbon(a,leaf,push,(.52f+.27f*windForce[pipe])*(1-Ease(.68f,1,t)));
        for(int k=0;k<15;k++){
            float u=Clamp01(t-.13f*Sin(PI*t)*(k/15f));
            float phase=k*2.4f+time*3;
            V pos=AlongWind(a,bend,leaf,u)+(eye.right*Cos(phase)+eye.up*Sin(phase))*(.087f*Sin(PI*t)*k/15);
            Pollen(pos,k%3==0?.016f:.012f,.95f,k);
        }
    }
    void DewReturn(int j,V a,V b){
        float u=(audioTrack.GridTime-returnAt[j])/audioTrack.Beat;
        if(u<0)return;
        if(u>=1){
            returnAt[j]=-1;fx.Burst(b,.71f,mint);
#if UNITY_EDITOR
            Returns++;
#endif
            return;
        }
        var bend=(a+b)*.5f+Y(.37f);
        var p=AlongWind(a,bend,b,u);
        lenses.Place(p,.025f,1.13f,V.Lerp(bend-a,b-bend,u));
        fx.Stream(a,bend,b,time,mint,.0017f,.63f);
    }
    // Local wind sweeps carry bright pollen through each flower centre,
    // in the same order as the hand. The concert uses its own choreography.
    void WindPetals(int j,V p,float t,float amount){
        var bed=w.beds[1];
        V right=bed.right*waveDirection.x,front=-bed.forward;
        float scale=bed.lossyScale.x;
        Color lilac=new Color(.95f,.59f,1);
        float glow=1-Ease(.09f,.58f,t);
        fx.Ring(p+front*.023f*scale,scale*(.054f+.115f*Ease(0,.54f,t)),Fade(pearl,glow));
        fx.Dot(p,.14f*scale,Fade(lilac,.7f*glow));
        for(int k=0;k<9;k++){
            float u=Clamp01((t-k*.024f)/.78f);
            float alpha=Sin(PI*u)*amount;
            if(alpha<.01f)continue;
            float a=2.4f*k+3.7f*u+j;
            V q=p+scale*(right*(u*(.22f+.036f*(k%4))+.04f*Cos(a))+
                Y(.34f*u-.19f*u*u+.061f*Sin(a))+front*(.071f+.055f*Cos(a*2)));
            V axis=(right*Sin(a)+V.up*Cos(a))*(.037f*scale*alpha);
            petals.Leaf(q,axis,V.Cross(front,axis)*.51f,front*(.014f*scale*alpha),Petals.Ink(k%3==1?0xffdfa0:0xda98ff,.91f));
            fx.Dot(q,.024f*scale,Fade(pearl,.86f*alpha));
        }
    }
    void Flowers(){
        // One shared gust for both eyes and every bed. Use exhibition time
        // so the local motion freezes on loss of tracking, like the music.
        float breeze=.115f+.069f*rain+.063f*Clamp01(audioTrack.swelling);
        Shader.SetGlobalVector(PlantWind,new Vector4(
            breeze*(.72f*Sin(2.16f*time)+.28f*Sin(4.8f*time)),
            breeze*(.71f*Sin(2.16f*time-1.67f)+.29f*Sin(3.15f*time)),
            .22f*Clamp(draft,-1,1),1));
        for(int i=0;i<6;i++){
            float hit=Clamp01(ring[2,i]);
            float gust=time-gustAt[i],wave=Ease(0,.11f,gust)*(1-Ease(.23f,1.22f,gust));
            V mouth=Mouth(i);
            GuideMouth(i,mouth);
            float wind=wave*windForce[i];
            if(wave>0&&!fx.Behind(mouth)){
                V prev=mouth;
                for(int j=0;j<23;j++){
                    float u=j/22f,a=u*10-gust*8;
                    V drift=w.beds[1].right*(steer[i].x*.24f*u*u);
                    V p=mouth+Y(.197f*u)+drift+(.028f+.059f*u)*
                        (w.beds[1].right*Cos(a)+w.beds[1].forward*Sin(a));
                    float strength=wave*(1-u*.73f);
                    fx.Line(prev,p,.0022f,Fade(mint,.78f*strength));
                    Pollen(p,.013f,strength,j);
                    prev=p;
                }
            }
            // Each column has its own damped response. Neighbours catch a
            // little of the gust without claiming another plant's note.
            float neighbour=0;
            for(int k=Max(0,i-1);k<=Min(5,i+1);k++){
                float at=time-gustAt[k]-.09f;
                if(k!=i&&at>0&&at<.71f)neighbour+=(i-k)*Sin(at*8)*(1-at/.71f);
            }
            float target=-steer[i].x*(34*wind+14*wave)+wave*4*Sin(gust*9)+hit*3*Sin(time*10+i)+neighbour*4;
            if(blowing==i)target-=steer[i].x*windPower*12;
            float h=Min(.08f,dt),omega=16+i*.55f,kappa=h*omega;
            leanRate[i]=(leanRate[i]+omega*kappa*(target-pipeLean[i]))/(1+1.19f*kappa+kappa*kappa);
            pipeLean[i]+=h*leanRate[i];
            // Reserve 52 mm lateral travel at each mouth so that neighbouring
            // bonnets cannot sweep through one another during fast releases.
            float limit=Atan(.052f/(w.mouths[i].localPosition.y*w.pipes[i].localScale.y))*Rad2Deg;
            float sideways=Clamp(Sin(time*1.72f+i)*1.4f-3*draft+pipeLean[i],-limit,limit);
            w.pipes[i].localRotation=Quaternion.Euler(-hit*4+wind*(steer[i].y*23-14),0,sideways);
#if UNITY_EDITOR
            if(wind>.08f&&Abs(pipeLean[i])>.14f)MotionObserved(2,i);
#endif
            bool unlocked=(WindMask&(1<<i))!=0;
            float lift=time-hoodAt[i],release=Max(0,lift-.17f);
            float pop=release<.93f?.38f*Exp(-release*7.9f)*Sin(release*19):0;
            float open=unlocked?Ease(0,.17f,lift)+pop:blowing==i?.19f*liftPressure:0;
            SetHood(i,open,Max(hit*.77f,wind)+.28f*windGuide[i]);
            if(hit>.035f){
                float u=1-hit;
                fx.Ring(mouth+Y(.086f*u),.06f+.144f*u,Fade(mint,Sqrt(hit)),true);
                fx.Ring(mouth+Y(.046f*u),.048f+.098f*u,Fade(Color.white,hit),true);
                fx.Burst(mouth,hit*.68f,mint);
            }
        }
        bool blooming=true;
        for(int j=0;j<6;j++){
            int pipe=PipeFor(j);V leaf=LeafPoint(j);
            if(launch[j]>=0)PollenFlight(j,leaf);
            if(returnAt[j]>=0)DewReturn(j,w.petals[j].position,Mouth(pipe));
            float glow=Clamp01(ring[4,j]);
            float age=time-landingAt[j],chime=time-chimeAt[j];
            float settle=age<.92f?Sin(age*13)*Exp(-age*4.5f):0;
            float nod=chime<1?Sin(chime*16)*Exp(-chime*4):0;
            float pulse=time-nodAt[j];
            float travelling=pulse>=0&&pulse<1.15f?Sin(9*pulse)*Exp(-pulse*3.61f)*nodForce[j]:0;
            bool gusting=phase==Moment.Wind&&pulse>=0&&pulse<1.12f;
            float lift=gusting?Ease(0,.13f,pulse)*(1-Ease(.27f,.88f,pulse)):0;
            if(gusting){
                travelling=Sin(8.3f*pulse)*Exp(-pulse*2.8f)*nodForce[j]*(1-Ease(.79f,1.12f,pulse));
                glow=Max(glow,.9f*lift);
            }
            float press=settle+.81f*nod;
            w.rosettes[j].localScale=V.Scale(rosetteScale[j],new V(1,1-.19f*press,1));
            w.rosettes[j].localRotation=Quaternion.Euler(7*press,0,(j%2==0?1:-1)*4*press);
            if(opening[j]>0)opening[j]=Min(1,opening[j]+dt*2.65f);
            if(opening[j]<1)blooming=false;
            float growth=Ease(0,1,opening[j]);
            V gaze=V.zero;
            if(growth>.2f&&time-gazeAt<.55f&&phase==Moment.Wind)
                gaze=V.ClampMagnitude(gazeTarget-VioletAim(j),.76f)*(1-Ease(.12f,.55f,time-gazeAt));
            flowerLook[j]=V.Lerp(flowerLook[j],gaze,1-Exp(-dt*7.6f));
            float concert=phase>=Moment.Concert?Ease(RainAudio.Entry,RainAudio.Entry+4.4f,audioTrack.Now):0;
            float size=Max(.004f,growth*(.69f+.31f*concert));
            var stem=w.blooms[j];
            stem.localScale=new V(1,size,1);
            float direction=phase==Moment.Concert?Cos(audioTrack.DancePhase*.25f):waveDirection.x;
            stem.localRotation=Quaternion.Euler(5*settle+6*nod-(gusting?14:31)*travelling,0,
                1.3f*Sin(time*2.84f+j)+glow*2.4f*Sin(time*15+j)+7*nod-(gusting?41:22)*direction*travelling);
#if UNITY_EDITOR
            if(growth>.95f&&Abs(travelling)>.062f)MotionObserved(4,j);
#endif
            var flower=w.petals[j];
            float unfurl=Ease(.16f,.97f,opening[j]);
            float breadth=.28f+.72f*unfurl+.11f*Sin(PI*unfurl)+.095f*nod;
            flower.localScale=new V(breadth,1/size,breadth)*(size*(1+glow*.28f+audioTrack.swelling*.16f));
            flower.localRotation=Quaternion.Euler(flowerLook[j].y*25,
                (j%2==0?1:-1)*(39*(1-unfurl)+8*nod)-flowerLook[j].x*34,0);
            fx.Set(w.rosettes[j],glow*.85f+growth*.12f);
            fx.Set(flower,glow*.89f+growth*.15f,1-unfurl);
            if(growth>.02f){
                V p=flower.position;
                if(gusting)WindPetals(j,p,pulse,growth);
                if(age<.93f){
                    float openingPulse=Ease(.08f,.93f,age);
                    fx.Ripple(leaf,.044f+.159f*openingPulse,Fade(mint,(1-openingPulse)*.72f));
                }
                if(chime<.78f){
                    float u=chime/.78f,flare=Sin(PI*u);
                    if(phase==Moment.Concert)
                        fx.Ripple(p-Y(.027f),.03f+.137f*u,new Color(.88f,.53f,1,.49f*flare));
                    for(int k=0;k<5;k++){
                        float a=k*PI*.4f+u*1.3f;
                        V spoke=eye.right*Cos(a)+eye.up*Sin(a);
                        V q=p+spoke*(.031f+.104f*u)+V.up*(.23f*u-.13f*u*u);
                        petals.Leaf(q,spoke*(.021f*flare),V.Cross(eye.forward,spoke)*(.009f*flare),
                            -eye.forward*(.006f*flare),Petals.Ink(0xe1a2ff,.61f));
                    }
#if UNITY_EDITOR
                    if(phase==Moment.Concert&&flare>.31f&&(scattered&(1<<j))==0){
                        scattered|=1<<j;ConcertPetals+=5;
                    }
#endif
                }
                fx.Dot(p,size*.139f,new Color(.86f,.38f,1,.37f+.53f*glow));
                if(glow>.05f){
                    fx.Ring(p,.054f+.062f*(1-glow),new Color(1,.71f,1,glow));
                    fx.Burst(p,glow*.76f,pearl);
                }
            }
        }
        if(phase==Moment.Wind&&blooming&&Gusts==6&&Landings==6&&!FreeB){
            ResetGust();windDone=0;lastWaveMove=-10;ProgressMade();
        }
    }
}
}
