using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace Ningbo.Rain.Editor {
// Controller rays in metres, projected by the production code. No OpenXR
// runtime is impersonated here. These checks cover geometry, not tracking.
[InitializeOnLoad]
public static class QuestPointerReview {
    const string Key="Ningbo.TestSpatialPointer";
    static int frames,checks,scenario;
    static RainGarden g;
    static GardenWorld w;
    static Camera camera;
    static float step,scale,height,extension;
    static V origin;
    static bool shoot;
    static string dir;
    static Text[] captions;
    static QuestPointerReview(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Tick;}
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Use batch review.");
        QuestGardenBuild.InspectScene(EditorSceneManager.OpenScene(Exhibition.Scene));
        dir="work/SpatialReview";
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void Check(bool condition,string label){
        if(!condition)throw new InvalidOperationException($"SPATIAL_FAIL case={scenario} {label}, {g.Current} step={g.Progress} hand={origin:F3} aim={g.Aim:F3} blocked={g.PointerBlocked} masks={g.RainMask}/{g.StringMask}/{g.WindMask}/{g.VioletMask} gusts={g.Gusts} charged={g.Charged} clock={g.MusicalTime:F3} instruction={g.Instruction}");
        checks++;
    }
    static void Tick(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++frames<12)return;
        g=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
        SessionState.SetBool(Key,false);
        try{
            if(!g)throw new InvalidOperationException("SPATIAL_FAIL missing active RainGarden component");
            AudioListener.volume=0;
            w=g.GetComponent<GardenWorld>();camera=g.monitor;
            w.pavilion.gameObject.SetActive(false);
            camera.clearFlags=CameraClearFlags.SolidColor;camera.fieldOfView=62;
            dir="work/SpatialReview";Directory.CreateDirectory(dir);
            GardenGlyphs.Check();
            foreach(var plaque in w.pavilion.GetComponentsInChildren<TextMesh>(true))
                GardenGlyphs.CheckDisplayed(plaque.text);
            var title=GameObject.Find("雨落之后");
            Check(title&&title.TryGetComponent<Canvas>(out _),"runtime title canvas");
            captions=title.GetComponentsInChildren<Text>(true);
            Check(captions.Length>=4,"title, instruction, thanks and venue");
            g.assistance=false;
            var hall=Array.ConvertAll(w.beds,b=>new Pose(b.position,b.rotation));
            Alignment();
            Check(g.ReviewPreviewButton(),"wall preview ignores a held button and separates bind, disconnect and edit");
            Debug.Log("QR_PREVIEW_PASS tap=bind long=edit disconnect=cancel");
            var cases=new[]{
                (72,1f,1.62f,.38f), (90,.55f,1.23f,.68f), (72,1.4f,1.88f,.71f),
                (30,.83f,1.46f,.52f), (120,1f,1.34f,.66f),(90,1.14f,1.71f,.43f)
            };
            foreach(var (rate,s,h,arm) in cases){
                step=1f/rate;scale=s;height=h;extension=arm;shoot=scenario==0;
                g.adaptivePacing=scenario%2==0;
                foreach(var bed in w.beds)bed.localScale=V.one*scale;
                g.MonitorAudio(0);g.BeginPointerReview(true);
                Check(g.ReviewTracking(scenario%2!=0,true)&&!g.ReviewLeft,"visitor owns right pointer");
                Move(0);RainAndSilk();
                Move(1);WindAndFlowers();
                Move(2);BeatAndWave();Concert();
                Debug.Log($"SPATIAL_OK case={scenario} rate={rate} size={scale} height={height} extension={arm} hand=R masks={g.RainMask}/{g.StringMask}/{g.WindMask}/{g.VioletMask}/{g.AwakeTraps}");
                Replay();
                g.BeginPointerReview(false);scenario++;
                if(scenario==1)for(int i=0;i<3;i++)
                    w.beds[i].SetPositionAndRotation(hall[i].position,hall[i].rotation);
            }
            VisitorChecks();
            Debug.Log($"VR_DISPLAY_PASS assembledLines={GardenGlyphs.DisplayedCount}");
            Debug.Log($"SPATIAL_PASS scenarios={scenario} assertions={checks}");
            EditorApplication.Exit(0);
        }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
    }
    static void Alignment(){
        g.MonitorAudio(0);g.BeginPointerReview(true);
        step=1f/72;
        var eye=camera.transform;
        eye.SetPositionAndRotation(new V(0,1.62f,0),Quaternion.Euler(13,0,0));
        V wand=new V(0,1.31f,0);
        Ray Aim(V at)=>new Ray(wand,at-wand);
        Ray middle=Aim(new V(0,.7f,1.65f)),left=Aim(new V(-1.87f,.7f,0)),right=Aim(new V(1.87f,.7f,0));
        void Frame(Ray ray,bool trigger=false,bool x=false,bool y=false,Vector2 stick=default){
            g.ReviewAlignment(ray,step,trigger,x,y,stick);
            GardenGlyphs.CheckDisplayed(g.Instruction);
            foreach(var caption in captions)GardenGlyphs.CheckDisplayed(caption.text);
        }
        void Confirm(Ray idle){Frame(idle);Frame(idle,x:true);Frame(idle);}
        void Grab(Ray ray){Frame(ray);Frame(ray,true);Frame(ray);}
        void Same(int i,Pose pose,string label){
            Check(V.Distance(w.beds[i].position,pose.position)<.0001f&&
                Quaternion.Angle(w.beds[i].rotation,pose.rotation)<.05f,label+" "+i);
        }
        Pose Current(int i)=>new Pose(w.beds[i].position,w.beds[i].rotation);
        g.ReviewDefaultMode();
        Check(!g.IsAligning&&g.Current==Moment.Welcome&&g.ReviewTracking(false,true)&&!g.ReviewLeft,"empty storage defaults to visitor");
        var initial=Array.ConvertAll(w.beds,b=>new Pose(b.position,b.rotation));
        g.BeginAlignmentReview();Frame(left);Frame(left,true);
        Check(V.Distance(w.beds[0].position,initial[0].position)>.5f,"dragging changes draft");
        Frame(middle);
        for(int frame=0;frame<181&&g.IsAligning;frame++)Frame(middle,x:true);
        Check(!g.IsAligning&&g.ReviewAnchorMask==0,"hold X cancels without saving");
        for(int b=0;b<3;b++){Same(b,initial[b],"cancel restores");Check(w.beds[b].gameObject.activeInHierarchy,"cancel shows all");}
        Check(g.ReviewTracking(false,true)&&!g.ReviewLeft,"right after cancel");
        g.BeginAlignmentReview();
        Check(!g.ReviewTracking(false,true)&&g.ReviewLeft,"right cannot calibrate");
        Check(g.ReviewTracking(true,false)&&g.ReviewLeft,"left alone can calibrate");
        Check(g.ReviewTracking(true,true)&&g.ReviewLeft,"left owns simultaneous tracking in setup");
        for(int n=0;n<36;n++)Frame(middle);
        Check(g.IsAligning&&g.ReviewAnchorMask==0&&g.Instruction.Contains("按住左扳机")&&
            g.Instruction.Contains("短按 X 下一台"),"explicit point and place controls");
        var first=Current(0);
        Frame(middle);Frame(middle,true);
        var holdPose=Current(0);
        Check(!g.ReviewTracking(false,true),"left tracking lost mid grab");
        Check(g.ReviewTracking(true,true),"left tracking resumed");
        Frame(right,true);Same(0,holdPose,"lost hand must release before re-grab");
        Frame(right);Frame(middle);first=Current(0);
        for(int n=0;n<16;n++)Frame(right,stick:new Vector2(.12f,-.10f));
        Same(0,first,"dead zone and idle aim keep saved pose");
        Frame(middle,true);
        float depth=g.ReviewDistance;
        var high=Aim(new V(.4f,1.54f,1.4f));
        Frame(high,true);
        Check(g.ReviewDragging&&V.Distance(w.beds[0].position,high.GetPoint(depth))<.0001f&&w.beds[0].position.y>1.44f,"no snap to 70 cm");
        var steep=Aim(new V(-.13f,.39f,1.42f));Frame(steep,true);
        Check(V.Distance(w.beds[0].position,steep.GetPoint(depth))<.0001f,"pitch changes height at constant controller range");
        Frame(middle,true);
        float startDistance=g.ReviewDistance;
        for(int j=0;j<24;j++)Frame(middle,true,stick:Vector2.up);
        Check(g.ReviewDistance>startDistance+.39f&&V.Distance(w.beds[0].position,middle.GetPoint(g.ReviewDistance))<.0001f,"forward extends along ray");
        float extended=g.ReviewDistance;
        for(int j=0;j<24;j++)Frame(middle,true,stick:Vector2.down);
        Check(Abs(g.ReviewDistance-startDistance)<.001f&&g.ReviewDistance<extended,"pull retracts");
        V fixedCenter=w.beds[0].position,face=w.beds[0].forward;
        for(int j=0;j<144;j++)Frame(middle,true,stick:Vector2.right);
        Check(V.Dot(face,w.beds[0].forward)<-.9999f&&V.Distance(fixedCenter,w.beds[0].position)<.0001f,"horizontal rotates 180 in place");
        for(int j=0;j<144;j++)Frame(middle,true,stick:Vector2.left);
        Frame(middle,true);
        LayoutShot("XR-Point");
        var last=Current(0);Frame(right);
        for(int j=0;j<24;j++)Frame(left);
        Check(!g.ReviewDragging,"release freezes immediately");Same(0,last,"release sample cannot move bed");
        Frame(middle);
        LayoutShot("XR-Shortcut");
        Confirm(left);Same(0,last,"short X confirms without moving");
        Check(g.ReviewIndex==1&&g.IsAligning&&g.ReviewAnchorMask==0,"confirm is separate from drag");
        Frame(middle);Frame(left,y:true);Frame(middle);
        Check(g.ReviewIndex==0&&g.Instruction.Contains("预览默认布局"),"back without committing");
        Confirm(right);
        Grab(middle);Confirm(left);
        Check(g.IsAligning&&g.ReviewIndex==1&&g.ReviewAnchorMask==0&&g.Instruction.Contains("重叠")&&
            g.Instruction.Contains("红框"),"red overlap cannot advance");
        LayoutShot("XR-Overlap");
        Grab(left);Confirm(middle);
        Check(g.IsAligning&&g.ReviewIndex==2&&g.ReviewAnchorMask==0,"second locks, no write yet");
        Grab(left);Confirm(right);
        Check(g.IsAligning&&g.ReviewIndex==2&&g.Instruction.Contains("重叠"),"C too close");
        Grab(right);
        Check(g.Instruction.Contains("短按 X 保存三台"),"explicit final save");
        var frozen=Array.ConvertAll(w.beds,b=>new Pose(b.position,b.rotation));
        var shift=new V(21.4f,0,-36.8f);
        // The user walked outside the original calibration area. Verify the actual
        // stage-space commit, including restart, without manufacturing a new origin.
        foreach(var b in w.beds)b.position+=shift;
        eye.position+=shift;
        eye.rotation=Quaternion.Euler(15,90,0);
        var off=new Ray(shift+wand,V.down);
        for(int frame=0;frame<75;frame++)Frame(off);
        LayoutShot("XR-BeforeSave");
        Confirm(off);
        Check(!g.IsAligning&&g.ReviewAnchorMask==7&&g.Current==Moment.Welcome&&g.Area==0,"manual three confirmations");
        Check(!g.ReviewTracking(true,false)&&!g.ReviewLeft,"left cannot play");
        Check(g.ReviewTracking(true,true)&&!g.ReviewLeft,"right owns interaction");
        Check(g.ReviewTracking(false,true)&&!g.ReviewLeft,"right plays without left");
        Check(!g.ReviewRightRequest(false,3f)&&!g.ReviewRightRequest(true,3f),"visitor cannot reconfigure or restart");
        float maxShift=0;
        for(int frame=0;frame<315;frame++){
            var ray=new Ray(shift+wand,frame<48?right.direction:middle.direction);
            g.RehearseRay(ray,false,step);
            for(int i=0;i<3;i++){
                var expected=new Pose(frozen[i].position+shift,frozen[i].rotation);
                maxShift=Max(maxShift,V.Distance(expected.position,w.beds[i].position));
                Same(i,expected,"third to first no jump");
            }
            g.ReviewVerify();
            if(frame==30)LayoutShot("XR-AfterSave");
        }
        Check(!g.ReviewChecking&&maxShift<.0001f,"handoff verified across four seconds");
        Check(g.ReviewLayoutRoundTrip(),"three stage poses survive reload");
        Debug.Log($"XR_POINT_PASS ray=3D depth=ok yaw=180 freeze=ok handoffFrames=315 maxRootDeltaMm={maxShift*1000:F3}");
        Debug.Log("XR_ROLES_PASS setup=left visitor=right staff=left layout=roundtrip");
        foreach(var (head,yaw,pitch) in new[]{
            (new V(-3.4f,1.32f,2.1f),-117f,38f),(new V(2,1.83f,-1),91f,-90f),(new V(0,1.62f,0),0f,12f)
        }){
            eye.SetPositionAndRotation(head,Quaternion.Euler(pitch,yaw,0));
            g.BeginAlignmentReview();
            foreach(var bed in w.beds)bed.localScale=V.one*1.35f;
            Frame(left);Frame(left,y:true);
            Check(g.IsAligning&&g.ReviewAnchorMask==0,"arc is only a preview");
            for(int j=0;j<3;j++)Confirm(middle);
            Check(!g.IsAligning&&g.ReviewAnchorMask==7&&g.Current==Moment.Welcome,"third confirmation commits all beds");
            Check(!g.ReviewStaff(true,true,2.8f),"held shortcut cannot become staff reset");
            g.ReviewStaff(true,false,.01f);
            float closest=float.PositiveInfinity;
            for(int i=0;i<3;i++){
                var bed=w.beds[i];float bearing=yaw+(i==0?68:i==1?-68:0);
                V direction=Quaternion.Euler(0,bearing,0)*V.forward;
                V expected=new V(head.x,.70f,head.z)+direction*(i==2?1.95f:1.65f);
                Check(bed.gameObject.activeInHierarchy&&V.Distance(bed.position,expected)<.001f&&
                    bed.localScale==V.one&&V.Dot(bed.forward,direction)>.99999f,"head-relative bed "+i);
                eye.LookAt(w.Center(i));
                Check(g.AtStation(i),"reachable by turning in place "+i);
                for(int j=0;j<i;j++)closest=Min(closest,HallPlan.FrameGap(w,i,j));
            }
            Check(closest>.10f,"oriented rectangles separated "+closest);
            Debug.Log($"XR_ARC_CASE head={head:F2} yaw={yaw} pitch={pitch} minGap={closest:F3} commits={g.ReviewAnchorMask}");
        }
        LayoutShot("XR-Arc",true);
        Debug.Log("XR_MODE_PASS default=user editing=left cancel=unchanged preview=uncommitted save=third_X back=Y");
        Debug.Log("XR_ARC_PASS manual=3 overlap=2 quick=3 savedRequests=3 anchorBackend=simulated");
    }
    static void LayoutShot(string name,bool overview=false){
        const int width=1920,height=1200;
        var eye=camera.transform;var pos=eye.position;var rotation=eye.rotation;
        var color=camera.backgroundColor;float aspect=camera.aspect;
        bool ortho=camera.orthographic;float size=camera.orthographicSize;
        var old=RenderTexture.active;var before=camera.targetTexture;
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
        GameObject labels=null;
        try{
            camera.targetTexture=rt;camera.aspect=width/(float)height;
            camera.backgroundColor=new Color32(23,47,50,255);
            if(overview){
                camera.orthographic=true;camera.orthographicSize=2.03f;
                eye.rotation=Quaternion.Euler(57,0,0);
                eye.position=new V(0,.93f,.93f)-eye.forward*6;
                g.ReviewPlacementFrames(pos);
                labels=new GameObject("Arc review",typeof(RectTransform),typeof(Canvas));
                var canvas=labels.GetComponent<Canvas>();
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;
                canvas.planeDistance=camera.nearClipPlane+.05f;
                void Label(string text,float x,float y,int pixels,Color ink){
                    GardenGlyphs.CheckDisplayed(text);
                    var line=new GameObject(text,typeof(RectTransform),typeof(Text)).GetComponent<Text>();
                    line.rectTransform.SetParent(labels.transform,false);
                    line.rectTransform.anchorMin=line.rectTransform.anchorMax=new Vector2(x,y);
                    line.rectTransform.anchoredPosition=Vector2.zero;
                    line.rectTransform.sizeDelta=new Vector2(860,90);
                    line.font=Resources.Load<Font>("GardenSans");line.fontSize=pixels;
                    line.alignment=TextAnchor.MiddleCenter;line.color=ink;line.text=text;
                }
                Color ink=new Color32(217,253,237,255),gold=new Color32(255,219,149,255);
                Label("左手 Y    ·    标准弧形展位",.5f,.925f,48,gold);
                Label("头显",.5f,.16f,30,gold);
                for(int i=0;i<3;i++){
                    float distance=V.ProjectOnPlane(w.beds[i].position-pos,V.up).magnitude;
                    float x=camera.WorldToViewportPoint(w.beds[i].position).x;
                    Label($"{"ABC"[i]}    {distance:0.00} m",x,i==2?.523f:.137f,33,ink);
                }
            }
            Canvas.ForceUpdateCanvases();
            camera.Render();RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,width,height),0,0,false);image.Apply(false);
            Directory.CreateDirectory("work/Review");
            File.WriteAllBytes($"work/Review/{name}.jpg",image.EncodeToJPG(96));
            Debug.Log($"SHOT {name} {width}x{height}");
        }finally{
            if(labels)UnityEngine.Object.DestroyImmediate(labels);
            eye.SetPositionAndRotation(pos,rotation);
            camera.orthographic=ortho;camera.orthographicSize=size;camera.backgroundColor=color;
            camera.targetTexture=before;camera.aspect=aspect;RenderTexture.active=old;
            RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(image);
        }
    }
    static void Move(int station){
        var bed=w.beds[station];
        float side=scenario%2==0?1:-1;
        float distance=Max(1.26f,(station==2?1.84f:1.64f)*scale);
        V eye=bed.position-bed.forward*distance+bed.right*(scenario==0?0:side*.123f);
        eye.y=height;
        camera.transform.position=eye;camera.transform.LookAt(w.Center(station));
        origin=eye+bed.forward*extension+bed.right*(side*.196f)-V.up*.30f;
        Check(g.AtStation(station),"station in view "+station);
        Hold(w.Center(station)+V.up*.39f,false,station==0?.43f:1.48f);
    }
    static void At(V point,bool held=false){
        g.RehearseRay(new Ray(origin,point-origin),held,step);
        if(!g.IsAligning&&(g.Instruction.Contains("左手")||g.Instruction.Contains("摇杆")||
            g.Instruction.Contains("左扳机")||g.Instruction.Contains("按 X")||g.Instruction.Contains("按 Y")))
            throw new InvalidOperationException("Staff controls in guest instructions: "+g.Instruction);
        if(!g.IsAligning&&(g.Instruction.Contains('⑥')||g.Instruction.Contains('⑦')))
            throw new InvalidOperationException("VR_COPY_FAIL placement index in visitor text");
        GardenGlyphs.CheckDisplayed(g.Instruction);
        foreach(var label in captions)GardenGlyphs.CheckDisplayed(label.text);
    }
    static void Hold(V p,bool held,float seconds){
        int frames=CeilToInt(seconds/step);
        for(int i=0;i<frames;i++)At(p,held);
    }
    static void Stroke(V a,V b,float seconds,bool press=true){
        int frames=Max(1,CeilToInt(seconds/step));
        for(int i=1;i<=frames;i++)At(V.Lerp(a,b,i/(float)frames),press);
    }
    static void RainAndSilk(){
        Check(g.Current==Moment.Welcome&&g.RainMask==0&&!g.TitleVisible&&g.SpiritStage==0&&g.Instruction.Contains("叶尖"),"guided welcome");
        Check(g.Instruction.Contains("合奏")&&g.Instruction.Contains("右手柄")&&g.Instruction.Contains("1 号水弦台"),"introduction and first station");
        Capture("A-welcome");
        V tip=w.tips[0].position;
        // A bad sample must not fabricate a sweep or re-engage a held trigger.
        g.RehearseRay(new Ray(origin,-w.beds[0].forward),true,step);
        Check(g.PointerBlocked,"backward ray");
        At(tip,true);
        Check(!g.Dripping&&g.PointerBlocked,"blind interval cannot drag");
        At(tip);
        g.RehearseRay(new Ray(new V(float.NaN,0,0),V.forward),false,step);
        Check(g.PointerBlocked&&g.RainMask==0,"bad sample ignored");
        At(w.Center(0));
        V pad=g.LeafAim(0);
        V offset=origin+Quaternion.AngleAxis(8.5f,w.beds[0].forward)*(tip-origin);
        if(scenario==0)offset=origin+Quaternion.AngleAxis(9.5f,V.up)*(tip-origin);
        At(offset,true);
        Check(g.Magnetized&&V.Distance(g.HitPad,pad)<.001f&&g.BendingLeaf&&!g.Dripping&&!g.TitleVisible,"angular attraction captures the tip");
        Check(g.ReviewTracking(true,true)&&!g.ReviewLeft,"right retains drag");
        Hold(offset,true,.49f);
        Check(g.BendingLeaf&&!g.Dripping&&g.ProcessStrength>.035f,"stationary trigger does not drop rain");
        At(offset);
        Check(!g.BendingLeaf&&!g.Dripping,"release restores leaf");
        for(int i=0;i<2;i++){
            tip=w.tips[i].position;
            Hold(tip,false,.64f);
            Check(!g.Dripping&&g.RainMask==i,"no hover shortcut "+i);
            V cup=w.beds[0].TransformPoint(g.RimAim(i)),partial=V.Lerp(tip,cup,.51f);
            At(tip,true);Stroke(tip,partial,.32f);
            Check(g.BendingLeaf&&g.ProcessStrength>.045f&&Abs(g.LeafTurn(i))<22,"weight and fibre "+i);
            Capture(i==0?"A-leaf":"A-leaf-right");
            Stroke(partial,cup,.31f);At(cup);
            Check(g.Dripping&&!g.BendingLeaf,"magnetic lock survives release "+i);
            for(int j=0;j<CeilToInt(.68f/step)&&g.Dripping;j++)At(cup);
            Check(g.RainMask==(i==0?1:3)&&g.GuidedLeafMask==0,"manual catch "+i);
            if(i==0)Check(g.FirstRainAt<8&&g.SpiritStage==1&&!g.TitleVisible,"impact before title");
        }
        Check(g.Current==Moment.Weave&&g.RainMask==3&&g.TitleVisible,"two cups and late title");
        int first=scenario%2;
        V start=w.beads[first].position,dest=w.beads[first^1].position;
        At(start,true);
        Stroke(start,V.Lerp(start,dest,.34f),.18f);
        Check(g.Pulling&&g.ProcessStrength>.04f,"tactile tension");
        if(scenario==4){
            Check(!g.ReviewTracking(true,false)&&!g.ReviewLeft,"lost right never transfers to left");
            At(dest,true);
            Check(g.PointerBlocked&&!g.Pulling&&g.HapticOutput==Vector2.zero,"lost right drops partial thread");
            Check(g.ReviewTracking(false,true)&&!g.ReviewLeft,"right resumes");
        }
        g.ReviewInterrupt();At(dest,true);At(dest);
        Check(!g.Pulling&&g.StringMask==0&&g.ProcessStrength==0,"tracking loss restores loom");
        start=w.beads[first].position;dest=w.beads[first^1].position;
        var mid=V.Lerp(start,dest,.42f);
        At(start,true);Stroke(start,mid,.22f);At(mid);
        Check(g.Recoiling&&!g.Pulling&&g.StringMask==0,"release and recoil");
        Hold(mid,false,.61f);
        if(scenario==0){
            start=w.beads[first].position;
            var beyond=w.beds[0].TransformPoint(V.Lerp(g.BeadAim(first),g.BeadAim(first^1),.45f)+V.up*.41f);
            At(start,true);Stroke(start,beyond,.31f);
            Check(g.Recoiling&&!g.Pulling&&g.StringMask==0,"lateral overextension breaks the thread");
            At(beyond);Hold(mid,false,.61f);
        }
        start=w.beads[first].position;dest=w.beads[first^1].position;
        var low=V.Lerp(start,dest,.13f);
        var high=V.Lerp(start,dest,.66f);
        At(start,true);Stroke(start,low,.14f);
        float firstTension=g.ProcessStrength;
        Stroke(low,high,.32f);
        Check(g.Pulling&&g.ProcessStrength>firstTension+.068f,"growing tension");
        Capture("A-thread");
        Stroke(high,dest,.19f);At(dest);
        Check(g.StringMask==1&&!g.Pulling,"one connected thread");
        Hold(dest,false,2.04f);
        Check(g.StringMask==1&&g.SpiritStage==1,"no imitation after first thread");
        for(int row=1;row<3;row++){
            int source=row*2+((first+row)%2);
            start=w.beads[source].position;dest=w.beads[source^1].position;
            At(start,true);Stroke(start,dest,.65f);At(dest);
            Hold(dest,false,.45f);
            Check(g.StringMask==(2<<row)-1&&g.GuidedStringMask==0&&!g.Pulling,"manual thread "+row);
        }
        Check(g.Instruction.Contains("风")&&!g.FreeA,"silk wind cue");
        Capture("A-wind-guide");
        var bed=w.beds[0];
        V midPad=g.HarpAim(1),span=V.right*.48f;
        V from=bed.TransformPoint(midPad-span),to=bed.TransformPoint(midPad+span);
        if(scenario%2!=0)(from,to)=(to,from);
        if(scenario==0){
            At(from);Stroke(from,to,.36f,false);
            Check(!g.FreeA&&g.Glissandos==0,"ungated wave cannot complete A");
            V centre=bed.TransformPoint(midPad);
            At(centre,true);Hold(centre,true,3.1f);
            for(int i=0;i<12;i++)At(centre+bed.right*(i%2==0?.04f:-.04f),true);
            Check(!g.FreeA&&g.HarpProgress==0,"neither duration nor small rubbing wakes harp");
            At(centre);
        }
        At(from,true);float begin=g.VisitTime;
        Stroke(from,to,.42f);
        Check(g.FreeA&&g.Glissandos==1&&g.PluckedMask==7&&g.VisitTime-begin<.51f&&
            g.HarpPower>.65f&&g.ProcessStrength>.015f,"single horizontal glide wakes all three strings");
        Capture("A-harp-wind");
        At(to);At(to,true);Stroke(to,from,.39f);At(from);
        Check(g.Glissandos==2,"free return glide");
        int calls=g.RimCalls;
        for(int i=0;i<2;i++){
            V cup=w.beds[0].TransformPoint(g.RimAim(i));
            At(cup,true);At(cup);
        }
        Check(g.RimCalls>=calls+2,"unlocked jars remain playable");
        float expected=(g.adaptivePacing?8:4)*g.BeatLength;
        Hold(w.Center(0),false,expected-g.HarpDwell+2*step);
        Check(g.Current==Moment.Across&&g.HarpDwell>=expected&&g.HarpDwell<expected+step+.002f&&g.SpiritStage==2,
            "first transfer respects return sweep and jar taps");
        if(scenario==0){
            int previousCalls=g.RimCalls;
            V oldRim=w.beds[0].TransformPoint(g.RimAim(1));
            At(oldRim,true);At(oldRim);
            Check(g.RimCalls>previousCalls&&g.Current==Moment.Across,"world-space replay on previous bed");
        }
    }
    static void WindAndFlowers(){
        Check(g.Current==Moment.Wind&&g.Gusts==0&&g.WindMask==0&&g.Instruction.Contains("瓶盖"),"lift cue on entry");
        var bed=w.beds[1];
        for(int i=0;i<6;i++)Check(g.HoodOpen(i)<.05f&&(g.WindGuide(i)>.5f)==(i==0),"closed hood "+i);
        Capture("B-guide");
        if(scenario==0){
            V low=bed.TransformPoint(g.GustAim(1)),down=bed.TransformVector(V.down*.21f);
            At(low,true);Stroke(low,low+down,.21f);At(low+down);
            Check(g.Gusts==0&&g.WindMask==0&&g.VioletMask==0,"downward gesture rejected");
        }
        int pipeMask=0;
        for(int stage=0;stage<6;stage++){
            // Six starts, both hands and two directions, including an unheld flick.
            int lead=(scenario+(scenario%2==0?stage:6-stage))%6;
            int next=0;
            while((pipeMask&(1<<next))!=0)next++;
            Check(g.NextPipe==next&&g.WindGuide(next)>.9f,"first closed pipe highlighted "+stage);
            V a=bed.TransformPoint(g.GustAim(lead)),b=a+bed.TransformVector(V.up*.21f);
            bool press=(scenario+stage)%3!=2;
            g.ReviewInterrupt();At(a);At(a);
            Hold(a,press,.17f);
            Check(g.Gusts==stage,"aim alone cannot open "+stage);
            int ribbons=g.Ribbons;
            Stroke(a,b,press?.24f:.14f,press);At(b);Hold(b,false,.105f);
            Check(g.Ribbons>ribbons&&g.ProcessStrength>.015f&&g.VioletMask==pipeMask,
                "pollen flight before petals "+stage);
            pipeMask|=1<<lead;
            Check(g.Gusts==stage+1&&g.WindZone==lead&&g.FirstBloom==scenario&&g.WindMask==pipeMask,
                "single freely chosen lift "+lead);
            Capture("B-lift-"+(stage+1));
            Hold(b,false,1.41f);
            for(int i=0;i<6;i++)Check((g.HoodOpen(i)>.95f)==((pipeMask&(1<<i))!=0),"hinge pose "+stage+"/"+i);
            Check(g.VioletMask==pipeMask&&g.Landings==stage+1&&g.FreeB==(stage==5)&&
                g.Layer(2)==stage+1&&g.Layer(4)==stage+1,"one aligned bloom and two new voices "+stage);
            Capture("B-bloom-"+(stage+1));
            if(stage==0&&scenario==3){
                var parked=new Ray(origin,b-origin);int before=g.Played[4];
                for(int k=0;k<4800;k++)g.RehearseRay(parked,false,.065f);
                Check(g.Current==Moment.Wind&&g.Gusts==1&&g.Landings==1&&g.Returns==1&&
                    g.Played[4]>before&&g.Loops(4,lead)>0&&g.Age>310,"long dwell across exploration loops");
                float t=g.MusicalTime;
                g.Pause(true);Hold(b,false,.55f);
                Check(g.MusicalTime==t&&AudioListener.pause,"pause freezes transport");
                g.Pause(false);Hold(b,false,.27f);
                Check(g.MusicalTime>t&&!AudioListener.pause&&g.Gusts==1,"resume without extra note");
                Debug.Log("SPATIAL_DWELL seconds=312 pauseResume=ok");
            }
        }
        Check(g.FreeB&&g.VioletMask==63&&g.Landings==6&&g.Instruction.Contains("紫花"),"free flower wave");
        Capture("B-flower-guide");
        int chimes=g.Chimes,samples=g.VioletSamples;
        var violet=w.petals[2].position;
        At(violet,true);At(violet);
        Check(g.Chimes>chimes&&g.VioletSamples>samples,"free violet bell");Capture("B-violet");
        V middle=bed.TransformPoint(new V(0,.48f,.13f));
        V right=bed.TransformVector(V.right*.31f);
        Hold(middle-right,false,.46f);
        Stroke(middle-right,middle+right,.26f,false);
        Check(g.FlowerWaves>0&&g.WaveDirection>0&&g.FlowerLook(0)>.01f&&g.Instruction.Contains("花浪"),"visible signed wave response");
        // The third crest follows the leading corolla by 230 ms.
        Hold(middle+right,false,.20f);
        Check(g.FlowerWave(2)&&g.VioletNod(2)>g.VioletNod(1),"third flower receives the travelling pulse");
        Capture("B-flower-response");
        Hold(middle+right,false,1.57f);
        Check(!g.FlowerWave(2)&&g.FlowerLook(0)<.003f,"flower wave settles");
        Check(g.Current==Moment.Wind&&g.WindDwell>2&&g.Instruction.Contains("紫花"),"instruction remains throughout free play");
        float expected=g.adaptivePacing?4.55f+4*g.BeatLength:7.5f;
        Hold(middle+right,false,expected-g.WindDwell+2*step);
        Check(g.Current==Moment.Crossing&&g.WindDwell>=expected&&g.WindDwell<expected+step+.002f&&g.SpiritStage==3,
            "second transfer respects flower taps and waves");
    }
    static V Jaw(int i)=>w.traps[i].position+w.beds[2].TransformVector(V.up*.049f);
    static void BeatAndWave(){
        Check(g.Current==Moment.Beat,"beat entry");
        for(int i=0;i<8;i++){
            V point=Jaw(i);
            V pad=g.ReviewArcAim(new Ray(origin,point-origin));
            Check(V.Distance(pad,g.TrapAim(i))<.002f,"arc projection "+i);
            if(i>0)Check(pad.x-g.TrapAim(i-1).x>.125f,"distinct pads "+i);
        }
        V park=w.Center(2)+V.up*.46f*scale;
        Check(g.RhythmReady&&g.TrapTime<1&&g.Strokes==0&&g.TargetTrap==3&&g.Instruction.Contains("光虫"),
            "light bug ready in first second");
        Capture("C-bug");
        int first=scenario%2==0?0:7,dir=first==0?1:-1;
        At(Jaw(3),first==0);
        Check(g.Strokes==1&&g.AwakeTraps==8&&g.TargetTrap==4&&g.RhythmLevel==1,
            "first contact catches immediately");
        Hold(Jaw(3),false,.12f);
        Check(g.Strokes==1&&g.SpiritPoint.y>Jaw(3).y+.07f,"bug dodges the closing jaw");
        Capture("C-dodge");
        At(Jaw(4),first==7);
        Check(g.Strokes==2&&g.SideReady&&g.SideHits==0&&g.AwakeTraps==24,
            "two central jaws on beats one and three");
        Hold(Jaw(4),false,.34f);Capture("C-central");
        int near=dir>0?2:5,far=dir>0?1:6;
        At(Jaw(near),true);At(Jaw(near));
        Check(g.SideHits==1&&g.RhythmLevel==2,"first flank joins");
        Hold(Jaw(near),false,.15f);
        Check(g.SideHits==1,"linger does not retrigger flank");
        Stroke(Jaw(near),Jaw(far),.16f,false);
        Check(g.SideHits==2&&g.SideReady,"adjacent flank by unpressed sweep");
        Capture("C-flanks");
        At(Jaw(7-far),true);At(Jaw(7-far));
        Check(g.SideHits==3&&g.ArcReady&&g.Charged==0&&g.Instruction.Contains("八株"),"three distinct flanks unlock the arc");
        Hold(park,false,.35f);Check(g.BugLap,"three successful flanks start a visible lap");Capture("C-arc");
        At(Jaw(3),true);At(Jaw(3));
        Check(g.Charged==0,"arc must start from an end");
        At(Jaw(first),true);
        for(int j=1;j<=3;j++)Stroke(Jaw(first+(j-1)*dir),Jaw(first+j*dir),.13f);
        int saved=g.Charged;
        Check(saved==4,"ordered first half");
        Capture("C-chase");
        if(scenario%3!=2){
            At(Jaw(first+3*dir));
            g.ReviewInterrupt();At(Jaw(7-first),true);At(Jaw(7-first));
            Check(g.Charged==saved&&g.WaveClaps==0,"preserve charge across interruption");
            int next=g.NextCharge;At(Jaw(next),true);
            for(int i=next;i!=7-first;i+=dir)Stroke(Jaw(i),Jaw(i+dir),.13f);
        }else{
            for(int j=4;j<=7;j++)Stroke(Jaw(first+(j-1)*dir),Jaw(first+j*dir),.085f);
        }
        Check(g.Charged==8&&g.AwakeTraps==255&&g.RhythmLevel==3&&g.ClimaxAge>=0&&
            g.FillDuration>=4*g.BeatLength-.02f&&g.FillDuration<=8*g.BeatLength+.25f,
            "charged sweep schedules a complete last bar");
        float remaining=g.FillLeft;
        int claps=g.WaveClaps,budget=CeilToInt(10/step);
        bool lit=false,gathering=false;
        bool reverse=false;
        while(g.Current==Moment.Beat&&budget-->0){
            At(park);
            Check(g.FillLeft<=remaining+.001f,"DSP fill moves forward");
            remaining=g.FillLeft;
            reverse|=g.Rewinding;
            if(!gathering&&g.FillLeft<.57f*g.FillDuration){
                Capture("C-particle-inflow");gathering=true;
            }
            if(!lit&&g.FillLeft<.12f*g.FillDuration){
                Check(g.LightOrbVisible&&!g.OnStage,"particles complete a luminous sphere");
                Capture("C-orb");lit=true;
            }
            if(g.WaveClaps==claps)continue;
            Check(g.WaveClaps==claps+1&&g.LastWaveTrap==first+claps*dir,"fill order "+claps);
            claps=g.WaveClaps;
            if(claps==4)Capture("C-wave");
        }
        Check(g.Current==Moment.Concert&&claps==8&&reverse,"eight-clap fill into the first downbeat");
    }

    static void Concert(){
        bool spectator=scenario%2!=0;
        V park=g.ReviewConductWorld(V.zero);
        void Until(float target){
            int limit=1300;
            while(g.Current==Moment.Concert&&g.MusicalTime<target&&limit-->0){
                Ray ray=spectator?default:new Ray(origin,park-origin);
                g.RehearseRay(ray,false,.065f);
            }
            Check(limit>=0,"recording advances to "+target);
        }
        Until(RainGarden.ConcertStart+.60f);
        Check(g.OnStage&&g.LightOrbVisible&&V.Distance(g.LightOrbOrigin,g.DancerChest.position)<.26f,
            "sylph inside the orb");
        Capture("D-inside-orb");
        Until(RainGarden.ConcertStart+1.16f);Capture("D-orb-release");
        Until(RainGarden.ConcertStart+2.08f);
        Check(!g.LightOrbVisible&&g.OnStage,"sphere clears before solo");
        if(!spectator){
            Until(233);
            Stroke(park,park+camera.transform.up*.13f,.18f,false);
            Check(g.ConductGlow>.9f&&g.InvitationMask==0,"response outside windows");
            Until(237);
            Check(g.ConductGlow<.005f,"three-second fade");
            for(int i=0;i<3;i++){
                float invite=RainGarden.InvitationAt(i);
                Until(invite-.31f);
                V axis=(i==1?V.right:V.up)*.107f;
                V a=g.ReviewConductWorld(-axis),b=g.ReviewConductWorld(axis);
                At(a);Stroke(a,b,.34f,false);
                Check((g.InvitationMask&(1<<i))!=0,"invitation "+i);
                if(i==1)Capture("D-conduct");
            }
        }
        Until(RainGarden.ConcertEnd);
        Check(g.Current==Moment.Farewell&&g.Standby&&g.DropReturned&&!g.OnStage&&
              g.ConcertEvents==56+g.CodaMap.beats.Length&&g.Responses==g.ConcertEvents&&g.Played[5]==g.Responses,
            "uninterrupted recording and return");
        Check(g.InvitationMask==(spectator?0:7),"spectator and active masks");
        Check(g.ContactMask==15,"four eye contacts mask="+g.ContactMask);
        Check(g.ReturnClock>=55.5&&g.ReturnClock<55.5651&&g.ReturnError<.0001f,"return meets the wand on first due frame");
        Debug.Log($"SPATIAL_CONCERT active={!spectator} contacts={g.ContactMask} invitations={g.InvitationMask} returned={g.DropReturned}");
    }
    static void Replay(){
        At(w.Center(2));At(w.Center(2),true);At(w.Center(2));
        Hold(w.Center(2),false,1.50f);
        foreach(string text in new[]{"雨 落 之 后","感谢你与花园合奏","宁波植物园 · 食虫植物馆"}){
            Check(Array.Exists(captions,line=>line.isActiveAndEnabled&&line.text==text),"farewell typography "+text);
            GardenGlyphs.CheckDisplayed(text);
        }
        Capture("D-farewell");
        Check(g.Current==Moment.Farewell&&g.Standby&&!g.NeedsHelp,"trigger cannot replay the show");
        Check(!g.ReviewStaff(true,true,.23f)&&!g.ReviewStaff(true,false,.1f)&&g.Standby,"short Y ignored");
        for(int k=0;k<24;k++)Check(!g.ReviewStaff(true,true,.10f),"no early reset");
        Check(g.ReviewStaff(true,true,.11f),"staff long press");
        Check(!g.ReviewStaff(true,true,2.6f),"one reset per press");
        g.ReviewStaff(true,false,.05f);
        Check(g.Current==Moment.Welcome&&!g.Standby&&g.Landings==0&&g.Strokes==0&&g.WaveClaps==0&&
            g.InvitationMask==0&&g.ContactMask==0&&!g.DropReturned&&g.StringMask==0&&g.RainMask==0&&
            g.VioletMask==0&&g.WindMask==0&&g.AwakeTraps==0,"clean spatial replay");
        Debug.Log("SPATIAL_REPLAY trigger=locked short=ignored staff=reset");
    }
    // A caption can be present and pass all glyph checks while its dark
    // backing fails to draw on passthrough. Check the rendered pixels under
    // each line, using the eye's actual projection and the live font metrics.
    static void VisitorChecks(){
        // Replay deliberate and incidental strokes through the real XR projection.
        foreach(int rate in new[]{30,72,120}){
            step=1f/rate;height=1.58f;scale=1;extension=.39f;shoot=rate==72;
            foreach(var bed in w.beds)bed.localScale=V.one;
            g.BeginPointerReview(true);g.ReviewChapter(0);Move(0);
            var eye=camera.transform;
            eye.forward=-eye.forward;
            At(w.Center(0));
            Check(g.Instruction.Contains("合奏")&&g.Instruction.Contains("1 号水弦台"),"orient from opposite direction");
            foreach(int sign in new[]{1,-1}){
                g.ReviewChapter(1);Move(1);
                var bed=w.beds[1];
                V Pipe(int i)=>bed.TransformPoint(g.GustAim(i));
                V pick=bed.TransformVector(V.up*.195f);
                void Open(int i){
                    var a=Pipe(i);Hold(a,false,.14f);At(a,true);Stroke(a,a+pick,.19f);At(a+pick);
                }
                Open(1);Open(4);
                V start=Pipe(sign>0?0:5),end=Pipe(sign>0?5:0);
                start.y=end.y=Pipe(2).y;
                Hold(start,false,.2f);At(start,true);Stroke(start,end,.55f);At(end);
                Check(g.Gusts==2,"sideways motion cannot open a hood");
                Open(2);
                Check(g.Gusts==3&&g.Instruction.Contains("瓶盖")&&!g.Instruction.Contains("连开"),"third pipe keeps individual controls");
                Hold(start,false,.2f);Stroke(start,end,.38f,false);Stroke(end,start,.32f,false);
                At(start,true);Stroke(start,end,.48f);At(end);
                Check(g.Gusts==3&&g.WindMask==22,"a held sweep across all six must leave the last three closed");
                Hold(end,false,1.2f);
                V flower(int j)=>w.petals[j].position;
                int a=sign>0?1:4,b=5-a;
                Hold(flower(a),false,.24f);Stroke(flower(a),flower(b),.33f,false);
                Check(g.Gusts==3&&g.WindMask==22&&g.WaveDirection==sign&&g.VioletNod(a)<g.VioletNod(b),
                    "wind reaches only open flowers in hand order");
                Open(0);Open(5);Open(3);
                Check(g.Gusts==6&&!g.FreeB&&g.Instruction.Contains("绽放"),"visible bloom transition");
                Hold(end,false,1.52f);
                Check(g.FreeB&&g.Landings==6&&g.Instruction.Contains("紫花")&&g.FlowerWaves==0,"clear invitation");
                Hold(end,false,3.6f);
                Check(g.FreeB&&g.Instruction.Contains("亮点")&&g.FlowerWaves==0,"idle guidance does not claim success");
                a=sign>0?0:5;b=5-a;
                Hold(flower(a),false,.35f);Stroke(flower(a),flower(b),.40f,false);
                Check(g.WaveDirection==sign&&g.FlowerWaves==1&&g.Instruction.Contains(sign>0?"向右":"向左"),
                    "deliberate sweep receives matching response");
                Check(g.VioletNod(b)-g.VioletNod(a)>.54f&&g.Chimes>=3,"spaced flower responses and feedback");
                if(sign>0)Capture("B-manual-wave");
                Hold(end,false,1.4f);
                Hold(end,false,4.55f+4*g.BeatLength-g.WindDwell-.71f);
                Check(g.Instruction.Contains("捕蝇草"),"transition preview");
            }
            g.ReviewChapter(2);Move(2);
            var jaw=Jaw(3);
            var edge=jaw+w.beds[2].TransformVector(new V(0,.166f,0));
            var across=w.beds[2].TransformVector(new V(.155f,0,0));
            Hold(edge-across,false,.30f);Stroke(edge-across,edge+across,.24f,false);
            Check(g.Strokes==0&&g.MissedJaw==3&&g.AwakeTraps==0,"graze plays a miss without credit");
            Capture("C-graze");
            At(jaw,true);Check(g.Strokes==1,"miss does not lock out actual touch");
            g.BeginPointerReview(false);
            Debug.Log($"VISITOR_PASS rate={rate} intro=1 individualLifts=1 flowerWaves=both graze=1");
        }
    }
    static void CaptionCoverage(Texture2D image,string shot,int eye){
        void Inspect(string role){
            Text line=Array.Find(captions,t=>t.name==role&&t.isActiveAndEnabled);
            Check(line&&line.text.Length>0,"visible caption "+shot+"/"+role);
            float x=line.preferredWidth*.46f,y=line.fontSize*.55f;
            V Project(float u,float v)=>camera.WorldToScreenPoint(line.rectTransform.TransformPoint(new V(u,v,0)));
            V lo=Project(-x,-y),hi=Project(x,y);
            int left=CeilToInt(lo.x),right=FloorToInt(hi.x),bottom=CeilToInt(lo.y),top=FloorToInt(hi.y);
            Check(lo.z>0&&left>=0&&bottom>=0&&right<=image.width&&top<=image.height&&
                right-left>=48&&top-bottom>=12,"caption within eye "+shot+"/"+role);
            int pixels=(right-left)*(top-bottom),covered=0,dark=0,bright=0;
            var data=image.GetRawTextureData<Color32>();
            for(int j=bottom;j<top;j++)for(int i=left;i<right;i++){
                var px=data[j*image.width+i];
                if(px.a>=160)covered++;
                int luma=(54*px.r+183*px.g+19*px.b)>>8;
                if(luma<145)dark++;
                if(luma>190)bright++;
            }
            string result=$"shot={shot} eye={eye} role={role} pixels={pixels} covered={covered} dark={dark} bright={bright}";
            if(eye!=0)Check(covered>=pixels*.90f,"caption alpha "+result);
            else Check(dark>=pixels*.42f&&bright>=pixels*.035f,"caption against light "+result);
            Debug.Log("UI_PLATE_PASS "+result);
        }
        if(shot=="A-thread")Inspect("片名");
        else if(shot is "A-wind-guide" or "B-guide" or "B-flower-guide" or "C-central" or "C-arc")Inspect("题字");
        else if(shot=="D-farewell"){Inspect("片名");Inspect("谢幕");Inspect("场馆");}
    }
    static void Capture(string name){
        if(!shoot)return;
        Canvas.ForceUpdateCanvases();
        const int width=1440,height=1152;
        var image=new Texture2D(width,height,TextureFormat.RGBA32,false);
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var old=RenderTexture.active;var previous=camera.targetTexture;
        var before=camera.transform.position;float aspect=camera.aspect;
        try{
            camera.targetTexture=rt;camera.aspect=width/(float)height;
            int coverage=0;
            foreach(int view in new[]{-1,1,0}){
                camera.transform.position=before+camera.transform.right*(view*.032f);
                camera.backgroundColor=view==0?new Color32(216,226,215,255):Color.clear;
                camera.Render();RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,width,height),0,0,false);image.Apply(false);
                CaptionCoverage(image,name,view);
                int solid=0,clear=0,partial=0,errors=0;
                foreach(var pixel in image.GetRawTextureData<Color32>()){
                    if(pixel.a>248)solid++;else if(pixel.a<5)clear++;else partial++;
                    if(pixel.r>249&&pixel.g<7&&pixel.b>249)errors++;
                }
                Check(errors<16,"no error-shader pixels "+name);
                if(view!=0){
                    Check(solid>2800&&partial>1400&&clear>80000,"coverage "+name);
                    if(coverage!=0)Check(Abs(coverage-solid)<.18f*Max(coverage,solid),"balance "+name);
                    coverage=solid;
                    File.WriteAllBytes(Path.Combine(dir,name+(view<0?"-L.png":"-R.png")),image.EncodeToPNG());
                    Debug.Log($"SPATIAL_PAIR {name} eye={view} solid={solid} clear={clear} edge={partial}");
                }else File.WriteAllBytes(Path.Combine(dir,name+"-bright.jpg"),image.EncodeToJPG(95));
            }
        }finally{
            camera.transform.position=before;camera.targetTexture=previous;camera.aspect=aspect;
            RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(image);
        }
    }
}
}
