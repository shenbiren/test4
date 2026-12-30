using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Rebuild exclusively from the supplied, unmodified VRM bind geometry. Shape
// keys must pass through the same deformation as their rest vertices. Otherwise
// the two eye contours no longer meet in a blink.
public static class SylphPortrait {
    const string Root=SylphFinish.Base;
    static float S(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
    static float Window(float a,float b,float c,float d,float t)=>S(a,b,t)*S(d,c,t);
    static V Curls(V p){
        float x=Abs(p.x), y=p.y, z=p.z;
        float side=Sign(p.x);
        float strand=S(1.258f,1.049f,y);
        float temple=Window(1.16f,1.23f,1.32f,1.37f,y)*S(.043f,.085f,x);
        p.x+=side*(.005f*temple+strand*(.020f+.009f*Sin(48*y)));
        p.y-=strand*.033f;
        p.z+=.008f*temple-.014f*strand;
        return p;
    }
    // Blender model 脸部.002, exported in its bind pose. The neutral shape
    // and all forty named shapes were sculpted in the same coordinate space.
    // Negative-space expression cards retain their original VRM deltas.
    const int Overlay=5665;
    static void FaceMesh(Mesh src,Mesh dst){
        var v=src.vertices;
        var map=new List<Vector4>(v.Length);
        using var reader=new System.IO.BinaryReader(System.IO.File.OpenRead("Assets/RainGarden/Editor/SylphSculpt.bytes"));
        V Vector()=>new V(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
        if(reader.ReadInt32()!=703||reader.ReadInt32()!=src.vertexCount||reader.ReadInt32()!=src.blendShapeCount)
            throw new InvalidOperationException("Blender to Unity topology mismatch");
        for(int i=0;i<v.Length;i++){
            map.Add(new Vector4(v[i].x,v[i].y,v[i].z,0));
            v[i]+=Vector();
        }
        for(int i=0;i<v.Length;i++){
            var a=map[i];a.w=reader.ReadByte();map[i]=a;
        }
        dst.ClearBlendShapes();dst.vertices=v;dst.SetUVs(1,map);
        var delta=new V[v.Length];var dn=new V[v.Length];var dt=new V[v.Length];
        for(int b=0;b<src.blendShapeCount;b++){
            if(src.GetBlendShapeFrameCount(b)!=1)throw new InvalidOperationException("Unexpected VRM shape frame");
            src.GetBlendShapeFrameVertices(b,0,delta,dn,dt);
            Array.Clear(delta,0,Overlay);
            int points=reader.ReadInt32();
            for(int k=0;k<points;k++){
                int i=reader.ReadUInt16();
                if(i>=Overlay)throw new InvalidOperationException("Expression card index");
                delta[i]=Vector();
            }
            dst.AddBlendShapeFrame(src.GetBlendShapeName(b),src.GetBlendShapeFrameWeight(b,0),delta,dn,dt);
        }
        if(reader.BaseStream.Position!=reader.BaseStream.Length)throw new InvalidOperationException("Trailing sculpt data");
        Debug.Log("SYLPH_SCULPT_PASS blend=7093 unity=7096 expressions=40");
    }
    static V Normal(V p,V n){
        // Inverse transpose of the local shape Jacobian. Preserve imported
        // split normals, particularly those along the hand drawn lashes.
        const float h=.00012f;
        V D(V axis)=>(Curls(p+axis*h)-Curls(p-axis*h))/(2*h);
        V x=D(V.right),y=D(V.up),z=D(V.forward);
        return (n.x*V.Cross(y,z)+n.y*V.Cross(z,x)+n.z*V.Cross(x,y)).normalized;
    }
    // Three folded petals at each temple. They share the hair's palette,
    // renderer and bone, so the clips do not require an extra draw call.
    static void Clips(Mesh mesh,int skull){
        var v=new List<V>(mesh.vertices);
        var n=new List<V>(mesh.normals);
        var t=new List<Vector2>(mesh.uv);
        var b=new List<V>();mesh.GetUVs(1,b);
        var w=new List<BoneWeight>(mesh.boneWeights);
        var tri=new List<int>(mesh.triangles);
        var weight=new BoneWeight{boneIndex0=skull,weight0=1};
        void Add(V p,V normal,float width,float length,float kind){
            v.Add(p);n.Add(normal.normalized);t.Add(new Vector2(.5f,.5f));
            b.Add(new V(width,kind,length));w.Add(weight);
        }
        void Face(int a,int d,int e){
            tri.Add(a);tri.Add(d);tri.Add(e);
            tri.Add(a);tri.Add(e);tri.Add(d);
        }
        foreach(float side in new[]{1f,-1f}){
            V centre=new V(.077f*side,1.308f,.0465f);
            V across=new V(.857f*side,0,-.515f),front=new V(.515f*side,0,.857f);
            for(int petal=0;petal<3;petal++){
                float angle=Deg2Rad*(petal==0?13:petal==1?123:-117);
                V dir=across*Cos(angle)+V.up*Sin(angle),edge=V.up*Cos(angle)-across*Sin(angle);
                int start=v.Count;
                for(int j=0;j<=8;j++){
                    float u=j/8f;
                    float wide=.00015f+.00775f*Sin(u*PI)*(.68f+.58f*u);
                    V c=centre+dir*(u*(petal==0?.026f:.023f))+front*(.0042f*Sin(u*PI)+u*.002f);
                    for(int x=-2;x<=2;x++){
                        float r=x*.5f;
                        Add(c+edge*(r*wide)-front*(r*r*wide*.38f),front+edge*(r*.66f)-dir*(.35f*Cos(u*PI)),r,u,-1);
                        if(j==0||x==-2)continue;
                        int i=start+j*5+x+2;
                        Face(i-6,i-5,i);Face(i-6,i,i-1);
                    }
                }
            }
            int point=v.Count;
            Add(centre+front*.007f,front,0,0,-2);
            for(int k=0;k<10;k++){
                float a=k*PI*.2f;
                V radius=across*Cos(a)+V.up*Sin(a);
                Add(centre+front*.003f+radius*.0035f,front+radius,0,1,-2);
                Face(point,point+1+k,point+1+(k+1)%10);
            }
        }
        mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetUVs(0,t);mesh.SetUVs(1,b);
        mesh.boneWeights=w.ToArray();mesh.SetTriangles(tri,0);
    }
    static Mesh Finish(string name,bool hair,int skull=-1){
        var src=AssetDatabase.LoadAssetAtPath<Mesh>(Root+"Meshes/"+name+".asset");
        var mesh=UnityEngine.Object.Instantiate(src);
        mesh.name="Sylph_"+name+"_Portrait";
        if(hair){
            var v=src.vertices;var n=src.normals;
            mesh.SetUVs(1,new List<V>(v));
            for(int i=0;i<v.Length;i++){
                n[i]=Normal(v[i],n[i]);v[i]=Curls(v[i]);
            }
            mesh.vertices=v;mesh.normals=n;
            Clips(mesh,skull);
        }else FaceMesh(src,mesh);
        mesh.RecalculateBounds();
        var path=Root+"Meshes/"+name+"_Portrait.asset";
        var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if(existing){
            // Unity may preserve native vertex buffers when an imported mesh is
            // copied over another object with an identical index count.
            if(hair){
                existing.Clear(false);
                existing.vertices=mesh.vertices;existing.normals=mesh.normals;existing.uv=mesh.uv;
                var map=new List<V>();mesh.GetUVs(1,map);existing.SetUVs(1,map);
                existing.bindposes=mesh.bindposes;existing.boneWeights=mesh.boneWeights;
                existing.triangles=mesh.triangles;
            }else FaceMesh(src,existing);
            existing.RecalculateBounds();EditorUtility.SetDirty(existing);
            UnityEngine.Object.DestroyImmediate(mesh);
            mesh=existing;
        }else AssetDatabase.CreateAsset(mesh,path);
        if(!hair){
            var verify=new List<Vector4>();mesh.GetUVs(1,verify);
            if(verify[0].w!=0||verify[5500].w!=1||verify[5430].w!=2||mesh.vertices[0].z>.071f)
                throw new InvalidOperationException("Incorrect portrait vertex streams");
        }
        if(src.blendShapeCount!=mesh.blendShapeCount||mesh.vertexCount!=src.vertexCount+(hair?292:0)||
           mesh.bindposes.Length!=src.bindposes.Length||mesh.uv2.Length!=mesh.vertexCount||
           mesh.boneWeights.Length!=mesh.vertexCount)
            throw new InvalidOperationException("Lost portrait mesh data: "+name);
        Debug.Log($"PORTRAIT_MESH {name} verts={mesh.vertexCount} shapes={mesh.blendShapeCount} bones={mesh.bindposes.Length}");
        return mesh;
    }
    public static void Bake(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Use the batch editor.");
        string path=Root+"Sylph_Rain.prefab";
        var original=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Sylph_Rig.prefab");
        var src=original.GetComponentsInChildren<Transform>(true);
        var root=PrefabUtility.LoadPrefabContents(path);
        try{
            var rig=root.GetComponentsInChildren<Transform>(true);
            var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Transform Find(string id)=>rig.Single(x=>x.name==id);
            Transform Old(string id)=>src.Single(x=>x.name==id);
            void Length(string id,float ratio)=>Find(id).localPosition=Old(id).localPosition*ratio;
            // Extend through the joint centres. This keeps the wrist, ankle and
            // knee axes orthogonal in every pose, including the high extension.
            float rise=0;
            foreach(var side in new[]{".L",".R"}){
                string ankle=side==".L"?"foot.l":"foot.r";
                Length("lower_leg"+side,1.036f);
                Length(ankle,1.055f);
                Length("lower_arm"+side,1.032f);
                Length("hand"+side,1.045f);
                Find("hand"+side).localScale=V.one*.962f;
                Find(ankle).localScale=V.one*.954f;
                rise=Abs(Old("lower_leg"+side).localPosition.y)*.036f+Abs(Old(ankle).localPosition.y)*.055f;
            }
            Find("hips").localPosition=Old("hips").localPosition+V.up*(rise-.005f);
            Length("neck",1.023f);
            Find("hair").localScale=V.one*1.115f;
            var face=skins.Single(x=>x.name=="Face");
            face.sharedMesh=Finish("Face",false);
            var curls=skins.Single(x=>x.name=="Hair");
            int skull=Array.IndexOf(curls.bones,Find("hair"));
            if(skull<0)throw new InvalidOperationException("Missing hair joint");
            curls.sharedMesh=Finish("Hair",true,skull);
            SylphLocks.Finish(curls,skull);
            SylphCostumeArt.Bake(root);
            if(curls.sharedMesh.vertexCount<10000||curls.sharedMesh.boneWeights.Length!=curls.sharedMesh.vertexCount)
                throw new InvalidOperationException("Incomplete hair sculpt");
            var silk=AssetDatabase.LoadAssetAtPath<Material>(Root+"Materials/Silk.mat");
            silk.SetFloat("_Teal",0);EditorUtility.SetDirty(silk);
            if(face.sharedMesh.blendShapeCount!=40||!root.GetComponentInChildren<Animator>(true).isHuman)
                throw new InvalidOperationException("Unexpected Sylph facial rig");
            PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);
            if(!ok)throw new InvalidOperationException("Portrait not saved");
            Debug.Log($"PORTRAIT_PASS legExtension={rise:F5} shapes=40 restSource=RIG");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        AssetDatabase.SaveAssets();
    }
}
}
