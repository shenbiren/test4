using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // A touch is immediate. Only the plants' subsequent answers follow the grid.
    const int Flanks=(1<<1)|(1<<2)|(1<<5)|(1<<6);
    const int FlankGoal=3;
    float trapClock,relayAt,climaxAt,arcStarted,dodgeAt;
    int direction,charged,closedWave,dodgeJaw;
    int missedJaw,manualFlanks;
    float missedAt,lapAt,lastBiteAt;
    V lapFrom;
#if UNITY_EDITOR
    public int MissedJaw=>missedJaw;
    public bool BugLap=>LapActive;
#endif
    bool LapActive=>ArcReady&&charged==0&&PlayingHand&&time>=lapAt&&time<lapAt+.91f;
    bool hasPivots;
    V firefly,launchPoint;
    readonly float[] snapTime=new float[8];
    readonly float[] snapForce=new float[8];
    readonly Quaternion[] pivotRest=new Quaternion[8];
    public int Strokes{get;private set;}
    public int SideHits{get;private set;}
    public bool RhythmReady=>phase==Moment.Beat&&climaxAt<0;
    public bool SideReady=>RhythmReady&&Strokes==2&&SideHits<FlankGoal;
    public bool ArcReady=>RhythmReady&&SideHits>=FlankGoal&&charged<8;
    public int TargetTrap {
        get{
            if(!RhythmReady)return -1;
            if(Strokes<2)return 3+Strokes;
            if(SideReady)for(int i=1;i<=6;i++)if(SideTarget(i))return i;
            return -1;
        }
    }
    bool SideTarget(int i)=>(Flanks&~AwakeTraps&(1<<i))!=0;
    public int AwakeTraps=>audioTrack.trapMask;
    public int RhythmLevel=>audioTrack.rhythmLevel;
    public int Charged=>charged;
    public int NextCharge=>charged>=8?-1:direction<0?7-charged:charged;
    public int WaveClaps=>closedWave;
    public float BeatLength=>audioTrack.Beat;
    public float ClimaxAge=>phase!=Moment.Beat||climaxAt<0?-1:time-climaxAt;
    public float FillDuration{get;private set;}
    public float FillLeft=>ClimaxAge<0?0:Max(0,(float)audioTrack.ToEntry);
    public bool Rewinding=>ClimaxAge>=Dew.RainBrake&&rain>.001f;
#if UNITY_EDITOR
    // Count motion once per impulse, independently of scheduled audio events.
    readonly int[] concertMasks=new int[5],observed=new int[5],motions=new int[5];
    int scattered;
    public int ConcertMask(int part)=>concertMasks[part];
    public int ConcertDrops=>motions[0];
    public int ConcertBends=>motions[1];
    public int ConcertGusts=>motions[2];
    public int ConcertSnaps=>motions[3];
    public int ConcertNods=>motions[4];
    public int ConcertPetals{get;private set;}
    void MotionObserved(int part,int plant){
        int bit=1<<plant;
        if(phase!=Moment.Concert||(observed[part]&bit)!=0)return;
        observed[part]|=bit;concertMasks[part]|=bit;motions[part]++;
    }
    public int LastWaveTrap=>closedWave==0?-1:direction<0?8-closedWave:closedWave-1;
    public float LastWaveTime=>closedWave==0?-1:snapTime[LastWaveTrap];
    public float TrapTime=>trapClock;
