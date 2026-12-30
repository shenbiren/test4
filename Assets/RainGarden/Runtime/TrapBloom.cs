using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // The bug sits on the wand ray at the depth of the mouths. The dash is
    // purely visual, so a dodging tail never steals the visitor's next hit.
    void Fly(){
        var bed=w.beds[2];
        if(ClimaxAge>=0){
            float u=Clamp01(1-FillLeft/FillDuration);
            V middle=V.Lerp(launchPoint,OrbCenter,.52f)+Y(1.39f)-bed.forward*.21f;
            float leap=1-Pow(1-Clamp01(u/.70f),1.8f);
            float side=direction<0?-1:1;
            firefly=AlongWind(launchPoint,middle,OrbCenter,leap);
            firefly+=bed.right*(side*.17f*Sin(3*PI*leap)*Sin(PI*leap));
            V prev=firefly;
            for(int k=1;k<=16;k++){
                float r=k/16f,t=Max(0,leap-.34f*r);
                V p=AlongWind(launchPoint,middle,OrbCenter,t);
                p+=bed.right*(side*.17f*Sin(3*PI*t)*Sin(PI*t));
                float a=(1-r)*(1-Ease(.46f,.68f,u));
                fx.Line(prev,p,.006f*a,Fade(gold,a));fx.Dot(p,.036f*a,Fade(pearl,a));prev=p;
            }
            return;
        }
        V wand=WandTip;
        V rest=wand+eye.up*(.049f+.014f*Sin(time*6.1f))+eye.right*(.024f*Cos(time*3.55f));
        V hover=rest;
        if(PlayingHand){
            V local=bed.InverseTransformPoint(aim);
            if(spatialPointer||Magnetized){
                if(Abs(local.x)<1.44f&&local.y>-.05f&&local.y<.99f)
                    hover=aim-eye.forward*.065f+Y(.025f);
            }else if(Abs(hand.local.x)<.70f&&Abs(hand.local.y)<.37f)
                hover=aim+Y(.024f);
        }
        float elapsed=time-dodgeAt;
        if(dodgeJaw>=0&&elapsed>=0&&elapsed<.43f){
            float t=elapsed/.43f;
            V p=Jaw(dodgeJaw)-eye.forward*.071f;
            float sign=Abs(handSpeed.x)>.16f?Sign(handSpeed.x):dodgeJaw%2==0?1:-1;
            V crest=p+Y(.28f)+bed.right*(.098f*sign);
            float dodge=Sin(PI*Pow(t,.69f));
            hover=V.Lerp(p,hover,Ease(0,.83f,t))+(crest-p)*dodge;
            fx.Stream(p,crest,hover,time,gold,.0025f,.71f*dodge);
        }else if(HelpLevel>=2&&TargetTrap>=0){
            float pulse=Repeat((Stall-6)*.44f,1);
            float u=Ease(.10f,.48f,pulse)*(1-Ease(.55f,.85f,pulse));
            V mouth=Jaw(TargetTrap)+Y(.057f);
            hover=AlongWind(hover,V.Lerp(hover,mouth,.5f)+Y(.25f),mouth,u);
        }
        if(LapActive){
            // The flight is visual only. Starting the sweep immediately
            // hands the firefly back to the real ray, with no input lock.
            float f=(time-lapAt)/.91f;
            float a=2*PI*Ease(.15f,.84f,f);
            V pivot=wand+eye.forward*.16f+eye.up*.065f;
            V delta=pivot-eye.position;
            if(V.Dot(delta,eye.forward)<.38f)pivot+=eye.forward*(.38f-V.Dot(delta,eye.forward));
            V orbit=pivot+eye.right*(.084f*Cos(a))+eye.up*(.053f*Sin(a))+eye.forward*(.058f*Sin(a));
            V swoop=AlongWind(lapFrom,V.Lerp(lapFrom,orbit,.5f)+Y(.19f),orbit,Ease(0,.28f,f));
            hover=V.Lerp(swoop,hover,Ease(.72f,1,f));
            fx.Dot(hover,.037f,Fade(gold,.67f));
            for(int k=1;k<=8;k++){
                float tail=a-k*.104f;
                V p=pivot+eye.right*(.084f*Cos(tail))+eye.up*(.053f*Sin(tail))+eye.forward*(.058f*Sin(tail));
                fx.Dot(p,.014f,Fade(pearl,(1-k/9f)*Ease(.2f,.34f,f)*(1-Ease(.72f,.86f,f))));
            }
        }else if(!ArcReady&&time-missedAt<.30f)
            hover+=Y(.085f*Sin(PI*(time-missedAt)/.30f));
        if(ArcReady&&relayAt>=0)hover=Jaw(NextCharge)+Y(.087f);
        firefly=hover+eye.up*(.012f*Cos(8*time))+eye.right*(.009f*Sin(12*time));
    }
    bool TrapSpirit(V wand,out V point,out float alpha){
        point=wand;alpha=1;
        if(phase!=Moment.Beat)return false;
        point=firefly;
        if(ClimaxAge>=0)alpha=1-Ease(.53f,.71f,1-FillLeft/FillDuration);
        return true;
    }
    void DrawFirefly(V p,float opacity){
        if(opacity<.01f||fx.Behind(p))return;
        float scale=Clamp(V.Distance(eye.position,p)*.76f,.54f,1.42f)*opacity;
        float lean=.1f*Sin(5*time)+Clamp(.16f*handSpeed.x,-.55f,.55f);
        V x=(eye.right*Cos(lean)-eye.up*Sin(lean))*scale;
        V y=(eye.up*Cos(lean)+eye.right*Sin(lean))*scale;
        V z=eye.forward*scale;
        float beat=.5f+.5f*Sin(9*time);
        V head=p+y*.012f,tail=p-y*.021f;
        fx.Dot(tail,(.086f+.026f*beat)*scale,Fade(gold,.55f+.21f*beat));
        fx.Dot(tail,.041f*scale,pearl);
        fx.Dot(head,.038f*scale,gold);
        fx.Dot(p,.031f*scale,pearl);
        for(int side=-1;side<=1;side+=2){
            V across=x*side;
            V feeler=head+y*.031f+across*.022f;
            V corner=head+y*.028f+across*.009f;
            fx.Line(head,corner,.0012f*scale,gold);
            fx.Line(corner,feeler,.0011f*scale,gold);
            fx.Dot(feeler,.010f*scale,pearl);
            V eyeSpot=head+across*.006f-z*.007f;
            fx.Dot(eyeSpot,.012f*scale,new Color(.08f,.154f,.16f));
            fx.Dot(eyeSpot+y*.001f+across*.001f,.003f*scale,pearl);
            for(int wing=0;wing<2;wing++){
                float beatAngle=Sin(42*time-wing*.83f);
                V span=across*(wing==0?.058f:.041f)+y*((wing==0?.026f:-.013f)+.015f*beatAngle)+z*(.024f*beatAngle);
                V a=p,b=p;
                for(int k=1;k<=9;k++){
                    float u=k/9f;
                    V mid=p+span*u+z*(.008f*Sin(PI*u));
                    V width=y*((wing==0?.014f:.009f)*Sin(PI*u));
                    V c=mid+width,d=mid-width;
                    fx.Veil(a,c,d,b,Fade(mint,.27f+.11f*u));
                    fx.Line(a,c,.0014f*scale,Fade(pearl,.94f));
                    fx.Line(b,d,.0009f*scale,Fade(mint,.76f));
                    a=c;b=d;
                }
                fx.Line(p,a,.0008f*scale,Fade(pearl,.61f));
            }
        }
    }
    void GlowMouth(int i){
        float pulse=.5f+.5f*Sin(trapClock*4.8f+.32f*i);
        float scale=w.beds[2].lossyScale.x;
        V p=Jaw(i)-eye.forward*(.061f*scale);
        fx.Ring(p,(.117f+.015f*pulse)*scale,Fade(gold,.65f+.29f*pulse));
        fx.Dot(p,.116f*scale,Fade(gold,.21f+.16f*pulse));
        for(int j=0;j<2;j++){
            int idx=2*i+j;
            V tip=w.sensors[idx].position;
            Transform jaw=w.jaws[idx];
            var root=tip-jaw.up*.027f;
            fx.Line(root,tip,.002f,Fade(gold,.81f));
            fx.Dot(tip,(.020f+.008f*pulse)*scale,pearl);
            for(int k=-2;k<=2;k++){
                V rim=jaw.TransformPoint(new V((2*j-1)*(.117f-.009f*k*k),.017f,.030f*k));
                fx.Line(root,rim,.0013f,Fade(gold,.53f+.27f*pulse));
                fx.Dot(rim,.015f*scale,Fade(pearl,.86f));
            }
        }
    }
    void GoldArc(){
        float pulse=.5f+.5f*Sin(time*4.7f);
        float scale=w.beds[2].lossyScale.x;
        V lift=(Y(.082f)-eye.forward*.038f)*scale;
        for(int i=0;i<8;i++){
            bool stored=(direction<0?7-i:i)<charged;
            bool next=i==NextCharge||charged==0&&i==7;
            float strength=next?.58f+.39f*pulse:stored?.81f:.22f;
            fx.Dot(Jaw(i),(stored?.117f:.096f)*scale,Fade(stored||next?gold:mint,strength));
            if(next)GlowMouth(i);
            if(i==0)continue;
            V a=Jaw(i-1)+lift,b=Jaw(i)+lift;
            if(direction<0)(a,b)=(b,a);
            V mid=(a+b)*.5f+Y(.035f*scale);
            V p=a;
            for(int k=1;k<=6;k++){
                V q=AlongWind(a,mid,b,k/6f);
                fx.CueLine(p,q,.0042f*scale,Fade(gold,stored?.96f:.76f));p=q;
            }
            fx.Stream(a,mid,b,time,gold,.0017f,stored?.82f:.51f);
        }
        // Retrace from the first missing jaw when tracking resumes.
        float t=Repeat((trapClock-arcStarted)*.64f,1);
        float along=Lerp(charged,7,Ease(.03f,.94f,t));
        if(direction<0)along=7-along;
        int segment=Min(FloorToInt(along),6);
        V start=Jaw(segment)+lift,end=Jaw(segment+1)+lift;
        V tip=AlongWind(start,(start+end)*.5f+Y(.035f*scale),end,along-segment);
        fx.Dot(tip,.083f*scale,Fade(gold,.85f));
        fx.Dot(tip,.033f*scale,pearl);
    }
    void SnapStars(int i,float hit,bool brilliant){
        V p=Jaw(i);
        float scale=w.beds[2].lossyScale.x;
        fx.Burst(p,hit,brilliant?gold:mint,(brilliant?.21f:.13f)*scale);
        if(!brilliant)return;
        for(int k=0;k<9;k++){
            float a=2.4f*k+i*.73f;
            V d=new V(.157f*Cos(a),.16f+.078f*Sin(a*4),.129f*Sin(a));
            V pos=p+scale*(d*(1-hit)+Y(.124f*Sin(PI*hit)));
            float radius=scale*(.014f+.009f*(k%3))*Sqrt(hit);
            fx.Dot(pos,radius,Fade(gold,hit));
            V longRay=eye.up*radius,shortRay=eye.right*(radius*.56f);
            fx.Line(pos-longRay,pos+longRay,radius*.067f,Fade(pearl,hit));
            fx.Line(pos-shortRay,pos+shortRay,radius*.081f,Fade(pearl,hit));
        }
    }
    // The fill and the first concert downbeat meet at the same world point.
    // A deterministic seed gives both eyes the same particles at every time.
    static float Seed(int i,float step)=>Repeat(i*step+.129f,1);
    static Color PollenTint(int k)=> (k%7) switch {
        0 or 1=>new Color(1,.59f,.89f),
        2=>mint,3 or 4=>gold,_=>pearl
    };
    void GatherLight(float progress){
        V core=OrbCenter;
        float size=Ease(.16f,.90f,progress);
        var bed=w.beds[2];
        for(int i=0;i<190;i++){
            float start=Seed(i,.618034f)*.57f;
            float flight=Clamp01((progress-start)/(.32f+.12f*Seed(i,.366025f)));
            if(flight<=0||flight>=1)continue;
            float convergence=Ease(0,1,flight);
            float angle=i*2.39996f+flight*(1.31f+1.9f*Seed(i,.0791f));
            float radius=(.45f+.52f*Seed(i,.30837f))*(1-convergence)+size*.106f;
            float h=Lerp(-.47f,.58f,Seed(i,.1743f))*(1-convergence);
            V arc=core+bed.right*(radius*Cos(angle))+bed.forward*(.68f*radius*Sin(angle))+
                Y(h+.14f*Sin(PI*flight)*Sin(angle*.7f));
            V source=Jaw(i%8)+Y(.06f);
            V p=V.Lerp(source,arc,Ease(0,.42f,flight));
            if(i%3==0)p=arc;
            float light=Ease(0,.15f,flight)*(1-Ease(.76f,1,flight));
            if((p-eye.position).sqrMagnitude<.16f)continue;
            Color ink=PollenTint(i);
            fx.Dot(p,(.024f+.044f*Seed(i,.414214f))*Sqrt(light),Fade(ink,light));
            if(i%4==0)fx.Glint(p,.028f,Fade(pearl,.92f*light));
        }
        RadiantSphere(core,size,0);
    }
    void RadiantSphere(V core,float gathered,float t){
        float clear=Ease(.065f,.78f,t);
        float release=Ease(.68f,1.82f,t);
        float fade=1-Ease(.85f,1.70f,t);
        float radius=Lerp(.021f,.31f,gathered)+.118f*Ease(.20f,1.17f,t)+.115f*release;
        float glow=Ease(0,.32f,gathered)*fade;
        fx.Orb(core,radius,glow,clear,time);
        if(gathered<.002f)return;
        V towards=(eye.position-core).normalized;
        // Broad warm spill sits behind the performer. The lit surface opens
        // from the centre so her face is visible while the rim is still intact.
        V behind=core-towards*radius;
        fx.Dot(behind,radius*2.56f,Fade(gold,.91f*glow));
        fx.Dot(behind,radius*1.87f,Fade(new Color(1,.61f,.89f),.76f*glow));
        fx.Dot(core,radius*1.63f,Fade(pearl,glow*(1-clear)));
        // Low-discrepancy points on a rotating sphere. Motes leave the surface
        // on individual tangents, never along a wire or a latitude ring.
        for(int i=0;i<168;i++){
            float seed=Seed(i,.618034f);
            float y=2*Seed(i,.7548777f)-1,span=Sqrt(Max(0,1-y*y));
            float life=Ease(seed*.73f,seed*.73f+.245f,gathered);
            if(life<=0)continue;
            float drift=Ease(.41f+.66f*seed,1.56f+.44f*seed,t);
            float theta=i*2.399963f+time*.83f+drift*1.7f+.14f*Sin(i+time*1.4f);
            V n=new V(span*Cos(theta),y,span*Sin(theta));
            float shell=radius*(.95f+.094f*Seed(i,.574925f));
            V p=core+n*(shell+drift*(.16f+.54f*seed))+Y(.41f*drift);
            // Thin out foreground motes as soon as the character appears.
            float face=V.Dot(towards,n);
            float alpha=life*(1-drift)*(.61f+.35f*Sin(4*time+i))*
                Lerp(1,.14f,clear*Ease(.16f,.79f,face));
            if((p-eye.position).sqrMagnitude<.16f||alpha<.012f)continue;
            fx.Dot(p,.026f+.030f*seed,Fade(PollenTint(i),alpha));
            if(i%6==0)fx.Glint(p,.018f+.022f*seed,Fade(pearl,alpha));
        }
    }
    void ReleaseLight(float t){
        if(t>=2.02f){fx.HideOrb();return;}
        V center=OrbCenter;
        if(OnStage)center=V.Lerp(center,dancer.position+Y(.77f*dancer.localScale.y),Ease(0,.84f,t));
        RadiantSphere(center,1,t);
    }
}
}
