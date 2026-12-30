using System;
using System.IO;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Editor-only visual regression clips. Use the live plants and the DSP
// rehearsal clock. No hand or camera data is captured from a headset.
[InitializeOnLoad]
public static class FlowerOrbPreview {
    const string Key="Ningbo.FlowerOrbPreview";
    const int Rate=30,Width=1280,Height=800;
    const float Step=1f/Rate;
    static RainGarden g;
    static GardenWorld w;
    static RenderTexture surface;
    static Texture2D buffer;
    static MediaEncoder recorder;
    static int warm,station,frame,encoded;
    static bool held;
    static V cursor,leftFlower,rightFlower;

    static FlowerOrbPreview(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch preview only");
        EditorSceneManager.OpenScene(Exhibition.Scene);
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Begin;EditorApplication.update+=Begin;
        EditorApplication.EnterPlaymode();
    }
    static void Begin(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||++warm<12)return;
        SessionState.SetBool(Key,false);
        EditorApplication.update-=Begin;
        try{
            g=UnityEngine.Object.FindAnyObjectByType<RainGarden>();w=g.GetComponent<GardenWorld>();
            g.assistance=false;AudioListener.volume=0;Time.captureFramerate=Rate;
            surface=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=4};
            g.monitor.targetTexture=surface;g.monitor.aspect=Width/(float)Height;
            buffer=new Texture2D(Width,Height,TextureFormat.RGBA32,false);
            BeginStation(1);
            g.PreviewFrame=Frame;
        }catch(Exception ex){Stop(ex);}
    }
    static void BeginStation(int area){
        station=area;frame=encoded=0;held=false;
        g.ReviewChapter(area);
        var eye=g.monitor.transform;
        eye.position=HallPlan.Eye(area);eye.LookAt(w.Center(area)+V.up*(area==2?.235f:0));
        cursor=area==1?g.GustAim(0):g.TrapAim(3);
        var order=Environment.GetCommandLineArgs();
        int k=Array.IndexOf(order,"-clipDir");
        string folder=k>=0?order[k+1]:"work/Review";
        Directory.CreateDirectory(folder);
        string file=Path.Combine(folder,area==1?"PurpleFlowers.mp4":"SpiritOrb.mp4");
        recorder=new MediaEncoder(file,new VideoTrackAttributes{
            width=Width,height=Height,frameRate=new MediaRational(Rate),includeAlpha=false,bitRateMode=VideoBitrateMode.High
        });
    }
    static void Move(V point,bool down=false){
        g.Rehearse(new Gesture(point,down&&!held,down,!down&&held),Step);
        cursor=point;held=down;
    }
    static void Flowers(float t){
        if(g.Gusts<6){
            int i=Min(5,FloorToInt(t/1.53f));float elapsed=t-1.53f*i;
            V target=g.GustAim(i);
            if(elapsed<.64f)Move(V.Lerp(cursor,target,.24f));
            else Move(target+V.up*SmoothStep(0,.22f,InverseLerp(.74f,1.07f,elapsed)),elapsed<1.12f);
            if(t>11)throw new Exception("Unfinished lifts");
        }else if(!g.FreeB){
            Move(cursor);
            if(g.FreeB){
                // Set the path once. Following moving petals feeds their
                // own displacement back to the simulated controller.
                leftFlower=g.VioletAim(0);rightFlower=g.VioletAim(5);
            }
        }
        else{
            float u=g.WindDwell;
            float x=SmoothStep(0,1,InverseLerp(1.63f,2.59f,u))-SmoothStep(0,1,InverseLerp(3.45f,4.48f,u))+
                SmoothStep(0,1,InverseLerp(5.43f,6.34f,u));
            V p=V.Lerp(leftFlower,rightFlower,x)-V.up*(.107f*Sin(PI*x));
            Move(V.Lerp(cursor,p,u<1.5f?.11f:.62f),u<.85f);
        }
    }
    static void Arc(float t){
        if(g.Current==Moment.Concert){
            g.Rehearse(default,Step);
            var eye=g.monitor.transform;
            var target=w.Center(2)+V.up*(.235f+.204f*SmoothStep(0,1,InverseLerp(.62f,2.6f,g.AriaPosition)));
            eye.LookAt(target);
        }else if(!g.RhythmReady)Move(cursor);
        else if(t<2.0f){
            int j=FloorToInt(t/.40f);
            int i=j switch {0=>3,1=>4,2=>1,3=>2,_=>5};
            Move(g.TrapAim(i),Repeat(t,.4f)<.12f&&!g.ArcReady);
        }else if(t<3.2f)Move(V.Lerp(cursor,g.TrapAim(0),.22f));
        else{
            float f=7*SmoothStep(0,1,InverseLerp(3.27f,4.45f,t));
            int j=Min(6,FloorToInt(f));Move(V.Lerp(g.TrapAim(j),g.TrapAim(j+1),f-j),true);
        }
    }
    static void Frame(){
        try{
            float t=frame++*Step;
            if(t>23)throw new Exception("Preview did not advance: "+g.Current+" "+g.Progress);
            if(station==1)Flowers(t);else Arc(t);
            if(station==2&&t<2.45f)return;
            Canvas.ForceUpdateCanvases();
            RenderTexture old=RenderTexture.active;
            g.monitor.Render();RenderTexture.active=surface;
            buffer.ReadPixels(new Rect(0,0,Width,Height),0,0,false);buffer.Apply(false);
            RenderTexture.active=old;
            if(!recorder.AddFrame(buffer))throw new Exception("Video frame rejected");
            encoded++;
            if(station==1&&g.Current==Moment.Crossing){
                if(g.FlowerWaves!=3)throw new Exception("Expected exactly three waves, got "+g.FlowerWaves);
                recorder.Dispose();recorder=null;
                Debug.Log($"FLOWER_CLIP_PASS frames={encoded} waves={g.FlowerWaves}");
                BeginStation(2);
            }else if(station==2&&g.Current==Moment.Concert&&g.AriaPosition>3.4f){
                Debug.Log($"ORB_CLIP_PASS frames={encoded}");
                Stop(null);
            }
        }catch(Exception ex){Stop(ex);}
    }
    static void Stop(Exception error){
        if(g){g.PreviewFrame=null;g.monitor.targetTexture=null;}
        recorder?.Dispose();recorder=null;
        if(surface)surface.Release();
        if(buffer)UnityEngine.Object.Destroy(buffer);
        Time.captureFramerate=0;
        if(error!=null)Debug.LogException(error);
        EditorApplication.delayCall+=()=>EditorApplication.Exit(error==null?0:1);
    }
}
}
