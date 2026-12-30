using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    const float Slide=.255f,Plunge=.275f,RestAngle=24.5f;
    struct RainDrop { public float age; public V start,end; }
    struct Vibration {public float at,u,amplitude;}
    readonly RainDrop[] drops=new RainDrop[2];
    readonly int[] dewBeat=new int[2];
    readonly float[] turn=new float[2],rest=new float[2],weight=new float[2],caughtAt=new float[2];
    readonly V[] cupScale=new V[2];
    readonly Vibration[] waves=new Vibration[3];
    readonly float[] strumTime=new float[3];
    int grip,wetStrings,retractEnd,rimContact;
    float stretch,retractAt,guidePullAt,rollAt,rollAngle,harpDone;
    float grabAngle,pullPeak,leafVelocity,lastWaft,lastRecallNote,flowTime,sweepPeak;
    int sweepSign,windSign;
    V retractFrom,fallStart,leafGrab;
    bool rolling;
    public bool BendingLeaf{get;private set;}
    public int GuidedLeafMask{get;private set;}
    public int GuidedStringMask{get;private set;}
    public float HarpPower{get;private set;}
    public float HarpProgress{get;private set;}
    public int Glissandos{get;private set;}
    public int Strummed{get;private set;}
    public int PluckedMask{get;private set;}
    public int RimCalls{get;private set;}
    public V HarpAim(int j)=>BedAim(0,w.Silk(j,.5f));
    public V RimAim(int i)=>BedAim(0,Cup(i));
    public V BeadAim(int i)=>BedAim(0,w.beads[i].position);
    public V LeafAim(int i)=>BedAim(0,w.tips[i].position);
    public int RainMask=>audioTrack.waterMask;
    public int StringMask=>audioTrack.stringMask;
    public bool FreeA=>harpDone>=0;
    public float HarpDwell=>harpDone;
    public float FirstRainAt=>caughtAt[0];
    public bool Dripping=>rolling;
    public V Droplet{get;private set;}
    public float DropSize{get;private set;}
    public float Tension=>stretch;
    public bool Recoiling=>time-retractAt<.52f;
#if UNITY_EDITOR
    public int WetStrings=>wetStrings;
    public float LeafTurn(int i)=>turn[i];
    public bool Pulling=>stretch>=0&&audioTrack.Stretching;
    public float Bend(int j)=>Deflection(j,waves[j].u);
