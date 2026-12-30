using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Edit-time only. No mesh, pigment, or habitat generation takes place in XR.
public static class BotanicalBake {
    public static void Refresh() => Build(true);
    public static void Geometry() => Build(false);
    public static void Review() {Refresh();QuestArtReview.Run();}
    public static void ReviewGeometry() {Geometry();QuestArtReview.Run();}
    static void Build(bool textures){
        if(!Application.isBatchMode)throw new InvalidOperationException("Run from an isolated batch editor.");
        var scene=EditorSceneManager.OpenScene(Exhibition.Scene);
        var w=UnityEngine.Object.FindAnyObjectByType<GardenWorld>();
        var show=w?w.GetComponent<RainGarden>():null;
        if(!w||!show||!w.pavilion||!show.performerPrefab||!show.headset)
            throw new InvalidOperationException("Missing an original scene binding.");
        BotanicalAtlas.Prepare(textures);
        bank=AssetDatabase.LoadMainAssetAtPath(prefix+"Conservatory.asset");
        if(!bank)throw new InvalidOperationException("Missing Conservatory.asset.");
        Flora.Grow(w,false);
        EditorUtility.SetDirty(w);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("Could not save planting.");
        Debug.Log("BOTANICAL_BAKE saved "+scene.path);
    }
}
internal static partial class Flora {
    const float Tau=PI*2;
    static float S(float a,float b,float x){float v=Clamp01((x-a)/(b-a));return v*v*(3-2*v);}
    static float Bulge(float t,float power)=>Pow(Max(.000002f,Sin(t*PI)),power);
    static Transform Fit(Transform current,Transform parent,string label,Geo g,V position=default) {
        if(!current)return Put(parent,label,0,g,position);
        Replace(current.GetComponent<MeshFilter>(),g);
        return current;
    }
    public static void Create(GardenWorld w){
        BotanicalAtlas.Prepare();
        Grow(w,true);
        w.glow=Halo("Sunshower",1);w.line=Halo("Threads",0);
    }
    internal static void Grow(GardenWorld w,bool initial){
        rng=new System.Random(708);
        for(int i=0;i<2;i++)Jar(w,i);
        for(int i=0;i<6;i++)Sundew(w,i);
        // Resize existing serialized v4 arrays in place, preserving all bindings.
        Array.Resize(ref w.pipes,6);Array.Resize(ref w.mouths,6);
        float[] heights={.37f,.48f,.59f,.61f,.49f,.38f};
        int[] colors={0xe95871,0xff9068,0xffce87,0xffe6a4,0xfc8161,0xdf4e70};
        for(int i=0;i<6;i++){
            var g=new Geo(true);V tilt=V.forward*(.016f*Sin(i));
            Trumpet(g,V.zero,heights[i],.052f,tilt,C(0x65af55),C(colors[i]));
            var t=w.pipes[i]=Fit(w.pipes[i],w.beds[1],"瓶子草 "+(i+1),g);
            if(!w.mouths[i])w.mouths[i]=Root(t,"瓶口");
            w.mouths[i].localPosition=Y(heights[i])+tilt;
        }
        for(int i=0;i<8;i++)Trap(w,i);
        for(int i=0;i<6;i++)Violet(w,i);
        if(initial)HallPlan.Place(w);else HallPlan.PlaceBog(w);
        for(int i=0;i<3;i++)Undergrowth(w,i);
        PlantOcclusion.Bake(w);
    }
    static void Jar(GardenWorld w,int i){
        float sign=i==0?-1:1;var bed=w.beds[0];float h=i==0?.257f:.229f;
        var g=new Geo(true);
        V axis(float t)=>new V(-sign*.027f*t*t,h*t,.009f*Sin(t*Tau));
        float radius(float t)=>.004f+.084f*Bulge(.896f*t,.515f)*(1+.31f*Cos(PI*t)
            +sign*.087f*Sin(Tau*t))+.047f*Pow(t,8);
        V jar(float u,float t,float inset=0){
            float a=u*Tau;
            float k=radius(t)*(1+.024f*Sin(3*a+.9f*t)+.023f*Cos(2*a)) -inset;
            return axis(t)+Rad(a)*k+Y((.026f*Sin(a)+.003f*Cos(3*a))*Pow(t,5));
        }
        Color variety=C(i==0?0xffddb7:0xe9ffdc);
        g.Grid(40,19,(u,t)=>jar(u,t),(u,t)=>variety*(.58f+.47f*S(0,.41f,t)),Tissue.Pitcher,true);
        // The sculpted, rolled peristome returns inside the cup instead of
        // sitting as a detached ring. The lip marker stays on the front edge.
        g.Grid(84,10,(u,t)=>{
            float a=u*Tau,b=t*Tau,roll=.0112f+.0029f*Sin(a)+.0005f*Cos(21*a)
                +.0019f*Pow(.5f+.5f*Sin(a),6);
            return jar(u,1)+(Rad(a)*Cos(b)*1.2f+Y(Sin(b)+.25f*Sin(a)*Cos(b)))*roll;
        },(u,t)=>Color.white*(.91f+.12f*Sin(t*Tau)),Tissue.Lip,true,true,.82f);
        g.Grid(40,8,(u,t)=>jar(u,.58f+.42f*t,.006f),(u,t)=>Color.white*(.39f+.64f*t),Tissue.Throat,true);
        // One opaque meniscus, with a dark contact edge and a ripple that
        // stays in the throat even at maximum resonance. Its last ring
        // overlaps the inner wall but remains below the outer skin.
        const float level=.709f;
        V pool=axis(level);
        g.Grid(40,6,(u,t)=>{
            float a=Tau*u,plane=level-.026f*Sin(a)*Pow(level,5)/h;
            V boundary=jar(u,plane,.003f);
            V p=V.Lerp(pool,boundary,.0001f+.9999f*t);
            p.y=pool.y+.0025f*Pow(t,8)+.00074f*Cos(3*PI*t);
            return p;
        },(u,t)=>Mix(0x296368,0x68cccc,.24f+.39f*Cos(2*Tau*u+1)*t+.34f*t)
            *(1-.56f*S(.79f,1,t)),Tissue.Stem,true,false,.82f,
            (u,t)=>Y(.005f*Cos(2*PI*t)*(1-t)),.36f);
        for(int j=0;j<7;j++){
            float u=.5f+.059f*j+.015f*Sin(4*j+i),a=Tau*u;
            V film=jar(u,1)+Y(.0110f+.0028f*Sin(a));
            g.Pearl(film,.0019f+.0013f*Abs(Sin(2.3f*j)),C(0xffdda2),6,.74f);
        }
        // Two longitudinal, fringed wings with short recurved hairs.
        foreach(int s in new[]{-1,1}){
            V fin(float u,float t){
                float v=.09f+t*.855f,a=.75f+s*(.046f+.011f*Sin(PI*t));
                return jar(a,v)+new V(.009f*s,.003f,-.017f)*u*Bulge(t,.56f)*(.88f+.12f*Cos(t*Tau*13));
            }
            g.Grid(2,28,fin,(u,t)=>Mix(0x778736,0xe2d863,u)*(.69f+.37f*t),Tissue.Veil);
            for(int j=1;j<17;j++){
                float f=j/17f;var p=fin(.93f,f);
                g.Pipe(p,p+new V(.004f*s,.0004f,-.005f),p+new V(.006f*s,.007f,-.009f),.00138f,.00023f,C(0xe6ce68),2,3);
            }
        }
        V neck=jar(.25f,1);
        V cover(float u,float t){
            float x=u*2-1,r=Bulge(t,.52f)*(.055f+.027f*t),b=x*r;
            return Curve(neck-Y(.005f),neck+new V(.034f*sign,.114f,.029f),
                axis(1)+new V(.039f*sign,.139f,.065f),t)+new V(b,-x*x*r*.19f,
                r*(.33f*x*x+.081f*Sin(16*t+3*x)+sign*.13f*t*x)-.013f*Sin(t*PI));
        }
        V lid(float t)=>new V(.003f*sign,.007f,.0215f)*(t*t);
        g.Grid(14,16,cover,(u,t)=>Mix(0xa77153,0xfff4df,S(.04f,.84f,t)),Tissue.Lid,
            bend:(u,t)=>lid(t)*(1+.18f*Abs(2*u-1)),phase:.22f+.54f*i);
        g.Stem(t=>cover(.5f,t)+V.forward*.0015f,t=>Lerp(.007f,.001f,t),C(0xa77032),C(0xe2cc68),16,5,bend:lid,phase:.22f+.54f*i);
        g.Stem(t=>new V(-sign*.124f*Sin(PI*t),.085f*Sin(t*PI)+.029f*t,.12f*t),
            t=>.0053f-.0023f*t,C(0x7b8c38),C(0xc4d753),14,6);
        g.Leaf(new V(0,.029f,.12f),new V(-sign*.044f,.21f,.23f),new V(-sign*.18f,.122f,.093f),
            .052f,new V(.19f*sign,0,1).normalized,C(0x8ab84f),12,6,.041f);
        w.pitchers[i]=Fit(w.pitchers[i],bed,"猪笼草 "+(i+1),g);
        if(!w.lips[i])w.lips[i]=Root(w.pitchers[i],"笼唇");
        w.lips[i].localPosition=jar(.75f,1);

        var leaf=new Geo(true);var end=w.tips[i]?w.tips[i].localPosition:new V(-sign*.31f,.579f,-.23f);
        var apex=GardenWorld.RainCrest(i);
        var side=new V(.20f*sign,0,1).normalized;
        V blade(float u,float t) {
            float x=u*2-1,wide=.134f*Bulge(t,.72f)*(.42f+1.03f*t);
            V d=V.Lerp(apex,end-apex,t).normalized;
            V normal=V.Cross(d,side).normalized*sign;
            // The cross product above is already mirrored by sign. Roll
            // the outside edge inward in both leaves' local frames.
            float fold=.31f*x*x+.045f*Abs(x)+.065f*Sin(21*t+x)*x*x-.17f*x*Sin(PI*t);
            return Curve(default,apex,end,t)+wide*(x*side+fold*normal);
        }
        // Keep the entire rain path fixed, not just the two hit targets.
        // Only the flanks twist, including dew on the visible surface.
        V flank(float u,float t){
            float x=u*2-1;
            return new V(.008f*sign,.018f,.009f)*(x*Sin(PI*t));
        }
        leaf.Grid(12,44,blade,(u,t)=>Mix(0x236547,i==0?0xc7df53:0xabe468,Pow(t,.76f)),Tissue.Veil,
            bend:flank,phase:.18f+.6f*i);
        leaf.Stem(t=>blade(.5f,t),t=>Lerp(.009f,.00155f,t),C(0x508e49),C(0xecf695),34,6);
        for(int k=0;k<9;k++){
            float t=.37f+.066f*k,u=.21f+.54f*Repeat(.618f*k,.99f);
            int drop=leaf.Mark;
            leaf.Pearl(blade(u,t)+Y(.0014f),R(.00265f,.0056f),C(0xc4ffda),6,.77f);
            leaf.BendSince(drop,flank(u,t),.18f+.6f*i);
        }
        w.leaves[i]=Fit(w.leaves[i],bed,"引雨叶 "+(i+1),leaf);
        if(!w.tips[i])w.tips[i]=Root(w.leaves[i],"叶尖",end);
    }
    static void Sundew(GardenWorld w,int i){
        int k=i/2;int s=i%2==0?-1:1;
        var g=new Geo(true);float h=.512f-.108f*k;
        V end=w.beads[i]?w.beads[i].localPosition:new V(-s*.062f,h,0);
        V spine(float t)=>Curve(default,new V(-s*.08f,h*.65f,.06f),end,t);
        g.Stem(t=>spine(t)+V.forward*(.002f+.0049f*S(.28f,.58f,t)),t=>Lerp(.0085f,.003f,t),C(0x508447),C(0xfba345),16,6);
        V spoon(float u,float t){
            float x=2*u-1,wide=(.044f+.0035f*Cos(2.4f*i))*Bulge(t,.50f)*(.62f+.66f*t);
            wide*=1+.073f*Sin(11*t+2*x+i);
            return spine(.354f+.630f*t)+new V(x*wide,.009f*x*x*Sin(PI*t),
                -wide*(.43f*x*x+.055f*Sin(17*t+2*x)+.14f*x*Sin(i+t*4))-.001f+.014f*S(.86f,1,t));
        }
        g.Grid(10,17,spoon,(u,t)=>Mix(0x9da74d,i%2==0?0xffecee:0xfff4cc,S(0,.46f,t)),Tissue.Sundew);
        for(int j=0;j<56;j++){
            int side=j%2==0?-1:1;bool outer=j<32;
            float t=outer?.098f+.872f*(j+R(.04f,.76f))/32:.13f+.785f*Repeat(.618034f*j,1);
            float u=.50f+side*(outer?.458f:R(.046f,.358f));
            V a=spoon(u,t);
            float len=outer?R(.018f,.041f):R(.012f,.027f);
            V d=new V(side*len*(outer?.91f:.43f),len*(.16f+.59f*t+R(-.22f,.38f)),-len*R(.37f,1.08f));
            V b=a+d;
            float radius=(outer?.0048f:.0033f)*R(.74f,1.29f);
            // The gland curls inward under tension. Give each drop its
            // stalk tip's exact travel so it cannot float off on a pluck.
            V flick=new V(-.35f*d.x,len*(.23f+.073f*Sin(j*3)),.23f*len);
            g.Stem(z=>Curve(a,a+new V(d.x*.68f,-d.y*.04f,d.z*.49f),b,z),z=>.00193f-.00111f*z,
                C(0x971330),C(0xff8456),4,3,bend:z=>flick*(z*z),phase:t);
            int drop=g.Mark;
            g.Pearl(b,radius,Mix(0xf54534,0xffcd81,R()),outer?7:5,.99f+.18f*Sin(2.31f*j));
            g.BendSince(drop,flick,t);
        }
        // A spiral of sheath leaves over the junction with the fixed stalk.
        // Attach their roots at different heights to avoid a collar floating
        // on the visitor's side of the bending petiole.
        for(int j=0;j<6;j++){
            V d=Rad(j*2.4f+i);
            float f=.004f+.020f*j,spread=.088f-.0067f*j;
            V foot=spine(f)+V.forward*.002f;
            V tip=foot+d*spread+Y(.006f+.012f*j+.025f*Sin(i+j*2.1f));
            g.Leaf(foot,foot+d*(spread*.47f)+Y(.101f+.008f*j),tip,
                .0215f-.0011f*j,V.Cross(d,V.up),Mix(0x4a8946,0xb4ca51,j/5f),7,4,.032f);
        }
        g.Grid(18,12,(u,t)=>end+V.Scale(Rad(Tau*u)*Sin(t*PI)-Y(Cos(t*PI)),
            new V(.015f,.018f,.015f))*(1+.163f*Cos(PI*t)),(u,t)=>Mix(0xdc5d19,0xffeb85,t),Tissue.Gem,true,false,1);
        w.spires[i]=Fit(w.spires[i],w.beds[0],"茅膏菜 "+(i+1),g);
        if(!w.beads[i])w.beads[i]=Root(w.spires[i],"黏珠",end);
    }
}
}
