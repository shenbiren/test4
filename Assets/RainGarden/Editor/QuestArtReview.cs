using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Deterministic close views, separate from the normal Play rehearsal and from
// the desktop greenhouse. No head pose, camera or object is saved to the scene.
public static class QuestArtReview {
    static string folder;
    static Camera cam;
    static GardenWorld world;
    static readonly Color background = new Color32(35,54,62,255);
    static readonly int presence=Shader.PropertyToID("_Presence"),glow=Shader.PropertyToID("_Glow");
    static void Require(bool ok,string reason) {
        if(!ok)throw new InvalidOperationException("ART_FAIL "+reason);
    }
    static void Count(Transform root,string label) {
        var renderers=root.GetComponentsInChildren<Renderer>(true);
        int v=0,tri=0,draws=0;
        foreach(var r in renderers) {
            var mesh=r is SkinnedMeshRenderer sk?sk.sharedMesh:r.TryGetComponent<MeshFilter>(out var mf)?mf.sharedMesh:null;
            if(!mesh)continue;
            v+=mesh.vertexCount;
            Require(mesh.bounds.size.sqrMagnitude>0 && float.IsFinite(mesh.bounds.size.sqrMagnitude),mesh.name+" bounds");
            foreach(var mat in r.sharedMaterials) {
                Require(mat&&mat.shader&&mat.shader.isSupported&&!ShaderUtil.ShaderHasError(mat.shader),r.name+" shader");
            }
            for(int i=0;i<mesh.subMeshCount;i++) {
                int t=(int)mesh.GetIndexCount(i)/3;tri+=t;draws++;
                if(r is SkinnedMeshRenderer) {
                    var uv=mesh.uv;var pts=mesh.vertices;var ids=mesh.GetIndices(i);var m=r.sharedMaterials[i];
                    var tex=new Bounds(uv[ids[0]],V.zero);var local=new Bounds(pts[ids[0]],V.zero);
                    foreach(int k in ids){tex.Encapsulate(uv[k]);local.Encapsulate(pts[k]);}
                    Debug.Log($"ART_SLOT {r.name} {m.name} tri={t} uv={tex.min:F4}..{tex.max:F4} pos={local.min:F4}..{local.max:F4}");
                }
            }
            if(label!="Desktop")Debug.Log($"ART_PART {r.name} {mesh.vertexCount} {mesh.GetIndexCount(0)/3}");
        }
        Debug.Log($"ART_COUNTS {label} vertices={v} triangles={tri} submeshes={draws}");
    }
    static void Frame(string label,V eye,V focus,float fov,bool pair=false) {
        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus-eye,V.up));
        cam.fieldOfView=fov;
        cam.backgroundColor=background;
        Picture(label);
        if(!pair)return;
        var side=cam.transform.right*.032f;
        cam.backgroundColor=Color.clear;
        var left=Picture(label+"-L",true,-side);
        var right=Picture(label+"-R",true,side);
        Require(Abs(left-right)<.35f*Max(left,right),label+" left vs right coverage");
        Debug.Log($"ART_PAIR {label} left={left} right={right} parallel cameras at 64mm");
        cam.backgroundColor=new Color32(218,224,211,255);
        Picture(label+"-Bright");
    }
    // Keep the complete gesture in both images. The parallel eye offsets
    // reduce the horizontal safe area at each target's actual depth.
    static void FramedPair(string label,V eye,float minimumFov,params V[] targets){
        V focus=V.zero;
        foreach(V p in targets)focus+=p;
        focus/=targets.Length;
        var inverse=Quaternion.Inverse(Quaternion.LookRotation(focus-eye,V.up));
        float extent=0;
        foreach(V point in targets){
            var p=inverse*(point-eye);
            Require(p.z>.14f,label+" target in front of both eyes");
            extent=Max(extent,Max(Abs(p.y),(Abs(p.x)+.032f)*1100/1600)/p.z);
        }
        float fov=Max(minimumFov,2*Rad2Deg*Atan(extent*1.26f));
        Require(float.IsFinite(fov)&&fov<88,label+" gesture fits binocular view");
        Frame(label,eye,focus,fov,true);
    }
    // The edit-mode material pass has no runtime meshes. The 72 Hz play
    // audit calls this between timing windows with the live guide geometry.
    public static void LivePair(RainGarden show,string label,float minimumFov,params V[] targets){
        Require(Application.isPlaying,"live gesture outside play mode");
        folder="work/ArtReview";Directory.CreateDirectory(folder);
        cam=show.monitor;
        var t=cam.transform;
        V eye=t.position;Quaternion rotation=t.rotation;
        float fov=cam.fieldOfView,aspect=cam.aspect;
        var clear=cam.clearFlags;var color=cam.backgroundColor;
        try{
            cam.clearFlags=CameraClearFlags.SolidColor;
            Canvas.ForceUpdateCanvases();
            FramedPair("Live-"+label,eye,minimumFov,targets);
            Debug.Log($"ART_LIVE {label} targets={targets.Length} fov={cam.fieldOfView:F1} phase={show.Current} age={show.Age:F3}");
        }finally{
            t.SetPositionAndRotation(eye,rotation);cam.fieldOfView=fov;cam.aspect=aspect;
            cam.clearFlags=clear;cam.backgroundColor=color;
        }
    }
    // Compare identical, uncompressed pixels. Changing the material must
    // preserve the silhouette on both dark and bright passthrough.
    sealed class PlantFrame {
        public int opaque,legibleDark,legibleBright;
        public double chroma,luma;
        public void Add(Color32 p){
            ++opaque;
            int lo=Min(Min((int)p.r,p.g),p.b),hi=Max(Max((int)p.r,p.g),p.b);
            chroma+=hi-lo;
            luma+=.26*p.r+.65*p.g+.09*p.b;
            if(Abs(p.r-35)+Abs(p.g-54)+Abs(p.b-62)>49)++legibleDark;
            if(Abs(p.r-218)+Abs(p.g-224)+Abs(p.b-211)>49)++legibleBright;
        }
    }
    static void PlantStates(int bed){
        var parts=world.beds[bed].GetComponentsInChildren<MeshRenderer>(true)
            .Where(r=>r.sharedMaterial&&r.sharedMaterial.shader.name=="RainGarden/Botanical").ToArray();
        string label="ABC"[bed].ToString();
        Require(parts.Length>0,label+" has botanical surfaces");
        foreach(var r in parts){
            var material=r.sharedMaterial;
            Require(material.HasProperty(presence)&&material.HasProperty(glow)&&
                material.renderQueue<=(int)RenderQueue.GeometryLast&&material.GetTag("RenderType",false)=="Opaque",
                label+" botanical depth and controls");
        }
        var block=new MaterialPropertyBlock();
        // Editor-only property overrides avoid modifying any shared .mat.
        PlantFrame Capture(string name,Vector4 state,float strength=0){
            block.SetVector(presence,state);block.SetFloat(glow,strength);
            foreach(var part in parts)part.SetPropertyBlock(block);
            var result=new PlantFrame();
            cam.backgroundColor=Color.clear;
            string key=label+"-"+name;
            Picture(key,true,default,result);
            Require(result.legibleDark>result.opaque*.55&&result.legibleBright>result.opaque*.55,
                key+" foreground contrast");
            result.chroma/=result.opaque;result.luma/=result.opaque;
            Debug.Log($"ART_PRESENCE {key} opaque={result.opaque} chroma={result.chroma:F2} luma={result.luma:F2} dark={result.legibleDark} bright={result.legibleBright}");
            return result;
        }
        try{
            var quiet=Capture("Dormant",new Vector4(1,0,0,0));
            var active=Capture("Awake",Vector4.zero);
            var resolved=Capture("After",new Vector4(0,1,0,0));
            var echo=Capture("Resonance",new Vector4(0,1,0,0),.86f);
            Require(quiet.opaque==active.opaque&&resolved.opaque==active.opaque&&echo.opaque==active.opaque,
                label+" changing presence preserves opaque depth coverage");
            Require(quiet.chroma<active.chroma&&resolved.chroma<active.chroma&&
                Math.Abs(quiet.luma-resolved.luma)+Math.Abs(quiet.chroma-resolved.chroma)>.2,
                label+" three distinguishable plant states");
            Require(echo.luma>resolved.luma+.8,label+" local resonance is visible");
        }finally{
            foreach(var part in parts)part.SetPropertyBlock(null);
        }
    }
    static int Picture(string label,bool alpha=false,V offset=default,PlantFrame stats=null) {
        const int width=1600,height=1100;
        var rt=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB,4);
        var old=RenderTexture.active;var previous=cam.targetTexture;
        var img=new Texture2D(width,height,TextureFormat.RGBA32,false);
        var pos=cam.transform.position;
        try{
            cam.transform.position=pos+offset;
            cam.targetTexture=rt;cam.aspect=width/(float)height;cam.Render();RenderTexture.active=rt;
            img.ReadPixels(new Rect(0,0,width,height),0,0,false);img.Apply(false);
            var pixels=img.GetRawTextureData<Color32>();int solid=0,clear=0,mid=0,error=0;
            foreach(var p in pixels) {
                if(p.a>249){solid++;stats?.Add(p);}else if(p.a<6)clear++;else mid++;
                if(p.r>=250&&p.b>=250&&p.g<7)error++;
            }
            Require(error<50,label+" possible error shader");
            if(alpha) {
                Require(solid>3000 && clear>3000,label+" expected transparent clear and opaque subjects");
                if(label.StartsWith("Live-",StringComparison.Ordinal))
                    Require(mid>1200,label+" missing translucent gesture details");
                Debug.Log($"ART_ALPHA {label} solid={solid} clear={clear} edge={mid}");
            }
            File.WriteAllBytes(Path.Combine(folder,label+(alpha?".png":".jpg")),alpha?img.EncodeToPNG():img.EncodeToJPG(96));
            return solid;
        }finally{
            cam.transform.position=pos;cam.targetTexture=previous;RenderTexture.active=old;
            UnityEngine.Object.DestroyImmediate(img);RenderTexture.ReleaseTemporary(rt);
        }
    }
    public static void Run(){
        Require(Application.isBatchMode && SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"use graphics-enabled batch mode");
        var args=Environment.GetCommandLineArgs();int n=Array.IndexOf(args,"-artFolder");
        folder=n>=0?args[n+1]:"work/ArtReview";Directory.CreateDirectory(folder);
        EditorSceneManager.OpenScene(Exhibition.Scene);
        world=UnityEngine.Object.FindAnyObjectByType<GardenWorld>();
        var show=world.GetComponent<RainGarden>();cam=show.monitor;
        cam.clearFlags=CameraClearFlags.SolidColor;cam.allowMSAA=true;
        Shader.SetGlobalFloat("_RGDay",0);Shader.SetGlobalFloat("_RGRain",1);Shader.SetGlobalFloat("_RGFloor",0);
        Shader.SetGlobalFloat("_RGDissolve",0);
        var rig=UnityEngine.Object.Instantiate(show.performerPrefab);
        rig.transform.SetPositionAndRotation(new V(0,5,0),Quaternion.identity);
        Count(rig.transform,"Sylph");Count(world.pavilion,"Desktop");
        world.pavilion.gameObject.SetActive(false);
        for(int i=0;i<8;i++)GardenWorld.Plant(world.traps[i],i);
        for(int i=0;i<6;i++){world.blooms[i].localScale=V.one;world.petals[i].localScale=V.one;}
        for(int i=0;i<3;i++) {
            for(int k=0;k<3;k++)world.beds[k].gameObject.SetActive(i==k);
            Count(world.beds[i],"ABC"[i].ToString());
            V P(float x,float y,float z)=>world.At(i,x,y,z);
            Frame("ABC"[i]+"-Group",P(0,.81f,-1.72f),P(0,.394f,-.02f),i==2?52:42,true);
            PlantStates(i);
            if(i==0) {
                FramedPair("A-BendPath",P(-.39f,.64f,-1.08f),39,world.tips[0].position,world.lips[0].position);
                FramedPair("A-Threads",P(0,.71f,-1.31f),39,world.beads.Select(t=>t.position).ToArray());
                Frame("A-Pitcher",P(-.12f,.53f,-.79f),P(-.314f,.302f,-.075f),37);
                Frame("A-Sundew",P(-.75f,.65f,-.69f),P(-.53f,.51f,-.115f),39);
                Frame("A-Leaf",P(-.46f,1.17f,-.64f),P(-.57f,.724f,.05f),39);
                Frame("A-Lip",P(.47f,.68f,-.39f),P(.3f,.36f,-.067f),31);
            } else if(i==1) {
                FramedPair("B-PollenPath",P(-.24f,.79f,-1.22f),43,world.mouths[1].position,
                    world.mouths[2].position,world.rosettes[1].position,world.rosettes[2].position);
                Frame("B-Trumpet",P(-.18f,.92f,-.52f),P(.02f,.63f,.17f),43);
                Frame("B-Violet",P(-.59f,.72f,-1.10f),P(-.524f,.44f,-.255f),45);
                Frame("B-Rosette",P(.45f,.71f,-.695f),P(.396f,.207f,-.28f),35);
            } else {
                var q=world.traps[3].position;
                FramedPair("C-BeatTargets",P(0,.65f,-1.02f),38,q,world.traps[4].position,
                    world.sensors[6].position,world.sensors[9].position);
                FramedPair("C-SweepTargets",P(0,1.17f,-1.36f),43,world.traps.Select(t=>t.position).ToArray());
                Frame("C-Open",q+new V(.078f,.27f,-.47f),q,32);
                Frame("C-Side",q+new V(-.24f,.086f,-.51f),q-V.up*.123f,44);
                for(int j=0;j<2;j++)world.jaws[6+j].localRotation=Quaternion.Euler(0,0,(2*j-1)*81);
                Frame("C-Closed",q+new V(.28f,.20f,-.39f),q+V.up*.066f,33);
            }
        }
        world.beds[2].gameObject.SetActive(false);
        Shader.SetGlobalFloat("_RGDay",1);Shader.SetGlobalFloat("_RGRain",0);
        V Q(float x,float y,float z)=>rig.transform.TransformPoint(new V(x,y,z));
        Frame("D-Sylph",Q(.28f,.94f,2.54f),Q(0,.83f,0),41,true);
        Frame("D-Expression",Q(-.16f,1.4f,.86f),Q(0,1.34f,.02f),37);
        Frame("D-Wings",Q(-.43f,1.33f,-1.73f),Q(0,1.01f,-.08f),42);
        Shader.SetGlobalFloat("_RGDay",.12f);
        Frame("D-Dusk",Q(1.34f,1.44f,1.84f),Q(0,.85f,0),45);
        Debug.Log("ART_PASS "+folder);
    }
}
}
