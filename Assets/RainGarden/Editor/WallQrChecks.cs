using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
public static class WallQrChecks {
    const int W=1280,H=960;
    static readonly Vector2 F=new(713.4f,711.8f), PP=new(636.2f,486.3f);
    static void Require(bool ok,string why){if(!ok)throw new Exception("WALL_QR_FAIL "+why);}
    static byte[] Render(Pose marker,Pose camera,bool rowFlip,int variant,int seed){
        var pixels=new byte[W*H];var rng=new System.Random(seed);
        for(int k=0;k<pixels.Length;k++)pixels[k]=(byte)(90+(k%W)/11);
        V o=Quaternion.Inverse(marker.rotation)*(camera.position-marker.position);
        Quaternion q=Quaternion.Inverse(marker.rotation)*camera.rotation;
        for(int y=0;y<H;y++)for(int x=0;x<W;x++){
            var d=q*new V((x+.5f-PP.x)/F.x,(y+.5f-PP.y)/F.y,1);
            if(d.z<.1f)continue;
            float tx=10.5f+(o.x-d.x*o.z/d.z)*140,ty=10.5f-(o.y-d.y*o.z/d.z)*140;
            if(tx<-4||tx>25||ty<-4||ty>25)continue;
            bool dark=false;
            if(tx>=0&&tx<21&&ty>=0&&ty<21){
                int col=(int)tx,row=(int)ty;
                dark=LabMarker.Cells[row*21+col]=='1';
                if(variant==1&&col>8&&row>8&&((col+row)%2==0))dark=!dark;
                if(variant==2&&col<8&&row<8)dark=false;
            }
            float value=(dark?24f:213f)+tx*.87f+rng.Next(-9,10);
            pixels[(rowFlip?H-1-y:y)*W+x]=(byte)Clamp(value,0,255);
        }
        var soft=(byte[])pixels.Clone();
        for(int i=W+1;i<soft.Length-W-1;i++)soft[i]=(byte)((pixels[i]*4+pixels[i-1]+pixels[i+1]+pixels[i-W]+pixels[i+W])/8);
        return soft;
    }
    public static void Run(){
        RainGarden.ReviewWallLayout();
        GardenGlyphs.Check();
        var detector=new LabMarker();
        float maxPosition=0,maxAngle=0,maxBed=0;
        int n=0,success=0;
        var stable=new LabWall.Stability();
        foreach(float dist in new[]{.42f,.65f,.94f,1.16f})
        foreach(float lateral in new[]{-.51f,0,.47f})
        foreach(bool flip in new[]{false,true}){
            n++;var marker=new Pose(new V(6.91f,1.46f,-3.14f),Quaternion.Euler(0,37,0));
            var print=new Pose(marker.position,marker.rotation*Quaternion.Euler(0,0,(n%3)*1.5f-1.5f));
            V p=marker.position+marker.rotation*(new V(lateral,(n%2==0?.14f:-.1f),-1)*dist);
            var view=new Pose(p,Quaternion.LookRotation(marker.position-p,V.up)*Quaternion.Euler(n%2==0?-3:4,7-n%6,((n*7)%23)-11));
            var pixels=Render(print,view,flip,0,n);
            bool recognised=detector.Detect(pixels,W,H,out var fit);
            var seen=default(Pose);
            if(!recognised||!LabWall.Solve(fit,W,H,F,PP,view,out seen)){
                Debug.Log($"QR_MISS n={n} detected={recognised} d={dist} lateral={lateral} score={fit.score:F3} error={fit.edgeError:F2} area={Math.Abs((fit.a-fit.c*fit.g)*(fit.e-fit.f*fit.h)-(fit.b-fit.c*fit.h)*(fit.d-fit.f*fit.g)):F1}");continue;
            }
            float delta=V.Distance(seen.position,marker.position);
            float angle=Quaternion.Angle(seen.rotation,marker.rotation);
            V rel=new V(.88f,-.76f,-1.9f);
            float err=V.Distance(seen.position+seen.rotation*rel,marker.position+marker.rotation*rel);
            Debug.Log($"QR_VIEW n={n} d={dist:F2} lateral={lateral:F2} flip={flip} centreMm={delta*1000:F1} angle={angle:F2} bedMm={err*1000:F1} score={fit.score:F3}");
            maxPosition=Max(maxPosition,delta);maxAngle=Max(maxAngle,angle);maxBed=Max(maxBed,err);success++;
            Require(delta<.025f&&angle<3.5f,"bad pose "+n);
            if(n==1){
                Require(!detector.Detect(Render(print,view,flip,1,99),W,H,out _),"wrong cells");
                Require(!detector.Detect(Render(print,view,flip,2,88),W,H,out _),"missing finder");
                Require(!detector.Detect(new byte[W*H],W,H,out _),"blank");
                for(int k=0;k<8;k++)Require(!stable.Add(seen,.1*k),"locked too early");
                Require(!stable.Add(seen,.7),"duplicate exposure");
                Require(stable.Add(seen,.8),"stable sample not accepted");
                Require(!stable.Add(new Pose(seen.position+V.right*.12f,seen.rotation),.9)&&stable.Count==1,"outlier retained");
            }
        }
        detector.Clear();
        Require(success==n,"missing views "+success+"/"+n);
        Debug.Log($"WALL_QR_PASS simulated={success}/{n} centreMaxMm={maxPosition*1000:F2} angleMaxDeg={maxAngle:F2} bedMaxMm={maxBed*1000:F2} negatives=3");
    }
}
}