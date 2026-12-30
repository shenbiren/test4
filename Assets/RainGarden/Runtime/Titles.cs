using UnityEngine;
using UnityEngine.UI;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;

namespace Ningbo.Rain {
internal enum Cue { None, Water, Thread, Glide, Wind, Blossom, Bug, Rhythm, Sweep, Warning }
internal sealed class Titles {
    readonly Canvas canvas;
    readonly RectTransform root;
    readonly GardenLetter heading,byline,thanks,venue,voice,coordinates;
    readonly CanvasScaler scaler;
    readonly CanvasGroup titleGroup,tipGroup,endGroup;
    readonly GardenPlaque wash,panel,locator;
    readonly Material ink;
    static readonly Color jade=new Color(.63f,.97f,.89f);
    static readonly Color brass=new Color(1,.85f,.59f);
    static readonly Color coral=new Color(1,.65f,.50f);
    static readonly Color pearl=new Color(1,.984f,.93f);
    bool following,spatial;
    Vector3 followVelocity,followHead;
    Quaternion followView;
    float titleFade,tipFade;
    Cue lastCue;
    int lastCount=-1;
    bool alignment;

    GardenPlaque Plate(string name){
        var plate=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(GardenPlaque)).GetComponent<GardenPlaque>();
        plate.rectTransform.SetParent(root,false);plate.material=ink;plate.raycastTarget=false;
        return plate;
    }
    GardenLetter Line(Transform parent,string name,Font font,int size,int y){
        var row=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
        row.SetParent(parent,false);row.sizeDelta=new P(1170,size*2);
        row.anchoredPosition=new P(0,y);
        var t=row.gameObject.AddComponent<GardenLetter>();t.material=ink;t.font=font;t.fontSize=size;
        t.color=pearl;t.alignment=TextAnchor.MiddleCenter;t.supportRichText=false;
        t.raycastTarget=false;t.horizontalOverflow=HorizontalWrapMode.Overflow;
        t.verticalOverflow=VerticalWrapMode.Overflow;
        return t;
    }
    public Titles(){
        root=new GameObject("雨落之后",typeof(RectTransform)).GetComponent<RectTransform>();
        canvas=root.gameObject.AddComponent<Canvas>();
        ink=new Material(Resources.Load<Shader>("TitleInk"));
        canvas.sortingOrder=1;
        scaler=root.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new P(1280,800);scaler.matchWidthOrHeight=1;
        var display=Resources.Load<Font>("GardenSerif");
        var body=Resources.Load<Font>("GardenSans");
        if(!display)display=Font.CreateDynamicFontFromOSFont(new[]{"STZhongsong","SimSun","Microsoft YaHei","Noto Serif CJK SC","Arial"},68);
        if(!body)body=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","Noto Sans CJK SC","Droid Sans Fallback","Arial"},36);

        wash=Plate("青墨");titleGroup=wash.gameObject.AddComponent<CanvasGroup>();
        heading=Line(wash.transform,"片名",display,66,8);
        heading.title=true;heading.text="雨 落 之 后";
        var shadow=heading.gameObject.AddComponent<Shadow>();
        shadow.effectColor=new Color(.005f,.039f,.032f,.72f);shadow.effectDistance=new P(.5f,-1.6f);
        var footer=new GameObject("谢幕",typeof(RectTransform)).GetComponent<RectTransform>();
        footer.SetParent(wash.transform,false);
        endGroup=footer.gameObject.AddComponent<CanvasGroup>();
        thanks=Line(footer,"谢幕",display,30,-27);
        venue=Line(footer,"场馆",body,23,-76);
        thanks.text="感谢你与花园合奏";
        venue.text="宁波植物园 · 食虫植物馆";
        thanks.color=pearl;venue.color=jade;
        footer.gameObject.SetActive(false);
        wash.Style(GardenPlaque.Kind.Opening,jade);
        wash.rectTransform.sizeDelta=new P(522,248);

        locator=Plate("展位");
        coordinates=Line(locator.transform,"位置",body,29,2);
        locator.gameObject.SetActive(false);

        panel=Plate("青墨");tipGroup=panel.gameObject.AddComponent<CanvasGroup>();
        voice=Line(panel.transform,"声部",display,22,6);
        byline=Line(panel.transform,"题字",body,25,1);
        byline.lineSpacing=1.10f;
        titleGroup.alpha=tipGroup.alpha=0;
    }
    public void Dispose(){Object.Destroy(ink);if(root)Object.Destroy(root.gameObject);}
    public void ResetFollow(){following=false;followVelocity=Vector3.zero;}
    public void EndAlignment(){
        ResetFollow();
        titleGroup.alpha=tipGroup.alpha=titleFade=tipFade=0;
        locator.gameObject.SetActive(false);alignment=false;lastCount=-1;
        canvas.enabled=false;
    }
    void Place(Transform eye,bool xr,float dt,Camera cam=null){
        canvas.enabled=true;
        if(xr){
            if(!spatial||canvas.renderMode!=RenderMode.WorldSpace){
                canvas.renderMode=RenderMode.WorldSpace;scaler.enabled=false;
                canvas.scaleFactor=2;
                root.sizeDelta=new P(1280,760);root.localScale=Vector3.one*.00102f;
            }
            var view=Abs(eye.forward.y)>.985f?eye.rotation:Quaternion.LookRotation(eye.forward,Vector3.up);
            if(!following){
                followHead=eye.position;followView=view;following=true;
            }else{
                followHead=Vector3.SmoothDamp(followHead,eye.position,ref followVelocity,.075f,Infinity,dt);
                followHead=eye.position+Vector3.ClampMagnitude(followHead-eye.position,.068f);
                followView=Quaternion.Slerp(followView,view,1-Exp(-dt*10));
                followView=Quaternion.RotateTowards(view,followView,16);
            }
            root.SetPositionAndRotation(followHead+followView*Vector3.forward*1.24f,followView);
        }else if(canvas.renderMode!=RenderMode.ScreenSpaceCamera){
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=.083f;
            scaler.enabled=true;
        }
        spatial=xr;
    }
    static int CountBits(int mask)=>(mask&1)+((mask>>1)&1)+((mask>>2)&1);
    // Progress is shown only alongside existing advice. Each voice has
    // its own count, so an interrupted sweep reflects the saved position.
    static (string label,Color tint,int count,int total) Voice(Cue cue,RainGarden g)=>cue switch{
        Cue.Water=>("接雨",jade,CountBits(g.RainMask),2),
        Cue.Thread=>("织弦",new Color(1,.76f,.61f),CountBits(g.StringMask),3),
        Cue.Glide=>("拂弦",new Color(1,.76f,.61f),0,0),
        Cue.Wind=>("管风",new Color(.68f,.88f,1),g.Gusts,6),
        Cue.Blossom=>("花铃",new Color(.90f,.79f,1),0,0),
        Cue.Bug=>("唤醒",brass,g.Strokes,2),
        Cue.Rhythm=>("节拍",brass,g.SideHits,3),
        Cue.Sweep=>("合拍",brass,g.Charged,8),
        Cue.Warning=>("",coral,0,0),
        _=>("",jade,0,0)
    };
    void Tip(string message,Cue cue,float dt,RainGarden g=null){
        bool show=!string.IsNullOrEmpty(message);
        if(show){
            var (word,tint,count,total)=Voice(cue,g);
            int size=alignment?28:spatial?31:25;
            if(lastCue!=cue||lastCount!=count||byline.text!=message||byline.fontSize!=size){
                lastCue=cue;lastCount=count;
                bool legend=word.Length>0;
                float label=legend?(spatial?94:80):0;
                voice.text=word;voice.color=tint;voice.fontSize=spatial?27:23;
                byline.fontSize=size;byline.text=message;
                float width=Ceil(byline.preferredWidth),height=spatial?78:65;
                if(message.Contains('\n'))height=Max(height,Ceil(byline.preferredHeight)+24);
                float full=width+label+(legend?48:66);
                panel.rectTransform.sizeDelta=new P(full,height);
                panel.Style(GardenPlaque.Kind.Hint,tint,label,count,total);
                voice.rectTransform.anchoredPosition=new P((label-full)*.5f+9,spatial?9:8);
                byline.rectTransform.sizeDelta=new P(width+8,height);
                byline.rectTransform.anchoredPosition=new P(label*.5f,1);
            }
        }
        tipFade=MoveTowards(tipFade,show?1:0,dt/(show?.26f:.20f));
        tipGroup.alpha=SmoothStep(0,1,tipFade);
        if(tipFade>0){
            float fit=spatial?1:Clamp((root.rect.width-32)/panel.rectTransform.sizeDelta.x,.5f,1);
            panel.rectTransform.localScale=Vector3.one*fit;
            panel.rectTransform.anchoredPosition=new P(0,spatial?(alignment?-446:-470):-302);
        }
    }
    public void Align(Transform eye,string where,string how,float dt){
        Place(eye,true,dt);
        if(!alignment){
            alignment=true;locator.gameObject.SetActive(true);
            titleFade=titleGroup.alpha=0;lastCount=-1;
            locator.rectTransform.anchoredPosition=new P(0,374);
        }
        bool warning=how.Contains("重叠")||where.Contains("追踪")||where.Contains("恢复");
        if(coordinates.text!=where){
            coordinates.text=where;
            locator.rectTransform.sizeDelta=new P(Ceil(coordinates.preferredWidth)+72,68);
        }
        locator.Style(GardenPlaque.Kind.Alignment,warning?coral:brass);
        Tip(how,warning?Cue.Warning:Cue.None,dt);
    }
    public void Draw(RainGarden g,Transform eye,bool xr,float dt){
        if(alignment)EndAlignment();
        bool end=g.Current==Moment.Farewell;
        bool title=end||g.TitleVisible;
        if(endGroup.gameObject.activeSelf!=end){
            endGroup.gameObject.SetActive(end);
            wash.Style(end?GardenPlaque.Kind.Closing:GardenPlaque.Kind.Opening,jade);
            wash.rectTransform.sizeDelta=end?new P(590,404):new P(522,248);
            heading.fontSize=end?74:66;
            heading.rectTransform.anchoredPosition=new P(0,end?82:8);
            if(!end)titleGroup.alpha=titleFade=0;
        }
        if(!title&&!g.NeedsHelp&&titleFade==0&&tipFade==0){canvas.enabled=false;ResetFollow();return;}
        Place(eye,xr,dt,g.monitor);
        titleFade=MoveTowards(titleFade,title?1:0,dt/(title?1.05f:.62f));
        titleGroup.alpha=SmoothStep(0,1,titleFade);
        if(titleFade>0){
            float y=end?80:xr?408:270;
            wash.rectTransform.anchoredPosition=new P(0,y-8*(1-titleGroup.alpha));
        }
        Tip(end?"":g.Instruction,g.DisplayCue,dt,g);
        if(end)endGroup.alpha=SmoothStep(0,1,InverseLerp(.26f,1.38f,g.Age));
        canvas.enabled=titleFade>0||tipFade>0;
    }
}
}
