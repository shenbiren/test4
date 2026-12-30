using System;
using static System.Math;

namespace Ningbo.Rain {
// Offline detector for the exact version-1 print used by this exhibit. It compares
// all 441 cells, including data and format, and never executes QR content.
public sealed class LabMarker {
    public const string Payload="BGQR-LAB-01";
    public const float WidthMetres=.150f;
    public const string Cells=
        "111111101110001111111"+
        "100000100111001000001"+
        "101110100100101011101"+
        "101110101011001011101"+
        "101110101000101011101"+
        "100000101101001000001"+
        "111111101010101111111"+
        "000000001101100000000"+
        "100010111011011111001"+
        "111110011111111001111"+
        "000111111101001010110"+
        "101111011110000010001"+
        "011100110010110001111"+
        "000000001010100000111"+
        "111111101110110010010"+
        "100000100111100110011"+
        "101110101101000111110"+
        "101110100010111000111"+
        "101110100001000011100"+
        "100000100110000011000"+
        "111111101000100110001";
    public struct Fit {
        // u and v are in printed widths from the centre, positive right and down.
        public double a,b,c,d,e,f,g,h,score,edgeError;
        public void Pixel(double u,double v,out double x,out double y){
            double inv=1/(1+g*u+h*v);
            x=(a*u+b*v+c)*inv;y=(d*u+e*v+f)*inv;
        }
    }
    struct Finder {
        public double x,y,scale;
        public int hits;
    }
    int width,height,count;
    byte[] gray,ink;
    int[] integral;
    readonly Finder[] finders=new Finder[120];
    readonly double[] normal=new double[72],row=new double[8];
    readonly int[] runs=new int[5];
    static bool Black(int x,int y)=>x>=0&&y>=0&&x<21&&y<21&&Cells[21*y+x]=='1';
    void Threshold(){
        int pitch=width+1;
        if(ink==null||ink.Length<width*height)ink=new byte[width*height];
        if(integral==null||integral.Length<pitch*(height+1))integral=new int[pitch*(height+1)];
        Array.Clear(integral,0,pitch);
        for(int y=0;y<height;y++){
            int total=0,baseIndex=y*pitch,src=y*width;
            integral[baseIndex+pitch]=0;
            for(int x=0;x<width;x++){
                total+=gray[src+x];
                integral[baseIndex+pitch+x+1]=integral[baseIndex+x+1]+total;
            }
        }
        int r=Max(36,width/24);
        for(int y=0;y<height;y++){
            int t=Max(y-r,0),b=Min(y+r+1,height),src=y*width;
            int hi=t*pitch,lo=b*pitch;
            for(int x=0;x<width;x++){
                int l=Max(x-r,0),right=Min(x+r+1,width);
                int sum=integral[lo+right]-integral[lo+l]-integral[hi+right]+integral[hi+l];
                ink[src+x]=(byte)(((gray[src+x]+7)*(b-t)*(right-l)<sum)?1:0);
            }
        }
    }
    static bool Ratio(int a,int b,int c,int d,int e,out double scale){
        scale=(a+b+c+d+e)/7.0;
        if(scale<2.3||scale>60||a<1||b<1||d<1||e<1)return false;
        double tol=.66*scale;
        return Abs(c-3*scale)<1.00*scale&&Abs(a-scale)<tol&&Abs(b-scale)<tol&&Abs(d-scale)<tol&&Abs(e-scale)<tol;
    }
    bool Cross(int x,int y,bool vertical,double scale,out double coordinate,out double unit){
        coordinate=unit=0;
        int mid=vertical?y:x,end=vertical?height:width,delta=vertical?width:1,i=y*width+x;
        if(ink[i]==0)return false;
        int cap=(int)(scale*5)+3,l=mid,r=mid,at=i;
        while(l>0&&mid-l<cap&&ink[at]==1){l--;at-=delta;}
        int left=l;
        while(l>0&&mid-l<cap&&ink[at]==0){l--;at-=delta;}
        int whiteL=left-l,s=l;
        while(l>0&&mid-l<cap&&ink[at]==1){l--;at-=delta;}
        int darkL=s-l;
        at=i;
        while(r<end&&r-mid<cap&&ink[at]==1){r++;at+=delta;}
        int right=r;
        while(r<end&&r-mid<cap&&ink[at]==0){r++;at+=delta;}
        int whiteR=r-right;s=r;
        while(r<end&&r-mid<cap&&ink[at]==1){r++;at+=delta;}
        coordinate=(left+1+right)*.5;
        return Ratio(darkL,whiteL,right-left-1,whiteR,r-s,out unit)&&unit>.48*scale&&unit<2.05*scale;
    }
    void Add(int cx,int y,double unit){
        if(cx<1||cx>=width-1||!Cross(cx,y,true,unit,out var cy,out var vy))return;
        if(!Cross(cx,(int)cy,false,vy,out var x,out var ux))return;
        if(!Cross((int)x,(int)cy,true,ux,out cy,out vy))return;
        double step=(ux+vy)*.5;
        for(int j=0;j<count;j++){
            var candidate=finders[j];
            if(Abs(candidate.x-x)<step*1.3&&Abs(candidate.y-cy)<step*1.3&&candidate.scale<step*1.7){
                int n=++candidate.hits;
                candidate.x+=(x-candidate.x)/n;candidate.y+=(cy-candidate.y)/n;
                candidate.scale+=(step-candidate.scale)/n;finders[j]=candidate;return;
            }
        }
        if(count<finders.Length)finders[count++]=new Finder{x=x,y=cy,scale=step,hits=1};
    }
    void Locate(){
        count=0;
        for(int y=1;y<height-1;y+=2){
            int i=y*width,begin=0,n=0;
            for(int x=1;x<width;x++){
                if(ink[i+x]==ink[i+x-1])continue;
                runs[n%5]=x-begin;n++;begin=x;
                if(n<5||ink[i+x]!=0)continue;
                int mid=runs[(n-3)%5],last=runs[(n-1)%5],near=runs[(n-2)%5];
                if(mid<5||mid<=near||mid<=last)continue;
                if(Ratio(runs[(n-5)%5],runs[(n-4)%5],mid,near,last,out var sc))
                    Add(x-last-near-mid/2,y,sc);
            }
        }
        for(int i=1;i<count;i++){
            var c=finders[i];int j=i;
            while(j>0&&finders[j-1].hits<c.hits){finders[j]=finders[j-1];j--;}
            finders[j]=c;
        }
        count=Min(count,16);
        while(count>0&&finders[count-1].hits<2)count--;
    }
    // The three finder centres give six constraints. Search the remaining two
    // perspective terms before fitting individual grid transitions.
    static Fit Seed(Finder o,Finder r,Finder b,double p,double q){
        double k=1/(1+.5*(p+q));
        double ax=((1+p)*r.x-o.x)*k,ay=((1+p)*r.y-o.y)*k;
        double bx=((1+q)*b.x-o.x)*k,by=((1+q)*b.y-o.y)*k;
        return new Fit{a=ax*1.5,b=bx*1.5,c=o.x*k+(ax+bx)*.5,
                       d=ay*1.5,e=by*1.5,f=o.y*k+(ay+by)*.5,g=p*k*1.5,h=q*k*1.5};
    }
    int Errors(Fit fit,int stop){
        int bad=0;
        for(int y=0;y<21;y++){
            double v=(y-10)/21.0;
            for(int x=0;x<21;x++){
                fit.Pixel((x-10)/21.0,v,out var u,out var w);
                if(!(u>=1&&u<width-1&&w>=1&&w<height-1))return 999;
                if((ink[(int)w*width+(int)u]!=0)!=Black(x,y)&&++bad>=stop)return bad;
            }
        }
        return bad;
    }
    double Sample(double x,double y){
        x-=.5;y-=.5;int ix=(int)x,iy=(int)y;
        if(ix<0||ix>=width-1||iy<0||iy>=height-1)return 0;
        int offset=ix+iy*width;double a=x-ix,b=y-iy;
        return (gray[offset]*(1-a)+gray[offset+1]*a)*(1-b)+(gray[offset+width]*(1-a)+gray[offset+width+1]*a)*b;
    }
    bool Refine(ref Fit p,double window){
        Array.Clear(normal,0,72);
        double sq=0;int accepted=0;
        for(int axis=0;axis<2;axis++)for(int y=0;y<21;y++)for(int x=0;x<=21;x++){
            bool before=(axis==0?Black(x-1,y):Black(y,x-1)),after=(axis==0?Black(x,y):Black(y,x));
            if(before==after)continue;
            double u=(axis==0?x-10.5:y-10)/21,v=(axis==0?y-10:x-10.5)/21;
            double inv=1/(1+p.g*u+p.h*v);
            p.Pixel(u,v,out double X,out double Y);
            double dx=(axis==0?p.a-X*p.g:p.b-X*p.h)*inv/21;
            double dy=(axis==0?p.d-Y*p.g:p.e-Y*p.h)*inv/21;
            double nx=axis==0?p.e-Y*p.h:p.d-Y*p.g;
            double ny=axis==0?X*p.h-p.b:X*p.g-p.a;
            double norm=Sqrt(nx*nx+ny*ny);
            if(norm<1)continue;
            nx/=norm;ny/=norm;
            double span=dx*nx+dy*ny;
            if(Abs(span)<2.4)continue;
            double sign=before?1:-1,wSum=0,tSum=0,prior=Sample(X-window*dx,Y-window*dy);
            int steps=Max(6,Min(32,(int)(Abs(span)*window*3.3)));
            for(int k=1;k<=steps;k++){
                double t=window*(2.0*k/steps-1);
                double val=Sample(X+t*dx,Y+t*dy);
                double weight=Max(0,(val-prior)*sign-1.25);
                tSum+=weight*(t-window/steps);wSum+=weight;prior=val;
            }
            if(wSum<22)continue;
            double residual=tSum/wSum*span;
            double factor=Min(1,wSum/95)/(1+residual*residual/4);
            accepted++;sq+=residual*residual;
            row[0]=nx*u*inv;row[1]=nx*v*inv;row[2]=nx*inv;
            row[3]=ny*u*inv;row[4]=ny*v*inv;row[5]=ny*inv;
            double dot=-(nx*X+ny*Y)*inv;
            row[6]=u*dot;row[7]=v*dot;
            for(int j=0;j<8;j++){
                double a=row[j]*factor;
                for(int k=0;k<8;k++)normal[9*j+k]+=a*row[k];
                normal[9*j+8]+=a*residual;
            }
        }
        if(accepted<238)return false;
        for(int i=0;i<8;i++){
            int m=i;
            for(int j=i+1;j<8;j++)if(Abs(normal[j*9+i])>Abs(normal[m*9+i]))m=j;
            if(Abs(normal[m*9+i])<1e-9)return false;
            if(m!=i)for(int k=i;k<9;k++){double t=normal[m*9+k];normal[m*9+k]=normal[i*9+k];normal[i*9+k]=t;}
            double scale=normal[i*9+i];
            for(int k=i;k<=8;k++)normal[9*i+k]/=scale;
            for(int j=0;j<8;j++)if(i!=j){
                double a=normal[j*9+i];
                for(int k=i;k<=8;k++)normal[j*9+k]-=a*normal[i*9+k];
            }
        }
        p.a+=normal[8];p.b+=normal[17];p.c+=normal[26];p.d+=normal[35];
        p.e+=normal[44];p.f+=normal[53];p.g+=normal[62];p.h+=normal[71];
        p.edgeError=Sqrt(sq/accepted);
        return Abs(p.g)+Abs(p.h)<.85;
    }
    bool Identify(Finder o,Finder r,Finder b,out Fit best){
        best=default(Fit);int errors=100;
        for(int fine=0;fine<2;fine++){
            double baseP=0,baseQ=0;
            if(fine==1){
                if(errors>=100)return false;
                double factor=1/(1.5-.5*(best.g+best.h));
                baseP=best.g*factor;baseQ=best.h*factor;
            }
            double inc=fine==0?.04:.01;
            int radius=fine==0?5:2;
            for(int i=-radius;i<=radius;i++)for(int j=-radius;j<=radius;j++){
                var candidate=Seed(o,r,b,baseP+i*inc,baseQ+j*inc);
                int cost=Errors(candidate,errors);
                if(cost<errors){best=candidate;errors=cost;}
            }
        }
        if(errors>66)return false;
        for(int pass=0;pass<5;pass++)
            if(!Refine(ref best,pass<2?.63:pass<4?.45:.36))return false;
        // Adaptive local thresholds can misclassify the middle of a large dark
        // region. Check the fitted grid again using the two observed levels.
        double light=0,dark=0;int white=0,black=0;
        for(int y=0;y<21;y++)for(int x=0;x<21;x++){
            best.Pixel((x-10)/21.0,(y-10)/21.0,out var u,out var v);
            if(Black(x,y)){dark+=Sample(u,v);black++;}else{light+=Sample(u,v);white++;}
        }
        double contrast=light/white-dark/black;
        if(contrast<38)return false;
        double level=(light/white+dark/black)*.5;
        errors=0;int weak=0;
        for(int y=0;y<21;y++)for(int x=0;x<21;x++){
            best.Pixel((x-10)/21.0,(y-10)/21.0,out var u,out var v);
            double diff=(Sample(u,v)-level)*(Black(x,y)?-1:1);
            if(diff<0)errors++;
            if(diff<contrast*.16)weak++;
        }
        best.score=1-errors/441.0;
        return errors<=9&&weak<=40&&best.edgeError<1.2;
    }
    public bool Detect(byte[] image,int w,int h,out Fit fit){
        fit=default(Fit);
        if(image==null||w<120||h<120||w>4096||h>4096||image.Length<w*h)return false;
        width=w;height=h;gray=image;
        try{
            Threshold();Locate();
            int tested=0;
            for(int i=0;i<count;i++)for(int j=0;j<count;j++)if(j!=i)
            for(int k=j+1;k<count;k++)if(k!=i){
                var a=finders[i];var b=finders[j];var c=finders[k];
                double bx=b.x-a.x,by=b.y-a.y,cx=c.x-a.x,cy=c.y-a.y;
                double u=Sqrt(bx*bx+by*by),v=Sqrt(cx*cx+cy*cy);
                if(Min(u,v)<48||Max(u,v)>Min(u,v)*1.65||Abs(bx*cx+by*cy)>.44*u*v)continue;
                double size=(a.scale+b.scale+c.scale)/3;
                if(Min(u,v)<size*6.7||Max(u,v)>size*21||Max(b.scale,c.scale)>Min(b.scale,c.scale)*1.9)continue;
                if(tested++>=9)return false;
                if(Identify(a,b,c,out fit)||Identify(a,c,b,out fit))return true;
            }
            return false;
        }finally{gray=null;}
    }
    public void Clear(){
        if(ink!=null)Array.Clear(ink,0,ink.Length);
        if(integral!=null)Array.Clear(integral,0,integral.Length);
    }
}
}
