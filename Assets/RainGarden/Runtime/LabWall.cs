using System;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
// The frame origin is the printed square's centre. +Z points into the wall,
// +Y follows gravity, and +X points right as seen from the printed side.
public static class LabWall {
    public static bool Solve(LabMarker.Fit h,int w,int height,Vector2 focal,Vector2 pp,Pose camera,out Pose wall){
        wall=default;
        if(focal.x<=1||focal.y<=1||w<100||height<100||h.score<.97||h.edgeError>1.2)return false;
        // Recover the row order from the handedness of the asymmetric print.
        double det=(h.a-h.c*h.g)*(h.e-h.f*h.h)-(h.b-h.c*h.h)*(h.d-h.f*h.g);
        // Finder centres must span 48 pixels across two thirds of a side.
        if(Abs((float)det)<72*72)return false;
        if(det>0){h.f=height-h.f;h.d=height*h.g-h.d;h.e=height*h.h-h.e;}
        V Back(double u,double v,double z)=>new V((float)((u-pp.x*z)/focal.x),(float)((v-pp.y*z)/focal.y),(float)z);
        var r=Back(h.a,h.d,h.g);
        var b=Back(h.b,h.e,h.h);
        var ray=Back(h.c,h.f,1);
        float scale=(r.magnitude+b.magnitude)*.5f;
        if(!(scale>.065f&&scale<.64f)||Abs(r.magnitude-b.magnitude)>.09f*scale||
           Abs(V.Dot(r.normalized,b.normalized))>.09f)return false;
        var normal=camera.rotation*V.Cross(b,r).normalized;
        var sight=camera.rotation*ray;
        if(!float.IsFinite(sight.sqrMagnitude)||!float.IsFinite(normal.sqrMagnitude)||
           Abs(normal.y)>.24f||V.Dot(normal,sight.normalized)<.68f)return false;
        // Refit in metric space with a vertical wall constraint. Print roll is
        // measured separately, so a slightly skewed sheet cannot tilt the beds.
        V flat=V.ProjectOnPlane(normal,V.up).normalized;
        V right=V.Cross(V.up,flat), printedRight=(camera.rotation*r).normalized;
        float roll=Atan2(V.Dot(printedRight,V.up),V.Dot(printedRight,right));
        var centre=camera.position+sight*(LabMarker.WidthMetres/scale);
        if(!Refit(h,camera,focal,pp,ref centre,ref flat,ref roll))return false;
        float distance=V.Distance(centre,camera.position);
        if(!(distance>.255f&&distance<1.72f)||V.Dot(flat,(centre-camera.position).normalized)<.69f)return false;
        wall=new Pose(centre,Quaternion.LookRotation(flat,V.up));
        return true;
    }
    static bool Refit(LabMarker.Fit h,Pose camera,Vector2 focal,Vector2 pp,ref V centre,ref V normal,ref float roll){
        var a=new double[5,6];var jx=new double[5];var jy=new double[5];
        Quaternion q=Quaternion.Inverse(camera.rotation);
        V c=q*(centre-camera.position);
        double error=0;
        for(int pass=0;pass<6;pass++){
            V right=V.Cross(V.up,normal);
            V ax=Cos(roll)*right+Sin(roll)*V.up,ay=Sin(roll)*right-Cos(roll)*V.up;
            Array.Clear(a,0,a.Length);error=0;
            for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                double u=.46*x,v=.46*y;
                h.Pixel(u,v,out var px,out var py);
                V off=LabMarker.WidthMetres*(ax*(float)u+ay*(float)v);
                V point=c+q*off;
                if(point.z<.15f)return false;
                V jacYaw=q*V.Cross(V.up,off),jacRoll=q*V.Cross(normal,off);
                float rx=point.x/point.z,ry=point.y/point.z;
                float ix=focal.x/point.z,iy=focal.y/point.z;
                double ex=px-(rx*focal.x+pp.x),ey=py-(ry*focal.y+pp.y);
                error+=ex*ex+ey*ey;
                jx[0]=ix;jx[1]=0;jx[2]=-rx*ix;jx[3]=ix*(jacYaw.x-rx*jacYaw.z);jx[4]=ix*(jacRoll.x-rx*jacRoll.z);
                jy[0]=0;jy[1]=iy;jy[2]=-ry*iy;jy[3]=iy*(jacYaw.y-ry*jacYaw.z);jy[4]=iy*(jacRoll.y-ry*jacRoll.z);
                for(int i=0;i<5;i++){
                    for(int k=0;k<5;k++)a[i,k]+=jx[i]*jx[k]+jy[i]*jy[k];
                    a[i,5]+=ex*jx[i]+ey*jy[i];
                }
            }
            if(pass==5)break;
            for(int i=0;i<5;i++){
                double d=a[i,i];if(!(d>1e-8))return false;
                for(int k=i;k<6;k++)a[i,k]/=d;
                for(int m=0;m<5;m++)if(i!=m){
                    d=a[m,i];
                    for(int k=i;k<6;k++)a[m,k]-=a[i,k]*d;
                }
            }
            if(Abs((float)a[3,5])>.28f)return false;
            c+=new V((float)a[0,5],(float)a[1,5],(float)a[2,5]);
            normal=Quaternion.AngleAxis(Rad2Deg*(float)a[3,5],V.up)*normal;
            roll+=(float)a[4,5];
        }
        centre=camera.position+camera.rotation*c;
        return error<9*1.4*1.4;
    }
    public sealed class Stability {
        public const int Required=9;
        public int Count{get;private set;}
        public Pose Mean{get;private set;}
        double last;
        public void Clear(){Count=0;last=0;Mean=default;}
        public bool Add(Pose marker,double timestamp){
            if(Count>0&&timestamp<=last)return false;
            if(Count>0&&(timestamp-last>.65||V.Distance(marker.position,Mean.position)>.018f||
                Quaternion.Angle(marker.rotation,Mean.rotation)>2.6f))Clear();
            last=timestamp;
            Count=Min(Count+1,Required);
            Mean=Count==1?marker:new Pose(V.Lerp(Mean.position,marker.position,1f/Count),
                Quaternion.Slerp(Mean.rotation,marker.rotation,1f/Count));
            return Count==Required;
        }
    }
}
}