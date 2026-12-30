using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;

namespace Ningbo.Rain.Editor {
// All measurements are metres in the original VRM bind frame. Always start
// from Dress_Rain, including its skirt clearance weights and original UVs.
internal static class SylphCostumeArt {
    const string Folder="Assets/AfterRain/Sylph/Meshes/";
    static float S(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
    enum Part { Keep, Upper, Lower, Sleeve, Silk }
    static V Shape(V p,Part part){
        float x=Abs(p.x),s=Sign(p.x),y=p.y,z=p.z;
        switch(part){
            case Part.Upper:{
                // Lift the leading edge and pull the faceted tip away from
                // the crown. Preserve the short webbing at the shoulder.
                float tip=S(.395f,.687f,x);
                float lift=S(.075f,.37f,x);
                float margin=S(1.165f,1.47f,y);
                p.x+=s*(.009f*lift+.022f*tip+.012f*tip*S(1.635f,1.596f,y));
                p.y+=lift*(.014f+.058f*margin-.015f*tip);
                p.z+=lift*(.013f+.017f*margin);
                break;
            }
            case Part.Lower:{
                // The refracting diamond and its wing use the same map.
                // Leave the droplet intact, with a softer inward sweep
                // along the filament and a clear gap beside the shoe.
                float span=S(.082f,.56f,x),tail=S(.60f,.33f,y);
                float inner=span*(.046f+.023f*tail);
                p.x-=s*(inner-.013f*span*S(.42f,.23f,y));
                p.y+=.046f*tail-.009f*span*S(.79f,.94f,y);
                p.z-=.015f*span*(1-tail);
                break;
            }
            case Part.Sleeve:{
                // Fan the free fabric out from the fitted arm cuff and let
                // it turn back under the wrist in three petal folds.
                float loose=S(.19f,.397f,x)*S(1.144f,1.061f,y);
                float cuff=S(.342f,.454f,x);
                float arc=(z+.005f)*68f+(y-1.078f)*31f;
                p.x+=s*cuff*(.009f+.012f*Cos(arc))*S(1.16f,1.046f,y);
                p.y-=loose*(.050f+.010f*Sin(arc));
                p.z+=loose*((z+.004f)*.38f+.005f*Sin(arc));
                break;
            }
            case Part.Silk:{
                // The waist, seat and inside of the garment retain their
                // fitted shape. Only the outer petal tips gain a flare.
                float hem=S(.858f,.578f,y);
                float rim=S(.163f,.304f,x);
                p.x+=s*.021f*hem*rim;
                p.y-=.011f*hem*S(.22f,.31f,x);
                break;
            }
        }
        return p;
    }
    static V ShapeNormal(V p,V n,Part part){
        const float step=.00016f;
        V D(V q)=>(Shape(p+step*q,part)-Shape(p-step*q,part))/(2*step);
        V x=D(V.right),y=D(V.up),z=D(V.forward);
        return (n.x*V.Cross(y,z)+n.y*V.Cross(z,x)+n.z*V.Cross(x,y)).normalized;
    }
    public static void Bake(GameObject root){
        const string path=Folder+"Dress_Portrait.asset";
        var src=AssetDatabase.LoadAssetAtPath<Mesh>(Folder+"Dress_Rain.asset");
        var dress=root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="Dress");
        var slots=dress.sharedMaterials;
        int Slot(string label)=>Array.FindIndex(slots,m=>m&&m.name==label);
        int silk=Slot("Silk"),wing=Slot("Wing"),flower=Slot("Bloom"),stone=Slot("Jewels");
        if(!src||src.subMeshCount!=5||silk!=0||wing<0||flower<0||stone<0||src.blendShapeCount!=0)
            throw new InvalidOperationException("Unexpected Sylph costume or material mapping.");
        var v=new List<V>(src.vertices);var n=new List<V>(src.normals);
        var uv=new List<P>(src.uv);var masks=new List<P>(src.uv2);
        var skin=new List<BoneWeight>(src.boneWeights);
        var gems=new List<int>(src.GetIndices(stone));
        int count=v.Count;
        var part=new Part[count];
        foreach(int i in src.GetIndices(wing))
            part[i]=v[i].y>1.105f||v[i].y>1.10f&&Abs(v[i].x)>.08f?Part.Upper:Part.Lower;
        foreach(int i in gems)if(Abs(v[i].x)>.392f)part[i]=Part.Lower;
        foreach(int i in src.GetIndices(silk)){
            var p=v[i];
            if(Abs(p.x)>.163f&&p.y>.99f)part[i]=Part.Sleeve;
            else if(masks[i].x>.001f)part[i]=Part.Silk;
        }
        for(int i=0;i<count;i++)if(part[i]!=Part.Keep){
            n[i]=ShapeNormal(v[i],n[i],part[i]);
            v[i]=Shape(v[i],part[i]);
        }
        // A bevelled jewel under each sleeve tab and a smaller dew centre
        // for each blossom. The facets share the existing jewel material.
        void Jewel(int anchor,V origin,V axis,V normal,float width,float height,float depth,int sides){
            V f=normal.normalized;
            V up=V.ProjectOnPlane(axis,f).normalized,across=V.Cross(up,f);
            V Rim(float a)=>origin+across*(width*Cos(a))+up*(height*Sin(a));
            void Facet(V a,V b,V c,float tone){
                V norm=V.Cross(b-a,c-a).normalized;
                int first=v.Count;
                void Add(V pos,float light){
                    v.Add(pos);n.Add(norm);skin.Add(skin[anchor]);uv.Add(new P(.64f,.31f));
                    masks.Add(new P(light,-3));
                }
                Add(a,1);Add(b,tone);Add(c,tone);
                gems.Add(first);gems.Add(first+1);gems.Add(first+2);
            }
            for(int j=0;j<sides;j++){
                float a=2*PI*j/sides,b=2*PI*(j+1)/sides;
                float l=.40f+.26f*Sin(a+.73f)+.13f*(j%2);
                Facet(origin+f*depth,Rim(a),Rim(b),l);
                Facet(origin-f*depth*.55f,Rim(b),Rim(a),l*.62f);
            }
        }
        foreach(float side in new[]{-1f,1f}){
            V p=new V(.193f*side,1.143f,.013f);
            int anchor=Enumerable.Range(0,count).Where(i=>part[i]==Part.Sleeve)
                .OrderBy(i=>(v[i]-p).sqrMagnitude).First();
            Jewel(anchor,v[anchor]+V.forward*.0023f,V.right,V.forward,.0065f,.0122f,.0046f,4);
        }
        // Find disconnected four-lobed blossoms from the mesh itself. Raised
        // ridges taper down into the sewn attachment at each blossom centre.
        var ids=src.GetIndices(flower);
        int[] parent=Enumerable.Range(0,count).ToArray();
        int Root(int i){while(parent[i]!=i)i=parent[i];return i;}
        int[] valence=new int[count];
        var edges=new Dictionary<(int,int),int>();
        for(int k=0;k<ids.Length;k++){
            int a=ids[k],b=ids[k-k%3+(k+1)%3];
            parent[Root(a)]=Root(b);valence[a]++;
            var key=(Min(a,b),Max(a,b));edges.TryGetValue(key,out int m);edges[key]=m+1;
        }
        var edge=new bool[count];
        foreach(var e in edges)if(e.Value==1){edge[e.Key.Item1]=true;edge[e.Key.Item2]=true;}
        int flowers=0;
        foreach(var island in ids.Distinct().GroupBy(Root)){
            int anchor=island.OrderByDescending(i=>valence[i]).First();
            V origin=v[anchor],normal=island.Aggregate(V.zero,(sum,i)=>sum+n[i]).normalized;
            float radius=island.Max(i=>V.Distance(origin,v[i]));
            if(radius<.005f)throw new InvalidOperationException("Unexpected flower size.");
            foreach(int i in island){
                V offset=v[i]-origin;
                float t=Clamp01(offset.magnitude/radius);
                float ridge=edge[i]?0:Sin(PI*t);
                float open=1+.068f*t;
                v[i]=origin+offset*open+normal*(radius*(.055f*t+.072f*ridge+.069f*t*t));
                n[i]=(n[i]-.21f*offset/radius).normalized;
                masks[i]=new P(masks[i].x,-1-(edge[i]?1f:.69f*t));
            }
            Jewel(anchor,origin+.0018f*normal,V.up,normal,.0035f,.0042f,.0037f,8);
            flowers++;
        }
        if(flowers!=7||!v.All(p=>float.IsFinite(p.x+p.y+p.z)))
            throw new InvalidOperationException("Invalid portrait costume.");
        var result=UnityEngine.Object.Instantiate(src);
        result.name="Dress_Portrait";
        result.SetVertices(v);result.SetNormals(n);result.SetUVs(0,uv);result.SetUVs(1,masks);
        result.boneWeights=skin.ToArray();
        result.SetTriangles(gems,stone,false);
        result.RecalculateBounds();
        var saved=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(saved){
            EditorUtility.CopySerialized(result,saved);EditorUtility.SetDirty(saved);
            UnityEngine.Object.DestroyImmediate(result);
        }else{
            saved=result;AssetDatabase.CreateAsset(saved,path);
        }
        dress.sharedMesh=saved;
        Bounds bounds=dress.localBounds;
        if(bounds.size.x<1.9f){bounds.Expand(new V(.19f,.18f,.12f));dress.localBounds=bounds;}
        Debug.Log($"SYLPH_COSTUME_PASS verts={saved.vertexCount} blossoms={flowers} newFacets={(gems.Count-(int)src.GetIndexCount(stone))/3} renderers=unchanged");
    }
}
}