#endif
    V Jaw(int i)=>w.AtTrap(i)+w.beds[2].TransformVector(Y(.049f));
    public V TrapAim(int i){
        if(spatialPointer)return ArcPad(JawLocal(i));
        V origin=xr?pointer.origin:eye.position;
        return ScoreAim(new Ray(origin,(Jaw(i)-origin).normalized));
    }
    void ResetBeat(){
        missedJaw=-1;manualFlanks=0;missedAt=lastBiteAt=-10;lapAt=float.PositiveInfinity;
        trapClock=arcStarted=FillDuration=0;
        relayAt=climaxAt=-1;dodgeAt=-10;dodgeJaw=-1;
        direction=charged=closedWave=Strokes=SideHits=0;
        firefly=launchPoint=Jaw(3)+Y(.13f);
        System.Array.Fill(snapTime,-10);
        System.Array.Clear(snapForce,0,8);
#if UNITY_EDITOR
        System.Array.Clear(concertMasks,0,5);System.Array.Clear(observed,0,5);
        System.Array.Clear(motions,0,5);scattered=ConcertPetals=0;
#endif
        for(int i=0;i<8;i++){
            var pivot=w.jaws[2*i].parent;
            if(!hasPivots)pivotRest[i]=pivot.localRotation;
            pivot.localRotation=pivotRest[i];
        }
        hasPivots=true;
    }
    void SuspendBeat(){
        relayAt=-1;dodgeAt=-10;
        missedAt=-10;lapAt=float.PositiveInfinity;
    }
    float TrapRadius(int i){
        V pad=TrapAim(i);
        float left=i==0?1:V.Distance(pad,TrapAim(i-1));
        float right=i==7?1:V.Distance(pad,TrapAim(i+1));
        return Clamp(.48f*Min(left,right),.038f,.105f);
    }
    void OfferTraps(){
        if(!framed||underTest)SetPlane(dt);
        if(!RhythmReady)return;
        if(ArcReady){
            Offer(Jaw(NextCharge),TrapAim(NextCharge),.073f);
            if(charged==0)Offer(Jaw(7),TrapAim(7),.073f);
        }else if(SideReady){
            for(int i=1;i<=6;i++)if(SideTarget(i))Offer(Jaw(i),TrapAim(i),TrapRadius(i));
        }else if(TargetTrap>=0)Offer(Jaw(TargetTrap),TrapAim(TargetTrap),TrapRadius(TargetTrap));
    }
    void BeatGarden(){
        if(!framed)SetPlane(dt);
        trapClock+=dt;
        if(climaxAt<0){
            if(PlayingHand)PointerLight();
            if(ArcReady)ChargeArc();
            else Tease();
            if(charged==8)BeginFill();
        }
        if(climaxAt>=0)Clearing();
        Fly();
    }
    bool TouchJaw(int i){
        if(!PlayingHand)return false;
        V pad=TrapAim(i);
        float radius=TrapRadius(i)*Tolerance;
        // Keep the real ray segment even when the displayed bug is magnetised.
        // A fresh press never sweeps a line from the previous hand position.
        if(hand.pressed||handDelta.sqrMagnitude<1e-10f)
            return (lastHand-pad).sqrMagnitude<radius*radius;
        return SegmentGap(pad,lastHand-handDelta,lastHand)<radius;
    }
    void Tease(){
        bool assist=AssistNow||relayAt>=0;
        if(assist&&relayAt>time)return;
        if(Strokes<2){
            int i=3+Strokes;
            if(!assist&&!TouchJaw(i)){TryNearMiss();return;}
            Strokes++;n=Strokes;
            CatchBug(i,1,0);
            return;
        }
        // Either pair may be visited first. Long samples are read in travel
        // order so a single fluid pass can touch multiple distinct plants.
        int before=SideHits;
        for(int k=1;k<=6&&SideReady;k++){
            int i=handDelta.x>=0?k:7-k;
            if(!SideTarget(i)||!assist&&!TouchJaw(i))continue;
            if(!assist)manualFlanks++;
            SideHits++;n=Strokes+SideHits;
            CatchBug(i,2,(SideHits-before-1)*.043f);
            if(ArcReady){
                audioTrack.rhythmLevel=3;
                audioTrack.SetLayer(3,3);
                arcStarted=trapClock;relayAt=-1;
                if(manualFlanks==FlankGoal){lapAt=time+.21f;lapFrom=Jaw(i)+Y(.23f);}
                break;
            }
            if(assist){relayAt=time+.38f;break;}
        }
        if(!assist&&before==SideHits)TryNearMiss();
    }
    // An outward graze may elicit a partial snap. Never award a hit,
    // change the musical layer, or reset the timeout for this response.
    void TryNearMiss(){
        if(!Brushing||hand.pressed||time-missedAt<.49f||time-dodgeAt<.36f)return;
        V from=lastHand-handDelta;
        for(int i=1;i<=6;i++){
            if(SideReady?!SideTarget(i):i!=TargetTrap)continue;
            V pad=TrapAim(i);
            if(V.Dot(pad-from,handDelta)<0||V.Dot(lastHand-pad,handDelta)<0)continue;
            float edge=SegmentGap(pad,from,lastHand)-TrapRadius(i)*Tolerance;
            if(edge<=0||edge>.053f)continue;
            missedAt=time;missedJaw=i;return;
        }
    }
    void CatchBug(int i,int layer,float delay){
        missedAt=-10;
        audioTrack.trapMask|=1<<i;
        if(RhythmLevel!=layer){
            audioTrack.rhythmLevel=layer;
            audioTrack.SetLayer(3,layer);
        }
        audioTrack.AnnouncePart(3);
        Chase(i,delay,layer==1?.93f:.78f);
    }
    void Chase(int i,float delay,float strength,float vibration=-1){
        dodgeAt=snapTime[i]=time+delay;dodgeJaw=i;
        audioTrack.Snap(i,false,delay,strength);
        Signal(Jaw(i),gold,vibration<0?.56f*strength:vibration,HapticKind.TrapSnap,delay);
        ProgressMade();
    }
    void StoreJaw(){
        int i=NextCharge;
        charged++;
        audioTrack.trapMask|=1<<i;
        // Give even a single-frame sweep eight distinct, ascending replies.
        lastBiteAt=Max(time,lastBiteAt+.055f);
        Chase(i,lastBiteAt-time,.58f+.045f*charged,.18f+.077f*charged);
    }
    void ChargeArc(){
        if(AssistNow&&relayAt<0)relayAt=time;
        if(relayAt>=0&&time>=relayAt){
            if(direction==0)direction=1;
            StoreJaw();relayAt+=.18f;
        }
        if(charged<8&&PlayingHand&&(hand.held||hand.pressed||hand.released)&&(hand.pressed||handDelta.sqrMagnitude>1e-10f)){
            V b=lastHand,a=hand.pressed?b:b-handDelta;
            float range=.099f*Tolerance;
            if(direction==0){
                V left=TrapAim(0),rightPad=TrapAim(7);
                bool l=SegmentGap(left,a,b)<=range||hand.local==left;
                bool r=SegmentGap(rightPad,a,b)<=range||hand.local==rightPad;
                if(l||r)direction=l&&(!r||(a-left).sqrMagnitude<=(a-rightPad).sqrMagnitude)?1:-1;
            }
            int before=charged;
            // Each missed frame may span several plants. Space the snaps by
            // at least a few milliseconds rather than stacking one loud hit.
            while(direction!=0&&charged<8){
                int next=NextCharge;
                V pad=TrapAim(next);
                float u=Abs(b.x-a.x)<1e-5f?1:Clamp01((pad.x-a.x)/(b.x-a.x));
                V gap=V.Lerp(a,b,u)-pad;
                float half=Abs(TrapAim(next==0?1:next-1).x-pad.x)*.48f;
                bool captured=charged==before&&(hand.local==pad||charged==0&&SegmentGap(pad,a,b)<=range);
                if(!captured&&(Abs(gap.x)>Min(half,range)||Abs(gap.y)>.158f*Tolerance))break;
                StoreJaw();
                if(hand.pressed)break;
            }
        }
        if(PlayingHand&&hand.held&&charged>0&&charged<8&&handDelta.magnitude>dt*.08f)
            ProcessHaptic(.34f+.19f*charged/8f,.072f+.049f*charged/8f);
    }
    void BeginFill(){
        if(climaxAt>=0)return;
        climaxAt=time;relayAt=-1;
        launchPoint=Jaw(direction<0?0:7)+Y(.087f);
        audioTrack.trapMask=255;
        audioTrack.ClearRain();
        FillDuration=Max(.001f,FillLeft);
    }
    void Clearing(){
        // DSP owns the bar. Sampling the remaining time keeps a dropped video
        // frame from delaying a clap or moving the concert downbeat.
        float left=FillLeft;
        float u=Clamp01(1-left/FillDuration);
        while(closedWave<8){
            float late=(4-RainAudio.FillBeats[closedWave])*BeatLength-left;
            if(late<0)break;
            int i=direction<0?7-closedWave:closedWave;
            snapTime[i]=time-late;
            Haptic(HapticKind.TrapSnap,.31f+closedWave*.065f);
            closedWave++;
        }
        float wave=Clamp01(1-left/(4*BeatLength));
        if(wave>0){
            V surface=C(0,w.pavilion.gameObject.activeInHierarchy?-.044f:.011f,-.16f);
            float radius=.07f+2.2f*(1-(1-wave)*(1-wave));
            fx.Ring(surface,radius,Fade(gold,1-wave),true);
            fx.Ring(surface,radius*.93f,Fade(pearl,1-wave),true);
            fx.Ripple(surface,radius*1.18f,Fade(gold,.94f*(1-wave)));
        }
        rain=1-Ease(.98f,Min(3.45f,FillDuration*.94f),ClimaxAge);
        float day=Ease(.11f,.87f,u);
        float progress=Ease(.22f,.985f,u);
        RainbowAlpha=.82f*Sqrt(progress);
        fx.Rainbow(progress,RainbowAlpha,time);
        Shader.SetGlobalFloat("_RGDay",day);
        fx.Sunlight(day*(1-rain),time);
        GatherLight(u);
        if(left>0)return;
        audioTrack.EndRain(RainAudio.Entry);
        audioTrack.ConcertFanfare();
        Set(Moment.Concert);
    }
    // First reinforce the quarter notes, then divide the bar into eighths as
    // the sweep opens. All the hinges share the same fractional DSP beat.
    float EchoFold(int i){
        // A partial bar may remain before the eight-hit fill. Keep following
        // the ostinato until the first scheduled attack takes over.
        if((AwakeTraps&(1<<i))==0||charged>=8&&FillLeft<=4*BeatLength)return 0;
        float offset=i switch {3=>0,4=>2,0=>1.5f,7=>3.5f,
            1=>RhythmLevel<3?1:.5f,2=>1,5=>RhythmLevel<3?3:2.5f,_=>3};
        float elapsed=Repeat((float)(audioTrack.BeatPosition%4)-offset+.06f,4)*BeatLength;
        return Ease(0,.055f,elapsed)*(1-Ease(.12f,.40f,elapsed))*(i==3||i==4?.78f:.57f);
    }
    // These voices are already present in the concert bed. Only animate
    // the physical instruments here, without issuing duplicate notes.
    void ConcertPlant(int part,int i,float power){
        float t=(float)audioTrack.ConcertPosition;
        if(t>=RainAudio.DropSeconds)return;
#if UNITY_EDITOR
        observed[part]&=~(1<<i);
#endif
        switch(part){
        case 0:
            caughtAt[i]=time;
            break;
        case 1:
            strumTime[i]=lastWaft=time;
            windSign=Cos(.87f*t)>0?1:-1;
            Vibrate(i,.5f+.255f*Sin(2.42f*t+i*2.095f),.13f*power);
            HarpPower=Max(HarpPower,power*.53f);
            break;
        case 2:
            gustAt[i]=time;windForce[i]=power;
            steer[i]=new V(.21f*Sin(i*2.4f+t*1.6f),.34f);
            break;
        case 3:
            ConcertSnap(i,power);
            if(t>=38&&t<44)ConcertSnap(7-i,power*.9f);
            break;
        case 4:
            nodAt[i]=chimeAt[i]=time;nodForce[i]=power;
#if UNITY_EDITOR
            scattered&=~(1<<i);
#endif
            break;
        }
    }
    void ConcertSnap(int i,float power){
        snapTime[i]=time;
        snapForce[i]=Min(1,power*1.23f);
        ring[3,i]=Max(ring[3,i],power);
#if UNITY_EDITOR
        observed[3]&=~(1<<i);
#endif
    }
    void AnimateTraps(){
        bool live=phase==Moment.Beat,fill=ClimaxAge>=0;
        for(int i=0;i<8;i++){
            bool stored=live&&(direction<0?7-i:i)<charged;
            bool alert=live&&!fill&&(ArcReady||i==TargetTrap||SideReady&&SideTarget(i));
            float elapsed=time-snapTime[i];
            float snap=elapsed<0?0:Ease(-.01f,.058f,elapsed)*(1-Ease(.129f,.39f,elapsed));
            float rebound=Ease(.26f,.41f,elapsed)*(1-Ease(.41f,.58f,elapsed));
            float response=live?EchoFold(i):Ease(.07f,.59f,ring[3,i]);
            if(phase==Moment.Concert){
                // Keep a short closing stroke even on the loudest beats.
                snap*=snapForce[i];
                rebound*=snapForce[i];
                response=0;
            }
            float fold=Max(snap,response);
            float miss=0;
            if(alert&&i==missedJaw&&!ArcReady){
                float u=time-missedAt;
                miss=Ease(0,.078f,u)*(1-Ease(.08f,.30f,u));
                fold=Max(fold,.66f*miss);
                if(miss>0)fx.Ring(Jaw(i)+Y(.075f),.041f+.09f*u,Fade(mint,.55f*miss));
            }
            float hit=Max(response,elapsed<0?0:1-Ease(.082f,.44f,elapsed));
            if(phase==Moment.Concert)hit*=snapForce[i]*Ease(0,.043f,elapsed);
            Transform pivot=w.jaws[i*2].parent;
            var goal=pivotRest[i];
            if(live){
                // Aim the open surface at the moving insect, retaining some
                // lift and front exposure when it dives below the hinge.
                var bed=w.beds[2];
                V d=bed.InverseTransformDirection(firefly-pivot.position);
                var look=bed.TransformDirection(new V(Clamp(d.x,-.61f,.61f),
                    Clamp(.38f+d.y,.24f,1.08f),Clamp(d.z-.49f,-.88f,-.34f))).normalized;
                V axis=V.ProjectOnPlane(bed.forward,look);
                var turn=Quaternion.Inverse(pivot.parent.rotation)*Quaternion.LookRotation(axis,look);
                float interest=alert?Lerp(.53f,.97f,Ease(.66f,.19f,d.magnitude)):
                    (AwakeTraps&(1<<i))!=0?.63f:.26f;
                if(fill)interest*=1-Ease(.25f,1,1-FillLeft/FillDuration);
                goal=Quaternion.Slerp(goal,turn,interest);
            }
            pivot.localRotation=Quaternion.Slerp(pivot.localRotation,goal,1-Exp(-dt*(alert?16:10)));
            float open=live&&!fill?(alert?6:stored?16:21):12;
            float glow=alert?.20f+.081f*Sin(trapClock*5+i)+.23f*miss:stored?.29f:0;
            if(fill)glow*=1-Ease(.5f,.96f,1-FillLeft/FillDuration);
            for(int j=0;j<2;j++){
                var jaw=w.jaws[i*2+j];
                float curl=Lerp(open,81,fold)+1.7f*Sin(time*3+i)-4.4f*rebound;
                jaw.localRotation=Quaternion.Euler(0,0,(j*2-1)*Clamp(curl,2,81));
                fx.Set(jaw,Max(glow,Clamp01(hit)*.91f));
            }
            if(alert&&!ArcReady)GlowMouth(i);
            if(hit>.03f)SnapStars(i,hit,fill||elapsed>=0&&elapsed<.44f);
#if UNITY_EDITOR
            if(fold>.42f&&hit>.25f)MotionObserved(3,i);
#endif
        }
        if(ArcReady)GoldArc();
    }
}
}
