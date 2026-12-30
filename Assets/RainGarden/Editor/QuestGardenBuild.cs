using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;

namespace Ningbo.Rain.Editor {
#if UNITY_ANDROID
// Compress the launcher DEX in the APK. Unity's seekable PCM resources
// keep the normal Android packaging and remain byte-identical.
internal sealed class QuestDexPackaging : UnityEditor.Android.IPostGenerateGradleAndroidProject {
    public int callbackOrder=>100;
    public void OnPostGenerateGradleAndroidProject(string path){
        var gradle=Path.Combine(path,"..","launcher","build.gradle");
        const string option="android.packaging.dex.useLegacyPackaging = true";
        if(!File.ReadAllText(gradle).Contains(option))File.AppendAllText(gradle,"\n"+option+"\n");
    }
}
#endif
// This runs on Unity's build-scene copy. The PC greenhouse and its textures
// have no purpose in passthrough. Retain the empty root for visibility checks.
public sealed class QuestGardenBuild : IProcessSceneWithReport {
    public int callbackOrder=>100;
    internal static void InspectScene(Scene scene){
        int missing=0;
        RainGarden game=null;
        foreach(var root in scene.GetRootGameObjects()){
            if(!game)game=root.GetComponentInChildren<RainGarden>(true);
            foreach(var item in root.GetComponentsInChildren<Transform>(true)){
                int count=GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(item.gameObject);
                if(count>0)Debug.LogError($"Missing scripts on {item.name}: {count}",item);
                missing+=count;
            }
        }
        if(missing>0||!game||!game.monitor||!game.headset||!game.performerPrefab||!game.originalScore||
            !game.headset.GetComponent<OVRPassthroughLayer>()||game.recordings.Length!=16||game.recordings.Any(c=>!c))
            throw new BuildFailedException("AfterRain scene, controller rig, performer or recordings incomplete.");
        var garden=game.GetComponent<GardenWorld>();
        void Check(Transform[] data,int expected){
            if(data==null||data.Length!=expected||data.Any(t=>!t))
                throw new BuildFailedException("Missing or unassigned botanical interaction reference.");
        }
        Check(garden.beds,3);Check(garden.pitchers,2);Check(garden.leaves,2);Check(garden.lips,2);
        Check(garden.tips,2);Check(garden.spires,6);Check(garden.beads,6);Check(garden.pipes,6);
        Check(garden.mouths,6);Check(garden.rosettes,6);Check(garden.blooms,6);Check(garden.petals,6);
        for(int i=0;i<6;i++){
            if(!garden.mouths[i].IsChildOf(garden.pipes[i])||!garden.pipes[i].GetComponent<MeshFilter>().sharedMesh||
               Mathf.Abs(garden.pipes[i].localPosition.x-garden.rosettes[i].localPosition.x)>.0001f)
                throw new BuildFailedException("Missing pipe mesh, mouth or aligned violet "+i);
        }
        Check(garden.traps,8);Check(garden.jaws,16);Check(garden.sensors,16);
        Debug.Log($"QUEST_REFERENCES missing={missing} headset={game.headset.name} performer={game.performerPrefab.name} families=5 pipes=6 violets=6 recordings={game.recordings.Length}");
    }
    public void OnProcessScene(Scene scene, BuildReport report){
        if(report==null||report.summary.platform!=BuildTarget.Android||scene.path!=Exhibition.Scene)return;
        InspectScene(scene);
        foreach(var root in scene.GetRootGameObjects()){
            var garden=root.GetComponentInChildren<GardenWorld>(true);
            if(!garden||!garden.pavilion)continue;
            var room=garden.pavilion;
            foreach(var bed in garden.beds)
                if(!bed||bed==room||bed.IsChildOf(room))throw new BuildFailedException("Check plant hierarchy before stripping the desktop scenery.");
            int triangles=0;
            foreach(var mf in room.GetComponentsInChildren<MeshFilter>(true)){
                var mesh=mf.sharedMesh;
                if(mesh)for(int i=0;i<mesh.subMeshCount;i++)triangles+=(int)mesh.GetIndexCount(i)/3;
            }
            for(int i=room.childCount-1;i>=0;i--)UnityEngine.Object.DestroyImmediate(room.GetChild(i).gameObject);
            garden.canopy=null;
            room.gameObject.SetActive(false);
            Debug.Log($"QUEST_SCENE removedDesktopTriangles={triangles} beds={garden.beds.Length}");
        }
    }

    [MenuItem("Rain Garden/Quest 3/Build APK")]
    public static void Build(){
        if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.Android)
            throw new BuildFailedException("Switch the active build platform to Android first.");
        var xr=XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Android);
        if(!xr||!xr.InitManagerOnStart||!xr.Manager||!xr.Manager.activeLoaders.Any(l=>l is OpenXRLoader))
            throw new BuildFailedException("OpenXR must start on Android.");
        var settings=OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        var apis=PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        Debug.Log($"QUEST_RENDER Android graphics={apis.FirstOrDefault()} mode={settings.renderMode} color={PlayerSettings.colorSpace} features={string.Join(",",settings.GetFeatures().Where(f=>f.enabled).Select(f=>f.name))}");
        if(apis.Length==0||apis[0]!=GraphicsDeviceType.Vulkan||
            (PlayerSettings.Android.targetArchitectures&AndroidArchitecture.ARM64)==0)
            throw new BuildFailedException("Check Android Vulkan and ARM64 settings.");
        var file=Path.GetFullPath("Builds/Quest3/AfterRain-Quest3.apk");
        var args=Environment.GetCommandLineArgs();
        int outAt=Array.IndexOf(args,"-gardenApk");
        if(outAt>=0&&outAt+1<args.Length)file=Path.GetFullPath(args[outAt+1]);
        else if(!Application.isBatchMode){
            file=EditorUtility.SaveFilePanel("Quest 3",Path.GetDirectoryName(file),"AfterRain-Quest3","apk");
            if(string.IsNullOrEmpty(file))return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        bool oldBundle=EditorUserBuildSettings.buildAppBundle;
        try {
            EditorUserBuildSettings.buildAppBundle=false;
            var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{
                scenes=new[]{Exhibition.Scene},locationPathName=file,target=BuildTarget.Android,
                options=BuildOptions.None
            });
            var summary=result.summary;
            foreach(var step in result.steps)foreach(var message in step.messages){
                if(message.type==LogType.Warning||message.type==LogType.Error)
                    Debug.Log($"QUEST_DETAIL {step.name} {message.type} {message.content}");
            }
            long size=File.Exists(file)?new FileInfo(file).Length:0;
            Debug.Log($"QUEST_BUILD {summary.result} errors={summary.totalErrors} warnings={summary.totalWarnings} apkBytes={size} output={file}");
            if(summary.result!=BuildResult.Succeeded||!File.Exists(file))throw new BuildFailedException("Quest build failed.");
        } finally {EditorUserBuildSettings.buildAppBundle=oldBundle;}
    }
}
}
