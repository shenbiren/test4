using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
internal static partial class Flora {
    public static void Trumpet(Geo g,V origin,float h,float width,V tilt,Color low,Color high,bool wild=false){
        if(wild){PavilionTrumpet(g,origin,h,width,tilt,low,high,true);return;}
        const int n=36;
        float individuality=Sin(36*h+tilt.z*104);
        V axis(float t)=>origin+Y(h*t)+tilt*(t*t)+V.forward*(width*.35f*Sin(t*PI));
        float rad(float t)=>width*(.17f+.42f*t+.41f*Pow(t,6.2f));
        V skin(float u,float t,float inward=0){
            float a=u*Tau;
            float flare=Pow(t,7);
            float r=rad(t)*(1+(.041f*Cos(5*a)+.017f*Sin(3*a))*flare
                +.063f*individuality*Sin(PI*t)*(.36f+.64f*Sin(3*a+t)))-width*inward;
            return axis(t)+V.Scale(Rad(a),new V(.985f,1,1.09f))*r+Y(width*(.42f*Sin(a)+.076f*Cos(5*a))*flare);
        }
        g.Grid(n,15,(u,t)=>skin(u,t),(u,t)=>{
            var color=Color.Lerp(low,C(0xebef8c),S(.03f,.69f,t));
            color=Color.Lerp(color,high,S(.43f,1,t+.03f*Sin(7*Tau*u)));
            return color*Lerp(.61f,1.07f,S(.07f,.86f,t));
        },Tissue.Trumpet,true);
        g.Grid(n,5,(u,t)=>skin(u,.54f+.46f*t,.057f),
            (u,t)=>Color.Lerp(C(0x4f222c),Color.white,t),Tissue.Throat,true);
        g.Grid(n,1,(u,t)=>axis(.55f)+Rad(u*Tau)*rad(.55f)*(.001f+t),
            (u,t)=>C(0x2e1326),Tissue.Stem,true);
        g.Grid(48,8,(u,t)=>{
            float b=t*Tau,a=u*Tau;
            return skin(u,1)+(Rad(a)*Cos(b)+Y(.77f*Sin(b)+.28f*Sin(a)*Cos(b)))*width*(.091f+.012f*Sin(4*a));
        },(u,t)=>Color.Lerp(high,C(0xffe698),.45f+.24f*Cos(12*Tau*u))*(.81f+.19f*Sin(t*Tau)),
            Tissue.Stem,true,true,.76f);
        // Narrow the top and attenuate ripples at both ends. Every strip
        // has one continuous edge, without a fork splitting the central rib.
        float late=.46f+.35f*individuality;
        V hood(float u,float t) {
            float x=2*u-1,flare=Bulge(t,.55f);
            float w=width*(.16f*(1-t)+1.094f*flare);
            float edge=x*x*flare;
            float ripple=flare*t*(.062f*Sin(11*x+4*t)+.075f*Cos(7*x)+.12f*x*individuality);
            return axis(1)+new V(x*w,width*(.39f+1.37f*Sin(t*2.14f)-.43f*edge+ripple),
                width*(1.005f+.12f*t-1.54f*t*t+.26f*edge));
        }
        V curl(float t)=>new V(.003f*individuality,.011f,.004f)*(t*t);
        g.Grid(18,14,hood,(u,t)=>Color.Lerp(high,C(0xffffe9),.15f+.36f*t),Tissue.Bonnet,
            bend:(u,t)=>curl(t)*(1+.42f*Abs(2*u-1)),phase:late);
        {
            g.Stem(t=>hood(.5f,t)+Y(.0008f),t=>Lerp(.0036f,.0007f,t),C(0xd49034),C(0xffdea2),14,5,
                bend:curl,phase:late);
            for(int j=0;j<3;j++){
                float u=.68f+.068f*j;
                g.Pearl(skin(u,1)+Y(width*.065f),.0021f+.00065f*j,C(0xffedb9),5,.87f);
            }
        }
        // The flattened keel on Sarracenia follows the front of the tube.
        V keel(float u,float t)=>skin(.75f,.025f+.932f*t)
            -V.forward*(width*u*.45f*Bulge(t,.72f))+V.right*(width*.049f*u*Sin(6.2f*t));
        g.Grid(3,15,keel,(u,t)=>Color.Lerp(low,high,t*t)*(.76f+.28f*u),Tissue.Veil);
    }
    static void Violet(GardenWorld w,int i){
        bool initial=!w.petals[i];
        var g=new Geo(true);
        for(int j=0;j<14;j++){
            float a=j*2.39996f+.34f*i;
            V d=Rad(a),right=V.Cross(V.up,d);
            float r=(.142f-.0068f*j)*R(.93f,1.045f),lift=.03f+.0032f*j;
            float twist=Sin(1.71f*j+2.46f*i),late=.5f+.47f*twist;
            V curl(float u,float t)=>Y(.012f*t*t*(.88f+.25f*Abs(u*2-1)))-d*(.006f*t*t);
            V cup(float u,float t){
                float x=u*2-1;
                t=.5f-.5f*Cos(t*PI);
                float width=r*.456f*Bulge(t,.47f)*(.57f+.67f*t);
                float rolled=width*(.31f*x*x+.088f*Pow(x,6)+.057f*Sin(13*t+2*x)*x*x);
                V center=Curve(Y(j*.0031f),d*(r*.48f)+Y(.069f+j*.0021f),d*r+Y(lift),t);
                return center+right*(width*x)+Y(rolled+.14f*width*twist*x);
            }
            g.Grid(7,11,cup,(u,t)=>Color.Lerp(C(0x74977c),Mix(0xeeffbf,0xffeed6,j/14f),S(.05f,.88f,t))*
                (.81f+.21f*j/14f),Tissue.Butterwort,bend:curl,phase:late);
            if(j>=11)continue;
            float at=R(.47f,.89f),acrossLeaf=R(.24f,.77f),size=R(.0024f,.0041f);
            int drop=g.Mark;
            g.Pearl(cup(acrossLeaf,at)+Y(size*.46f),size,C(0xc6ffb5),6,.79f);
            g.BendSince(drop,curl(acrossLeaf,at),late);
        }
        var leaf=w.rosettes[i]=Fit(w.rosettes[i],w.beds[1],"捕虫堇 "+(i+1),g);
        float height=.27f+.28f*Abs((i-2.5f)/2.5f)+.067f*Sin(i*2.02f);
        V top=new V(.030f*Sin(i*4),height,.08f);
        var stem=new Geo(true);
        V stalk(float t){
            V line=Curve(default,new V(.064f*Cos(2.5f*i),height*.65f,.126f),top,t);
            return V.Lerp(Y(line.y),line,S(.086f,.57f,t));
        }
        stem.Stem(stalk,t=>.0052f-.00224f*t,C(0x628238),C(0xbdc86a),13,6);
        var sprout=w.blooms[i]=Fit(w.blooms[i],leaf,"花梗",stem);
        var flower=new Geo(true);
        V front=new V(.17f*Sin(i*2.47f),.30f+.073f*Cos(i*2.1f),-1).normalized;
        V across=V.Cross(front,V.up).normalized;
        V up=V.Cross(across,front).normalized;
        V center=front*.029f;
        flower.Stem(t=>Curve(-front*.036f-up*.018f,-front*.012f,center,t),t=>.003f+.014f*t*t,
            C(0x8b527f),C(0xe0b5dd),6,8);
        // Pinguicula has two smaller upper lobes, three lower ones, a
        // projecting throat and a nectar spur pointing behind the blossom.
        flower.Stem(t=>Curve(-front*.066f-up*.026f,-front*.042f+up*.003f,-front*.009f,t),
            t=>.0017f+.0053f*t,C(0x997098),C(0xcd92c4),7,5);
        float[] arc={-36,36,104,180,256};
        Color tint=Mix(0xe0c4ff,0xffceea,.49f+.49f*Sin(2.33f*i));
        float tilt=6*Sin(3.41f*i);
        for(int j=0;j<5;j++){
            float a=(arc[j]+tilt+2.5f*Sin(4*j+i))*Deg2Rad;
            V d=across*Sin(a)+up*Cos(a),b=across*Cos(a)-up*Sin(a);
            float len=(j==3?.083f:j<2?.065f:.073f)*(1+.042f*Sin(i*2.85f+3*j));
            float width=j==3?.037f:j<2?.030f:.035f;
            float drift=Sin(2.33f*j+i);
            // Stagger the two upper, two side and one lower lobe. The same
            // offsets give fully opened petals their much smaller chime recoil.
            float late=(j<2?.10f:j==3?.87f:.49f)+.076f*drift;
            V fold(float u,float t)=>(front*.030f-d*.011f+b*(.003f*drift))*(t*t);
            flower.Grid(10,12,(u,t)=>{
                float x=u*2-1;
                t=.5f-.5f*Cos(t*PI);
                float w=width*Bulge(t,.48f)*(.57f+.79f*t);
                float ripple=.0028f*Sin(6*x+1.8f*j)*t*Bulge(t,.51f);
                float roll=(.0075f*x*x+.006f+.004f*drift*x)*Sin(t*PI)-.014f*t*t+ripple;
                float notch=.0034f*Exp(-18500*w*w*x*x)*S(.76f,1,t);
                return center+d*(.003f+t*len-notch)+b*(w*x)+front*(roll+(j<2?-.003f:.001f));
            },(u,t)=>Color.Lerp(Color.white,tint,.93f*S(.21f,.77f,t))*
                (.89f+.11f*Sin(PI*t)),Tissue.Violet,false,false,.78f,fold,late);
        }
        flower.Grid(20,5,(u,t)=>{
            float k=u*Tau;return center+(across*Cos(k)+up*Sin(k))*(.014f-.007f*t)
                +front*(.003f+.006f*Sin(PI*t));
        },(u,t)=>Mix(0xfffbda,0xffb637,t),Tissue.Stem,true);
        flower.Orb(center,new V(.008f,.008f,.009f),C(0x974525),10,5);
        for(int j=0;j<6;j++){
            float a=j*Tau/6;
            flower.Pearl(center+.010f*front+(across*Cos(a)+up*Sin(a))*.0068f,.0024f,C(0xffca40),5);
        }
        w.petals[i]=Fit(w.petals[i],sprout,"紫花",flower,top);
        w.petals[i].localPosition=top;
        if(initial){
            sprout.localScale=new V(1,.002f,1);w.petals[i].localScale=V.one*.01f;
        }
    }
}
}
