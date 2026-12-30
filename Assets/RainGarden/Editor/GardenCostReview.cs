using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Unity.Profiling;
using V = UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Same camera, input, elapsed time and simulated score on both sides of a change.
// CPU here measures only Advance and its immediate work, never headset GPU time.
[InitializeOnLoad]
public static class GardenCostReview {
    const string Key = "Ningbo.MeasureGarden";
    const float dt=1f/72;
    static readonly Gesture park=new(new V(.08f,1.23f,.13f));
    static int frames;
    static GardenCostReview(){
        if(SessionState.GetBool(Key,false)) EditorApplication.update+=Tick;
    }
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch review only");
        QuestGardenBuild.InspectScene(EditorSceneManager.OpenScene(Exhibition.Scene));
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;
        EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void Tick(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++frames<12)return;
        var game=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
        SessionState.SetBool(Key,false);
        try {
            if(!game)throw new InvalidOperationException("GARDEN_BENCH_FAIL missing active RainGarden component");
            var world=game.GetComponent<GardenWorld>();
            world.pavilion.gameObject.SetActive(false);
            AudioListener.volume=0;
            var eye=game.monitor.transform;
            void Place(int station){
                eye.position=HallPlan.Eye(station);eye.LookAt(world.Center(station));
            }
            game.assistance=false;
            Place(0);
            game.MonitorAudio(0);
            Measure(game,"Rain",720);
            Require(game.RainMask==0&&!game.Dripping,"idle leaves stay dry");
            var leaf=game.LeafAim(0);var cup=game.RimAim(0);
            Measure(game,"LeafBend",132,0,i=>new Gesture(V.Lerp(leaf,cup,.57f*i/131),i==0,true));
            Require(game.BendingLeaf&&!game.Dripping&&Mathf.Abs(game.LeafTurn(0))<18&&
                game.ProcessStrength>.08f,"leaf loaded under the held wand");
            QuestArtReview.LivePair(game,"A-LeafBend",29,world.tips[0].position,world.lips[0].position);
            for(int jar=0;jar<2;jar++){
                if(jar>0)game.Rehearse(new Gesture(game.LeafAim(jar),true,true),dt);
                var rim=game.RimAim(jar);
                game.Rehearse(new Gesture(rim,false,true),dt);
                game.Rehearse(new Gesture(rim,false,false,true),dt);
                for(int j=0;j<50;j++)game.Rehearse(park,dt);
            }
            Require(game.RainMask==3&&game.GuidedLeafMask==0,"both pitchers played");
            for(int row=0;row<3;row++){
                int source=row*2+row%2;
                V a=game.BeadAim(source),b=game.BeadAim(source^1);
                for(int j=0;j<=36;j++)game.Rehearse(new Gesture(V.Lerp(a,b,j/36f),j==0,true),dt);
                game.Rehearse(new Gesture(b,false,false,true),dt);
                Require(game.StringMask==(2<<row)-1&&game.GuidedStringMask==0,"hand-tied strand "+row);
            }
            var mid=game.HarpAim(1);
            Measure(game,"HarpStill",228,40,i=>new Gesture(mid+V.right*(.054f*Mathf.Sin(i*.23f)),i==0,true));
            Require(!game.FreeA&&game.Glissandos==0,"small local motions never accumulate into wind");
            game.Rehearse(new Gesture(mid,false,false,true),dt);
            Measure(game,"HarpWind",35,0,i=>new Gesture(mid+V.right*(.9f*i/34-.45f),i==0,true));
            Require(game.FreeA&&game.Glissandos==1&&game.HarpPower>.2f&&game.ProcessStrength>.02f,
                "a single wind sweep powers all three strands");
            QuestArtReview.LivePair(game,"A-HarpWind",32,world.beads[0].position,
                world.beads[1].position,world.beads[4].position,world.beads[5].position);
            CheckBeds(game,world,0);
            game.adaptivePacing=false;
            game.ReviewChapter(1);Place(1);
            var pipes=Array.ConvertAll(world.pipes,t=>t.GetComponent<MeshFilter>().sharedMesh);
            var block=new MaterialPropertyBlock();
            Measure(game,"ClosedHoods",72,0);
            for(int j=0;j<6;j++){
                world.pipes[j].GetComponent<Renderer>().GetPropertyBlock(block);
                Require(block.GetVector("_Hood").w<-.75f&&game.HoodOpen(j)==0,"closed bonnet "+j);
            }
            QuestArtReview.LivePair(game,"B-Closed",25,game.Mouth(0),game.Mouth(1));
            for(int pipe=0;pipe<6;pipe++){
                V mouth=game.GustAim(pipe);
                int expected=(2<<pipe)-1,previous=game.Ribbons;
                Require(game.NextPipe==pipe&&game.WindGuide(pipe)>.9f,"waiting lift "+pipe);
                Measure(game,"Pollen"+pipe,31,0,i=>new Gesture(mouth+V.up*(.23f*i/30),i==0,true));
                Require(game.Gusts==pipe+1&&game.WindZone==pipe&&game.WindMask==expected&&game.Ribbons>previous,
                    "only the selected pipe opens "+pipe);
                QuestArtReview.LivePair(game,pipe==0?"B-Pollen":"B-Pollen"+(pipe+1),38,
                    game.Mouth(pipe),world.rosettes[pipe].position);
                game.Rehearse(new Gesture(mouth+V.up*.23f,false,false,true),dt);
                Measure(game,"Bloom"+pipe,103,0);
                for(int j=0;j<6;j++){
                    Require(world.pipes[j].GetComponent<MeshFilter>().sharedMesh==pipes[j],"original mesh "+j);
                    Require((expected&(1<<j))!=0?game.HoodOpen(j)>.95f:game.HoodOpen(j)==0,"hinge "+j);
                }
                Require(game.VioletMask==expected&&game.Landings==pipe+1&&game.FreeB==(pipe==5),
                    "one violet per lift "+pipe);
            }
            Measure(game,"FlowerWave",108,0,i=>new Gesture(game.VioletAim(2)+V.right*(.44f*Mathf.Sin(i*.084f))));
            Require(game.Chimes>0&&game.Current==Moment.Wind,"interactive flower wave");
            CheckBeds(game,world,1);
            game.ReviewChapter(2);Place(2);
            game.Rehearse(park,dt);
            Require(game.RhythmReady&&game.TargetTrap==3&&game.Strokes==0,"first mouth active on arrival");
            var pivot=world.jaws[6].parent;
            var firstLook=pivot.localRotation;
            var jaw=world.traps[3].position;
            Measure(game,"BugPursuit",180,0,i=>new Gesture(game.TrapAim(3)+new V(.29f*Mathf.Sin(i*.06f),.22f)));
            Require(game.Strokes==0&&Quaternion.Angle(firstLook,pivot.localRotation)>4,"head pursues the bug without a false bite");
            QuestArtReview.LivePair(game,"C-LightBug",33,jaw,game.SpiritPoint);
            CheckBeds(game,world,2);
            for(int k=0;k<2;k++){
                var touch=new Gesture(game.TrapAim(3+k),k==1,k==1);
                game.Rehearse(touch,dt);
                Require(game.Strokes==k+1&&game.RhythmLevel==1,"instant central response "+k);
                for(int j=0;j<7;j++)game.Rehearse(new Gesture(touch.local),dt);
                Require(Mathf.Abs(Mathf.DeltaAngle(0,world.jaws[6+k*2].localEulerAngles.z))>70,"full closure "+k);
                if(k==0)QuestArtReview.LivePair(game,"C-Dodge",26,jaw,game.SpiritPoint);
            }
            Require(game.SideReady&&game.AwakeTraps==24,"centres form the strong beats");
            game.Rehearse(new Gesture(game.TrapAim(5)),dt);
            Measure(game,"SideRhythm",182,0,i=>new Gesture(game.TrapAim(5)));
            Require(game.SideHits==1&&game.RhythmLevel==2,"hover cannot replay the same side");
            QuestArtReview.LivePair(game,"C-SideRhythm",42,world.traps[1].position,world.traps[6].position);
            game.Rehearse(new Gesture(game.TrapAim(2),true,true),dt);
            game.Rehearse(new Gesture(game.TrapAim(1)),dt);
            Require(game.ArcReady&&game.SideHits==3&&game.RhythmLevel==3,"three different flanks unlock the sweep");
            Measure(game,"ArcGuide",72,0);
            Require(game.ArcReady&&game.Charged==0,"arc waits for a deliberate sweep");
            QuestArtReview.LivePair(game,"C-Sweep",43,Array.ConvertAll(world.traps,t=>t.position+V.up*.09f));
            for(int j=0;j<8;j++)game.Rehearse(new Gesture(game.TrapAim(j),j==0,true),dt);
            Require(!game.Hushed&&game.Charged==8&&game.FillLeft>0,"sweep enters a continuous fill");
            Measure(game,"Reversal",540,0);
            Require(game.WaveClaps==8&&game.RainbowAlpha>.75f,"rain to rainbow");
            for(int i=0;i<90&&game.Current==Moment.Beat;i++)game.Rehearse(park,dt);
            Require(game.Current==Moment.Concert,"fill enters live concert");
            game.MonitorAudio(7);
            eye.LookAt(world.Center(2)+V.up*.63f);
            Measure(game,"Finale",3900);
            Require(game.InvitationMask==0&&game.ConductGlow==0,"uninterrupted passive viewing");
            CheckBeds(game,world,3);
            game.MonitorAudio(7);
            Measure(game,"Conducting",3456,16,i=>new Gesture(new V(.32f*Mathf.Sin(i*.042f),.24f*Mathf.Sin(i*.081f))));
            Require(game.InvitationMask==7&&game.ConductGlow>.5f,"three conducting responses");
            MeasureConcertAllocations(game,world);
            Debug.Log("GARDEN_BENCH_PASS");
            EditorApplication.Exit(0);
        }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
    }
    static void MeasureConcertAllocations(RainGarden game,GardenWorld world){
        const int frames=216; // 3 s at 72 Hz
        game.MonitorAudio(7);
        // Look down on all three anchors so the behind-eye cull cannot hide
        // the harp, dew lenses or spirals during the busiest passage.
        var eye=game.monitor.transform;
        var position=eye.position;var rotation=eye.rotation;
        var centre=(world.Center(0)+world.Center(1)+world.Center(2))/3;
        eye.SetPositionAndRotation(centre+V.up*4,Quaternion.LookRotation(V.down,V.forward));
        try{
            // Seek outside the measured window and prime the reusable buffers.
            game.RehearsePlantFrame(36f);
            for(int i=0;i<144;i++)game.RehearsePlantFrame(dt);
            float begin=game.AriaPosition;
            int drops=game.ConcertDrops,bends=game.ConcertBends,gusts=game.ConcertGusts;
            int nods=game.ConcertNods,petals=game.ConcertPetals,snaps=game.ConcertSnaps;
            // As in Unity Performance Testing's MethodMeasurement, count
            // events on this thread, without waiting for a new Editor frame.
            using var recorder=new ProfilerRecorder(ProfilerCategory.Memory,"GC.Alloc",1,
                ProfilerRecorderOptions.CollectOnlyOnCurrentThread|
                ProfilerRecorderOptions.SumAllSamplesInFrame|
                ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
            Require(recorder.Valid,"missing GC.Alloc marker");
            long Control(){
                recorder.Reset();recorder.Start();
                var probe=new byte[4096];
                recorder.Stop();GC.KeepAlive(probe);
                return recorder.Count>0?recorder.GetSample(0).Count:0;
            }
            long before=Control();
            recorder.Reset();recorder.Start();
            for(int i=0;i<frames;i++)game.RehearsePlantFrame(dt);
            recorder.Stop();
            long events=recorder.Count>0?recorder.GetSample(0).Count:0;
            long after=Control();
            Require(before>0&&after>0,$"GC.Alloc positive controls failed ({before}/{after})");
            Require(Mathf.Abs(begin-38)<.02f&&Mathf.Abs(game.AriaPosition-41)<.02f&&
                game.ConcertDrops>drops&&game.ConcertBends>bends&&game.ConcertGusts>gusts&&
                game.ConcertNods>nods&&game.ConcertPetals>petals&&game.ConcertSnaps>snaps,
                "allocation sample must exercise all five plant families");
            Require(events==0,$"concert plant effects allocated {events} times in {frames} steps");
            Debug.Log($"CONCERT_GC_PASS frames={frames} hz=72 from={begin:F3} to={game.AriaPosition:F3} " +
                $"thread=main marker=GC.Alloc events={events} controls={before}/{after} " +
                $"drops={game.ConcertDrops-drops} bends={game.ConcertBends-bends} gusts={game.ConcertGusts-gusts} " +
                $"nods={game.ConcertNods-nods} petals={game.ConcertPetals-petals} snaps={game.ConcertSnaps-snaps}");
        }finally{eye.SetPositionAndRotation(position,rotation);}
    }
    static void Require(bool ok,string message){
        if(!ok)throw new InvalidOperationException("GARDEN_BENCH_FAIL "+message);
    }
    static void CheckBeds(RainGarden game,GardenWorld world,int active){
        var materials=new Material[3];
        for(int index=0;index<3;index++){
            Vector4 expected=index==active?Vector4.zero:index<active?new Vector4(0,1,0,0):new Vector4(1,0,0,0);
            Require(game.PlantState(index)==expected,"bed "+index+" at station "+active);
            foreach(var r in world.beds[index].GetComponentsInChildren<MeshRenderer>(true)){
                var m=r.sharedMaterial;
                if(!m||m.shader.name!="RainGarden/Botanical")continue;
                if(!materials[index])materials[index]=m;
                Require(materials[index]==m&&m.GetVector("_Presence")==expected,"shared plant material "+index);
            }
            Require(materials[index]!=null,"plant material "+index);
        }
        Require(materials[0]!=materials[1]&&materials[0]!=materials[2]&&materials[1]!=materials[2],"three bed materials");
    }
    static void Measure(RainGarden game,string phase,int count,int warmup=145,Func<int,Gesture> gesture=null){
        for(int j=0;j<warmup;j++)game.Rehearse(park,dt);
        var dynamicMeshes=Array.FindAll(UnityEngine.Object.FindObjectsByType<MeshFilter>(),
            f=>f.sharedMesh && (f.name.StartsWith("雨光")||f.name.StartsWith("微光")||f.name=="叶浪与花雨"));
        if(dynamicMeshes.Length!=3)throw new InvalidOperationException("Expected three dynamic mesh batches");
        double[] ticks=new double[count];
        long probe=GC.GetAllocatedBytesForCurrentThread();
        var allocationProbe=new byte[4096];
        bool supportsCounter=GC.GetAllocatedBytesForCurrentThread()-probe>=allocationProbe.Length;
        GC.KeepAlive(allocationProbe);
        int max=0;long vertices=0,allocated=0;
        double total=0,conversion=1000.0/System.Diagnostics.Stopwatch.Frequency;
        for(int j=0;j<count;j++){
            Gesture sample=gesture==null?park:gesture(j);
            long before=GC.GetAllocatedBytesForCurrentThread();
            var start=System.Diagnostics.Stopwatch.GetTimestamp();
            game.Rehearse(sample,dt);
            ticks[j]=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*conversion;
            allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
            total+=ticks[j];
            int n=0;
            foreach(var m in dynamicMeshes){
                int verticesInBatch=m.sharedMesh.vertexCount;
                Require(verticesInBatch<64995,"dynamic batch nearing 16-bit clipping");
                n+=verticesInBatch;
            }
            vertices+=n;
            max=Math.Max(max,n);
        }
        Require(max>0&&double.IsFinite(total),phase+" dynamic output");
        Array.Sort(ticks);
        Debug.Log($"GARDEN_BENCH {phase} steps={count} cpuMeanMs={total/count:F4} p50={ticks[count/2]:F4} p95={ticks[count*95/100]:F4} meanVertices={vertices/count} maxVertices={max} managedBytesTotal={(supportsCounter?allocated:-1)}");
    }
}
}
