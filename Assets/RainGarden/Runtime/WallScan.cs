using UnityEngine;
using Hand=OVRInput.Controller;
using V=UnityEngine.Vector3;
using static Ningbo.Rain.Dew;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    const string DeniedKey="rain.ensemble.wall.cameraDeclined";
    bool wallScanning,wallPreview,wallLocated,wallConfirmArmed,wallEditAfter;
    float previewPress;
    Pose liveWall,pendingWall;
    Placement.Layout wallRecord;
    LabCamera wallCamera;
    float scanSeconds;
    string wallStatus;
    int lastSample;
    void StartupScan(Placement.Layout layout){
        if(!xr||Application.isEditor||!hasLayout)return;
        wallRecord=layout!=null&&layout.HasWall?layout:null;
        if(PlayerPrefs.GetInt(DeniedKey,0)==1)return;
        BeginScan(false);
    }
    void BeginScan(bool editAfter){
        if(!xr||aligning||wallScanning||!hasLayout)return;
        wallEditAfter=editAfter;wallPreview=wallConfirmArmed=false;previewPress=0;
        checkingSave=false;committed=null;anchorsSuspended=false;
        ResetController();weather.Clear();Restart();titles.EndAlignment();titles.ResetFollow();
        wallScanning=true;scanSeconds=0;lastSample=-1;
        AudioListener.pause=true;
        foreach(var bed in w.beds)bed.gameObject.SetActive(false);
        wallCamera=new LabCamera();
        Debug.Log($"RAIN_QR start bound={wallRecord!=null} edit={editAfter}");
    }
    void CloseReader(){wallCamera?.Dispose();wallCamera=null;}
    void InvalidateScan(){
        if(!wallScanning)return;
        previewPress=0;wallConfirmArmed=false;
        wallCamera?.Invalidate();
        if(wallPreview){
            wallPreview=false;wallConfirmArmed=false;scanSeconds=0;
            foreach(var bed in w.beds)bed.gameObject.SetActive(false);
        }
    }
    void CompleteScan(bool accepted){
        CloseReader();wallPreview=wallScanning=false;
        foreach(var bed in w.beds)bed.gameObject.SetActive(true);
        EnterExperience();frameStats?.Reset();
        if(accepted&&wallEditAfter)BeginEdit();
    }
    void RejectScan(string cause){
        Debug.LogWarning("RAIN_QR fallback="+cause);
        CompleteScan(false);
        if(cause!="skip")PlacementMessage("本次定位未完成，请让工作人员核对展台");
    }
    void DrawWall(Pose wall){
        V P(int i)=>LayoutSpace.TransformPoint(wall.position+wall.rotation*
            new V((i==0||i==3?-.5f:.5f)*LabMarker.WidthMetres,(i<2?.5f:-.5f)*LabMarker.WidthMetres,-.002f));
        for(int i=0;i<4;i++)fx.CueLine(P(i),P((i+1)%4),.0016f,mint);
    }
    void ConfirmWall(){
        // First binding records the three displayed poses without moving any bed.
        var layout=Placement.Layout.Capture(w.beds,LayoutSpace);
        if(!layout.Bind(pendingWall)||!layout.Write()){
            RejectScan("bind_write");return;
        }
        foreach(var p in places)p.Detach();
        liveWall=pendingWall;wallLocated=true;wallRecord=layout;
        Debug.Log("RAIN_QR bound=BGQR-LAB-01 beds=3");
        CompleteScan(true);
    }
    void AcceptWall(Pose wall){
        CloseReader();pendingWall=wall;
        if(wallRecord==null){
            wallPreview=true;wallConfirmArmed=false;
            foreach(var bed in w.beds)bed.gameObject.SetActive(true);
            Debug.Log("RAIN_QR preview=ready waiting=leftX");return;
        }
        var resolved=wallRecord.Resolve(wall);
        if(resolved==null){RejectScan("invalid");return;}
        foreach(var p in places)p.Detach();
        resolved.Restore(w.beds,LayoutSpace);
        liveWall=wall;wallLocated=true;wallRecord=resolved;
        // Refresh only the local fallback poses. The offsets remain immutable.
        bool stored=resolved.Write();
        Debug.Log($"RAIN_QR restored=BGQR-LAB-01 beds=3 cached={stored}");
        CompleteScan(true);
    }
    enum PreviewCommand { Wait, Bind, Edit }
    // Ignore an X held before the preview, and discard a partial hold on
    // disconnect. Confirmation is a release so a long press never binds.
    PreviewCommand PreviewButton(bool connected,bool x,float step){
        if(!connected){previewPress=0;wallConfirmArmed=false;return PreviewCommand.Wait;}
        if(!x){
            wallConfirmArmed=true;
            if(previewPress>0){previewPress=0;return PreviewCommand.Bind;}
        }else if(wallConfirmArmed){
            previewPress+=step;
            if(previewPress+.00001f>=2.5f){
                previewPress=0;wallConfirmArmed=false;return PreviewCommand.Edit;
            }
        }
        return PreviewCommand.Wait;
    }
