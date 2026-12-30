using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using P=UnityEngine.Vector2;

namespace Ningbo.Rain.Editor {
// All masks are derived from bind-pose UVs, so the details move with the rig
// and do not swim with the eye or with the skirt and wing springs.
public static class SylphFinish {
    internal const string Base="Assets/AfterRain/Sylph/";
    const string Prefab=Base+"Sylph_Rain.prefab", Lace=Base+"Textures/WingLace.png";
    public static void Review(){Bake();QuestArtReview.Run();}
    public static void Bake(){
        if(!Application.isBatchMode)throw new InvalidOperationException("Run from a batch editor.");
        var shader=Shader.Find("AfterRain/Sylph");
        if(!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Sylph shader not ready.");
        var root=PrefabUtility.LoadPrefabContents(Prefab);
        try{
            var skins=root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var body=skins.Single(r=>r.name=="Body");
            var dress=skins.Single(r=>r.name=="Dress");
            var wing=Array.FindIndex(dress.sharedMaterials,m=>m.name=="Wing");
            if(wing<0)throw new InvalidOperationException("Wing slot missing.");
            WingMap(dress.sharedMesh,wing);
            Material Surface(string name,int type){
                string path=Base+"Materials/"+name+".mat";
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material&&name=="SafetyShorts"){
                    material=new Material(shader){name=name};
                    AssetDatabase.CreateAsset(material,path);
                }
                if(!material||material.shader!=shader)throw new InvalidOperationException("Unexpected material "+name);
                material.SetFloat("_Surface",type);
                EditorUtility.SetDirty(material);
                return material;
            }
            Surface("Skin",1);Surface("Face",2);Surface("Expressions",2);
            Surface("Hair",3);
            var foil=Surface("Wing",4);
            foil.SetTexture("_Lace",AssetDatabase.LoadAssetAtPath<Texture2D>(Lace));
            PetalSilk.Tailor(dress,Surface("Silk",5));
            Surface("Jewels",6);Surface("Shoes",6);Surface("Bloom",8);
            var shorts=Surface("SafetyShorts",7);
            shorts.SetFloat("_Cull",0);shorts.SetFloat("_ZW",1);shorts.SetFloat("_Src",1);shorts.SetFloat("_Dst",0);
            shorts.renderQueue=2000;shorts.SetOverrideTag("RenderType","Opaque");
            PerformanceCostume.Fit(body,shorts);
            PrefabUtility.SaveAsPrefabAsset(root,Prefab,out bool ok);
            if(!ok)throw new InvalidOperationException("Could not save Rain costume.");
        }finally{PrefabUtility.UnloadPrefabContents(root);}
        foreach(string name in new[]{"Face","Hair","Silk","Skin","Expressions"}){
            var importer=(TextureImporter)AssetImporter.GetAtPath(Base+"Textures/"+name+".png");
            var format=name switch{
                "Face"=>TextureImporterFormat.ASTC_4x4,
                "Skin" or "Expressions"=>TextureImporterFormat.ASTC_6x6,
                _=>TextureImporterFormat.ASTC_5x5
            };
            BotanicalAtlas.Override(importer,format,name is "Skin" or "Expressions"?1024:2048);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("SYLPH_BAKE "+Prefab);
    }
    static float Cross(P a,P b)=>a.x*b.y-a.y*b.x;
    static float S(float a,float b,float t)=>SmoothStep(0,1,InverseLerp(a,b,t));
    static float Line(float d,float w)=>1-S(.22f*w,w,Abs(d));
    // Rasterise only the four wing islands. The two sides are mirrored in
    // the source garment atlas. Padding keeps the tips clean in lower mips.
    static void WingMap(Mesh mesh,int index){
        const int width=1024,height=512;
        const float inf=10000;
        P Map(P v)=>new P((v.x-.19f)*2*width,(v.y+.012f)*height/.30f);
        var uv=mesh.uv;var vertices=mesh.vertices;var ids=mesh.GetIndices(index);
        var distance=new float[width*height];var p=new V[distance.Length];
        var inside=new bool[distance.Length];
        for(int k=0;k<ids.Length;k+=3){
            int i=ids[k],j=ids[k+1],l=ids[k+2];
            P a=Map(uv[i]),b=Map(uv[j]),c=Map(uv[l]);
            float area=Cross(b-a,c-a);
            if(Abs(area)<.00001f)continue;
            int x0=Max(0,FloorToInt(Min(a.x,Min(b.x,c.x)))),x1=Min(width-1,CeilToInt(Max(a.x,Max(b.x,c.x))));
            int y0=Max(0,FloorToInt(Min(a.y,Min(b.y,c.y)))),y1=Min(height-1,CeilToInt(Max(a.y,Max(b.y,c.y))));
            for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                P d=new P(x+.5f,y+.5f)-a;
                float f=Cross(d,c-a)/area,g=Cross(b-a,d)/area;
                if(f<-.00001f||g<-.00001f||f+g>1.00001f)continue;
                int q=y*width+x;
                p[q]=vertices[i]*(1-f-g)+f*vertices[j]+g*vertices[l];p[q].x=Abs(p[q].x);
                distance[q]=inf;inside[q]=true;
            }
        }
        for(int pass=0;pass<2;pass++){
            int s=pass==0?1:-1;
            for(int j=1;j<height-1;j++)for(int i=1;i<width-1;i++){
                int q=pass==0?j*width+i:width*height-1-j*width-i;
                if(!inside[q])continue;
                int row=q-width*s;
                distance[q]=Min(distance[q],Min(1+Min(distance[q-s],distance[row]),1.414f+Min(distance[row-1],distance[row+1])));
            }
        }
        var pixels=new Color32[p.Length];
        var rng=new System.Random(197);
        int areaCount=0;
        for(int y=0;y<height;y++)for(int x=0;x<width;x++){
            int q=y*width+x;
            if(!inside[q])continue;
            areaCount++;
            float d=distance[q],u=p[q].x,v=p[q].y-1.1f;
            float span=Clamp01(Sqrt(u*u+v*v)*1.23f);
            float phase=Atan2(v,u+.035f)+.19f*Sin(7*span+v*3);
            float rib=Line(Sin(phase*12.4f+1.1f*Sin(phase*5+span*4)),.105f);
            float barb=Line(Sin(phase*28+span*13+.31f*Sin(phase*5)),.13f);
            float margin=Line(d-1.2f,5.8f)+.58f*Line(d-10,2.35f);
            float vein=Clamp01(.46f*rib+.19f*barb+.41f*Line(d-(18+3*Sin(32*span)),2.55f));
            float flicker=PerlinNoise(6.7f*u+1,5.1f*v+8);
            float frost=S(52,4,d)*(.47f+.41f*flicker);
            float motes=S(.77f,.93f,PerlinNoise(98*u,107*v+125))*frost;
            pixels[q]=new Color(margin,vein,motes,.12f+.70f*span+.22f*(flicker-.5f)+.19f*frost);
        }
        if(areaCount<80000)throw new InvalidOperationException("Unexpected Sylph wing UV layout.");
        for(int k=0;k<1900;k++){
            int i=rng.Next(12,width-12),j=rng.Next(12,height-12);float d=distance[j*width+i];
            if(d<8||d>45)continue;
            float size=1.1f+3.2f*(float)rng.NextDouble();
            for(int y=-10;y<=10;y++)for(int x=-10;x<=10;x++){
                int q=(y+j)*width+x+i;
                if(!inside[q])continue;
                float glint=Line(Sqrt(x*x+y*y),size);
                if(k%9==0)glint=Max(glint,.94f*Line(Sqrt(Abs(x))+Sqrt(Abs(y)),2.46f));
                Color c=pixels[q];c.b=Max(c.b,glint);pixels[q]=c;
            }
        }
        // Dilate colours outside the mesh only, never the silhouette.
        var grown=new bool[inside.Length];
        for(int k=0;k<9;k++){
            Array.Copy(inside,grown,inside.Length);
            for(int y=1;y<height-1;y++)for(int x=1;x<width-1;x++){
                int q=y*width+x;if(inside[q])continue;
                int a=inside[q-1]?q-1:inside[q+1]?q+1:inside[q-width]?q-width:inside[q+width]?q+width:-1;
                if(a<0)continue;
                pixels[q]=pixels[a];grown[q]=true;
            }
            (inside,grown)=(grown,inside);
        }
        var data=new Texture2D(width,height,TextureFormat.RGBA32,false,true);data.SetPixels32(pixels);data.Apply(false);
        BotanicalAtlas.WriteData(Lace,data,TextureImporterFormat.ASTC_4x4,width);
    }
}
}
