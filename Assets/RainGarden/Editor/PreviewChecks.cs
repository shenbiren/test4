using System;
using UnityEngine;
using UnityEditor;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEditor.SceneManagement;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain.Editor {
[InitializeOnLoad]
public static class PreviewChecks {
    const string SessionKey="Ningbo.RunPreview";
    static PreviewChecks(){
        if(SessionState.GetBool(SessionKey,false))EditorApplication.update+=Update;
    }
    public static void PlantAndRunPlay(){Exhibition.UpdatePlanting();RunPlay();}
    public static void LayoutAndRunPlay(){Exhibition.Replan();RunPlay();}
    public static void RefreshAndRunPlay(){Exhibition.Install();RunPlay();}
    public static void RunPlay(){
        var scene=EditorSceneManager.OpenScene(Exhibition.Scene);
        QuestGardenBuild.InspectScene(scene);
        if(Application.isBatchMode)Exhibition.VisitorPlan();
        EditorApplication.update+=StartWhenReady;
        startTime=EditorApplication.timeSinceStartup;
    }
    static double startTime;
    static void StartWhenReady(){
        if(EditorApplication.isUpdating||EditorApplication.isCompiling||EditorApplication.timeSinceStartup-startTime<2.0)return;
        EditorApplication.update-=StartWhenReady;
        SessionState.SetBool(SessionKey,true);
        EditorApplication.update-=Update;EditorApplication.update+=Update;
        EditorApplication.EnterPlaymode();
    }
    static RainGarden show;
    static GardenWorld garden;
    static int frames;
    static System.Collections.IEnumerator rehearsal;
    static int resumeFrame;
    static bool renderingAudio;
    static void Check(bool ok,string what){
        if(!ok)throw new InvalidOperationException("GARDEN_FAIL "+what+" @ "+show.Current+" "+show.Progress+" "+show.Age);
        Debug.Log("GARDEN_OK "+what);
    }
    static void Update(){
        if(!SessionState.GetBool(SessionKey,false)||!Application.isPlaying||EditorApplication.isCompiling||EditorApplication.isPaused)return;
        show=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
        if(++frames<18)return;
        try{
            if(!show)throw new InvalidOperationException("GARDEN_FAIL missing active RainGarden component");
            garden=show.GetComponent<GardenWorld>();
            if(rehearsal==null){
                if(!SoundCheck())return;
                show.MonitorAudio(0);
                rehearsal=Array.IndexOf(Environment.GetCommandLineArgs(),"-gardenMusicOnly")>=0?RenderConcert():Test();
            }else if(Time.frameCount<resumeFrame){
                EditorApplication.QueuePlayerLoopUpdate();
                return;
            }
            // Hold screenshot poses for two frames. The mixer needs one
            // player loop between submitting voices and reading each block.
            if(rehearsal.MoveNext()){
                resumeFrame=Time.frameCount+(renderingAudio?1:2);
                EditorApplication.QueuePlayerLoopUpdate();
                return;
            }
            rehearsal=null;SessionState.SetBool(SessionKey,false);
            Debug.Log((Array.IndexOf(Environment.GetCommandLineArgs(),"-gardenMusicOnly")>=0?"GARDEN_MUSIC_ONLY ":"GARDEN_PASS ")+DateTime.UtcNow);
            EditorApplication.Exit(0);
        }catch(Exception ex){SessionState.SetBool(SessionKey,false);Debug.LogException(ex);EditorApplication.Exit(1);}
    }
    static float peak;
    static readonly float[] output=new float[1024];
    static int pass;
    static int locked,probe;
    static double lastDsp,fromDsp,start;
    static bool SoundCheck(){
        if(frames==18){
            start=EditorApplication.timeSinceStartup;
            MusicReview.Assets(show);
            lastDsp=fromDsp=AudioSettings.dspTime;
            show.MonitorAudio(5);
        }
        double now=AudioSettings.dspTime;
        if(EditorApplication.timeSinceStartup-start>17){throw new Exception("GARDEN_AUDIO no live mixer in batch");}
        show.MonitorFrame(Clamp((float)(now-lastDsp),.001f,.08f));lastDsp=now;
        if(pass==0&&now-fromDsp>.4){
            if(show.PlayingStems==5)locked++;
            if(now-fromDsp>.45+probe*.173)show.ProbeWind(probe++);
        }
        AudioListener.GetOutputData(output,0);
        if(now-fromDsp>.3)foreach(float a in output)peak=Max(peak,Abs(a));
        if(now-fromDsp<(pass==0?2.61:3.57))return false;
        Debug.Log("GARDEN_AUDIO "+(pass==0?"plants":"aria")+" peak "+peak+" elapsed "+show.MusicalTime+" sample rate "+AudioSettings.outputSampleRate);
        Check(peak>.0003f&&peak<1,"live output range "+pass);
        if(pass==1){
            Check(show.AriaReads>3&&show.AriaFrame>0,"live original recording on PCM cursor");
            return true;
        }
        Check(locked>=3&&show.QuantizedNotes>=16&&show.GridErrorMs<=.011&&show.PluckSamples==0,"all five stems running on one DSP cursor "+locked);
        Debug.Log($"STEM_SYNC_PASS identicalReads={locked} notes={show.QuantizedNotes} gridMaxMs={show.GridErrorMs:F6} pluck={show.PluckSamples}");
        show.MonitorAudio(9);pass++;fromDsp=now;peak=0;
        return false;
    }
    static void Step(float t=.0333f)=>show.Rehearse(default,t);
    static void Wait(float t){while(t>.00001f){Step(Min(t,.05f));t-=.05f;}}
    static void Tap(V p){show.Rehearse(new Gesture(p,true,true),.025f);show.Rehearse(new Gesture(p,false,false,true),.025f);}
    static V Project(V p)=>Reel.Point(show,p);
    static void Shot(string label){
        garden.CullPlaques();Canvas.ForceUpdateCanvases();
        if(label=="Clearing"||label.StartsWith("D",StringComparison.Ordinal))
            Exhibition.Capture(show.monitor,label,img=>CheckPerformer(label,img));
        else Exhibition.Capture(show.monitor,label);
        Debug.Log("SHOT "+label+" "+show.Current+" "+show.MusicalTime+" frame="+Time.frameCount);
    }
    static bool Finite(V v)=>!float.IsNaN(v.sqrMagnitude)&&!float.IsInfinity(v.sqrMagnitude);
    static bool InFrame(V v)=>Finite(v)&&v.z>0&&v.x>0&&v.x<1&&v.y>0&&v.y<1;
    static void CheckPerformer(string label,Texture2D image){
        var cam=show.monitor;
        var root=show.DancerRoot;
        Check(root&&root.gameObject.activeInHierarchy&&Finite(root.position)&&Finite(root.lossyScale)&&
            Abs(Quaternion.Dot(root.rotation,root.rotation)-1)<.002f,label+" valid dancer root");
        float scale=root.lossyScale.y;
        Check(scale>.24f&&scale<=.561f&&InFrame(cam.WorldToViewportPoint(root.position)),
            $"{label} root on stage at {root.position}, scale {scale:F4}");
        var planes=GeometryUtility.CalculateFrustumPlanes(cam);
        var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach(string name in new[]{"Body","Dress","Face","Hair"}){
            var skin=Array.Find(skins,r=>r.name==name);
            Check(skin&&skin.enabled&&skin.gameObject.activeInHierarchy&&skin.sharedMesh&&
                skin.updateWhenOffscreen&&!skin.forceRenderingOff&&(cam.cullingMask&(1<<skin.gameObject.layer))!=0,
                label+" active skin "+name);
            Bounds box=skin.bounds;
            float size=box.size.magnitude/scale;
            Check(Finite(box.center)&&Finite(box.size)&&size>.08f&&size<8&&
                V.Distance(box.center,root.position)<scale*3&&GeometryUtility.TestPlanesAABB(planes,box),
                $"{label} {name} world bounds {box}");
        }
        for(int i=0;i<2;i++){
            var palm=show.DancerPalm(i);
            Check(palm&&palm.gameObject.activeInHierarchy&&Finite(palm.position),label+" valid palm "+i);
            V viewport=cam.WorldToViewportPoint(palm.position);
            float distance=V.Distance(root.position,palm.position)/scale;
            Check(InFrame(viewport)&&distance>.35f&&distance<2.4f,
                $"{label} palm {i} world={palm.position} viewport={viewport}");
        }
        if(label=="DRainbowRise"){
            var rig=root.GetComponentsInChildren<Transform>(true);
            foreach(string side in new[]{".L",".R"}){
                var shin=Array.Find(rig,b=>b.name=="lower_leg"+side);
                var foot=Array.Find(rig,b=>b.name=="foot"+side.ToLowerInvariant());
                var toes=Array.Find(rig,b=>b.name=="toes"+side);
                Check(shin&&foot&&toes&&V.Dot((foot.position-shin.position).normalized,
                    (toes.position-foot.position).normalized)>.86f,label+" pointed instep "+side);
            }
        }
        CheckBodyPixels(label,image,skins,scale);
    }
    static void CheckBodyPixels(string label,Texture2D image,SkinnedMeshRenderer[] skins,float scale){
        var cam=show.monitor;
        var chest=show.DancerChest;
        Check(chest&&show.DancerHead&&InFrame(cam.WorldToViewportPoint(chest.position))&&
            InFrame(cam.WorldToViewportPoint(show.DancerHead.position)),label+" chest and head visible");
        // Use the exact image sent to the JPEG encoder. Re-render without the
        // skins, retaining the hand lights, water, ribbons and petals in both.
        V p=cam.WorldToScreenPoint(chest.position);
        float unit=V.Distance(p,cam.WorldToScreenPoint(chest.position+cam.transform.up*scale));
        int x0=Max(0,FloorToInt(p.x-.20f*unit)),x1=Min(image.width,CeilToInt(p.x+.20f*unit));
        int y0=Max(0,FloorToInt(p.y-.34f*unit)),y1=Min(image.height,CeilToInt(p.y+.18f*unit));
        int area=(x1-x0)*(y1-y0);
        Check(area>500,label+" projected torso area "+area);
        var visible=image.GetPixels32();
        var old=RenderTexture.active;
        bool[] hidden=Array.ConvertAll(skins,s=>s.forceRenderingOff);
        try{
            foreach(var skin in skins)skin.forceRenderingOff=true;
            cam.Render();
            RenderTexture.active=cam.targetTexture;
            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
        }finally{
            RenderTexture.active=old;
            for(int i=0;i<skins.Length;i++)skins[i].forceRenderingOff=hidden[i];
        }
        var background=image.GetPixels32();
        int changed=0,bright=0;
        for(int y=y0;y<y1;y++)for(int x=x0;x<x1;x++){
            int index=y*image.width+x;
            Color32 a=visible[index],b=background[index];
            if(Abs(a.r-b.r)+Abs(a.g-b.g)+Abs(a.b-b.b)<60)continue;
            changed++;
            if(a.r+a.g+a.b>360&&a.b>100)bright++;
        }
        Check(changed>area*.10f&&bright>area*.035f,
            $"{label} skin pixel difference {changed}/{area}, bright costume {bright}, frame={Time.frameCount}");
    }
    sealed class Tour {
        readonly Transform[] bones;
        readonly Quaternion[] start;
        readonly float[] range;
        bool first=true;
        V previous;
        float pathLength,maxY,maxRainbow,finalDistC,minDistA=float.MaxValue,minDistB=float.MaxValue;
        float clearance=float.MaxValue;
        public Tour(){
            bones=show.DancerRoot.GetComponentsInChildren<Transform>(true);
            start=new Quaternion[bones.Length];range=new float[bones.Length];
        }
        public void Track(){
            if(!show.OnStage)return;
            var p=show.DancerRoot.position;
            if(!Finite(p))throw new InvalidOperationException("Non-finite flight at "+show.MusicalTime);
            if(!first)pathLength+=V.Distance(p,previous);
            previous=p;
            minDistA=Min(minDistA,V.Distance(p,garden.Center(0)));
            minDistB=Min(minDistB,V.Distance(p,garden.Center(1)));
            maxY=Max(maxY,p.y);
            float t=show.MusicalTime;
            float height=p.y-(garden.beds[2].position.y-.70f);
            if(height<.84f||height>2.41f||height>2.16f&&(show.AriaPosition<32||show.AriaPosition>44))
                throw new InvalidOperationException($"Flight altitude {height:F3} at {t:F3}");
            if(V.Dot(p-show.monitor.transform.position,garden.beds[2].forward)<.53f)
                throw new InvalidOperationException("Flight behind guest at "+t);
            finalDistC=V.Distance(p,garden.Center(2));
            if(show.AriaPosition>=4&&show.AriaPosition<=49.5f)maxRainbow=Max(maxRainbow,show.RainbowAlpha);
            clearance=Min(clearance,V.ProjectOnPlane(p-show.monitor.transform.position,V.up).magnitude);
            for(int i=0;i<bones.Length;i++){
                var q=bones[i].localRotation;
                if(!(Abs(Quaternion.Dot(q,q)-1)<.002f)||!Finite(bones[i].position))
                    throw new InvalidOperationException("Invalid bone "+bones[i].name+" at "+show.MusicalTime);
                if(first)start[i]=q;
                range[i]=Max(range[i],Quaternion.Angle(q,start[i]));
            }
            first=false;
        }
        public void Verify(){
            Debug.Log($"GARDEN_TOUR pathLength={pathLength:F3} minDistA={minDistA:F3} minDistB={minDistB:F3} "+
                $"maxY={maxY:F3} finalDistC={finalDistC:F3} maxRainbow={maxRainbow:F3} clearance={clearance:F3}");
            Check(pathLength>=24&&maxY>=2.16f&&maxY<=2.41f&&finalDistC<.8f,"forward semicircle and dome");
            Check(clearance>=.719f,"visitor clearance");
            Check(maxRainbow>.95f&&show.RainbowAlpha<.05f,"harp spectrum fades at farewell");
            void Joint(string name,float degrees){
                int i=Array.FindIndex(bones,b=>b.name==name);
                Check(i>=0&&range[i]>degrees,name+" pose range "+(i<0?"missing":range[i].ToString("F2")));
            }
            foreach(string joint in new[]{"hips","spine","spine.001","chest","neck","hair"})Joint(joint,3);
            foreach(string side in new[]{".L",".R"}){
                Joint("shoulder"+side,3);Joint("upper_arm"+side,30);Joint("lower_arm"+side,10);
                Joint("hand"+side,5);Joint("upper_leg"+side,24);Joint("lower_leg"+side,12);
                Joint("foot"+side.ToLowerInvariant(),3);Joint("toes"+side,3);
                foreach(string family in new[]{"chibang","buliao","bianzi","qunzi"}){
                    int chains=0,tips=0;
                    for(int j=0;j<bones.Length;j++){
                        var bone=bones[j];
                        if(!bone.name.StartsWith(family+side,StringComparison.Ordinal)||bone.name.EndsWith("_end"))continue;
                        if(range[j]<.4f)continue;
                        if(bone.parent.name.StartsWith(family,StringComparison.Ordinal))tips++;
                        else chains++;
                    }
                    Check(chains>=(family=="chibang"?2:1)&&tips>=2,$"{family}{side} animated chains={chains} descendants={tips}");
                }
            }
            Joint("qunzi",1);Joint("qunzi.001",1);Joint("qunzi.010",1);
        }
    }
    static void WalkTo(int station){
        for(int k=0;k<360;k++){
            Reel.Navigate(show,station,1/60f);Step(1/60f);
            if((station==1&&show.Current==Moment.Wind)||(station==2&&show.Current==Moment.Beat))break;
        }
        Check(show.AtStation(station),"visitor reaches "+station);
    }
    static void Stand(float wait,string label){
        var cam=show.monitor;var pos=cam.transform.position;var rot=cam.transform.rotation;
        float lens=cam.fieldOfView;
        Wait(wait);
        Check(cam.transform.position==pos&&cam.transform.rotation==rot&&cam.fieldOfView==lens,"no forced camera "+label);
    }
    // Virtual devices exercise the exact Input System path, including bindings.
    static void DesktopBindings(){
        if(!Application.isBatchMode)return;
        var keys=InputSystem.AddDevice<Keyboard>();var mouse=InputSystem.AddDevice<Mouse>();
        var cam=show.monitor.transform;
        V origin=cam.position;Quaternion look=cam.rotation;
        var f=Quaternion.Euler(0,look.eulerAngles.y,0);
        try{
            void Send(Key key,V expected){
                var p=cam.position;
                InputSystem.QueueStateEvent(keys,new KeyboardState(key));
                InputSystem.Update();show.PollDesktop(.05f);
                Check(V.Distance(cam.position-p,expected*.062f)<.002f,"Input System "+key+" moves along correct axis");
            }
            Send(Key.W,f*V.forward);Send(Key.S,f*V.back);
            Send(Key.A,f*V.left);Send(Key.D,f*V.right);
            Send(Key.E,V.up);Send(Key.Q,V.down);
            Check(V.Distance(origin,cam.position)<.003f,"reversible desktop motion");
            InputSystem.QueueStateEvent(keys,new KeyboardState());
            InputSystem.Update();
            void Press(Key k){
                InputSystem.QueueStateEvent(keys,new KeyboardState(k));InputSystem.Update();show.PollDesktop(.025f);
                InputSystem.QueueStateEvent(keys,new KeyboardState());InputSystem.Update();show.PollDesktop(.025f);
            }
            Step();
            Press(Key.P);Check(show.IsPaused&&AudioListener.pause,"P pauses desktop and listener");
            float stop=show.Age;Step();Check(show.Age==stop,"pause holds scene clock");
            Press(Key.P);Check(!show.IsPaused&&!AudioListener.pause,"P resumes while paused");
            Step();Check(show.Age>stop,"desktop resumes");
            Press(Key.R);Check(show.Age==0&&show.Current==Moment.Welcome&&!show.IsPaused,"R restarts");
            void MouseMove(float dx,bool drag,float sample=.02f){
                var move=new MouseState{position=new Vector2(250,250),delta=new Vector2(dx,0)};
                InputSystem.QueueStateEvent(mouse,move.WithButton(MouseButton.Right,drag));
                InputSystem.Update();show.PollDesktop(sample);
            }
            MouseMove(100,false);
            Check(Quaternion.Angle(look,cam.rotation)<.03f,"pointer motion does not turn camera");
            MouseMove(100,true);
            Check(Abs(DeltaAngle(look.eulerAngles.y,cam.eulerAngles.y)-14)<.1f,"right mouse drag rotates manually");
            MouseMove(-100,true);MouseMove(0,false);
            Check(Quaternion.Angle(look,cam.rotation)<.06f,"drag back restores orientation");
            InputSystem.QueueStateEvent(keys,new KeyboardState(Key.Space));InputSystem.Update();
            Check(show.PollDesktop(.02f).pressed,"space activates trigger");
            InputSystem.QueueStateEvent(keys,new KeyboardState());InputSystem.Update();
            Check(show.PollDesktop(.02f).released,"release trigger");
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            InputSystem.Update();Check(show.PollDesktop(.02f).pressed,"left click activates same trigger");
            MouseMove(0,false);
            foreach(int hz in new[]{120,144}){
                bool continuous=true;
                for(int i=0;i<24;i++){
                    MouseMove(i%2==0?2:0,false,1f/hz);
                    if(i>=2)continuous&=show.DesktopStroke;
                }
                Check(continuous,"mouse polling gaps "+hz);
                for(int i=0;i<hz/3;i++)MouseMove(0,false,1f/hz);
                Check(!show.DesktopStroke,"stationary mouse "+hz);
            }
        }finally{
            InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);
        }
    }
    static void CheckCView(){
        var cam=show.monitor.transform;
        var pos=cam.position;var rot=cam.rotation;
        V forward=(garden.Center(2)-pos).normalized;
        V lateral=V.Cross(V.up,forward).normalized;
        void Face(float dot){
            cam.rotation=Quaternion.LookRotation(forward*dot+lateral*Sqrt(1-dot*dot));
        }
        try{
            foreach(int jaw in new[]{0,7}){
                cam.LookAt(garden.AtTrap(jaw));
                Step();
                Check(show.AtStation(2),"looking at outer jaw keeps play live "+jaw);
            }
            Face(.63f);Check(show.AtStation(2),"stay in C above .62");
            Face(.61f);Check(!show.AtStation(2),"leave C below .62");
            Face(.71f);Check(!show.AtStation(2),"no reentry below .72");
            Face(.73f);Check(show.AtStation(2),"reenter C above .72");
            cam.rotation=rot;
            var anchor=show.PlaneAnchor;
            show.Rehearse(new Gesture(new V(.31f,.24f)),.015f);
            cam.position=pos+V.right*.012f;
            show.Rehearse(new Gesture(new V(.33f,.24f)),.015f);
            Check(show.PlaneAnchor==anchor&&show.StrokeVelocity.x>.14f,"micro motion preserves plane and stroke");
            cam.position=pos+V.right*.31f;
            show.Rehearse(new Gesture(new V(.35f,.24f)),.015f);
            Check(show.PlaneAnchor.x>anchor.x&&show.PlaneAnchor.x<anchor.x+.1f&&show.StrokeVelocity.x>.14f,
                "large head shift eases plane without cancelling swing");
            cam.position=garden.At(2,0,.81f,-.49f);cam.LookAt(garden.Center(2));
            Step();
            Check(show.Strokes==0&&(show.Instruction.Contains("退后")||show.Instruction.Contains("远一点")),"close visitor steps back");
        }finally{cam.SetPositionAndRotation(pos,rot);}
        Check(show.AtStation(2),"return to C");
    }
    static void CheckController(){
        Check(show.ReviewTracking(false,true)&&!show.ReviewLeft,"right visitor");
        Check(!show.ReviewTracking(true,false)&&!show.ReviewLeft,"left cannot perform");
        for(int i=0;i<36;i++)Check(show.ReviewTracking(true,true)&&!show.ReviewLeft,"fixed right pointer");
        Check(!show.ReviewRightRequest(true,3)&&!show.ReviewRightRequest(false,3),"no staff commands from right");
        foreach(HapticKind kind in Enum.GetValues(typeof(HapticKind))){
            var onset=RainGarden.SampleHaptic(kind,0);
            Check(onset.x>0&&onset.y>0&&RainGarden.SampleHaptic(kind,.30f)==Vector2.zero,"envelope stops "+kind);
        }
        Check(RainGarden.SampleHaptic(HapticKind.Drop,.08f).y==0&&RainGarden.SampleHaptic(HapticKind.Drop,.125f).y>.45f&&
            RainGarden.SampleHaptic(HapticKind.Drop,.125f).x<.2f,"delayed low-frequency water tail");
        Check(RainGarden.SampleHaptic(HapticKind.TrapSnap,.04f).y==0&&RainGarden.SampleHaptic(HapticKind.TrapSnap,.05f).y>.5f,
            "trap double impulse");
        Check(RainGarden.SampleHaptic(HapticKind.StringPluck,0).x>RainGarden.SampleHaptic(HapticKind.WindBrush,0).x,
            "string frequency above wind");
    }
    static readonly V park=new V(.08f,1.23f,.13f);
    static void FrameAt(V p,float dt,bool press=false,bool held=false,bool release=false){
        show.Rehearse(new Gesture(p,press,held||press,release),dt);
    }
    static void Rest(float duration,float dt,V at){
        for(int k=0;k<CeilToInt(duration/dt);k++)FrameAt(at,dt);
    }
    static void Until(Func<bool> done,float limit,float dt,V pos,string label){
        int frames=CeilToInt(limit/dt);
        while(!done()&&frames-->0)FrameAt(pos,dt);
        Check(done(),label);
    }
    static void DragLeaf(int i,float dt,bool shots){
        V leaf=show.LeafAim(i),cup=show.RimAim(i);
        Rest(.61f,dt,leaf);
        Check(!show.Dripping&&!show.BendingLeaf&&show.RainMask==i,"hover leaves control with visitor "+i);
        leaf=show.LeafAim(i);
        FrameAt(leaf,dt,true);
        Check(show.BendingLeaf&&!show.Dripping&&!show.NeedsHelp,"capture without dropping "+i);
        int frames=CeilToInt(.6f/dt);
        float start=show.LeafTurn(i);
        for(int k=1;k<=frames;k++){
            FrameAt(V.Lerp(leaf,cup,k/(float)frames),dt,false,true);
            if(k==frames/2){
                Check(show.BendingLeaf&&Abs(show.LeafTurn(i)-start)>1&&show.ProcessStrength>.01f,"physical bend "+i);
                if(shots)Shot(i==0?"ALeafTurn":"ALeafSecond");
            }
        }
        Check(show.Dripping&&!show.BendingLeaf&&show.RainMask==i,"tip locks at cup "+i);
        FrameAt(cup,dt,false,false,true);
        if(shots&&i==0){
            Rest(.095f,dt,cup);
            Check(show.Dripping&&!show.TitleVisible&&show.DropSize>.015f,"visible slide before title");
            Shot("ALeafDrop");
        }
        Until(()=>show.RainMask==(i==0?1:3),.69f,dt,cup,"hand-caught rain "+i);
        Check(show.GuidedLeafMask==0,"no guided catch "+i);
        V axis=garden.RestCup(i);
        V landed=garden.beds[0].InverseTransformPoint(show.Droplet);
        V tip=garden.beds[0].InverseTransformPoint(garden.tips[i].position);
        Check((axis-landed).magnitude<.001f&&V.ProjectOnPlane(tip-axis,V.up).magnitude<.001f,
            $"centred leaf release {i} error={(axis-landed).magnitude*1000:F3} mm");
    }
    static void CheckPlanting(){
        var bed=garden.beds[0];
        for(int b=0;b<2;b++){
            var root=garden.beds[b];
            float maxX=0;
            foreach(var f in root.GetComponentsInChildren<MeshFilter>(true)){
                if(!f.sharedMesh)continue;
                var matrix=root.worldToLocalMatrix*f.transform.localToWorldMatrix;
                foreach(V p in f.sharedMesh.vertices)maxX=Max(maxX,Abs(matrix.MultiplyPoint3x4(p).x));
            }
            Check(maxX<=.81f,$"bed {b} live mesh half width {maxX:F5} m");
        }
        for(int i=0;i<6;i++){
            if(i>=2)Check(garden.spires[i].localPosition.z<garden.spires[i-2].localPosition.z&&
                garden.beads[i].position.y<garden.beads[i-2].position.y,"rear sundew taller "+i);
            var pipe=garden.pipes[i].localPosition;
            var rosette=garden.rosettes[i].localPosition;
            Check(Abs(pipe.x+.65f-.26f*i)<.0001f&&Abs(pipe.x-rosette.x)<.0001f&&
                pipe.z>rosette.z,"one pipe directly behind each violet "+i);
        }
        for(int i=0;i<2;i++){
            V cup=garden.RestCup(i);
            float above=float.PositiveInfinity;
            for(int row=0;row<3;row++){
                var line=garden.SilkCurve(row);
                float u=InverseLerp(bed.InverseTransformPoint(line.At(0)).x,
                    bed.InverseTransformPoint(line.At(1)).x,cup.x);
                var contact=bed.InverseTransformPoint(line.At(u));
                float gap=contact.y-cup.y;
                Check(Abs(contact.z-cup.z)<.001f&&gap>.03f&&above-gap>.08f,
                    $"strand {row} intersects drop axis {i} at {gap:F4} m above cup");
                above=gap;
            }
        }
    }
    static void CheckSilk(float dt,bool shots){
        float entered=show.VisitTime;
        Rest(.6f,dt,park);
        Check(!show.TitleVisible&&show.Instruction.Contains("扳机")&&show.SpiritStage==0,"leaf rule on entry");
        if(shots)Shot("A0");
        V leaf=show.LeafAim(0);
        FrameAt(leaf+V.right*.16f,dt);
        Check(show.Magnetized&&V.Distance(show.HitPad,leaf)<.001f&&show.ProcessStrength>0,"first magnetic pad and leaf texture");
        DragLeaf(0,dt,shots);
        Check(show.Layer(0)==1&&show.Layer(1)==0,"first water pulse alone");
        Check(show.FirstRainAt-entered<3&&show.LastHaptic==HapticKind.Drop&&show.SpiritStage==1,"manual water impact and emerging companion");
        Rest(1.25f,dt,park);
        Check(show.TitleVisible&&show.WeatherWeight<-.25f,"first title and cool map");
        if(shots)Shot("ATitle");
        int count=show.RimCalls;
        Tap(show.RimAim(0));Check(show.RimCalls>count,"jar immediately playable");
        if(shots){
            Rest(7.45f,dt,park);
            Check(show.VisitTime-show.FirstRainAt>8&&!show.Dripping&&show.RainMask==1,"no eight-second takeover");
        }
        DragLeaf(1,dt,shots);
        Check(show.Layer(0)==2&&show.Layer(1)==0,"second water pulse precedes harp");
        Rest(.36f,dt,park);
        Check(show.Current==Moment.Weave&&show.RainMask==3&&show.Instruction.Contains("扳机"),"both cups, weaving rule on entry");
        var a=show.BeadAim(0);var b=show.BeadAim(1);
        FrameAt(a,dt,true);
        for(int k=1;k<=16;k++)FrameAt(V.Lerp(a,b,k*.036f),dt,false,true);
        Check(show.Pulling&&show.Tension>.5f&&show.ProcessStrength>.09f,"continuous thread tension");
        if(shots)Shot("AStringDrag");
        FrameAt(V.Lerp(a,b,.59f),dt,false,false,true);
        Check(show.Recoiling&&show.StringMask==0,"elastic release");
        Rest(.145f,dt,park);
        if(shots)Shot("ARecoil");
        Rest(.55f,dt,park);
        for(int row=0;row<3;row++){
            int start=row*2+row%2;
            a=show.BeadAim(start);b=show.BeadAim(start^1);
            FrameAt(a,dt,true);
            float low=0,high=0;
            for(int k=1;k<=50;k++){
                FrameAt(V.Lerp(a,b,k*.02f),dt,false,true);
                if(k==8)low=show.ProcessStrength;
                if(k==34)high=show.ProcessStrength;
            }
            int mask=(2<<row)-1;
            Check(high>low+.05f&&show.StringMask==mask&&show.LastHaptic==HapticKind.StringPluck,"tension to elastic attach "+row);
            FrameAt(b,dt,false,false,true);
            Rest(row==0?2.21f:.58f,dt,b);
            Check(show.StringMask==mask&&show.GuidedStringMask==0&&show.Layer(1)==row+1,
                "one more harp voice per drag "+row);
            if(shots&&row==1)Shot("AWeave");
        }
        Check(!show.FreeA&&show.Instruction.Contains("风"),"wind invitation after all three strands");
        if(shots)Shot("AHarpGuide");
        int hz=RoundToInt(1/dt);
        V middle=show.HarpAim(1);
        FrameAt(middle,dt,true);
        for(int k=0;k<CeilToInt(3.12f/dt);k++)
            FrameAt(middle+V.right*(.046f*Sin(18*k*dt)),dt,false,true);
        FrameAt(middle,dt,false,false,true);
        Check(!show.FreeA&&show.Glissandos==0&&show.HarpProgress==0,"no accumulated rubbing");
        a=middle-V.right*.46f;b=middle+V.right*.46f;
        if(hz==72||hz==144)(a,b)=(b,a);
        FrameAt(a,dt,true);
        int frames=hz==120?1:CeilToInt(.44f/dt);
        for(int k=1;k<=frames;k++)FrameAt(V.Lerp(a,b,k/(float)frames),dt,false,true);
        Check(show.FreeA&&show.PluckedMask==7&&show.Glissandos==1&&show.Layer(1)==4,
            "one side-to-side sweep, including both edges in one frame at 120 Hz");
        Check(show.HarpPower>.65f&&show.ProcessStrength>.01f&&!show.NeedsHelp,"gust, light and tactile reply");
        FrameAt(b,dt,false,false,true);
        Rest(.12f,dt,b);
        if(shots)Shot("AHarpWind");
        FrameAt(b,dt,true);
        for(int k=1;k<=frames;k++)FrameAt(V.Lerp(b,a,k/(float)frames),dt,false,true);
        FrameAt(a,dt,false,false,true);
        Check(show.Glissandos==2&&show.HarpPower>.1f&&!show.NeedsHelp,"free return sweep");
        float expected=(show.adaptivePacing?8:4)*show.BeatLength;
        Until(()=>show.Current==Moment.Across,expected+.1f,dt,park,"release to B");
        Check(show.HarpDwell>=expected&&show.HarpDwell<expected+dt+.002f&&show.SpiritStage==2&&show.VisitTime<69,
            "one complete bar of harp, plus one for active playing when enabled");
    }
    static void CheckWind(float dt,bool shots){
        Rest(.39f,dt,park);
        Check(show.Instruction.Contains("瓶盖")&&show.Instruction.Contains("扳机"),"lift rule on arrival");
        Check(show.Layer(2)==0&&show.Layer(4)==0,"pipe and bell voices wait for the first lift");
        for(int i=0;i<6;i++)Check(show.HoodOpen(i)==0&&(show.WindGuide(i)>.9f)==(i==0),"closed hood "+i);
        if(shots)Shot("B0");
        V low=show.GustAim(0);
        FrameAt(low,dt,true);
        FrameAt(low+new V(.23f,-.13f),dt,false,true);
        FrameAt(low+new V(.23f,-.13f),dt,false,false,true);
        Check(show.Gusts==0&&show.WindMask==0,"sideways and downward movement rejected");
        int hz=RoundToInt(1/dt),mask=0;
        int[] sequence=hz==72||hz==144?new[]{5,2,0,4,1,3}:new[]{0,1,2,3,4,5};
        for(int stage=0;stage<6;stage++){
            int lead=sequence[stage],next=0;
            while((mask&(1<<next))!=0)next++;
            Check(show.NextPipe==next&&show.WindGuide(next)>.9f,"next unopened pipe highlighted "+stage);
            V start=show.GustAim(lead),end=start+V.up*.236f;
            bool held=hz!=90;
            Rest(.13f,dt,start);
            FrameAt(start,dt,held);
            int frames=CeilToInt((held?.25f:.12f)/dt);
            float sent=-1;
            for(int k=1;k<=frames;k++){
                FrameAt(V.Lerp(start,end,k/(float)frames),dt,false,held);
                if(sent<0&&show.Gusts==stage+1)sent=show.VisitTime;
            }
            Check(show.VioletMask==mask&&show.Layer(4)==stage&&show.Landings==stage,"wind before flowers "+stage);
            mask|=1<<lead;
            Check(sent>=0&&show.WindZone==lead&&show.WindMask==mask&&show.ProcessStrength>0&&show.Layer(2)==stage+1,
                "one upward lift opens just pipe "+lead);
            FrameAt(end,dt,false,false,held);
            Rest(.265f,dt,end);
            Check(show.HoodOpen(lead)>.9f&&show.Ribbons>0,"spring followed by pollen "+stage);
            if(shots)Shot("BLift"+(stage+1));
            Rest(1.28f,dt,end);
            float delay=show.BloomTime(lead)-sent;
            Check(delay>.85f&&delay<.94f,$"pollen {lead} delay={delay:F3}");
            Check(show.VioletMask==mask&&show.Landings==stage+1&&show.Layer(4)==stage+1&&
                show.Gusts==stage+1&&show.FreeB==(stage==5),"one bloom and one new bell "+stage);
            if(shots)Shot("BBloom"+(stage+1));
            if(stage==0){
                FrameAt(start,dt,true);FrameAt(end,dt,false,true);FrameAt(end,dt,false,false,true);
                Check(show.Gusts==1&&show.WindMask==mask,"no duplicate lift or adjacent activation");
            }
        }
        Check(show.VioletMask==63&&show.Landings==6&&show.Instruction.Contains("紫花"),"all flowers ready for free wave");
        for(int i=0;i<6;i++)Check(show.WindGuide(i)<.01f&&show.HoodOpen(i)>.98f,"hood remains open "+i);
        Rest(.29f,dt,park);
        if(shots)Shot("BFlowerSea");
        int chimes=show.Chimes;
        Tap(show.VioletAim(2));Check(show.Chimes>chimes&&show.LastHaptic==HapticKind.Petal,"unlocked flower chime");
        var a=show.VioletAim(0);var b=show.VioletAim(5);
        FrameAt(a,dt);
        for(int j=1;j<=16;j++)FrameAt(V.Lerp(a,b,j/16f),dt);
        if(shots)Shot("BWindWave");
        Rest(1.97f,dt,park);
        Check(show.Current==Moment.Wind&&show.NeedsHelp&&show.FlowerWaves>0,"flower wave with persistent guidance");
        float expected=show.adaptivePacing?4.55f+4*show.BeatLength:7.5f;
        Until(()=>show.Current==Moment.Crossing,expected+.1f,dt,park,"flower interlude");
        Check(show.WindDwell>=expected&&show.WindDwell<expected+dt+.002f&&show.SpiritStage==3,
            "flower taps and waves share a single extra bar");
    }
    static void OverlappingLifts(){
        show.assistance=false;
        show.ReviewChapter(1);
        var eye=show.monitor.transform;
        eye.position=HallPlan.Eye(1);eye.LookAt(garden.Center(1));
        const float h=1f/72;
        Rest(.26f,h,park);
        int mask=0;
        float start=show.VisitTime;
        foreach(int i in new[]{3,5,0,2,4,1}){
            var p=show.GustAim(i);
            FrameAt(p,h,true);
            for(int j=1;j<=6;j++)FrameAt(p+V.up*(.028f*j),h,false,true);
            FrameAt(p+V.up*.168f,h,false,false,true);
            mask|=1<<i;
            Check(show.WindMask==mask&&show.Landings==0,"in-flight pollen cannot block the next lift "+i);
        }
        float span=show.VisitTime-start;
        Check(show.Gusts==6&&show.Layer(2)==6&&show.Layer(4)==0&&!show.FreeB,"all six flights overlap");
        Rest(1.45f,h,park);
        Check(show.FreeB&&show.Landings==6&&show.Layer(4)==6&&show.VioletMask==63,"all six flights arrive independently");
        for(int i=0;i<6;i++){
            var p=show.MouthAim(i);
            FrameAt(p,h,true);
            Check(show.LastHaptic==HapticKind.WindBrush,"pipe replay "+i);
            FrameAt(p,h,false,false,true);
            int chimes=show.Chimes;
            p=show.VioletAim(i);
            FrameAt(p,h,true);
            Check(show.LastHaptic==HapticKind.Petal&&show.Chimes>chimes,"violet replay "+i);
            FrameAt(p,h,false,false,true);
        }
        eye.LookAt(garden.Center(2));Step(h);
        Check(show.Current==Moment.Crossing&&show.WindDwell<4*show.BeatLength,
            "looking toward C releases the flower interlude early");
        Debug.Log($"PIPE_REPLAY_PASS order=3/5/0/2/4/1 seconds={span:F3} simultaneous=6 landings=6 replayPads=12");
    }
    static void InspectConcertBeds(){
        // A separate viewer turns to the two side beds during the concert.
        // Simulate the actual gaze for the effects' visibility tests as well.
        show.MonitorAudio(7);
        var eye=show.monitor.transform;
        for(int i=0;i<2;i++){
            eye.position=HallPlan.Eye(i);eye.LookAt(garden.Center(i));
            float t=i==0?5.19f:12.62f;
            while(show.AriaPosition<t)Step(1f/72);
            Check(show.Current==Moment.Concert&&show.OnStage&&show.Played[i*2]>0,"ensemble side view "+i);
            Shot(i==0?"EnsembleA":"EnsembleB");
        }
    }
    static void CheckBeat(float dt,bool shots,bool reverse){
        V above=show.TrapAim(3)+V.up*.23f;
        Rest(.08f,dt,above);
        Check(show.RhythmReady&&show.TargetTrap==3&&show.TrapTime<1&&show.Instruction.Contains("光虫"),"light bug ready on arrival");
        if(shots)Shot("C0");
        FrameAt(above,dt,true);FrameAt(above,dt,false,false,true);
        Check(show.Strokes==0&&show.AwakeTraps==0,"press away from mouth leaves the jaw open");
        Rest(.16f,dt,above);
        if(shots)Shot("CLightBug");
        V middle=show.TrapAim(3);
        FrameAt(middle,dt);
        Check(show.Strokes==1&&show.AwakeTraps==8&&show.TargetTrap==4&&show.RhythmLevel==1,"unpressed first contact is immediate");
        Rest(.11f,dt,middle);
        Check(show.SpiritPoint.y>garden.AtTrap(3).y+.16f,"bug jumps clear of the hinge");
        if(shots)Shot("CDodge");
        FrameAt(show.TrapAim(4),dt,true);
        Check(show.SideReady&&show.Strokes==2&&show.SideHits==0&&show.AwakeTraps==24,"unquantized second tap activates the strong beats");
        Rest(.61f,dt,show.TrapAim(4));
        if(shots)Shot("CCentral");
        int near=reverse?2:5,far=reverse?1:6;
        FrameAt(show.TrapAim(near),dt,true);
        Rest(.51f,dt,show.TrapAim(near));
        Check(show.RhythmLevel==2&&show.SideHits==1&&show.SideReady,"one side joins once, even while hovering");
        FrameAt(show.TrapAim(far),dt);
        Rest(.11f,dt,show.TrapAim(far));
        Check(show.SideHits==2&&!show.ArcReady,"two distinct sides by a free pass");
        if(shots)Shot("CSides");
        FrameAt(show.TrapAim(7-far),dt,true);
        Check(show.SideHits==3&&show.ArcReady&&show.Instruction.Contains("八株")&&show.RhythmLevel==3,"third distinct side opens the golden arc");
        V aboveRow=show.TrapAim(3)+V.up*.23f;
        FrameAt(show.TrapAim(7-far),dt,false,false,true);
        FrameAt(show.TrapAim(3),dt,true);
        FrameAt(show.TrapAim(3),dt,false,false,true);
        Rest(.38f,dt,aboveRow);
        Check(show.Charged==0,"the line starts at an end");
        if(shots)Shot("CArc");
        int Jaw(int i)=>reverse?7-i:i;
        V Pad(int i)=>show.TrapAim(Jaw(i));
        FrameAt(Pad(0),dt,true);
        for(int j=1;j<=3;j++){
            int count=CeilToInt(.112f/dt);
            for(int k=1;k<=count;k++)FrameAt(V.Lerp(Pad(j-1),Pad(j),k/(float)count),dt,false,true);
        }
        Check(show.Charged==4,"four mouths chase the wand");
        if(shots)Shot("CChase");
        FrameAt(Pad(3),dt,false,false,true);
        Rest(.44f,dt,aboveRow);
        Check(show.Charged==4&&show.NextCharge==Jaw(4),"release preserves the next jaw");
        if(shots)Shot("CResume");
        FrameAt(Pad(4),dt,true);
        FrameAt(Pad(6),dt,false,true);
        Check(show.Charged==7,"fast sample traverses a skipped mouth");
        FrameAt(Pad(7),dt,false,true);
        float duration=show.FillDuration,brakingAt=show.RainTime;
        Check(show.Charged==8&&show.AwakeTraps==255&&show.ClimaxAge>=0&&!show.Hushed,"eight jaws commit a continuous fill");
        Check(duration>=4*show.BeatLength-.02f&&duration<=8*show.BeatLength+.25f,"full bar queued against the running pulse");
        float[] offsets={0,1,1.5f,2,2.5f,3,3.5f,3.75f};
        int claps=0,budget=CeilToInt(9/dt);
        bool launch=false,rewind=false,cocoon=false;
        while(show.Current==Moment.Beat&&budget-->0){
            float age=show.ClimaxAge;
            if(show.WaveClaps!=claps){
                float expected=(4-offsets[claps])*show.BeatLength;
                Check(show.WaveClaps==claps+1&&show.LastWaveTrap==Jaw(claps)&&
                    Abs(show.FillLeft-expected)<=dt+.002f,"graded fill clap "+claps);
                if(++claps==4&&shots)Shot("CFill");
            }
            if(!launch&&age>=.29f){
                float drift=show.RainTime-brakingAt;
                Check(drift>0&&drift<age&&show.RainLift==0&&!show.Hushed,"drops slow while music keeps playing");
                if(shots)Shot("CLaunch");
                launch=true;
            }
            if(!rewind&&age>=1.61f){
                Check(show.Rewinding&&show.RainLift>.51f&&!show.Hushed,"lit rain rises");
                if(shots)Shot("CReverse");
                rewind=true;
            }
            if(!cocoon&&show.FillLeft<duration*.26f){
                Check(show.RainbowAlpha>.60f,"rainbow grows with the sphere");
                if(shots){Shot("CCocoon");Shot("SpiritOrb");}
                cocoon=true;
            }
            FrameAt(aboveRow,dt);
        }
        Check(show.Current==Moment.Concert&&claps==8&&launch&&rewind&&cocoon&&
            Abs(show.MusicalTime-RainGarden.ConcertStart)<dt+.006f,"concert on the next downbeat");
    }
    // Inspect actual stereo samples offline, with the rain bed muted. An active
    // ambience source or a visual pulse cannot hide a gap in the instruments.
    static System.Collections.IEnumerator RenderConcert(){
        const int fps=20;
        int capture=Time.captureFramerate;
        var camera=show.monitor;
        bool cameraEnabled=camera.enabled;
        float rain=show.levels.rain;
        bool help=show.assistance;
        bool started=false;
        try{
            renderingAudio=true;
            Time.captureFramerate=fps;
            camera.enabled=false; // Keep the listener and its GameObject active.
            show.levels.rain=0;show.assistance=false;
            yield return null;
            started=AudioRenderer.Start();
            Check(started&&AudioSettings.speakerMode==AudioSpeakerMode.Stereo,"stereo concert capture");
            // Establish the transport origin only after entering offline mode.
            yield return null;
            int rate=AudioSettings.outputSampleRate;
            show.MonitorAudio(5);
            Check(rate==48000,"48 kHz review output");
            long start=(long)Math.Round(AudioSettings.dspTime*rate);
            int total=0;
            long entry=0;
            var stereo=new float[rate*2*110];
            float peak=0;
            while(show.Current!=Moment.Farewell&&total<rate*109){
                yield return null;
                int frames=AudioRenderer.GetSampleCountForCaptureFrame();
                CheckBlock(frames,rate);
                var block=new Unity.Collections.NativeArray<float>(2*frames,Unity.Collections.Allocator.Temp);
                try{
                    if(!AudioRenderer.Render(block))throw new Exception("Audio capture failed");
                    Unity.Collections.NativeArray<float>.Copy(block,0,stereo,total*2,block.Length);
                    for(int i=0;i<block.Length;i++)peak=Max(peak,Abs(block[i]));
                }finally{block.Dispose();}
                total+=frames;
                show.MonitorFrame(frames/(float)rate);
                if(total>rate&&entry==0&&show.PlayingStems!=5)throw new Exception("A family left the mix");
                if(total>=rate*34&&entry==0){
                    show.MonitorBridge();
                    entry=show.EntryFrame;
                    Check(entry==show.OriginFrame+((start+total-show.OriginFrame)/169412+2)*169412,"one full fill bar after the next bar line");
                }
            }
            Check(show.Responses==show.ConcertEvents&&show.Played[5]==show.Responses,"one response for each recorded beat and coda cue");
            Check(show.Current==Moment.Farewell&&show.WaveClaps==8,"rendered all eight attacks and complete dance");
            Check(Abs((float)(AudioSettings.dspTime*rate-start-total))<1,"DSP clock vs captured frames");
            Check(peak>.22f&&peak<.89125f,"full capture peak "+peak);
            MusicReview.Compare(show,stereo,rate,(int)(entry-start),(int)(show.OriginFrame-start),total);
            Debug.Log($"MUSIC_PASS mode=Aria mixerPeakDBFS={20*Log10(peak):F3} captured={total}");
            static void CheckBlock(int count,int hz){
                if(count<=0||count>hz/8)throw new Exception("Invalid capture count "+count);
            }
        }finally{
            try{if(started)AudioRenderer.Stop();}
            finally{
                show.levels.rain=rain;show.assistance=help;
                camera.enabled=cameraEnabled;
                Time.captureFramerate=capture;
                renderingAudio=false;
            }
        }
    }
    static void CheckDirector(){
        var cold=RainGarden.ReviewCube(false);var warm=RainGarden.ReviewCube(true);
        Check(cold.Length==4096&&warm.Length==4096&&cold[2184].b>cold[2184].r&&warm[2184].r>warm[2184].b,"two signed 16-cube LUTs");
        Check(cold[4095].r>210&&warm[0].r<30&&warm[4095].b>235,"bounded LUT endpoints");
        Check(RainGarden.ReviewMapLifetime(),"LUT reuse, partial creation rollback and idempotent cleanup");
        show.ReviewClearWeather();
        show.assistance=show.adaptivePacing=true;
        show.MonitorAudio(0);
        var cam=show.monitor.transform;
        cam.position=HallPlan.Eye(0);cam.LookAt(garden.Center(0));
        Rest(.1f,.05f,park);Check(show.Instruction.Contains("叶尖"),"instruction on first frame");
        Rest(3.1f,.05f,park);Check(show.HelpLevel==1&&show.NeedsHelp,"breathing at three");
        Rest(3,.05f,park);Check(show.HelpLevel==2&&show.NeedsHelp,"demonstration after six");
        Rest(4,.05f,park);Check(show.HelpLevel==3,"expanded tolerance");
        Rest(21,.05f,park);
        Check(show.Current==Moment.Welcome&&!show.Dripping&&show.RainMask==0&&show.HelpLevel==3,
            "idle welcome keeps demonstrating without taking the first drop");
        for(int i=0;i<2;i++)Tap(show.LeafAim(0));
        Check(show.HelpLevel==2&&show.Stall<.1f,"two failed leaf pulls immediately show the path");
        DragLeaf(0,1f/30,false);DragLeaf(1,1f/30,false);
        Check(show.HelpLevel==0,"successful catches clear failed attempts");
        for(int i=0;i<2;i++)Tap(show.BeadAim(0));
        Check(show.HelpLevel==2&&show.Stall<.1f&&show.Recoiling,"two failed threads immediately show the path");
        Rest(15.25f,.05f,park);
        Check(show.HelpLevel==4&&show.StringMask==0,"assisted strand is in flight");
        float stalled=show.Stall,clock=show.MusicalTime;
        show.ReviewTracking(false,false);
        Rest(17,.05f,park);
        Check(Abs(show.Stall-stalled)<.01f&&show.StringMask==0&&show.MusicalTime-clock>16.9f,
            "missing controller holds the relay but keeps the score playing");
        show.ReviewTracking(false,true);
        show.BeginPointerReview(false);
        Rest(.2f,.05f,park);Check(show.StringMask==0,"restoring tracking cannot skip the assisted animation");
        Until(()=>show.GuidedStringMask==1,.7f,.05f,park,"resume the suspended strand");
        Debug.Log("GARDEN_AGENCY_PASS idleWelcome=31s retries=2 lostHand=17s score=running");
        show.MonitorAudio(0);
        Tap(show.LeafAim(0));
        Rest(14.7f,.05f,park);Check(!show.Dripping&&show.GuidedLeafMask==0,"first attempt gets fifteen seconds");
        Until(()=>show.Dripping,.5f,.05f,park,"fifteen second relay after visitor input");
        Until(()=>show.RainMask==1,.75f,.05f,park,"assisted first catch");
        Rest(14.7f,.05f,park);Check(!show.Dripping&&show.GuidedLeafMask==1,"second leaf has its own timer");
        Until(()=>show.RainMask==3,1.1f,.05f,park,"assisted second catch");
        for(int i=0;i<3;i++){
            int expected=(1<<i)-1;
            Rest(14.7f,.05f,park);
            Check(show.StringMask==expected&&show.GuidedStringMask==expected,"strand waits independently "+i);
            Until(()=>show.GuidedStringMask==(2<<i)-1,1.5f,.05f,park,"one assisted strand "+i);
        }
        Until(()=>show.Current==Moment.Across,23,.05f,park,"assisted wind");
        Check(show.HarpDwell>=4*show.BeatLength&&show.HarpDwell<4*show.BeatLength+.051f,
            "passive harp rests for one bar");
        Debug.Log($"GARDEN_GUIDED A={show.VisitTime:F2}s drops={show.GuidedLeafMask} strands={show.GuidedStringMask}");
        WalkTo(1);
        Until(()=>show.Current==Moment.Crossing,99,.05f,park,"assisted B");
        Check(show.WindDwell>=7.5f&&show.WindDwell<7.552f,"passive flowers retain their resting interval");
        Debug.Log($"GARDEN_GUIDED B={show.VisitTime:F2}s blooms={show.Landings}");
        WalkTo(2);
        Until(()=>show.Current==Moment.Concert,78,.05f,park,"assisted C");
        Debug.Log($"GARDEN_GUIDED C={show.VisitTime:F2}s charged={show.Charged}");
        Until(()=>show.Current==Moment.Farewell,70,.05f,V.zero,"assisted finale");
        Check(show.VisitTime>=300&&show.VisitTime<=335,"assisted visit duration "+show.VisitTime);
        show.passthroughMood=PassthroughMood.Off;show.ReviewChapter(0);
        Rest(1,.05f,park);Check(show.WeatherWeight==0,"passthrough off");
        show.passthroughMood=PassthroughMood.Medium;Rest(2,.05f,park);
        Check(show.WeatherWeight<-.5f,"immersive rain");
        show.passthroughMood=PassthroughMood.Light;
    }
    static System.Collections.IEnumerator Test(){
        DesktopBindings();CheckController();
        bool premature=false;
        for(int i=0;i<35;i++)premature|=show.RehearseHold(true,.05f);
        show.RehearseHold(false,.05f);
        for(int i=0;i<49;i++)premature|=show.RehearseHold(true,.05f);
        Check(!premature&&show.RehearseHold(true,.06f),"staff hold requires uninterrupted 2.5 seconds");
        show.RehearseHold(false,.05f);
        foreach(string name in new[]{"RainGarden/Conservatory","RainGarden/Botanical","RainGarden/Glimmer","RainGarden/RainLens","RainGarden/Rainbow","RainGarden/PetalGlass","AfterRain/Sylph"}){
            var shader=Shader.Find(name);
            if(shader&&ShaderUtil.ShaderHasError(shader))foreach(var m in ShaderUtil.GetShaderMessages(shader))
                Debug.LogError($"{name} {m.file} ({m.line}) {m.message}");
            Check(shader&&shader.isSupported&&!ShaderUtil.ShaderHasError(shader),"shader "+name);
        }
        var face=Array.Find(show.performerPrefab.GetComponentsInChildren<SkinnedMeshRenderer>(true),r=>r.name=="Face");
        foreach(string shape in new[]{"双闭眼","双笑闭眼","啊"})
            Check(face&&face.sharedMesh.GetBlendShapeIndex(shape)>=0,"facial channel "+shape);
        Check(Resources.Load<Shader>("Rainbow")==Shader.Find("RainGarden/Rainbow"),"player rainbow resource");
        Check(show.DancerRoot.parent==garden.transform,"performer free of station transforms");
        var liveFace=Array.Find(show.DancerRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true),r=>r.name=="Face");
        Check(liveFace,"live face renderer");
        int blink=liveFace.sharedMesh.GetBlendShapeIndex("双闭眼"),vowel=liveFace.sharedMesh.GetBlendShapeIndex("啊");
        Check(garden.beds[0].position.x>garden.beds[1].position.x,"entry on map right");
        for(int k=0;k<2;k++){
            var b=garden.beds[k].position;
            Check(b.z<HallPlan.SouthEdge(b.x),"south bed "+k);
        }
        foreach(var r in garden.rosettes)Check(r.parent==garden.beds[1]&&r.position.z<HallPlan.SouthEdge(r.position.x),"violet on B");
        foreach(var p in garden.traps)Check(p.parent==garden.beds[2]&&p.position.z>HallPlan.NorthEdge(p.position.x,0)&&p.position.x<HallPlan.Join,"trap over semicircle");
        Check(show.recordings.Length==16&&show.headset&&!show.headset.gameObject.activeInHierarchy,"original sound bank and Quest rig");
        bool path=true;
        for(int i=0;i<=200;i++){
            float x=Lerp(-3.33f,3.33f,i*.005f);
            var lo=HallPlan.Walk(new V(x,1.5f,-4));var hi=HallPlan.Walk(new V(x,1.5f,4));
            path&=lo.z>HallPlan.SouthEdge(x)&&hi.z<HallPlan.NorthEdge(x,0)&&hi.z>lo.z+.52f;
        }
        Check(path,"continuous aisle");
        CheckPlanting();
        show.assistance=false;
        int[] rates={30,72,90,120,144};
        for(int iteration=0;iteration<rates.Length;iteration++){
            int rate=rates[iteration];
            show.adaptivePacing=iteration%2==0;
            float dt=1f/rate;
            bool shots=iteration==0;
            if(!shots){
                show.MonitorAudio(0);
                for(int j=0;j<365;j++){Reel.Navigate(show,0,1f/60);FrameAt(park,1f/60);}
            }
            Check(show.Current==Moment.Welcome&&show.AtStation(0)&&!show.OnStage,"start at A "+rate);
            CheckSilk(dt,shots);
            int bells=show.GuideCalls;
            int strings=show.Played[1],water=show.Played[0];
            Stand(6,"water and strings");
            Check(show.GuideCalls-bells>=2&&show.GuideCalls-bells<=3,"spaced guide bells on A to B");
            Check(show.Played[1]>strings&&show.Played[0]>water,"rain loop");
            WalkTo(1);
            Check(show.Current==Moment.Wind&&show.WindMask==0,"turn reached wind");
            CheckWind(dt,shots);
            var parts=(int[])show.Played.Clone();
            bells=show.GuideCalls;Stand(10,"B to C");
            Check(show.GuideCalls-bells>=3&&show.GuideCalls-bells<=4,"spaced guide bells on B to C");
            for(int i=0;i<5;i++){
                if(i!=3)Check(show.Played[i]>parts[i],"pre-beat voices keep playing "+i);
            }
            for(int i=0;i<6;i++)Check(show.Loops(2,i)>0,"rotating pipe "+i);
            for(int i=0;i<6;i++)Check(show.Loops(4,i)>0,"persistent violet "+i);
            Check(show.Current==Moment.Crossing,"wait for head turn");
            WalkTo(2);
            Check(show.Current==Moment.Beat,"arrive at arc");
            CheckCView();
            CheckBeat(dt,shots,iteration%2==1);
            Check(Shader.GetGlobalFloat("_RGRain")<.001f&&show.RainbowAlpha>.75f,"concert opens in sunshine");
            parts=(int[])show.Played.Clone();
            float[] last=new float[5],gap=new float[5];
            System.Array.Fill(last,show.MusicalTime);
            var tour=new Tour();
            bool passive=rate==72,fullAria=false,responded=false,resting=false,sawSpirit=false;
            int set=0;
            float maxBend=0,maxJarPulse=0,maxSwing=0,maxNod=0,maxClosure=0;
            float[] times={1.65f,13,13.85f,28.14f,38.8f,40.54f,51.45f,54.65f};
            string[] labels={"DRainbowRise","DInvitation","DLift","DRibbonSpin","DDome","DPetalSky","DReverence","DReturn"};
            float lastSound=show.MusicalTime,maxGap=0,maxBlink=0,maxVowel=0;
            int changes=0;
            Stand(.2f,"concert entrance");
            Check(!show.NeedsHelp&&typeof(RainGarden).GetNestedType("Crystal")==null,"unobstructed concert");
            for(int j=0;j<rate*70&&show.Current==Moment.Concert;j++){
                if(shots)Reel.FollowSolo(show,dt);
                show.Rehearse(passive?default:Reel.Conduct(show,dt),dt);
                float t=show.MusicalTime;
                if(show.AriaPosition>4.8f&&show.AriaPosition<6.5f&&show.ConductGlow>.1f)responded=true;
                if(show.AriaPosition>9.7f&&show.AriaPosition<10.5f&&show.ConductGlow==0)resting=true;
                if(show.AriaPosition>=5&&show.AriaPosition<=10&&show.AriaGain>.25f&&show.AriaGain<=1)fullAria=true;
                if(show.NeedsHelp)Check(false,"unexpected concert overlay");
                if(!sawSpirit&&show.AriaPosition>=.66f){
                    Check(show.LightOrbVisible&&show.OnStage,"sylph appears inside light");
                    if(shots)Shot("SpiritReveal");
                    sawSpirit=true;
                }
                if(show.OnStage){
                    tour.Track();
                    maxBlink=Max(maxBlink,liveFace.GetBlendShapeWeight(blink));
                    maxVowel=Max(maxVowel,liveFace.GetBlendShapeWeight(vowel));
                }
                if(show.AriaPosition>=1&&show.AriaPosition<=50){
                    for(int k=0;k<3;k++)maxBend=Max(maxBend,Abs(show.Bend(k)));
                    maxJarPulse=Max(maxJarPulse,Abs(garden.pitchers[0].localScale.x-HallPlan.JarScale));
                    for(int k=0;k<6;k++){
                        maxSwing=Max(maxSwing,Quaternion.Angle(garden.pipes[k].localRotation,Quaternion.identity));
                        maxNod=Max(maxNod,Abs(DeltaAngle(garden.blooms[k].localEulerAngles.x,0)));
                    }
                    maxClosure=Max(maxClosure,Abs(DeltaAngle(garden.jaws[0].localEulerAngles.z,0)));
                }
                int attacks=0;
                foreach(int hit in show.Played)attacks+=hit;
                maxGap=Max(maxGap,t-lastSound);
                if(attacks!=changes){lastSound=t;changes=attacks;}
                for(int i=0;i<5;i++){
                    if(parts[i]!=show.Played[i]){gap[i]=Max(gap[i],t-last[i]);last[i]=t;parts[i]=show.Played[i];}
                }
                if(set<times.Length&&show.AriaPosition>=times[set]){
                    Check(show.OnStage,"performer present "+set);
                    if(shots){yield return null;Shot(labels[set]);}
                    set++;
                }
            }
            Check(maxBend>.012f&&maxJarPulse>.008f&&maxSwing>2&&maxNod>2&&maxClosure>55,
                $"measured pulses bend={maxBend:F4} jar={maxJarPulse:F4} swing={maxSwing:F2} nod={maxNod:F2} closure={maxClosure:F2}");
            int[] expected={3,7,63,255,63};
            for(int part=0;part<5;part++)Check(show.ConcertMask(part)==expected[part],"concert family active "+part);
            Check(show.ConcertDrops>=18&&show.ConcertBends>=96&&show.ConcertGusts>=48&&
                show.ConcertNods>=48&&show.ConcertPetals>0&&show.ConcertSnaps>=50,"all live plant effects");
            Debug.Log($"CONCERT_PLANTS_PASS hz={rate} drops={show.ConcertDrops} bends={show.ConcertBends} gusts={show.ConcertGusts} nods={show.ConcertNods} petals={show.ConcertPetals} snaps={show.ConcertSnaps}");
            Check(Abs(show.MusicalTime-RainGarden.ConcertEnd)<dt+.0001f,"complete timeline, longest plant rest "+maxGap);
            Check(maxBlink>80&&maxVowel>5,"blink and phrase expression on live mesh");
            Check(set==times.Length&&fullAria,"eight dance landmarks and aria");
            Check(responded!=passive&&resting&&show.InvitationMask==(passive?0:7),"light conducting, invitations and fade "+show.InvitationMask);
            Check(show.ContactMask==15&&show.DropReturned,"four eye contacts, dew returned "+show.ContactMask);
            tour.Verify();
            Rest(1.85f,.05f,V.zero);
            Check(!show.NeedsHelp&&show.WeatherWeight==0,"neutral greenhouse with no visitor prompt");
            var captions=GameObject.Find("雨落之后").GetComponentsInChildren<UnityEngine.UI.Text>();
            foreach(string text in new[]{"雨 落 之 后","感谢你与花园合奏","宁波植物园 · 食虫植物馆"})
                Check(Array.Exists(captions,line=>line.text==text),"final title "+text);
            if(shots)Shot("End");
            Debug.Log($"SHOW rate={rate} beats={show.Responses} plantRests={string.Join(",",gap)} seconds={show.VisitTime:F2}");
            Check(show.Current==Moment.Farewell&&!show.OnStage&&show.ConcertEvents==56+show.CodaMap.beats.Length&&show.Responses==show.ConcertEvents&&show.Played[5]==show.Responses,
                "complete performance map including quiet accompaniment");
            show.BeginPointerReview(true);
            Tap(V.zero);Check(show.Standby,"trigger cannot restart XR");
            Check(!show.ReviewStaff(true,true,.1f)&&show.Standby,"short press cannot restart");
            show.ReviewStaff(true,false,.02f);
            for(int i=0;i<49;i++)show.ReviewStaff(true,true,.05f);
            Check(show.Standby&&show.ReviewStaff(true,true,.06f),"continuous staff restart");
            show.ReviewStaff(true,false,.02f);show.BeginPointerReview(false);
            Check(Shader.GetGlobalFloat("_RGRain")==1&&Shader.GetGlobalFloat("_RGDay")==0&&show.RainbowAlpha==0,"weather reset");
            Check(show.Current==Moment.Welcome&&show.Strokes==0&&show.Landings==0&&!show.OnStage&&
                show.Glissandos==0&&show.RimCalls==0&&show.Gusts==0&&show.Chimes==0&&show.InvitationMask==0&&
                show.ContactMask==0&&show.StringMask==0&&show.RainMask==0&&show.VioletMask==0&&show.WindMask==0&&show.RhythmLevel==0,"clean restart");
        }
        Reel.ReviewGestures(show);
        CheckDirector();
        OverlappingLifts();
        InspectConcertBeds();
        // Update drives Test manually, so explicitly advance the nested iterator.
        var concert=RenderConcert();
        try{
            while(concert.MoveNext())yield return concert.Current;
        }finally{(concert as IDisposable)?.Dispose();}
    }
}
}