#if UNITY_EDITOR
    public bool ReviewPreviewButton(){
        previewPress=0;wallConfirmArmed=false;
        bool Wait(bool x,float step=.01f,bool connected=true)=>PreviewButton(connected,x,step)==PreviewCommand.Wait;
        bool pass=Wait(true,3)&&Wait(false)&&Wait(true,.1f)&&PreviewButton(true,false,.01f)==PreviewCommand.Bind&&
            Wait(true,2.4f)&&Wait(false,.1f,false)&&Wait(false)&&Wait(true,2.4f)&&
            PreviewButton(true,true,.1f)==PreviewCommand.Edit&&Wait(false);
        previewPress=0;wallConfirmArmed=false;return pass;
    }
#endif
    void ScanStep(float step){
        AudioListener.pause=true;
        bool stick=OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick,Hand.LTouch);
        if(OVRInput.GetDown(OVRInput.Button.Two,Hand.LTouch)){
            RejectScan("skip");return;
        }
        if(wallPreview){
            if(stick){InvalidateScan();return;}
            var cmd=PreviewButton(OVRInput.IsControllerConnected(Hand.LTouch),
                OVRInput.Get(OVRInput.Button.One,Hand.LTouch),step);
            if(cmd==PreviewCommand.Bind){ConfirmWall();return;}
            if(cmd==PreviewCommand.Edit){
                liveWall=pendingWall;wallLocated=true;wallEditAfter=true;
                CompleteScan(true);return;
            }
            fx.Begin(eye);DrawWall(pendingWall);
            for(int i=0;i<3;i++)DrawFrame(i,FrameBlue,.003f,true);
            fx.Flush();
            titles.Align(eye,"雨落之后　·　温室合奏","已找到墙码，请等待工作人员确认展台位置",step);
            return;
        }
        if(wallCamera==null)wallCamera=new LabCamera();
        wallCamera.Tick(step);
        var state=wallCamera.State;
        if(state==LabCamera.Status.Permission){
            titles.Align(eye,"请允许使用头显摄像头","仅在本机识别墙码　·　不保存画面",step);return;
        }
        if(state==LabCamera.Status.Denied){
            PlayerPrefs.SetInt(DeniedKey,1);PlayerPrefs.Save();
            RejectScan("denied");return;
        }
        if(state==LabCamera.Status.Unavailable){
            RejectScan("unavailable");return;
        }
        if(PlayerPrefs.GetInt(DeniedKey,0)==1){PlayerPrefs.DeleteKey(DeniedKey);PlayerPrefs.Save();}
        if(state==LabCamera.Status.Locked){AcceptWall(wallCamera.Samples.Mean);return;}
        scanSeconds+=step;
        if(scanSeconds>35f){
            RejectScan("timeout");return;
        }
        int count=wallCamera.Samples.Count;
        fx.Begin(eye);
        if(count>0)DrawWall(wallCamera.Samples.Mean);
        fx.Flush();
        if(count!=lastSample){
            lastSample=count;
            wallStatus=count>0?$"保持稳定　{count} / {LabWall.Stability.Required}":
                wallRecord!=null?"扫描墙码　·　恢复三台位置":"首次定位　·　请看向墙上二维码";
        }
        titles.Align(eye,wallStatus,state==LabCamera.Status.Opening?"正在打开摄像头":
            count==0&&wallCamera.SawCode?"请靠近一些，正对墙码":
            "正对墙上二维码　·　距离约 0.5 到 0.9 米\n请保持整张码可见",step);
    }
}
}
