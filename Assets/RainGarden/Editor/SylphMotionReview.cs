using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Exercise the same flight, poses, springs and skinning used by visitors.
// Only the isolated batch review places an extra camera in the scene.
[InitializeOnLoad]
public static class SylphMotionReview {
    const string Key="Ningbo.SylphMotionCheck";
    const int Layer=30;
    static readonly (float at,string label,V eye)[] Samples={
        (1.65f,"Greeting",new V(.16f,.72f,2.54f)),
        (3.5266f,"Opening",new V(.27f,.6f,2.61f)),
        (5.3486f,"Arabesque",new V(2.16f,.53f,1.23f)),
        (7.0656f,"Leap",new V(-2.52f,.61f,.91f)),
        (7.091f,"Leap-oblique",new V(1.99f,-.67f,1.64f)),
        (9.7506f,"PasDeChat",new V(-1.22f,.01f,2.17f)),
        (9.752f,"Cat-front",new V(0,.57f,2.35f)),
        (9.767f,"Cat-rear",new V(-.38f,.44f,-2.31f)),
        (11.5176f,"Penche",new V(-2.24f,.29f,-1.55f)),
        (13f,"Invitation",new V(.12f,.79f,2.38f)),
        (14.1256f,"Glide",new V(2.23f,.47f,1.31f)),
        (15.9241f,"Response",new V(-.09f,.62f,2.38f)),
        (17.6596f,"Backbend",new V(-1.31f,-.61f,2.07f)),
        (22.1856f,"Allonge",new V(-1.76f,.45f,1.75f)),
        (25.7436f,"Biellmann",new V(2.45f,.55f,.45f)),
        (26.219f,"Wing-clearance",new V(-1.93f,.95f,-1.45f)),
        (26.292f,"Wing-profile",new V(2.33f,1.35f,.38f)),
        (27.5166f,"Attitude",new V(.54f,.14f,2.33f)),
        (27.53f,"Attitude-profile",new V(2.35f,.66f,.32f)),
        (28.04f,"Sleeve-clearance",new V(-2.12f,1.06f,.94f)),
        (31.0516f,"Leap-rear",new V(2.04f,.72f,-1.45f)),
        (31.9306f,"Side-extension",new V(.23f,.61f,2.49f)),
        (33.6956f,"Pirouette",new V(.72f,.12f,2.38f)),
        (33.71f,"Passe-rear",new V(-.19f,.6f,-2.38f)),
        (35.4686f,"Passe-profile",new V(2.15f,.49f,1.13f)),
        (39.5f,"Dome",new V(.65f,-.44f,2.31f)),
        (44.3176f,"Spin",new V(-1.95f,-.32f,1.39f)),
        (46.11f,"Hair-clearance",new V(2.12f,1.34f,-1.13f)),
        (46.125f,"Hair-profile",new V(-2.27f,.86f,.62f)),
        (48.8016f,"Close",new V(0,.7f,2.51f)),
        (49.8566f,"Close-feet",new V(0,.7f,2.51f)),
        (50.54f,"Retreat",new V(0,.7f,2.51f)),
        (50.61f,"Retreat-profile",new V(2.4f,.76f,.30f)),
        (51.42f,"Wrist-clearance",new V(2.12f,1.06f,1.34f)),
        (51.45f,"Bow",new V(.66f,.24f,2.49f)),
        (51.49f,"Bow-front",new V(0,.70f,2.51f)),
        (52.82f,"Rise",new V(0,.70f,2.51f)),
        (53.5f,"Offering",new V(.20f,.63f,2.50f))
    };
    static int frames,step,sample;
    static string folder;
    static Camera cam;
    static RainGarden garden;
    static SkinnedMeshRenderer body,face;
    static int shut,smile,lips;
    static Mesh baked;
    static int[] cloth;
    static float longest;
    static MovementAudit motion;
    static FootAudit feet;
    static readonly List<V> points=new();
    static SylphMotionReview(){if(SessionState.GetBool(Key,false))EditorApplication.update+=Tick;}
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Batch mode only.");
        EditorSceneManager.OpenScene(Exhibition.Scene);
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static void Check(bool value,string message){
        if(!value)throw new InvalidOperationException("COSTUME_FAIL "+message);
    }
    static void Begin(){
        AudioListener.volume=0;
        var args=Environment.GetCommandLineArgs();int n=Array.IndexOf(args,"-artFolder");
        folder=n>=0?args[n+1]:"work/MotionReview";Directory.CreateDirectory(folder);
        garden=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
        garden.MonitorAudio(7);
        var map=garden.RecordingMap;
        Check(Math.Abs(RainGarden.ConcertStart-229.36559)<.00002&&
            Math.Abs(RainGarden.ReturnAt-284.86559)<.00002&&Math.Abs(RainGarden.ConcertEnd-286.86559)<.00002,
            "start, handoff and curtain on the exhibition clock");
        Check(RainGarden.InvitationAt(0)==RainGarden.ConcertStart+13&&
            RainGarden.InvitationAt(1)==RainGarden.ConcertStart+27&&
            RainGarden.InvitationAt(2)==RainGarden.ConcertStart+39.5f,"invitation windows");
        Check(garden.RainMask==3&&garden.StringMask==7&&garden.WindMask==63&&garden.VioletMask==63&&
            garden.AwakeTraps==255&&garden.Layer(2)==6&&garden.Layer(4)==6,"complete ensemble in rehearsal");
        expectedEnvelope=map.envelope[(int)(map.Seconds(0)*40)];
        Check(garden.Swelling==expectedEnvelope&&garden.Responses==1,"pickup envelope and first plant pulse");
        var actor=garden.DancerRoot;
        var terrace=garden.GetComponent<GardenWorld>().beds[2];
        garden.monitor.transform.position=HallPlan.Eye(2);
        garden.monitor.transform.LookAt(terrace.position+V.up*.8f);
        motion=new MovementAudit(actor,terrace);
        feet=new FootAudit(actor);
        var skins=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach(var r in skins)r.gameObject.layer=Layer;
        face=skins.Single(r=>r.name=="Face");
        var weights=face.sharedMesh.boneWeights;
        var mapping=face.bones;
        foreach(string side in new[]{"eye.L","eye.R"}){
            int iris=Array.FindIndex(mapping,b=>b&&b.name==side);
            Check(iris>=0&&Array.Exists(weights,w=>w.boneIndex0==iris&&w.weight0>.5f),side+" missing live skin weights");
        }
        shut=face.sharedMesh.GetBlendShapeIndex("双闭眼");
        smile=face.sharedMesh.GetBlendShapeIndex("双笑闭眼");
        lips=face.sharedMesh.GetBlendShapeIndex("喵嘴");
        Check(shut>=0&&smile>=0&&lips>=0,"greeting expressions");
        body=skins.Single(r=>r.name=="Body");
        var mesh=body.sharedMesh;
        Check(mesh.subMeshCount==2&&body.sharedMaterials.Length==2,"missing second skinned submesh");
        var shorts=body.sharedMaterials[1];
        Check(shorts&&shorts.name=="SafetyShorts"&&shorts.renderQueue==2000&&shorts.GetFloat("_Surface")==7
            &&shorts.GetFloat("_ZW")==1&&shorts.GetFloat("_Cull")==0&&shorts.GetFloat("_Src")==1&&shorts.GetFloat("_Dst")==0,
            "costume must be opaque, depth-writing and double sided");
        var rest=mesh.vertices;
        cloth=mesh.GetIndices(1);
        var torso=mesh.GetIndices(0);
        float lo=cloth.Min(k=>rest[k].y),hi=cloth.Max(k=>rest[k].y);
        Check(lo<=.571f&&hi>=.926f,"waist or cuff range");
        Check(!torso.Any(k=>rest[k].y>.66f&&rest[k].y<.854f),"body faces inside shorts");
        // Every edge must be paired except the waist and two turned hems.
        var edge=new Dictionary<(int,int),int>();
        for(int i=0;i<cloth.Length;i++){
            int a=cloth[i],b=cloth[i-i%3+(i+1)%3];var key=(Min(a,b),Max(a,b));
            edge.TryGetValue(key,out int count);edge[key]=count+1;
        }
        int upper=0,left=0,right=0;
        foreach(var pair in edge){
            if(pair.Value==2)continue;
            var (a,b)=pair.Key;
            Check(pair.Value==1,"non-manifold seam");
            if(rest[a].y>.938f&&rest[b].y>.938f)upper++;
            else if(rest[a].y<.567f&&rest[b].y<.567f){
                if(rest[a].x<0)left++;else right++;
            }else Check(false,"unexpected opening in cloth");
        }
        Check(upper==32&&left==32&&right==32,"unpaired waist/hem edges");
        Debug.Log($"COSTUME_SEAMS waist={upper} left={left} right={right} range={lo}..{hi} opaque=true");
        baked=new Mesh();
        cam=new GameObject("Costume Review").AddComponent<Camera>();
        cam.enabled=false;
        cam.cullingMask=1<<Layer;cam.nearClipPlane=.02f;cam.farClipPlane=8;cam.allowHDR=false;
        cam.backgroundColor=new Color32(38,54,63,255);cam.clearFlags=CameraClearFlags.SolidColor;
        cam.fieldOfView=43;
    }
    static int beats,cues;
    static float previousPhase,expectedEnvelope;
    static readonly int[] plantHits=new int[5],priorBar=new int[5];
    static int framesChecked;
    static void CheckClock(){
        var map=garden.RecordingMap;
        var coda=garden.CodaMap;
        double t=garden.ConcertPosition,source=t+map.Seconds(0);
        framesChecked++;
        Check(Math.Abs(t-framesChecked/72.0)<.00002&&
            Math.Abs(garden.MusicalTime-(t+RainGarden.ConcertStart))<.00002,"sample clock drift");
        int last=map.beats.Length-1;
        double phase=t<52.5?map.Phase(source):
            last+(source*map.rate-map.beats[last])/(map.beats[last]-map.beats[last-1]);
        Check(Math.Abs(garden.BeatPhase-phase*Math.PI)<.0002,"dance follows PCM beat phase");
        Check(garden.BeatPhase>=previousPhase&&garden.BeatPhase-previousPhase<.06f,"continuous phase at 72 Hz");
        previousPhase=garden.BeatPhase;
        float target=t<52.5?map.envelope[(int)(source*40)]:
            coda.envelope[Min((int)((t-50)*40),coda.envelope.Length-1)];
        expectedEnvelope=Lerp(expectedEnvelope,target,1-Exp(-21.68f*(1f/72)));
        Check(Abs(garden.Swelling-expectedEnvelope)<.00001f,"dance envelope follows the active clip");
        while(beats<map.beats.Length&&map.beats[beats]<=source*map.rate+1e-4){
            for(int i=0;i<5;i++){
                // Four subdivisions per beat and six bell strokes per bar.
                if(beats%4==0){
                    if(beats>0)Check(garden.Played[i]-priorBar[i]>=(i==1?16:i==4?6:4),
                        "missing plant subdivisions between bar downbeats");
                    priorBar[i]=garden.Played[i];
                }
                if(i!=4)Check(garden.Played[i]>plantHits[i],"missing pulse on a measured quarter");
            }
            beats++;
        }
        if(t<52.5)Array.Copy(garden.Played,plantHits,5);
        while(cues<coda.beats.Length&&coda.beats[cues]<=(t-50)*coda.rate+1e-4)plantHits[coda.parts[cues++]]++;
        Check(garden.Responses==beats+cues&&garden.Played[5]==garden.Responses,"one response per measured attack");
        for(int i=0;i<5;i++)Check(garden.Played[i]==plantHits[i],"only mapped attacks in the closing phrase");
        Check(garden.DropReturned==(cues==coda.beats.Length)&&garden.DropReturned==(t>=55.5),
            "last water cue and handoff in the same frame");
        if(t>=57.3)Check(!garden.OnStage,"dissolve completes by the final reverb");
        Check(garden.Current==(t>=57.5?Moment.Farewell:Moment.Concert),"curtain on the last sample");
    }
    static void Fit(){
        motion.Sample(garden.AriaPosition,garden.monitor.transform);
        feet.Sample(garden.AriaPosition);
        HemSweep.Measure(garden);
        body.BakeMesh(baked,false);baked.GetVertices(points);
        float d=0;
        for(int i=0;i<cloth.Length;i++){
            int a=cloth[i],b=cloth[i-i%3+(i+1)%3];
            float e=(points[a]-points[b]).sqrMagnitude;
            Check(float.IsFinite(e),"invalid deformation");d=Max(d,e);
        }
        longest=Max(longest,Sqrt(d));Check(d<.285f*.285f,"unexpected separation");
    }
    static void Frame(){
        var mark=Samples[sample++];
        if(mark.label=="Greeting"||mark.label=="Invitation"||mark.label=="Response"||mark.label=="Bow"){
            float closed=face.GetBlendShapeWeight(shut)+face.GetBlendShapeWeight(smile);
            Check(closed<45&&face.GetBlendShapeWeight(lips)>10,"closed eyes or missing smile at "+mark.label);
        }
        Transform actor=garden.DancerRoot;
        cam.transform.position=actor.TransformPoint(mark.eye);
        cam.transform.LookAt(actor.TransformPoint(new V(0,.83f,0)),actor.up);
        // Include wing tips and lifted fingers in each evaluation frame.
        // This camera exists exclusively in the isolated batch run.
        float back=0,ySlope=Tan(.5f*cam.fieldOfView*Deg2Rad)*.917f,xSlope=ySlope*1320/1060;
        foreach(var renderer in actor.GetComponentsInChildren<SkinnedMeshRenderer>()){
            renderer.BakeMesh(baked,false);baked.GetVertices(points);
            var relative=cam.transform.worldToLocalMatrix*Matrix4x4.TRS(renderer.transform.position,renderer.transform.rotation,V.one);
            foreach(var v in points){
                var p=relative.MultiplyPoint3x4(v);
                back=Max(back,Max(Abs(p.x)/xSlope,Abs(p.y)/ySlope)-p.z);
            }
        }
        if(back>0)cam.transform.position-=cam.transform.forward*back;
        var rt=RenderTexture.GetTemporary(1320,1060,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var last=RenderTexture.active;var tex=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
        try{
            cam.targetTexture=rt;cam.aspect=rt.width/(float)rt.height;cam.Render();
            RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
            File.WriteAllBytes(Path.Combine(folder,mark.label+".jpg"),tex.EncodeToJPG(95));
            if(mark.label=="Greeting"||mark.label=="Response"||mark.label=="Bow"){
                var h=garden.DancerHead;
                var centre=h.TransformPoint(new V(0,.073f,.02f));
                cam.transform.position=centre+h.TransformVector(new V(mark.label=="Response"?.144f:0,.012f,.588f));
                cam.transform.LookAt(centre,h.up);
                cam.fieldOfView=35;
                cam.Render();RenderTexture.active=rt;
                tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                File.WriteAllBytes(Path.Combine(folder,mark.label+"-Portrait.jpg"),tex.EncodeToJPG(97));
                cam.fieldOfView=43;
                if(mark.label=="Greeting"){
                    cam.transform.position=centre+h.TransformVector(new V(-.302f,.011f,.516f));
                    cam.transform.LookAt(centre,h.up);cam.fieldOfView=36;
                    cam.Render();RenderTexture.active=rt;
                    tex.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);tex.Apply();
                    File.WriteAllBytes(Path.Combine(folder,"Portrait-Angle.jpg"),tex.EncodeToJPG(97));
                    cam.fieldOfView=43;
                    // A parallel projection gives a useful direct silhouette
                    // comparison to the supplied character design sheet.
                    var full=RenderTexture.GetTemporary(1664,2048,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
                    var sheet=new Texture2D(full.width,full.height,TextureFormat.RGB24,false);
                    try{
                        cam.targetTexture=full;cam.aspect=full.width/(float)full.height;
                        cam.orthographic=true;cam.orthographicSize=actor.lossyScale.x*1.032f;
                        var aim=actor.TransformPoint(new V(.047f,.859f,0));
                        cam.transform.position=aim+actor.forward*2.65f+actor.right*.294f;
                        cam.transform.LookAt(aim,actor.up);
                        cam.Render();RenderTexture.active=full;
                        sheet.ReadPixels(new Rect(0,0,full.width,full.height),0,0);sheet.Apply();
                        File.WriteAllBytes(Path.Combine(folder,"Sylph-Design.png"),sheet.EncodeToPNG());
                    }finally{
                        cam.orthographic=false;cam.targetTexture=rt;RenderTexture.active=rt;
                        UnityEngine.Object.DestroyImmediate(sheet);RenderTexture.ReleaseTemporary(full);
                    }
                }
            }
            Debug.Log($"COSTUME_VIEW {mark.label} sec={garden.ConcertPosition:F4} at {garden.MusicalTime}");
        }finally{
            cam.targetTexture=null;RenderTexture.active=last;RenderTexture.ReleaseTemporary(rt);
            UnityEngine.Object.DestroyImmediate(tex);
        }
    }
    static void Tick(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++frames<12)return;
        try{
            if(!garden)Begin();
            if(step<0){
                if(++step<0)return;
                Frame();
            }
            while(garden.Current==Moment.Concert){
                // Check convergence independently at a moving eye position
                // and include the responsive arm, spin and fabric poses.
                float t=garden.AriaPosition;
                garden.monitor.transform.position=HallPlan.Eye(2)+new V(.31f*Sin(.41f*t),.12f*Cos(.63f*t),0);
                garden.Rehearse(Reel.Conduct(garden,1f/72),1f/72);
                CheckClock();
                if(garden.OnStage){nPose++;Fit();}
                if(sample<Samples.Length&&garden.ConcertPosition>=Samples[sample].at){
                    step=-2;EditorApplication.QueuePlayerLoopUpdate();return;
                }
            }
            Check(sample==38&&sample==Samples.Length,"missing frames");
            Check(beats==56&&cues>0&&garden.Responses==garden.ConcertEvents,"all score pulses reached");
            Check(garden.ReturnClock>=55.5&&garden.ReturnClock<55.5+1.0/72&&garden.ReturnError<.00001f,
                "drop meets the wand on the first frame at 55.5 seconds");
            Check(garden.ConcertPosition>=57.5&&garden.ConcertPosition<57.5+1.0/72&&garden.WeatherWeight==0&&
                garden.RainbowAlpha==0&&Shader.GetGlobalFloat("_RGDay")==0,"neutral camera at curtain");
            Check(garden.InvitationMask==7&&garden.ContactMask==15&&garden.DropReturned,
                "three responses, four gazes and final drop");
            motion.Report();
            feet.Report();
            HemSweep.Report();
            Check(nPose==HemSweep.checkedPoses&&nPose>=57*72,"incomplete motion samples");
            Check(HemSweep.intersections==0,"a leg centre line crosses the skirt");
            Debug.Log($"DANCE_SYNC_PASS recordingBeats={beats} codaCues={cues} responses={garden.Responses} " +
                $"pulses={string.Join("/",garden.Played)} handoff={garden.ReturnClock:F6} errorM={garden.ReturnError:F7} " +
                $"duration={garden.ConcertPosition:F6} end={garden.MusicalTime:F5} frames={framesChecked}");
            SessionState.SetBool(Key,false);
            Debug.Log($"COSTUME_PASS poses={nPose} measured={HemSweep.checkedPoses} crossings={HemSweep.intersections} views={sample} longestEdge={longest:F5}");
            EditorApplication.Exit(0);
        }catch(Exception e){
            Debug.LogException(e);SessionState.SetBool(Key,false);EditorApplication.Exit(1);
        }
    }
    static int nPose;
}
}
