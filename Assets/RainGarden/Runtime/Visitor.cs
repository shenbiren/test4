using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Hand=OVRInput.Controller;
using static Ningbo.Rain.Dew;
namespace Ningbo.Rain {
public enum HapticKind { Tap, Drop, StringPluck, WindBrush, Charge, TrapSnap, Petal }
public sealed partial class RainGarden {
    Ray pointer;
    bool wasDown,manualXR,aligning,trackingLost,latched;
    bool wasR,wasP;
    bool controllerAway,anchorsSuspended;
    float placementNotice;
    string localOnlyHint;
    int placementIndex;
    readonly int[] placeOrder={0,1,2};
    Hand side=Hand.RTouch;
    float mouseRate,staffHold;
    Placement.Layout restoredLayout;
    bool restoring,restoreStarted,hasLayout;
    float restoreWait;
    UnityEngine.InputSystem.XR.XRController aimDevice;
    QuaternionControl aimRotation;
    Vector3Control aimPosition;
    float hapticTime,hapticStrength;
    HapticKind hapticKind;
    Hand staffHand;
    bool insideC;
    readonly Placement[] places=new Placement[3];
    
    // User mode is the only startup path. Edits remain a draft until bed 3 is confirmed.
    Placement.Layout editBackup;
    bool editWaitRelease,editPressed,editWriteError;
    float editHeld;
    Transform LayoutSpace=>xr?headset.trackingSpace:w.transform;
    [Tooltip("在支持持久锚点的头显上额外保存空间锚点。离线展厅默认只保存场地坐标。")]
    public bool persistSpatialAnchors;
    bool dragging,triggerArmed,stickArmed,editConfirmed,checkingSave;
    float grabRange,yawOffset,saveCheckUntil,largestShift;
    int lastRange=-1,lastYaw=-999;
    Placement.Layout committed;
    const float NearRange=.45f,FarRange=5f;
    static readonly Color FrameBlue=new Color(.12f,.70f,1f);
    const string arcHint="短按 X 下一台　·　Y 预览默认布局";
    int lastBed=-1,lastHeight,lastStatus=-1,lastDirection=-1;
    string placementHint,controlsHint,directionHint;
    void InitPlatform(){
        var manager=XRGeneralSettings.Instance?.Manager;
        if(Application.isEditor&&questLink&&manager&&!manager.activeLoader){
            manager.InitializeLoaderSync();
            if(manager.activeLoader){manager.StartSubsystems();manualXR=true;}
        }
        xr=manager&&manager.activeLoader&&(questLink||!Application.isEditor);
        monitor.gameObject.SetActive(!xr);headset.gameObject.SetActive(xr);w.pavilion.gameObject.SetActive(!xr);
        if(!xr){
            yaw=eye.eulerAngles.y;pitch=DeltaAngle(0,eye.eulerAngles.x);
            if(questLink)Debug.LogWarning("Quest Link 尚未就绪，已转入桌面预览。");
            return;
        }
        eye=headset.centerEyeAnchor;
        ConfigureHeadset();
        for(int i=0;i<3;i++)places[i]=new Placement(w.beds[i]);
        restoredLayout=Placement.Layout.Read();
        restoring=true;
        foreach(var bed in w.beds)bed.gameObject.SetActive(false);
        if(OVRManager.display!=null)OVRManager.display.RecenteredPose+=Recenter;
    }
    void Recenter(){
        if(!xr)return;
        InvalidateScan();
        if(aligning)InterruptEdit();else foreach(var place in places)place?.Sync();
        framed=hadHand=false;handSpeed=handDelta=V.zero;
        latched=wasDown=true;staffHold=0;trailCount=0;ResetController();
        titles.ResetFollow();
        frameStats?.Reset();
    }
    enum StaffAction { None,Align,Reset,Next }
    StaffAction staffAction;
    bool staffFired;
    [Tooltip("现场默认关闭。开启后左手握住侧键与 X+Y 2.5 秒可排练下一段。")]
    public bool staffRehearsal;
    bool StaffRequest(Hand held,float step,StaffAction action=StaffAction.Align){
        if(held!=Hand.LTouch)held=Hand.None;
        if(held==Hand.None||held!=staffHand||staffAction!=action)staffHold=0;
        if(held==Hand.None)staffFired=false;
        staffHand=held;staffAction=action;
        if(held==Hand.None||staffFired)return false;
        staffHold+=step;
        if(staffHold+.00001f<2.5f)return false;
        staffFired=true;staffHold=0;return true;
    }
    // Management is independent of the visitor ray. A missing right hand
    // cannot prevent the attendant from resetting or entering calibration.
    bool StaffControls(bool left,float step){
        bool x=left&&OVRInput.Get(OVRInput.Button.One,Hand.LTouch);
        bool y=left&&OVRInput.Get(OVRInput.Button.Two,Hand.LTouch);
        bool next=staffRehearsal&&x&&y&&OVRInput.Get(OVRInput.Button.PrimaryHandTrigger,Hand.LTouch);
        var action=next?StaffAction.Next:x==y?StaffAction.None:x?StaffAction.Align:StaffAction.Reset;
        if(!StaffRequest(action==StaffAction.None?Hand.None:Hand.LTouch,step,action))return false;
        ResetController();
        if(action==StaffAction.Next)Chapter(phase>=Moment.Concert?0:area+1);
        else Restart();
        latched=wasDown=true;
        if(action==StaffAction.Align){
            if(wallRecord!=null&&!wallLocated)BeginScan(true);else BeginEdit();
        }
        return true;
    }
    void OnDisable(){CloseReader();weather.Clear();StopHaptic();InterruptPointer();frameStats?.Reset();}
    void OnApplicationPause(bool suspended){
        if(!xr||!suspended)return;
        InvalidateScan();weather.Clear();
        if(aligning)InterruptEdit();
        ResetController();trackingLost=true;AudioListener.pause=true;staffHold=0;
        latched=wasDown=true;SuspendBeat();framed=false;titles.ResetFollow();frameStats?.Reset();
    }
    void StopPlatform(){
        CloseReader();if(!xr)return;
        if(OVRManager.display!=null)OVRManager.display.RecenteredPose-=Recenter;
        OVRInput.SetControllerVibration(0,0,side);
        foreach(var p in places)p?.Detach();
        if(manualXR){
            var m=XRGeneralSettings.Instance.Manager;
            m.StopSubsystems();m.DeinitializeLoader();
        }
    }
    // Normalized frequency and amplitude. The two impulses are evaluated
    // on the XR input tick, with no delayed callbacks on a previous hand.
    static Vector2 Envelope(HapticKind kind,float elapsed){
        if(kind==HapticKind.Drop){
            float u=elapsed-.12f;
            if(u>=.14f)return Vector2.zero;
            return u<0?new Vector2(.55f,1-Ease(.006f,.060f,elapsed)):
                new Vector2(.17f,.55f*(1-Ease(0,.14f,u)));
        }
        var (length,frequency,tail,second)=kind switch{
            HapticKind.Petal=>(.036f,1f,.81f,.47f),
            HapticKind.StringPluck=>(.115f,1f,.72f,.49f),
            HapticKind.WindBrush=>(.184f,.29f,.09f,.48f),
            HapticKind.Charge=>(.096f,.92f,.28f,.55f),
            HapticKind.TrapSnap=>(.086f,.8f,.63f,.81f),
            _=>(.044f,.68f,.44f,.22f)
        };
        float t=elapsed/length;
        if(t>=1)return Vector2.zero;
        float split=kind==HapticKind.TrapSnap?.55f:.39f;
        float amp=t<split?1-Ease(.12f,kind==HapticKind.TrapSnap?.33f:split,t):
            second*(1-Ease(split,1,t));
        if(kind==HapticKind.WindBrush)
            amp=(.2f+.8f*Ease(0,.22f,t))*(1-Ease(.22f,1,t))*(1-.19f*Sin(PI*2*t));
        if(kind==HapticKind.StringPluck)amp*=.81f+.19f*Cos(t*PI*8);
        return new Vector2(Lerp(frequency,tail,t),Clamp01(amp));
    }
    float processFrequency,processRequest;
    public float ProcessStrength{get;private set;}
    public Vector2 HapticOutput{get;private set;}
    void ProcessHaptic(float frequency,float strength){
        if(strength<=processRequest||blocked||!hadHand)return;
        processFrequency=Clamp01(frequency);processRequest=Clamp01(strength);
    }
    void Haptic(float intensity)=>Haptic(HapticKind.Tap,intensity);
    void Haptic(HapticKind kind,float intensity){
        if(controllerAway||trackingLost||anchorsSuspended||paused||blocked&&!aligning)return;
#if UNITY_EDITOR
        LastHaptic=kind;
#endif
        if(hapticStrength>0&&Envelope(hapticKind,hapticTime).y*hapticStrength>intensity)return;
        hapticKind=kind;hapticTime=0;hapticStrength=Clamp01(intensity);
        UpdateHaptic(0);
    }
    void UpdateHaptic(float step){
        var hit=hapticStrength>0?Envelope(hapticKind,hapticTime):Vector2.zero;
        if(hit.x==0)hapticStrength=0;
        float impulse=hit.y*hapticStrength;
        ProcessStrength=Lerp(ProcessStrength,processRequest,1-Exp(-step*72));
        if(ProcessStrength<.001f)ProcessStrength=0;
        float bed=ProcessStrength*(1-impulse);
        float strength=Clamp01(impulse+bed);
        float freq=(hit.x*impulse+processFrequency*bed)/Max(.001f,strength);
        if(xr&&(strength>0||HapticOutput.y>0))OVRInput.SetControllerVibration(freq,strength,side);
        HapticOutput=new Vector2(freq,strength);
    }
    void StopHaptic(){
        if(xr&&HapticOutput.y>0)OVRInput.SetControllerVibration(0,0,side);
        hapticStrength=processRequest=ProcessStrength=0;HapticOutput=Vector2.zero;
    }
    void ResetController(){
        StopHaptic();handSpeed=handDelta=V.zero;
        InterruptPointer();
    }
    bool TrackControllers(bool left,bool right){
        var required=aligning?Hand.LTouch:Hand.RTouch;
        if(required!=side){
            ResetController();side=required;
            wasDown=true;latched=!aligning;
        }
        controllerAway=aligning?!left:!right;
        if(!controllerAway)return true;
        if(aligning)InterruptEdit();
        ResetController();latched=wasDown=true;
        if(phase==Moment.Beat)SuspendBeat();
        return false;
    }
#if UNITY_EDITOR
    public HapticKind LastHaptic{get;private set;}
    public static Vector2 SampleHaptic(HapticKind kind,float at)=>Envelope(kind,at);
    public bool ReviewTracking(bool left,bool right)=>TrackControllers(left,right);
    public bool ReviewLeft=>side==Hand.LTouch;
    public bool ReviewRightRequest(bool reset,float step)=>StaffRequest(Hand.RTouch,step,reset?StaffAction.Reset:StaffAction.Align);
#endif

