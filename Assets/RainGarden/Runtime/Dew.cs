using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
internal sealed class Dew {
    sealed class Batch {
        readonly Mesh mesh;
        const int ReserveQuads=8192,MaxQuads=16383; // Remain inside 16-bit mesh indices.
        readonly List<V> verts=new(ReserveQuads*4);
        readonly List<Color32> color=new(ReserveQuads*4);
        readonly List<Vector2> uv=new(ReserveQuads*4);
        static readonly ushort[] indices=QuadIndices();
        readonly GameObject owner;
        static ushort[] QuadIndices(){
            var data=new ushort[MaxQuads*6];
            for(int i=0,j=0;i<MaxQuads;i++){
                int a=i*4;
                data[j++]=(ushort)a;data[j++]=(ushort)(a+1);data[j++]=(ushort)(a+2);
                data[j++]=(ushort)a;data[j++]=(ushort)(a+2);data[j++]=(ushort)(a+3);
            }
            return data;
        }
        public Batch(Material material,string label){
            var g=owner=new GameObject(label,typeof(MeshFilter),typeof(MeshRenderer));
            var r=g.GetComponent<MeshRenderer>();r.sharedMaterial=material;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            mesh=new Mesh{name=label};mesh.MarkDynamic();g.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
        // UV bands share a single transparent batch for dust, sunlight and water.
        public void Add(V a,V b,V c,V d,Color col,float band=0){
            if(verts.Count>=MaxQuads*4||col.a<.002f)return;
            verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
            Color32 k=col;color.Add(k);color.Add(k);color.Add(k);color.Add(k);
            uv.Add(new Vector2(band,0));uv.Add(new Vector2(band,1));uv.Add(new Vector2(band+1,1));uv.Add(new Vector2(band+1,0));
        }
        public void Flush(){
            mesh.Clear();
            if(verts.Count==0)return;
            mesh.SetVertices(verts);mesh.SetUVs(0,uv);mesh.SetColors(color);
            mesh.SetTriangles(indices,0,verts.Count/4*6,0,true);
            verts.Clear();color.Clear();uv.Clear();
        }
        public void Dispose(){Object.Destroy(owner);Object.Destroy(mesh);}
    }
    public static readonly Color gold=new(1,.69f,.21f),mint=new(.21f,1,.83f),pearl=new(1,.94f,.72f),rose=new(1,.30f,.18f);
    public static Color Fade(Color c,float alpha){c.a=Clamp01(alpha);return c;}
    readonly Batch dots,lines;
    sealed class Surface {
        public Renderer renderer;
        public int level;
    }
    readonly Dictionary<Transform,Surface> surfaces=new(48);
    readonly MaterialPropertyBlock data=new();
    readonly GardenWorld w;
    readonly Vector2[] walkway=new Vector2[48];
    V right,up,eye,forward;
    internal GardenWorld.Room room {get;private set;}
    readonly Mesh arch;
    readonly MeshRenderer bow;
    readonly Material prism;
    readonly MeshRenderer sphere;
    readonly Material radiance;
    readonly Mesh shell;
    static readonly int OrbPhase=Shader.PropertyToID("_OrbPhase");
    internal bool OrbVisible=>sphere.enabled;
    static readonly int Progress=Shader.PropertyToID("_Progress"),Alpha=Shader.PropertyToID("_Alpha"),MistTime=Shader.PropertyToID("_MistTime");
    static readonly int Glow=Shader.PropertyToID("_Glow"),Bud=Shader.PropertyToID("_Bud");
    // One instance per bed, shared by all its parts. Only short resonance
    // flashes require a per-renderer property block.
    readonly Material[] beds=new Material[3];
    static readonly int Presence=Shader.PropertyToID("_Presence");
    readonly Vector4[] states=new Vector4[3];
    public Vector4 State(int index)=>states[index];
    public void SetStage(int index,int stage,float dt){
        Vector4 goal=stage==0?new Vector4(1,0,0,0):stage==2?new Vector4(0,1,0,0):Vector4.zero;
        if(states[index]==goal)return;
        states[index]=dt<=0?goal:Vector4.MoveTowards(states[index],goal,dt*1.2f);
        if(beds[index])beds[index].SetVector(Presence,states[index]);
    }
    public Dew(GardenWorld world){
        w=world;dots=new Batch(w.glow,"雨光  |  水珠 · 花粉");lines=new Batch(w.line,"微光  |  水丝 · 风迹");
        for(int i=0;i<3;i++){
            foreach(var part in w.beds[i].GetComponentsInChildren<MeshRenderer>(true)){
                var shared=part.sharedMaterial;
                if(!shared||!shared.HasProperty(Presence))continue;
                if(!beds[i])beds[i]=new Material(shared){name="雨落之后 · "+(char)('A'+i)};
                part.sharedMaterial=beds[i];
            }
        }
        var shader=Shader.Find("RainGarden/Rainbow")??Resources.Load<Shader>("Rainbow");
        prism=new Material(shader){enableInstancing=true};
        var go=new GameObject("雨霁 · 双虹",typeof(MeshFilter),typeof(MeshRenderer));
        bow=go.GetComponent<MeshRenderer>();bow.enabled=false;
        bow.sharedMaterial=prism;bow.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        bow.receiveShadows=false;
        arch=ArchMesh();go.GetComponent<MeshFilter>().sharedMesh=arch;
        var orb=new GameObject("花园之光",typeof(MeshFilter),typeof(MeshRenderer));
        sphere=orb.GetComponent<MeshRenderer>();sphere.enabled=false;
        sphere.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        sphere.receiveShadows=false;
        radiance=new Material(Resources.Load<Shader>("SpiritOrb")){enableInstancing=true};
        sphere.sharedMaterial=radiance;
        shell=RoundShell();orb.GetComponent<MeshFilter>().sharedMesh=shell;
        // Sample the curved aisle once, then carry it with the calibrated bed frame.
        var plan=new GardenWorld.Room(w);
        for(int i=0;i<walkway.Length;i++){
            float x=Lerp(-3.32f,3.32f,(i+.5f)/walkway.Length);
            float z=Lerp(HallPlan.SouthEdge(x)+.14f,HallPlan.NorthEdge(x,.14f),Repeat(i*.618034f+.31f,1));
            var offset=new V(x,0,z)-plan.center;
            walkway[i]=new Vector2(V.Dot(offset,plan.east),V.Dot(offset,plan.north));
        }
    }
    static Mesh RoundShell(){
        const int n=48,m=28;
        var vertices=new V[(m+1)*n];var triangles=new int[6*n*m];
        int t=0;
        for(int y=0;y<=m;y++)for(int x=0;x<n;x++){
            float a=2*PI*x/n,b=PI*y/m;
            int v=y*n+x,next=y*n+(x+1)%n;
            vertices[v]=new V(Sin(b)*Cos(a),Cos(b),Sin(b)*Sin(a));
            if(y==m)continue;
            triangles[t++]=v;triangles[t++]=next;triangles[t++]=v+n;
            triangles[t++]=next;triangles[t++]=next+n;triangles[t++]=v+n;
        }
        return new Mesh{name="花园光球",vertices=vertices,normals=vertices,triangles=triangles};
    }
    public void Orb(V center,float radius,float brightness,float clear,float clock){
        bool visible=radius>.004f&&brightness>.002f;
        if(sphere.enabled!=visible)sphere.enabled=visible;
        if(!visible)return;
        sphere.transform.position=center;
        sphere.transform.localScale=V.one*radius;
        radiance.SetVector(OrbPhase,new Vector4(brightness,clear,clock,0));
    }
    public void HideOrb(){if(sphere.enabled)sphere.enabled=false;}
    static Mesh ArchMesh(){
        const int n=48,m=8;
        var v=new V[(n+1)*(m+1)];var uv=new Vector2[v.Length];var tri=new int[n*m*6];
        int k=0;
        for(int j=0;j<=m;j++)for(int i=0;i<=n;i++){
            int q=j*(n+1)+i;float x=(float)i/n,y=(float)j/m;
            float a=PI*x,r=y-.5f;
            // Rake the outer rim toward the ridge, below the sloping glass.
            v[q]=new V(-(3.1f+.59f*r)*Cos(a),-1.90f+(1.90f+.56f*r)*Sin(a),
                -.64f*Cos(a)*Cos(a)-1.13f*r);
            uv[q]=new Vector2(x,y);
            if(i==n||j==m)continue;
            tri[k++]=q;tri[k++]=q+n+1;tri[k++]=q+1;
            tri[k++]=q+1;tri[k++]=q+n+1;tri[k++]=q+n+2;
        }
        return new Mesh{name="天窗 · 光谱",vertices=v,uv=uv,triangles=tri};
    }
    public void Rainbow(float progress,float alpha,float time){
        bow.enabled=alpha>.0001f&&progress>0;
        prism.SetFloat(Alpha,Clamp01(alpha));prism.SetFloat(Progress,Clamp01(progress));
        if(!bow.enabled)return;
        prism.SetFloat(MistTime,time);
        var forward=V.Cross(room.east,V.up);
        bow.transform.SetPositionAndRotation(room.apex,Quaternion.LookRotation(forward,V.up));
        bow.transform.localScale=new V(Clamp(room.span/2.69f,.89f,1.14f),1,Sign(V.Dot(forward,room.north)));
    }
    public void Set(Transform part,float amount,float bud=0){
        if(!surfaces.TryGetValue(part,out var s)){
            s=new Surface{renderer=part.GetComponent<Renderer>()};surfaces.Add(part,s);
        }
        // The base plant material is shared. Leave idle parts eligible for
        // the SRP Batcher and stop writing changes smaller than one glow step.
        // Ten bits per control. One block and one cached comparison even
        // while a chime overlaps the opening of the corresponding flower.
        int light=RoundToInt(Clamp01(amount)*512),curl=RoundToInt(Clamp01(bud)*512);
        int next=light|(curl<<10);
        if(s.level==next)return;
        s.level=next;
        if(next==0){s.renderer.SetPropertyBlock(null);return;}
        data.SetFloat(Glow,light/512f);
        data.SetFloat(Bud,curl/512f);
        s.renderer.SetPropertyBlock(data);
    }
    public void Begin(Transform head){
        room=new GardenWorld.Room(w);Shader.SetGlobalFloat("_RGFloor",room.floor);
        eye=head.position;right=head.right;up=head.up;forward=head.forward;
    }
    // Conservative for the union of the two eyes and the next late pose.
    // Never cull a long segment merely because one endpoint is behind us.
    public bool Behind(V p,float margin=.18f)=>V.Dot(forward,p-eye)<-margin;
    public void Dot(V p,float size,Color col){
        if(size<.0004f||col.a<.004f||Behind(p))return;
        var a=right*size;var b=up*size;dots.Add(p-a-b,p-a+b,p+a+b,p+a-b,col);
    }
    // A four-tipped glint with soft shoulders, sharing the existing
    // premultiplied batch. Its world-space centre is common to both eyes.
    public void Glint(V p,float radius,Color col){
        if(radius<.001f||col.a<.007f||Behind(p))return;
        var x=right*radius*.84f;var y=up*radius;
        dots.Add(p-x-y,p-x+y,p+x+y,p+x-y,col,14);
    }
    void Streak(V a,V b,Color c){
        if(c.a<.004f)return;
        var v=eye-a;
        float w=Clamp(.00072f*v.magnitude,.00118f,.0025f);
        V edge=V.Cross(v,b-a).normalized*w;
        lines.Add(a-edge,a+edge,b+edge,b-edge,c,16);
    }
    public void Line(V a,V b,float radius,Color col){
        if(col.a<.004f||radius<.00009f||Behind(a)&&Behind(b))return;
        V offset=eye-a;
        float width=Max(radius,Min(.00142f,offset.magnitude*.00047f));
        if(width>radius)col.a*=Sqrt(radius/width);
        var side=V.Cross(offset,b-a).normalized*width;lines.Add(a-side,a+side,b+side,b-side,col);
    }
    public void Ring(V p,float r,Color c,bool flat=false){
        if(r<.001f||c.a<.004f||Behind(p,r+.18f))return;
        V x=flat?V.right:right,y=flat?V.forward:up;
        // A coverage-filtered small ring needs one quad instead of 42.
        // Retain thin strips for wide waves to avoid large empty fragments.
        if(r<.168f){
            x*=r*1.095f;y*=r*1.095f;
            dots.Add(p-x-y,p-x+y,p+x+y,p+x-y,c,6);
            return;
        }
        V a=p+x*r;
        for(int i=1;i<=42;i++){
            float q=PI*2*i/42;var b=p+r*(x*Cos(q)+y*Sin(q));
            Line(a,b,.0014f,c);a=b;
        }
    }
    public void Veil(V a,V b,V c,V d,Color tint)=>lines.Add(a,b,c,d,tint);
    public void CueLine(V a,V b,float radius,Color color){
        V side=V.Cross(eye-a,b-a);
        if(side.sqrMagnitude<1e-11f)return;
        side=side.normalized*Max(radius,.00123f*(a-eye).magnitude);
        lines.Add(a-side,a+side,b+side,b-side,color,12);
    }
    public void Contact(V p,float radius,float amount){
        if(Behind(p,radius+.16f))return;
        var x=V.right*radius;var z=V.forward*radius;
        dots.Add(p-x-z,p-x+z,p+x+z,p+x-z,new Color(.017f,.061f,.046f,amount),10);
    }
    public void Ripple(V p,float radius,Color color){
        var x=V.right*radius;var z=V.forward*radius;
        dots.Add(p-x-z,p-x+z,p+x+z,p+x-z,color,4);
    }
    public void Ribbon(V a,V b,float ageA,float ageB,float strength){
        float fade=1-ageA;
        V Drift(float t)=>up*(.036f*t*t)+right*(.012f*t*Sin(7*t));
        a+=Drift(ageA);b+=Drift(ageB);
        Color silk=ageA<.5f?Color.Lerp(new Color(.94f,.60f,1),pearl,ageA*2):Color.Lerp(pearl,mint,ageA*2-1);
        V across=V.Cross(eye-a,b-a).normalized;
        float width=(.0022f+.0061f*strength)*fade;
        V l=across*width,m=across*(width+.00033f);
        lines.Add(a-l,a+l,b+m,b-m,Fade(silk,.85f*strength*fade),18);
        V Strand(float t)=>(up*Sin(9*t)+right*Cos(9*t))*(.019f*Sin(PI*t));
        V c=a+Strand(ageA),d=b+Strand(ageB);
        Line(c,d,.00145f*fade,Fade(pearl,.83f*strength*fade));
        Dot(c,.023f*fade,Fade(gold,.39f*strength*fade));
        Dot(a,.049f*fade,Fade(silk,.24f*strength*fade));
    }
    public void Sunlight(float day,float time){
        if(day<.01f)return;
        for(int i=0;i<6;i++){
            V foot=i<3?w.At(2,(i-1)*.81f,-.05f,.18f):
                i==3?room.At(-.49f,.01f,.56f):w.Center(i-4)-V.up*.5f;
            foot+=room.east*(.15f*Sin(time*.31f+i));
            V source=foot+room.east*(1.28f+.23f*Sin(i+time*.23f))+room.north*(i<3?-.71f:1.2f);
            source.y=room.floor+3.94f;
            if(Behind(foot,.55f)&&Behind(source,.55f))continue;
            V width=V.Cross(eye-foot,source-foot).normalized*(i%2==0?.39f:.24f);
            float power=day*(.105f+.036f*Sin(time*.69f+2.1f*i));
            dots.Add(foot-width,source-width*.41f,source+width*.41f,foot+width,new Color(1,.81f,.48f,power),2);
            for(int j=0;j<11;j++){
                float u=Repeat(j*.618f+time*.046f+i*.21f,1);
                var p=V.Lerp(foot,source,u)+width*(.64f*Sin(j*2.4f+time*.8f));
                Dot(p,.014f+.009f*Sin(j),Fade(Color.Lerp(gold,mint,.5f+.5f*Sin(i+j)),day*.54f*Sin(u*PI)*Clear(p)));
            }
        }
    }
    public void Bead(V p,float r){
        Ring(p,r,Fade(pearl,.60f));Dot(p,r*1.5f,Fade(mint,.54f));Dot(p+(up-right)*r*.43f,r*.63f,Color.white);
        Dot(p+right*r*.31f-up*r*.70f,r*.86f,gold);
    }
    public void Burst(V p,float power,Color col,float radius=.112f){
        if(power<.028f||Behind(p,radius+.18f))return;
        float a=1-Clamp01(power);Dot(p,.163f*power,Fade(col,power*.82f));
        Ripple(p,a*radius,Fade(col,power*.38f));
        for(int j=0;j<20;j++){
            float t=2.4f*j;
            V b=p+radius*a*new V(Cos(t),2.0f-a*1.87f+.52f*Sin(t*5.7f),Sin(t));
            if(j%4==0)Glint(b,.037f*Sin(PI*a)+.009f,Fade(Color.Lerp(col,pearl,.42f),power));
            else Dot(b,.009f+.015f*power,Fade(col,power*.84f));
        }
    }
    public void Stream(V a,V b,V c,float moment,Color tint,float radius=.001f,float strength=.55f){
        if(strength<.02f||Behind(a)&&Behind(b)&&Behind(c))return;
        V last=a;
        for(int j=1;j<=27;j++){
            float t=j/27f;V p=V.Lerp(V.Lerp(a,b,t),V.Lerp(b,c,t),t);
            float glow=Sin(t*PI);Line(last,p,radius*(.48f+.61f*glow),Fade(tint,strength*glow));
            float lit=Max(0,Cos(t*12-moment*6));lit*=lit;
            Dot(p,.021f,Fade(tint,strength*glow*lit*lit*lit));
            last=p;
        }
    }
    float Clear(V p){
        float d=V.Distance(eye,p);
        float u=InverseLerp(.32f,.72f,d),near=InverseLerp(.55f,.72f,d);
        return u*u*(3-2*u)*near*near*(3-2*near);
    }
    void Splashes(float time,float rain){
        const int waterCount=32;
        for(int j=0;j<waterCount+walkway.Length;j++){
            float u=Repeat(time*(.79f+.21f*Sin(j*1.37f))+j*.618f,1);
            float wet=Clamp01((rain-Repeat(j*.413f,1))*6);
            if(wet<=0)continue;
            bool pool=j<waterCount;
            V p;
            if(pool){
                float x=2*Repeat(j*.72831f,1)-1,z=Repeat(j*.467f,1);
                p=w.At(2,x*1.12f,w.pavilion.gameObject.activeInHierarchy?-.044f:.005f,
                    .72f*z-.59f+.41f*x*x);
            }else{
                var sample=walkway[j-waterCount];
                p=room.At(sample.x,.015f,sample.y);
            }
            Ripple(p,(.012f+.078f*u)*(pool?w.beds[2].lossyScale.x:1),
                Fade(pool?mint:new Color(.68f,.88f,1),wet*Sin(PI*u)*(pool?.33f:.25f)));
        }
    }
    public float WeatherTime{get;private set;}
    public float Lift{get;private set;}
    public const float RainBrake=.48f;
    public void Weather(float time,float rain,float draft,float climax){
        // Integrate a linear deceleration to zero. Preserve phase through the
        // turnaround, then lift each drop without wrapping back to the floor.
        float brake=Clamp01(climax/RainBrake);
        if(climax>=0)time+=RainBrake*brake*(1-.5f*brake)-climax;
        WeatherTime=time;
        float reverse=Max(0,climax-RainBrake);
        Lift=.54f*reverse*reverse;
        Shader.SetGlobalFloat("_RGWaterTime",time-Lift*.42f);
        bool suspended=climax>=0;
        if(rain>.02f)Splashes(time,rain);
        float zMid=V.Dot(w.beds[2].position-room.center,room.north)*.25f;
        float wind=.18f*Sin(time*.84f)+(suspended?0:draft);
        if(rain>.001f)for(int i=0;i<540;i++){
            float wet=Clamp01(1+(rain-Repeat(i*.41781f+.17f,1))/.13f)*Clamp01(rain*8);
            if(wet<.01f)continue;
            float y=Repeat(i*.7283f-time*(.71f+.14f*Sin(1.46f*i)),1);
            V p=room.At(7*(Repeat(i*.63881f,1)-.5f)+(1-y)*wind,.02f+3.53f*y,
                5.8f*(Repeat(i*.677377f,1)-.5f)+zMid);
            if(suspended){
                float h=Lift*(.82f+.3f*Repeat(i*.381f,1));
                p+=V.up*h;
                wet*=Clear(p)*(1-InverseLerp(3.32f,3.85f,p.y-room.floor));
                if(wet<.005f||Behind(p))continue;
                var ink=Color.Lerp(mint,gold,Clamp01(h));
                float glow=brake*brake*(3-2*brake);
                if(brake<1){
                    var streak=p+V.up*(.069f*(1-brake));
                    Streak(p,streak,Fade(mint,wet*(1-glow)*.55f));
                }
                Dot(p,(.012f+.007f*(i%3))*(.62f+.38f*glow),Fade(ink,wet*(.43f+.39f*glow)));
                Dot(p+(up-right)*.004f,.006f,Fade(pearl,wet));
                if(reverse>0)Streak(p,p-V.up*Min(h,.13f),Fade(ink,wet*.64f));
                if(i%9==0)Glint(p,.043f,Fade(pearl,glow*wet*.75f));
                continue;
            }
            if(Behind(p))continue;
            var tail=p+(V.up-room.east*(wind/3.53f))*Min(.069f,3.53f*(1-y));
            float sheen=Lerp(1,1.25f,InverseLerp(.72f,1.34f,V.Distance(eye,p)));
            Streak(p,tail,Fade(new Color(.67f,.89f,1),wet*Min(Clear(p),Clear(tail))*sheen*(i%6==0?.66f:.40f)));
        }
        time+=reverse;
        for(int i=0;i<180;i++){
            float v=Repeat(i*.3894f+time*.048f,1);
            V p=room.At(6.85f*(Repeat(i*.6823f,1)-.5f)+.11f*Sin(i+time*.42f),
                .32f+v*3.12f,5.72f*(Repeat(i*.7719f,1)-.5f)+zMid);
            if(Behind(p))continue;
            Dot(p,.016f-.006f*rain+(i%7==0?.016f:0),
                Fade(i%4==0?mint:gold,Clear(p)*(.43f-.23f*rain)*Sin(v*PI)*(1+Cos(time*1.24f+i))));
        }
    }
    public void Cradle(Transform plant,float radius){
        // Ground the arrangement on the physical table without shadow maps.
        float r=radius*plant.lossyScale.x;
        Contact(plant.position+V.up*.004f,r*1.29f,.39f);
    }
    public void Flush(){dots.Flush();lines.Flush();}
    public void Dispose(){
        foreach(var mat in beds)if(mat)Object.Destroy(mat);
        dots.Dispose();lines.Dispose();
        if(sphere)Object.Destroy(sphere.gameObject);
        if(shell)Object.Destroy(shell);
        if(radiance)Object.Destroy(radiance);
        if(bow)Object.Destroy(bow.gameObject);
        if(arch)Object.Destroy(arch);
        if(prism)Object.Destroy(prism);
    }
}
}
