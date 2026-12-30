using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    [Header("导演 · 自由演奏")]
    public bool adaptivePacing=true;
    public bool assistance=true;
    public float VisitTime=>time;
    // A second gesture earns one more bar. Further gestures play normally
    // but cannot keep a group waiting indefinitely.
    bool encore,firstAttempt;
    int failedPulls;
    float BarSeconds=>4*audioTrack.Beat;
    float ExtraBar=>adaptivePacing&&encore?BarSeconds:0;
    bool LeaveA=>HarpDwell>=BarSeconds+ExtraBar;
    // Even the last invited wave gets time to finish before the handover.
    float FlowerSeconds=>Max(7.5f,Max(4.55f+ExtraBar,firstWaveDwell+2.6f));
    bool LeaveB=>WindDwell>=FlowerSeconds;
    bool FacingNext=>V.Dot(eye.forward,(w.Center(area+1)-eye.position).normalized)>.72f;
    public float Stall=>Max(0,time-lastProgress);
    bool NeedAction=>phase switch {
        Moment.Welcome or Moment.Leaf=>!Dripping,
        Moment.Weave=>!FreeA,
        Moment.Wind=>Gusts<6,
        Moment.Beat=>RhythmReady&&Charged<8,
        _=>false
    };
    // The first drop belongs to the visitor. Until their first trigger
    // attempt, keep demonstrating and widening the target without starting.
    public int HelpLevel=>!assistance||!NeedAction?0:
        Stall>=15&&(phase!=Moment.Welcome||firstAttempt)?4:
        Stall>=10?3:Stall>=6||failedPulls>=2?2:Stall>=3?1:0;
    float Tolerance=>HelpLevel<3?1:1+.6f*Ease(10,12,Stall);
    bool AssistNow=>PlayingHand&&HelpLevel>=4;
    public bool TitleVisible=>FirstRainAt>=0&&time>=FirstRainAt+.18f&&time<FirstRainAt+4.4f&&phase<=Moment.Weave;
    public bool Standby=>phase==Moment.Farewell&&spatialPointer;
    public int SpiritStage=>phase>=Moment.Concert?4:FreeB||phase>=Moment.Crossing?3:
        FreeA||phase>=Moment.Across?2:FirstRainAt>=0?1:0;
    public V SpiritPoint=>spirit;
    bool guideVisible,followingSpirit;
    V guidePoint,spirit,spiritVelocity;
    float wingSize,skirtSize;
    V WandTip {
        get {
            if(spatialPointer&&!controllerAway&&ValidRay(pointer))return pointer.GetPoint(.136f);
            V offset=eye.right*.16f-eye.up*.13f+eye.forward*.49f;
            if(hadHand&&Finite(aim))offset=V.Lerp(offset,(aim-eye.position).normalized*.55f,.53f);
            return eye.position+offset;
        }
    }
    void ResetDirector(){
        firstAttempt=false;
        guideVisible=followingSpirit=false;spiritVelocity=V.zero;wingSize=skirtSize=0;
    }
    void Chapter(int station){
        Restart();
        if(station==0)return;
        if(station==3)OpenEnsemble();else UnlockPlants(station==1?0:1);
        Set(station==1?Moment.Wind:station==2?Moment.Beat:Moment.Concert);
        if(station==3){
            rain=0;
            audioTrack.EndRain();audioTrack.ConcertFanfare();
        }
        for(int k=0;k<3;k++)fx.SetStage(k,k<station?2:k==station?1:0,0);
        StopHaptic();
    }
    void FarewellDew(){
        // The last points of light settle at the plants in world space.
        if(age>=5)return;
        for(int j=0;j<48;j++){
            float t=Clamp01((age+.65f-1.57f*Repeat(j*.618034f,1))/3.95f);
            if(t<=0||t>=1)continue;
            V root=(j%3) switch {
                0=>w.beads[j/3%6].position,
                1=>w.petals[j/3%6].position,
                _=>Jaw(j/3%8)
            };
            float a=j*2.4f+1.8f*t;
            V p=root+new V(.117f*Cos(a),(.23f+.28f*Repeat(j*.4142f,1))*(1-t),.117f*Sin(a));
            fx.Dot(p,.008f+.008f*Repeat(j*.732f,1),Fade(gold,.69f*Sin(PI*t)));
        }
    }
    void DrawDew(V p,float radius){
        if(radius<.0005f)return;
        lenses.Place(p,radius,1.06f+.047f*Sin(5*time));
        fx.Dot(p,2.13f*radius,Fade(mint,.47f));
        fx.Dot(p+eye.up*radius*.12f,radius*.64f,Fade(pearl,.93f));
        for(int i=0;i<4;i++){
            float a=3*time+1.57f*i;
            fx.Dot(p+(eye.right*Cos(a)+eye.up*Sin(2*a))*.52f*radius,radius*.21f,Fade(gold,.8f));
        }
    }
    void Demonstrate(ref V point){
        float f=Repeat((failedPulls>=2?Stall:Stall-6)/2.25f,1),u=Ease(.15f,.79f,f);
        V a,b;
        if(phase<=Moment.Leaf){
            int i=RainMask==0?0:1;a=w.tips[i].position;b=Cup(i);
        }else if(phase==Moment.Weave){
            a=n<3?w.beads[2*n].position:w.Silk(1,.1f);
            b=n<3?w.beads[2*n+1].position:w.Silk(1,.9f);
        }else if(phase==Moment.Wind){
            a=Mouth(NextPipe);b=a+Y(.22f);
        }else{
            a=Jaw(TargetTrap>=0?TargetTrap:Max(0,NextCharge));
            b=TargetTrap>=0?a+Y(.13f):Jaw(direction<0?0:7);
        }
        float pulse=.5f+.5f*Sin(3.6f*time);
        fx.Dot(a+Y(.013f*pulse),.074f+.045f*pulse,Fade(mint,.41f+.37f*pulse));
        if(HelpLevel<2)return;
        V bend=(a+b)*.5f+Y(phase==Moment.Weave?-.038f:.125f);
        fx.Stream(a,bend,b,time,gold,.0021f,.6f);
        point=V.Lerp(point,AlongWind(a,bend,b,u),Ease(0,.15f,f)*(1-Ease(.79f,1,f)));
    }
    void Companion(bool travelling){
        if(phase==Moment.Farewell){FarewellDew();return;}
        if(phase==Moment.Concert)return;
        V wand=WandTip;
        float theta=time*2.8f;
        V target=wand+eye.up*(.034f+.012f*Sin(theta));
        if(FirstRainAt<0){
            target=Dripping?Droplet:Magnetized?hoverPoint:target+eye.forward*.10f;
        }else if(phase<=Moment.Weave){
            float u=Ease(FirstRainAt,FirstRainAt+.83f,time);
            float step=Repeat(time*.77f,4);
            int row=2-Abs(2-FloorToInt(step));
            V curiosity=w.tips[RainMask==1?1:0].position+Y(.085f+.064f*Sin(theta))+eye.right*(.16f*Cos(theta));
            if(StringMask!=0)curiosity=w.Silk(row,.5f+.33f*Cos(time*1.58f))+Y(.07f+.17f*Sin(PI*Repeat(step,1)));
            target=AlongWind(Cup(0),Cup(0)+Y(.46f),curiosity,u);
        }else if(phase==Moment.Wind){
            int j=FirstBloom>=0?FirstBloom:2;
            if(VioletMask==63)j=RoundToInt(2.5f+2.5f*Sin(time*1.17f));
            target=(Gusts<6?Mouth(NextPipe):w.petals[j].position)+Y(.107f+.05f*Sin(theta))+eye.right*(.072f*Cos(theta));
        }
        float opacity=1;
        bool exact=TrapSpirit(wand,out V trapPoint,out opacity);
        if(exact)target=trapPoint;
        if(guideVisible){target=guidePoint;opacity=1;}
        else if(!exact&&!travelling&&!BendingLeaf&&HelpLevel>0)Demonstrate(ref target);
        if(!followingSpirit||exact||Dripping&&FirstRainAt<0||(target-spirit).sqrMagnitude>6.25f){
            spirit=target;spiritVelocity=V.zero;followingSpirit=true;
        }else spirit=V.SmoothDamp(spirit,target,ref spiritVelocity,FirstRainAt<0?.104f:.143f,5,dt);
        if(phase==Moment.Beat&&!travelling){DrawFirefly(spirit,opacity);return;}
        if(FirstRainAt<0){
            if(BendingLeaf)return;
            if(!Dripping)DrawDew(spirit,Magnetized||travelling||HelpLevel>=2?.028f:.011f);
            fx.Dot(spirit,.026f,Fade(gold,.73f+.23f*Sin(time*9)));return;
        }
        wingSize=MoveTowards(wingSize,SpiritStage>=2?1:0,dt*.94f);
        skirtSize=MoveTowards(skirtSize,SpiritStage>=3?1:0,dt*.83f);
        if(opacity<.01f||fx.Behind(spirit))return;
        float scale=opacity*Clamp(V.Distance(eye.position,spirit)*.8f,.54f,1.48f);
        V up=eye.up*scale,side=eye.right*scale,depth=eye.forward*scale;
        V p=spirit;
        fx.Dot(p,.062f*scale,Fade(gold,.72f));
        fx.Dot(p,.025f*scale,pearl);
        lenses.Place(p,.014f*scale,1.14f);
        fx.Dot(p+up*.022f,.019f*scale,pearl);
        // Two curved translucent wings with veins and a scalloped skirt.
        for(int j=-1;j<=1;j+=2){
            float flutter=Sin(time*19);
            V span=(side*(.056f*j)+up*(.037f+.021f*flutter)+depth*(.024f*flutter))*wingSize;
            V prev=p;
            for(int k=1;k<=10;k++){
                float u=k*.1f;
                var q=p+span*u+up*(.013f*Sin(u*PI)*wingSize);
                var lower=p+span*u-up*(.008f*Sin(u*PI)*wingSize);
                fx.Veil(p,prev,q,lower,Fade(mint,.19f*wingSize));
                fx.Line(prev,q,.00095f*scale,Fade(pearl,.81f*wingSize));
                prev=q;
            }
            fx.Line(p,p+span,.0008f*scale,Fade(gold,.78f*wingSize));
        }
        if(skirtSize>0)for(int k=0;k<6;k++){
            float a=k*PI/3+time*3.5f;
            V hem=(side*Cos(a)+depth*Sin(a))*.023f-up*(.029f+.005f*Cos(a*3+theta));
            fx.Stream(p,p+hem*.29f-up*.012f,p+hem*skirtSize,time,new Color(1,.58f,.94f),.0012f,.62f*skirtSize);
        }
    }
}
}
