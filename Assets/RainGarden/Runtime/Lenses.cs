using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
internal sealed class Lenses {
    readonly Transform[] pool=new Transform[10];
    readonly Material lens;
    readonly Mesh glass;
    readonly GameObject holder;
    int live,previous;
    public Lenses(){
        lens=new Material(Resources.Load<Shader>("RainLens")){enableInstancing=true};
        holder=new GameObject("露珠");
        const int N=20,M=12;
        var v=new V[(M+1)*N];var normals=new V[v.Length];var f=new int[N*M*6];
        int j=0;
        for(int m=0;m<=M;m++){
            float a=PI*m/M,u=Sin(a),y=Cos(a);
            for(int i=0;i<N;i++){
                float x=2*PI*i/N;
                int k=m*N+i;
                normals[k]=new V(u*Cos(x),y,u*Sin(x));
                v[k]=normals[k];v[k].x*=1-.14f*y;v[k].z*=1-.14f*y;
                if(m==M)continue;
                int next=m*N+(i+1)%N;
                f[j++]=k;f[j++]=next;f[j++]=k+N;f[j++]=next;f[j++]=next+N;f[j++]=k+N;
            }
        }
        glass=new Mesh{name="水膜"};glass.vertices=v;glass.normals=normals;glass.triangles=f;
        for(int i=0;i<pool.Length;i++){
            var drop=new GameObject("水滴",typeof(MeshFilter),typeof(MeshRenderer));
            var r=drop.GetComponent<MeshRenderer>();r.sharedMaterial=lens;
            r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            drop.GetComponent<MeshFilter>().sharedMesh=glass;
            drop.transform.SetParent(holder.transform,false);drop.SetActive(false);pool[i]=drop.transform;
        }
    }
    public void Place(V p,float r,float stretch)=>Place(p,r,stretch,V.up);
    public void Place(V p,float r,float stretch,V axis){
        if(live>=pool.Length||r<.0004f)return;
        var b=pool[live++];if(!b.gameObject.activeSelf)b.gameObject.SetActive(true);
        stretch=Clamp(stretch,.68f,1.65f);
        float width=r/Sqrt(stretch);
        b.SetPositionAndRotation(p,axis.sqrMagnitude<1e-8f?Quaternion.identity:Quaternion.FromToRotation(V.up,axis));
        b.localScale=new V(width,r*stretch,width);
    }
    public void Flush(){
        for(int i=live;i<previous;i++)pool[i].gameObject.SetActive(false);
        previous=live;live=0;
    }
    public void Dispose(){Object.Destroy(holder);Object.Destroy(glass);Object.Destroy(lens);}
}
}