    // Do not expose partly localized layouts, or wait for a left controller on startup.
    void RestoreLayout(float step){
        var layout=restoredLayout;
        if(layout==null){UseDefaultLayout();return;}
        if(!restoreStarted){
            restoreStarted=true;
            if(!layout.HasWall&&layout.Anchored)for(int i=0;i<3;i++)places[i].Find(new System.Guid(layout.ids[i]),layout.widths[i]);
        }
        int located=0;bool pending=false,failed=false;
        foreach(var p in places){
            if(p.Searching||p.Missing)pending=true;
            else if(p.Saved){p.Sync();located++;}
            else failed=true;
        }
        restoreWait+=step;
        if(pending&&!failed&&restoreWait<7){
            titles.Align(eye,"正在恢复展位定位","正在查找本地锚点",step);
            return;
        }
        string source;
        if(located==3){
            source="anchors";
            var updated=Placement.Layout.Capture(w.beds,headset.trackingSpace);
            updated.ids=layout.ids;updated.Write();
        }else{
            foreach(var p in places)p.Detach();
            if(!layout.Valid){
                UseDefaultLayout();return;
            }
            layout.Restore(w.beds,LayoutSpace);
            source="stage";
        }
        restoring=false;restoredLayout=null;hasLayout=true;
        foreach(var bed in w.beds)bed.gameObject.SetActive(true);
        EnterExperience();
        if(xr)Debug.Log($"RAIN_LAYOUT restored={source} beds=3 origin={OVRPlugin.GetTrackingOriginType()}");
        StartupScan(layout);
    }
    void UseDefaultLayout(){
        HallPlan.StandardArc(w,eye,xr?headset.trackingSpace.position.y:0);
        restoring=false;restoredLayout=null;hasLayout=true;
        EnterExperience();
        if(xr)Debug.Log("RAIN_LAYOUT default=user beds=3");
        StartupScan(null);
    }
    void BeginEdit(){
        checkingSave=false;committed=null;
        editBackup=Placement.Layout.Capture(w.beds,LayoutSpace);
        editWaitRelease=true;editPressed=editWriteError=false;editHeld=0;
        anchorsSuspended=false;placementNotice=0;localOnlyHint=null;frameStats?.Reset();
        AudioListener.pause=paused;
#if UNITY_EDITOR
        ReviewAnchorMask=0;
#endif
        BeginAlign(0);
        if(xr)Debug.Log("RAIN_LAYOUT mode=edit");
    }
    void InterruptEdit(){
        dragging=triggerArmed=stickArmed=editPressed=false;
        editWaitRelease=true;editHeld=0;
    }
    void BeginAlign(int k){
        weather.Clear();aligning=true;placementIndex=k;latched=false;
        editWriteError=editConfirmed=false;lastStatus=-1;lastBed=-1;
        dragging=triggerArmed=stickArmed=false;
        grabRange=0;yawOffset=0;
        // Every other bed remains exactly where the operator left it.
        foreach(var bed in w.beds)bed.gameObject.SetActive(true);
        wasDown=true;
    }
    void CancelEdit(){
        if(!aligning||editBackup==null)return;
        if(wallRecord==null)wallLocated=false;
        editBackup.Restore(w.beds,LayoutSpace);
        foreach(var bed in w.beds)bed.gameObject.SetActive(true);
        EnterExperience();
        if(xr)Debug.Log("RAIN_LAYOUT edit=cancelled");
    }
    // A tap is accepted only after release. A long press can never save.
    bool EditButtons(bool x,bool yDown,float step,out bool confirm){
        confirm=false;
        if(editWaitRelease){
            if(!x)editWaitRelease=false;
            return false;
        }
        if(x){
            if(!editPressed)editConfirmed=!dragging&&triggerArmed;
            editPressed=true;editHeld+=step;
            if(editHeld+.00001f>=2.5f){CancelEdit();return true;}
        }else if(editPressed){
            editPressed=false;editHeld=0;confirm=editConfirmed;editConfirmed=false;
        }else if(yDown&&triggerArmed&&!dragging){
            if(placementIndex==0)TryStandardArc();
            else BeginAlign(placementIndex-1);
            Haptic(.18f);return true;
        }
        return false;
    }
    void FinishAlignment(){
        // Capture all three frozen transforms before switching hands or chapters.
        var layout=Placement.Layout.Capture(w.beds,LayoutSpace);
        if(xr){
            var previous=persistSpatialAnchors&&!wallLocated?Placement.Layout.Read():null;
            if((wallRecord!=null&&!wallLocated)||(wallLocated&&!layout.Bind(liveWall))||!layout.Write()){editWriteError=true;lastStatus=-1;return;}
            foreach(var place in places)place.Detach();
            Debug.Log($"RAIN_LAYOUT saved=stage beds=3 origin={OVRPlugin.GetTrackingOriginType()}");
            if(wallLocated){wallRecord=layout;Debug.Log("RAIN_QR saved=BGQR-LAB-01 beds=3");}
            else if(persistSpatialAnchors)Placement.Store(places,layout,previous);
        }
#if UNITY_EDITOR
        else ReviewAnchorMask=7;
#endif
        hasLayout=true;
        EnterExperience();
        committed=layout;
        saveCheckUntil=time+4;largestShift=0;
        checkingSave=true;
        VerifyCommit();
        Haptic(.27f);
    }
    // Check the actual roots relative to the same tracking origin. No hand or head pose is reapplied.
    void VerifyCommit(){
        if(!checkingSave||committed==null)return;
        for(int i=0;i<3;i++){
            var bed=w.beds[i];
            float delta=V.Distance(LayoutSpace.InverseTransformPoint(bed.position),committed.positions[i]);
            largestShift=Max(largestShift,delta);
            if(delta>.0005f||
                Quaternion.Angle(Quaternion.Inverse(LayoutSpace.rotation)*bed.rotation,committed.rotations[i])>.08f||
                V.Distance(bed.localScale,V.one*committed.widths[i])>.0001f){
                if(!persistSpatialAnchors||wallLocated){
                    committed.Restore(w.beds,LayoutSpace);
                    Debug.LogWarning("RAIN_LAYOUT corrected_unexpected_transform");
                }
                break;
            }
        }
        if(time>=saveCheckUntil){
            checkingSave=false;
            if(xr&&logQuestFrames)Debug.Log($"RAIN_LAYOUT handoff=checked beds=3 maxShiftMm={largestShift*1000:F2}");
        }
    }
    void EnterExperience(){
        editBackup=null;editPressed=editWaitRelease=false;editHeld=0;
        dragging=false;aligning=false;latched=wasDown=true;
        staffFired=true;staffHold=0;
        titles.EndAlignment();Restart();
    }
    void PlacementMessage(string message){
        placementNotice=time+3.8f;localOnlyHint=message;
    }
    bool TryStandardArc(){
        if(!aligning||placementIndex!=0)return false;
        HallPlan.StandardArc(w,eye,xr?headset.trackingSpace.position.y:0);
        hasLayout=true;BeginAlign(0);
        return true;
    }
    // Signed stick deflection with a quiet centre and slower fine adjustment.
    static float StickDrive(float v){
        float u=InverseLerp(.20f,1,Abs(v));return Sign(v)*u*(.40f+.60f*u);
    }
    float PickupRange(Transform bed){
        float d=V.Distance(pointer.origin,bed.position);
        if(d>=NearRange&&d<=FarRange&&(d<=2.6f||V.Angle(bed.position-pointer.origin,pointer.direction)<12))return d;
        return placementIndex==2?1.75f:1.5f;
    }
    V AimForward(){
        V f=V.ProjectOnPlane(pointer.direction,V.up);
        if(f.sqrMagnitude<.001f)f=V.ProjectOnPlane(eye.forward,V.up);
        if(f.sqrMagnitude<.001f)f=V.Cross(eye.right,V.up);
        return f.normalized;
    }
    void EditMotion(Transform bed,float step,bool trigger,Vector2 joy){
        bool released=dragging&&!trigger;
        if(!trigger){triggerArmed=true;dragging=false;}
        if(joy.sqrMagnitude<.04f)stickArmed=true;
        if(released){
            // Do not consume a controller sample taken while releasing the trigger.
            stickArmed=joy.sqrMagnitude<.04f;
            Haptic(.21f);
            if(xr&&logQuestFrames)Debug.Log($"RAIN_LAYOUT drop={placementIndex+1}");
            return;
        }
        if(editWaitRelease||editPressed||!triggerArmed)return;
        float push=stickArmed?StickDrive(joy.y)*step*1.25f:0;
        float turn=stickArmed?StickDrive(joy.x)*step*90f:0;
        if(trigger){
            if(!dragging){
                grabRange=PickupRange(bed);
                V toward=bed.position-pointer.origin;
                // A close re-grab keeps the previous rotation. Bringing a remote bed
                // back to the hand's ray starts it facing the operator.
                yawOffset=V.Angle(toward,pointer.direction)<12f?
                    V.SignedAngle(AimForward(),V.ProjectOnPlane(bed.forward,V.up),V.up):0;
                dragging=true;Haptic(.12f);
            }
            grabRange=Clamp(grabRange+push,NearRange,FarRange);
            yawOffset+=turn;
            V origin=pointer.GetPoint(grabRange);
            Quaternion facing=Quaternion.AngleAxis(yawOffset,V.up)*Quaternion.LookRotation(AimForward(),V.up);
            bed.SetPositionAndRotation(origin,facing);
        }else{
            // Fine changes on a stationary bed never reproject it onto the current ray.
            if(push!=0){
                V delta=bed.position-pointer.origin;float distance=delta.magnitude;
                float next=distance>FarRange?Max(FarRange,distance+Min(push,0)):
                    distance<NearRange?Min(NearRange,distance+Max(push,0)):Clamp(distance+push,NearRange,FarRange);
                bed.position+=(distance>.0001f?delta/distance:pointer.direction)*(next-distance);
            }
            if(turn!=0)bed.Rotate(0,turn,0,Space.World);
        }
        if(editWriteError&&(trigger||push!=0||turn!=0)){editWriteError=false;lastStatus=-1;}
    }
    int Overlap(int i){
        var bed=w.beds[i];
        for(int k=0;k<placementIndex;k++){
            var prev=w.beds[placeOrder[k]];
            if(V.ProjectOnPlane(prev.position-bed.position,V.up).magnitude<.59f*(bed.localScale.x+prev.localScale.x)||
                HallPlan.FrameGap(w,i,placeOrder[k])<0)return k;
        }
        return -1;
    }
    void DrawFrame(int i,Color ink,float size,bool arrow){
        var bed=w.beds[i];
        V Corner(int a)=>HallPlan.FrameCorner(bed,i,a);
        for(int n=0;n<4;n++)fx.CueLine(Corner(n),Corner((n+1)%4),size,ink);
        if(!arrow)return;
        V tip=bed.TransformPoint(new V(0,.02f,-.66f));
        V tail=bed.TransformPoint(new V(0,.02f,-.43f));
        V wing=bed.right*(.076f*bed.lossyScale.x);
        V notch=V.Lerp(tip,tail,.43f);
        fx.CueLine(tail,tip,size*1.4f,gold);
        fx.CueLine(tip,notch+wing,size*1.4f,gold);
        fx.CueLine(tip,notch-wing,size*1.4f,gold);
    }
    void ShowSavedFrames(){
        if(!checkingSave||phase!=Moment.Welcome)return;
        float f=1-Ease(saveCheckUntil-1,saveCheckUntil,time);
        for(int i=0;i<3;i++)DrawFrame(i,Fade(i==0?gold:FrameBlue,f),.0035f,false);
    }
    void Align(float step,bool trigger,bool confirm,Vector2 joy){
        int i=placeOrder[placementIndex];var bed=w.beds[i];
        if(!confirm)EditMotion(bed,step,trigger,joy);
        int overlap=Overlap(i);
        bool collision=overlap>=0;
        if(confirm&&!dragging&&!trigger&&!editWaitRelease&&triggerArmed){
            if(collision){
                Haptic(.43f);
                if(xr&&logQuestFrames)Debug.Log($"RAIN_LAYOUT overlap={placementIndex+1} with={overlap+1}");
            }
            else{
                if(placementIndex<2){
                    if(xr&&logQuestFrames)Debug.Log($"RAIN_LAYOUT confirmed={placementIndex+1}");
                    Haptic(.27f);BeginAlign(placementIndex+1);
                    i=placeOrder[placementIndex];bed=w.beds[i];overlap=Overlap(i);collision=overlap>=0;
                }else {FinishAlignment();return;}
            }
        }
        int height=RoundToInt((bed.position.y-LayoutSpace.position.y)*100);
        int range=RoundToInt(V.Distance(pointer.origin,bed.position)*100);
        int turn=RoundToInt(Mathf.DeltaAngle(0,bed.eulerAngles.y-LayoutSpace.eulerAngles.y));
        string name=i==0?"水弦":i==1?"风与花":"捕蝇草";
        if(lastBed!=placementIndex||height!=lastHeight||range!=lastRange||turn!=lastYaw){
            lastBed=placementIndex;lastHeight=height;lastRange=range;lastYaw=turn;
            placementHint=$"编辑　{placementIndex+1} / 3　{name}　距左手 {range*.01f:0.00} m　台高 {height*.01f:0.00} m　朝向 {turn}°";
        }
        int stamp=placementIndex*16+(overlap+1)*4+(editWriteError?2:0)+(dragging?1:0);
        if(lastStatus!=stamp){
            lastStatus=stamp;
            string action=collision?$"红框　与第 {overlap+1} 台重叠，请移开":
                editWriteError?"保存失败　·　短按 X 重试":
                dragging?"正在移动　·　松开左扳机定住":
                placementIndex==0?arcHint:
                placementIndex==1?"短按 X 下一台　·　Y 上一台":
                "短按 X 保存三台　·　Y 上一台";
            controlsHint=action+"\n按住左扳机指向落点　·　摇杆前后调距离，左右转向\n金色箭头指向正面　·　长按 X 2.5 秒取消";
        }
        hint=controlsHint;
        fx.Begin(eye);
        for(int j=0;j<3;j++)if(j!=i)DrawFrame(j,Fade(j==overlap?rose:mint,.42f),.0018f,false);
        DrawFrame(i,collision?rose:FrameBlue,.0044f,true);
        V point=dragging?bed.position:pointer.GetPoint(PickupRange(bed));
        // The ring marks the exact centre that a trigger press would pick up.
        fx.CueLine(pointer.origin,point,.0021f,gold);
        fx.Ring(point,.04f,gold);
        fx.Dot(point,.013f,pearl);
        fx.Flush();titles.Align(eye,placementHint,hint,step);
    }
    bool XRControls(float step,out bool held){
        held=false;
        if(aligning){hapticTime+=step;UpdateHaptic(step);}
        bool right=OVRInput.GetControllerPositionTracked(Hand.RTouch),left=OVRInput.GetControllerPositionTracked(Hand.LTouch);
        bool lost=!OVRManager.hasInputFocus||!OVRManager.hasVrFocus;
        if(lost){
            if(!trackingLost){InvalidateScan();ResetController();titles.ResetFollow();SuspendBeat();framed=false;frameStats?.Reset();}
            if(aligning)InterruptEdit();
            trackingLost=true;AudioListener.pause=true;wasDown=true;staffHold=0;return false;
        }
        if(trackingLost){trackingLost=false;hadHand=false;latched=true;AudioListener.pause=paused||anchorsSuspended;}
        if(restoring){RestoreLayout(step);return false;}
        if(wallScanning){ScanStep(step);return false;}
        if(!aligning&&OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick,Hand.LTouch)){
            BeginScan(false);return false;
        }
        if(checkingSave)VerifyCommit();
        if(!aligning&&StaffControls(left||OVRInput.IsControllerConnected(Hand.LTouch),step))return false;
        if(!TrackControllers(left,right)){
            if(aligning){
                titles.Align(eye,"编辑模式　·　左手柄暂时离开追踪范围","请将左手柄移到身前，松开扳机后继续",step);
                return false;
            }
            // Continue the voices without inventing a pointer in the exhibit.
            return AnchorsReady();
        }
        bool confirm=false;
        if(aligning&&EditButtons(OVRInput.Get(OVRInput.Button.One,Hand.LTouch),
            OVRInput.GetDown(OVRInput.Button.Two,Hand.LTouch),step,out confirm))return false;
        var ctl=side==Hand.LTouch?UnityEngine.InputSystem.XR.XRController.leftHand:UnityEngine.InputSystem.XR.XRController.rightHand;
        if(ctl!=aimDevice){
            aimDevice=ctl;
            aimRotation=ctl?.TryGetChildControl<QuaternionControl>("pointerRotation");
            aimPosition=ctl?.TryGetChildControl<Vector3Control>("pointerPosition");
        }
        bool hasPose=aimRotation!=null&&aimPosition!=null&&ctl.isTracked.isPressed;
        var rot=hasPose?aimRotation.ReadValue():OVRInput.GetLocalControllerRotation(side);
        V pos=hasPose?aimPosition.ReadValue():OVRInput.GetLocalControllerPosition(side);
        var raw=new Ray(headset.trackingSpace.TransformPoint(pos),headset.trackingSpace.TransformDirection(rot*V.forward));
        if(!ValidRay(raw)||!Finite(Quaternion.Dot(rot,rot))||Quaternion.Dot(rot,rot)<.5f){
            if(aligning)InterruptEdit();
            ResetController();latched=wasDown=true;return false;
        }
        pointer=Stabilize(raw,step);
        held=OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger,side)>(wasDown?.23f:.43f);
        if(aligning){
            Align(step,held,confirm,OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick,Hand.LTouch));
            wasDown=held;
            return false;
        }
        if(!AnchorsReady())return false;
        if(latched){wasDown=held;latched=held;}
        return true;
    }
    bool AnchorsReady(){
        bool missing=false;
        foreach(var place in places){place.Sync();missing|=place.Missing;}
        if(missing){
            if(!anchorsSuspended){
                anchorsSuspended=true;AudioListener.pause=true;frameStats?.Reset();
            }
            latched=true;framed=false;ResetController();SuspendBeat();
            titles.Align(eye,"正在恢复展位定位","请稍候，等待展台就位",Time.unscaledDeltaTime);
            return false;
        }
        if(anchorsSuspended){
            anchorsSuspended=false;AudioListener.pause=paused;titles.ResetFollow();
        }
        return true;
    }
    float yaw,pitch;
    bool rotating;
    // The only desktop pose writer. The path limits a requested step, never advances it.
    void Walk(V movement,Vector2 drag,float step){
        if(xr)return;
        if(drag.sqrMagnitude>0){
            yaw+=drag.x*.14f;pitch=Clamp(pitch-drag.y*.14f,-57,72);
            eye.rotation=Quaternion.Euler(pitch,yaw,0);
        }
        if(movement.sqrMagnitude==0)return;
        V p=eye.position+Quaternion.Euler(0,yaw,0)*V.ClampMagnitude(movement,1)*(step*1.24f);
        p.y=Clamp(p.y,1.09f,1.94f);
        eye.position=HallPlan.Step(eye.position,p);
    }
