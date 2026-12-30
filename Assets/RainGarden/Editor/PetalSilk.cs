using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;

namespace Ningbo.Rain.Editor {
internal static class PetalSilk {
    const int N=1024;
    const string Source=SylphFinish.Base+"Meshes/Dress.asset";
    const string Target=SylphFinish.Base+"Meshes/Dress_Rain.asset";
    const string Data=SylphFinish.Base+"Textures/SilkTrim.png";
    static float S(float x,float l,float h)=>SmoothStep(0,1,InverseLerp(l,h,x));
    static float Cross(P a,P b)=>a.x*b.y-a.y*b.x;
    static float Line(float d,float r)=>1-S(Abs(d),.15f*r,r);
    static Color Embroidery(V p,float border) {
        float y=p.y;
        float angle=Atan2(Abs(p.x),p.z-.043f);
        float fraction=Repeat(angle*(10/PI),1)-.5f;
        float x=Abs(fraction);
        float envelope=S(y,.53f,.63f)*S(y,.84f,.72f);
        float vine=x-.16f-.113f*Sin(y*48+1.4f);
        float light=Line(vine,.024f)*envelope;
        float knot=Abs(y-.668f)*5.4f+x;
        float gold=Line(knot-.245f,.031f)*S(y,.55f,.642f);
        float diamond=Line(knot,.154f);
        float stem=Line(x,.017f)*S(y,.54f,.64f)*S(y,.84f,.67f);
        float dash=Line(Abs(y-.604f)*14+x,.093f);
        float glint=Line(Abs(y-.741f)*14+Abs(x-.326f),.093f);
        float dew=Line(Abs(y-.78f)*22+x,.11f);
        float band=.82f*Line(border-1.2f,3.05f)+.41f*Line(border-6.75f,1.4f);
        float pleat=Cos(angle*20+2*Sin(y*13))*.5f+.5f;
        float thread=Max(band,.50f*gold+.34f*light+.64f*diamond+.29f*stem);
        return new Color(Clamp01(thread),Clamp01(glint+dash+dew+.29f*diamond),pleat,S(y,.922f,.656f));
    }
    internal static void Tailor(SkinnedMeshRenderer renderer,Material silk){
        var source=AssetDatabase.LoadAssetAtPath<Mesh>(Source);
        var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(Target);
        if(!mesh){mesh=UnityEngine.Object.Instantiate(source);AssetDatabase.CreateAsset(mesh,Target);}
        else EditorUtility.CopySerialized(source,mesh);
        mesh.name="Dress_Rain";
        var pos=source.vertices;var uv=source.uv;var ids=source.GetIndices(0);
        var eligible=new bool[pos.Length];
        foreach(int idx in ids){
            V p=pos[idx];
            eligible[idx]=p.y<.958f&&(p.x*p.x+(p.z-.04f)*(p.z-.04f)>.0124f||p.y<.752f);
        }
        var weights=pos.Select((p,i)=>new Vector2(eligible[i]?S(p.y,.942f,.826f):0,S(p.y,.99f,.796f))).ToArray();
        mesh.uv2=weights;mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);renderer.sharedMesh=mesh;
        var points=new V[N*N];var distance=new float[N*N];
        for(int k=0;k<ids.Length;k+=3){
            int i=ids[k],j=ids[k+1],l=ids[k+2];
            if(!eligible[i]&&!eligible[j]&&!eligible[l])continue;
            P a=uv[i]*N,b=uv[j]*N,c=uv[l]*N;float area=Cross(b-a,c-a);
            if(Abs(area)<.0001f)continue;
            int x0=Max(0,FloorToInt(Min(a.x,Min(b.x,c.x)))),x1=Min(N-1,CeilToInt(Max(a.x,Max(b.x,c.x))));
            int y0=Max(0,FloorToInt(Min(a.y,Min(b.y,c.y)))),y1=Min(N-1,CeilToInt(Max(a.y,Max(b.y,c.y))));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                P d=new P(x+.5f,y+.5f)-a;
                float f=Cross(d,c-a)/area,g=Cross(b-a,d)/area;
                if(f<-.00001f||g<-.00001f||f+g>1.00001f)continue;
                int q=N*y+x;
                points[q]=pos[i]*(1-f-g)+pos[j]*f+pos[l]*g;
                distance[q]=10000;
            }
        }
        for(int pass=0;pass<2;pass++){
            int s=pass==0?1:-1;
            for(int y=1;y<N-1;y++)for(int x=1;x<N-1;x++){
                int q=pass==0?y*N+x:N*N-1-y*N-x;
                if(distance[q]==0)continue;
                int row=q-N*s;
                distance[q]=Min(distance[q],Min(1+Min(distance[q-s],distance[row]),1.414f+Min(distance[row-1],distance[row+1])));
            }
        }
        var pixels=new Color32[N*N];
        for(int i=0;i<distance.Length;i++){
            if(distance[i]>0)pixels[i]=Embroidery(points[i],distance[i]);
        }
        var result=new Texture2D(N,N,TextureFormat.RGBA32,false,true);
        result.SetPixels32(pixels);result.Apply(false);
        BotanicalAtlas.WriteData(Data,result,TextureImporterFormat.ASTC_5x5,N);
        silk.SetTexture("_Lace",AssetDatabase.LoadAssetAtPath<Texture2D>(Data));
        EditorUtility.SetDirty(silk);
    }
}
}
