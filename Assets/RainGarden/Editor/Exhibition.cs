using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;
using System.Linq;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
public static class Exhibition {
    public const string Scene="Assets/RainGarden/Scenes/AfterRain.unity";
    public static void Bake(){
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var rig=Art.Root(null,"雨落之后  |  宁波植物园").gameObject;
        var w=rig.AddComponent<GardenWorld>();
        w.beds[0]=Art.Root(w.transform,"A   ⑦  雨与弦",new V(.86f,.70f,1.39f));
        w.beds[1]=Art.Root(w.transform,"B   ⑦  瓶子草森林",new V(0,.70f,-1.39f));
        w.beds[1].localRotation=Quaternion.Euler(0,180,0);
        w.beds[2]=Art.Root(w.transform,"C   ⑥  捕蝇草",new V(-.86f,.70f,1.39f));
        Art.Prepare();
        Flora.Create(w);Pavilion.Create(w);
        var desktop=new GameObject("过道视角  ·  Desktop",typeof(Camera),typeof(AudioListener));desktop.tag="MainCamera";
        var cam=desktop.GetComponent<Camera>();cam.nearClipPlane=.025f;cam.farClipPlane=30;cam.fieldOfView=47;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.56f,.76f,.76f);cam.allowHDR=false;
        cam.transform.position=HallPlan.Eye(0);cam.transform.LookAt(w.Center(0));
        var xr=(GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCameraRig.prefab"));
        xr.SetActive(false);
        var manager=xr.GetComponent<OVRManager>();manager.trackingOriginType=OVRManager.TrackingOrigin.Stage;manager.isInsightPassthroughEnabled=true;
        PrefabUtility.RecordPrefabInstancePropertyModifications(manager);
        xr.AddComponent<OVRPassthroughLayer>();
        foreach(var c in xr.GetComponentsInChildren<Camera>(true)){
            c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.clear;c.allowHDR=false;c.nearClipPlane=.025f;c.farClipPlane=26;
            PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        }
        if(!xr.GetComponentInChildren<AudioListener>(true))xr.GetComponent<OVRCameraRig>().centerEyeAnchor.gameObject.AddComponent<AudioListener>();
        PrefabUtility.RecordPrefabInstancePropertyModifications(xr);
        RenderSettings.ambientLight=new Color(.73f,.82f,.82f);
        var lamp=new GameObject("Sun").AddComponent<Light>();lamp.type=LightType.Directional;lamp.intensity=1;
        lamp.transform.rotation=Quaternion.Euler(46,-42,0);lamp.shadows=LightShadows.None;
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,Scene))throw new System.Exception("Cannot save RainGarden scene");
        Debug.Log("GARDEN_BAKE "+w.GetComponentsInChildren<MeshFilter>(true).Sum(m=>m.sharedMesh.vertexCount));
        if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null){
            foreach(int k in new[]{0,1,2,3}){
                cam.transform.position=k==3?new V(3.31f,1.86f,.52f):HallPlan.Eye(k);
                cam.transform.LookAt(k==3?new V(0,.73f,0):w.Center(k));
                Capture(cam,"Baked"+k);
            }
        }
    }

    public static void UpdatePlanting(){
        if(!Application.isBatchMode)throw new System.InvalidOperationException();
        var scene=EditorSceneManager.OpenScene(Scene);
        var w=Object.FindAnyObjectByType<GardenWorld>();
        for(int i=0;i<8;i++)GardenWorld.Plant(w.traps[i],i);
        EditorUtility.SetDirty(w);
        EditorSceneManager.MarkSceneDirty(scene);
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Cannot update beds");
        Debug.Log("PLANTING_READY");
    }
    public static void Open(){
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
        if(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=Scene)EditorSceneManager.OpenScene(Scene);
        FocusExhibit();
    }
    static void FocusExhibit(){
        var w=Object.FindAnyObjectByType<GardenWorld>();
        if(!w||!Camera.main)return;
        Selection.activeGameObject=w.gameObject;
        if(SceneView.lastActiveSceneView){
            SceneView.lastActiveSceneView.LookAt(w.Center(0),Camera.main.transform.rotation,1.21f,false,true);
            SceneView.lastActiveSceneView.Repaint();
        }
        Debug.Log("GARDEN_READY "+Scene);
    }
    static void Performer(RainGarden show){
        show.performerPrefab=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/AfterRain/Sylph/Sylph_Rain.prefab");
        if(!show.performerPrefab)throw new System.InvalidOperationException("Missing Sylph prefab");
        EditorUtility.SetDirty(show);
    }
    public static void Install(){
        var scene=EditorSceneManager.OpenScene(Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        var w=Object.FindAnyObjectByType<GardenWorld>();
        var show=w.GetComponent<RainGarden>();
        if(!show)show=w.gameObject.AddComponent<RainGarden>();
        Performer(show);show.monitor=Camera.main;show.headset=Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        const string sound="Assets/RainGarden/Sound/";
        show.originalScore=AssetDatabase.LoadAssetAtPath<TextAsset>(sound+"RainScore.json");
        var clips=Directory.GetFiles(sound,"*.wav").Where(p=>!p.EndsWith("contact.wav")).OrderBy(p=>p).ToArray();
        foreach(var path in clips){
            var importer=(AudioImporter)AssetImporter.GetAtPath(path);
            var options=importer.defaultSampleSettings;
            if(options.compressionFormat==AudioCompressionFormat.PCM&&options.preloadAudioData)continue;
            options.loadType=AudioClipLoadType.DecompressOnLoad;
            options.compressionFormat=AudioCompressionFormat.PCM;
            options.preloadAudioData=true;
            importer.defaultSampleSettings=options;
            importer.SaveAndReimport();
        }
        show.recordings=clips.Select(p=>AssetDatabase.LoadAssetAtPath<AudioClip>(p)).ToArray();
        if(show.recordings.Length<16||show.recordings.Any(c=>!c)||!show.headset||!show.originalScore)throw new System.InvalidOperationException("Missing rehearsal asset");
        var xr=UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        xr.InitManagerOnStart=false;
        var manager=xr.Manager;
        if(manager.activeLoaders.Count==0)UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(manager,"UnityEngine.XR.OpenXR.OpenXRLoader",BuildTargetGroup.Standalone);
        var settings=UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        foreach(var f in settings.GetFeatures()){
            if(f.GetType().Name=="OculusTouchControllerProfile"||f.GetType().Name=="MetaQuestTouchPlusControllerProfile"){
                f.enabled=true;EditorUtility.SetDirty(f);
            }
        }
        EditorUtility.SetDirty(xr);EditorUtility.SetDirty(manager);EditorUtility.SetDirty(settings);
        Debug.Log("GARDEN_INSTALL "+show.recordings.Length+" clips, loader "+manager.activeLoaders.Count);
        var sceneView=SceneView.lastActiveSceneView;
        if(sceneView)sceneView.LookAt(w.Center(0),Camera.main.transform.rotation,1.21f);
        Selection.activeGameObject=w.gameObject;
        EditorUtility.SetDirty(show);
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene);
        File.WriteAllText("Library/LastSceneManagerSetup.txt","sceneSetups:\n- path: "+Scene+"\n  isLoaded: 1\n  isActive: 1\n  isSubScene: 0\n");
    }
    // Reuse the plant meshes and audio bindings when rebuilding the terraces.
    public static void Replan(){
        var scene=EditorSceneManager.OpenScene(Scene);
        var w=Object.FindAnyObjectByType<GardenWorld>();
        var show=w.GetComponent<RainGarden>();
        Performer(show);var cam=show.monitor;
        if(!w.pavilion||w.pavilion.parent!=w.transform||!w.pavilion.name.StartsWith("温室实景模拟"))
            throw new System.InvalidOperationException("Unrecognized desktop environment");
        var materials=AssetDatabase.LoadAllAssetsAtPath(Art.prefix+"Conservatory.asset").OfType<Material>();
        string[] labels={"Structure","Foliage","Veined trumpets","Slate","Water","Island","Luminous","Dew","Skylight","Bog"};
        for(int i=0;i<10;i++)Art.mats[i]=materials.First(m=>m.name==labels[i]);
        Art.rng=new System.Random(829);
        string path=Art.prefix+"Terraces.asset";
        Art.bank=AssetDatabase.LoadMainAssetAtPath(path);
        if(!Art.bank){
            Art.bank=new Material(Art.mats[0]){name="Terraces"};
            AssetDatabase.CreateAsset(Art.bank,path);
        }
        Art.UseTerraces();
        Object.DestroyImmediate(w.pavilion.gameObject);
        Pavilion.Create(w);
        cam.transform.position=HallPlan.Eye(0);cam.transform.LookAt(w.Center(0));cam.fieldOfView=53;
        EditorUtility.SetDirty(w);
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene))throw new System.Exception("Cannot save rebuilt greenhouse");
        Debug.Log("GARDEN_LAYOUT "+w.pavilion.GetComponentsInChildren<MeshFilter>().Length+" sets");
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
        cam.transform.position=new V(3.32f,1.64f,.58f);cam.transform.LookAt(new V(-.54f,.72f,-.33f));
        cam.fieldOfView=68;Capture(cam,"FromDesert");
        cam.transform.position=new V(-3.34f,1.75f,1.75f);cam.transform.LookAt(new V(.11f,.79f,-.48f));
        cam.fieldOfView=65;Capture(cam,"FromRainforest");
        w.canopy.gameObject.SetActive(false);cam.orthographic=true;cam.orthographicSize=3.09f;
        cam.transform.SetPositionAndRotation(new V(0,2.95f,0),Quaternion.Euler(90,0,0));Capture(cam,"Floorplan");
    }
    // Editor-only overhead for the exhibit review. The labels, sight lines
    // and standing points are projected from this very scene, never in Play.
    public static void VisitorPlan(){
        var w=Object.FindAnyObjectByType<GardenWorld>();
        var main=w.GetComponent<RainGarden>().monitor;
        var root=new GameObject("导览图预览");
        var cam=root.AddComponent<Camera>();cam.CopyFrom(main);cam.enabled=false;
        cam.orthographic=true;cam.orthographicSize=3.57f;cam.aspect=1.6f;
        cam.transform.SetPositionAndRotation(new V(0,3,0),Quaternion.Euler(90,0,0));
        var before=w.canopy.gameObject.activeSelf;
        w.canopy.gameObject.SetActive(false);
        try{
            var parent=new GameObject("展位图例",typeof(RectTransform),typeof(Canvas)).GetComponent<RectTransform>();
            parent.SetParent(cam.transform,false);parent.localPosition=V.forward*.46f;
            parent.localScale=V.one*(cam.orthographicSize*2/800);
            parent.sizeDelta=new Vector2(1280,800);
            var canvas=parent.GetComponent<Canvas>();canvas.renderMode=RenderMode.WorldSpace;canvas.worldCamera=cam;
            var font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimSun","Arial"},34);
            var deep=Art.C(0x0c302f);var amber=Art.C(0xffd187);var white=Art.C(0xf6f5e2);var light=Art.C(0x9fd8c8);
            RectTransform Box(string name,float x,float y,float width,float height){
                var t=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();t.SetParent(parent,false);
                t.localPosition=new V(x-640,400-y,0);t.sizeDelta=new Vector2(width,height);return t;
            }
            void Shape(float x,float y,float width,float height,Color col,float angle=0){
                var t=Box("标记",x,y,width,height);t.localRotation=Quaternion.Euler(0,0,angle);
                t.gameObject.AddComponent<UnityEngine.UI.Image>().color=col;
            }
            void Type(string text,float x,float y,int size,Color col){
                var t=Box(text,x,y,410,64).gameObject.AddComponent<UnityEngine.UI.Text>();
                t.font=font;t.text=text;t.color=col;t.fontSize=size;t.alignment=TextAnchor.MiddleCenter;
                t.horizontalOverflow=HorizontalWrapMode.Overflow;t.verticalOverflow=VerticalWrapMode.Overflow;
            }
            float s=400/cam.orthographicSize;
            Vector2 Map(V p)=>new Vector2(640+p.x*s,400-p.z*s);
            void Line(Vector2 a,Vector2 b,Color col,float width){
                Vector2 diff=b-a,m=(b+a)*.5f;
                Shape(m.x,m.y,diff.magnitude+.6f,width,col,-Mathf.Atan2(diff.y,diff.x)*Mathf.Rad2Deg);
            }
            void Path(Vector2 a,Vector2 b){
                Line(a,b,deep,5.8f);Line(a,b,amber,2.65f);
                Vector2 f=(b-a).normalized;
                Vector2 n=new Vector2(-f.y,f.x);
                var p=Vector2.Lerp(a,b,.53f);
                foreach(int sign in new[]{-1,1})Line(p-f*9+n*(sign*5.8f),p,amber,3.2f);
            }
            Shape(120,400,240,800,deep);Shape(1160,400,240,800,deep);
            Shape(640,37,806,74,deep);Shape(640,765,806,70,deep);
            Shape(640,74,802,2,amber);Shape(640,730,802,2,amber);
            Type("雨 落 之 后     /     宁波植物园 · 食虫植物馆",640,37,25,white);
            Type("Unity 桌面预览     ·     金线为建议动线，站位和尺寸需现场校准",640,765,17,light);
            Type("热带雨林馆",120,147,23,white);Type("←   出口",120,181,20,amber);
            Type("沙生植物馆",1160,285,23,white);Type("←   入口",1160,320,20,amber);
            Type("B   风与花",120,487,23,amber);Type("上挑瓶盖 · 白絮送风",120,531,18,white);
            Type("一瓶一花 · 挥动花浪",120,562,18,white);
            Type("A   水与弦",1160,487,23,amber);Type("引雨转叶 · 织丝成弦",1160,531,18,white);
            Type("横挥清风 · 拂过三弦",1160,562,18,white);
            Type("C   夹叶节拍",1160,146,23,amber);Type("引光虫逗捕蝇草",1160,188,18,white);
            Type("掠过金弧 · 八株合奏",1160,219,18,white);
            Type("雨停虹升",120,351,18,light);Type("挥动手柄，指挥合奏",120,381,16,light);
            var a=Map(HallPlan.Eye(0));var b=Map(HallPlan.Eye(1));var c=Map(HallPlan.Eye(2));
            Path(new Vector2(1041,331),a);Path(a,b);Path(b,c);Path(c,new Vector2(509,481));Path(new Vector2(509,481),new Vector2(433,391));
            Path(new Vector2(433,391),new Vector2(380,193));Path(new Vector2(380,193),new Vector2(239,193));
            for(int i=0;i<3;i++){
                var p=Map(HallPlan.Eye(i));var q=Map(w.beds[i].position);
                var d=(q-p).normalized;
                for(int j=0;j<6;j++){
                    var u=p+d*(22+8*j);Shape(u.x,u.y,4,4,white,45);
                }
                Shape(p.x,p.y,26,26,amber,45);Shape(p.x,p.y,23,23,deep,45);
                Type(new[]{"A","B","C"}[i],p.x,p.y,17,white);
            }
            void Label(float x,float y,float width,string caption){
                Shape(x,y,width,37,deep);Shape(x,y+18,width,2,amber);Type(caption,x,y-1,17,white);
            }
            Label(659,178,217,"C    捕蝇草 · 合奏");
            Label(517,679,235,"B    瓶子草与捕虫堇");
            Label(827,679,235,"A    猪笼草与茅膏菜");
            Canvas.ForceUpdateCanvases();Capture(cam,"VisitorPlan");Debug.Log("SHOT VisitorPlan");
        }finally{w.canopy.gameObject.SetActive(before);Object.DestroyImmediate(root);}
    }
    public static void Review(){
        EditorSceneManager.OpenScene(Scene);
        var w=Object.FindAnyObjectByType<GardenWorld>();
        var cam=Camera.main;
        foreach(int k in new[]{0,1,2,3}){
            cam.transform.position=k==3?new V(3.31f,1.86f,.52f):HallPlan.Eye(k);
            cam.transform.LookAt(k==3?new V(0,.73f,0):w.Center(k));
            Capture(cam,"Look"+k);
        }
    }
    public static void Capture(Camera cam,string file,System.Action<Texture2D> inspect=null){
        var rt=RenderTexture.GetTemporary(1920,1200,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,2);
        var old=RenderTexture.active;var prev=cam.targetTexture;
        Texture2D img=null;
        try{
            cam.targetTexture=rt;cam.Render();
            RenderTexture.active=rt;img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            img.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);img.Apply();
            Directory.CreateDirectory("work/Review");File.WriteAllBytes("work/Review/"+file+".jpg",img.EncodeToJPG(94));
            RenderTexture.active=old;
            inspect?.Invoke(img);
        }finally{
            cam.targetTexture=prev;RenderTexture.active=old;
            if(img)Object.DestroyImmediate(img);
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
}
