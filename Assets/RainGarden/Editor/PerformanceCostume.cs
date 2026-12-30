using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Construct one closed panel across the pelvis and two independently skinned
// legs. Remove the hidden body faces; there is no coplanar second skin. The
// source mesh, rig prefab, animation skeleton and blend shapes are preserved.
internal static class PerformanceCostume {
    const int N=32;
    const float Hem=.553f, Waist=.953f;
    internal static void Fit(SkinnedMeshRenderer body,Material cloth){
        const string assets="Assets/AfterRain/Sylph/Meshes/";
        var original=AssetDatabase.LoadAssetAtPath<Mesh>(assets+"Body.asset");
        if(!original||original.blendShapeCount!=0||original.subMeshCount!=1||original.bindposes.Length!=body.bones.Length)
            throw new InvalidOperationException("Costume requires the original Sylph body and skinning.");
        V[] v=original.vertices,n=original.normals;
        var uv=original.uv;var bw=original.boneWeights;
        var visible=new List<int>();
        var id=original.GetTriangles(0);
        for(int k=0;k<id.Length;k+=3){
            var a=v[id[k]];var b=v[id[k+1]];var c=v[id[k+2]];
            if(Min(a.y,Min(b.y,c.y))>Hem+.040f && Max(a.y,Max(b.y,c.y))<Waist-.043f)continue;
            visible.Add(id[k]);visible.Add(id[k+1]);visible.Add(id[k+2]);
        }
        var pts=new List<V>();var map=new List<Vector2>();var skin=new List<BoneWeight>();
        var normals=new List<V>();var fabric=new List<int>();
        var indices=new Dictionary<int,int>();
        for(int i=0;i<visible.Count;i++){
            int src=visible[i];
            if(!indices.TryGetValue(src,out var dst)){
                dst=pts.Count;indices.Add(src,dst);
                pts.Add(v[src]);normals.Add(n[src]);map.Add(uv[src]);skin.Add(bw[src]);
            }
            visible[i]=dst;
        }
        int split=pts.Count;
        int Bone(string name){
            int index=Array.FindIndex(body.bones,b=>b.name==name);
            if(index<0)throw new InvalidOperationException("Missing Sylph bone "+name);return index;
        }
        int hip=Bone("hips"),spine=Bone("spine"),l=Bone("upper_leg.L"),r=Bone("upper_leg.R");
        int positive=0,negative=0;
        for(int i=0;i<v.Length;i++){
            if(v[i].y<.529f||v[i].y>.650f||bw[i].boneIndex0!=l)continue;
            if(v[i].x>0)positive++;else negative++;
        }
        if(positive+negative==0)throw new InvalidOperationException("Upper leg bone indices no longer match the mesh.");
        int left=positive>negative?1:-1;
        BoneWeight Bind(int from,int to,float t){
            t=Clamp01(t);
            return t<.5f?new BoneWeight{boneIndex0=from,boneIndex1=to,weight0=1-t,weight1=t}:
                new BoneWeight{boneIndex0=to,boneIndex1=from,weight0=t,weight1=1-t};
        }
        int Add(V p,BoneWeight weight){
            int i=pts.Count;pts.Add(p);skin.Add(weight);
            map.Add(new Vector2(Abs(p.x),p.y-Hem));return i;
        }
        void Face(int a,int b,int c,int sign){
            fabric.Add(a);fabric.Add(sign>0?b:c);fabric.Add(sign>0?c:b);
        }
        void Sew(int[] down,int[] up,int count,int sign){
            for(int j=0;j<count;j++){
                int k=(j+1)%N;
                Face(down[j],up[j],down[k],sign);Face(down[k],up[j],up[k],sign);
            }
        }
        // The two inner arcs share the exact same welded row. The outer
        // half-circles continue up to the waist as a continuous front and back.
        var bridge=new Dictionary<int,int>();
        for(int s=-1;s<=1;s+=2){
            int leg=s==left?l:r;
            int[] last=null;
            // y, leg centre X, centre Z, transverse and sagittal radii.
            var rings=new (float y,float x,float z,float w,float d)[]{
                (Hem+.007f,.064f,.012f,.037f,.041f),
                (Hem,.064f,.012f,.048f,.052f),
                (Hem+.004f,.064f,.012f,.051f,.055f),
                (Hem+.012f,.064f,.012f,.051f,.056f),
                (Hem+.029f,.065f,.014f,.052f,.057f),
                (.613f,.066f,.015f,.059f,.061f),
                (.666f,.067f,.016f,.062f,.064f),
                (.703f,.068f,.016f,.064f,.066f),
                (.730f,.068f,.014f,.066f,.068f)
            };
            foreach(var line in rings){
                var row=new int[N];
                for(int j=0;j<N;j++){
                    float a=2*PI*j/N-PI*.5f;
                    var p=new V(s*(line.x+line.w*Cos(a)),line.y,line.z+line.d*Sin(a));
                    float blend=SmoothStep(0,.49f,InverseLerp(.67f,.762f,line.y));
                    row[j]=Add(p,Bind(leg,hip,blend));
                }
                if(last!=null)Sew(last,row,N,s);last=row;
            }
            int[] join=new int[N];
            for(int j=0;j<N;j++){
                float a=2*PI*j/N-PI*.5f;
                bool centre=j==0||j>=N/2;
                if(centre&&bridge.TryGetValue(j,out var id0)){join[j]=id0;continue;}
                float outer=centre?0:Cos(a);
                var p=new V(s*.137f*outer,.784f-.042f*Max(0,-Cos(a)),.009f+.081f*Sin(a));
                join[j]=Add(p,Bind(leg,hip,.994f-.39f*outer));
                if(centre)bridge[j]=join[j];
            }
            Sew(last,join,N,s);last=join;
            var belt=new (float y,float w,float z,float d)[]{
                (.803f,.135f,.007f,.082f),(.835f,.130f,.010f,.081f),
                (.864f,.121f,.018f,.078f),(.898f,.104f,.030f,.071f),
                (.931f,.091f,.039f,.067f),(.949f,.083f,.044f,.065f),(Waist,.075f,.045f,.054f)
            };
            for(int k=0;k<belt.Length;k++){
                var row=new int[N];var ring=belt[k];
                for(int j=0;j<=N/2;j++){
                    float a=2*PI*j/N-PI*.5f;
                    bool centre=j==0||j==N/2;int key=N*(k+1)+j;
                    if(centre&&bridge.TryGetValue(key,out var id1)){row[j]=id1;continue;}
                    V p=new V(centre?0:s*ring.w*Cos(a),ring.y,ring.z+ring.d*Sin(a));
                    row[j]=Add(p,Bind(hip,spine,InverseLerp(.892f,.958f,p.y)*.91f));
                    if(centre)bridge[key]=row[j];
                }
                Sew(last,row,N/2,s);last=row;
            }
        }
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(assets+"Body_Rain.asset");
        if(!mesh){mesh=new Mesh{name="Body_Rain"};AssetDatabase.CreateAsset(mesh,assets+"Body_Rain.asset");}
        mesh.Clear(false);mesh.SetVertices(pts);mesh.SetUVs(0,map);
        mesh.SetUVs(1,pts); // immutable, bind-space cloth coordinates
        mesh.bindposes=original.bindposes;mesh.boneWeights=skin.ToArray();
        mesh.subMeshCount=2;mesh.SetTriangles(visible,0);mesh.SetTriangles(fabric,1);
        mesh.RecalculateNormals();var smooth=mesh.normals;
        normals.CopyTo(smooth,0);mesh.normals=smooth;mesh.RecalculateBounds();
        mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
        body.sharedMesh=mesh;body.sharedMaterials=new[]{body.sharedMaterials[0],cloth};
        Debug.Log($"COSTUME_OK retained={visible.Count/3} removed={(id.Length-visible.Count)/3} shorts={fabric.Count/3} vertices={pts.Count-split} hem={Hem} waist={Waist}");
    }
}
}
