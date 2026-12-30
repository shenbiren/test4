using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_ANDROID
using UnityEngine.Android;
using CameraFeed=Meta.XR.PassthroughCameraAccess;
#endif

namespace Ningbo.Rain {
// A single, short-lived CPU reader. No image is written, logged or sent off device.
internal sealed class LabCamera : IDisposable {
    public enum Status { Permission,Opening,Looking,Locked,Denied,Unavailable }
    public readonly LabWall.Stability Samples=new();
    public Status State{get;private set;}
    public bool SawCode{get;private set;}
    public int Frames{get;private set;}
    public int Matches{get;private set;}
    public int Poses{get;private set;}
#if UNITY_ANDROID
    const string PermissionName="horizonos.permission.HEADSET_CAMERA";
    PermissionCallbacks permissions;
    bool denied,waiting;
    CameraFeed feed;
    GameObject owner;
    float age,next;
    long lastTicks;
    bool pending,disposed;
    int badReads;
    AsyncGPUReadbackRequest request;
    Task<Observation> work;
    readonly LabMarker detector=new();
    Color32[] pixels;
    byte[] gray;
    Vector2 focal,pp;
    Vector2Int size;
    Pose atExposure;
    double timestamp;
    int sequence,captured;
    struct Observation { public bool found; public LabMarker.Fit fit; }
    public LabCamera(){
        try {
            if(Application.isEditor||!CameraFeed.IsSupported||!SystemInfo.supportsAsyncGPUReadback){
                State=Status.Unavailable;Debug.LogWarning("RAIN_QR unavailable");return;
            }
            if(!Permission.HasUserAuthorizedPermission(PermissionName)){
                waiting=true;State=Status.Permission;
                permissions=new PermissionCallbacks();
                permissions.PermissionDenied+=_=>denied=true;
                permissions.PermissionGranted+=_=>waiting=false;
                Debug.Log("RAIN_QR permission=requested");
                Permission.RequestUserPermission(PermissionName,permissions);
            }else Open();
        }catch(Exception e){Fail(e);}
    }
    void Open(){
        if(disposed)return;
        waiting=false;age=0;
        owner=new GameObject("Wall marker camera");
        owner.SetActive(false);
        feed=owner.AddComponent<CameraFeed>();
        feed.enabled=false;
        feed.CameraPosition=CameraFeed.CameraPositionType.Left;
        feed.RequestedResolution=new Vector2Int(1280,960);
        feed.MaxFramerate=30;
        feed.enabled=true;owner.SetActive(true);
        State=Status.Opening;Debug.Log("RAIN_QR permission=granted opening");
    }
    static Vector2 RayXY(Ray ray){
        var d=ray.direction;
        return new Vector2(d.x/d.z,d.y/d.z);
    }
    void Request(){
        long ticks=feed.Timestamp.Ticks;
        if(ticks==0||ticks<=lastTicks)return;
        var texture=feed.GetTexture();if(!texture)return;
        size=feed.CurrentResolution;
        if(size.x<120||size.y<120||size.x>4096||size.y>4096)return;
        // Use the intrinsics of the actual cropped stream and the sensor pose
        // for this exposure. Applying the current eye pose again would move the room.
        Vector2 a=RayXY(feed.ViewportPointToRay(Vector2.zero,Pose.identity));
        Vector2 b=RayXY(feed.ViewportPointToRay(Vector2.one,Pose.identity));
        focal=new Vector2(size.x/(b.x-a.x),size.y/(b.y-a.y));
        pp=-Vector2.Scale(a,focal);
        atExposure=feed.GetCameraPose();
        if(!(focal.x>1&&focal.y>1&&Quaternion.Dot(atExposure.rotation,atExposure.rotation)>.99f))return;
        if(lastTicks==0)Debug.Log($"RAIN_QR stream={size.x}x{size.y} focal={focal.x:F0}x{focal.y:F0}");
        lastTicks=ticks;timestamp=ticks*1e-7;captured=sequence;
        request=AsyncGPUReadback.Request(texture,0);pending=true;
        next=Time.realtimeSinceStartup+.073f;
    }
    void Readback(){
        if(!request.done)return;
        pending=false;
        if(captured!=sequence)return;
        if(request.hasError){
            if(++badReads>=3){Debug.LogWarning("RAIN_QR readback_failed");State=Status.Unavailable;}
            return;
        }
        var raw=request.GetData<Color32>();
        int len=size.x*size.y;
        if(raw.Length!=len){Debug.LogWarning("RAIN_QR invalid_buffer");State=Status.Unavailable;return;}
        if(pixels==null||pixels.Length!=len){pixels=new Color32[len];gray=new byte[len];}
        raw.CopyTo(pixels);badReads=0;
        work=Task.Run(Recognise);
    }
    Observation Recognise(){
        for(int k=0;k<pixels.Length;k++){
            var c=pixels[k];gray[k]=(byte)((77*c.r+150*c.g+29*c.b)>>8);
        }
        var result=new Observation();
        result.found=detector.Detect(gray,size.x,size.y,out result.fit);
        return result;
    }
    void Collect(){
        var job=work;work=null;
        var result=job.GetAwaiter().GetResult();
        if(captured!=sequence)return;
        Frames++;
        SawCode=result.found;
        if(result.found){
            Matches++;
            if(LabWall.Solve(result.fit,size.x,size.y,focal,pp,atExposure,out var pose)){
                Poses++;
                if(Samples.Add(pose,timestamp))State=Status.Locked;
            }else Samples.Clear();
        }else Samples.Clear();
        if(Frames==1||Frames%40==0||State==Status.Locked)
            Debug.Log($"RAIN_QR frames={Frames} matches={Matches} poses={Poses} stable={Samples.Count}");
    }
    void Fail(Exception e){State=Status.Unavailable;Debug.LogWarning("RAIN_QR camera_error="+e.GetType().Name);}
    public void Invalidate(){sequence++;Samples.Clear();SawCode=false;}
    public void Tick(float step){
        if(disposed||State==Status.Unavailable||State==Status.Denied||State==Status.Locked)return;
        try{
            age+=step;
            if(State==Status.Permission){
                if(denied||age>18){State=Status.Denied;return;}
                if(!waiting||Permission.HasUserAuthorizedPermission(PermissionName))Open();
                return;
            }
            if(!feed||!feed.enabled||age>8&&Frames==0){State=Status.Unavailable;return;}
            if(work!=null){
                if(!work.IsCompleted)return;
                Collect();if(State==Status.Locked)return;
            }
            if(pending){Readback();return;}
            if(!feed.IsPlaying||!feed.IsUpdatedThisFrame||Time.realtimeSinceStartup<next)return;
            State=Status.Looking;
            Request();
        }catch(Exception e){Fail(e);}
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;
        try{
            if(pending&&!request.done)request.WaitForCompletion();
        }catch(Exception e){Fail(e);}
        if(owner){owner.SetActive(false);UnityEngine.Object.Destroy(owner);}
        try{if(work!=null)work.GetAwaiter().GetResult();}catch(Exception e){Fail(e);}
        if(pixels!=null)Array.Clear(pixels,0,pixels.Length);
        if(gray!=null)Array.Clear(gray,0,gray.Length);
        detector.Clear();
        Debug.Log($"RAIN_QR closed state={State} frames={Frames} matches={Matches} poses={Poses}");
    }
#else
    public LabCamera(){State=Status.Unavailable;}
    public void Invalidate(){}
    public void Tick(float step){}
    public void Dispose(){}
#endif
}
}