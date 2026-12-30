using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Coordinates in this file are millimetres in the original VRM bind pose.
// All of the new locks share the existing renderer and its spring chains.
internal static class SylphLocks {
    static float S(float a,float b,float v)=>SmoothStep(0,1,InverseLerp(a,b,v));
    static V Sculpt(V point,Vector2 uv){
        V p=point*1000;
        float x=Abs(p.x),y=p.y,z=p.z,s=Sign(p.x);
        if(uv.x>.218f&&uv.x<.362f&&uv.y>.164f&&uv.y<.53f&&z<12){
            // The ear loops sweep out, then flatten underneath the flowers.
            // The two sides differ slightly and the outer curve tilts upwards.
            float u=x-101, v=y-1297, baseFade=S(66,86,x);
            p.x+=s*baseFade*(u*.105f-v*.094f+2.2f);
            p.y+=baseFade*(-.115f*v+.223f*u+.0023f*u*u+1.7f*s);
            p.z+=baseFade*(.0027f*u*v-.092f*v);
        }else if(uv.x>.363f&&uv.x<.523f&&uv.y<.562f&&z<0){
            // Split the back cascade into an inside and an outside ribbon.
            // Keep the scalp and ear attachments intact.
            float u=S(1290,970,y), a=S(1304,1239,y);
            bool outer=uv.x>.412f&&uv.x<.49f;
            float wave=Sin(11.1f*u+.44f*s+(outer?.81f:0));
            float drift=(outer?8:1)*u+wave*(outer?16:12);
            p.x+=s*a*drift;
            p.y-=a*(outer?7:15)+s*6*u;
            p.z+=a*(7*Cos(10*u+.53f*s)+(outer?-9:3));
        }else if(uv.x>.763f&&z>16&&y<1292){
            // Let the two front curls fall down the cheek before turning
            // back towards the collar. Leave clearance at the jaw and neck.
            float u=S(1292,1052,y),a=S(1292,1236,y);
            p.x+=s*a*(6+10*Sin(12.6f*u+.24f*s)-13*u);
            p.z+=a*(4+6*Sin(8.1f*u+.2f*s));
            p.y-=u*(16+5*s);
        }else if(y>1399&&uv.x>.552f&&uv.x<.729f&&uv.y<.437f){
            float pull=S(1400,1445,y);
            p.x+=pull*(.19f*p.x+1.5f);
            p.y-=pull*8;
        }else if(y>1308&&y<1397&&z>36&&x<63){
            float f=S(1397,1322,y)*S(63,39,x);
            float bang=S(34,22,x);
            p.x-=f*(bang*3.7f+.9f);
            p.y+=f*(bang*(.21f*(1326-y)-2.3f)+.052f*point.x*1000);
            p.z+=f*1.35f;
        }
        return p*.001f;
    }
    static V Cubic(V[] knots,float u){
        float q=u*(knots.Length-1);
        int k=Min(knots.Length-2,FloorToInt(q));float t=q-k;
        V a=knots[Max(0,k-1)],b=knots[k],c=knots[k+1],d=knots[Min(knots.Length-1,k+2)];
        return b+.5f*t*(c-a+t*(2*a-5*b+4*c-d+t*(3*(b-c)+d-a)));
    }
    public static void Finish(SkinnedMeshRenderer hair,int skull){
        Mesh mesh=hair.sharedMesh;
        var bind=new List<V>();mesh.GetUVs(1,bind);
        var v=new List<V>(mesh.vertices);var normal=new List<V>(mesh.normals);
        var uv=new List<Vector2>(mesh.uv);var weights=new List<BoneWeight>(mesh.boneWeights);
        var indices=new List<int>(mesh.triangles);
        var bones=hair.bones;
        int initial=v.Count;
        if(bind.Count!=initial||mesh.subMeshCount!=1||skull<0)
            throw new InvalidOperationException("Unexpected Sylph hair layout");
        if(bind.Exists(a=>a.y<=-2.5f))throw new InvalidOperationException("Rebuild from original hair first");
        // Preserve hard seams on the clips and the imported shading on the
        // fringe. Transform the normals by the actual deformation gradient.
        for(int i=0;i<initial;i++){
            if(bind[i].y<0)continue;
            V p=v[i],n=normal[i];Vector2 st=uv[i];
            const float h=.00006f;
            V D(V axis)=>(Sculpt(p+axis*h,st)-Sculpt(p-axis*h,st))/(2*h);
            V x=D(V.right),y=D(V.up),z=D(V.forward);
            V moved=n.x*V.Cross(y,z)+n.y*V.Cross(z,x)+n.z*V.Cross(x,y);
            if(moved.sqrMagnitude>.0001f)normal[i]=moved.normalized;
            v[i]=Sculpt(p,st);
        }
        // The inside and outside of each loop meet at a split UV seam.
        // Soften their 90-degree normal discontinuity without welding UVs
        // or changing the original bone influences and hard lash normals.
        var seams=new Dictionary<Vector3Int,V>();
        Vector3Int Seam(int i)=>Vector3Int.RoundToInt(v[i]*100000);
        for(int i=0;i<initial;i++){
            if(uv[i].x<=.218f||uv[i].x>=.362f||uv[i].y<=.164f||uv[i].y>=.53f||v[i].z>.012f)continue;
            var key=Seam(i);seams.TryGetValue(key,out V sum);seams[key]=sum+normal[i];
        }
        for(int i=0;i<initial;i++){
            if(seams.TryGetValue(Seam(i),out V mean)&&mean.sqrMagnitude>.02f)
                normal[i]=V.Slerp(normal[i],mean.normalized,.78f).normalized;
        }
        foreach(int side in new[]{-1,1}){
            string prefix=side<0?"bianzi.L":"bianzi.R";
            int Bone(int k){
                string name=k==0?prefix:prefix+"."+k.ToString("000");
                int index=Array.FindIndex(bones,b=>b&&b.name==name);
                if(index<0)throw new InvalidOperationException("Missing lock joint "+name);
                return index;
            }
            int[] back={skull,Bone(6),Bone(7),Bone(8),Bone(9),Bone(10),Bone(11),Bone(12)};
            float[] backY={1346,1304,1259,1215,1166,1109,1047,983};
            int[] front={skull,Bone(0),Bone(1),Bone(2),Bone(3),Bone(4),Bone(5)};
            float[] frontY={1272,1242,1208,1177,1138,1096,1063};
            BoneWeight Blend(float y,int chain){
                if(chain==0)return new BoneWeight{boneIndex0=skull,weight0=1};
                float[] h=chain==1?frontY:backY;int[] joints=chain==1?front:back;
                int k=0;
                while(k<h.Length-2&&y<h[k+1])k++;
                float a=InverseLerp(h[k],h[k+1],y);
                return a<=.5f
                    ?new BoneWeight{boneIndex0=joints[k],boneIndex1=joints[k+1],weight0=1-a,weight1=a}
                    :new BoneWeight{boneIndex0=joints[k+1],boneIndex1=joints[k],weight0=a,weight1=1-a};
            }
            void Lock(int chain,int rows,float width,float phase,params V[] p){
                // Continuous elliptic cross-sections instead of facing planes.
                // The frame twists slowly about the local tangent.
                for(int k=0;k<p.Length;k++)p[k].x*=side;
                const int n=8;
                V axis=V.forward;
                int start=v.Count;
                for(int j=0;j<=rows;j++){
                    float t=j/(float)rows;
                    V c=Cubic(p,t);
                    V tangent=(Cubic(p,Min(1,t+.002f))-Cubic(p,Max(0,t-.002f))).normalized;
                    axis=V.ProjectOnPlane(axis,tangent).normalized;
                    if(axis.sqrMagnitude<.5f)axis=V.Cross(V.up,tangent).normalized;
                    V forward=Quaternion.AngleAxis(26*Sin(t*6+phase),tangent)*axis;
                    V across=V.Cross(forward,tangent).normalized;
                    float r=width*(.57f+.43f*S(0,.25f,t))*(1-.53f*t)*S(1,.61f,t)+.043f;
                    var weight=Blend(c.y,chain);
                    for(int k=0;k<n;k++){
                        float a=k*2*PI/n, x=Cos(a), z=Sin(a);
                        v.Add((c+r*(across*x+forward*(.55f*z)))*.001f);
                        normal.Add((across*(x*.55f)+forward*z).normalized);
                        uv.Add(new Vector2(.48f,.77f));bind.Add(new V(x,-3,t));weights.Add(weight);
                        if(j==0)continue;
                        int i=start+j*n+k,o=start+j*n+(k+1)%n;
                        indices.Add(i-n);indices.Add(o-n);indices.Add(o);
                        indices.Add(i-n);indices.Add(o);indices.Add(i);
                    }
                }
            }
            // Loose strands break the parallel silhouette of the two braids.
            Lock(2,39,4.6f,.32f*side,new(94,1301,-34),new(112,1252,-45),new(124,1217,-45),
                new(119,1172,-69),new(143,1134,-78),new(165+side*4,1101,-72),
                new(162,1064,-78),new(146+side*5,1038,-90),new(162,1011,-102));
            Lock(2,35,2.3f,1.4f*side,new(94,1290,-30),new(89,1248,-41),new(106,1204,-41),
                new(102,1162,-51),new(134,1119,-63),new(151,1089,-73),
                new(136,1045,-85),new(151+side*11,998,-98));
            Lock(1,32,2.25f,.5f*side,new(77,1285,34),new(77,1259,41),new(86,1220,49),
                new(74,1183,58),new(64,1157,74),new(77,1128,81),
                new(60,1091,84),new(66+side*4,1060,102));
            Lock(0,17,2.5f,.9f*side,new(17,1394,43),new(32,1375,59),new(41,1352,68),
                new(53,1330,64),new(63,1319+side*2,55));
        }
        mesh.SetVertices(v);mesh.SetNormals(normal);mesh.SetUVs(0,uv);mesh.SetUVs(1,bind);
        mesh.boneWeights=weights.ToArray();mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        Debug.Log($"SYLPH_LOCKS_PASS vertices={v.Count} added={v.Count-initial} triangles={indices.Count/3}");
    }
}
}