#if UNITY_EDITOR
    public int ReviewAnchorMask{get;private set;}
    public bool ReviewLayoutRoundTrip(){
        var space=w.transform;
        var source=Placement.Layout.Capture(w.beds,space);
        var data=Placement.Layout.Decode(JsonUtility.ToJson(source));
        if(data==null||data.Anchored||Placement.Layout.Decode("{}")!=null)return false;
        var targets=new Pose[3];
        for(int i=0;i<3;i++){
            w.beds[i].localScale=V.one*(.67f+.25f*i);
            targets[i]=new Pose(w.beds[i].position,w.beds[i].rotation);
        }
        var saved=Placement.Layout.Capture(w.beds,space);
        var read=Placement.Layout.Decode(JsonUtility.ToJson(saved));
        if(read==null)return false;
        foreach(var bed in w.beds){bed.SetPositionAndRotation(V.zero,Quaternion.identity);bed.localScale=V.one;}
        read.Restore(w.beds,space);
        for(int i=0;i<3;i++)if(V.Distance(w.beds[i].position,targets[i].position)>.0001f||
            Quaternion.Angle(w.beds[i].rotation,targets[i].rotation)>.05f||
            Abs(w.beds[i].localScale.x-(.67f+.25f*i))>.0001f)return false;
        data.Restore(w.beds,space);
        read.widths[1]=0;
        return !read.Valid;
    }
    public void BeginAlignmentReview(){
        if(xr||!simulatedPointer)throw new System.InvalidOperationException();
        for(int i=0;i<3;i++)places[i]??=new Placement(w.beds[i]);
        BeginEdit();editWaitRelease=false;
    }
    public void ReviewDefaultMode(){
        if(xr||!simulatedPointer)throw new System.InvalidOperationException();
        restoredLayout=null;restoring=true;RestoreLayout(.02f);
    }
    public int ReviewIndex=>placementIndex;
    public bool ReviewDragging=>dragging;
    public bool ReviewChecking=>checkingSave;
    public float ReviewDistance=>grabRange;
    public void ReviewAlignment(Ray ray,float step,bool trigger=false,bool x=false,bool y=false,Vector2 joy=default){
        if(xr||!simulatedPointer||!aligning)throw new System.InvalidOperationException();
        pointer=ray;
        if(EditButtons(x,y,step,out bool confirm))return;
        Align(step,trigger,confirm,joy);
        wasDown=trigger;
    }
    public void ReviewVerify(){VerifyCommit();}
    public void ReviewPlacementFrames(V visitor){
        if(xr||!simulatedPointer||aligning)throw new System.InvalidOperationException();
        fx.Begin(eye);
        visitor.y=w.beds[2].position.y+.012f;
        fx.Ring(visitor,.094f,gold,true);
        fx.Dot(visitor,.073f,pearl);
        for(int i=0;i<3;i++){
            var bed=w.beds[i];
            V Corner(int n)=>HallPlan.FrameCorner(bed,i,n);
            for(int n=0;n<4;n++)fx.Line(Corner(n),Corner((n+1)%4),.004f,mint);
            V edge=(Corner(0)+Corner(1))*.5f;
            for(int n=2;n<18;n++)
                fx.Line(V.Lerp(visitor,edge,n/18f),V.Lerp(visitor,edge,(n+.46f)/18f),.003f,Fade(gold,.74f));
        }
        fx.Flush();
    }
    public void RehearseWalk(V move,Vector2 mouseDelta,float dt)=>Walk(move,mouseDelta,dt);
    public bool AtStation(int target)=>InReach(target);
    public bool DesktopStroke=>allowStroke;
    public bool RehearseHold(bool held,float step)=>StaffRequest(held?Hand.LTouch:Hand.None,step);
    public bool ReviewStaff(bool reset,bool held,float step){
        if(!StaffRequest(held?Hand.LTouch:Hand.None,step,reset?StaffAction.Reset:StaffAction.Align))return false;
        if(reset)Restart();
        return true;
    }
    public void ReviewChapter(int station){underTest=true;Chapter(station);}
    public Gesture PollDesktop(float dt){
        if(xr||!Application.isBatchMode)return default;
        ReadControls(dt,out var input);return input;
    }
