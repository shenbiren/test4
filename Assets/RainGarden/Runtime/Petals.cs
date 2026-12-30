using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
// One world-space mesh for folded petals, leaves and drifting seeds.
internal sealed class Petals {
    readonly Mesh mesh;
    readonly GameObject owner;
    readonly Material material;
    readonly List<V> points=new(16384);
    readonly List<Color32> tints=new(16384);
    readonly List<int> triangles=new(24576);
    public Petals(){
        mesh=new Mesh{name="折叶与花瓣"};mesh.MarkDynamic();
        var go=owner=new GameObject("叶浪与花雨",typeof(MeshFilter),typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh=mesh;
        var r=go.GetComponent<MeshRenderer>();
        material=new Material(Resources.Load<Shader>("PetalGlass"));
        r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
    }
    public static Color Ink(int hex,float glow=0)=>new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,(byte)(255*Clamp01(glow)));
    public void Tri(V a,V b,V c,Color color){
        int i=points.Count;if(i>=64995)return;
        points.Add(a);points.Add(b);points.Add(c);Color32 col=color;tints.Add(col);tints.Add(col);tints.Add(col);
        triangles.Add(i);triangles.Add(i+1);triangles.Add(i+2);
    }
    public void Quad(V a,V b,V c,V d,Color color){Tri(a,b,c,color);Tri(a,c,d,color);}
    // Veined, cupped petals with a cleft at the outer lip. Retain the
    // original leaf for narrow stems, insects and tiny distant particles.
    public void Petal(V root,V length,V wing,V arch,Color color){
        if(length.sqrMagnitude<.00014f){ Leaf(root,length,wing,arch,color);return; }
        V ridge=root+length*.57f+arch*.62f;
        V heart=root+length*.91f+arch*.56f;
        V tip=root+length+arch;
        Color shade=Color.Lerp(color,new Color(.43f,.18f,.52f,color.a),.22f);
        Color bright=Color.Lerp(color,new Color(1,.94f,.86f,color.a),.48f);
        for(int s=-1;s<=1;s+=2){
            V left=wing*s;
            V foot=root+length*.36f+left*.68f+arch*.88f;
            V round=root+length*.70f+left+arch*1.16f;
            V lip=tip+left*.51f;
            Tri(root,foot,ridge,shade);Tri(foot,round,ridge,color);
            Tri(round,lip,ridge,s<0?bright:color);Tri(ridge,lip,heart,bright);
        }
    }
    public void Leaf(V root,V length,V wing,V arch,Color color){
        V mid=root+length*.46f+arch,tip=root+length;
        var l=mid-wing+arch*.32f;var r=mid+wing+arch*.34f;
        var a=mid+length*.29f-wing*.63f;var b=mid+length*.29f+wing*.63f;
        Tri(root,l,mid,color*.74f);Tri(root,mid,r,color*.90f);
        Tri(l,a,mid,color);Tri(a,tip,mid,color*.89f);
        Tri(r,mid,b,color*.78f);Tri(b,mid,tip,color);
    }
    public void Flush(){
        mesh.Clear();if(points.Count==0)return;
        mesh.SetVertices(points);mesh.SetColors(tints);mesh.SetTriangles(triangles,0,true);
        points.Clear();tints.Clear();triangles.Clear();
    }
    public void Dispose(){Object.Destroy(owner);Object.Destroy(mesh);Object.Destroy(material);}
}
}
