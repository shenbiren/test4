using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
// Map right is +X, top is +Z. Metres are estimates, not surveyed coordinates.
public static class HallPlan {
    public const float Width=3.47f, Back=2.75f, Bottom=-2.76f;
    public const float X=.2f, Z=2.07f, Radius=1.81f, Arm=3.03f, Lip=1.21f, ArmBack=2.43f;
    public static float Join=>X+Sqrt(Radius*Radius-(Z-Lip)*(Z-Lip));
    public static V Arc(float angle, float r)=>new V(X+Sin(angle)*r,0,Z-Cos(angle)*r);
    // Top edge of ⑦ from the rainforest side to the desert side.
    static V Curve(V a,V b,V c,V d,float t){
        float s=1-t;return a*(s*s*s)+b*(3*s*s*t)+c*(3*s*t*t)+d*(t*t*t);
    }
    public static V South(float u){
        V P(float x,float z)=>new V(x,0,z);
        var l=P(-Width,1.28f);var a=P(-2.78f,.80f);var b=P(X,-1.31f);var c=P(2.48f,-.294f);var r=P(Width,-.035f);
        if(u<.17f)return Curve(l,P(-2.98f,1.28f),P(-2.88f,1.28f),a,u/.17f);
        if(u<.56f)return Curve(a,P(-2.477f,-.84f),P(-1.31f,-1.31f),b,(u-.17f)/.39f);
        if(u<.87f)return Curve(b,P(1.97f,-1.31f),P(1.985f,-.91f),c,(u-.56f)/.31f);
        return Curve(c,P(2.70f,-.035f),P(2.97f,-.035f),r,(u-.87f)/.13f);
    }
    public static float SouthEdge(float x){
        float a=0,b=1;
        for(int j=0;j<15;j++){float c=(a+b)*.5f;if(South(c).x<x)a=c;else b=c;}
        return South((a+b)*.5f).z;
    }
    // Body clearance on a curved path. Keep the two side openings accessible.
    public static float NorthEdge(float x,float margin){
        float r=Radius+margin,h=Abs(x-X);
        float z=h<r?Z-Sqrt(Max(0,r*r-h*h)):Back;
        if(x>Join-margin)z=Min(z,Lip-margin);
        return Min(z,Back-margin);
    }
    public static V Walk(V p){
        p.x=Clamp(p.x,-Width+.105f,Width-.105f);
        float z=SouthEdge(p.x)+.17f;
        z=Max(z,SouthEdge(p.x-.128f)+.106f,SouthEdge(p.x+.128f)+.106f);
        p.z=Clamp(p.z,z,NorthEdge(p.x,.17f));return p;
    }
    public static V Step(V from,V proposed){
        // At the tall left edge of ⑥ a lateral step must stop at the return,
        // not push the operator abruptly down the sloped part of the path.
        var v=Walk(proposed);
        if(Abs(proposed.z-v.z)<=.055f)return v;
        V slide=Walk(new V(from.x,proposed.y,proposed.z));
        if(Abs(slide.z-proposed.z)<Abs(v.z-proposed.z))return slide;
        return v;
    }
    // Map right is the desert entrance. A and B share the outer bog. C faces
    // across the path, centred on the semicircle, clear of the east annex.
    public static V Eye(int station){
        var p=station==0?new V(1.43f,1.51f,-.014f):station==1?new V(-.49f,1.51f,-.32f):new V(.15f,1.51f,-.72f);
        return Walk(p);
    }
    // The plants face local -Z. Pitch, eye height and the wand pose must
    // never tilt, raise or swivel a floor-level installation.
    internal static void StandardArc(GardenWorld w,Transform eye,float floor){
        V forward=V.ProjectOnPlane(eye.forward,V.up);
        if(forward.sqrMagnitude<.01f)forward=V.Cross(eye.right,V.up);
        V origin=eye.position;origin.y=floor+.70f;
        Quaternion yaw=Quaternion.LookRotation(forward,V.up);
        for(int i=0;i<3;i++){
            var bed=w.beds[i];
            Quaternion bearing=yaw*Quaternion.AngleAxis(i==0?68:i==1?-68:0,V.up);
            bed.localScale=V.one;
            bed.SetPositionAndRotation(origin+bearing*V.forward*(i==2?1.95f:1.65f),bearing);
            bed.gameObject.SetActive(true);
        }
    }
    static float HalfWidth(int i)=>i==2?1.20f:.81f;
    public const float JarScale=1.26f,LeafScale=1.26f,SundewScale=1.28f;
    internal static V FrameCorner(Transform bed,int i,int n)=>
        bed.TransformPoint(new V((n==0||n==3?-1:1)*HalfWidth(i),.012f,n<2?-.47f:.50f));
    // Four separating axes of the calibration rectangles, including yaw
    // and scale. A positive gap guarantees clear space between the frames.
    public static float FrameGap(GardenWorld w,int i,int j){
        var a=w.beds[i];var b=w.beds[j];
        V delta=a.TransformPoint(V.forward*.015f)-b.TransformPoint(V.forward*.015f);
        float Extent(Transform t,int index,V axis)=>
            HalfWidth(index)*Abs(V.Dot(t.TransformVector(V.right),axis))+
            .485f*Abs(V.Dot(t.TransformVector(V.forward),axis));
        float Gap(V axis){
            axis=V.ProjectOnPlane(axis,V.up).normalized;
            return Abs(V.Dot(delta,axis))-Extent(a,i,axis)-Extent(b,j,axis);
        }
        return Max(Max(Gap(a.right),Gap(a.forward)),Max(Gap(b.right),Gap(b.forward)));
    }
    public static void Place(GardenWorld w){
        void At(int i,string title,V p,float yaw){
            var b=w.beds[i];b.name=title;b.localPosition=p;b.localRotation=Quaternion.Euler(0,yaw,0);
        }
        At(0,"A   ⑦  猪笼草与茅膏菜",new V(1.64f,.70f,-1.79f),158);
        At(1,"B   ⑦  瓶子草与捕虫堇",new V(-1.05f,.70f,-1.82f),-159);
        At(2,"C   ⑥  捕蝇草弧阵",new V(.2f,.70f,1.06f),0);
        PlaceBog(w);
        for(int i=0;i<8;i++)GardenWorld.Plant(w.traps[i],i);
    }
    // BotanicalBake can replant both bogs without touching calibrated anchors.
    public static void PlaceBog(GardenWorld w){
        for(int i=0;i<2;i++){
            float sign=i==0?-1:1;
            w.pitchers[i].localScale=V.one*JarScale;
            w.pitchers[i].localPosition=new V(sign*.289f,.119f,-.062f);
            w.leaves[i].localScale=V.one*LeafScale;
            w.leaves[i].localPosition=new V(sign*.598f,.165f,w.RestCup(i).z-LeafScale*w.tips[i].localPosition.z);
        }
        for(int i=0;i<6;i++){
            int k=i/2,s=i%2==0?-1:1;
            // Viewed from -Z, row 0 is highest and furthest away.
            w.spires[i].localScale=V.one*SundewScale;
            w.spires[i].localPosition=new V(s*(.489f+.096f*k),.169f,-.046f-.148f*k);
            float x=-.65f+.26f*i;
            var r=w.rosettes[i];r.SetParent(w.beds[1],false);
            r.localPosition=new V(x,.155f,-.267f+.037f*Cos(2.4f*i));
            r.localRotation=Quaternion.identity;
            var pipe=w.pipes[i];
            pipe.localPosition=new V(x,.140f,.127f+.036f*Cos(i*2.5f));
            pipe.localScale=new V(1.18f,1.12f,1.18f);
        }
    }
}
}
