using UnityEngine;
using UnityEditor;
using System;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain.Editor {
internal static class Art {
    public static System.Random rng;
    public static float R(float a=0,float b=1)=>Lerp(a,b,(float)rng.NextDouble());
    public static Color C(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    public static Color Mix(int a,int b,float f)=>Color.Lerp(C(a),C(b),f);
    public static V Rad(float a)=>new V(Cos(a),0,Sin(a));
    public static V Y(float h)=>V.up*h;
    public static V Curve(V a,V b,V c,float f)=>V.Lerp(V.Lerp(a,b,f),V.Lerp(b,c,f),f);
    public static Transform Root(Transform parent,string name,V pos=default){
        var o=new GameObject(name).transform;o.SetParent(parent,false);o.localPosition=pos;return o;
    }
    public static string prefix="Assets/RainGarden/Art/";
    public static Material[] mats=new Material[10];
    public static UnityEngine.Object bank;
    static int serial;
    public static T Save<T>(T item) where T:UnityEngine.Object{AssetDatabase.AddObjectToAsset(item,bank);return item;}
    public static Material Halo(string name,int mode){
        var m=new Material(Shader.Find("RainGarden/Glimmer")){name=name};m.SetFloat("_Mode",mode);return Save(m);
    }
    public static void Prepare(){
        serial=0;rng=new System.Random(708);
        var name=prefix+"Conservatory.asset";
        var old=AssetDatabase.LoadMainAssetAtPath(name);
        if(old)AssetDatabase.RenameAsset(name,"Conservatory_"+Guid.NewGuid().ToString("N").Substring(0,8));
        bank=new Material(Shader.Find("RainGarden/Conservatory")){name="Conservatory"};
        AssetDatabase.CreateAsset(bank,name);
        string[] labels={"Structure","Foliage","Veined trumpets","Slate","Water","Island","Luminous","Dew","Skylight","Bog"};
        for(int i=0;i<mats.Length;i++){
            var m=new Material((Material)bank){name=labels[i]};m.SetFloat("_Kind",i==9?5:i);
            if(i==5||i==9)m.mainTexture=AssetDatabase.LoadAssetAtPath<Texture2D>(prefix+labels[i]+".jpg");
            mats[i]=Save(m);
        }
    }
    static readonly Dictionary<string,Mesh> terraces=new();
    public static void UseTerraces(){
        serial=0;terraces.Clear();
        foreach(var asset in AssetDatabase.LoadAllAssetsAtPath(prefix+"Terraces.asset"))
            if(asset is Mesh mesh)terraces[mesh.name]=mesh;
    }
    // Refresh only the plant subassets. Existing scene and mesh IDs are kept,
    // including the exhibit anchors, sound bank, rig and all interactive markers.
    public static void Replace(MeshFilter target,Geo g){
        var mesh=target.sharedMesh;
        if(!mesh||!AssetDatabase.GetAssetPath(mesh).StartsWith(prefix,StringComparison.Ordinal))
            throw new InvalidOperationException("Expected a garden mesh on "+target.name);
        g.Write(mesh);
        EditorUtility.SetDirty(mesh);
        var renderer=target.GetComponent<MeshRenderer>();
        renderer.sharedMaterial=BotanicalAtlas.Material;
        EditorUtility.SetDirty(renderer);
    }
    public static Transform Put(Transform root,string name,int type,Geo g,V p=default) {
        string id=name+" "+(++serial);
        var t=Root(root,name,p);var f=t.gameObject.AddComponent<MeshFilter>();var r=t.gameObject.AddComponent<MeshRenderer>();
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        var mesh=g.Mesh(id);
        if(bank.name=="Terraces"){
            if(!terraces.TryGetValue(mesh.name,out var previous))f.sharedMesh=Save(mesh);
            else{
                EditorUtility.CopySerialized(mesh,previous);
                EditorUtility.SetDirty(previous);UnityEngine.Object.DestroyImmediate(mesh);f.sharedMesh=previous;
            }
        }else f.sharedMesh=Save(mesh);
        r.sharedMaterial=g.botanical?BotanicalAtlas.Material:mats[type];return t;
    }
}
internal sealed class Geo {
    readonly List<V> v=new();readonly List<int> tr=new();readonly List<Color32> cl=new();readonly List<Vector2> tex=new();
    readonly List<(int,int)> seams=new();
    // A leaf can move without a Transform or a per-frame mesh upload.
    // Store one offset in metres per vertex and a normalised phase across
    // the organ. Stationary parts have zero offset, including every target.
    readonly List<Vector4> flex=new();
    public int Mark=>v.Count;
    static Vector4 Weight(V delta,float phase)=>new Vector4(delta.x,delta.y,delta.z,Clamp01(phase));
    public void BendSince(int mark,V delta,float phase) {
        for(int i=mark;i<v.Count;i++)flex[i]=Weight(delta,phase);
    }
    // Curve the last centimetres of peripheral ground cover back toward
    // each moss island. Only the static bed mesh calls this, never a target.
    public void TaperMargin(float start,float width) {
        for(int i=0;i<v.Count;i++){
            V p=v[i];float beyond=Abs(p.x)-start;
            if(beyond<=0)continue;
            float scale=width/(width+beyond);
            p.x=Sign(p.x)*(start+beyond*scale);v[i]=p;
            var d=flex[i];d.x*=scale*scale;flex[i]=d;
        }
    }
    public readonly bool botanical;
    public Geo(bool plant=false){botanical=plant;}
    public Mesh Mesh(string name){
        var m=new Mesh{name=name};Write(m);return m;
    }
    public void Write(Mesh m){
        m.Clear(false);
        m.indexFormat=v.Count>65000?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
        m.SetVertices(v);m.SetTriangles(tr,0);m.SetColors(cl);m.SetUVs(0,tex);m.RecalculateNormals();
        if(seams.Count!=0){
            var normals=m.normals;
            foreach(var (a,b) in seams)normals[a]=normals[b]=(normals[a]+normals[b]).normalized;
            m.normals=normals;
        }
        m.RecalculateBounds();
        if(botanical){
            if(flex.Count!=v.Count)throw new InvalidOperationException("Missing plant motion weights.");
            m.SetUVs(1,flex);
            // Bound the wind and attack displacement for stereo culling.
            // The unfolding blossom folds inward and forward, along -Z.
            var bounds=m.bounds;
            for(int k=0;k<flex.Count;k++){
                V delta=flex[k];
                if(!float.IsFinite(delta.sqrMagnitude)||delta.sqrMagnitude>.035f*.035f)
                    throw new InvalidOperationException("Invalid plant deflection in "+m.name);
                bounds.Encapsulate(v[k]+delta);
                bounds.Encapsulate(v[k]-delta);
            }
            m.bounds=bounds;
        }
        m.UploadMeshData(false);
    }
    public void Grid(int n,int m,Func<float,float,V> f,Func<float,float,Color> c,Tissue tile=Tissue.Stem,
        bool wrap=false,bool loop=false,float response=.55f,Func<float,float,V> bend=null,float phase=.5f){
        int first=v.Count;
        for(int j=0;j<=m;j++)for(int i=0;i<=n;i++){
            float a=(float)i/n,b=(float)j/m;int k=v.Count;
            var point=f(a,b);var paint=c(a,b);
            if(botanical){
                paint.a=response;
                flex.Add(bend==null?Vector4.zero:Weight(bend(a,b),phase));
            }
            v.Add(point);cl.Add(paint);
            tex.Add(botanical?BotanicalAtlas.UV(tile,a,b):new Vector2(a,b));
            if(wrap&&i==n)seams.Add((k,k-n));
            if(loop&&j==m)seams.Add((k,first+i));
            if(i==0||j==0)continue;
            tr.Add(k-n-2);tr.Add(k-1);tr.Add(k);tr.Add(k-n-2);tr.Add(k);tr.Add(k-n-1);
        }
    }
    public void Orb(V p,V size,Color col,int slices=9,int stacks=6){
        Grid(slices,stacks,(u,t)=>p+V.Scale(Rad(u*PI*2)*Sin(PI*t)-Y(Cos(PI*t)),size),(u,t)=>col*(.71f+.32f*t),
             Tissue.Stem,botanical);
    }
    public void Ball(V p,float r,int col,int slices=8)=>Orb(p,V.one*r,C(col),slices,Max(slices/2,4));
    // Rounded double cone. Sharing poles and rings avoids duplicate, zero-area
    // triangles on hundreds of 3-5 mm gland tips.
    public void Pearl(V p,float r,Color shade,int count=5,float stretch=1.08f) {
        int first=v.Count;
        void Add(V offset,float h){
            v.Add(p+V.Scale(offset,new V(r,r*stretch,r)));
            var tint=shade*Lerp(.67f,1.14f,h);tint.a=1;cl.Add(tint);
            tex.Add(BotanicalAtlas.UV(Tissue.Gem,.5f,h));
            if(botanical)flex.Add(Vector4.zero);
        }
        void Face(int x,int y,int z){tr.Add(first+x);tr.Add(first+y);tr.Add(first+z);}
        Add(-V.up,0);
        for(int k=0;k<2;k++)for(int i=0;i<count;i++)
            Add(Rad((i+.5f*k)*PI*2/count)*.924f+Y(k*.81f-.405f),.29f+.42f*k);
        Add(V.up,1);
        for(int i=0;i<count;i++){
            int a=1+i,b=1+(i+1)%count;
            Face(0,a,b);Face(a,a+count,b);Face(b,a+count,b+count);Face(b+count,a+count,count*2+1);
        }
    }
    public void Stem(Func<float,V> axis,Func<float,float> radius,Color from,Color to,int steps,int sides,
        Tissue tile=Tissue.Stem,float response=.35f,V side=default,Func<float,V> bend=null,float phase=.5f) {
        V forward=(axis(1)-axis(0)).normalized;
        if(side.sqrMagnitude<.001f)side=V.Cross(forward,Abs(forward.y)>.92f?V.forward:V.up).normalized;
        Grid(sides,steps,(u,t)=>{
            V d=(axis(Min(1,t+.001f))-axis(Max(0,t-.001f))).normalized;
            V orth=V.Cross(d,side).normalized;
            return axis(t)+(V.Cross(orth,d)*Cos(2*PI*u)+orth*Sin(2*PI*u))*radius(t);
        },(u,t)=>Color.Lerp(from,to,t),tile,true,false,response,bend==null?null:(u,t)=>bend(t),phase);
    }
    public void Pipe(V a,V b,V c,float from,float to,Color col,int n=6,int m=7){
        if(botanical){Stem(t=>Curve(a,b,c,t),t=>Lerp(from,to,t),col*.73f,col,n,m);return;}
        var dir=(c-a).normalized;var side=V.Cross(dir,Abs(dir.y)>.92f?V.forward:V.up).normalized;
        Grid(m,n,(u,t)=>{
            V d=V.Lerp(b-a,c-b,t).normalized;V orth=V.Cross(d,side).normalized;
            return Curve(a,b,c,t)+(V.Cross(orth,d)*Cos(2*PI*u)+orth*Sin(2*PI*u))*Lerp(from,to,t);
        },(u,t)=>col*(.73f+.27f*t));
    }
    public void Bar(V a,V b,float r,int color,int m=7)=>Pipe(a,(a+b)*.5f,b,r,r,C(color),1,m);
    public void Leaf(V a,V b,V c,float w,V right,Color tint,int m=9,int n=5,float scallop=0){
        if(botanical){Blade(a,b,c,w,right,tint,m,n,scallop);return;}
        Grid(n,m,(u,t)=>{
            float x=u*2-1,k=Pow(Max(.00003f,Sin(PI*t)),.76f)*w*(.54f+.8f*t);
            V d=V.Lerp(b-a,c-b,t).normalized;var norm=V.Cross(d,right).normalized;if(norm.y<0)norm=-norm;
            return Curve(a,b,c,t)+k*(right*x+norm*(x*x*.29f+scallop*Sin(34*t)*Abs(x)));
        },(u,t)=>tint*(.59f+.46f*t+.05f*Cos(u*PI*4)));
    }
    void Blade(V a,V b,V c,float w,V right,Color tint,int m,int n,float scallop){
        // Keep a continuous cross-section through the bend, including the
        // trailing portion of an arch. Vertex gradients give permanent root AO.
        V baseNormal=V.Cross(c-a,right).normalized;
        float sign=baseNormal.y<0?-1:1;
        // Round the old triangular tips and let the two margins twist
        // independently. A shared midrib pins every leaf at its root.
        float drift=Sin(17*c.x+32*c.y-21*c.z);
        V flutter=(Y(.76f)+right*(.72f*drift)+V.forward*.54f)*Min(.013f,(c-a).magnitude*.086f);
        Grid(n,m,(u,t)=>{
            float x=u*2-1,k=Pow(Max(.00004f,Sin(PI*t)),.54f)*w*(.61f+.68f*t);
            k*=1+.106f*drift*x*Sin(PI*t);
            V d=V.Lerp(b-a,c-b,t).normalized;var norm=sign*V.Cross(d,right).normalized;
            float bend=.25f*x*x+.087f*Abs(x)+scallop*Sin(18*t+1.7f*x)*Abs(x)+.18f*drift*x*t;
            return Curve(a,b,c,t)+k*(right*x+norm*bend);
        },(u,t)=>Color.Lerp(tint*new Color(.54f,.66f,.74f),tint*new Color(1.20f,1.15f+.053f*drift,1.22f-.12f*drift),Pow(t,.68f)),
            Tissue.Veil,false,false,.21f,(u,t)=>flutter*(t*t*(.81f+.34f*u)),.5f+.5f*drift);
    }
    public void Ring(V p,float r,float thick,int color,int n=40,float d=1){
        Grid(n,7,(u,t)=>p+V.Scale(Rad(u*2*PI),new V(1,0,d))*(r+thick*Cos(2*PI*t))+Y(thick*Sin(2*PI*t)),(u,t)=>C(color));
    }
    public void Box(V p,V size,int col) {
        var r=size*.5f;
        for(int i=0;i<3;i++)for(int sign=-1;sign<=1;sign+=2){
            int axis=i,q=(i+1)%3,l=(i+2)%3;
            Grid(1,1,(x,y)=>{var b=p;b[axis]+=sign*r[axis];b[q]+=(2*x-1)*r[q];b[l]+=(2*y-1)*r[l];return b;},(x,y)=>C(col));
        }
    }
}
internal static partial class Flora {
    static void PavilionTrumpet(Geo g,V origin,float h,float width,V tilt,Color low,Color high,bool wild=false){
        V axis(float t)=>origin+Y(h*t)+tilt*(t*t);
        float rad(float t)=>width*(.22f+.41f*t+.37f*Pow(t,6));
        V skin(float u,float t,float r=0){
            float a=u*2*PI;return axis(t)+Rad(a)*(rad(t)+r)+Y(width*(.38f*Sin(a)+.045f*Cos(6*a))*Pow(t,7));
        }
        g.Grid(wild?9:42,wild?6:26,(u,t)=>skin(u,t),(u,t)=>Color.Lerp(low,high,t*t)*(.84f+.14f*Sin(PI*u)));
        g.Grid(wild?9:42,5,(u,t)=>skin(u,.56f+.44f*t,-.04f*width),(u,t)=>Mix(0x241222,0x85263c,t));
        g.Orb(axis(.58f),new V(width*.48f,.004f,width*.48f),C(0x2c1717));
        g.Grid(wild?9:48,6,(u,t)=>skin(u,1)+(Rad(u*2*PI)*Cos(t*2*PI)+Y(Sin(t*2*PI)))*width*.09f,
            (u,t)=>Color.Lerp(high,C(0xffdd76),.62f));
        g.Grid(wild?6:20,wild?4:14,(u,t)=>{
            float x=2*u-1,w=width*(.19f+1.06f*Pow(Max(.001f,Sin(t*PI)),.59f));
            return axis(1)+new V(x*w,width*(.30f+1.04f*Sin(t*2.21f)-.32f*x*x+.064f*Sin(x*12)),width*(.91f-.35f*t-1.1f*t*t+.34f*x*x));
        },(u,t)=>Color.Lerp(high,C(0xffcf88),t*.36f));
        g.Grid(1,9,(u,t)=>skin(.75f,t*.92f)-V.forward*(width*u*.3f*Sin(t*PI)),(u,t)=>low);
    }
}
}
