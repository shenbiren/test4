using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // Bed C gesture plane and shared water lenses.
    V center,right,up,normal,anchorHead;
    float reach;
    bool framed,following;
    Lenses lenses;
    void SetPlane(float step=0){
        // C stays aligned with the bed even while the visitor scans its outer jaws.
        V facing=phase==Moment.Beat?(w.Center(2)-eye.position).normalized:eye.forward;
        if(!framed){
            normal=facing;anchorHead=eye.position;following=false;
        }else{
            float angle=V.Dot(facing,normal),distance=V.Distance(anchorHead,eye.position);
            bool solo=phase==Moment.Concert;
            if(angle<(solo?.995f:.88f)||distance>(solo?.07f:.25f))following=true;
            if(angle>.999f&&distance<.015f)following=false;
            if(!following||step<=0)return;
            float blend=1-Exp(-step*(solo?19:6));
            normal=V.Slerp(normal,facing,blend).normalized;
            anchorHead=V.Lerp(anchorHead,eye.position,blend);
        }
        right=V.Cross(V.up,normal).normalized;
        if(right.sqrMagnitude<.01f)right=eye.right;
        up=V.Cross(normal,right);framed=true;
        reach=spatialPointer?.96f:.86f;center=anchorHead+normal*reach;
    }
#if UNITY_EDITOR
    public V PlaneAnchor=>anchorHead;
    public V StrokeVelocity=>handSpeed;
#endif
    V ScoreAim(Ray ray){
        if(!framed)SetPlane();
        float dot=V.Dot(normal,ray.direction);if(dot<.2f)return new V(1,1);
        V d=ray.GetPoint(Max(0,V.Dot(center-ray.origin,normal)/dot))-center;
        return new V(Clamp(V.Dot(right,d),-.73f,.73f),Clamp(V.Dot(up,d),-.45f,.45f),0);
    }
    V ToWorld(V p)=>center+p.x*right+p.y*up+p.z*normal;
    V PlaneVector(V v)=>right*v.x+up*v.y;
    // The windows are measured on the recording's clock. Their responses
    // share the movement of the ongoing performance, with no waiting state.
    static float InviteSeconds(int index)=>index==0?13:index==1?27:39.5f;
    public static float InvitationAt(int index)=>RainAudio.Entry+InviteSeconds(index);
    public int InvitationMask{get;private set;}
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
    public int ConcertReplyMask=>audioTrack.concertReplyMask;
    public int ConcertReplyCount=>audioTrack.concertReplyCount;
    public int LiveConcertReplies=>audioTrack.liveConcertReplies;
    public double MaxConcertReplyWaitMs=>audioTrack.maxConcertReplyWaitMs;
#endif
#if UNITY_EDITOR
    public int StringContactCount=>audioTrack.stringContactCount;
    public float LayerAccentPeak=>audioTrack.layerAccentPeak;
    public float LayerBedMinimum=>audioTrack.layerBedMinimum;
    public float LayerAccentNow=>audioTrack.layerAccentNow;
