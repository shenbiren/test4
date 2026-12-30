using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ningbo.Rain.Editor {
[InitializeOnLoad]
public static class EndingReview {
    const string Key="Rain.EndingPreview";
    const int fps=30,size=1080,samples=48000/fps;
    static int delay;
    static IEnumerator session;
    static EndingReview(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Show;}
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Run in batch mode");
        EditorSceneManager.OpenScene(Exhibition.Scene);
        SessionState.SetBool(Key,true);EditorApplication.update-=Show;EditorApplication.update+=Show;
        EditorApplication.EnterPlaymode();
    }
    static void Show(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++delay<12)return;
        try{
            session??=Record();
            if(session.MoveNext()){EditorApplication.QueuePlayerLoopUpdate();return;}
            SessionState.SetBool(Key,false);
            Debug.Log("ENDING_RENDER_OK 300 frames");EditorApplication.Exit(0);
        }
        catch(Exception e){SessionState.SetBool(Key,false);Debug.LogException(e);EditorApplication.Exit(1);}
    }
    static IEnumerator Record(){
        var g=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
        var cam=g.monitor;
        cam.enabled=false;
        cam.transform.position=HallPlan.Eye(2);
        cam.transform.LookAt(g.GetComponent<GardenWorld>().Center(2));
        AudioListener.volume=0;
        g.MonitorAudio(7);
        for(int j=0;j<2850;j++)g.Rehearse(Reel.Conduct(g,1f/60),1f/60);
        const string dir="work/Review/";
        var pcm=File.ReadAllBytes(dir+"Finale-Aria.wav");
        if(pcm.Length!=11040044)throw new InvalidOperationException("Expected 57.5s listener PCM");
        var video=new VideoTrackAttributes{frameRate=new MediaRational(fps),width=size,height=size,includeAlpha=false,bitRateMode=VideoBitrateMode.High};
        var track=new AudioTrackAttributes{sampleRate=new MediaRational(48000),channelCount=2,language="zho"};
        using var encoder=new MediaEncoder(dir+"Curtain.mp4",video,new[]{track});
        var rt=RenderTexture.GetTemporary(size,size,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var tex=new Texture2D(size,size,TextureFormat.RGBA32,false);
        cam.targetTexture=rt;cam.aspect=1;cam.fieldOfView=42;
        for(int frame=0;frame<300;frame++){
            if(frame>0){
                g.Rehearse(Reel.Conduct(g,1f/60),1f/60);
                g.Rehearse(Reel.Conduct(g,1f/60),1f/60);
            }
            if(g.OnStage&&g.AriaPosition<55.2f)
                cam.transform.LookAt(g.DancerRoot.position+Vector3.up*.39f);
            // Let Unity refresh skinning after each pair of 60 Hz poses.
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();cam.Render();
            var prev=RenderTexture.active;RenderTexture.active=rt;
            tex.ReadPixels(new Rect(0,0,size,size),0,0,false);tex.Apply(false);
            RenderTexture.active=prev;
            if(!encoder.AddFrame(tex))throw new InvalidOperationException("Video "+frame);
            using var block=new NativeArray<float>(samples*2,Allocator.TempJob);
            var writable=block;
            for(int i=0;i<block.Length;i++){
                int n=frame*samples+i/2;
                float fade=Mathf.SmoothStep(0,1,Mathf.Clamp01(n/2400f));
                writable[i]=BitConverter.ToInt16(pcm,44+(2280000+n)*4+(i&1)*2)*(fade/32768);
            }
            if(!encoder.AddSamples(block))throw new InvalidOperationException("Audio "+frame);
            if(frame==40||frame==92||frame==120||frame==228||frame==299)
                File.WriteAllBytes(dir+"Bow-"+frame+".jpg",tex.EncodeToJPG(92));
        }
        cam.targetTexture=null;RenderTexture.ReleaseTemporary(rt);UnityEngine.Object.DestroyImmediate(tex);
    }
}
}