#endif
    float ViewThreshold(int station)=>station==2?(insideC?.62f:.72f):.785f;
    bool TooClose(int station,V local){
        float gap=-local.z*w.beds[station].lossyScale.z;
        return local.z>-.50f||spatialPointer&&gap<(station==2?.97f:.86f);
    }
    bool InReach(int station){
        V p=w.beds[station].InverseTransformPoint(eye.position);
        bool within=!TooClose(station,p)&&p.z>-(spatialPointer?3.2f:2.45f)&&Abs(p.x)<(spatialPointer?1.52f:1.13f)
            &&V.Dot(eye.forward,(w.Center(station)-eye.position).normalized)>=ViewThreshold(station);
        if(station==2)insideC=within;
        return within;
    }
    string Direction(int station){
        string title=station==1?"瓶子草与捕虫堇":station==0?"猪笼草与茅膏菜":"捕蝇草";
        V d=w.Center(station)-eye.position;
        V p=w.beds[station].InverseTransformPoint(eye.position);
        if(spatialPointer&&p.z>0)return station==0?"请到 1 号水弦台正面":station==1?"请到 2 号风与花台正面":"请到 3 号捕蝇草台正面";
        if(TooClose(station,p))return "请留意过道，离展台稍远一点";
        int turn=V.Dot(eye.forward,d.normalized)>=ViewThreshold(station)?0:V.Dot(eye.right,d)>0?1:2;
        bool far=p.z<=-(spatialPointer?3.2f:2.45f)||Abs(p.x)>=(spatialPointer?1.52f:1.13f);
        int key=station*6+turn*2+(far?1:0);
        if(lastDirection!=key){
            lastDirection=key;
            string prefix=turn==0?"":turn==1?"向右转  ›  ":"‹  向左转  ";
            directionHint=prefix+(far?"靠近":"看向")+title;
        }
        return directionHint;
    }
    bool ReadControls(float delta,out Gesture g){
        g=default;bool down=false;
        Ray previous=pointer;
        if(xr){if(!XRControls(delta,out down))return false;allowStroke=true;}
        else{
            var key=Keyboard.current;var mouse=Mouse.current;
            bool rDown=key!=null&&(key.rKey.isPressed||key.rKey.wasPressedThisFrame);
            bool pDown=key!=null&&(key.pKey.isPressed||key.pKey.wasPressedThisFrame);
            bool rTap=rDown&&!wasR,pTap=pDown&&!wasP;
            wasR=rDown;wasP=pDown;
            if(rTap){Restart();return false;}
            if(staffRehearsal&&key!=null&&key.ctrlKey.isPressed&&key.shiftKey.isPressed&&key.nKey.wasPressedThisFrame){
                Chapter(phase>=Moment.Concert?0:area+1);return false;
            }
            if(pTap){Pause(!paused);return false;}
            bool look=mouse!=null&&mouse.rightButton.isPressed;
            var move=key==null?V.zero:new V(
                (key.dKey.isPressed?1:0)-(key.aKey.isPressed?1:0),
                (key.eKey.isPressed?1:0)-(key.qKey.isPressed?1:0),
                (key.wKey.isPressed?1:0)-(key.sKey.isPressed?1:0));
            rotating=look;
            float rate=mouse==null?0:mouse.delta.ReadValue().magnitude/Max(delta,.001f);
            mouseRate=look||mouse==null?0:Lerp(mouseRate,Min(rate,3200),1-Exp(-delta*28));
            allowStroke=mouseRate>9;
            Walk(move,look?mouse.delta.ReadValue():Vector2.zero,delta);
            pointer=mouse!=null?monitor.ScreenPointToRay(mouse.position.ReadValue()):new Ray(eye.position,eye.forward);
            down=!look&&((mouse!=null&&(mouse.leftButton.isPressed||mouse.leftButton.wasPressedThisFrame))||
                (key!=null&&(key.spaceKey.isPressed||key.spaceKey.wasPressedThisFrame)));
            if(paused){wasDown=down;return false;}
        }
        if(xr&&latched){InterruptPointer();allowStroke=false;return true;}
        g=SamplePointer(down,delta,previous);return true;
    }
    V BedAim(int station,V world){
        var bed=w.beds[station];
        V o=bed.InverseTransformPoint(spatialPointer?pointer.origin:eye.position);
        V p=bed.InverseTransformPoint(world);
        float plane=station==1?.13f:-.07f;
        return o+(p-o)*((plane-o.z)/Max(.035f,p.z-o.z));
    }
    public V Project(Ray ray){
        if(phase==Moment.Beat&&spatialPointer)return ArcAim(ray);
        if(phase==Moment.Beat||phase==Moment.Concert)return ScoreAim(ray);
        Transform bed=w.beds[area];var o=bed.InverseTransformPoint(ray.origin);var d=bed.InverseTransformDirection(ray.direction);
        float plane=area==1?.13f:-.07f;
        V xy=o+d*((plane-o.z)/Max(.03f,d.z));
        if(d.z<.04f)xy=new V(1.13f,.69f,0);
        xy.x=Clamp(xy.x,-2,2);xy.y=Clamp(xy.y,-1,1.65f);
        return xy;
    }
}
}
