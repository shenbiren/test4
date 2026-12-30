using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Editor.Art;

namespace Ningbo.Rain.Editor {
// UV islands for a single draw per moving plant part. RGB is pigment in
// perceptual space, A controls surface sheen. The shader never computes noise.
internal enum Tissue { Stem, Veil, Butterwort, Moss, Pitcher, Lip, Throat, Lid,
                       Trumpet, Bonnet, Violet, Sundew, Trap, Shell, Fringe, Gem }

internal static class BotanicalAtlas {
    const int Side=512, Pad=16, Width=4*Side;
    const string Folder="Assets/RainGarden/Art/";
    const string MapPath=Folder+"LeafPigments.png", MatPath=Folder+"Botanical.mat";
    public static Material Material {get;private set;}
    public static Vector2 UV(Tissue part,float u,float v) {
        int k=(int)part;
        return new Vector2(((k&3)*Side+Pad+u*(Side-2*Pad))/Width,((k>>2)*Side+Pad+v*(Side-2*Pad))/Width);
    }
    public static void Prepare(bool bake=false) {
        if(bake||!File.Exists(MapPath))Bake();
        var map=AssetDatabase.LoadAssetAtPath<Texture2D>(MapPath);
        var shader=Shader.Find("RainGarden/Botanical");
        if(!map||!shader||ShaderUtil.ShaderHasError(shader))throw new InvalidOperationException("Missing or invalid botanical material inputs.");
        Material=AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        if(!Material){
            Material=new Material(shader){name="Botanical"};
            AssetDatabase.CreateAsset(Material,MatPath);
        }
        Material.shader=shader;
        Material.SetTexture("_Pigments",map);
        EditorUtility.SetDirty(Material);
    }
    internal static void WriteData(string path,Texture2D texture,TextureImporterFormat format,int size) {
        File.WriteAllBytes(path,texture.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
        var settings=(TextureImporter)AssetImporter.GetAtPath(path);
        settings.sRGBTexture=false;settings.mipmapEnabled=true;settings.alphaIsTransparency=false;
        settings.alphaSource=TextureImporterAlphaSource.FromInput;
        settings.wrapMode=TextureWrapMode.Clamp;settings.filterMode=FilterMode.Trilinear;
        settings.anisoLevel=2;settings.isReadable=false;settings.maxTextureSize=size;
        settings.textureCompression=TextureImporterCompression.Uncompressed;
        Override(settings,format,size);
    }
    internal static void Override(TextureImporter settings,TextureImporterFormat format,int size) {
        var mobile=settings.GetPlatformTextureSettings("Android");
        mobile.maxTextureSize=size;mobile.overridden=true;mobile.format=format;
        mobile.compressionQuality=80;mobile.crunchedCompression=false;
        settings.SetPlatformTextureSettings(mobile);
        settings.SaveAndReimport();
    }
    static void Bake(){
        var result=new Color32[Width*Width];
        for(int i=0;i<16;i++){
            Tissue part=(Tissue)i;
            bool wrap=part is Tissue.Lip or Tissue.Pitcher or Tissue.Throat or Tissue.Trumpet or Tissue.Moss or Tissue.Stem;
            for(int y=0;y<Side;y++)for(int x=0;x<Side;x++){
                float u=(x+.5f-Pad)/(Side-2*Pad),t=(y+.5f-Pad)/(Side-2*Pad);
                u=wrap?Repeat(u,1):Clamp01(u);
                t=part==Tissue.Lip?Repeat(t,1):Clamp01(t);
                result[((i>>2)*Side+y)*Width+(i&3)*Side+x]=Pigment(part,u,t);
            }
        }
        var data=new Texture2D(Width,Width,TextureFormat.RGBA32,false,true);
        data.SetPixels32(result);data.Apply(false);
        WriteData(MapPath,data,TextureImporterFormat.ASTC_5x5,Width);
    }
    static float S(float a,float b,float x){float v=Clamp01((x-a)/(b-a));return v*v*(3-2*v);}
    static float Band(float x,float r)=>1-S(r*.14f,r,Abs(x));
    static float Dist(float v)=>Abs(v-Floor(v+.5f));
    static float N(float x,float y)=>PerlinNoise(x+72.33f,y+13.86f);
    static float Hash(int x,int y){
        uint k=unchecked((uint)(x*51787+y*39019));
        k=unchecked((k^(k>>16))*0x45d9f3b);k=unchecked((k^(k>>16))*0x45d9f3b);
        return ((k^(k>>16))&65535)/65535f;
    }
    // Distances to two neighbouring cell centres yield a branching network
    // with rounded windows. A separate seeded field makes the nectar glands.
    static float Net(float x,float y,int count,out float spot){
        int i=FloorToInt(x),j=FloorToInt(y);float a=10,b=10;spot=2;
        for(int t=j-1;t<=j+1;t++)for(int s=i-1;s<=i+1;s++){
            int p=(s+count*4)%count;
            float dx=s+.14f+Hash(p,t)*.72f-x,dy=t+.14f+Hash(p+87,t+160)*.72f-y;
            float d=dx*dx+dy*dy;
            if(d<a){b=a;a=d;}else if(d<b)b=d;
            spot=Min(spot,d/(.045f+.94f*Hash(p+81,t-7)));
        }
        return Sqrt(b)-Sqrt(a);
    }
    static Color Pigment(Tissue part,float u,float t) {
        float x=u*2-1,a=Abs(x),edge=S(.86f,1,a);
        float cloud=N(4*u,4*t),bloom=N(14*u,9*t),fine=N(52*u,66*t);
        float grain=N(188*u,214*t)-.5f;
        float wash=.957f+.081f*cloud+.088f*(bloom-.5f)+.065f*(fine-.5f)+.047f*grain;
        float sheen=.27f;
        Color c=Color.white;
        switch(part){
            case Tissue.Stem:{
                float fibre=Sin(PI*(16*u+.04f*Sin(14*t)))+.36f*Sin(PI*46*u);
                c*=.971f+.019f*fibre;sheen=.25f;break;
            }
            case Tissue.Veil:case Tissue.Butterwort:case Tissue.Lid:case Tissue.Sundew:{
                bool butter=part==Tissue.Butterwort,red=part==Tissue.Sundew;
                float sweep=t-(.098f+.086f*t)*a-.064f*a*a+.012f*Sin(t*13+x)+.016f*(bloom-.5f);
                float k=sweep*(red?12:8.5f)+.17f*x;
                float rib=Band(Dist(k),.066f)*S(.98f,.37f,a);
                float fineRib=Band(Dist(k*3+.08f*Sin(21*x)),.11f)*S(.87f,.09f,a);
                float mid=Band(x,Lerp(.075f,.012f,t)),crease=Band(x,.137f);
                float branch=Net(10*u+.44f*bloom,sweep*20,10,out float gland);
                float cell=Band(branch,.055f);
                if(butter){
                    c=Mix(0x217262,0xa1cb58,S(0,.70f,t));
                    c=Color.Lerp(c,C(0xe3e685),S(.52f,1,t)*.72f);
                    float blush=S(.69f,1,t+.12f*a+.085f*(cloud-.5f));
                    c=Color.Lerp(c,C(0xec9366),blush*(.27f+.44f*edge));
                    float seed=Band(gland,.014f);
                    c+=C(0xfff8b9)*(.20f*seed+.11f*Band(gland,.048f));
                    sheen=.36f+.52f*seed;
                }else if(red){
                    c=Mix(0x497846,0xef5035,S(.01f,.63f,t));
                    c=Color.Lerp(c,C(0xffba55),.38f*S(.30f,.81f,t)*(1-a)*cloud);
                    c=Color.Lerp(c,C(0x861330),S(.44f,.91f,a)*.93f);
                    c+=C(0xffb845)*(.28f*Band(gland,.048f));
                    sheen=.56f;
                }else if(part==Tissue.Lid){
                    c=Mix(0x7f2434,0xcb6044,S(.02f,.82f,t));
                    c=Color.Lerp(c,C(0xffc75d),Clamp01(edge*.89f+.7f*mid+.37f*rib+.36f*cell));
                    c=Color.Lerp(c,C(0xffde98),.63f*Band(gland,.09f)*S(.22f,.75f,t));sheen=.4f;
                }else{
                    c=Mix(0x86c8bf,0xf5ffcf,.54f*t+.24f*a+.29f*cloud);
                    c=Color.Lerp(c,C(0xfff2a3),.23f*edge+.12f*rib);
                    c*=.84f+.12f*t+.038f*Cos(12*x+4*t);sheen=.38f;
                }
                c*=1-.083f*crease-.036f*Band(Dist(k-.064f),.10f);
                float stripe=mid*.49f+rib*.23f+fineRib*.083f+cell*.064f+.118f*edge;
                c=Color.Lerp(c,C(0xfffbb1),Clamp01(stripe*(butter?.62f:1)));
                c+=C(0xffffcd)*(.12f*mid+.054f*rib+.09f*S(.95f,1,a));
                sheen+=.17f*mid+.17f*rib;break;
            }
            case Tissue.Moss:{
                float tuft=Net(30*u+cloud*2,8*t+bloom,30,out float spot);
                float moss=S(.34f,.78f,.33f*cloud+.37f*bloom+.30f*fine+grain*.24f);
                float root=S(.03f,.74f,t);
                c=Mix(0x13362e,0x397841,root);
                c=Color.Lerp(c,C(0x9eb748),moss*(.21f+.57f*root));
                c*=.80f+.20f*S(.01f,.32f,tuft)+.13f*grain;
                sheen=.065f;break;
            }
            case Tissue.Pitcher:{
                float w=Repeat(u+.007f*(fine-.5f)+.022f*(bloom-.5f),1);
                float v=t+.046f*(bloom-.5f)+.014f*(fine-.5f);
                float net=Net(w*21,v*8.7f,21,out float spot);
                float small=Net(w*49,v*21,49,out float speck);
                float rose=S(.18f,.93f,t+.052f*Sin(10*PI*u)+.13f*(cloud-.5f));
                c=Mix(0x52772c,0xd3d954,S(.06f,.54f,t));
                c=Color.Lerp(c,C(0xffb65b),rose);
                float mark=(.018f+.118f*rose)*(.72f+.62f*bloom);
                float freckle=S(mark+.026f,mark-.013f,spot+.028f*grain);
                float stain=Clamp01(.72f*S(.45f,.04f,spot)*rose+S(.57f,.97f,t)*.62f);
                c=Color.Lerp(c,C(0xc13836),stain);
                c=Color.Lerp(c,Mix(0x8e1933,0xc14432,bloom),S(.03f,.23f,t)*Clamp01(freckle+.72f*Band(speck,.054f)));
                float tracer=Band(Dist(13*u+.09f*Sin(16*v)+.12f*bloom),.063f);
                c+=C(0xffde98)*(.061f*Band(net,.12f)+.036f*Band(small,.14f)+.082f*tracer);
                c=Color.Lerp(c,C(0x8c1536),.15f*rose*Band(spot-mark,.057f));
                c*=1-.34f*S(.90f,1,t);sheen=.48f+.19f*freckle;break;
            }
            case Tissue.Lip:{
                float ridge=u*73+.22f*Sin(2*PI*(t+2*u))+.13f*Sin(26*PI*u);
                float stripe=Band(Dist(ridge),.33f),glint=Band(Dist(ridge-.052f),.105f);
                float honey=S(.47f,.93f,.52f+.35f*Sin(PI*32*u)+.17f*Cos(74*PI*u)+.12f*Sin(8*PI*u));
                c=Mix(0x67143c,0xe63839,.21f+.53f*stripe+.21f*cloud);
                c=Color.Lerp(c,C(0xffbe62),.78f*honey+.15f*glint);
                c+=C(0xffb675)*(.30f*glint+.083f*stripe);
                c*=.77f+.23f*S(-.67f,.54f,Sin(2*PI*t));
                sheen=.67f+.31f*glint;break;
            }
            case Tissue.Throat:{
                float net=Net(27*u+.22f*bloom,9*t+.17f*fine,27,out float gland);
                c=Mix(0x281123,0x9b3545,S(.25f,1,t));c+=C(0xffb961)*(.22f*Band(gland,.068f)+.072f*Band(net,.086f))*t;
                sheen=.17f+.39f*t;break;
            }
            case Tissue.Trumpet:case Tissue.Bonnet:{
                bool hood=part==Tissue.Bonnet;
                float y=hood?t:t*1.07f;
                float v=y+.044f*(bloom-.5f)+.012f*(fine-.5f);
                float w=u+.016f*(bloom-.5f)+.009f*Sin(21*y+4*PI*u);
                float network=Net(w*13,v*(hood?6:13),13,out float gland);
                float small=Net(w*31,v*(hood?15:32),31,out _);
                float rib=Band(Dist(9*w+.068f*Sin(23*v)),.065f);
                float main=Band(network,.12f),vein=Band(network,.052f);
                float k=hood?1:S(.21f,.91f,y);
                c=Mix(0xd8ebab,0xfff8c1,.11f+.72f*k+.13f*cloud);
                // Unpigmented areoles bordered by crimson capillaries.
                // Bake the light windows into the same opaque atlas.
                float window=S(.09f,.43f,network)*S(.31f,.69f,bloom)*k;
                c=Color.Lerp(c,C(0xfffbee),.64f*window);
                c=Color.Lerp(c,C(0xef665b),.33f*k*S(.72f,1,y+.12f*cloud));
                if(hood)c=Color.Lerp(c,C(0xff9488),.51f*S(.40f,1,t));
                c=Color.Lerp(c,C(0xe76157),Clamp01((main*.84f+.34f*Band(small,.066f))*k+rib*.49f));
                c=Color.Lerp(c,C(0x91142e),(.75f*vein+.22f*main)*k);
                c+=C(0xffffcc)*(.11f*Band(gland,.17f)*k+.17f*window);
                if(hood)c=Color.Lerp(c,C(0xffdf91),Clamp01(.8f*edge+.6f*S(.91f,1,t)));
                sheen=.27f+.1f*main+.11f*k;break;
            }
            case Tissue.Violet:{
                float streak=x+.052f*Sin(8*t+3*x)+.049f*(bloom-.5f);
                float feather=Band(Dist(streak*4.1f+.31f*Sin(6*t+x)),.15f);
                float line=Band(Dist(streak*12.8f+t*.41f),.29f);
                float eye=t+.18f*a+.095f*(bloom-.5f);
                c=Mix(0xffc45d,0xfff6d4,S(.03f,.235f,eye));
                c=Color.Lerp(c,C(0x592387),S(.20f,.46f,eye));
                c=Color.Lerp(c,C(0xbb77f1),S(.37f,.74f,eye));
                c=Color.Lerp(c,C(0xffd1ec),.61f*S(.62f,1,t)+.23f*edge);
                c=Color.Lerp(c,C(0x5a237e),(.63f*feather+.22f*line)*S(.12f,.37f,t)*S(.84f,.45f,t));
                float throat=Band(streak,.125f)*S(.04f,.22f,t)*S(.50f,.29f,t);
                float fleck=Band(Dist(10*x+1.5f*bloom),.18f)*Band(t-.30f+.06f*cloud,.055f);
                c=Color.Lerp(c,C(0xffeea9),.67f*throat+.24f*fleck);
                c+=C(0xffc8ee)*(.077f*line+.11f*edge+.14f*S(.925f,1,t));sheen=.17f;break;
            }
            case Tissue.Trap:case Tissue.Shell:{
                float y=t+.015f*(fine-.5f)+.014f*(cloud-.5f);
                float sweep=u-.044f*Sin(PI*t)*x+.007f*(bloom-.5f);
                float m=Band(Dist(10.5f*sweep+.093f*Sin(9*y+2*x)),.066f);
                float net=Net(23*sweep,9*t+.11f*bloom,23,out float gland);
                float cell=Band(net,.057f),g=Band(gland,.047f);
                if(part==Tissue.Trap){
                    c=Mix(0x681439,0xe52a42,S(.02f,.48f,y));
                    c=Color.Lerp(c,C(0xf45949),S(.35f,.91f,y)*(.6f+.4f*bloom));
                    c=Color.Lerp(c,C(0xe8b854),S(.794f,.958f,y+.062f*a*a));
                    c=Color.Lerp(c,C(0xb6d356),S(.871f,.978f,y+.04f*a));
                    c=Color.Lerp(c,C(0x8e1d34),.53f*g*S(.95f,.77f,y));
                    c=Color.Lerp(c,C(0xffda67),.24f*Band(y-.81f-.035f*cloud,.018f));
                    c*=.90f+.13f*cloud+.12f*m;
                    c+=C(0xffcc80)*(.062f*cell+.16f*m*(1-t)+.102f*Band(gland-.048f,.038f)+.16f*Band(t,.044f));
                    sheen=.41f+.37f*g; 
                }else{
                    c=Mix(0x206346,0xbbd654,S(0,1,t));
                    c=Color.Lerp(c,C(0xf2df74),.37f*m+.15f*cell+.34f*edge);
                    c=Color.Lerp(c,C(0xb54031),.42f*g*S(.38f,.83f,t));
                    c=Color.Lerp(c,C(0xce5740),.61f*S(.69f,1,y)*bloom);
                    sheen=.32f;
                }
                break;
            }
            case Tissue.Fringe:{
                c=Mix(0x99bd32,0xeae682,.22f+.64f*t);
                c=Color.Lerp(c,C(0x962537),.91f*S(.54f,.98f,t));
                sheen=.40f;break;
            }
            case Tissue.Gem:{
                c=Mix(0xffe8a8,0xfffcf5,t);sheen=1;wash=1;break;
            }
        }
        c*=wash;c.a=Clamp01(sheen+.06f*(fine-.5f));return c;
    }
}
}
