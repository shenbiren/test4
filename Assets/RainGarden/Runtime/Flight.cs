using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    float windDone,lastLift,lastWaveMove,lastWaveChime,windPower,liftPressure;
    int blowing,violetContact;
    V flowerStart;
    bool trackingFlowers;
    float flowerStartTime,firstWaveDwell,lastLateralMotion;
    int waveCount,strokeSpent;
#if UNITY_EDITOR
    public int FlowerWaves=>waveCount;
    public float WaveDirection=>waveDirection.x;
    public float VioletNod(int j)=>nodAt[j];
#endif
    V liftStart,waveDirection;
    readonly float[] gustAt=new float[6];
    public int Gusts{get;private set;}
    public int Chimes{get;private set;}
    public int WindZone{get;private set;}
    public int FirstBloom{get;private set;}
    public float WindDwell=>windDone;
    public bool FreeB=>windDone>=0;
    public int WindMask=>audioTrack.pipeMask;
    public int VioletMask=>audioTrack.violetMask;
    public int NextPipe {
        get {
            for(int i=0;i<6;i++)if((WindMask&(1<<i))==0)return i;
            return -1;
        }
    }
    // Keep the rest pose as a second reference as the guest bends the tube.
    public V GustAim(int i){
        var pipe=w.pipes[i];
        var local=V.Scale(pipe.localScale,pipe.InverseTransformPoint(w.mouths[i].position));
        return BedAim(1,pipe.position+pipe.parent.TransformVector(local)+Y(.041f));
    }
    public V VioletAim(int i)=>BedAim(1,w.petals[i].position);
    public V Mouth(int i)=>w.mouths[i].position+Y(.041f);
    public V MouthAim(int i)=>BedAim(1,Mouth(i));
    void ResetWind(){
        waveCount=0;firstWaveDwell=-1;lastLateralMotion=-10;
        ResetGust();Gusts=Chimes=violetContact=0;
        System.Array.Fill(gustAt,-10);lastWaveMove=lastWaveChime=lastLift=-10;
        System.Array.Fill(hoodAt,-10);
        windDone=WindZone=FirstBloom=-1;ResetPetals();
        waveDirection=V.zero;
        for(int i=0;i<6;i++){
            w.pipes[i].localRotation=Quaternion.identity;
            SetHood(i,0,0);
        }
    }
    void ResetGust(){
        trackingFlowers=false;strokeSpent=0;
        blowing=-1;liftPressure=windPower=0;
    }
    void FinishWind(bool leaving=false){
        if(!leaving&&(controllerAway||trackingLost))return;
        windDone+=dt;
        if(leaving||LeaveB)Set(Moment.Crossing);
    }
    void OfferWind(){
        for(int i=0;i<6;i++)if(FreeB||(WindMask&(1<<i))==0)
            Offer(Mouth(i),MouthAim(i),FreeB?.096f:.136f);
        for(int j=0;j<6;j++){
            if(opening[j]<=.17f)continue;
            Offer(w.petals[j].position,VioletAim(j),.096f);
            V leaf=LeafPoint(j);Offer(leaf,BedAim(1,leaf),.082f);
        }
    }
    void TapViolet(int j){
        if(phase==Moment.Wind&&FreeB)encore=true;
        audioTrack.Petal(j,1.11f);
        Signal(w.petals[j].position,new Color(.91f,.5f,1),.19f,HapticKind.Petal);
        lastWaveChime=chimeAt[j]=time;returnAt[j]=audioTrack.GridTime;Chimes++;
    }
    // Flower input uses the raw projected hand. A snap of the cursor, a
    // vertical pick and the return trip to a bottle are not a gust.
    void DirectFlowers(){
        bool hasFlowers=VioletMask!=0;
        if(!hasFlowers){trackingFlowers=false;return;}
        float low=Infinity,high=-Infinity,left=Infinity,right=-Infinity;
        for(int j=0;j<6;j++){
            if(opening[j]<.56f)continue;
            V flower=VioletAim(j),leaf=BedAim(1,LeafPoint(j));
            low=Min(low,flower.y);high=Max(high,flower.y);
            left=Min(left,flower.x);right=Max(right,flower.x);
            int bit=1<<j;
            bool touched=Passes(flower,.085f)||Passes(leaf,.076f);
            if(touched&&(hand.pressed||Brushing&&!hand.held&&(violetContact&bit)==0&&
                time-lastWaveChime>.19f&&time-lastWaveMove>.65f))
                TapViolet(j);
            if(Touching(flower,.114f)||Touching(leaf,.109f))violetContact|=bit;
            else violetContact&=~bit;
        }
        V p=lastHand;
        if(hand.pressed||hand.held||hand.released||p.x<left-.25f||p.x>right+.25f||
           p.y<low-.18f||p.y>high+.20f){
            trackingFlowers=false;strokeSpent=0;return;
        }
        if(Brushing){gazeAt=time;gazeTarget=p;}
        // A long pass makes just one crest. Another is possible after a
        // pause or a deliberate return in the opposite direction.
        if(time-lastLateralMotion>.18f){strokeSpent=0;trackingFlowers=false;}
        if(Abs(handDelta.x)>.10f*dt)lastLateralMotion=time;
        if(!trackingFlowers||time-flowerStartTime>.68f){
            flowerStart=p;flowerStartTime=time;trackingFlowers=true;return;
        }
        V move=p-flowerStart;
        if(Abs(move.y)>.155f||handDelta.x*move.x<-.00045f){
            flowerStart=p;flowerStartTime=time;return;
        }
        if(!Brushing||Abs(move.x)<.146f||Abs(move.x)<Abs(move.y)*1.32f)return;
        int direction=move.x<0?-1:1;
        flowerStart=p;flowerStartTime=time;
        if(strokeSpent==direction||time-lastWaveMove<(direction==waveDirection.x?.83f:.36f))return;
        strokeSpent=direction;
        SweepFlowers(direction);
    }
    void SweepFlowers(int sign){
        lastWaveMove=time;waveDirection=V.right*sign;
        if(FreeB){
            if(waveCount++==0)firstWaveDwell=windDone;
            encore=true;
        }
        int rank=0;
        for(int k=0;k<6;k++){
            int j=sign>0?k:5-k;
            if(opening[j]<.56f)continue;
            float delay=rank*.115f;
            nodAt[j]=time+delay;nodForce[j]=Clamp(.9f+.26f*Abs(handSpeed.x),.95f,1.28f);
            if((rank&1)==0){
                audioTrack.Petal(j,.85f,delay);
                Signal(w.petals[j].position,new Color(.95f,.68f,1),.22f,HapticKind.Petal,delay);
                lastWaveChime=time;Chimes++;
            }
            rank++;
        }
    }
    // Lead the eye across the flowers themselves. Keep the example distinct
    // from an actual response: it never plays a bell or moves a stem.
    void FlowerGuide(){
        if(!PlayingHand||fx.Behind(w.Center(1))||windDone>FlowerSeconds-1.25f)return;
        float since=time-lastWaveMove;
        if(since<1.23f)return;
        float scale=w.beds[1].lossyScale.x;
        float u=Repeat(windDone/2.1f,2);
        float f=5*Ease(.06f,.94f,u>1?2-u:u);
        int i=Min(4,FloorToInt(f));
        V offset=scale*(Y(.115f)-w.beds[1].forward*.054f);
        Color lilac=new Color(.93f,.67f,1);
        for(int j=0;j<6;j++){
            float light=Clamp01(1-Abs(j-f));
            V p=w.petals[j].position;
            fx.Ring(p-w.beds[1].forward*.034f*scale,(.079f+.016f*light)*scale,Fade(lilac,.27f+.67f*light));
            if(j==5)continue;
            V a=p+offset,b=w.petals[j+1].position+offset;
            fx.CueLine(a,b,.0018f*scale,Fade(mint,.58f));
        }
        V tip=V.Lerp(w.petals[i].position,w.petals[i+1].position,f-i)+offset;
        fx.Dot(tip,.069f*scale,pearl);
        V back=w.beds[1].right*(u>1?.043f:-.043f)*scale;
        for(int side=-1;side<=1;side+=2)
            fx.CueLine(tip,tip+back+Y(side*.029f*scale),.0042f*scale,gold);
    }
    void PlayPipe(int i,float power,V motion,float wait){
        gustAt[i]=time+wait;windForce[i]=power;
        steer[i]=V.ClampMagnitude(motion,.51f);
        audioTrack.pipeMask|=1<<i;audioTrack.AnnouncePart(2);
        audioTrack.Blow(i,Lerp(.72f,1.13f,power),true,wait);
    }
    void LiftHood(int pipe,float force,bool visitor){
        if(pipe<0||(WindMask&(1<<pipe))!=0)return;
        trackingFlowers=false;
        WindZone=pipe;
        Gusts++;n=Gusts;
        ProgressMade();lastLift=time;
        audioTrack.SetLayer(2,Gusts);
        hoodAt[pipe]=time;
        float side=pipe%2==0?1:-1;
        PlayPipe(pipe,force,new V(side*.21f,1),0);
        if(FirstBloom<0)FirstBloom=pipe;
        Dispatch(pipe,new V(side*.18f,1),time+.074f);
        if(visitor)Signal(Mouth(pipe),gold,.29f,HapticKind.WindBrush);
        blowing=-1;windPower=force;liftPressure=0;
    }
    void TryLift(){
        // Never let the approach to the mouth (or a snap of the magnetic
        // cursor) supply the lift. The raw ray must rise at a closed mouth.
        if(!PlayingHand||Gusts>=6)return;
        bool held=hand.held||hand.pressed||hand.released;
        bool flick=!held&&Brushing&&handDelta.y>dt*.32f*strokeScale&&handDelta.y>Abs(handDelta.x);
        if(hand.pressed||!held&&!flick){blowing=-1;liftPressure=0;}
        if(!held&&!flick)return;
        V end=lastHand,start=hand.pressed?end:end-handDelta;
        if(blowing>=0){
            V offset=end-GustAim(blowing);
            if(Abs(offset.x)>.181f*Tolerance||offset.y<-.18f*Tolerance)blowing=-1;
        }
        if(blowing<0){
            int candidate=-1;
            float best=(held?.14f:.104f)*Tolerance;
            for(int i=0;i<6;i++){
                if((WindMask&(1<<i))!=0)continue;
                float gap=Min(SegmentGap(MouthAim(i),start,end),SegmentGap(GustAim(i),start,end));
                if(gap<best){candidate=i;best=gap;}
            }
            if(candidate<0)return;
            blowing=candidate;
            var centre=GustAim(candidate);
            // Clip an unusually long sample to the entrance of the mouth.
            float enter=handDelta.y>0?InverseLerp(start.y,end.y,centre.y-.104f):1;
            liftStart=V.Lerp(start,end,enter);
            if(hand.pressed){
                Haptic(HapticKind.WindBrush,.095f);
                fx.Burst(Mouth(candidate),.32f,mint);
            }
        }
        V pad=GustAim(blowing);
        if(end.y<liftStart.y||Abs(end.x-liftStart.x)>.137f*Tolerance)liftStart=end;
        V rise=end-liftStart;
        float height=(held?.087f:.112f)/Tolerance;
        liftPressure=Clamp01(rise.y/height);
        if(liftPressure>0){
            windPower=Max(windPower,liftPressure*.62f);
            ProcessHaptic(.22f+.34f*liftPressure,.038f+.12f*liftPressure);
        }
        if(rise.y<height||rise.y<Abs(rise.x)*.97f||!held&&end.y<pad.y+.04f)return;
        LiftHood(blowing,Clamp(.74f+handSpeed.y*.17f,.76f,1),true);
    }
    void Pipes(){
        if(FreeB){
            FlowerGuide();
            // A flower wave is led by the bells. A deliberate tap on one
            // of the mouths can still call that pipe without the full choir.
            bool tapped=false;
            if(PlayingHand&&hand.pressed){
                for(int i=0;i<6;i++)if(Touching(MouthAim(i),.083f)){
                    encore=true;
                    PlayPipe(i,.73f,V.up,0);
                    Signal(Mouth(i),mint,.14f,HapticKind.WindBrush);
                    tapped=true;break;
                }
            }
            if(PlayingHand&&!tapped)DirectFlowers();else trackingFlowers=false;
            windPower=PlayingHand&&Brushing?Clamp01(handSpeed.magnitude*.43f):MoveTowards(windPower,0,dt*3.4f);
            audioTrack.Breeze(aim,Max(windPower*.69f,.76f*(1-Ease(.34f,1.08f,time-lastWaveMove))));
            FinishWind();return;
        }
        windPower=MoveTowards(windPower,0,dt*2.36f);
        TryLift();
        if(PlayingHand&&blowing<0&&time>lastLift)DirectFlowers();
        if(AssistNow&&Gusts<6)LiftHood(NextPipe,.87f,false);
        if(PlayingHand&&time-lastLift<.38f)
            ProcessHaptic(.37f,.105f*(1-Ease(.05f,.38f,time-lastLift)));
        audioTrack.Breeze(aim,windPower*1.24f);
    }

    // Revisit unlocked plants during a walk. These are fresh world rays, so
    // no coordinates from the new target bed can accidentally play old notes.
    Ray previousRecall;
    int recalling,recallVersion;
    float lastRecall;
    void RecallPlants(Ray actual,bool press){
        bool continuous=time-lastRecall<=dt+.001f&&pointerVersion==recallVersion&&
            V.Dot(previousRecall.direction,actual.direction)>.48f&&
            (previousRecall.origin-actual.origin).sqrMagnitude<.09f;
        if(!continuous)recalling=0;
        int inside=0;
        bool Stroke(int index,V p,float radius){
            int bit=1<<index;
            float depth=V.Dot(p-actual.origin,actual.direction);
            if(depth<.14f||depth>4.8f)return false;
            V b=actual.GetPoint(depth);
            V a=continuous?previousRecall.GetPoint(V.Dot(p-previousRecall.origin,previousRecall.direction)):b;
            if(V.Distance(p,b)<radius*1.16f)inside|=bit;
            if(press)return V.Distance(p,b)<radius;
            return continuous&&(recalling&bit)==0&&(a-b).magnitude>.15f*dt&&SegmentGap(p,a,b)<radius;
        }
        if(area>0&&FreeA){
            for(int i=0;i<2;i++)if(Stroke(i,Cup(i),.085f))TapJar(i);
            for(int j=0;j<3;j++){
                var curve=w.SilkCurve(j);
                for(int k=0;k<=16;k++)if(Stroke(j+2,curve.At(k/16f),.045f)){
                    PluckRow(j,k/16f,0,true);break;
                }
            }
        }
        if(area>1&&FreeB){
            for(int i=0;i<6;i++)if(Stroke(i+5,Mouth(i),.084f)){
                PlayPipe(i,.73f,V.up,0);Signal(Mouth(i),mint,.16f,HapticKind.WindBrush);
            }
            for(int j=0;j<6;j++)if(Stroke(j+11,w.petals[j].position,.081f))TapViolet(j);
        }
        previousRecall=actual;lastRecall=time;recalling=inside;recallVersion=pointerVersion;
    }
    void UnlockPlants(int through){
        audioTrack.waterMask=3;audioTrack.stringMask=7;
        audioTrack.SetLayer(0,2);audioTrack.SetLayer(1,4);HarpProgress=1;
        turn[0]=turn[1]=0;SetLeaf(0);SetLeaf(1);
        caughtAt[0]=caughtAt[1]=time;harpDone=0;Glissandos=1;
        PluckedMask=wetStrings=7;Strummed=3;
        if(through==0)return;
        audioTrack.pipeMask=audioTrack.violetMask=63;
        audioTrack.SetLayer(2,6);audioTrack.SetLayer(4,6);
        System.Array.Fill(opening,1);windDone=0;WindZone=5;FirstBloom=0;
        Gusts=Landings=6;
        System.Array.Fill(hoodAt,-10);
        for(int i=0;i<6;i++)SetHood(i,1,0);
    }
}
}
