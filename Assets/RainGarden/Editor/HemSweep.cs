using UnityEngine;
using System.Linq;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Camera-independent check of the centre lines against the deformed hem.
// Reproduce the small GPU correction from Sylph.shader after BakeMesh. The
// renderer has already included the performer's scale in the baked points.
internal static class HemSweep {
    internal static int intersections;
    internal static int checkedPoses;
    static SkinnedMeshRenderer dress;
    static Mesh mesh;
    static V[] p;
    static int[] triangles;
    static Vector2[] weights;
    static Transform[] starts,mids,ends;
    static readonly List<V> posed=new();
    static int samples,contactsBefore,contactsAfter;
    static float worstBefore,worstAfter;
    static int partialSamples,partialBefore,partialAfter;
    static int surfacePoses,surfaceSamples,centresBefore,centresAfter,liningBefore,liningAfter;
    static V[] previous;
    static float Sat(float v,float lo,float hi){float a=Clamp01((v-lo)/(hi-lo));return a*a*(3-2*a);}
    static V Fix(V pos,Vector4[] legs,int k) {
        V d=(pos-(V)legs[k])*legs[k].w;
        float along=V.Dot(d,legs[k+1]);
        float lat=Abs(V.Dot(d,legs[k+2]));
        float elev=V.Dot(d,legs[k+3]);
        float radius=Lerp(.091f,.059f,Sat(along,.12f,.315f));
        float reach=Sat(along,.016f,.089f)*(1-Sat(along-legs[k+1].w,.04f,.185f));
        float across=1-Sat(lat,.018f,radius+.074f);
        float correct=Clamp(radius-elev,0,.134f)*Sat(elev,-.181f,-.037f);
        return (V)legs[k+3]*(reach*across*correct*legs[k+2].w);
    }
    // Work in unscaled costume metres. The shell covers the tapered
    // safety lining and the calf, with a shared radius at the knee.
    static float Gap(V d,Vector4 segment,bool calf,out V offset){
        float along=Clamp(V.Dot(d,segment),0,segment.w);
        offset=d-(V)segment*along;
        float radius=calf?Lerp(.062f,.044f,Sat(along,.064f,.34f)):
            Lerp(.083f,.062f,Sat(along,.105f,.32f));
        return radius-Sqrt(Max(.000064f,offset.sqrMagnitude));
    }
    static V Belt(V p,Vector4[] legs,float weight){
        V right=legs[14],front=legs[15],d=(p-(V)legs[13])*legs[0].w;
        float y=V.Dot(d,V.Cross(front,right)),taper=Sat(y,.01f,.14f);
        float x=V.Dot(d,right),z=V.Dot(d,front)-Lerp(-.003f,.032f,taper);
        float u=x/Lerp(.144f,.098f,taper),v=z/Lerp(.09f,.072f,taper);
        float band=Sat(y,-.092f,-.022f)*(1-Sat(y,.102f,.147f));
        float expansion=Clamp(1/Sqrt(Max(.01f,u*u+v*v))-1,0,.18f);
        return p+(right*x+front*z)*(expansion*band*weight*legs[13].w);
    }
    static V Fit(V p,Vector4[] legs,int k,int shin,float weight,float margin){
        V d=(p-(V)legs[k])*legs[k].w;
        float gap=Gap(d,legs[k+1],false,out V delta)+margin;
        V push=delta*(weight*Clamp(gap,0,.034f)/Sqrt(Max(.000064f,delta.sqrMagnitude)));
        V calf=d+push-(V)legs[k+1]*legs[k+1].w;
        gap=Gap(calf,legs[shin],true,out delta)+margin;
        push+=delta*(weight*Clamp(gap,0,.034f)/Sqrt(Max(.000064f,delta.sqrMagnitude)));
        return p+push/Max(legs[k].w,.001f);
    }
    static V Project(V original,Vector4[] legs,float mask,bool legacy){
        float weight=legacy?mask:Max(mask,Sat(mask,.002f,.19f));
        float margin=legacy?0:.006f;
        V v=legacy?original:Belt(original,legs,weight);
        v=Fit(Fit(v,legs,0,11,weight,margin),legs,4,12,weight,margin);
        V moved=(v-original)*legs[0].w;
        if(moved.sqrMagnitude>1e-8f){
            v=Fit(Fit(v,legs,0,11,weight,margin),legs,4,12,weight,margin);
            V shift=(v-original)*legs[0].w;
            v=original+(v-original)*Min(1,(legacy?.056f:.062f*weight)/Sqrt(Max(1e-8f,shift.sqrMagnitude)));
        }
        return v;
    }
    static float Intrusion(V p,Vector4[] legs){
        float depth=0;
        for(int i=0;i<2;i++){
            int k=i*4;
            V d=(p-(V)legs[k])*legs[k].w;
            depth=Max(depth,Gap(d,legs[k+1],false,out _));
            depth=Max(depth,Gap(d-(V)legs[k+1]*legs[k+1].w,legs[11+i],true,out _));
        }
        return depth;
    }
    internal static void Report(){
        // Count vertex/pose pairs inside a conservative contact shell.
        // These are proximity samples, not confirmed visible intersections.
        Debug.Log($"HEM_VOLUME poses={checkedPoses} fullWeightSamples={samples} thresholdMm=1 " +
            $"before={contactsBefore} after={contactsAfter} maxBeforeMm={1000*worstBefore:F2} maxAfterMm={1000*worstAfter:F2}");
        Debug.Log($"HEM_PARTIAL samples={partialSamples} thresholdMm=1 before={partialBefore} after={partialAfter}");
        Debug.Log($"HEM_SURFACE hz=6 poses={surfacePoses} triangles={surfaceSamples} " +
            $"centreV7={centresBefore} centreNow={centresAfter} liningV7={liningBefore} liningNow={liningAfter}");
        if(samples==0||contactsAfter>contactsBefore)
            throw new System.InvalidOperationException("No hem data or increased contact after projection.");
    }
    static float Hit(V a,V b,V c,V origin,V direction){
        var e1=b-a;var e2=c-a;
        var h=V.Cross(direction,e2);
        float s=V.Dot(h,e1);if(Abs(s)<.000000001f)return -1;
        var t=origin-a;
        float u=V.Dot(h,t)/s;if(u<0||u>1)return -1;
        var q=V.Cross(t,e1);
        float v=V.Dot(q,direction)/s;if(v<0||v+u>1)return -1;
        return V.Dot(e2,q)/s;
    }
    // Independent triangle test against the actual skinned lining, not the
    // leg proxies. Bin its faces around the pelvis to keep the editor run short.
    static SkinnedMeshRenderer lining;
    static Mesh liningMesh;
    static int[] liningIndices;
    static V[] clothWorld,boxMin,boxMax;
    static readonly List<V> liningPoints=new();
    const int Grid=12;
    static readonly List<int>[] cells=new List<int>[Grid*Grid*Grid];
    static V centre;
    static float invCell;
    static int Cell(float f)=>Clamp(FloorToInt(f*invCell)+Grid/2,0,Grid-1);
    static bool Pierces(V a,V b,V c,V origin,V end){
        float t=Hit(a,b,c,origin,end-origin);
        return t>=0&&t<=1;
    }
    static bool Face(V a,V b,V c,int add=-1){
        V lo=V.Min(V.Min(a,b),c)-centre,hi=V.Max(V.Max(a,b),c)-centre;
        if(add>=0){boxMin[add]=lo;boxMax[add]=hi;}
        int x0=Cell(lo.x),y0=Cell(lo.y),z0=Cell(lo.z),x1=Cell(hi.x),y1=Cell(hi.y),z1=Cell(hi.z);
        for(int z=z0;z<=z1;z++)for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
            int key=x+Grid*(y+Grid*z);
            if(add>=0){(cells[key]??=new List<int>()).Add(add);continue;}
            var bin=cells[key];if(bin==null)continue;
            foreach(int i in bin){
                V l=boxMin[i],h=boxMax[i];
                if(hi.x<l.x||hi.y<l.y||hi.z<l.z||lo.x>h.x||lo.y>h.y||lo.z>h.z)continue;
                V u=clothWorld[liningIndices[i]],v=clothWorld[liningIndices[i+1]],w=clothWorld[liningIndices[i+2]];
                if(Pierces(a,b,c,u,v)||Pierces(a,b,c,v,w)||Pierces(a,b,c,w,u)||
                   Pierces(u,v,w,a,b)||Pierces(u,v,w,b,c)||Pierces(u,v,w,c,a))return true;
            }
        }
        return false;
    }
    static void InspectSurface(Vector4[] legs){
        surfacePoses++;
        centre=legs[13];invCell=legs[0].w/.0625f;
        foreach(var bin in cells)bin?.Clear();
        lining.BakeMesh(liningMesh,false);liningMesh.GetVertices(liningPoints);
        var m=Matrix4x4.TRS(lining.transform.position,lining.transform.rotation,V.one);
        for(int j=0;j<liningIndices.Length;j++)clothWorld[liningIndices[j]]=m.MultiplyPoint3x4(liningPoints[liningIndices[j]]);
        for(int j=0;j<liningIndices.Length;j+=3)
            Face(clothWorld[liningIndices[j]],clothWorld[liningIndices[j+1]],clothWorld[liningIndices[j+2]],j);
        // Compare the old and new vertex projections on identical poses.
        for(int t=0;t<triangles.Length;t+=3){
            int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
            if(weights[a].x<=.001f&&weights[b].x<=.001f&&weights[c].x<=.001f)continue;
            surfaceSamples++;
            if(Intrusion((previous[a]+previous[b]+previous[c])/3,legs)>.001f)centresBefore++;
            if(Intrusion((p[a]+p[b]+p[c])/3,legs)>.001f)centresAfter++;
            if(Face(previous[a],previous[b],previous[c]))liningBefore++;
            if(Face(p[a],p[b],p[c]))liningAfter++;
        }
    }
    public static void Measure(RainGarden show){
        var root=show.DancerRoot;
        if(!dress){
            checkedPoses=intersections=0;
            samples=contactsBefore=contactsAfter=0;
            partialSamples=partialBefore=partialAfter=0;
            surfacePoses=surfaceSamples=centresBefore=centresAfter=liningBefore=liningAfter=0;
            worstBefore=worstAfter=0;
            dress=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="Dress");
            mesh=new Mesh();p=new V[dress.sharedMesh.vertexCount];
            previous=new V[p.Length];
            lining=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="Body");
            liningMesh=new Mesh();liningIndices=lining.sharedMesh.GetIndices(1);
            boxMin=new V[liningIndices.Length];boxMax=new V[liningIndices.Length];
            clothWorld=new V[lining.sharedMesh.vertexCount];
            triangles=dress.sharedMesh.GetIndices(0);weights=dress.sharedMesh.uv2;
            // Other submeshes use UV2.x for jewel highlights. The shader
            // projects only the Silk material, so exclude those decorations.
            var silk=new bool[p.Length];
            foreach(int i in triangles)silk[i]=true;
            for(int i=0;i<silk.Length;i++)if(!silk[i])weights[i]=Vector2.zero;
            var bones=root.GetComponentsInChildren<Transform>(true);
            Transform[] Find(string n)=>new[]{bones.Single(b=>b.name==n+".L"),bones.Single(b=>b.name==n+".R")};
            starts=Find("upper_leg");mids=Find("lower_leg");
            ends=new[]{bones.Single(b=>b.name=="foot.l"),bones.Single(b=>b.name=="foot.r")};
        }
        dress.BakeMesh(mesh,false);mesh.GetVertices(posed);
        checkedPoses++;
        bool inspect=checkedPoses%12==1;
        var mat=Matrix4x4.TRS(dress.transform.position,dress.transform.rotation,V.one);
        var legs=Shader.GetGlobalVectorArray("_RGCloth");
        for(int i=0;i<p.Length;i++){
            V v=mat.MultiplyPoint3x4(posed[i]);
            if(weights[i].x<=.001f){p[i]=previous[i]=v;continue;}
            p[i]=v+weights[i].x*(Fix(v,legs,0)+Fix(v,legs,4));
            if(legs[8].w>0){
                V d=(p[i]-(V)legs[4])*legs[4].w-(V)legs[5]*legs[5].w;
                float h=V.Dot(d,legs[8]),gap=V.Dot(d,legs[9]),lat=Abs(V.Dot(d,legs[10]));
                float zone=Sat(h,-.08f,.025f)*(1-Sat(h,.40f,.46f))*(1-Sat(lat,.041f,.135f));
                p[i]+=(V)legs[9]*(weights[i].x*legs[8].w*zone*Clamp(.079f-gap,0,.19f)*Sat(gap,-.195f,-.084f));
            }
            V original=p[i];
            p[i]=Project(original,legs,weights[i].x,false);
            if(inspect)previous[i]=Project(original,legs,weights[i].x,true);
            if(!float.IsFinite(p[i].sqrMagnitude))throw new System.InvalidOperationException("Invalid hem vertex");
            if(weights[i].x>=.999f){
                samples++;
                float before=Intrusion(original,legs),after=Intrusion(p[i],legs);
                if(before>.001f)contactsBefore++;
                if(after>.001f)contactsAfter++;
                worstBefore=Max(worstBefore,before);worstAfter=Max(worstAfter,after);
            }else{
                partialSamples++;
                if(Intrusion(original,legs)>.001f)partialBefore++;
                if(Intrusion(p[i],legs)>.001f)partialAfter++;
            }
        }
        if(inspect)InspectSurface(legs);
        for(int j=0;j<4;j++){
            int k=j%2;
            V q=j<2?starts[k].position:mids[k].position;
            V v=(j<2?mids[k].position:ends[k].position)-q;
            int n=0;float last=0;
            for(int t=0;t<triangles.Length;t+=3){
                int a=triangles[t],b=triangles[t+1],c=triangles[t+2];
                if(weights[a].x<=0&&weights[b].x<=0&&weights[c].x<=0)continue;
                float h=Hit(p[a],p[b],p[c],q,v);
                if(h<(j<2?.06f:0)||h>1)continue;
                last=h;n++;
            }
            if(n>0){intersections+=n;Debug.Log($"HEM_CROSS {show.MusicalTime:F2} part={j} n={n} at={last:F2}");}
        }
    }
}
}
