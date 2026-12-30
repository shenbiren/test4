using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using static Ningbo.Rain.Petals;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    Petals petals;
    V lastHand,handDelta,handSpeed;
    bool hadHand;
    readonly V[] trail=new V[72];
    readonly float[] trailTime=new float[72];
    int trailCount,trailHead;
    void PointerTrail(V point){
        float lifetime=phase==Moment.Beat?.31f:.16f;
        if(trailCount>0&&(time-trailTime[trailHead]>lifetime||(point-trail[trailHead]).sqrMagnitude>.25f))trailCount=0;
        trailHead=(trailHead+1)%trail.Length;
        trail[trailHead]=point;trailTime[trailHead]=time;
        trailCount=Min(trail.Length,trailCount+1);
        for(int k=1;k<trailCount;k++){
            int i=(trailHead-k+trail.Length)%trail.Length;
            float fade=1-(time-trailTime[i])/lifetime;
            if(fade<=0)break;
            var a=trail[i];var b=trail[(i+1)%trail.Length];
            float strength=Clamp01((b-a).magnitude/Max(.001f,trailTime[(i+1)%trail.Length]-trailTime[i])*2);
            if(strength<.06f)continue;
            if(phase==Moment.Beat){
                fx.Ribbon(a,b,1-fade,(time-trailTime[(i+1)%trail.Length])/lifetime,strength);
                continue;
            }
            fx.Line(a,b,.0021f*fade,Fade(mint,.55f*strength*fade));
            fx.Dot(a,.015f*fade,Fade(pearl,.18f*strength*fade));
        }
    }
    int exchanges;
    public int Exchanges=>exchanges;
    void ResetMotion(){
        System.Array.Clear(replies,0,replies.Length);nextReply=0;
        hadHand=false;handSpeed=handDelta=V.zero;
        exchanges=0;guideSide=0;
#if UNITY_EDITOR
        GuideCalls=0;
#endif
    }
    void MotionInput(){
        handDelta=hadHand?hand.local-lastHand:V.zero;
        if(!hadHand)handSpeed=V.zero;
        handSpeed=V.Lerp(handSpeed,handDelta/Max(.005f,dt),1-Exp(-dt*21));
        lastHand=hand.local;hadHand=true;
    }
    bool foundStage;
    float bridge,nextBell,guideSide;
#if UNITY_EDITOR
    public int GuideCalls{get;private set;}
#endif
    void Guide(V point){
        V d=eye.InverseTransformPoint(point);
        bool transfer=phase==Moment.Across||phase==Moment.Crossing;
        if(!transfer&&d.z>.1f&&Abs(d.x)<.56f*d.z&&Abs(d.y)<.42f*d.z)return;
        if(guideSide==0||Abs(d.x)>.12f)guideSide=d.x>=0?1:-1;
        float height=spatialPointer?.53f:Tan(.5f*monitor.fieldOfView*Deg2Rad);
        float width=spatialPointer?.79f:height*monitor.aspect;
        float angle=Repeat(age,2.6f)*2*PI/2.6f;
        V Edge(float t){
            float sweep=.5f-.5f*Cos(t);
            float edge=guideSide*width*(.63f+.23f*sweep+.035f*Sin(3*t));
            float direct=d.x/Max(.1f,d.z);
            float x=d.z<=.1f?edge:Lerp(direct,edge,Ease(.13f,.61f,Abs(direct)/width));
            float y=height*(Clamp(d.y/Max(.5f,Abs(d.z)),-.32f,.32f)+.145f*Sin(t)+.063f*Sin(2*t));
            return eye.TransformPoint(new V(x,y,1)*.87f);
        }
        var head=Edge(angle);var prev=head;
        for(int k=1;k<=24;k++){
            float u=k/24f;
            V p=Edge(angle-u*1.26f);
            fx.Line(prev,p,.003f*(1-u),Fade(Color.Lerp(gold,mint,u),.84f*(1-u)));
            if(k%3==0)fx.Dot(p,.025f*(1-u),Fade(pearl,.83f*(1-u)));
            prev=p;
        }
        guidePoint=head;guideVisible=true;
        fx.Dot(head,.069f,Fade(gold,.54f+.19f*Cos(angle)));
    }
    public float Bridge=>bridge;
    // Let the visitor find the destination first. Keep the point of light on
    // the real plant, and suspend the handover when the visitor turns away.
    void Transfer(){
        bool first=phase==Moment.Across;
        V target=first?w.mouths[0].position+Y(.073f):w.AtTrap(3)+Y(.15f);
        V origin=first?w.Silk(1,.5f):LeafPoint(3);
        if(!foundStage){bridge=0;foundStage=true;nextBell=.4f;guideSide=0;}
        float breath=.5f+.5f*Sin(time*4.8f);
        fx.Dot(target,.066f,Fade(gold,.46f));
        if(!InReach(area)){
            hint=Direction(area);Guide(target);
            if(age>=nextBell){
                audioTrack.GuideBell(target);nextBell=age+2.6f;
#if UNITY_EDITOR
                GuideCalls++;
#endif
            }
            var pool=origin+Y(.116f+.066f*breath);
            lenses.Place(pool,.040f,1+.18f*breath);
            fx.Stream(origin,origin+Y(.38f),V.Lerp(origin,target,.23f)+Y(.19f),time,mint,.0017f,.47f);
            return;
        }
        bridge=Min(1,bridge+dt/1.05f);
        // Visible terminal arc arrives above the destination, including after a 180 degree turn.
        V bend=first?target+Y(.78f)-w.beds[area].forward*.46f-w.beds[area].right*.44f:
            target+Y(1.14f)+w.beds[area].right*1.33f;
        V Along(float u)=>V.Lerp(V.Lerp(origin,bend,u),V.Lerp(bend,target,u),u);
        var p=Along(bridge);V last=p;
        for(int j=1;j<=20;j++){
            float t=j/20f;
            var q=Along(Max(0,bridge-.19f*t));
            float fade=(1-t)*Ease(.48f,.82f,V.Dot(q-eye.position,eye.forward));
            fx.Line(last,q,.004f*fade,Fade(mint,fade*.8f));
            if(j%3==0)fx.Dot(q,.028f*fade,Fade(pearl,fade));
            last=q;
        }
        guidePoint=p;guideVisible=true;
        if(bridge>=1){
            Signal(target,gold,.12f);
            Set(first?Moment.Wind:Moment.Beat);
        }
    }
}
}
