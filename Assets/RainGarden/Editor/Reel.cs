using System;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain.Editor {
// Isolated batch-mode recording of the same Play scene. The only input is a sequence
// of controller gestures. Audio comes straight from Unity's listener.
[InitializeOnLoad]
public static class Reel {
    const string Key="Rain.Exhibition.Reel";
    const int fps=30;
    const string Folder="work/Film";
    static RainGarden show;
    static GardenWorld world;
    static int frames,warmup,soundFrames;
    static FileStream output;
    static RenderTexture surface;
    static Texture2D still;
    static void Store(Camera cam,string path){
        var old=RenderTexture.active;cam.Render();RenderTexture.active=surface;
        still.ReadPixels(new Rect(0,0,surface.width,surface.height),0,0,false);still.Apply();RenderTexture.active=old;
        File.WriteAllBytes(path,still.EncodeToJPG(91));
    }
    static double since;
    static Moment previous=(Moment)(-1);
    static int oldIndex=-1,gestureFrame;
    static bool held,recording;
    static V palm,grab;
    static string root;
    static float peak;
    static double origin;
    static Reel(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Begin;}
    public static void RunPlay(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Reel requires a separate batch editor.");
        EditorSceneManager.OpenScene(Exhibition.Scene);since=EditorApplication.timeSinceStartup;
        EditorApplication.update+=Boot;
    }
    static void Boot(){
        if(EditorApplication.timeSinceStartup-since<1.9||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
        EditorApplication.update-=Boot;
        EditorApplication.update+=Begin;SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
    }
    static void Begin(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++warmup<14)return;
        EditorApplication.update-=Begin;SessionState.SetBool(Key,false);
        try{
            show=UnityEngine.Object.FindAnyObjectByType<RainGarden>();world=show.GetComponent<GardenWorld>();
            Debug.Log("REEL_BUFFER "+AudioSettings.GetConfiguration().dspBufferSize);
            Time.captureFramerate=fps;
            // The recording must exercise every gesture itself. No stalled
            // input can silently advance on an assisted demonstration.
            show.assistance=false;
            root=Path.Combine(Folder,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
            Directory.CreateDirectory(root);
            surface=new RenderTexture(1280,800,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB){antiAliasing=2};
            show.monitor.targetTexture=surface;still=new Texture2D(surface.width,surface.height,TextureFormat.RGB24,false);
            output=File.Create(root+"/mix.f32");
            recording=AudioRenderer.Start();
            if(!recording||AudioSettings.speakerMode!=AudioSpeakerMode.Stereo)throw new Exception("Stereo output unavailable");
            show.MonitorAudio(0);
            origin=AudioSettings.dspTime;
            Debug.Log("REEL_START "+root+" rate "+AudioSettings.outputSampleRate);
            show.PreviewFrame=Frame;
        }catch(Exception e){Stop(e);}
    }
    static void Stop(Exception error=null){
        if(show)show.PreviewFrame=null;
        if(recording)AudioRenderer.Stop();output?.Dispose();
        Time.captureFramerate=0;
        if(error!=null)Debug.LogException(error);
        
        Debug.Log($"REEL_END frames={frames} samples={soundFrames} peak={peak} strokes={show?.Strokes} events={show?.Responses}");
        EditorApplication.delayCall+=()=>EditorApplication.Exit(error==null?0:1);
    }
    static Gesture Move(V p,bool down=false){
        var g=new Gesture(p,down&&!held,down,!down&&held);held=down;palm=p;return g;
    }
    internal static void Navigate(RainGarden g,int station,float dt){
        var eye=g.monitor.transform;
        var delta=HallPlan.Eye(station)-eye.position;
        var a=Quaternion.LookRotation(g.GetComponent<GardenWorld>().Center(station)-eye.position).eulerAngles;
        var b=eye.eulerAngles;var turn=new Vector2(DeltaAngle(b.y,a.y),-DeltaAngle(b.x,a.x));
        var walk=Quaternion.Euler(0,-b.y,0)*delta/(dt*1.24f);
        g.RehearseWalk(V.ClampMagnitude(walk,Min(.64f,delta.magnitude*5f)),
            Vector2.ClampMagnitude(turn*(1-Exp(-7.5f*dt)),68f*dt)/.14f,dt);
    }
    // Only the editor visitor chooses to follow the solo. Feed the same bounded
    // drag as a desktop user, preserving the actual walk pose and field of view.
    internal static void FollowSolo(RainGarden g,float dt){
        if(!g.OnStage)return;
        var eye=g.monitor.transform;
        // Mimic a visitor looking up with the invitation and lowering
        // their gaze as the final drop leaves the palm.
        float t=g.AriaPosition;
        float dome=SmoothStep(0,1,InverseLerp(32,38,t))*(1-SmoothStep(0,1,InverseLerp(42,46,t)));
        float farewell=SmoothStep(0,1,InverseLerp(53.5f,55.5f,t));
        var target=g.StagePoint+V.up*(.138f+.071f*dome-.16f*farewell);
        var look=Quaternion.LookRotation(target-eye.position).eulerAngles;
        var from=eye.eulerAngles;
        var turn=new Vector2(DeltaAngle(from.y,look.y),-DeltaAngle(from.x,look.x));
        g.RehearseWalk(V.zero,Vector2.ClampMagnitude(turn*(1-Exp(-10*dt)),125*dt)/.14f,dt);
    }
    internal static V Point(RainGarden g,V position){
        var cam=g.monitor;return g.Project(cam.ScreenPointToRay(cam.WorldToScreenPoint(position)));
    }
    // A brief free gesture before the invitations, with quiet stretches
    // separating the three responses. No trigger presses in the concert.
    internal static Gesture Conduct(RainGarden g,float step){
        float t=g.MusicalTime+step;
        V tip=new V(0,-.11f,0);
        if(t>=RainGarden.ConcertStart+4.5f&&t<RainGarden.ConcertStart+6.5f){
            float a=PI*(t-RainGarden.ConcertStart-4.5f);
            tip+=new V(.24f*Sin(a),.12f*(1-Cos(a)));
        }
        for(int i=0;i<3;i++){
            float u=t-RainGarden.InvitationAt(i);
            float arc=SmoothStep(0,1,InverseLerp(0,.65f,u))*(1-SmoothStep(0,1,InverseLerp(.75f,1.6f,u)));
            tip+=arc*(i==1?V.right*.44f:V.up*.36f);
        }
        return new Gesture(tip);
    }
    static int StepIndex(){
        if(show.Current==Moment.Weave)return show.StringMask+(show.FreeA?8:0);
        if(show.Current==Moment.Wind)return show.Gusts;
        if(show.Current==Moment.Beat)return show.Strokes+show.SideHits+(show.Charged>=8?1:0);
        return show.Progress;
    }
    static Gesture Sweep(float t,float delay,float length,int count,bool reverse,Func<int,V> pad){
        float f=(count-1)*SmoothStep(0,1,InverseLerp(delay,delay+length,t));
        if(reverse)f=count-1-f;
        int j=Min(count-2,FloorToInt(f));
        V p=V.Lerp(pad(j),pad(j+1),f-j);
        return t<delay?Move(V.Lerp(palm,p,.12f)):Move(p,true);
    }
    static Gesture Input(){
        if(previous!=show.Current||oldIndex!=StepIndex()){
            Debug.Log($"REEL_MOMENT {frames} {show.Current} {show.Progress} {show.MusicalTime:F3}");
            previous=show.Current;oldIndex=StepIndex();gestureFrame=0;
        }
        float t=gestureFrame++/(float)fps;
        switch(show.Current){
            case Moment.Welcome:case Moment.Leaf:{
                if(show.Dripping)return Move(palm);
                int leaf=show.RainMask==0?0:1;
                if(!show.BendingLeaf)grab=show.LeafAim(leaf);
                if(t<2.2f)return Move(V.Lerp(palm,grab,.093f));
                float pull=SmoothStep(0,1,InverseLerp(2.45f,4.25f,t));
                return Move(V.Lerp(grab,show.RimAim(leaf),pull),true);
            }
            case Moment.Weave:{
                if(show.StringMask==7){
                    V middle=show.HarpAim(1);
                    if(show.FreeA)return Move(V.Lerp(palm,middle+V.right*.43f,.22f),t<.21f);
                    if(t<1.15f)return Move(V.Lerp(palm,middle-V.right*.43f,.13f));
                    float u=SmoothStep(0,1,InverseLerp(1.21f,1.76f,t));
                    return Move(middle+new V(.86f*u-.43f,.065f*Sin(PI*u)),true);
                }
                int row=show.Progress,source=row*2+row%2;
                if(t<1.25f)return Move(V.Lerp(palm,show.BeadAim(source),.12f));
                if(!held)grab=show.BeadAim(source);
                return Move(V.Lerp(grab,show.BeadAim(source^1),SmoothStep(0,1,InverseLerp(1.45f,3.28f,t))),true);
            }
            case Moment.Across:case Moment.Crossing:
                if(t>(show.Area==1?4.55f:6.45f))Navigate(show,show.Area,1f/fps);
                return Move(V.zero);
            case Moment.Wind:{
                if(show.Gusts>=6){
                    if(!show.FreeB||show.WindDwell<.85f)return Move(palm);
                    return Move(show.VioletAim(2)+new V(.51f*Sin(t*1.45f),.175f*Cos(t*1.45f)));
                }
                var p=show.GustAim(show.NextPipe);
                if(show.Gusts>0&&t<1.36f)return Move(palm);
                if(t<2.25f)return Move(V.Lerp(palm,p,.13f));
                return Move(p+V.up*(.236f*SmoothStep(0,1,InverseLerp(2.36f,2.68f,t))),true);
            }
            case Moment.Beat:{
                if(!show.RhythmReady)return Move(V.zero);
                if(show.TargetTrap>=0){
                    var p=show.TrapAim(show.TargetTrap);
                    // Hover above the open mouth and dive in. The bug plays
                    // freely here without any button or timing requirement.
                    float hover=show.SideReady?.38f:.83f;
                    var approach=p+V.up*.21f*(1-SmoothStep(0,1,InverseLerp(hover,hover+.38f,t)));
                    return Move(V.Lerp(palm,approach,.24f));
                }
                if(!show.ArcReady)return Move(palm);
                return Sweep(t,2.2f,1.85f,8,false,show.TrapAim);
            }
            case Moment.Concert:
                FollowSolo(show,1f/fps);
                held=false;return Conduct(show,1f/fps);
            default:return Move(V.zero);
        }
    }
    // Exercise exactly the controller path used by the film capture, without
    // creating a second mixer or writing thousands of frames to disk.
    internal static void ReviewGestures(RainGarden game){
        ReviewPass(game,false);
        ReviewPass(game,true);
    }
    static void Trace(V target,float speed,bool press=false){
        V from=palm;
        int count=Max(1,CeilToInt(V.Distance(from,target)*fps/speed));
        for(int k=1;k<=count;k++){
            show.Rehearse(Move(V.Lerp(from,target,SmoothStep(0,1,k/(float)count)),press),1f/fps);
            frames++;
        }
    }
    static int Revisit(int station){
        // Walk alongside a previously unlocked bed. Each path alternates
        // between instruments, using the real controller-ray recall path.
        var eye=show.monitor.transform;
        var bed=world.beds[station];
        var initial=eye.position;
        V Cup(int i){
            return world.pitchers[i].TransformPoint(world.CupAxis(i));
        }
        V Bloom(int i)=>world.petals[i].position;
        V[] route=station==0?new[]{
            Cup(0),world.Silk(0,.81f),Cup(1),world.Silk(1,.17f),world.Silk(2,.85f),
            Cup(0),Cup(1),world.Silk(2,.08f),world.Silk(0,.9f),Cup(0)
        }:new[]{
            show.Mouth(0),Bloom(1),show.Mouth(2),Bloom(0),Bloom(3),show.Mouth(4),
            Bloom(5),show.Mouth(1),Bloom(4),Bloom(2),show.Mouth(3),show.Mouth(5),Bloom(5)
        };
        int before=station==0?show.RimCalls:show.Chimes;
        int events=show.Exchanges;
        V from=world.Center(station);
        show.BeginPointerReview(true);
        foreach(var point in route){
            int count=CeilToInt(V.Distance(point,from)*fps/.32f);
            for(int j=1;j<=count;j++){
                float u=j/(float)count;
                V target=V.Lerp(from,point,SmoothStep(0,1,u))+V.up*(.09f*Sin(PI*u));
                V gaze=V.Lerp(world.Center(station),target,.44f);
                var look=Quaternion.LookRotation(gaze-eye.position).eulerAngles;
                var b=eye.eulerAngles;
                var turn=new Vector2(DeltaAngle(b.y,look.y),-DeltaAngle(b.x,look.x));
                float side=Clamp(V.Dot(target-bed.position,bed.right),-.4f,.4f);
                V stride=Quaternion.Euler(0,-b.y,0)*(HallPlan.Walk(initial+bed.right*side)-eye.position);
                show.RehearseWalk(V.ClampMagnitude(stride*2,.29f),turn*.13f/.14f,1f/fps);
                show.RehearseRay(new Ray(eye.position,target-eye.position),j==count,1f/fps);
                frames++;
            }
            from=point;
        }
        show.RehearseRay(new Ray(eye.position,from-eye.position),false,1f/fps);frames++;
        show.BeginPointerReview(false);
        int replied=(station==0?show.RimCalls:show.Chimes)-before;
        if(replied<2||show.Exchanges-events<4)throw new InvalidOperationException("REEL_FAIL silent revisit "+station);
        return replied;
    }
    static void ReviewPass(RainGarden game,bool explore){
        show=game;
        world=game.GetComponent<GardenWorld>();
        previous=(Moment)(-1);oldIndex=-1;gestureFrame=frames=0;
        held=false;palm=grab=V.zero;
        show.assistance=false;
        show.adaptivePacing=true;
        show.MonitorAudio(0);
        for(int i=0;i<fps*7;i++){
            Navigate(show,0,1f/fps);
            show.Rehearse(default,1f/fps);
        }
        float start=show.VisitTime;
        bool accentReleased=false;
        int bends=0,pulls=0,retries=0,resume=0,jars=0,chimes=0;
        while(show.Current!=Moment.Farewell&&frames<fps*300){
            if(explore){
                if(show.Current<=Moment.Leaf&&!show.Dripping&&bends==show.RainMask){
                    V tip=show.LeafAim(bends);
                    Trace(tip,.42f);Trace(tip,1,true);
                    Trace(V.Lerp(tip,show.RimAim(bends),.39f),.19f,true);
                    Trace(palm,1);
                    if(show.Dripping||show.BendingLeaf)throw new InvalidOperationException("REEL_FAIL early leaf release");
                    bends++;
                }
                if(show.Current==Moment.Weave&&pulls<3&&show.Progress==pulls){
                    if(pulls==0)foreach(int jar in new[]{0,1,0,1}){
                        Trace(show.RimAim(jar),.34f);Trace(palm,1,true);Trace(palm,1);
                    }
                    int bead=2*pulls+1-pulls%2;
                    V at=show.BeadAim(bead);
                    Trace(at,.55f);Trace(at,1,true);
                    Trace(V.Lerp(at,show.BeadAim(bead^1),.48f),.26f,true);
                    Trace(palm,1);
                    if(!show.Recoiling||show.Progress!=pulls)throw new InvalidOperationException("REEL_FAIL trial strand "+pulls);
                    pulls++;
                }
                if(show.Current==Moment.Across||show.Current==Moment.Crossing){
                    if(show.Current==Moment.Across&&jars==0)jars=Revisit(0);
                    if(show.Current==Moment.Crossing&&chimes==0)chimes=Revisit(1);
                    Navigate(show,show.Area,1f/fps);
                    show.Rehearse(Move(V.zero),1f/fps);frames++;
                    continue;
                }
                if(show.Current==Moment.Beat&&show.Strokes<2&&show.Strokes==retries){
                    V miss=show.TrapAim(show.TargetTrap)+V.up*.29f;
                    Trace(miss,100);Trace(miss,100,true);Trace(miss,100);
                    if(show.Strokes!=retries)throw new InvalidOperationException("REEL_FAIL off-target tease");
                    retries++;
                }
                if(show.ArcReady&&resume==0){
                    Trace(show.TrapAim(0),.56f);Trace(palm,1,true);
                    for(int j=1;j<=3;j++)Trace(show.TrapAim(j),.42f,true);
                    Trace(palm,1);
                    resume=show.Charged;
                    if(resume!=4)throw new InvalidOperationException("REEL_FAIL sweep interruption "+resume);
                }
            }
            var gesture=Input();
            show.Rehearse(gesture,1f/fps);
            if(show.Current==Moment.Across)
                accentReleased=show.LayerAccentPeak>1.2f&&Abs(show.LayerAccentNow-1)<.001f;
            if(previous!=Moment.Concert&&gestureFrame>fps*24)
                throw new InvalidOperationException($"REEL_FAIL stalled at {previous} step={oldIndex} mask={show.StringMask} wind={show.HarpProgress:F2}");
            frames++;
        }
        if(show.Current!=Moment.Farewell||show.GuidedLeafMask!=0||show.GuidedStringMask!=0||
            show.RainMask!=3||show.StringMask!=7||!show.FreeA||show.Glissandos!=1||show.Gusts!=6||show.Landings!=6||
            show.Strokes!=2||show.SideHits<3||show.WaveClaps!=8||show.InvitationMask!=7||show.ContactMask!=15||!show.DropReturned)
            throw new InvalidOperationException("REEL_FAIL incomplete gesture path");
        string marker=explore?"EXPLORE_PASS":"REEL_PASS";
        if(explore&&(bends!=2||pulls!=3||retries!=2||resume!=4||jars<2||chimes<2))
            throw new InvalidOperationException("REEL_FAIL incomplete exploratory path");
        if(!accentReleased||show.LayerAccentPeak>1.241f||Abs(show.LayerBedMinimum-.90f)>.001f||show.StringContactCount!=3)
            throw new InvalidOperationException("REEL_FAIL new stem balance, recovery or string contacts");
        if(show.ConcertReplyMask!=7||show.ConcertReplyCount!=3||show.LiveConcertReplies!=0||
            show.MaxConcertReplyWaitMs<43.9||show.MaxConcertReplyWaitMs>290)
            throw new InvalidOperationException("REEL_FAIL simulated conducting replies");
        Debug.Log($"PLANT_AUDIO_PASS explore={explore} accent={show.LayerAccentPeak:F3} bed={show.LayerBedMinimum:F3} recovered={accentReleased} contacts={show.StringContactCount} simulatedReplies={show.ConcertReplyCount} mask={show.ConcertReplyMask} maxWaitMs={show.MaxConcertReplyWaitMs:F2}");
        Debug.Log($"{marker} seconds={show.VisitTime-start:F2} frames={frames} assistance=off trialBends={bends} trialPulls={pulls} jars={jars} chimes={chimes} retries={retries} resumed={resume}");
    }
    static void Frame(){
        try{
            show.MonitorFrame(1f/fps,Input());world.CullPlaques();Canvas.ForceUpdateCanvases();
            int count=AudioRenderer.GetSampleCountForCaptureFrame();
            if(count>0){
                var data=new NativeArray<float>(2*count,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
                try{
                    if(!AudioRenderer.Render(data))throw new Exception("Unity did not return the audio");
                    var samples=data.ToArray();var bytes=new byte[4*samples.Length];Buffer.BlockCopy(samples,0,bytes,0,bytes.Length);
                    foreach(float x in samples)peak=Max(peak,Abs(x));
                    output.Write(bytes,0,bytes.Length);soundFrames+=count;
                }finally{data.Dispose();}
            }
            Store(show.monitor,Path.Combine(root,frames.ToString("D5")+".jpg"));
            frames++;
            if(frames%300==0)Debug.Log($"REEL_FRAME {frames} seconds={show.MusicalTime} samples={soundFrames} peak={peak} rainbow={show.RainbowAlpha:F2}");
            if(frames==120&&peak<=.000001f)throw new Exception("Capture was silent");
            if(frames==120&&Math.Abs(AudioSettings.dspTime-origin-4)>.15)throw new Exception("Capture DSP time "+(AudioSettings.dspTime-origin));
            if(gestureFrame>fps*24&&previous!=Moment.Concert)throw new Exception("Unresolved gesture in "+show.Current);
            if(previous==Moment.Farewell&&gestureFrame>57)Stop();
            else if(frames>10800)throw new Exception("Reel exceeded expected length");
        }catch(Exception e){Stop(e);}
    }
}
}
