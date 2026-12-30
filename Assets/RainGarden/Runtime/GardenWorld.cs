using UnityEngine;
using System;
using static UnityEngine.Mathf;

namespace Ningbo.Rain {
public sealed class GardenWorld : MonoBehaviour {
    [Tooltip("A 水与弦，B 风与花，C 夹叶。坐标即各展台台面中心。")]
    public Transform[] beds=new Transform[3];
    public Transform pavilion, canopy;
    public Transform[] pitchers=new Transform[2], leaves=new Transform[2], spires=new Transform[6], pipes=new Transform[6];
    public Transform[] mouths=new Transform[6], lips=new Transform[2], tips=new Transform[2], beads=new Transform[6];
    public Transform[] traps=new Transform[8], jaws=new Transform[16], sensors=new Transform[16];
    public Transform[] rosettes=new Transform[6], blooms=new Transform[6], petals=new Transform[6];
    public Material glow,line;
    // Legacy TextMesh uses an overlay material. Hide its back when the visitor
    // looks across the D-shaped terrace at the other side of the same bed.
    Renderer[] labels;
    void Awake(){
        for(int i=0;i<traps.Length;i++)if(traps[i])Plant(traps[i],i);
    }
    void LateUpdate(){CullPlaques();}
    public void CullPlaques(){
        if(!pavilion||!pavilion.gameObject.activeInHierarchy)return;
        var camera=Camera.main;if(!camera)return;
        if(labels==null)labels=Array.ConvertAll(pavilion.GetComponentsInChildren<TextMesh>(true),t=>t.GetComponent<Renderer>());
        foreach(var r in labels){
            if(!r)continue;
            var toward=camera.transform.position-r.transform.position;
            bool visible=!camera.orthographic&&Vector3.Dot(toward.normalized,-r.transform.forward)>.20f;
            if(r.enabled!=visible)r.enabled=visible;
        }
    }
    public Vector3 At(int b,float x,float y,float z=0)=>beds[b].TransformPoint(new Vector3(x,y,z));
    public static readonly Vector3[] focus={new(0,.47f,-.035f),new(0,.50f,0),new(0,.48f,-.03f)};
    public Vector3 Center(int b)=>beds[b].TransformPoint(focus[b]);
    // One snapshot per frame, after Quest has synchronized all three anchors.
    internal readonly struct Room {
        public readonly Vector3 center,east,north,posA,posB,posC,apex;
        public readonly float floor,span;
        public Room(GardenWorld w){
            var a=w.beds[0].position;var b=w.beds[1].position;var c=w.beds[2].position;
            center=(a+b+c)/3f;
            floor=c.y-.70f;
            var axis=Vector3.ProjectOnPlane(a-b,Vector3.up);
            span=axis.magnitude;
            east=span>.01f?axis/span:Vector3.right;
            north=Vector3.Cross(east,Vector3.up);
            if(Vector3.Dot(north,c-center)<0)north=-north;
            posA=w.Center(0)+Vector3.up*.55f;
            posB=w.Center(1)+Vector3.up*.58f;
            posC=w.Center(2)+Vector3.up*.45f;
            var sky=Vector3.Lerp(center,c,.72f)+north*1.37f;
            sky.y=floor+3.45f;apex=sky;
        }
        public Vector3 At(float x,float y,float z){
            var p=center+x*east+z*north;
            p.y=floor+y;return p;
        }
    }
    public Vector3 AtTrap(int i)=>traps[i].position;
    // Flora uses the same midrib for the baked mesh and the live slide.
    public static Vector3 RainCrest(int i)=>new(i==0?.29f:-.29f,.91f,-.02f);
    public Vector3 CupAxis(int i){
        var lip=lips[i].localPosition;
        return new Vector3(lip.x,lip.y+.026f,0);
    }
    public Vector3 RestCup(int i){
        var jar=pitchers[i];
        return jar.localPosition+Vector3.Scale(CupAxis(i),Vector3.one*HallPlan.JarScale);
    }
    // Cache the two ends for a whole draw or hit-test, including calibration
    // scale. The arch still passes through both vertical drops.
    public readonly struct Strand {
        readonly Vector3 a,span,offset,slope;
        internal Strand(GardenWorld w,int row,float bend){
            var bed=w.beds[0];
            a=w.beads[row*2].position;
            var b=w.beads[row*2+1].position;span=b-a;
            var local=bed.InverseTransformPoint(a);
            var other=bed.InverseTransformPoint(b);
            // Solve a cubic through the two bead ends and both drop axes.
            // Unlike a fixed depth offset this also works while one gland bends.
            var left=w.RestCup(0);var right=w.RestCup(1);
            float u=Clamp(InverseLerp(local.x,other.x,left.x),.04f,.48f);
            float v=Clamp(InverseLerp(local.x,other.x,right.x),.52f,.96f);
            float d0=(left.z-Lerp(local.z,other.z,u))/(4*u*(1-u));
            float d1=(right.z-Lerp(local.z,other.z,v))/(4*v*(1-v));
            float dz=(d1-d0)/(v-u);
            offset=bed.TransformVector(new Vector3(0,bend-.026f,d0-dz*u));
            slope=bed.TransformVector(Vector3.forward*dz);
        }
        public Vector3 At(float u)=>a+span*u+(offset+slope*u)*(4*u*(1-u));
    }
    public Strand SilkCurve(int row,float bend=0)=>new Strand(this,row,bend);
    public Vector3 Silk(int row,float u,float bend=0)=>SilkCurve(row,bend).At(u);
    public static Vector3 TrapPosition(int i){
        float a=(i-3.5f)*.244f;
        return new Vector3(1.38f*Sin(a),.265f+.049f*Cos(i*2.6f)+.078f*Abs(Sin(a)),1.08f-1.38f*Cos(a));
    }
    public static void Plant(Transform t,int i){
        float size=1.02f+.10f*Sin(2.37f*i+.45f);
        var tilt=Quaternion.Euler(5*Cos(2.7f*i),(i-3.5f)*6+6*Sin(4.1f*i),2*Sin(i*1.81f));
        var pos=TrapPosition(i);
        t.localScale=Vector3.one*size;
        t.localRotation=tilt;
        // Replan also accepts the shorter stems baked with the earlier crowns.
        var stem=t.Find("莲座");
        if(stem&&stem.TryGetComponent<MeshFilter>(out var filter)&&filter.sharedMesh){
            float length=-filter.sharedMesh.bounds.min.y;
            if(length>.05f)stem.localScale=new Vector3(1,Max(1,pos.y/length),1);
        }
        // Compensate for scale at the stem base so the rosette stays on the bed.
        pos.y*=size*(tilt*Vector3.up).y;
        t.localPosition=pos;
    }
}
}
