using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public enum Moment { Welcome,Leaf,Weave,Across,Wind,Crossing,Beat,Concert,Farewell }
public struct Gesture {
    public bool pressed,held,released;
    public V local;
    public Gesture(V p,bool down=false,bool hold=false,bool up=false){local=p;pressed=down;held=hold;released=up;}
}
[RequireComponent(typeof(GardenWorld))]
public sealed partial class RainGarden:MonoBehaviour {
    public Camera monitor;
    public OVRCameraRig headset;
    public TextAsset originalScore;
    public AudioClip[] recordings;
    [InspectorName("合奏舞者")] public GameObject performerPrefab;
    [InspectorName("声部平衡")] public Levels levels=new();
    [Tooltip("连接 Quest Link 时启用。无设备时使用桌面预览。")] public bool questLink;
    [Tooltip("挥手所需的最小速度倍率")][Range(.4f,1.8f)] public float strokeScale=1;
    public Moment Current=>phase;
    public int Progress=>n;
    public int[] Played=>audioTrack.hits;
    public int Responses=>audioTrack.entries;
    public float MusicalTime=>audioTrack.Now;
    public float Age=>age;
    public int Area=>area;
    public bool IsPaused=>paused;
    public bool IsXR=>xr;
    public bool IsAligning=>aligning;
    public V Focus=>w.Center(area);
    public V Aim=>aim;
    public string Instruction=>hint;
    public bool NeedsHelp=>!string.IsNullOrEmpty(hint);
    internal GardenWorld w;
    RainAudio audioTrack;
    Dew fx;
    Titles titles;
    Moment phase;
    int n,area;
    float dt,age,time;
    static readonly int PlantWind=Shader.PropertyToID("_RGPlantWind");
    bool paused,xr,allowStroke=true;
    V aim;
    string hint="";
    Gesture hand;
    Transform eye;
    static V Y(float h)=>V.up*h;
    V A(float x,float y,float z=0)=>w.At(0,x,y,z);
    V B(float x,float y,float z=0)=>w.At(1,x,y,z);
    V C(float x,float y,float z=0)=>w.At(2,x,y,z);
    static float Ease(float a,float b,float t){float f=InverseLerp(a,b,t);return f*f*(3-2*f);}
    void Awake(){
        w=GetComponent<GardenWorld>();eye=monitor.transform;
        audioTrack=new RainAudio(w,recordings,originalScore,levels);
        audioTrack.Pulse=Speak;fx=new Dew(w);petals=new Petals();lenses=new Lenses();
        titles=new Titles();PrepareDance();InitPlatform();Restart();
    }
    void OnDestroy(){
        Shader.SetGlobalVector(FlourishLight,Vector4.zero);
        Shader.SetGlobalVector(PlantWind,Vector4.zero);
        AudioListener.pause=false;Shader.SetGlobalFloat("_RGDay",0);Shader.SetGlobalFloat("_RGRain",0);Shader.SetGlobalFloat("_RGFloor",0);Shader.SetGlobalFloat("_RGDissolve",0);
        weather.Dispose();Shader.SetGlobalFloat(Temperature,0);Shader.SetGlobalFloat("_RGWaterTime",0);
        audioTrack?.Dispose();fx?.Dispose();petals?.Dispose();lenses?.Dispose();titles?.Dispose();StopPlatform();
    }
    void Set(Moment value){
        if(spatialPointer&&wasDown&&(value==Moment.Wind||value==Moment.Beat))latched=true;
        phase=value;age=0;n=0;hadHand=false;handDelta=handSpeed=V.zero;
        encore=false;ProgressMade();
        area=phase<=Moment.Weave?0:phase<=Moment.Wind?1:2;
        framed=false;foundStage=false;trailCount=0;
        if(area!=2)insideC=false;
    }
    void Restart(){
        checkingSave=false;committed=null;
        Pause(false);time=0;area=0;rain=1;draft=0;
        Shader.SetGlobalVector(PlantWind,Vector4.zero);
        audioTrack.Reset();ResetMotion();ResetSilk();ResetWind();ResetBeat();ResetDirector();ResetDance();
        Array.Clear(ring,0,ring.Length);Shader.SetGlobalFloat("_RGDay",0);Shader.SetGlobalFloat("_RGRain",1);
        mouseRate=0;blocked=rayReady=false;placementNotice=0;localOnlyHint=null;StopHaptic();
        if(dancer)dancer.gameObject.SetActive(false);
        lenses.Flush();petals.Flush();fx.Flush();
        Set(Moment.Welcome);ResetWeather();
    }
    public void Pause(bool yes){
        paused=yes;AudioListener.pause=yes;
        if(yes){InterruptPointer();StopHaptic();}
    }
    void Update(){
        if(underTest)return;
        float step=Min(.08f,Time.unscaledDeltaTime);
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if(!xr&&DesktopFrame(step))return;
#endif
        if(!ReadControls(step,out var input))return;
        if(xr&&time==0&&phase==Moment.Welcome)Debug.Log("RAIN_VISIT ready=1 start=water intro=interactive");
        frameStats?.Frame(phase,Time.unscaledDeltaTime);
        Advance(input,step);
    }
    bool underTest;
#if UNITY_EDITOR
    public int PluckSamples=>audioTrack.pluckSamples;
    public int VioletSamples=>audioTrack.trebleStarts;
    public int Loops(int part,int plant)=>audioTrack.loops[part,plant];
    public float PipeGain=>audioTrack.pipeGain;
    public float AriaGain=>audioTrack.AriaGain;
    public AriaMap CodaMap=>audioTrack.codaMap;
    public int ConcertEvents=>audioTrack.ConcertEvents;
    public float BeatPhase=>audioTrack.DancePhase;
    public float Swelling=>audioTrack.swelling;
    public int Layer(int part)=>audioTrack.Layer(part);
    public long EntryFrame=>audioTrack.EntryFrame;
    public long OriginFrame=>audioTrack.OriginFrame;
    public AriaMap RecordingMap=>audioTrack.recordingMap;
    public int PlayingStems=>audioTrack.PlayingStems;
    public double GridErrorMs=>audioTrack.maxGridMs;
    public int QuantizedNotes=>audioTrack.scheduledNotes;
    public int AriaFrame=>audioTrack.AriaFrame;
    public double ConcertPosition=>audioTrack.ConcertPosition;
    public float AriaPosition=>(float)ConcertPosition;
    public double AriaOffsetMs=>audioTrack.maxAriaMs;
    public int AriaReads=>audioTrack.sampleReads;
    public void ProbeWind(int index)=>audioTrack.ProbeWind(index);
    public void MonitorBridge(){
        if(!Application.isBatchMode||phase!=Moment.Beat)throw new InvalidOperationException();
        charged=8;BeginFill();
    }
    public System.Action PreviewFrame;
    void LateUpdate(){PreviewFrame?.Invoke();}
    public void MonitorAudio(int chapter){
        underTest=true;allowStroke=true;Restart();
        if(chapter==0)return;
        if(!Application.isBatchMode)throw new InvalidOperationException();
        if(chapter==5){
            OpenEnsemble();Set(Moment.Beat);Strokes=2;SideHits=3;
            audioTrack.HarpWind(.85f);audioTrack.Petal(2);
            audioTrack.Blow(1);audioTrack.Drop(0);return;
        }
        OpenEnsemble();Set(Moment.Concert);
        audioTrack.EndRain(chapter==9?audioTrack.score.harp+19:RainAudio.Entry);
        if(chapter!=9)audioTrack.ConcertFanfare();
        audioTrack.Tick(true,rain);
    }
    public void MonitorFrame(float step,Gesture input=default){blocked=false;allowStroke=true;Advance(input,step);}
    public void Rehearse(Gesture input,float step){
        if(!Finite(step)||step<=0)return;
        // Direct rehearsal gestures are already projected. RehearseRay runs
        // the real ray validation and tracking interruption code separately.
        underTest=true;blocked=false;allowStroke=true;audioTrack.Simulate(step);Advance(input,step);
    }
    // Isolate the concert cue dispatcher, plant rigs and real mesh uploads
    // from the stage, costumes, overlay, gesture handling and Editor loop.
    public void RehearsePlantFrame(float step){
        if(!underTest||phase!=Moment.Concert||!Application.isBatchMode)
            throw new InvalidOperationException("Start a batch concert before profiling plants.");
        dt=step;time+=dt;age+=dt;
        audioTrack.Simulate(dt);audioTrack.BeginFrame(dt);
        fx.Begin(eye);
        audioTrack.Tick(true,0);
        AnimatePlants();
        lenses.Flush();petals.Flush();fx.Flush();
    }
#endif
    void Advance(Gesture input,float step){
        if(paused||!Finite(step)||step<=0)return;
        bool invalid=blocked||!Finite(input.local);
        if(invalid){input=default;CancelContact();allowStroke=false;}
        dt=step;time+=step;age+=step;hapticTime+=step;hand=input;audioTrack.BeginFrame(step);
        hint="";hoverAmount=processRequest=0;guideVisible=false;fx.Begin(eye);
        bool transfer=phase==Moment.Across||phase==Moment.Crossing;
        bool guide=phase<Moment.Concert&&!transfer&&ClimaxAge<0&&!InReach(area);
        // Keep the score running through tracking interruptions. Freeze
        // both the timeout and an automatic thread already in flight.
        if(guide||rotating||controllerAway||invalid||xr&&latched){
            lastProgress+=step;
            if(guidePullAt>=0)guidePullAt+=step;
        }
        stretch=-1;
        if(guide||transfer||rotating){
            bool recalling=area>0&&!rotating&&!controllerAway&&!latched&&ValidRay(pointer);
            if(hadHand||grip>=0)CancelContact();
            if(recalling)RecallPlants(pointer,hand.pressed);
            else if(spatialPointer&&hand.held)latched=true;
            hand=default;
        }
        MotionInput();
        if(guide||transfer||rotating||invalid||xr&&latched||controllerAway)hadHand=false;
        ResolveAim();
        aim=Magnetized?hoverPoint:w.beds[area].TransformPoint(hand.local);
        draft=MoveTowards(draft,0,dt*1.2f);
        if(guide){
            if(phase==Moment.Weave&&FreeA)FinishHarp(FacingNext);
            else if(phase==Moment.Beat)SuspendBeat();
            else if(phase==Moment.Wind&&FreeB)FinishWind(FacingNext);
            hint=Direction(area);Guide(Focus);
            hadHand=false;
        }else if(transfer)Transfer();
        else if(phase<=Moment.Weave)Rain();
        else if(phase==Moment.Wind)Pipes();
        else if(phase==Moment.Beat)BeatGarden();
        else if(phase==Moment.Concert)Concert();
        else if(!spatialPointer&&hand.pressed){Restart();return;}
        if(!guide&&!transfer&&!rotating&&!invalid&&(phase<=Moment.Weave||phase==Moment.Wind)){
            DrawCursor();
        }
        if(!guide&&!transfer&&!rotating&&phase<Moment.Concert&&hadHand&&ClimaxAge<0)PointerTrail(aim);
        if(phase!=Moment.Wind||guide)audioTrack.Breeze(w.Center(1),0);
        audioTrack.Tension(aim,stretch,dt);
        Shader.SetGlobalFloat("_RGRain",rain);
        audioTrack.Tick(phase!=Moment.Welcome&&phase!=Moment.Farewell,rain);
        Mood();
        AnimatePlants();Answer();
        foreach(var p in w.pitchers)fx.Cradle(p,.127f);
        foreach(var p in w.leaves)fx.Cradle(p,.093f);
        foreach(var p in w.spires)fx.Cradle(p,.073f);
        foreach(var p in w.pipes)fx.Cradle(p,.088f);
        foreach(var p in w.rosettes)fx.Cradle(p,.124f);
        for(int i=0;i<8;i++){
            var pos=w.traps[i].localPosition;
            fx.Contact(C(pos.x,.004f,pos.z),.148f*w.beds[2].lossyScale.x,.35f);
        }
        if(phase<Moment.Concert&&ClimaxAge<0)SkyVoices(.095f);
        fx.Weather(time,rain,draft,ClimaxAge);
        Companion(guide||transfer);
        Coach(guide||transfer);
        if(time<placementNotice&&localOnlyHint!=null&&phase==Moment.Welcome&&!BendingLeaf)hint=localOnlyHint;
        ShowSavedFrames();
        UpdateHaptic(step);
        lenses.Flush();petals.Flush();fx.Flush();titles.Draw(this,eye,spatialPointer,step);
    }
    float rain=1,draft;
    readonly float[,] ring=new float[5,8];
    void Speak(int type,int index,float force){
        ring[type,index]=Max(ring[type,index],force);
        if(phase==Moment.Concert)ConcertPlant(type,index,force);
    }
    bool Struck(V pad,float radius){
        if(rotating)return false;
        if(hand.pressed)return V.Distance(hand.local,pad)<radius;
        return allowStroke&&handDelta.magnitude>.075f*dt&&SegmentGap(pad,hand.local-handDelta,hand.local)<radius;
    }
    static float SegmentGap(V p,V a,V b){
        var d=b-a;float u=Clamp01(V.Dot(p-a,d)/Max(.000001f,d.sqrMagnitude));
        return (p-a-d*u).magnitude;
    }
}
}
