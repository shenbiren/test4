using UnityEngine;
using System.Collections.Generic;
using P=Ningbo.Rain.HallPlan;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
internal static class Pavilion {
    const int metal=0x21494b, trim=0xc3a367;
    static List<V> Contour(bool south){
        var list=new List<V>();
        void Node(float x,float z)=>list.Add(new V(x,0,z));
        if(south){
            for(int i=0;i<=168;i++)list.Add(P.South(i/168f));
            Node(P.Width,P.Bottom);Node(-P.Width,P.Bottom);list.Reverse();
        }else{
            float end=Asin((P.Join-P.X)/P.Radius);
            for(int i=0;i<=108;i++)list.Add(P.Arc(Lerp(-PI*.5f,end,i/108f),P.Radius));
            Node(P.Arm,P.Lip);Node(P.Arm,P.ArmBack);Node(P.X+P.Radius,P.ArmBack);
            Node(P.X+P.Radius,P.Back);Node(P.X-P.Radius,P.Back);
        }
        return list;
    }
    static void Bed(GardenWorld w,bool south){
        var p=Root(w.pavilion,south?"⑦   水弦与风花 · 南侧连续种植台":"⑥   半圆水景与东侧小矩形台");
        var wall=new Geo();var surface=new Geo();
        var points=Contour(south);int n=points.Count;
        V Normal(V d)=>new V(-d.z,0,d.x).normalized;
        var inset=new V[n];
        for(int j=0;j<n;j++){
            var a=Normal(points[j]-points[(j+n-1)%n]);var b=Normal(points[(j+1)%n]-points[j]);
            inset[j]=(a+b)/Max(.4f,1+V.Dot(a,b));
        }
        V Edge(float u,float offset,float y){
            int i=RoundToInt(u*n)%n;
            return points[i]+inset[i]*offset+Y(y);
        }
        void Shell(float a,float b,float low,float high,int c,int d){
            wall.Grid(n,1,(u,t)=>Edge(u,Lerp(a,b,t),Lerp(low,high,t)),(u,t)=>Mix(c,d,t));
        }
        Shell(.049f,.049f,0,.076f,0x14292d,0x223d45);
        Shell(.049f,.015f,.076f,.112f,0x244048,0x779795);
        Shell(.015f,.015f,.112f,.568f,0x203942,0x466978);
        Shell(.015f,.012f,.568f,.58f,trim,0xffe5a4);
        Shell(.012f,0,.58f,.665f,0x254557,0x416c79);
        Shell(0,.014f,.665f,.695f,0x6f8585,0xa1b6b6);
        Shell(.014f,.091f,.695f,.695f,0xa1b6b6,0x6b9697);
        Shell(.091f,.103f,.695f,.611f,0x447171,0x153331);
        // A and B share a single continuous peat surface. Flatten the shallow
        // rolls at the actual root heights and taper only at the stone rim.
        var roots=new List<V>();
        float MossHeight(float x,float z,float front,out float clearance){
            float height=.821f+.013f*Sin(4*x+2*z)+.009f*Cos(8*z-3*x)
                +.011f*(PerlinNoise(20+x*8,30+z*8)-.5f);
            float sum=0,weight=0,closest=1;
            foreach(var root in roots){
                float dx=x-root.x,dz=z-root.z;
                float dist2=dx*dx+dz*dz;
                closest=Min(closest,dist2);
                if(dist2>.16f)continue;
                float influence=Pow(1-dist2/.16f,3)/(.0004f+dist2);
                sum+=root.y*influence;weight+=influence;
            }
            clearance=Sqrt(closest);
            if(weight>0)height=Lerp(sum/weight+.0015f,height,SmoothStep(0,1,InverseLerp(.045f,.35f,clearance)));
            float edge=Min(front-z,Min(z-P.Bottom,P.Width-Abs(x)));
            return Lerp(.653f,height,SmoothStep(0,1,InverseLerp(.072f,.19f,edge)));
        }
        if(south){
            foreach(var group in new[]{w.pitchers,w.leaves,w.spires,w.pipes,w.rosettes})
                foreach(var plant in group)roots.Add(plant.position);
            surface.Grid(420,112,(u,t)=>{
                var rim=P.South(u);
                float z=Lerp(rim.z-.048f,P.Bottom+.06f,t);
                return new V(rim.x,MossHeight(rim.x,z,rim.z,out _),z);
            },(u,v)=>Mix(0x113c30,0x527934,.68f*PerlinNoise(51*u,13*v)+.32f*PerlinNoise(245*u,57*v)));
        }else{
            surface.Grid(n,1,(u,t)=>V.Lerp(new V(1.05f,.651f,1.82f),Edge(u,.05f,.651f),t),(u,t)=>C(0x173a36));
        }
        Put(p,"青灰石台沿 · 铜嵌条",0,wall);Put(p,south?"连续泥炭床":"浅水",south?0:4,surface);
        var soil=new Geo();var green=new Geo();var wild=new Geo();
        bool Inside(V a,float pad){
            if(south)return Abs(a.x)<P.Width-pad&&a.z>P.Bottom+pad&&a.z<P.SouthEdge(a.x)-pad;
            float dx=Abs(a.x-P.X);
            bool d=dx<P.Radius-pad&&a.z<P.Back-pad&&a.z>P.Z-Sqrt(Max(0,Pow(P.Radius-pad,2)-dx*dx));
            return d||(a.x>P.Join-.17f&&a.x<P.Arm-pad&&a.z>P.Lip+pad&&a.z<P.ArmBack-pad);
        }
        // Ground and accents stay below the moving leaves on all three stages.
        for(int j=0;j<(south?2500:1820);j++){
            float x=south?R(-3.42f,3.42f):R(-1.60f,3.02f);
            float z=south?R(-2.72f,1.25f):R(.27f,2.73f);
            var a=new V(x,0,z);if(!Inside(a,.15f))continue;
            int k=south?(x>.27f?0:1):2;
            var local=w.beds[k].InverseTransformPoint(a+Y(.70f));
            float d=south?Pow(local.x/.90f,2)+Pow(local.z/.53f,2):Pow(local.x/1.37f,2)+Pow((local.z-.102f)/.66f,2);
            bool island=d<1,clear=south?Abs(local.x)<.89f&&Abs(local.z)<.56f:island;
            bool extra=!south&&(z>2.17f||x>1.97f||Abs(x-P.X)<.55f&&z>1.03f);
            if(!south&&!island&&!extra){
                if(j%3==0)soil.Orb(a+Y(.656f),new V(.041f,.003f,.031f),Mix(0x627547,0x9fa739,R()),8,4);
                continue;
            }
            if(south){
                a.y=MossHeight(x,z,P.SouthEdge(x),out float gap)-.006f;
                if(gap<.102f)continue;
            }else{
                a.y=island?.707f:.674f;
                float r=R(.038f,.099f);
                soil.Orb(a,new V(r,r*.39f,r*.84f),Mix(0x375a2c,0x799e3c,R()),9,5);
            }
            if(south&&!clear&&j%3==0){
                float h=R(.096f,.38f)*(Abs(local.x)<.80f&&local.z<-.18f?.30f:1);
                Flora.Trumpet(wild,a,h,h*.087f,new V(R(-.055f,.055f),0,R(-.04f,.047f)),C(0x5b6f2d),
                    Mix(0x752647,j%5==0?0xebe085:0xc9698f,R()),true);
            }
            if(!south&&x>2.09f&&j%9==0){
                var h=R(.08f,.17f);var tip=a+Y(h);
                green.Pipe(a,tip-Y(.05f),tip,.005f,.003f,C(0x719f33));
                for(int petal=0;petal<6;petal++){
                    var off=Rad(petal*PI/3)*.04f;
                    green.Orb(tip+off,new V(.034f,.017f,.035f),Mix(0xe88095,0xffdbad,R()));
                }
                green.Ball(tip+Y(.014f),.022f,0xffcf45);
            }
            if(j%3==0)continue;
            for(int t=0;t<6;t++){
                var dir=Rad(2.4f*t+j);float h=R(.063f,.151f)*(clear?.30f:!south&&z>2.25f?1.46f:.87f);
                var tint=south&&j%4==0?Mix(0x9f435e,0xef96b3,R()):Mix(south?0x55712b:0x496332,south?0xb7bf53:0x91bb59,R());
                green.Leaf(a,a+dir*h*.58f+Y(h*1.27f),a+dir*h*.77f+Y(h*R(.15f,1.1f)),h*R(.17f,.36f),V.Cross(V.up,dir),tint,4,2);
            }
        }
        foreach(int i in south?new[]{0,1}:new[]{2}){
            var bed=w.beds[i];
            if(south){
                for(int m=0;m<78;m++){
                    float x=R(-.95f,.95f),z=R(-.39f,.58f);
                    V a=bed.TransformPoint(new V(x,.028f,z));
                    if(!Inside(a,.19f))continue;
                    a.y=MossHeight(a.x,a.z,P.SouthEdge(a.x),out float gap)-.007f;
                    if(gap<.149f)continue;
                    V d=Rad(m*2.4f),side=V.Cross(d,V.up);
                    float h=Min((gap-.072f)*.56f,z>.28f?R(.14f,.21f):R(.057f,.087f));
                    var b=a+d*.044f+Y(1.36f*h);var tip=a+d*(1.45f*h)+Y(.59f*h);
                    soil.Pipe(a,b,tip,.0031f,.0009f,C(0x698a43),7,4);
                    for(int leaflet=1;leaflet<=9;leaflet++){
                        float u=leaflet*.098f;
                        var mid=Curve(a,b,tip,u);
                        for(int sign=-1;sign<=1;sign+=2){
                            var end=mid+side*(h*sign*(.36f-.25f*u))+d*(.23f*h);
                            green.Leaf(mid,(end+mid)*.5f+Y(.018f),end,h*.057f,d,
                                Mix(0x15543b,0x84a94d,u),4,2);
                        }
                    }
                }
                for(int m=0;m<258;m++){
                    float x=R(-.92f,.92f),z=R(-.54f,.55f);
                    var a=bed.TransformPoint(new V(x,.023f,z));
                    if(!Inside(a,.165f))continue;
                    a.y=MossHeight(a.x,a.z,P.SouthEdge(a.x),out float gap)-.009f;
                    if(gap<.081f)continue;
                    float size=Min(R(.05f,.104f),(gap-.035f)*.64f);
                    int shade=m%3==0?0x548840:0x326a43;
                    for(int j=0;j<7;j++){
                        V dir=Rad(2.4f*j+m);
                        float h=size*(1-.075f*j);
                        green.Leaf(a,a+dir*h*.34f+Y(h*.95f),a+dir*h+Y(h*R(.16f,.68f)),h*.31f,V.Cross(V.up,dir),Mix(0x144f37,shade,R()),5,3);
                    }
                }
            }
            else foreach(var trap in w.traps){
                var a=trap.position;a.y=.665f;
                soil.Orb(a,new V(.211f,.064f,.21f),C(0x536136),24,8);
                for(int m=0;m<10;m++){
                    V d=Rad(2.4f*m);
                    green.Leaf(a+d*.08f,a+d*.16f+Y(.116f),a+d*.2f+Y(.04f),.036f,V.Cross(V.up,d),Mix(0x4d7c32,0x9bbc3e,R()),6,4);
                }
            }
        }
        Put(p,"水苔与浮叶",0,soil);Put(p,"伴生植物",1,green);if(south)Put(p,"湿地瓶子草群",2,wild);
        foreach(int k in south?new[]{0,1}:new[]{2}){
            var bed=w.beds[k];var center=bed.position-Y(.241f)-bed.forward*(south?(k==0?.648f:.666f):.801f);
            var plaque=Root(p,"铭牌",center);plaque.rotation=bed.rotation;
            var face=new Geo();
            for(int i=-1;i<=1;i+=2)face.Box(V.right*i*.173f+V.forward*.048f,new V(.029f,.089f,.100f),metal);
            face.Box(V.zero,new V(.57f,.161f,.018f),trim);face.Box(-V.forward*.01f,new V(.559f,.147f,.015f),0x183538);
            Put(plaque,"铜边铭牌",0,face);
            for(int i=0;i<2;i++){
                var o=new GameObject("植物名牌",typeof(TextMesh));o.transform.SetParent(plaque,false);
                o.transform.localPosition=Y(i==0?.026f:-.029f)-V.forward*.022f;
                var label=o.GetComponent<TextMesh>();label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                label.GetComponent<MeshRenderer>().sharedMaterial=label.font.material;
                label.fontSize=48;label.characterSize=i==0?.0092f:.0059f;label.anchor=TextAnchor.MiddleCenter;
                label.color=i==0?C(0xffe6b0):C(0xbbd9c9);
                label.text=i==0?(k==1?"S A R R A C E N I A":k==2?"D I O N A E A":"N E P E N T H E S"):(k==1?"&   PINGUICULA":k==2?"VENUS  FLYTRAP":"&   DROSERA");
            }
        }
    }
    public static void Create(GardenWorld w){
        var room=w.pavilion=Root(w.transform,"温室实景模拟  ·  Desktop only");
        HallPlan.Place(w);Bed(w,false);Bed(w,true);
        var high=w.canopy=Root(room,"顶部植被与灯架");
        var shell=new Geo();var glass=new Geo();var floor=new Geo();var lamps=new Geo();
        floor.Box(-Y(.022f),new V(7.25f,.042f,6.2f),0x85938d);
        for(int s=-1;s<=1;s+=2){
            int dir=s;
            float z=s*3.02f;
            var photo=new Geo();
            photo.Grid(40,8,(u,v)=>new V((u-.5f)*7.24f*dir,v*3.18f-.1f,z-dir*.24f*(2*u-1)*(2*u-1)),(u,v)=>Color.white);
            Put(room,s>0?"实景 · 猪笼草湿墙":"实景 · 瓶子草森林",s>0?5:9,photo);
            float doorLow=s>0?-.035f:1.28f,doorHigh=s>0?1.21f:2.75f;
            void Enclose(float start,float end){
                float mid=(start+end)/2;
                glass.Box(new V(s*3.57f,1.57f,mid),new V(.025f,3.14f,end-start),0xbcdddc);
                shell.Box(new V(s*3.47f,.226f,mid),new V(.18f,.46f,end-start),0x274549);
                shell.Box(new V(s*3.49f,1.53f,s>0?end:start),new V(.06f,3.06f,.051f),metal);
            }
            Enclose(-3.06f,doorLow);Enclose(doorHigh,3.06f);
            foreach(float edge in new[]{doorLow,doorHigh})
                shell.Box(new V(s*3.49f,1.53f,edge),new V(.06f,3.06f,.051f),metal);
            floor.Box(new V(4.345f*s,-.022f,(doorHigh+doorLow)*.5f),new V(1.47f,.042f,doorHigh-doorLow),0x85938d);
            // A short return beyond each opening keeps the side passages legible at eye level.
            var beyond=new Geo();var fringe=new Geo();float midDoor=(doorHigh+doorLow)*.5f;
            beyond.Grid(12,3,(u,v)=>new V((4.97f-.76f*Pow(u*2-1,2))*dir,v*3.41f-.06f,midDoor+(u-.5f)*dir*5.49f),(u,v)=>Color.white);
            Put(high,s>0?"入口借景":"出口借景",s>0?9:5,beyond);
            foreach(float edge in new[]{doorLow,doorHigh}){
                shell.Box(new V(s*4.18f,.17f,edge),new V(1.37f,.35f,.071f),metal);
                for(int j=0;j<12;j++){
                    V pt=new V(dir*(3.72f+j*.098f),.31f,edge);
                    for(int k=0;k<8;k++){
                        float a=.29f+.52f*Abs(Sin(k+2.1f*j));
                        V leaf=Rad(k*2.4f+j);
                        fringe.Leaf(pt,pt+Y(a*1.23f)+leaf*.12f,pt+Y(.68f*a)+leaf*.35f,a*.121f,V.Cross(V.up,leaf),Mix(0x356040,0x95bb60,Abs(Sin(k*7+j))),7,4);
                    }
                }
            }
            Put(high,"门侧蕨叶",1,fringe);
            glass.Grid(2,1,(u,t)=>new V(7.18f*u-3.59f,3.04f+t*1.26f,z*(1-t)),(u,t)=>C(0xaaccd0));
            for(int j=-4;j<=4;j++){
                float x=j*.865f;var foot=new V(x,3.016f,z);var peak=new V(x,4.274f,0);
                shell.Box(new V(x,1.50f,z),new V(.044f,3.06f,.055f),metal);
                shell.Bar(foot,peak,.029f,metal);shell.Bar(foot-Y(.31f),V.Lerp(foot,peak,.32f),.014f,metal);
                if(j*.743f<doorLow||j*.743f>doorHigh)shell.Box(new V(s*3.49f,1.53f,j*.743f),new V(.06f,3.06f,.051f),metal);
                if(j%2!=0)continue;
                V b=V.Lerp(foot,peak,.35f);shell.Bar(b,b-Y(.41f),.006f,trim);
                lamps.Orb(b-Y(.48f),new V(.092f,.089f,.092f),C(0xffedb1));
                shell.Ring(b-Y(.451f),.102f,.008f,trim);
            }
            foreach(float h in new[]{.5f,2.4f,3.02f}){
                shell.Box(new V(0,h,z),new V(7.13f,.065f,.049f),metal);
                if(h>1) shell.Box(new V(3.50f*s,h,0),new V(.065f,.064f,6.1f),metal);
            }

            shell.Box(new V(0,.27f,z*.93f),new V(7.14f,.54f,.18f),0x234446);
        }
        shell.Bar(new V(-3.58f,4.28f,0),new V(3.58f,4.28f,0),.062f,metal);
        Put(room,"浅色石板过道",3,floor);
        Put(room,"青铜窗格与桁架",0,shell);Put(room,"漫射天光",8,glass);Put(high,"暖灯",6,lamps);
        for(int s=-1;s<=1;s+=2){
            var g=new Geo();var f=new Geo();var vines=new Geo();
            for(int j=0;j<34;j++){
                bool side=j<16;
                V a=side?new V(s*R(3.08f,3.29f),.38f,R(-2.85f,2.85f)):new V(R(-3.25f,3.25f),.46f,s*R(2.39f,2.69f));
                if(side&&(s>0?a.z>-.26f&&a.z<1.55f:a.z>1.02f))continue;
                if(!side&&s>0&&a.x<-1.62f)continue;
                float len=side?R(.47f,1.41f):R(.42f,.84f);
                for(int k=0;k<10;k++){
                    V d=Rad(2.4f*k+j);float size=R(.35f,1)*len;var b=a+d*size*.46f+Y(size*1.44f);
                    var c=a+d*size*.66f+Y(size*R(.24f,1.24f));
                    Color col=Mix(0x154634,0x82b943,R());
                    if(k%4!=0)g.Leaf(a,b,c,size*R(.071f,.183f),V.Cross(d,V.up),col,9,5,.071f);
                    else{
                        f.Pipe(a,b,c,.006f,.001f,col,10,4);
                        for(int n=1;n<10;n++){
                            float t=n*.099f;
                            for(int z=-1;z<=1;z+=2){
                                V q=Curve(a,b,c,t);var r=q+V.Cross(d,V.up)*(.177f*z*size*(1-t*.64f))+d*.086f;
                                g.Leaf(q,(q+r)*.5f+Y(.059f),r,.031f,d,col,4,3);
                            }
                        }
                    }
                }
            }
            for(int j=0;j<(s>0?27:11);j++){
                V a=new V(R(-3.35f,3.35f),3.18f,s*R(1.63f,2.61f));
                if(s>0&&a.x<-1.5f)continue;
                float count=R(4,10);
                for(int k=0;k<count;k++){
                    var d=Rad(k*2.4f);var next=a+new V(.014f*Sin(j+k),-.047f,.017f*Cos(j+k));
                    vines.Bar(a,next,.0021f,0x325538,4);
                    g.Leaf(a,a+d*.073f+Y(.013f),a+d*.121f-Y(.078f),.033f,V.Cross(d,V.up),Mix(0x143d31,0x477a42,R()),6,4);
                    a=next;
                }
            }
            Put(high,"温室 · 蕨类与垂叶",1,g);Put(high,"温室 · 蕨轴",0,f);Put(high,"温室 · 蔓",0,vines);
        }
    }
}
}
