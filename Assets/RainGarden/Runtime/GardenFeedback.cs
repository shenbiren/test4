using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    [Header("Quest 3 · 透视显示")]
    [Tooltip("保持中心分辨率，允许设备按负载调整外围着色。仅 Android 真机启用。")]
    public bool adaptiveFoveation=true;
    [Tooltip("仅对头显眼缓冲使用系统自动锐化。")]
    public bool automaticSharpening=true;
    [Tooltip("在本机日志中记录各演出段的帧时间汇总。无追踪数据。")]
    public bool logQuestFrames=true;
    QuestFrames frameStats=null;
    float lastProgress;
    void ProgressMade(){lastProgress=time;failedPulls=0;}
    void PullFailed(){
        // Regrabbing a leaf or bead must not erase repeated difficulty.
        failedPulls=Min(2,failedPulls+1);lastProgress=time;
    }
    Cue cue;
    const string Overture="雨落之后　·　用右手柄和植物合奏\n";
    string lastRoute,welcomeRoute;
    string WelcomeDirection(string route){
        if(lastRoute!=route){
            lastRoute=route;
            welcomeRoute=Overture+(route.Contains("1 号")?"":"从 1 号水弦台开始　·　")+route;
        }
        return welcomeRoute;
    }
    string LeafHint(){
        if(hand.held)return "松开扳机，再指向发光的叶尖";
        if(Magnetized)return "按住扳机，把叶尖拖到发光的笼口";
        return phase==Moment.Welcome?"指向发光的叶尖，再按住食指扳机":"指向另一片叶尖，按住扳机拖向笼口";
    }
    internal Cue DisplayCue=>hint==localOnlyHint&&localOnlyHint!=null?Cue.None:cue;
    void Coach(bool travelling){
        cue=Cue.None;
        if(phase>=Moment.Concert||ClimaxAge>=0){hint="";return;}
        if(travelling){
            if(phase==Moment.Welcome)hint=WelcomeDirection(hint);
            return;
        }
        if(phase==Moment.Wind&&Gusts==6){
            cue=Cue.Blossom;
            if(!FreeB)hint="风吹到了，最后一朵紫花正在绽放";
            else if(controllerAway||blocked&&spatialPointer){
                cue=Cue.Warning;hint="把右手柄移到身前，指向下方紫花";
            }else if(windDone>=FlowerSeconds-1.25f)hint="花铃响起，接下来去 3 号捕蝇草台";
            else if(time-lastWaveMove<1.35f&&waveCount>0)hint=waveDirection.x>0?
                "花浪向右！试试向左挥":"花浪向左！试试向右挥";
            else if(waveCount>0)hint="继续左右挥动，或轻点紫花奏响花铃";
            else hint=windDone<3.3f?"松开扳机，指向下方紫花左右挥动":
                "松开扳机，跟着亮点左右挥动右手柄";
            return;
        }
        if(!NeedAction){hint="";return;}
        if(controllerAway){cue=Cue.Warning;hint=phase==Moment.Welcome?
            Overture+"从 1 号水弦台开始　·　请拿起右手柄，移到身前":"将右手柄移到身前";return;}
        if(blocked&&spatialPointer){cue=Cue.Warning;hint=phase==Moment.Welcome?
            Overture+"从 1 号水弦台开始　·　松开扳机，指向发光的叶尖":"松开扳机，指向植物";return;}
        (cue,hint)=phase switch {
            Moment.Welcome when !BendingLeaf=>(Cue.Water,WelcomeDirection(LeafHint())),
            Moment.Leaf when !BendingLeaf=>(Cue.Water,LeafHint()),
            Moment.Weave when StringMask!=7&&stretch<0=>(Cue.Thread,"按住扳机，把亮珠拉到另一端"),
            Moment.Weave when StringMask==7&&HarpProgress<=0=>(Cue.Glide,"按住扳机，沿风带横挥到另一端"),
            Moment.Wind when VioletMask!=0=>(Cue.Wind,"按住扳机，逐株上挑瓶盖\n松开扳机，横挥可吹动下方紫花"),
            Moment.Wind=>(Cue.Wind,"按住扳机，向上挑开一个瓶盖\n让风吹开下方的紫花"),
            Moment.Beat when Strokes<2=>(Cue.Bug,"移动光虫，逗一逗张开的夹叶"),
            Moment.Beat when SideReady=>(Cue.Rhythm,SideHits==0?"带光虫碰发亮的夹叶，任选三株":SideHits==1?"再碰两株发亮的夹叶":"再碰一株发亮的夹叶"),
            Moment.Beat when ArcReady&&Charged==0=>(Cue.Sweep,"按住扳机，从一端扫过八株"),
            Moment.Beat when ArcReady&&Charged>0&&Stall>3=>(Cue.Sweep,"按住扳机，从亮起的叶心继续扫过"),
            _=>(Cue.None,"")
        };
    }
    void ConfigureHeadset(){
        foreach(var camera in headset.GetComponentsInChildren<Camera>(true)){
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;
            camera.allowMSAA=true;camera.allowHDR=false;
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        if(logQuestFrames)frameStats=new QuestFrames();
        if(automaticSharpening&&headset.TryGetComponent<OVRManager>(out var manager))
            manager.sharpenType=OVRPlugin.LayerSharpenType.Automatic;
        if(adaptiveFoveation&&OVRManager.fixedFoveatedRenderingSupported){
            OVRManager.foveatedRenderingLevel=OVRManager.FoveatedRenderingLevel.Medium;
            OVRManager.useDynamicFoveatedRendering=true;
        }
#endif
    }

    float hoverAmount;
    V hoverPoint,hoverPad;
    public bool Magnetized=>hoverAmount>0;
    public V HitPad=>hand.local;

    // Resolve once before dispatch. lastHand and handDelta retain the physical stroke.
    void Offer(V point,V pad,float radius,float degrees=0){
        if(!hadHand||blocked||rotating||!Finite(pad))return;
        float gap=V.Distance(lastHand,pad)/Max(.0001f,radius);
        if(degrees>0){
            V origin=spatialPointer?pointer.origin:eye.position;
            V ray=w.beds[area].TransformPoint(lastHand)-origin;
            if(ray.sqrMagnitude>.001f)gap=Min(gap,V.Angle(point-origin,ray)/degrees);
        }
        float strength=1-gap/Tolerance;
        if(strength<=hoverAmount)return;
        hoverAmount=strength;hoverPoint=point;hoverPad=pad;
    }
    void ResolveAim(){
        if(!hadHand)return;
        if(phase<=Moment.Weave||phase==Moment.Wind)OfferPlants();
        if(phase==Moment.Beat)OfferTraps();
        if(Magnetized)hand.local=hoverPad;
    }
    void DrawCursor(){
        if(!hadHand||rotating||blocked||controllerAway)return;
        if(Magnetized)aim=hoverPoint;
        V toward=aim-eye.position;
        if(toward.sqrMagnitude<.0144f)return;
        V p=aim-toward.normalized*.015f;
        float r=Clamp(toward.magnitude*.008f,.009f,.021f);
        bool wind=phase==Moment.Wind,thread=phase==Moment.Weave;
        Color ink=phase==Moment.Beat?gold:wind?new Color(.70f,.80f,1):thread?new Color(1,.64f,.46f):mint;
        V tip=WandTip;
        if(FirstRainAt>=0)DrawDew(tip,.011f);
        if(FirstRainAt>=0||!Magnetized)fx.Dot(p,r*1.9f,Fade(ink,.60f));
        if(Magnetized)fx.Dot(p,r*3.7f,Fade(pearl,.4f+.18f*hoverAmount));
        int count=wind?3:1;
        for(int j=0;j<count;j++){
            V prev=tip;
            for(int k=1;k<=16;k++){
                float u=k/16f,bow=Sin(PI*u),angle=8*u-3*time+2.094f*j;
                var wave=eye.right*Cos(angle)+eye.up*Sin(angle);
                V q=V.Lerp(tip,p,u)+bow*(wave*(wind?.037f:.012f)-Y(thread?.043f:.018f));
                // One contrast-edged strand stays readable against glass.
                // A single highlight travels from the wand to the target.
                if(j==0){
                    float head=Repeat(time*.94f,1),trail=Clamp01(1-Abs(head-u)*6);
                    Color strand=Color.Lerp(ink,pearl,.65f*trail);
                    fx.CueLine(prev,q,.00148f,Fade(strand,bow*((wind?.31f:.46f)+.22f*trail)));
                    if(head>u-.0625f&&head<=u){
                        V bead=V.Lerp(prev,q,1-(u-head)*16);
                        fx.Dot(bead,.014f,Fade(pearl,.83f*Sin(PI*head)));
                    }
                }else fx.Line(prev,q,.0013f,Fade(ink,.18f*bow));
                if(k%4==2)fx.Dot(q,.009f,Fade(pearl,bow*(.35f+.28f*Sin(angle))));
                prev=q;
            }
        }
    }

    // Keep simultaneous notes distinct. Reuse the oldest slot after a sweep
    // and align the visible pop to the same offset as its scheduled sample.
    struct Reply {
        public float at,strength;
        public V p;
        public Color tint;
        public HapticKind kind;
        public int hand;
    }
    readonly Reply[] replies=new Reply[12];
    int nextReply;
    void Signal(V p,Color c,float strength=.27f,HapticKind kind=HapticKind.Tap,float delay=0){
        replies[nextReply]=new Reply{at=time+delay,p=p,tint=c,kind=kind,strength=delay>0?strength:-strength,hand=pointerVersion};
        nextReply=(nextReply+1)%replies.Length;
        if(delay<=0)Haptic(kind,strength);
        exchanges++;
    }
    void Answer(){
        for(int k=0;k<replies.Length;k++){
            ref Reply r=ref replies[k];
            if(r.strength==0)continue;
            float life=time-r.at;
            if(life<0)continue;
            if(life>=.52f){r.strength=0;continue;}
            if(r.strength>0){
                if(life<=dt+.0001f&&hadHand&&r.hand==pointerVersion)Haptic(r.kind,r.strength);
                r.strength=-r.strength;
            }
            if(fx.Behind(r.p,.29f))continue;
            float u=life/.52f;
            float radius=r.kind==HapticKind.StringPluck?.129f:.176f;
            fx.Burst(r.p,1-u,r.tint,radius);
            // Reuse the same seven folded petals per reply. Wind spirals,
            // plucked strings send a travelling crest, water falls back to
            // the rim. The existing onset, haptic and lifetime stay shared.
            float spread=.027f+radius*u*(2-u),pulse=Sin(u*PI);
            V right=eye.right,up=eye.up,forward=eye.forward;
            for(int i=0;i<7;i++){
                float a=i*2.4f+k*.41f+u*(k%2==0?.66f:-.66f);
                float size=.020f*pulse;
                V lateral,q;
                if(r.kind==HapticKind.WindBrush){
                    a+=u*2.1f;
                    V radial=right*Cos(a)+forward*Sin(a);
                    q=r.p+radial*(spread*.53f)+up*(u*(.135f+.016f*i))+right*(.046f*pulse);
                    lateral=(up-right*(.89f*Sin(a))).normalized;
                }else if(r.kind==HapticKind.StringPluck){
                    float lane=(i-3)/3f,wave=Sin(5*lane-7*u);
                    q=r.p+right*(spread*lane)+up*(.105f*u+.040f*wave*pulse);
                    lateral=(right*lane+up*(.45f+.38f*wave)).normalized;
                    size*=1.16f;
                }else if(r.kind==HapticKind.Drop){
                    V radial=right*Cos(a)+forward*Sin(a);
                    q=r.p+radial*(spread*.84f)+V.up*(u*(.39f+.019f*i-.43f*u));
                    lateral=(right*Cos(a)+up*(1.4f-2.7f*u)).normalized;
                }else{
                    lateral=right*Cos(a)+up*Sin(a);
                    q=r.p+lateral*spread+V.up*(.27f*u-.22f*u*u);
                    if(r.kind==HapticKind.TrapSnap)size*=1.25f-.75f*u;
                    else if(r.kind==HapticKind.Petal)size*=1.18f;
                }
                var wing=V.Cross(lateral,forward);
                petals.Leaf(q,lateral*size,wing*(size*.34f),-forward*(size*.32f),r.tint);
            }
        }
    }
}
}
