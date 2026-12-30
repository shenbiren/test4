using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // Time-normalized rotation integral. Matching velocities at both ramp
    // boundaries keep the head, wing springs and light ribbons in phase.
    static float Revolve(float from,float to,float t){
        const float ramp=.16f;
        float u=InverseLerp(from,to,t);
        float x=Min(u,1-u);
        float a=x/ramp;
        float path=x<ramp?ramp*a*a*a*(1-.5f*a):x-.5f*ramp;
        return u<=.5f?path/(1-ramp):1-path/(1-ramp);
    }

    // The value stays on the unit sphere. Match the derivative at each key
    // on both sides of the segment. Short holds limit tangent overshoot.
    static V Through(V p,V a,V b,V n,float k,float before,float after){
        p=p.normalized;a=a.normalized;b=b.normalized;n=n.normalized;
        V Tangent(V previous,V at,V next,float length){
            V v=V.ProjectOnPlane(next-previous,at)*length;
            return V.ClampMagnitude(v,.72f*Min((previous-at).magnitude,(next-at).magnitude));
        }
        float v=1-k;
        V slopeA=Tangent(p,a,b,before),slopeB=Tangent(a,b,n,after);
        return (V.Slerp(a,b,k*k*(3-2*k))+k*v*(v*slopeA-k*slopeB)).normalized;
    }
    static BalletPose Between(int index,float t){
        var previous=phrases[Max(0,index-2)];
        var first=phrases[index-1];var last=phrases[index];
        var next=phrases[Min(phrases.Length-1,index+1)];
        BalletPose p=previous.pose,a=first.pose,b=last.pose,n=next.pose;
        float length=last.at-first.at;
        float u=InverseLerp(first.at,last.at,t),v=1-u;
        float before=length/Max(.01f,last.at-previous.at),after=length/Max(.01f,next.at-first.at);
        // The shoulders lead. Elbows and wrists arrive a little later and
        // the gaze leaves first. Preserve all authored key-pose timestamps.
        float overlap=16*u*u*v*v;
        float arm=u+.038f*overlap,fore=u-.052f*overlap;
        float leg=u+.018f*overlap,ankle=u-.019f*overlap;
        V Path(V start,V from,V to,V end,float f)=>Through(start,from,to,end,f,before,after);
        float Slope(float w,float x,float y,float z,float k){
            float r=1-k;
            return Lerp(x,y,k*k*(3-2*k))+.84f*k*r*(r*(y-w)*before-k*(z-x)*after);
        }
        return new BalletPose(
            Path(p.left,a.left,b.left,n.left,arm),Path(p.foreL,a.foreL,b.foreL,n.foreL,fore),
            Path(p.right,a.right,b.right,n.right,arm),Path(p.foreR,a.foreR,b.foreR,n.foreR,fore),
            Path(p.support,a.support,b.support,n.support,leg),Path(p.shin,a.shin,b.shin,n.shin,ankle),
            Path(p.free,a.free,b.free,n.free,leg),Path(p.calf,a.calf,b.calf,n.calf,ankle),
            Slope(p.pitch,a.pitch,b.pitch,n.pitch,u),Slope(p.gaze,a.gaze,b.gaze,n.gaze,u+.077f*overlap),
            Slope(p.twist,a.twist,b.twist,n.twist,u+.046f*overlap),Slope(p.wrist,a.wrist,b.wrist,n.wrist,u-.07f*overlap));
    }

    readonly Transform[,,] fingers=new Transform[2,5,3];
    readonly Joint[] eyes=new Joint[2];
    float accentAt;
    V replyDirection;
    void BindExpression(Transform[] all){
        string[] digits={"index","middle","ring","little","thumb"};
        string[] parts={"_proximal","_intermediate","_distal"};
        Transform Find(string name)=>System.Array.Find(all,b=>b.name==name);
        for(int i=0;i<2;i++){
            string side=i==0?".L":".R";
            eyes[i]=new Joint(Find("eye"+side));
            for(int j=0;j<5;j++)for(int k=0;k<3;k++)
                fingers[i,j,k]=Find(digits[j]+parts[k]+side);
        }
    }
    // Both eyes have +Z optical axes in the supplied rig. Use each pupil's
    // own position for convergence after adjusting the neck and head.
    public int ContactMask{get;private set;}
    int contactIndex;
    float contactWeight;
    // Keep the audience's reply inside the close of the first invitation.
    float SmileAt=>Clamp(answeredAt[0]+2.88f,15.84f,16f);
    float LookAtVisitor(float t){
        int index=t<7?0:t<.5f*(InviteSeconds(0)+SmileAt)?1:t<33?2:3;
        float centerTime=index==0?1.65f:index==1?InviteSeconds(0):
            index==2?SmileAt:51.45f;
        float offset=Abs(t-centerTime);
        contactIndex=index;
        contactWeight=1-Ease(.35f,.99f,offset);
        // The body leads the look, leaving only a small turn for the head.
        return 1-Ease(1.12f,1.93f,offset);
    }
    void FocusEyes(float greeting){
        if(contactWeight<=0||!eyes[0].bone||!eyes[1].bone)return;
        var skull=head.bone;
        void TurnTowards(Transform pivot,V from,V target,float fraction,float limit){
            if(!UnitDirection(target,out V direction))return;
            var correction=Quaternion.FromToRotation(from,direction);
            float arc=Quaternion.Angle(Quaternion.identity,correction);
            var partial=Quaternion.Slerp(Quaternion.identity,correction,
                contactWeight*Min(fraction,limit/Max(.001f,arc)));
            pivot.rotation=SafeRotation(partial*pivot.rotation,pivot.rotation);
        }
        V Midpoint()=>.5f*(eyes[0].bone.position+eyes[1].bone.position);
        TurnTowards(neck.bone,skull.forward,eye.position-Midpoint(),.28f,16);
        TurnTowards(skull,skull.forward,eye.position-Midpoint(),.81f,40);
        if(greeting>0)
            skull.localRotation=skull.localRotation*Quaternion.Euler(.6f*greeting,-6.8f*greeting,3.2f*greeting);
        bool met=contactWeight>.99f;
        for(int i=0;i<2;i++){
            var iris=eyes[i].bone;
            var target=eye.position-iris.position;
            TurnTowards(iris,iris.forward,target,1,18);
            met&=V.Dot(iris.forward,target.normalized)>.9998f;
        }
        if(met)ContactMask|=1<<contactIndex;
    }
    void BalletHand(int i,float beat,float palmHeight,float wrist){
        float sign=i==0?1:-1;
        // From the outstretched bind pose. Preserve a little more curve in
        // the ring and little fingers, with the thumb away from the palm.
        for(int j=0;j<4;j++){
            float ripple=Sin(beat-.48f*j+.35f*sign);
            float curl=6f+2.75f*j+.20f*wrist-2.1f*palmHeight+1.9f*ripple-4*danceAccent;
            float splay=(1.45f-j)*(2.8f+.7f*ripple+danceAccent*2);
            for(int k=0;k<3;k++){
                var joint=fingers[i,j,k];if(!joint)continue;
                float amount=k==0?.77f:k==1?1:.51f;
                joint.localRotation=Quaternion.Euler(0,k==0?splay*sign:0,sign*curl*amount);
            }
        }
        for(int k=0;k<3;k++){
            var thumb=fingers[i,4,k];if(!thumb)continue;
            thumb.localRotation=Quaternion.Euler(k==0?8:0,sign*(k==0?-22+2.6f*Cos(beat):-4),sign*(4+2*Sin(beat-k*.25f)));
        }
    }
    float Respond(float now){
        float d=now-accentAt;
        return Ease(0,.105f,d)*(1-Ease(.105f,.57f,d));
    }
}
}