#endif
    void CancelPlants(){
        grip=blowing=-1;stretch=-1;
        BendingLeaf=false;HarpPower=0;lastWaft=-10;
        sweepSign=0;if(!FreeA)HarpProgress=0;
        rimContact=violetContact=0;
        ResetGust();
    }
    void ResetSilk(){
        CancelPlants();lastRecall=-10;recalling=0;
        Glissandos=Strummed=PluckedMask=RimCalls=wetStrings=0;
        GuidedLeafMask=GuidedStringMask=0;
        rolling=false;harpDone=guidePullAt=-1;retractAt=lastRecallNote=-10;
        HarpProgress=leafVelocity=flowTime=0;windSign=1;
        DropSize=0;Droplet=V.zero;
        System.Array.Fill(strumTime,-10);System.Array.Clear(waves,0,3);
        for(int j=0;j<6;j++){
            w.spires[j].localRotation=Quaternion.identity;fx.Set(w.spires[j],0);
        }
        for(int i=0;i<2;i++){
            var jar=w.pitchers[i];
            if(cupScale[i]==V.zero)cupScale[i]=jar.localScale;
            jar.localRotation=Quaternion.identity;jar.localScale=cupScale[i];
            var tip=ScaledTip(i);
            float dx=w.RestCup(i).x-w.leaves[i].localPosition.x;
            rest[i]=(Atan2(tip.x,tip.y)-Asin(Clamp(dx/new Vector2(tip.x,tip.y).magnitude,-1,1)))*Rad2Deg;
            turn[i]=i==0?-RestAngle:RestAngle;weight[i]=0;caughtAt[i]=-1;
            SetLeaf(i);fx.Set(w.leaves[i],0);fx.Set(jar,0);
            drops[i]=new RainDrop{age=-.4f-i*.34f};
            dewBeat[i]=i;
        }
    }
    V Cup(int i)=>w.pitchers[i].TransformPoint(w.CupAxis(i));
    V ScaledTip(int i)=>V.Scale(w.tips[i].localPosition,w.leaves[i].localScale);
    void SetLeaf(int i){
        // Twist the loaded blade around its chord, keeping the tip directly
        // above the throat when seated, even at the fullest weight.
        w.leaves[i].localRotation=Quaternion.Euler(0,0,rest[i]-turn[i])*
            Quaternion.AngleAxis((i==0?9:-9)*weight[i],ScaledTip(i));
    }
    V DropAt(int i,float below=.024f)=>w.tips[i].position-w.beds[0].TransformVector(Y(below));
    static V Fall(V a,V b,float u){
        var p=V.Lerp(a,b,u);p.y=Lerp(a.y,b.y,u*u);return p;
    }

    // Resolve all candidates before testing contact. The endpoint is magnetic,
    // while the measured stroke and velocity remain in the unwarped bed plane.
    void OfferPlants(){
        if(phase==Moment.Wind){OfferWind();return;}
        if(phase>Moment.Weave)return;
        if(phase!=Moment.Weave&&!rolling){
            int i=RainMask==0?0:1;
            if(BendingLeaf)Offer(Cup(i),RimAim(i),.112f);
            else Offer(w.tips[i].position,LeafAim(i),.14f,i==0?11f:8.5f);
        }
        if(grip<0&&!BendingLeaf)for(int i=0;i<2;i++)if((RainMask&(1<<i))!=0)
            Offer(Cup(i),RimAim(i),.077f);
        // Only the current pair attracts the ray. Tied strings neither steal
        // the next bead nor deflect the visitor's wind gesture.
        if(phase!=Moment.Weave||n>=3)return;
        for(int k=n*2;k<n*2+2;k++)if(k!=grip)
            Offer(w.beads[k].position,BeadAim(k),grip<0?.146f:.135f);
    }
    bool PlayingHand=>hadHand&&!blocked&&!rotating&&!controllerAway;
    bool Brushing=>PlayingHand&&allowStroke&&handDelta.magnitude>.084f*strokeScale*dt;
    bool Touching(V pad,float radius)=>PlayingHand&&(hand.local-pad).sqrMagnitude<radius*radius;
    bool Passes(V pad,float radius)=>Touching(pad,radius)||Brushing&&!hand.pressed&&
        SegmentGap(pad,lastHand-handDelta,lastHand)<radius*Tolerance;
    void Rain(){
        if(grip<0&&!BendingLeaf&&(phase!=Moment.Weave||hand.pressed))PlayCups();
        if(phase==Moment.Weave){Weave();return;}
        if(rolling)return;
        if(phase==Moment.Welcome&&!firstAttempt&&PlayingHand&&hand.pressed){
            firstAttempt=true;lastProgress=time;
        }
        int i=RainMask==0?0:1;
        bool near=Touching(LeafAim(i),.093f);
        if(!BendingLeaf&&near&&hand.pressed){
            BendingLeaf=true;leafGrab=lastHand;grabAngle=turn[i];
            leafVelocity=pullPeak=0;Haptic(.18f);lastProgress=time;
        }
        bool seated=false;
        float pull=0;
        if(BendingLeaf){
            // Keep the grab offset even when the acquisition cone snapped
            // the cursor to the tip. A held, stationary ray cannot bend it.
            V cup=RimAim(i),path=cup-leafGrab,travel=lastHand-leafGrab;
            pull=Clamp01(V.Dot(travel,path)/Max(.0025f,path.sqrMagnitude));
            // Accept the true end of the leaf's arc, vertically above the
            // rim, as well as pulling the wand all the way down to the cup.
            V endpoint=w.leaves[i].localPosition+Quaternion.Euler(0,0,rest[i])*ScaledTip(i);
            V aligned=BedAim(0,w.beds[0].TransformPoint(endpoint));
            float alignedGap=SegmentGap(lastHand,aligned,cup);
            pull=Max(pull,Ease(.16f,.03f,alignedGap)*Ease(.044f,.15f,travel.magnitude));
            if(pull>pullPeak+.06f){pullPeak=pull;lastProgress=time;}
            float gap=V.Distance(lastHand,cup);
            bool arrives=alignedGap<.052f*Tolerance||gap<(i==0?.142f:.116f)*Tolerance||
                SegmentGap(cup,lastHand-handDelta,lastHand)<.10f*Tolerance;
            seated=!hand.pressed&&(hand.held||hand.released)&&travel.magnitude>.06f&&pull>.57f&&arrives;
            // Give a stationary grip a little flex, without counting it as movement.
            float draw=Max(pull,Max(.105f,.92f*Ease(.235f,.135f,gap)));
            turn[i]=Lerp(turn[i],grabAngle*(1-draw),1-Exp(-dt*26));
            weight[i]=Lerp(weight[i],.14f+.86f*pull,1-Exp(-dt*17));
            ProcessHaptic(.32f+.28f*pull,.055f+.128f*pull+.013f*Sin(28*time)+.063f*Ease(.28f,.14f,gap));
            if(!hand.held&&!hand.pressed&&!seated){BendingLeaf=false;PullFailed();}
        }else{
            turn[i]=SmoothDamp(turn[i],i==0?-RestAngle:RestAngle,ref leafVelocity,.125f,320,dt);
            weight[i]=Lerp(weight[i],0,1-Exp(-dt*14));
            if(near)ProcessHaptic(.32f,.036f+.011f*Sin(31*time));
        }
        SetLeaf(i);
        if(!seated&&!AssistNow)LeafGuide(i,near,pull);
        if(!seated&&!AssistNow)return;
        if(!seated)GuidedLeafMask|=1<<i;
        BendingLeaf=false;leafVelocity=0;
        if(phase==Moment.Welcome)Set(Moment.Leaf);
        rollAt=time;rollAngle=turn[i];rolling=true;
        fallStart=V.zero;
    }
    void LeafGuide(int i,bool near,float pull){
        V tip=w.tips[i].position,cup=Cup(i);
        float scale=w.beds[0].lossyScale.x,pulse=.5f+.5f*Sin(time*3.7f);
        float active=BendingLeaf?1:near?.91f:.42f;
        fx.Set(w.leaves[i],.13f+.5f*active);
        if(!BendingLeaf){
            fx.Ring(tip,scale*(near?.046f:.055f+.013f*pulse),Fade(mint,.81f+.19f*pulse));
            fx.Dot(tip,.071f*scale,Fade(pearl,.49f+.35f*active));
            if(near)fx.Ring(tip,scale*.062f,Fade(pearl,.87f));
            // Let the idle demonstration reveal the destination after a stall.
            if(HelpLevel<2)return;
        }else{
            float growth=Ease(.02f,.78f,pull);
            float radius=scale*Lerp(.015f,.039f,growth);
            V bead=LeafBead(i,0);
            lenses.Place(bead,radius,1.12f+.18f*growth);
            fx.Dot(bead,radius*1.95f,Fade(mint,.56f));
            fx.Line(tip,aim,.0018f*scale,Fade(pearl,.67f));
        }
        V bow=V.Lerp(tip,cup,.5f)+Y(.115f*scale)+w.beds[0].right*((i==0?1:-1)*.047f*scale);
        fx.Stream(tip,bow,cup,time,gold,.0024f*scale,.7f+.24f*pull);
        float u=Repeat(time*.77f,1);
        fx.Dot(AlongWind(tip,bow,cup,u),.023f*scale,Fade(pearl,Sin(PI*u)));
        fx.Ring(cup,scale*(.151f-.042f*pull+.008f*pulse),Fade(gold,.68f+.29f*active),true);
        fx.Ring(cup,.098f*scale,Fade(mint,.35f+.61f*pull));
        if(BendingLeaf)fx.Dot(cup,.136f*scale,Fade(gold,.13f+.30f*pull));
    }
    V LeafBead(int i,float u){
        var leaf=w.leaves[i];
        V crest=GardenWorld.RainCrest(i);
        float a=leaf.TransformVector(crest).y,b=leaf.TransformVector(w.tips[i].localPosition).y;
        float summit=Clamp(a/(2*a-b),.57f,.82f);
        float s=Lerp(Lerp(summit,1,.62f),1,u*(.29f+.71f*u));
        V surface=leaf.TransformPoint(AlongWind(V.zero,crest,w.tips[i].localPosition,s));
        float tilt=PI*(.43f*Ease(0,.66f,u)+.57f*Ease(.83f,1,u));
        var offset=Y(Cos(tilt))-V.forward*Sin(tilt);
        // Keep the forming water on the visible side of the broad leaf.
        // Blend back to the exact release point before the free fall.
        V towardEye=(eye.position-surface).normalized;
        return surface+w.beds[0].TransformVector(offset*Lerp(.031f,.051f,u))+
            towardEye*(.052f*w.beds[0].lossyScale.x*(1-Ease(.39f,1,u)));
    }
    void RollRain(int i){
        float elapsed=time-rollAt,u=Clamp01(elapsed/Slide);
        turn[i]=rollAngle*(1-Ease(0,1,u));
        weight[i]=Lerp(weight[i],1,1-Exp(-dt*18));SetLeaf(i);
        var leaf=w.leaves[i];
        var bed=w.beds[0];
        const float release=.051f;
        if(u<1){
            // Follow the same quadratic midrib used by Flora.Jar, from
            // its broad shoulder to the tip. Gravity wins on the downslope.
            Droplet=LeafBead(i,u);
            DropSize=Lerp(.036f,.038f,u)*bed.lossyScale.x;
            if(PlayingHand)ProcessHaptic(.32f+.17f*u,.066f+.039f*u+.018f*Sin(time*42));
        }else{
            if(fallStart==V.zero)fallStart=DropAt(i,release);
            float v=Clamp01((elapsed-Slide)/Plunge);
            float spring=Sin(2*PI*v)*Exp(-v*2.7f);
            turn[i]=-Sign(rollAngle)*10*spring;weight[i]=1-Ease(0,.26f,v)-.76f*spring;SetLeaf(i);
            Droplet=Fall(fallStart,Cup(i),v);DropSize=.038f*bed.lossyScale.x;
            if(v>=1){CatchRain(i);return;}
        }
        fx.Set(leaf,.48f+u*.27f);
        lenses.Place(Droplet,DropSize,1+.32f*u);
        fx.Dot(Droplet,DropSize*1.81f,Fade(mint,.5f));
    }
    void CatchRain(int i){
        rolling=false;weight[i]=turn[i]=0;SetLeaf(i);caughtAt[i]=time;
        audioTrack.waterMask|=1<<i;audioTrack.SetLayer(0,i+1);
        audioTrack.AnnouncePart(0);audioTrack.Drop(i);
        ring[0,i]=1;
        fx.Set(w.leaves[i],0);Signal(Cup(i),mint,.32f,HapticKind.Drop);
        if(i==0){
            n=1;
            if(xr)Debug.Log("RAIN_VISIT firstDrop=1 titleDelay=0.18");
        }else Set(Moment.Weave);
        ProgressMade();
    }
    void TapJar(int i){
        if(phase==Moment.Weave&&FreeA)encore=true;
        audioTrack.Drop(i,1.07f);Signal(Cup(i),mint,.3f,HapticKind.Drop);RimCalls++;
    }
    void PlayCups(){
        if(!PlayingHand)return;
        for(int i=0;i<2;i++){
            int bit=1<<i;
            if((RainMask&bit)==0)continue;
            var p=RimAim(i);
            if(Passes(p,.077f)&&(hand.pressed||Brushing&&(rimContact&bit)==0))TapJar(i);
            if(Touching(p,.094f))rimContact|=bit;else rimContact&=~bit;
        }
    }

    void Weave(){
        Recoil();
        if(n==3){
            GatherWind();
            if(FreeA)FinishHarp();
            return;
        }
        int first=2*n;
        float scale=w.beds[0].lossyScale.x,pulse=.5f+.5f*Sin(time*4);
        for(int k=first;k<first+2;k++){
            var p=w.beads[k].position;
            fx.Bead(p,.024f*scale);fx.Dot(p,.062f*scale,Fade(gold,.4f+.21f*pulse));
            if(k!=grip)fx.Ring(p,(.037f+.009f*pulse)*scale,Fade(grip<0?gold:mint,.79f));
            if(grip<0&&hand.pressed&&Touching(BeadAim(k),.122f)){
                grip=k;retractAt=-10;guidePullAt=-1;pullPeak=0;
                Haptic(.095f);lastProgress=time;
            }
        }
        if(AssistNow&&guidePullAt<0){
            guidePullAt=time;grip=-1;
        }
        if(grip<0){
            V left=w.beads[first].position,right=w.beads[first+1].position;
            V mid=(left+right)*.5f-Y(.049f*scale);
            fx.Stream(left,mid,right,time,gold,.00155f*scale,.54f);
            if(guidePullAt>=0&&PlayingHand){
                float u=Ease(0,.78f,time-guidePullAt);
                if(u>=1){Connect(first,true);return;}
                Filament(left,V.Lerp(left,right,u)+Y(.043f*Sin(PI*u)*scale),u,.88f);
            }
            return;
        }
        V start=w.beads[grip].position,target=w.beads[grip^1].position;
        V a=BeadAim(grip),b=BeadAim(grip^1);
        float along=V.Dot(hand.local-a,b-a)/Max(.001f,(b-a).sqrMagnitude);
        stretch=Clamp01(along);
        if(stretch>pullPeak+.07f){pullPeak=stretch;lastProgress=time;}
        float offset=V.Distance(hand.local,V.Lerp(a,b,stretch));
        bool arrived=Touching(b,.122f)||SegmentGap(b,lastHand-handDelta,lastHand)<.12f*Tolerance;
        if(!hand.pressed&&(hand.held||hand.released)&&arrived&&stretch>.66f){
            Connect(grip,false);return;
        }
        if((!hand.held&&!hand.pressed)||offset>.32f*Tolerance||along>1.19f||along<-.22f){
            PullFailed();
            retractFrom=aim;retractEnd=grip;retractAt=time;
            audioTrack.Brush(aim,.16f+.12f*stretch);Haptic(.11f);
            grip=-1;stretch=-1;return;
        }
        float press=.035f+.033f*Ease(0,.2f,stretch)+.149f*Ease(.19f,.83f,stretch);
        float critical=Ease(.78f,.95f,stretch);
        ProcessHaptic(.46f+.49f*stretch,press+critical*(.082f+.035f*Sin(time*52)));
        V dragged=V.Lerp(aim,target,.39f*Ease(.23f,.09f,V.Distance(hand.local,b)));
        Filament(start,dragged,stretch,1);
        fx.Stream(dragged,(dragged+target)*.5f-Y(.034f*scale),target,time,mint,.0014f*scale,.45f);
        fx.Dot(target,.048f+.045f*stretch,Fade(mint,.56f+.4f*stretch));
    }
    void Filament(V start,V end,float taut,float opacity){
        V prev=start;
        for(int k=1;k<=30;k++){
            float u=k/30f;
            float slack=taut*(.024f+.157f*(1-taut)+.009f*Sin(time*17+u*6));
            V p=V.Lerp(start,end,u)-Y(slack*Sin(PI*u));
            fx.CueLine(prev,p,spatialPointer?.0037f:.0027f,Fade(pearl,opacity));
            fx.Dot(p,.023f,Fade(mint,.28f*opacity));
            if(k%6==0)fx.Bead(p,.0065f*opacity);
            prev=p;
        }
        lenses.Place(end,.024f*opacity,1.19f,end-start);
    }
    void Recoil(){
        if(!Recoiling)return;
        float u=(time-retractAt)/.52f;
        V home=w.beads[retractEnd].position;
        V tip=V.Lerp(retractFrom,home,Ease(0,.59f,u))-Y(.062f*Sin(PI*u));
        if(u<.67f)Filament(home,tip,1-u,1-Ease(.25f,.67f,u));
        for(int k=0;k<7;k++){
            V drift=(home-retractFrom)*(.19f+.32f*Sin(2.4f*k))+
                eye.right*(.143f*Cos(2.4f*k))+eye.up*(.11f+.22f*Sin(1.7f*k));
            V p=retractFrom+drift*u-Y(.41f*u*u);
            fx.Bead(p,.010f*(1-u));fx.Dot(p,.032f,Fade(gold,.89f*(1-u)));
        }
    }
    void Connect(int source,bool plant){
        int j=n++;
        grip=-1;stretch=guidePullAt=-1;
        audioTrack.stringMask|=1<<j;audioTrack.SetLayer(1,n);audioTrack.AnnouncePart(1);
        strumTime[j]=time;Vibrate(j,.5f,.099f);audioTrack.Pluck(j,plant?.81f:1);
        V end=w.beads[source^1].position;
        if(plant){GuidedStringMask|=1<<j;fx.Burst(end,.88f,mint);}
        else Signal(end,gold,.37f,HapticKind.StringPluck);
        ProgressMade();
    }
    void FinishHarp(bool leaving=false){
        harpDone+=dt;
        if(leaving||LeaveA){HarpPower=0;audioTrack.HarpWind(0);Set(Moment.Across);}
    }
    // A deliberate touch while looking back during the walk can produce
    // one quiet, grid-scheduled response, even when the ray spans all rows.
    void PluckRow(int j,float x,float wait,bool visitor){
        if(time-lastRecallNote<.33f)return;
        lastRecallNote=time;
        x=Clamp(x,.16f,.84f);strumTime[j]=time+wait;
        Vibrate(j,x,.076f,wait);audioTrack.Pluck(j,.68f,wait);
        if(visitor)Signal(w.Silk(j,x),gold,.19f,HapticKind.StringPluck,wait);
    }
    // The three strands run horizontally. Measure a single crossing of
    // the projected harp, using the raw ray before the rim magnets snap it.
    // Interpolate both crossings so a fast sweep can pass in one frame.
    static bool HarpGate(V from,V to,float x,float band){
        if((from.x-x)*(to.x-x)>0||Abs(to.x-from.x)<.00001f)return false;
        return Abs(Lerp(from.y,to.y,(x-from.x)/(to.x-from.x)))<=band;
    }
    void SweepHarp(){
        if(!PlayingHand||hand.pressed||!(hand.held||hand.released||FreeA&&allowStroke)){
            sweepSign=0;if(!FreeA)HarpProgress=0;return;
        }
        V to=lastHand-HarpAim(1),from=to-handDelta;
        float gate=.193f/Tolerance,band=.212f*Tolerance;
        int dir=handDelta.x<0?-1:1;
        if(sweepSign!=0&&sweepSign*to.x<sweepPeak-.086f)sweepSign=0;
        if(sweepSign==0&&HarpGate(from,to,-dir*gate,band)){
            sweepSign=dir;sweepPeak=-gate;
        }
        if(sweepSign!=0){
            if(sweepSign==dir&&HarpGate(from,to,dir*gate,band)){
                WakeHarp(dir,true);return;
            }
            if(Abs(to.y)>band||Abs(to.x)>gate+.02f)sweepSign=0;
            else sweepPeak=Max(sweepPeak,to.x*sweepSign);
        }
        if(!FreeA)HarpProgress=sweepSign==0?0:InverseLerp(-gate,gate,to.x*sweepSign);
    }
    void WakeHarp(int dir,bool visitor){
        sweepSign=0;windSign=dir;lastWaft=time;
        if(!FreeA){harpDone=0;audioTrack.SetLayer(1,4);ProgressMade();}
        else if(visitor)encore=true;
        HarpProgress=HarpPower=1;Glissandos++;Strummed=3;PluckedMask=7;
        float delay=audioTrack.GridAfter(audioTrack.GridTime+.046f)-audioTrack.GridTime;
        for(int j=0;j<3;j++){
            float wait=delay+j*audioTrack.Beat*.25f;
            float u=.5f+dir*(j-1)*.224f;
            strumTime[j]=time+wait;
            Vibrate(j,u,.137f,wait);
            audioTrack.Pluck(j,1.07f+.07f*j,wait);
            if(visitor)Signal(w.Silk(j,u),j==2?gold:mint,.19f+.052f*j,HapticKind.StringPluck,wait);
        }
    }
    void GatherWind(){
        SweepHarp();
        bool assisted=!FreeA&&AssistNow;
        if(assisted)WakeHarp(1,false);
        float tail=1-Ease(.43f,1.48f,time-lastWaft);
        float strength=sweepSign!=0?Clamp01(Abs(handSpeed.x)*.59f):0;
        HarpPower=Max(tail,strength*.49f);
        flowTime+=dt*(3.7f+4.2f*HarpPower);
        // Leave the attack to the three ascending notes.
        audioTrack.HarpWind(FreeA?HarpPower:0);
        if(!assisted&&PlayingHand&&HarpPower>.02f)
            ProcessHaptic(.21f+.12f*HarpPower,HarpPower*(.137f+.023f*Sin(2*flowTime)));
        SilkBreeze(!assisted&&PlayingHand);
    }
    void SilkBreeze(bool tether){
        float scale=w.beds[0].lossyScale.x,reach=HarpPower;
        if(FreeA&&reach<.01f)return;
        var strand=w.SilkCurve(1);
        var forward=w.beds[0].forward;
        int dir=sweepSign!=0?sweepSign:windSign;
        float head=FreeA?Ease(0,.64f,time-lastWaft):sweepSign!=0?HarpProgress:Repeat(time*.78f,1);
        if(dir<0)head=1-head;
        V Path(float u)=>strand.At(u)+scale*(Y(.024f)-forward*.075f);
        for(int j=0;j<3;j++){
            V previous=default,outer=default;
            for(int i=0;i<=32;i++){
                float u=i/32f,f=Sin(PI*u),phase=flowTime-dir*10*u+j*2.094f;
                float crest=1-Ease(0,.32f,Abs(u-head));
                V radial=Y(Sin(phase))+forward*Cos(phase);
                V p=Path(u)+scale*radial*(.029f+.095f*reach*crest);
                V rim=p+scale*radial*(.018f+.021f*reach)*f;
                float alpha=f*(FreeA?reach:1)*(.34f+.64f*crest);
                if(i>0){
                    fx.Veil(previous,outer,rim,p,Fade(mint,.21f*alpha));
                    fx.Line(previous,p,.0024f*scale,Fade(j==0?pearl:mint,alpha));
                }
                fx.Dot(p,.026f*scale,Fade(mint,alpha*crest));
                previous=p;outer=rim;
            }
        }
        if(!FreeA){
            var tip=Path(head);
            float alpha=.48f+.48f*Sin(PI*head);
            fx.Dot(tip,scale*.045f,Fade(gold,alpha));
            for(int j=-1;j<=1;j+=2){
                V wing=Y(.034f*j)-w.beds[0].right*(dir*.045f);
                fx.CueLine(tip,tip+scale*wing,.0035f*scale,Fade(pearl,alpha));
            }
        }
        if(!tether||reach<.025f)return;
        V wand=WandTip,landing=V.Lerp(aim,Path(head),.76f);
        V a=wand,b=wand;
        for(int k=1;k<=28;k++){
            float u=k/28f,phase=flowTime-8*u,bow=Sin(PI*u);
            V side=eye.up*Sin(phase)+eye.right*Cos(phase);
            V p=V.Lerp(wand,landing,u)+side*(.063f*bow*reach);
            V wing=(eye.up*Cos(phase)-eye.right*Sin(phase))*(.033f*bow*reach);
            fx.Veil(a,b,p+wing,p-wing,Fade(mint,.26f*bow*reach));
            fx.Line(b,p+wing,.0019f,Fade(pearl,.77f*bow*reach));
            a=p-wing;b=p+wing;
        }
    }
    void Vibrate(int j,float u,float amplitude,float delay=0){
        waves[j]=new Vibration{at=time+delay,u=u,amplitude=amplitude};
    }
    float Deflection(int j,float u){
        var wave=waves[j];float elapsed=time-wave.at;
        if(wave.amplitude==0||elapsed<0||elapsed>1.3f)return 0;
        float bend=0;
        for(int m=1;m<=5;m++){
            float f=m*PI;
            bend+=2*Sin(f*wave.u)*Sin(f*u)*Cos((26+3*j)*m*elapsed)
                 *Exp(-(3.7f+.39f*m)*elapsed)/(f*f);
        }
        return wave.amplitude*bend/(wave.u*(1-wave.u));
    }
    void ConcertDew(int i,V cup){
        var map=audioTrack.recordingMap;
        double now=audioTrack.ConcertPosition;
        if(now>=RainAudio.DropSeconds)return;
        // Each drop approaches its own measured quarter, including the
        // fermata. No animation clock is accumulated across the edit.
        int beat=dewBeat[i];
        while(beat<map.beats.Length&&map.Seconds(beat)-map.Seconds(0)<now)beat+=2;
        dewBeat[i]=beat;
        if(beat>=map.beats.Length||beat==0)return;
        float left=(float)(map.Seconds(beat)-map.Seconds(0)-now);
        if(left>.72f)return;
        float u=Clamp01(1-left/.39f),size=Ease(.72f,.39f,left);
        V start=DropAt(i);
        V p=Fall(start,cup,u);
        float radius=.019f*size*w.beds[0].lossyScale.x;
        if(!fx.Behind(p))lenses.Place(p,radius,1.04f+.21f*u);
        fx.Dot(p,radius*2.42f,Fade(mint,.67f));
        fx.Dot(p-eye.right*radius*.36f,radius*.61f,pearl);
        if(u>.06f)fx.Line(Fall(start,cup,u-.061f),p,.0016f,Fade(gold,.56f*size));
#if UNITY_EDITOR
        if(u>.55f)MotionObserved(0,i);
#endif
    }
    void AnimateDrop(int i){
        if(rolling&&i==(RainMask==0?0:1)){RollRain(i);return;}
        if((RainMask&(1<<i))==0)return;
        float lit=Clamp01(ring[0,i]),elapsed=time-caughtAt[i];
        float bounce=lit*Sin((1-lit)*6.1f);
        float swell=lit*Sin((1-lit)*5.1f);
        var jar=w.pitchers[i];
        jar.localRotation=Quaternion.Euler(2.8f*bounce,0,(i==0?-1:1)*2.1f*bounce);
        jar.localScale=V.Scale(cupScale[i],new V(1+.057f*swell,1-.031f*swell,1+.057f*swell));
        V cup=Cup(i);
        fx.Set(jar,lit*.92f);
        if(lit>.028f){
            fx.Burst(cup,.76f*lit,gold);
            V water=cup-Y(.012f)+w.beds[0].right*(.016f*bounce);
            fx.Ripple(water,.028f+.066f*(1-lit),Fade(mint,lit));
            for(int k=0;k<5;k++){
                float s=Repeat(1-lit+k*.21f,1),theta=2.4f*k+2*s;
                V p=water+.055f*(w.beds[0].right*Cos(theta)+w.beds[0].forward*Sin(theta))+Y(.136f*s);
                fx.Bead(p,(.005f+.006f*Sin(PI*s))*lit);
                fx.Dot(p,.028f,Fade(mint,lit*(1-s)));
            }
        }
        if(elapsed<1.4f&&!fx.Behind(cup)){
            // A glint runs along the wet peristome and slips into the throat.
            float s=Ease(.26f,1.14f,elapsed),fade=1-Ease(.86f,1.35f,elapsed);
            V lip=w.lips[i].position;
            V wet=V.Lerp(lip,cup-Y(.035f),s*s)+w.beds[0].right*(.023f*Sin(PI*s));
            fx.Bead(wet,.010f*fade);fx.Dot(wet,.037f,Fade(pearl,fade));
        }
        if(phase==Moment.Concert){ConcertDew(i,cup);return;}
        if(phase==Moment.Farewell||ClimaxAge>=2.7f)return;
        ref var d=ref drops[i];
        if(ClimaxAge>=0){
            if(d.age>0){
                float rise=Ease(.5f,2.7f,ClimaxAge);
                V frozen=Fall(d.start,d.end,Clamp01(d.age/.43f));
                lenses.Place(frozen+Y(2.87f*rise),.016f*(1-rise),1.13f+rise*.37f);
            }
            return;
        }
        float previous=d.age;
        d.age+=dt;
        if(d.age<0){fx.Bead(DropAt(i),.013f);return;}
        if(previous<=0){d.start=DropAt(i);d.end=cup;}
        d.end=cup;
        V pNow=Fall(d.start,cup,Clamp01(d.age/.43f));
        if(!fx.Behind(pNow))lenses.Place(pNow,.016f,1.24f);
        fx.Dot(pNow,.037f,Fade(mint,.49f));
        if(phase==Moment.Weave){
            V before=Fall(d.start,d.end,Clamp01(previous/.43f));
            var bed=w.beds[0];
            for(int j=0;j<n;j++){
                var curve=w.SilkCurve(j);
                V a=bed.InverseTransformPoint(curve.At(0)),b=bed.InverseTransformPoint(curve.At(1));
                float x=InverseLerp(a.x,b.x,bed.InverseTransformPoint(pNow).x);
                V contact=curve.At(x);
                if(before.y>contact.y&&pNow.y<=contact.y){
                    bool first=(wetStrings&(1<<j))==0;wetStrings|=1<<j;
                    if(time-strumTime[j]>.46f)Vibrate(j,Clamp(x,.02f,.98f),first?.084f:.034f);
                    fx.Burst(contact,.55f,mint);
                    if(first)audioTrack.Pluck(j,.68f,0,false);
                }
            }
        }
        if(d.age>=.43f){d.age=-.33f;fx.Burst(cup,.28f,mint);}
    }
    void InclineGlands(){
        float recoil=Recoiling?Sin(PI*Ease(0,.52f,time-retractAt)):0;
        float tension=grip>=0?stretch:guidePullAt>=0?Sin(PI*Ease(0,.78f,time-guidePullAt))*.65f:0;
        for(int i=0;i<6;i++){
            int side=i%2==0?1:-1;
            float strength=tension/(1+.83f*Abs(i/2-n));
            float curl=recoil*(i==retractEnd?1:.35f);
            float twist=(5.4f*strength+curl*8.2f)*side;
            var plant=w.spires[i];
            plant.localRotation=Quaternion.Euler(-14*curl,0,-twist);
            if(strength<.01f&&curl<.01f)continue;
            V bead=w.beads[i].position;
            // These fine living hairs follow the baked spoon. Only their
            // bowed tips and droplets need the dynamic line batch.
            for(int k=0;k<6;k++){
                float f=k/6f;
                V basePoint=V.Lerp(bead,plant.position,.055f+.17f*f);
                V along=w.beds[0].right*side;
                V tip=basePoint+along*(.038f+.034f*strength)+Y(.027f-.042f*curl)-w.beds[0].forward*.033f;
                V bend=basePoint+along*.041f-Y(.012f*curl);
                V middle=AlongWind(basePoint,bend,tip,.5f);
                Color tint=Fade(gold,.87f*(strength+curl));
                fx.Line(basePoint,middle,.0012f,tint);fx.Line(middle,tip,.0011f,tint);
                fx.Dot(tip,.013f,tint);
            }
        }
    }
    void AnimateSilk(){
        for(int i=0;i<2;i++)AnimateDrop(i);
        InclineGlands();
        if(phase==Moment.Concert){
            flowTime+=dt*(4.2f+HarpPower*7);
            HarpPower=MoveTowards(HarpPower,0,dt*.36f);
            if(HarpPower>.025f&&!fx.Behind(w.Center(0),.91f))SilkBreeze(false);
        }
        for(int j=0;j<3;j++){
            if((StringMask&(1<<j))==0)continue;
            var curve=w.SilkCurve(j);
#if UNITY_EDITOR
            if(phase==Moment.Concert&&Abs(Bend(j))>.008f)MotionObserved(1,j);
#endif
            float flash=time<strumTime[j]?0:1-Ease(.06f,.64f,time-strumTime[j]);
            bool waiting=StringMask==7&&!FreeA;
            float power=FreeA&&time>=strumTime[j]?HarpPower:0;
            float breath=power*(.62f+.32f*Sin(flowTime-j*1.3f));
            float hit=Max(breath,Max(flash,ring[1,j]*(waiting?.18f:1)));
            if(flash>0)fx.Burst(w.Silk(j,waves[j].u),flash,gold,.15f);
            for(int end=0;end<2;end++)fx.Set(w.spires[2*j+end],hit*.78f);
            V last=curve.At(0);
            if(fx.Behind(last)&&fx.Behind(curve.At(1))&&fx.Behind(curve.At(.5f)))continue;
            float ripple=.01f*hit*Sin(time*39+j);
            ModalWeights(j);
            for(int k=1;k<=42;k++){
                float u=k/42f;
                float sweep=Sin(flowTime-windSign*8*u-j*1.3f);
                float displacement=(ripple+.042f*power*sweep)*shape[k,0];
                for(int m=0;m<5;m++)displacement+=shape[k,m]*modal[m];
                // Bound downward motion of the bass string above the rolled lip.
                if(j==2)displacement=Max(displacement,-.046f*w.beds[0].lossyScale.x);
                V p=curve.At(u)+Y(displacement);
                Color tint=Color.Lerp(pearl,gold,hit);
                tint=Color.Lerp(tint,mint,.56f*power*(1+sweep));
                if(waiting)tint=Fade(tint,.54f+.46f*hit);
                if(spatialPointer)fx.CueLine(last,p,.0037f+.0017f*hit,tint);
                else fx.Line(last,p,.0021f+.0015f*hit,tint);
                fx.Dot(p,.022f,Fade(mint,.22f+.54f*hit));
                if(k%6==0&&k<42)fx.Bead(p,.005f);
                last=p;
            }
        }
    }
    static readonly float[,] shape=StringShapes();
    static float[,] StringShapes(){
        var basis=new float[43,5];
        for(int k=1;k<42;k++)for(int m=0;m<5;m++)basis[k,m]=Sin(PI*(m+1)*k/42);
        return basis;
    }
    readonly float[] modal=new float[5];
    void ModalWeights(int row){
        var wave=waves[row];float elapsed=time-wave.at;
        bool active=wave.amplitude>0&&elapsed>=0&&elapsed<=1.3f;
        for(int m=1;m<=5;m++){
            float f=m*PI;
            modal[m-1]=active?wave.amplitude*2*Sin(f*wave.u)*Cos((26+3*row)*m*elapsed)
                *Exp(-(3.7f+.39f*m)*elapsed)/(f*f*wave.u*(1-wave.u)):0;
        }
    }
}
}
