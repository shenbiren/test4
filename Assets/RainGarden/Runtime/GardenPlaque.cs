using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;

namespace Ningbo.Rain {
// A single UGUI mesh for each caption's wash, leaf engraving and progress.
// Uses the built-in white texture. Rebuild only on layout or cue changes.
[RequireComponent(typeof(CanvasRenderer))]
internal sealed class GardenPlaque : MaskableGraphic {
    internal enum Kind { Hint, Alignment, Opening, Closing }
    Kind kind;
    Color accent;
    int count,total;
    float label;
    VertexHelper mesh;
    static readonly Color brass=new Color(1,.82f,.52f);
    static readonly Color jade=new Color(.58f,.96f,.86f);
    static readonly Color ink=new Color(.031f,.11f,.115f);
    internal void Style(Kind style,Color tint,float labelWidth=0,int done=0,int needed=0){
        if(kind==style&&accent==tint&&labelWidth==label&&done==count&&needed==total)return;
        kind=style;accent=tint;label=labelWidth;count=done;total=needed;
        SetVerticesDirty();
    }
    static Color Alpha(Color c,float a){c.a=a;return c;}
    void Point(P p,Color c)=>mesh.AddVert(p,c,new Vector4(-1,-1,0,0));
    void Band(int first,int n){
        for(int i=0;i<n;i++){
            int a=first+i,b=first+(i+1)%n;
            mesh.AddTriangle(a,b,a+n);mesh.AddTriangle(a+n,b,b+n);
        }
    }
    void Disc(P origin,float rx,float ry,Color color,int n=16){
        int o=mesh.currentVertCount;
        Point(origin,color);
        for(int i=0;i<n;i++){
            float a=i*2*PI/n;
            Point(origin+new P(rx*Cos(a),ry*Sin(a)),color);
            mesh.AddTriangle(o,o+1+i,o+1+(i+1)%n);
        }
    }
    void Stroke(P a,P b,float width,Color start,Color end){
        int k=mesh.currentVertCount;
        P v=new P(a.y-b.y,b.x-a.x).normalized*(width*.5f);
        Point(a-v,start);Point(a+v,start);Point(b+v,end);Point(b-v,end);
        mesh.AddTriangle(k,k+1,k+2);mesh.AddTriangle(k,k+2,k+3);
    }
    // A central vein joins two softly folded sides of a lancet leaf.
    void Leaf(P a,P b,float breadth,Color tint){
        P dir=b-a,n=new P(-dir.y,dir.x).normalized*breadth;
        for(int side=-1;side<=1;side+=2){
            P previous=a;
            for(int i=1;i<=8;i++){
                float t=i*.125f;
                P next=a+dir*t+n*(side*Sin(PI*t)*(1.18f-.5f*t));
                int k=mesh.currentVertCount;
                Point(a,Alpha(tint,side>0?.95f:.55f));
                Point(previous,Alpha(tint,side>0?.90f:.28f));
                Point(next,Alpha(tint,side>0?.90f:.28f));
                mesh.AddTriangle(k,k+1,k+2);
                previous=next;
            }
        }
        Stroke(a,b,1.1f,tint,Alpha(tint,.28f));
    }
    void Sprig(float y,float span,float mag){
        P center=new P(0,y);
        for(int s=-1;s<=1;s+=2){
            P x=P.right*(s*mag),u=P.up*mag;
            Stroke(center+x*21,center+x*span,1.6f*mag,Alpha(brass,.91f),Alpha(brass,0));
            Leaf(center+x*8,center+x*30+u*10,3.5f*mag,jade);
            Leaf(center+x*5,center+x*18-u*6,2.3f*mag,brass);
            Disc(center+x*41,2.1f*mag,2.1f*mag,brass);
        }
        Leaf(center-P.up*6*mag,center+P.up*15*mag,5*mag,brass);
        Disc(center-P.up*10*mag,1.5f*mag,1.5f*mag,jade);
    }
    const int Steps=7,Outline=4*Steps;
    void Border(P half,float r,Color top,Color bottom){
        for(int i=0;i<Outline;i++){
            int quadrant=i/Steps;
            float a=PI*.5f*(quadrant+(i%Steps)/(float)(Steps-1));
            P corner=new P((quadrant==0||quadrant==3?1:-1)*(half.x-r),
                (quadrant<2?1:-1)*(half.y-r));
            P p=corner+new P(Cos(a),Sin(a))*r;
            Point(p,Color.Lerp(bottom,top,.5f+.5f*p.y/half.y));
        }
    }
    void Fill(P size,float radius,Color top,Color bottom,Color edge,float feather){
        int k=mesh.currentVertCount;
        Point(P.zero,Color.Lerp(top,bottom,.48f));
        Border(size,radius,top,bottom);
        for(int i=0;i<Outline;i++)mesh.AddTriangle(k,k+1+i,k+1+(i+1)%Outline);
        Border(size+P.one*feather,radius+feather,edge,edge);
        Band(k+1,Outline);
    }
    void Plate(P half){
        float r=Min(half.y*.63f,21);
        Color border=Color.Lerp(accent,brass,.5f);
        Fill(half-P.one*1.7f,r,Alpha(new Color(.075f,.195f,.19f),.97f),Alpha(ink,.965f),Alpha(ink,.97f),1.7f);
        int k=mesh.currentVertCount;
        Border(half-P.one*1.6f,r,Alpha(border,.67f),Alpha(accent,.35f));
        Border(half,r+1.6f,Alpha(border,.50f),Alpha(accent,.32f));
        Band(k,Outline);
        Border(half+P.one*1.2f,r+2.8f,Alpha(border,0),Alpha(accent,0));
        Band(k+Outline,Outline);
        if(label<=0){
            for(int s=-1;s<=1;s+=2){
                float x=(half.x-17)*s;
                Leaf(new P(x,-6),new P(x,6),2.5f,accent);
            }
            return;
        }
        float divider=label-half.x+8,center=label*.5f-half.x+9;
        P dividerMid=new P(divider,0);
        for(int s=-1;s<=1;s+=2)
            Stroke(dividerMid,dividerMid+P.up*(half.y-6)*s,1.6f,Alpha(accent,.82f),Alpha(accent,.07f));
        float y=-half.y*.51f;
        if(total==0){
            Stroke(new P(center-20,y),new P(center+20,y),1.6f,Alpha(accent,.25f),accent);
            return;
        }
        float step=Min(12,(label-20)/Max(total-1,1));
        for(int i=0;i<total;i++){
            P p=new P(center+(i-.5f*(total-1))*step,y);
            if(i<count)Disc(p,3.0f,3.0f,accent);
            else{
                Disc(p,2.8f,2.8f,Alpha(accent,.71f));
                Disc(p,1.40f,1.40f,ink);
            }
        }
    }
    protected override void OnPopulateMesh(VertexHelper vh){
        mesh=vh;mesh.Clear();
        P half=rectTransform.rect.size*.5f;
        if(kind==Kind.Opening||kind==Kind.Closing){
            bool closing=kind==Kind.Closing;
            // A feathered field keeps the type legible against pale glass
            // without surrounding the title with an opaque rectangular HUD.
            float halo=closing?94:73;
            Fill(half-P.one*halo,closing?64:38,Alpha(ink,.82f),Alpha(ink,.90f),Alpha(ink,0),halo);
            Sprig(closing?13:-47,closing?188:145,closing?1.08f:.93f);
        }else if(half.y>4&&half.x>4)Plate(half);
        mesh=null;
    }
}
}