#endif
    public float ConductGlow{get;private set;}
    public bool DropReturned{get;private set;}
    readonly float[] answeredAt=new float[3];
    readonly LightTrail wandSilk=new();
    float lastConduct,conductPower,liftReply,spinReply,bloomReply,spinSign;
    int wandVersion;
    void ResetConducting(){
        InvitationMask=ContactMask=0;
        DropReturned=false;
#if UNITY_EDITOR
        ReturnClock=-1;ReturnError=float.PositiveInfinity;
#endif
        System.Array.Fill(answeredAt,-100f);
        wandSilk.Reset();
        lastConduct=-100;ConductGlow=conductPower=liftReply=spinReply=bloomReply=0;
        spinSign=1;wandVersion=pointerVersion;
    }
    float InvitationReach(int index,float t){
        float offset=t-InviteSeconds(index);
        float release=(InvitationMask&(1<<index))==0?0:Ease(.24f,.94f,Min(offset,t-answeredAt[index]));
        return Ease(-1.32f,0,offset)*(1-Ease(1.65f,2.82f,offset))*(1-release);
    }
    void Conduct(float t){
        if(!framed||underTest)SetPlane(dt);
        aim=ToWorld(hand.local);
        bool ready=hadHand&&!blocked&&!rotating&&!controllerAway&&(!spatialPointer||!latched);
        if(!ready||wandVersion!=pointerVersion){wandSilk.Reset();wandVersion=pointerVersion;}
        float speed=handSpeed.magnitude;
        bool moving=ready&&handDelta.sqrMagnitude>1e-10f&&speed>.055f*strokeScale&&
            (allowStroke||spatialPointer||hand.held);
        if(moving)lastConduct=t;
        // A resting controller can't keep a reticle on the performance.
        float brightness=(1-Ease(.40f,3,t-lastConduct))*(1-Ease(51,ReleaseAt,t));
        ConductGlow=ready?brightness:0;
        float target=moving?brightness*Clamp(.18f+speed*.57f,0,1):0;
        conductPower=Lerp(conductPower,target,1-Exp(-dt*(moving?14:3)));
        if(ConductGlow>.001f){
            V tip=WandTip;
            wandSilk.Draw(fx,tip,time,ConductGlow*(.7f+.7f*conductPower));
            fx.Dot(tip,.036f,Fade(mint,.4f*ConductGlow));
            // A second, broader strand follows the tip's projection at the water.
            if(moving){
                V to=V.Lerp(tip,aim,.74f);
                fx.Stream(tip,V.Lerp(tip,to,.47f)-Y(.046f),to,time,gold,.0023f,.54f*conductPower);
                fx.Dot(to,.054f,Fade(pearl,.64f*conductPower));
            }
        }
        for(int i=0;i<3;i++){
            float offset=t-InviteSeconds(i);
            if(!moving||!OnStage||offset<-.48f||offset>2.4f||(InvitationMask&(1<<i))!=0)continue;
            bool sweep=i==1?Abs(handSpeed.x)>.084f:
                i==0?handSpeed.y>.055f||speed>.16f:handSpeed.y>.070f;
            if(!sweep)continue;
            answeredAt[i]=t;InvitationMask|=1<<i;
            if(i==1)spinSign=Sign(handSpeed.x);
            audioTrack.AnswerConductor(i,i==1?spinSign>0:hand.local.x>=0);
            if(i==2){
                for(int part=0;part<5;part++)for(int j=0;j<8;j++)ring[part,j]=1;
            }
            Color ink=i==0?mint:i==1?new Color(.93f,.57f,1):gold;
            TriggerDanceAccent(ink);
            Signal(palm[i==1?1:0].bone.position,ink,.22f,HapticKind.WindBrush);
        }
        float first=t-answeredAt[0],second=t-answeredAt[1],third=t-answeredAt[2];
        liftReply=Ease(0,.75f,first)*(1-Ease(.83f,2.51f,first));
        spinReply=Ease(0,.4f,second)*(1-Ease(2,2.86f,second));
        bloomReply=Ease(0,.54f,third)*(1-Ease(1.42f,3.68f,third));
    }
    void LightResponses(float t){
        if(!OnStage)return;
        var r=fx.room;
        float climb=Ease(32,35.4686f,t)*(1-Ease(38.1166f,39.5f,t));
        if(climb>.001f||liftReply>.001f){
            float power=Max(climb,liftReply);
            for(int j=0;j<6;j++){
                float side=j%2==0?-1:1;
                V a=Jaw((j+1)%8),b=r.apex+r.east*(side*(.06f+.18f*Sin(time+j)));
                V mid=V.Lerp(a,b,.48f)+r.east*(side*(.85f+.17f*Sin(time+j*2)));
                Color ink=j%2==0?mint:gold;
                fx.Stream(a,mid,b,time+j,ink,.0035f,.74f*power);
                float u=Repeat(time*.45f+j*.167f,1);
                var bead=AlongWind(a,mid,b,u);
                fx.Dot(bead,.063f,Fade(ink,power*Sin(PI*u)));
                lenses.Place(bead,.013f*power*Sin(PI*u),1.04f);
            }
        }
        for(int i=0;i<3;i++){
            float reach=InvitationReach(i,t);
            if(reach<.001f)continue;
            // Light travels along her outstretched hand. Nothing appears
            // between the viewer and the dancer during a passive viewing.
            var wrist=palm[i==1?1:0].bone;
            fx.Dot(wrist.position,.058f,Fade(pearl,reach*.70f));
            if(ConductGlow>.01f)
                fx.Stream(WandTip,V.Lerp(WandTip,wrist.position,.48f)+Y(.11f),wrist.position,
                    time,mint,.0016f,.48f*ConductGlow*reach);
        }
        if(bloomReply>.001f)for(int i=0;i<8;i++){
            float f=Repeat((t-answeredAt[2])*.44f+i*.125f,1);
            V p=V.Lerp(Jaw(i),r.apex,f)+r.east*(.38f*Sin(f*PI)*Sin(i+time));
            fx.Dot(p,.076f,Fade(gold,bloomReply*Sin(PI*f)));
            fx.Burst(Jaw(i),bloomReply,gold,.18f);
        }
    }
    void PointerLight(){
        if(rotating)return;
        aim=spatialPointer?ArcWorld(hand.local):ToWorld(hand.local);
        DrawCursor();
    }

}
}
