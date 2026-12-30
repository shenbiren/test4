using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    bool rayReady,blocked;
    int pointerVersion;
    bool spatialPointer=>xr
#if UNITY_EDITOR
        ||simulatedPointer
#endif
        ;
    const float ArcScale=.79f;
    const float ArcOriginY=.34f;

    // A sample discontinuity is never a stroke or a release. Preserve the
    // completed notes, including a wave that has already been committed.
    void CancelContact(){
        CancelPlants();
        StopHaptic();
        hadHand=false;handSpeed=handDelta=V.zero;trailCount=0;
    }
    void InterruptPointer(){
        CancelContact();rayReady=false;pointerVersion++;
        blocked=true;
    }
    static bool ValidRay(Ray ray)=>Finite(ray.origin)&&Finite(ray.direction)&&ray.direction.sqrMagnitude>.5f;
    Ray Stabilize(Ray next,float step){
        if(!rayReady){rayReady=true;return next;}
        float cosine=V.Dot(pointer.direction,next.direction);
        // A pose jump after occlusion cannot play every plant between hands.
        if(cosine<.16f||(pointer.origin-next.origin).sqrMagnitude>.16f){
            CancelContact();return next;
        }
        // Suppress sub-degree aim tremor. A purposeful flick bypasses the
        // low-pass filter so even a very fast swipe keeps its full segment.
        float motion=Max((next.direction-pointer.direction).magnitude,2*(next.origin-pointer.origin).magnitude);
        float responsiveness=Ease(.003f,.030f,motion);
        float blend=Lerp(1-Exp(-38*step),1,responsiveness);
        return new Ray(V.Lerp(pointer.origin,next.origin,blend),V.Lerp(pointer.direction,next.direction,blend).normalized);
    }
    bool CanProject(Ray ray){
        if(!ValidRay(ray))return false;
        if(phase==Moment.Concert)
            return V.Dot(normal,ray.direction)>.23f&&V.Dot(center-ray.origin,normal)>.065f;
        if(phase==Moment.Farewell||phase==Moment.Across||phase==Moment.Crossing)return true;
        if(area>0&&!InReach(area))return true;
        var bed=w.beds[area];
        var o=bed.InverseTransformPoint(ray.origin);
        var d=bed.InverseTransformDirection(ray.direction);
        if(area==2&&spatialPointer)return o.z<-.34f&&d.z>.055f;
        if(area==2)return V.Dot(normal,ray.direction)>.2f;
        float z=area==1?.13f:-.07f;
        if(d.z<.04f||o.z>=z-.02f)return false;
        var p=o+d*((z-o.z)/d.z);
        return Abs(p.x)<2&&p.y>-1&&p.y<1.65f;
    }

    // Measure the actual ray at the depth of the nearest point on the
    // eight-jaw arc. A flat head-relative plane can sit behind an extended
    // controller. Keeping the residual offset avoids auto-hits on misses.
    V ArcAim(Ray ray){
        var bed=w.beds[2];
        V o=bed.InverseTransformPoint(ray.origin);
        V d=bed.InverseTransformDirection(ray.direction).normalized;
        float best=float.PositiveInfinity;
        V hit=default,a=JawLocal(0);
        for(int i=1;i<8;i++){
            V b=JawLocal(i),span=b-a;
            V cross=span-d*V.Dot(span,d);
            float u=Clamp01(V.Dot(o-a,cross)/Max(1e-7f,cross.sqrMagnitude));
            var q=a+span*u;
            var p=o+d*Max(0,V.Dot(d,q-o));
            float gap=(q-p).sqrMagnitude;
            if(gap<best){best=gap;hit=p;}
            a=b;
        }
        return ArcPad(hit);
    }
    static V ArcPad(V point)=>new V(point.x,point.y-ArcOriginY)*ArcScale;
    V JawLocal(int i)=>w.traps[i].localPosition+Y(.049f);
    V ArcWorld(V pad){
        float x=pad.x/ArcScale;
        V a=JawLocal(0);
        for(int i=1;i<8;i++){
            V b=JawLocal(i);
            if(x<=b.x||i==7)
                return C(x,pad.y/ArcScale+ArcOriginY,Lerp(a.z,b.z,InverseLerp(a.x,b.x,x))-.012f);
            a=b;
        }
        return Jaw(7);
    }
    Gesture SamplePointer(bool down,float step,Ray previous){
        blocked=false;
        if(phase==Moment.Beat||phase==Moment.Concert){
            SetPlane(step);
            if(hadHand&&following&&!(phase==Moment.Beat&&spatialPointer))lastHand=ScoreAim(previous);
        }
        if(latched||!CanProject(pointer)){
            InterruptPointer();allowStroke=false;wasDown=down;
            latched=down;
            return default;
        }
        V local=Project(pointer);
        var g=new Gesture(local,down&&!wasDown,down,!down&&wasDown);
        wasDown=down;
        if(spatialPointer&&!down&&!g.released&&hadHand){
            float speed=(local-lastHand).magnitude/Max(step,.005f);
            allowStroke=speed>.113f*strokeScale;
        }
        return g;
    }
#if UNITY_EDITOR
    bool simulatedPointer;
    public void BeginPointerReview(bool enable){
        if(!Application.isBatchMode||xr)throw new System.InvalidOperationException("Use desktop batch review.");
        simulatedPointer=enable;underTest=true;wasDown=latched=blocked=framed=rayReady=false;
        CancelContact();
    }
    public void RehearseRay(Ray ray,bool down,float step){
        if(!simulatedPointer)throw new System.InvalidOperationException("Start a pointer review first.");
        var prev=pointer;allowStroke=true;
        pointer=ValidRay(ray)?Stabilize(ray,step):default;
        var input=SamplePointer(down,step,prev);
        audioTrack.Simulate(step);Advance(input,step);
    }
    public bool PointerBlocked=>blocked;
    public V ReviewArcAim(Ray ray)=>ArcAim(ray);
    public V ReviewConductWorld(V pad)=>ToWorld(pad);
    public void ReviewInterrupt(){InterruptPointer();wasDown=latched=true;}
#endif
}
}
