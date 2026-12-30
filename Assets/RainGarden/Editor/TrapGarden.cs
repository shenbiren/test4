using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
internal static partial class Flora {
    static void Trap(GardenWorld w,int i){
        V pos=GardenWorld.TrapPosition(i);float h=pos.y;
        bool fresh=!w.traps[i];
        var plant=w.traps[i]=fresh?Root(w.beds[2],"捕蝇草 "+(i+1),pos):w.traps[i];
        var stem=new Geo(true);
        V root=new V(-.028f,-h,0);
        V stalk(float t)=>Curve(root,new V(.033f,-.084f,.05f),-Y(.005f),t);
        stem.Stem(stalk,t=>.012f-.006f*t,C(0x387548),C(0xa4c543),11,7);
        stem.Grid(6,12,(u,t)=>{
            float x=2*u-1;
            return stalk(t)+V.right*(x*Bulge(t,.64f)*.043f)+V.forward*(.01f*x*x*Sin(PI*t)-.004f);
        },(u,t)=>Mix(0x316d42,0xb7d254,t),Tissue.Veil);
        for(int j=0;j<9;j++){
            V d=Rad(2.4f*j+.43f*i);
            float spread=(.155f-j*.0085f)*(1+.059f*Cos(3.15f*i+j));
            stem.Leaf(root,d*.088f-Y(h*(.33f-.012f*j)),d*spread-Y((.79f-.044f*j)*h),spread*.265f,
                V.Cross(d,V.up),Mix(0x679945,0xbadd5f,j/9f),8,4,.049f);
        }
        var baseLeaf=Fit(plant.Find("莲座"),plant,"莲座",stem);
        baseLeaf.localScale=V.one;
        var pivot=fresh?Root(plant,"中脉"):w.jaws[2*i].parent;
        if(fresh)pivot.localRotation=Quaternion.Euler(-28,7*Sin(i),3*Cos(i));
        for(int j=0;j<2;j++){
            int idx=2*i+j,s=j*2-1;
            var g=new Geo(true);
            // Both halves start on the hinge line. The rim, lower skin and
            // cilia share a continuous ellipse even at the two narrow ends.
            V blade(float u,float t){
                float a=(u-.5f)*PI,r=Cos(a),z=Sin(a);
                float crest=r*(.013f*t*t-.014f*Sin(PI*t))+.0024f*r*t*Sin(3*a+i);
                // The two jaws share the same profile so the outer margins
                // still meet on closure. Only the teeth are staggered.
                r*=1+.034f*Sin(i*.72f+a*3)*t+.012f*Sin(8*a+i)*t*t;
                return new V(s*.126f*r*t,crest,z*.088f);
            }
            var tint=Mix(0xefa1cc,0xfff2d2,.5f+.5f*Sin(i*2.29f));
            g.Grid(26,11,blade,(u,t)=>tint*(.78f+.24f*S(0,.58f,t)),Tissue.Trap,false,false,.75f);
            g.Grid(26,6,(u,t)=>blade(u,t)-Y(.0038f+.003f*Sin(PI*t)*Sin(PI*u)),
                (u,t)=>Mix(0x9abe86,0xfffdb7,S(.05f,.92f,t)),Tissue.Shell);
            V rim(float u)=>blade(u,1)-Y(.0018f);
            g.Stem(rim,t=>.0036f+.0019f*Sin(PI*t),C(0x9ab145),C(0xf5d661),34,6,
                Tissue.Stem,.69f,V.up);
            // Small half-round along the shared midrib covers the stem junction.
            g.Stem(t=>blade(t,0)-Y(.002f)+V.right*(s*.0007f),t=>.0019f+.00144f*Sin(t*PI),
                C(0x8b3734),C(0xb96d39),13,6,Tissue.Stem,.32f,V.up);
            for(int k=0;k<18;k++){
                float u=(k+(j==0?.27f:.73f))/18f,arc=(u-.5f)*PI;
                V p=rim(u);
                V outwards=new V(s*Cos(arc),0,Sin(arc));
                float len=(.026f+.024f*Sin(PI*u))*R(.875f,1.045f);
                V tangent=V.Cross(outwards,V.up);
                V tooth(float t)=>p+outwards*len*((.91f+.084f*Sin(k*2.8f+i))*t-.69f*t*t)
                    +Y(len*t)+tangent*(.0022f*t*t*Sin(k*.71f+2*i));
                V flex(float t)=>(-.17f*outwards+.050f*tangent*Cos(7*arc))*(len*t*t);
                g.Stem(tooth,t=>.00359f*(1-.93f*t)*(1+.19f*Exp(-8*t)),C(0xfff6ac),C(0xffecba),
                    5,4,Tissue.Fringe,.61f,tangent,flex,u);
            }
            V marker=default;
            for(int k=0;k<3;k++){
                float u=.30f+.21f*k,z=2*u-1,r=Sqrt(1-z*z);
                float reach=(.012f+.116f*r)*(.32f+.14f*(k%2));
                float along=.5f+Asin(z)/PI,across=reach/(.126f*r);
                V a=blade(along,across);
                // A raised basal disc catches the light around the trigger.
                // It lies on the cupped surface, not a camera-facing quad.
                g.Grid(8,2,(x,y)=>{
                    float ring=.08f+.92f*y;
                    return blade(along+.024f*ring*Cos(Tau*x),across+.052f*ring*Sin(Tau*x))
                        +Y(.00055f+.0018f*(1-y*y));
                },(x,y)=>Mix(0x650f35,0xf48359,y),Tissue.Stem,true,false,.77f);
                V b=a+Y(.031f)+V.right*(s*.007f);
                if(k==1){if(w.sensors[idx])b=w.sensors[idx].localPosition;marker=b;}
                g.Stem(t=>Curve(a-Y(.001f),a+Y(.021f)-V.right*(s*.003f),b,t),t=>.0024f-.00125f*t,
                    C(0x802743),C(0x431330),5,5,Tissue.Stem,.77f);
                g.Pearl(b,.00374f,C(0xffbd5a),7,1.13f);
            }
            var jaw=w.jaws[idx]=Fit(w.jaws[idx],pivot,j==0?"左夹叶":"右夹叶",g);
            if(fresh)jaw.localRotation=Quaternion.Euler(0,0,s*16);
            if(!w.sensors[idx])w.sensors[idx]=Root(jaw,"感应毛",marker);
        }
        if(fresh)GardenWorld.Plant(plant,i);
    }
    // The photographic pavilion disappears in passthrough. These small,
    // opaque root islands belong to the calibrated anchors, not the pavilion.
    // They meet the table at local y=0 without covering the visitor's aisle.
    static void Undergrowth(GardenWorld w,int i){
        var bed=w.beds[i];var g=new Geo(true);
        void Clump(Transform plant,float rx,float rz,int density,int seed){
            V p=bed.InverseTransformPoint(plant.position);
            bool violet=i==1&&seed>=6,jar=i==0&&seed<2,spire=i==0&&seed>=4;
            float top=violet?.12f:jar?.073f:.040f+.011f*Sin(seed*4.61f);
            if(i==2){
                p=bed.InverseTransformPoint(plant.TransformPoint(new V(-.028f,-GardenWorld.TrapPosition(seed).y,0)));
                top=.034f+.006f*Sin(seed*3.6f);
            }
            float phase=seed*2.41f;
            var centre=new V(p.x,0,p.z);
            var crown=centre+Y(top*.76f);
            if(i!=2){
                // Extend the existing keyed stems down to the local table plane.
                // The stem joins at its pivot even during a gust or a leaf turn.
                float r=violet?.028f:jar?.0092f:spire?.0086f*HallPlan.SundewScale:i==0?.0091f:.0105f;
                V bend=jar?new V(Sign(p.x)*.036f,0,.024f):new V(.007f*Sin(phase),0,.011f);
                V axis(float t){
                    if(!spire)return Curve(crown,(crown+p)*.5f+bend,p+Y(jar?.012f:.003f),t);
                    // Match position AND tangent of the moving spoon stalk.
                    // Its first ring sits 2 mm behind the rotating origin.
                    float h=.512f-.108f*((seed-4)/2);
                    V tangent=new V(-Sign(p.x)*.08f,h*.65f,.06f).normalized;
                    V end=p+V.forward*(.002f*HallPlan.SundewScale)+tangent*.005f;
                    return Curve(crown,end-tangent*.076f,end,t);
                }
                g.Stem(axis,t=>r*(1+.48f*(1-t)*(1-t)),C(0x346543),spire?C(0x508447):C(0x648b41),6,6);
            }
            V Shelf(float a,float t){
                // Moss rounds over the top and tapers onto the table.
                // Keep the full silhouette in the existing calibration bed.
                float rough=.98f+.094f*Sin(3*a+phase)+.061f*Cos(5*a-2*phase)+.021f*Sin(7*a+phase);
                float r=rough*Cos(PI*.5f*t)*(1+.046f*Sin(7*t+phase));
                float y=top*Sin(t*PI*.5f)*(1+.086f*Cos(4*a+phase)*r+.049f*Sin(5*a+phase)*r);
                return new V(p.x+rx*r*Cos(a),y,p.z+rz*r*Sin(a));
            }
            g.Grid(24,4,(u,t)=>Shelf(Tau*u,t),(u,t)=>Mix(0x689b91,0xf4f89d,.52f+.43f*Sin(7*Tau*u+phase))
                *(.48f+.57f*Sin(t*PI*.83f)),Tissue.Moss,true,false,.05f);
            g.Grid(24,1,(u,t)=>V.Lerp(Shelf(Tau*u,0),new V(p.x,0,p.z),t),(u,t)=>C(0x234739),Tissue.Stem,true,false,0);
            for(int j=0;j<density;j++){
                float a=j*2.39996f+phase;V d=Rad(a);V side=V.Cross(V.up,d);
                float f=R(.32f,.73f);
                V at=Shelf(a,f);at.y-=Min(.004f,at.y*.22f);
                float size=R(.063f,.103f)*(i==2?.94f:spire?.55f:violet?.55f:i==1?.82f:1);
                V to=at+Rad(a+R(-.37f,.37f))*(size*R(.72f,1))+Y(size*R(-.29f,.34f));
                to.y=Max(.008f,to.y);
                Color tint=Mix(0x32795b,0xcace58,R());
                g.Leaf(at,at+d*size*.49f+Y(size*.83f),to,.29f*size,side,tint,5,3,.043f);
                // Companion leaflet and a warm dew catch break the bare
                // outline of the moss with the same single bed mesh.
                if(j%3==0&&!violet){
                    V next=Rad(a+.77f);
                    V peak=at+next*(size*.59f)+Y(size*.29f);
                    g.Leaf(at,at+next*size*.39f+Y(size*.93f),peak,.223f*size,
                        V.Cross(V.up,next),Color.Lerp(tint,C(0xc9d366),.35f),4,2,.031f);
                }
                if(j%3==1&&!violet){
                    // Sit on a real moss vertex so even the smallest pearl
                    // cannot hover over a concave span between rings.
                    V dew=Shelf(Round((a+.25f)*24/Tau)*Tau/24,Round(f*4)*.25f)+Y(.001f);
                    g.Pearl(dew,.0035f+.0013f*Cos(3*a),C(0xffeb9d),5,.91f);
                }
            }
            if(i==2)return;
            // Lower foliage belongs to the same crown, with lean, width and
            // origin chosen per species. No scenery is attached to the rig.
            int blades=violet?8:jar?6:spire?4:i==0?8:7;
            for(int j=0;j<blades;j++){
                V d=Rad(phase+j*2.4f);V side=V.Cross(d,V.up);
                if(violet){
                    float length=R(.108f,.127f);
                    g.Grid(5,7,(u,t)=>{
                        float x=2*u-1,w=.052f*Bulge(t,.52f);
                        return Curve(p-Y(.029f),crown+d*length*.86f+Y(.103f),
                            centre+d*length+Y(.035f),t)+side*x*w+Y(w*.28f*x*x);
                    },(u,t)=>Mix(0x4b826e,0x86bc7c,t),Tissue.Butterwort);
                }else{
                    float size=R(.074f,.127f)*(spire?.78f:i==1?.93f:jar?1.24f:1.08f);
                    float rise=R(.12f,.27f)*(spire?.71f:jar?.78f:1);
                    var tip=crown+d*size+Y(rise*R(.21f,.88f));
                    if(j==0&&!spire)tip=crown+d*(size*.64f)+Y(rise);
                    // Curved blades wrap the lower pitcher in a living
                    // cradle. No leaf is attached to the jar's sounding lip.
                    g.Leaf(crown,crown+d*(size*(jar?.64f:.38f))+Y(rise*1.14f),tip,size*(jar?.41f:.228f),
                        side,Mix(0x278059,0x9cbe54,R()),7,4,.055f);
                }
            }
        }
        if(i==0){
            for(int k=0;k<2;k++){
                Clump(w.pitchers[k],.106f,.126f,10,k);Clump(w.leaves[k],.109f,.124f,9,2+k);
            }
            for(int k=0;k<6;k++)Clump(w.spires[k],.062f,.068f,6,4+k);
        }else if(i==1){
            for(int k=0;k<6;k++)Clump(w.pipes[k],.097f,.129f,11,k);
            for(int k=0;k<6;k++)Clump(w.rosettes[k],.098f,.091f,8,k+6);
        }else for(int k=0;k<8;k++)Clump(w.traps[k],.132f,.127f,9,k);
        if(i==2)g.TaperMargin(1.118f,.076f);
        string label="雨林基部 · "+"ABC"[i];
        Fit(bed.Find(label),bed,label,g);
    }
}
}
