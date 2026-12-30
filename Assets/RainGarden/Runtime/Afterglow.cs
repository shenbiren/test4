using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Ningbo.Rain.Dew;
using static Ningbo.Rain.Petals;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // The public timeline follows the exhibition clock. All dance keys below
    // are seconds from the first measured downbeat of the recording.
    public const float ConcertStart=RainAudio.Entry,ConcertEnd=RainAudio.End,ReturnAt=RainAudio.LastDrop;
    const float ReleaseAt=RainAudio.DropSeconds-2,VanishedAt=RainAudio.Duration-.2f;
    Transform dancer;
    bool rigReady;
    SkinnedMeshRenderer face;
    int blinkShape,smileShape,lipShape,vowelShape,browShape,openShape;
    float nextBlink,expression,heading,headingRate,incline;
    public float RainbowAlpha {get;private set;}
    public bool OnStage=>dancer&&dancer.gameObject.activeSelf;
    public V StagePoint=>dancer?dancer.position+Y(.24f):C(0,.68f);
#if UNITY_EDITOR
    public Transform DancerRoot=>dancer;
    public Transform DancerPalm(int i)=>palm[i].bone;
    public Transform DancerChest=>chest.bone;
    public Transform DancerHead=>head.bone;
#endif
    static bool Finite(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f);
    static bool Finite(V p)=>Finite(p.x)&&Finite(p.y)&&Finite(p.z);
    static float Clean(float value)=>Finite(value)?value:0;
    static Quaternion SafeRotation(Quaternion q,Quaternion fallback){
        float length2=Quaternion.Dot(q,q);
        return Finite(length2)&&length2>1e-10f?q.normalized:fallback;
    }
    static bool UnitDirection(V direction,out V unit){
        float length2=direction.sqrMagnitude;
        if(!Finite(length2)||length2<1e-10f){unit=V.zero;return false;}
        unit=direction/Sqrt(length2);
        return true;
    }
    readonly struct Joint {
        public readonly Transform bone;
        public readonly Quaternion rest;
        public Joint(Transform t){
            bone=t;rest=t?SafeRotation(t.localRotation,Quaternion.identity):Quaternion.identity;
        }
        public void Turn(float x,float y,float z){
            if(bone)bone.localRotation=SafeRotation(rest*Quaternion.Euler(Clean(x),Clean(y),Clean(z)),rest);
        }
    }
    Joint hips,spine,upperSpine,chest,neck,head;
    readonly Joint[] shoulder=new Joint[2],arm=new Joint[2],elbow=new Joint[2],palm=new Joint[2],middle=new Joint[2],
        thigh=new Joint[2],knee=new Joint[2],foot=new Joint[2],toe=new Joint[2];

    // Each non-terminal bone gets its own damped rotation in the dancer's frame.
    enum Fabric { Wing,Sleeve,Braid,Skirt }
    sealed class Segment {
        public Joint joint;
        public Fabric kind;
        public int depth,side;
        public bool lower,hem;
        public V radial,axis,angle,speed;
    }
    readonly List<Segment> cloth=new();
    readonly V[] lastWrist=new V[2],wristSpeed=new V[2];
    void BindChain(Transform t){
        string name=t.name;
        if(name.EndsWith("_end")||t.childCount==0)return;
        string prefix;Fabric kind;
        if(name.StartsWith("chibang.")){prefix="chibang";kind=Fabric.Wing;}
        else if(name.StartsWith("buliao.")){prefix="buliao";kind=Fabric.Sleeve;}
        else if(name.StartsWith("bianzi.")){prefix="bianzi";kind=Fabric.Braid;}
        else if(name.StartsWith("qunzi")){prefix="qunzi";kind=Fabric.Skirt;}
        else return;
        int depth=0;
        var root=t;
        while(root.parent&&root.parent.name.StartsWith(prefix)){root=root.parent;depth++;}
        var offset=dancer.InverseTransformPoint(root.GetChild(0).position)-dancer.InverseTransformPoint(hips.bone.position);
        var radial=V.ProjectOnPlane(offset,V.up).normalized;
        cloth.Add(new Segment{joint=new Joint(t),kind=kind,depth=depth,side=name.Contains(".L")?0:1,
            lower=root.name.EndsWith(".005"),hem=kind==Fabric.Skirt&&root.parent==hips.bone,
            radial=radial,axis=t.GetChild(0).localPosition.normalized});
    }
    void PrepareDance(){
        if(!performerPrefab)return;
        dancer=Instantiate(performerPrefab,w.transform,false).transform;
        dancer.name="希尔芙 · 雨后独舞";
        var actor=dancer.GetComponentInChildren<Animator>(true);
        if(!actor||!actor.isHuman){dancer.gameObject.SetActive(false);return;}
        actor.enabled=false;
        var bones=dancer.GetComponentsInChildren<Transform>(true);
        Transform Find(string key)=>System.Array.Find(bones,t=>t.name==key);
        Joint Bone(HumanBodyBones id,string key){
            var mapped=actor.GetBoneTransform(id);
            return new Joint(mapped?mapped:Find(key));
        }
        hips=Bone(HumanBodyBones.Hips,"hips");
        spine=new Joint(Find("spine"));upperSpine=new Joint(Find("spine.001"));
        chest=new Joint(Find("chest"));neck=new Joint(Find("neck"));head=Bone(HumanBodyBones.Head,"hair");
        var skins=dancer.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach(var skin in skins)skin.updateWhenOffscreen=true;
        face=System.Array.Find(skins,r=>r.name=="Face");
        if(face&&face.sharedMesh){
            blinkShape=face.sharedMesh.GetBlendShapeIndex("双闭眼");
            smileShape=face.sharedMesh.GetBlendShapeIndex("双笑闭眼");
            lipShape=face.sharedMesh.GetBlendShapeIndex("喵嘴");
            vowelShape=face.sharedMesh.GetBlendShapeIndex("啊");
            browShape=face.sharedMesh.GetBlendShapeIndex("挑眉");
            openShape=face.sharedMesh.GetBlendShapeIndex("瞪大眼");
        }else face=null;
        for(int i=0;i<2;i++){
            bool l=i==0;string s=l?".L":".R";
            shoulder[i]=new Joint(Find("shoulder"+s));
            arm[i]=Bone(l?HumanBodyBones.LeftUpperArm:HumanBodyBones.RightUpperArm,"upper_arm"+s);
            elbow[i]=Bone(l?HumanBodyBones.LeftLowerArm:HumanBodyBones.RightLowerArm,"lower_arm"+s);
            palm[i]=Bone(l?HumanBodyBones.LeftHand:HumanBodyBones.RightHand,"hand"+s);
            middle[i]=Bone(l?HumanBodyBones.LeftMiddleProximal:HumanBodyBones.RightMiddleProximal,"middle_proximal"+s);
            thigh[i]=Bone(l?HumanBodyBones.LeftUpperLeg:HumanBodyBones.RightUpperLeg,"upper_leg"+s);
            knee[i]=Bone(l?HumanBodyBones.LeftLowerLeg:HumanBodyBones.RightLowerLeg,"lower_leg"+s);
            foot[i]=Bone(l?HumanBodyBones.LeftFoot:HumanBodyBones.RightFoot,l?"foot.l":"foot.r");
            toe[i]=Bone(l?HumanBodyBones.LeftToes:HumanBodyBones.RightToes,"toes"+s);
        }
        rigReady=hips.bone&&spine.bone&&upperSpine.bone&&chest.bone&&neck.bone&&head.bone;
        for(int i=0;i<2;i++)rigReady=rigReady&&shoulder[i].bone&&arm[i].bone&&elbow[i].bone&&palm[i].bone&&
            thigh[i].bone&&knee[i].bone&&foot[i].bone&&toe[i].bone;
        if(rigReady){foreach(var bone in bones)BindChain(bone);BindExpression(bones);}
        else Debug.LogError("Incomplete Sylph skeleton",dancer);
        dancer.gameObject.SetActive(false);
    }
    void PointBone(Joint joint,Joint end,V along,float twist=0,bool useBind=false){
        var bone=joint.bone;
        if(!bone||!end.bone)return;
        // Arm rotations in the display prefab include a bent elbow and
        // twisted wrist. Use the actual T-pose basis for these articulations.
        Quaternion basis=useBind?Quaternion.identity:joint.rest;
        if(!UnitDirection(basis*end.bone.localPosition,out V from)||
           !UnitDirection(bone.parent.InverseTransformDirection(dancer.TransformDirection(along)),out V to))return;
        float dot=Clamp(V.Dot(from,to),-1,1);
        var arc=dot<-.99999f?Quaternion.AngleAxis(180,V.Cross(from,Abs(from.y)<.9f?V.up:V.right).normalized):
            Quaternion.FromToRotation(from,to);
        bone.localRotation=SafeRotation(Quaternion.AngleAxis(Clean(twist),to)*arc*basis,basis);
    }

    // Arm vectors are shoulder-to-elbow and elbow-to-wrist. Leg vectors are
    // thigh and shin. Separate the free leg so a retiré can fold at the knee.
    readonly struct BalletPose {
        public readonly V left,foreL,right,foreR,support,shin,free,calf;
        public readonly float pitch,gaze,twist,wrist;
        public BalletPose(V a,V b,V c,V d,V e,V f,V g,V h,float pitch,float gaze,float twist,float wrist){
            left=a;foreL=b;right=c;foreR=d;support=e;shin=f;free=g;calf=h;
            this.pitch=pitch;this.gaze=gaze;this.twist=twist;this.wrist=wrist;
        }
        public BalletPose Legs(V a,V b,V c,V d)=>
            new(left,foreL,right,foreR,a,b,c,d,pitch,gaze,twist,wrist);
        public BalletPose Blend(BalletPose b,float u){
            V Mix(V a,V z)=>V.Lerp(a,z,u);
            V leg=Mix(free,b.free),lower=Mix(calf,b.calf);
            if(calf.y>.90f||b.calf.y>.90f){
                // Lead a high rear extension with the knee. On the release,
                // swing the free foot behind the dancer before it comes front.
                float arc=4*u*(1-u);
                lower-=V.forward*(arc*.92f);
                if(calf.y>.90f)leg-=V.up*(arc*.79f);
            }
            return new BalletPose(Mix(left,b.left),Mix(foreL,b.foreL),Mix(right,b.right),Mix(foreR,b.foreR),
                Mix(support,b.support),Mix(shin,b.shin),leg,lower,
                Lerp(pitch,b.pitch,u),Lerp(gaze,b.gaze,u),Lerp(twist,b.twist,u),Lerp(wrist,b.wrist,u));
        }
    }
    static readonly V LongLeg=new(.065f,-1,.035f),Pointed=new(.06f,-1,-.055f);
    static readonly BalletPose EnBas=new(
        new(-.59f,-.75f,.34f),new(.51f,-.45f,.65f),new(.59f,-.75f,.34f),new(-.51f,-.45f,.65f),
        LongLeg,Pointed,new(-.11f,-.96f,.14f),new(-.16f,-1,-.18f),10,18,-6,12);
    static readonly BalletPose EnHaut=new(
        new(-.69f,.72f,.30f),new(.56f,.78f,.14f),new(.69f,.72f,.30f),new(-.56f,.78f,.14f),
        LongLeg,Pointed,new(.09f,-1,.13f),new(.055f,-1,.016f),-9,-10,6,21);
    static readonly BalletPose FirstArabesque=new(
        new(-.47f,.19f,.91f),new(-.19f,.31f,.96f),new(.893f,-.14f,-.482f),new(.741f,.153f,-.654f),
        LongLeg,Pointed,new(-.17f,-.32f,-.96f),new(-.18f,-.26f,-.99f),13,-22,-13,16);
    static readonly BalletPose GrandJete=new(
        new(-.48f,.26f,.89f),new(-.19f,.46f,.91f),new(.78f,.21f,-.59f),new(.60f,.47f,-.66f),
        new(.13f,-.04f,1),new(.13f,-.08f,1),new(-.18f,-.12f,-1),new(-.16f,-.07f,-1),-6,-8,-13,17);
    static readonly BalletPose SpiralGlide=new(
        new(-1,.22f,.23f),new(-.92f,.42f,.29f),new(1,-.27f,-.21f),new(.96f,-.08f,-.36f),
        new(.16f,-1,.22f),new(.12f,-1,-.24f),new(-.14f,.19f,-1),new(-.12f,.27f,-1),32,-32,-7,13);
    static readonly BalletPose InaBauer=new(
        new(-.92f,.23f,.32f),new(-.81f,.61f,.08f),new(.96f,.19f,-.39f),new(.69f,.52f,-.55f),
        new(.29f,-.68f,.74f),new(.06f,-1,-.25f),new(-.29f,-.79f,-.62f),new(-.31f,-.72f,-.69f),-47,-22,12,27);
    static readonly BalletPose FirstPos=new(
        new(-.68f,-.18f,.71f),new(.53f,.17f,.82f),new(.68f,-.18f,.71f),new(-.53f,.17f,.82f),
        LongLeg,Pointed,EnHaut.free,EnHaut.calf,0,2,0,16);
    static readonly BalletPose PasDeChat=new(
        FirstPos.left,FirstPos.foreL,new(.92f,.35f,.12f),new(.72f,.65f,.13f),
        new(-.69f,.17f,.71f),new(.54f,-.76f,-.35f),new(.55f,-.37f,.72f),new(-.43f,-.79f,-.44f),7,-6,18,18);
    static readonly BalletPose AttitudeDerriere=new(
        InaBauer.left,EnHaut.foreL,SpiralGlide.right,SpiralGlide.foreR,
        LongLeg,Pointed,new(-.47f,-.34f,-.82f),new(-.16f,.68f,-.74f),-19,-16,11,26);
    static readonly BalletPose AttitudeDevant=new(
        SpiralGlide.left,SpiralGlide.foreL,EnHaut.right,EnHaut.foreR,
        LongLeg,Pointed,new(.48f,.24f,.88f),new(-.37f,-.79f,.25f),-12,7,-16,19);
    static readonly BalletPose PencheArabesque=new(
        new(-.42f,-.75f,.58f),new(-.2f,-.68f,.71f),new(.78f,.19f,-.62f),new(.56f,.39f,-.74f),
        LongLeg,Pointed,new(-.15f,.72f,-.7f),new(-.14f,.82f,-.6f),58,-39,9,17);
    static readonly BalletPose BiellmannGlide=new(
        new(-.498f,.843f,-.337f),new(.25f,.544f,-.811f),EnHaut.right,new(-.374f,.606f,-.702f),
        LongLeg,Pointed,new(-.34f,.38f,-.87f),new(.18f,.97f,.19f),24,-19,-5,9);
    static readonly BalletPose ChaineTurn=new(
        FirstPos.left,FirstPos.foreL,new(.91f,-.2f,.36f),new(.74f,.12f,.62f),
        new(.045f,-1,.14f),Pointed,new(-.035f,-1,-.09f),new(-.15f,-1,-.16f),0,-4,15,13);
    static readonly BalletPose LaybackSpin=new(
        new(-.94f,.25f,.21f),new(-.77f,.64f,.12f),new(.96f,.17f,-.23f),new(.74f,.54f,-.26f),
        LongLeg,Pointed,AttitudeDerriere.free,AttitudeDerriere.calf,-26,14,-8,22);
    static readonly BalletPose Allonge=new(
        new(-.43f,.51f,.78f),new(-.37f,.56f,.77f),SpiralGlide.right,FirstArabesque.foreR,
        LongLeg,Pointed,new(-.24f,.13f,-.97f),new(-.2f,.18f,-.95f),21,-28,-11,13);
    static readonly BalletPose PassePirouette=new(
        EnHaut.left,EnHaut.foreL,EnHaut.right,EnHaut.foreR,
        LongLeg,Pointed,new(.75f,.09f,.59f),new(-.60f,-.71f,-.434f),-5,-3,0,23);
    static readonly BalletPose Reverence=new(
        new(-.89f,-.45f,.14f),new(-.78f,-.49f,.37f),new(.64f,-.76f,.19f),new(-.85f,.42f,.26f),
        new(.105f,-.88f,.44f),new(.088f,-.94f,-.29f),new(.025f,-.99f,-.065f),new(-.46f,-.72f,-.65f),30,15,-11,10);
    // Keep the original port de bras. Let the free toes trace a low
    // backward tendu into one curtsy, then rise once to offer the drop.
    static readonly BalletPose CloseFeet=EnBas.Legs(
        new(.03f,-1,.065f),new(.05f,-1,-.025f),new(-.03f,-1,-.039f),new(-.07f,-1,-.104f));
    static readonly BalletPose RetireFoot=EnBas.Blend(SpiralGlide,.64f).Legs(
        new(.046f,-1,.13f),new(.085f,-1,-.085f),new(.052f,-1,-.16f),new(-.095f,-1,-.32f));
    static readonly BalletPose Recover=Reverence.Blend(FirstPos,.43f).Legs(
        new(.055f,-1,.16f),new(.09f,-1,-.10f),new(.019f,-1,-.075f),new(-.23f,-1,-.31f));
    static readonly BalletPose Present=Reverence.Legs(
        CloseFeet.support,CloseFeet.shin,new(.015f,-1,-.03f),new(-.11f,-1,-.18f));
    static readonly BalletPose Gathering=new(
        new(-.67f,-.59f,.46f),new(-.11f,-.23f,.96f),new(.863f,-.415f,-.278f),new(.804f,-.304f,-.489f),
        new(.24f,-.87f,.42f),new(.075f,-.91f,-.36f),new(-.24f,-.68f,-.66f),new(-.19f,-.30f,-.94f),13,-9,-7,15);
    static readonly BalletPose Flourish=new(
        new(-.79f,.49f,.38f),new(.14f,.94f,.31f),new(.91f,.19f,.29f),new(.64f,.65f,.36f),
        LongLeg,Pointed,new(-.36f,-.69f,-.63f),new(-.16f,.08f,-.98f),4,-17,6,17);
    static readonly BalletPose HighRelease=new(
        new(-.84f,.42f,-.32f),new(-.62f,.52f,-.55f),new(.72f,.63f,.18f),new(-.28f,.93f,.16f),
        LongLeg,Pointed,new(-.45f,-.65f,-.63f),new(-.07f,.22f,-.98f),-2,-8,7,14);
    static readonly BalletPose SideDeveloppe=new(
        FirstArabesque.left,FirstArabesque.foreL,EnHaut.right,EnHaut.foreR,
        LongLeg,Pointed,new(.88f,-.36f,.21f),new(.50f,-.73f,-.47f),-8,-4,-14,17);
    // Front-facing beats need separation in the visitor's projection. A high
    // arabesque seen end-on can hide the entire free leg behind the skirt.
    static readonly BalletPose Salute=new(
        new(-.43f,-.90f,.245f),new(.325f,.31f,.91f),new(.43f,-.89f,.39f),new(-.565f,.245f,.78f),
        new(.136f,-1,.142f),new(-.005f,-1,-.03f),new(-.23f,-1,-.23f),new(-.42f,-1,-.38f),1,2,-11,18);
    static readonly BalletPose Invitation=new(
        SpiralGlide.left,SpiralGlide.foreL,SpiralGlide.right,SpiralGlide.foreR,
        LongLeg,Pointed,new(.39f,-.86f,-.47f),new(.19f,-.67f,-.78f),17,-18,-8,13);
    static readonly BalletPose Acknowledge=new(
        AttitudeDerriere.left,AttitudeDerriere.foreL,AttitudeDerriere.right,AttitudeDerriere.foreR,
        LongLeg,Pointed,new(.24f,-1,-.13f),new(.31f,-.49f,-.91f),-14,-12,11,26);
    // Holds at the recorded edit and at the bow are intentional. Each
    // extension otherwise resolves on a measured beat of the performance.
    static readonly (float at,BalletPose pose)[] phrases={
        (0,EnBas),(1.65f,Salute),(3.5266f,EnHaut),
        (5.3486f,FirstArabesque),(6.2226f,Gathering),(7.0656f,GrandJete),(8.32f,FirstArabesque),
        (9.7506f,PasDeChat),(10.5956f,SpiralGlide),(11.5176f,PencheArabesque),
        (13,Invitation),(14.1256f,InaBauer),(15.9241f,Acknowledge),
        (17.6596f,InaBauer),(18.5706f,ChaineTurn),(19.4551f,FirstPos),
        (20.3396f,EnBas),(21.13f,Gathering),(22.1856f,Allonge),
        (23.9886f,SpiralGlide),(24.8706f,Flourish),(25.7436f,BiellmannGlide),
        (26.6426f,HighRelease),(27.5166f,AttitudeDevant),(28.3946f,Gathering),
        (29.2646f,GrandJete),(30.1296f,InaBauer),(31.0516f,GrandJete),
        (31.9306f,SideDeveloppe),(32.7966f,AttitudeDevant),(33.6956f,PassePirouette),
        (34.5996f,PassePirouette.Blend(FirstPos,.26f)),(35.4686f,PassePirouette),
        (36.2916f,AttitudeDerriere),(37.2236f,LaybackSpin),(38.1166f,EnHaut),
        (39.5f,Flourish),(40.7476f,HighRelease),(41.6361f,Allonge),
        (42.5246f,SpiralGlide),(43.4206f,LaybackSpin),(44.3176f,EnHaut),
        (45.1866f,Allonge),(46.0806f,FirstArabesque),(47.0466f,AttitudeDerriere),
        (48.8016f,FirstPos),(49.8566f,CloseFeet),(50.54f,RetireFoot),
        (51.45f,Reverence),(52.82f,Recover),
        (ReleaseAt,Present),(RainAudio.DropSeconds,CloseFeet),(VanishedAt,CloseFeet)
    };
    static BalletPose Pose(float t){
        for(int i=1;i<phrases.Length;i++){
            var a=phrases[i-1];var b=phrases[i];
            if(t<=b.at)return Between(i,t);
        }
        return EnBas;
    }
    float danceAccent;
    Color accentTint;
    static readonly int FlourishLight=Shader.PropertyToID("_RGFlourish");
    public void TriggerDanceAccent(Color accentColor){
        accentTint=accentColor;accentAt=time;
        V direction=handDelta.sqrMagnitude>.000003f?handDelta.normalized:V.up;
        replyDirection=dancer?dancer.InverseTransformDirection(PlaneVector(direction)):V.up;
    }
    // Preserve a crossed silhouette when the legs pass at different depths.
    // Close to the same plane, leave a rounded corridor between the thighs.
    // Use the tangent of the clearance circle in pelvis space so the required
    // lateral gap and its first derivative are continuous through the switch.
    void SeparateKnees(ref V a,ref V b){
        V hipsAcross=dancer.InverseTransformVector(thigh[1].bone.position-thigh[0].bone.position);
        float width=hipsAcross.magnitude;
        const float radius=.105f;
        if(width<=radius)return;
        V axis=hipsAcross/width;
        a.Normalize();b.Normalize();
        float l=knee[0].bone.localPosition.magnitude,r=knee[1].bone.localPosition.magnitude;
        V gap=hipsAcross+r*b-l*a;
        float x=V.Dot(axis,gap),d=(gap-axis*x).magnitude;
        float tangent=Sqrt(width*width-radius*radius);
        float bound=d<radius*tangent/width?Sqrt(Max(0,radius*radius-d*d)):width-d*tangent/radius;
        float missing=bound-x;
        const float feather=.022f;
        if(missing<=-feather)return;
        float shift=missing>=feather?missing:(missing+feather)*(missing+feather)/(4*feather);
        float half=Min(.047f,shift*.54f);
        a=(a-axis*(half/l)).normalized;
        b=(b+axis*(half/r)).normalized;
    }
    void Articulate(BalletPose p,float t,float beat,float spin,float bank){
        float breath=Sin(beat),sway=Cos(beat*.5f);
        float leftOffer=InvitationReach(0,t),rightOffer=InvitationReach(1,t);
        float raising=InvitationReach(2,t);
        float gift=Ease(51.72f,53.17f,t)*(1-Ease(54.28f,RainAudio.DropSeconds,t));
        float presentation=Max(leftOffer,Max(rightOffer,raising));
        // Soften the backbend before she looks down from the lift. This
        // leaves part of the available neck range for a child or seated eye.
        if(contactIndex<3)presentation=Max(presentation,.67f*contactWeight);
        // During the high invitation she inclines towards viewers below the
        // dome. Keep the four binocular contacts reserved for the close poses.
        float inclination=Ease(37.2236f,38.8f,t)*(1-Ease(40.4f,41.6361f,t));
        float pitch=Lerp(p.pitch*Lerp(1,.28f,presentation),13,inclination);
        float sweep=replyDirection.x*danceAccent;
        float lift=replyDirection.y*danceAccent;
        hips.Turn(.13f*p.pitch,p.twist*-.42f,-bank*.19f+1.3f*breath);
        spine.Turn(.32f*pitch+1.55f*breath,.48f*p.twist,2.5f*sway);
        upperSpine.Turn(.31f*pitch-2,p.twist*.44f+2*sweep,1.8f*breath);
        chest.Turn(.24f*pitch-2-3*expression-3*lift,.50f*p.twist+4*sweep,2.1f*breath-1.8f*sweep);
        float greeting=Ease(.36f,1.42f,t)*(1-Ease(1.94f,3.13f,t));
        float spot=-28*Sin(spin*Deg2Rad);
        float follow=Clamp(headingRate*.046f,-8,8);
        float look=Lerp(Lerp(p.gaze,0,contactWeight),18,inclination);
        neck.Turn(.36f*look,.34f*spot+.34f*follow,1.6f*sway);
        head.Turn(.64f*look+1.55f*breath-3*lift,.66f*spot+p.twist*.48f+.66f*follow+6*sweep,-3.4f*sway);
        V legA=p.support,legB=p.free;
        SeparateKnees(ref legA,ref legB);
        for(int i=0;i<2;i++){
            float s=i*2-1;
            V upper=i==0?p.left:p.right,lower=i==0?p.foreL:p.foreR;
            float flow=Sin(beat+s*.62f);
            float offer=i==0?Max(leftOffer,gift):rightOffer;
            upper=V.Slerp(upper,new V(s*.52f,-.34f,.83f),offer);
            lower=V.Slerp(lower,new V(s*.12f,.26f,.94f),offer);
            upper=V.Slerp(upper,new V(s*.75f,.36f,.35f),raising);
            lower=V.Slerp(lower,new V(s*.24f,.87f,.43f),raising);
            eyes[i].Turn(.14f*p.gaze-2*lift,Clamp(.17f*spot+.3f*follow+3*sweep,-7,7),0);
            float reaching=Clamp01(.53f+.44f*s*replyDirection.x)*danceAccent;
            shoulder[i].Turn(-4-2*reaching,4*s,s*(8*upper.y+1.7f*flow+3*reaching));
            V answer=(Y(.103f)+replyDirection*.18f)*reaching;
            PointBone(arm[i],elbow[i],upper+Y(.047f*flow)+answer,-s*(9+4*flow),true);
            V forearm=lower+Y(.058f*Sin(beat+s*.62f-.41f))+answer*.86f;
            PointBone(elbow[i],palm[i],forearm,s*(18+7*flow+5*upper.y),true);
            // Continue the forearm into a soft ballet hand without adding the
            // display prefab's pre-bent wrist to the live pose.
            if(middle[i].bone){
                V curl=V.ProjectOnPlane(new V(-.19f*s,-1,.35f),forearm);
                V wrist=forearm.normalized+curl*(.006f*p.wrist+.052f*flow-.056f*reaching);
                PointBone(palm[i],middle[i],wrist,s*(8+6*sway+4*flow),true);
            }else palm[i].Turn(p.wrist+7*flow,6*s*breath,s*(8+6*sway));
            BalletHand(i,beat-.39f,forearm.y,p.wrist+55*greeting);
            V leg=i==0?legA:legB,shin=i==0?p.shin:p.calf;
            PointBone(thigh[i],knee[i],leg,-s*23);
            PointBone(knee[i],foot[i],shin,-s*8);
            // Follow each knee's flexion plane. The projected thigh vanishes
            // on a straight leg, so fade that correction out before extension.
            V axis=shin.normalized;
            V front=V.ProjectOnPlane(dancer.InverseTransformDirection(knee[i].bone.forward),axis).normalized;
            V bend=V.ProjectOnPlane(leg.normalized,axis);
            float flex=Ease(.17f,.68f,bend.magnitude);
            float turn=15*flex*V.Dot(axis,V.Cross(front,bend.normalized));
            knee[i].bone.rotation=Quaternion.AngleAxis(turn,dancer.TransformDirection(axis))*knee[i].bone.rotation;
            front=Quaternion.AngleAxis(turn,axis)*front;
            float point=-3f+2*flex+1.1f*breath+1.35f*Sin(.4f*beat+s)+greeting*(i==0?12:7);
            V instep=axis+Tan(point*Deg2Rad)*front;
            PointBone(foot[i],toe[i],instep,-s*(4+1.8f*sway));
            toe[i].Turn(10.5f+2.2f*flow,s*1.8f,s*1.5f*breath);
        }
        FocusEyes(greeting);
        if(!face)return;
        float elapsed=t-nextBlink;
        float blink=Max(1-Ease(.32f,1.35f,t),Ease(0,.083f,elapsed)*(1-Ease(.10f,.24f,elapsed)));
        if(elapsed>.24f)nextBlink=t+3.45f+1.16f*Sin(t*2.71f);
        float smile=Max(.12f+.26f*expression,Max(.7f*Ease(.65f,1.65f,t)*(1-Ease(1.65f,3.5f,t)),Ease(49.5f,51.45f,t)));
        // Keep the pupils visible through each greeting. The smile shape in
        // this rig closes the eyelids at full strength.
        blink*=1-contactWeight;
        smile=Lerp(smile,contactIndex==2||contactIndex==3?.32f:.15f,contactWeight);
        if(blinkShape>=0)face.SetBlendShapeWeight(blinkShape,100*blink);
        if(smileShape>=0)face.SetBlendShapeWeight(smileShape,100*smile*(1-blink));
        // A small fraction of this mouth shape lifts both corners without
        // closing the eyes or interrupting the sung vowel.
        float warmth=Max(contactWeight*(contactIndex>=2?1:.55f),.63f*gift);
        // A quick lift on the invitation, a slower release when the viewer
        // answers. Do not fight the closed-eye shapes in a blink or bow.
        float brighten=Max(.58f*contactWeight,Max(presentation,.81f*danceAccent));
        float awake=(1-blink)*(1-smile);
        if(browShape>=0)face.SetBlendShapeWeight(browShape,(3+14*brighten+4*expression)*awake);
        if(openShape>=0)face.SetBlendShapeWeight(openShape,(5+12*brighten)*awake);
        if(lipShape>=0)face.SetBlendShapeWeight(lipShape,5+22*warmth);
        if(vowelShape>=0)face.SetBlendShapeWeight(vowelShape,(1-.85f*warmth)*expression*(17+6*Cos(beat)));
    }
    // Resolve the skirt against the current thighs after the cloth spring.
    // A lift affects the nearest panels, with less rotation down each chain.
    // The constraint is independent of the eye and never changes the pose.
    readonly struct HemClearance {
        readonly V radial;
        readonly float angle;
        public HemClearance(Transform root,Transform hip,Transform thigh,Transform knee,Transform foot){
            V leg=root.InverseTransformDirection(knee.position-thigh.position).normalized;
            V shin=root.InverseTransformDirection(foot.position-knee.position).normalized;
            V reach=root.InverseTransformPoint(V.Lerp(thigh.position,knee.position,.75f))-root.InverseTransformPoint(hip.position);
            radial=V.ProjectOnPlane(reach,V.up).normalized;
            float lift=Acos(Clamp(-leg.y,-1,1))*Rad2Deg;
            float high=Ease(102,132,lift);
            // A bent knee behind the dancer asks the back panels to turn back
            // over the thigh before the foot rises above the waist.
            float fold=Ease(.17f,.78f,shin.y)*Ease(-.29f,.44f,-leg.z);
            // Raise neighbouring petals together by a few degrees before
            // a bent knee reaches the edge, leaving the leg line unchanged.
            float lead=Ease(33,71,lift)*(2.2f+1.1f*fold);
            angle=Clamp(lift-32+high*6+fold*11+lead,0,112)*Ease(20,53,lift);
        }
        public float At(V panel)=>angle*Ease(.23f,.84f,V.Dot(radial,panel));
    }
    static readonly int Legs=Shader.PropertyToID("_RGCloth");
    readonly Vector4[] capsules=new Vector4[16];
    void LegClearance(){
        // Unit axes and radii are computed just once for the two thighs.
        // The shader applies a soft correction to the weighted skirt only.
        float scale=Max(.001f,dancer.lossyScale.x);
        for(int i=0;i<2;i++){
            V origin=thigh[i].bone.position;
            V segment=knee[i].bone.position-origin;
            V axis=segment.normalized,side=V.Cross(axis,dancer.up).normalized;
            V lift=V.Cross(side,axis).normalized;
            float rising=Ease(-.955f,-.551f,V.Dot(axis,dancer.up));
            int start=i*4;
            capsules[start]=new Vector4(origin.x,origin.y,origin.z,1/scale);
            capsules[start+1]=new Vector4(axis.x,axis.y,axis.z,segment.magnitude/scale);
            capsules[start+2]=new Vector4(side.x,side.y,side.z,rising*scale);
            capsules[start+3]=new Vector4(lift.x,lift.y,lift.z,0);
            // Both lower legs can fold towards the hem, including the
            // supporting leg in pas de chat. Store actual length, not the
            // projected height, so the knee cap stays round during a turn.
            V calf=foot[i].bone.position-knee[i].bone.position;
            V direction=calf.normalized;
            capsules[11+i]=new Vector4(direction.x,direction.y,direction.z,calf.magnitude/scale);
        }
        // The free shin folds back in the high extension. Move only the
        // fabric caught between the thigh and the rising ankle.
        var bend=knee[1].bone.position;
        V shin=capsules[12];
        var away=V.ProjectOnPlane(thigh[1].bone.position-bend,shin).normalized;
        var across=V.Cross(shin,away);
        float fold=Ease(.08f,.64f,V.Dot(shin,dancer.up));
        capsules[8]=new Vector4(shin.x,shin.y,shin.z,fold*scale);
        capsules[9]=new Vector4(away.x,away.y,away.z,0);
        capsules[10]=new Vector4(across.x,across.y,across.z,0);
        // PerformanceCostume's welded waistband follows the pelvis as one
        // piece, so its front and back cannot be modelled by two leg tubes.
        Transform pelvis=hips.bone;
        V center=pelvis.position;
        capsules[13]=new Vector4(center.x,center.y,center.z,scale);
        capsules[14]=pelvis.right;
        capsules[15]=pelvis.forward;
        Shader.SetGlobalVectorArray(Legs,capsules);
    }
    void Flutter(float t,float beat,V velocity,float spinRate,bool entering){
        LegClearance();
        for(int i=0;i<2;i++){
            var pos=palm[i].bone.position;
            var speed=(pos-lastWrist[i])/Max(dt,.001f);
            wristSpeed[i]=entering||!Finite(speed)?V.zero:V.Lerp(wristSpeed[i],V.ClampMagnitude(speed,2),1-Exp(-dt*9));
            lastWrist[i]=pos;
        }
        var wind=-dancer.InverseTransformDirection(velocity);
        float flight=Clamp01(V.ProjectOnPlane(wind,V.up).magnitude*1.55f);
        float flare=Clamp01(Abs(spinRate)/235);
        var leftHem=new HemClearance(dancer,hips.bone,thigh[0].bone,knee[0].bone,foot[0].bone);
        var rightHem=new HemClearance(dancer,hips.bone,thigh[1].bone,knee[1].bone,foot[1].bone);
        float backLift=Clamp01(Max(leftHem.At(V.back),rightHem.At(V.back))/78);
        foreach(var seg in cloth){
            float s=seg.side*2-1,falloff=1/(1+.65f*seg.depth);
            float wave=Sin(beat*1.7f-.63f*seg.depth+seg.radial.z*2);
            var bone=seg.joint.bone;
            var parent=SafeRotation(Quaternion.Inverse(dancer.rotation)*bone.parent.rotation,Quaternion.identity);
            V target;
            if(seg.kind==Fabric.Wing){
                float flap=Sin(beat*3-.58f*seg.depth-(seg.lower?.76f:0));
                float welcome=Max(contactWeight,InvitationReach(0,t));
                float opening=Ease(.36f,1.42f,t)*(1-Ease(1.94f,3.13f,t));
                float fold=7+14*flight+12*flare+18*danceAccent+flap*(seg.lower?9:14);
                fold-=welcome*(seg.lower?3:7);
                fold+=47*(1-Ease(.13f,1.8f,t));
                fold*=1-backLift*(seg.lower?.87f:.44f);
                target=new V(3*wave,s*fold*(seg.depth==0?1:.24f),s*(3*wave+3*flare-(seg.lower?0:2.2f)*welcome));
                if(!seg.lower&&seg.depth==0)target.z+=5.2f*opening;
            }else{
                V force;
                if(seg.kind==Fabric.Sleeve){
                    V drag=-dancer.InverseTransformDirection(wristSpeed[seg.side]);
                    force=drag*11+new V(12*s*flare,-6,5*wave);
                }else if(seg.kind==Fabric.Braid)
                    force=wind*12+new V(s*(2+10*flare+3*wave),6*flare-3,-3+4*wave);
                else{
                    // Retain outward flare, but let gravity draw the hem down.
                    force=wind*12+seg.radial*(3+4*wave+9*flare)-Y(3+6*flare);
                    falloff/=1+.24f*seg.depth;
                }
                var axis=parent*(seg.joint.rest*seg.axis);
                target=V.Cross(axis,force)+Y(3*wave);
            }
            target*=falloff;
            if(!Finite(target))target=V.zero;
            // Implicit damped spring. Longer response at the tips, stable at low FPS.
            float omega=(seg.kind==Fabric.Wing?46:26)/(1+.12f*seg.depth);
            float h=Min(dt,.08f),k=h*omega;
            if(entering||!Finite(seg.angle)||!Finite(seg.speed)){seg.angle=target;seg.speed=V.zero;}
            seg.speed=(seg.speed+omega*k*(target-seg.angle))/(1+1.55f*k+k*k);
            seg.angle+=h*seg.speed;
            var motion=Quaternion.Euler(seg.angle);
            if(seg.hem&&seg.depth<3){
                float lift=Max(leftHem.At(seg.radial),rightHem.At(seg.radial));
                float share=seg.depth==0?.69f:seg.depth==1?.41f:-.10f;
                motion=Quaternion.AngleAxis(lift*share,V.Cross(V.down,seg.radial))*motion;
            }
            var q=Quaternion.Inverse(parent)*motion*parent;
            bone.localRotation=SafeRotation(q*seg.joint.rest,seg.joint.rest);
        }
    }

    // Cubic Hermite glides share endpoint velocities through each bank.
    static V Glide(V a,V va,V b,V vb,float start,float end,float t){
        float u=InverseLerp(start,end,t),v=1-u;
        return V.Lerp(a,b,u*u*(3-2*u))+(end-start)*u*v*(v*va-u*vb);
    }
    // X and Z are offsets from the real C terrace in metres, never from
    // the two beds across the aisle. Y is measured from the calibrated floor.
    static readonly (float at,float x,float height,float z)[] route={
        (0,0f,1.08f,0f),(1.65f,-0.06f,1.23f,-0.06f),
        (3.5266f,0.18f,1.42f,0.13f),(5.3486f,1.1f,1.49f,0.43f),
        (7.0656f,0.14f,1.52f,-0.22f),(9.7506f,-1.13f,1.36f,0.42f),
        (11.5176f,-0.48f,1.41f,-0.01f),(13,-0.09f,1.26f,-0.24f),
        (14.1256f,0.31f,1.39f,-0.04f),(15.9241f,0.84f,1.46f,0.47f),
        (17.6596f,0.33f,1.28f,-0.24f),(19.4551f,-0.68f,1.37f,0.04f),
        (21.13f,-1.12f,1.35f,0.35f),(22.1856f,-0.64f,1.48f,0.52f),
        (23.9886f,0.86f,1.6f,0.44f),(24.8706f,1.14f,1.52f,0.16f),
        (25.7436f,0.72f,1.41f,-0.08f),(27,0.09f,1.31f,-0.24f),
        (28.3946f,-0.89f,1.43f,0.17f),(29.2646f,-0.91f,1.53f,0.51f),
        (30.1296f,-0.03f,1.52f,0.2f),(31.0516f,0.92f,1.59f,-0.02f),
        (32,1.06f,1.64f,0.27f),(33.6956f,0.39f,1.85f,0.59f),
        (35.4686f,-0.7f,2.22f,0.42f),(37.2236f,-0.63f,2.51f,0.68f),
        (38.1166f,-0.4f,2.64f,0.79f),(39.5f,0.03f,2.68f,0.84f),
        (40.7476f,0.45f,2.63f,0.73f),(42.5246f,0.53f,2.43f,0.54f),
        (44,0.07f,2.14f,0.28f),(45.1866f,-0.92f,1.82f,0.54f),
        (46.0806f,-1.1f,1.63f,0.25f),(47.0466f,-0.36f,1.45f,-0.16f),
        (47.8426f,0.54f,1.38f,-0.1f),(48.8016f,0.57f,1.3f,0.13f),
        (49.5f,0.15f,1.22f,0.01f),(51.45f,0f,1.14f,-0.21f),
        (53.5f,-0.07f,1.17f,-0.21f),(RainAudio.DropSeconds,0f,1.14f,-0.15f)
    };
    // Sample once on entry. Nodding or looking up must not move the performance.
    float lowerView,nearView;
    void FrameFlight(GardenWorld.Room room){
        float distance=V.ProjectOnPlane(room.posC-eye.position,V.up).magnitude;
        lowerView=1-Ease(1.19f,1.59f,eye.position.y-room.floor);
        nearView=1-Ease(1.02f,1.90f,distance);
    }
    V OrbCenter=>FlightPath(fx.room,0)+Y(.29f);
#if UNITY_EDITOR
    public bool LightOrbVisible=>fx.OrbVisible;
    public V LightOrbOrigin=>OrbCenter;
#endif
    V FlightPath(GardenWorld.Room r,float t){
        int last=route.Length-1;
        float span=Clamp(w.beds[2].lossyScale.x,.76f,1.18f);
        V front=V.ProjectOnPlane(w.beds[2].forward,V.up).normalized;
        V lateral=V.Cross(V.up,front);
        bool underGlass=w.pavilion&&w.pavilion.gameObject.activeInHierarchy;
        V Point(int j){
            var k=route[j];
            float x=k.x,z=k.z;
            if(underGlass){
                // The desktop pavilion has pendant lamps at z=1.963 m and
                // vines starting at 1.63 m. Bank over the open water below
                // the ridge before the wings reach their height. Correct the
                // knots before computing tangents to keep velocity continuous.
                float high=Ease(2.17f,2.65f,k.height);
                x-=.24f*high;
                z=Lerp(z,-.01f+.09f*high,Ease(1.62f,2.21f,k.height));
            }
            // Shape the spline knots before finding their tangents. The
            // rainbow and petals still reach the glass, above her new arc.
            float rise=Ease(1.61f,2.69f,k.height);
            float middle=Ease(1.10f,1.53f,k.height);
            float easeAway=Ease(0,3.53f,k.at)*(1-Ease(49.5f,55.5f,k.at));
            float extraDepth=underGlass?0:(.48f*nearView+.12f*lowerView)*easeAway;
            V p=r.posC+(lateral*x+front*z)*span+front*extraDepth;
            p.y=r.floor+k.height-(.31f+.11f*lowerView+.09f*nearView)*rise-.11f*lowerView*middle;
            return p;
        }
        V Tangent(int j)=>j==0||j==last?V.zero:
            (Point(j+1)-Point(j-1))/(route[j+1].at-route[j-1].at);
        int i=1;
        while(i<last&&t>route[i].at)i++;
        return Glide(Point(i-1),Tangent(i-1),Point(i),Tangent(i),route[i-1].at,route[i].at,t);
    }
    float Turns(float t){
        float response=(InvitationMask&2)==0?0:spinSign*Revolve(answeredAt[1],answeredAt[1]+2.24f,t);
        return 360*(2*Revolve(17.6596f,20.3396f,t)+2*Revolve(33.6956f,38.1166f,t)
            +2*Revolve(43.4206f,47.0466f,t)+response);
    }
    static float Leap(float t){
        float Jump(float at)=>1-Ease(0,.72f,Abs(t-at));
        return Jump(7.0656f)+.77f*Jump(9.7506f)+Jump(29.2646f)+Jump(31.0516f);
    }
    V clearanceDirection;
    V ClearVisitor(V p,GardenWorld.Room room,bool entering){
        // Keep the complete arc in the visitor's C-facing hemisphere even
        // from the side of a narrow aisle. Head turns never steer the artist.
        V focus=V.ProjectOnPlane(room.posC-eye.position,V.up).normalized;
        if(focus.sqrMagnitude<.5f)focus=room.north;
        float depth=V.Dot(p-eye.position,focus);
        if(depth<.78f)p+=focus*(.78f-depth);
        V away=V.ProjectOnPlane(p-eye.position,V.up);
        float d=away.magnitude;
        var dir=d>.001f?away/d:room.north;
        // Carry the previous azimuth through a direct crossing, so the artist
        // arcs around the viewer instead of jumping to the other side.
        if(entering||!Finite(clearanceDirection)||clearanceDirection.sqrMagnitude<.5f)clearanceDirection=dir;
        float angle=V.SignedAngle(clearanceDirection,dir,V.up);
        float step=dt*Rad2Deg*3.35f/Max(.89f,d);
        if(Abs(angle)>step)clearanceDirection=Quaternion.AngleAxis(Sign(angle)*step,V.up)*clearanceDirection;
        else clearanceDirection=dir;
        float radius=d>=.94f?d:.72f+.22f*Pow(Clamp01((d-.50f)/.44f),2);
        return p-away+clearanceDirection.normalized*radius;
    }
    sealed class LightTrail {
        readonly V[] points=new V[72];
        readonly float[] stamps=new float[72];
        int count,index;
        public void Reset(){count=index=0;}
        public void Draw(Dew dew,V p,float now,float strength,float spectrum=0){
            const float lifetime=.46f;
            if(!Finite(p)){Reset();return;}
            if(count>0&&((points[index]-p).sqrMagnitude>.27f*.27f||now-stamps[index]>.14f))Reset();
            index=(index+1)%points.Length;
            points[index]=p;stamps[index]=now;count=Min(points.Length,count+1);
            int newer=index;
            for(int i=1;i<count;i++){
                int older=(newer+points.Length-1)%points.Length;
                float a=(now-stamps[older])/lifetime,b=(now-stamps[newer])/lifetime;
                if(a>=1)break;
                float speed=(points[older]-points[newer]).magnitude/Max(.001f,stamps[newer]-stamps[older]);
                float power=strength*Clamp01(speed*2);
                dew.Ribbon(points[older],points[newer],a,b,power);
                if(spectrum>.01f){
                    float width=.016f*spectrum*Sin(PI*a);
                    for(int lane=-2;lane<=2;lane++){
                        Color tint=Color.HSVToRGB(Repeat(.14f*(lane+2)+.26f*a,1),.69f,1);
                        dew.Line(points[older]+V.up*(lane*width),points[newer]+V.up*(lane*.016f*spectrum*Sin(PI*b)),
                            .0045f,Fade(tint,spectrum*power*(1-a)*.72f));
                    }
                }
                newer=older;
            }
            dew.Dot(p,.032f,Fade(pearl,.68f*strength));
        }
    }
    readonly LightTrail[] ribbons={new(),new(),new(),new()};
    void ResetDance(){
        ResetConducting();giftOrigin=V.zero;
        ClearStage();
    }
    void ClearStage(){
        fx.HideOrb();
        ConductGlow=0;
        lowerView=nearView=0;
        System.Array.Clear(capsules,0,capsules.Length);Shader.SetGlobalVectorArray(Legs,capsules);
        danceAccent=0;accentAt=-1;replyDirection=V.up;accentTint=mint;
        Shader.SetGlobalVector(FlourishLight,Vector4.zero);
        RainbowAlpha=0;fx.Rainbow(0,0,0);Shader.SetGlobalFloat("_RGDissolve",0);
        foreach(var ribbon in ribbons)ribbon.Reset();
    }
    void Dance(float t,float beat){
        if(!dancer||!rigReady||!Finite(t)||!Finite(beat))return;
        var r=fx.room;
        float scale=Ease(0,1.8f,t)*(1-Ease(RainAudio.DropSeconds+.48f,VanishedAt,t));
        Shader.SetGlobalFloat("_RGDissolve",Ease(RainAudio.DropSeconds,VanishedAt,t));
        float climax=Ease(22.1856f,32,t)*(1-Ease(44,49.5f,t));
        if(scale<.002f){if(OnStage)dancer.gameObject.SetActive(false);return;}
        bool entering=!OnStage;
        float faceVisitor=Max(LookAtVisitor(t),Max(InvitationReach(0,t),InvitationReach(1,t)));
        float travel=Ease(2.8f,4.4f,t)*(1-Ease(32,33.6956f,t))*(1-faceVisitor);
        if(entering)FrameFlight(r);
        float responseHeight=.42f-.105f*lowerView-.065f*nearView;
        var pos=FlightPath(r,t)+Y(.021f*Sin(beat)+.134f*Leap(t)+responseHeight*liftReply);
        // Start the miniature figure inside the sphere and merge smoothly
        // into the original path as she reaches her full height.
        pos+=Y(.22f*(1-Ease(.15f,1.55f,t)));
        pos-=Y(.037f*Ease(50.27f,51.43f,t)*(1-Ease(51.60f,52.84f,t)));
        pos=ClearVisitor(pos,r,entering);
        if(!Finite(pos))return;
        V velocity=(FlightPath(r,t+.06f)-FlightPath(r,t-.06f))/.12f;
        V forward=V.ProjectOnPlane(velocity,V.up);
        V audience=V.ProjectOnPlane(eye.position-pos,V.up);
        float facing=Atan2(audience.x,audience.z)*Rad2Deg;
        float course=forward.sqrMagnitude<.0001f?facing:Atan2(forward.x,forward.z)*Rad2Deg;
        float threeQuarter=32*Ease(32,33.6956f,t)*(1-Ease(47.0466f,49.5f,t))*(1-InvitationReach(2,t));
        float desired=facing+travel*Clamp(DeltaAngle(facing,course),-104,104)+threeQuarter;
        float spin=Turns(t),spinRate=(Turns(t+.025f)-Turns(t-.025f))*20;
        float curvature=V.SignedAngle(forward,V.ProjectOnPlane(FlightPath(r,t+.4f)-FlightPath(r,t),V.up),V.up);
        float requestedBank=travel*Clamp(-curvature*2.6f+9*Sin(beat*.33f),-16,16);
        float bank=incline=entering?requestedBank:Lerp(incline,requestedBank,1-Exp(-dt*8));
        if(entering){
            nextBlink=t+3.8f;expression=0;heading=desired;headingRate=0;
            foreach(var ribbon in ribbons)ribbon.Reset();
        }
        heading=SmoothDampAngle(Clean(heading),Clean(desired),ref headingRate,.21f,266f,dt);
        expression=Lerp(Clean(expression),Clamp01(Clean(audioTrack.swelling)),1-Exp(-dt*7));
        Color gleam=Color.Lerp(Color.Lerp(pearl,mint,conductPower),accentTint,danceAccent);
        gleam.a=Clamp01(.24f*expression+.67f*danceAccent+.61f*conductPower+.33f*bloomReply);
        Shader.SetGlobalVector(FlourishLight,gleam);
        dancer.localScale=V.one*Lerp(.08f,.50f+.06f*climax,scale);
        dancer.SetPositionAndRotation(pos,SafeRotation(Quaternion.Euler(0,heading+spin,bank),Quaternion.identity));
        Articulate(Pose(t),t,beat,spin,bank);
        Flutter(t,beat,velocity,spinRate,entering);
        GuardUpperBody();
        if(entering)dancer.gameObject.SetActive(true);
        for(int i=0;i<2;i++){
            ribbons[i].Draw(fx,palm[i].bone.position,time,(1.08f+.48f*danceAccent+.37f*liftReply)*scale,spinReply);
            ribbons[i+2].Draw(fx,toe[i].bone.position,time,(.81f+.34f*danceAccent)*scale);
            if(danceAccent>.01f)fx.Dot(palm[i].bone.position,.109f,Fade(accentTint,danceAccent));
        }
    }
    void SkyVoices(float strength){
        if(strength<.005f)return;
        var r=fx.room;
        void Vein(V p,int part,int index,Color tint){
            float phaseOffset=index*2.4f+part;
            float pulse=Clamp01(ring[part,index]);
            bool joining=phase==Moment.Concert&&part!=3;
            var q=joining?r.posC+r.east*(.65f*Sin(phaseOffset+.32f*time))-Y(.16f):
                r.apex+r.east*(.81f*Sin(phaseOffset+.23f*time))-Y(.18f+.11f*Cos(phaseOffset));
            var bend=p+Y(1.31f)+r.east*(.29f*Sin(phaseOffset+time*.62f));
            float power=strength*(.41f+.59f*pulse);
            fx.Stream(p,bend,q,time*.52f+phaseOffset,tint,.0016f+.001f*pulse,power);
            float u=Repeat(.32f*time+phaseOffset,1);
            var mote=AlongWind(p,bend,q,u);
            fx.Dot(mote,.038f,Fade(tint,power*Sin(PI*u)));
            if(joining&&pulse>.17f&&u>.51f&&V.Distance(mote,eye.position)>.72f)
                lenses.Place(mote,.017f*Sin(PI*u),1.08f);
        }
        for(int j=0;j<2;j++)if((RainMask&(1<<j))!=0)Vein(Cup(j),0,j,gold);
        for(int j=0;j<3;j++)if((StringMask&(1<<j))!=0)Vein(w.Silk(j,.5f),1,j,mint);
        for(int j=0;j<w.mouths.Length;j++)if((WindMask&(1<<j))!=0)Vein(Mouth(j),2,j,pearl);
        for(int j=0;j<6;j++)if((VioletMask&(1<<j))!=0)Vein(w.petals[j].position,4,j,new Color(.87f,.53f,1));
        for(int j=0;j<8;j++)if((AwakeTraps&(1<<j))!=0)Vein(Jaw(j),3,j,j%2==0?gold:mint);
    }
    void GardenEcho(float t,float beat){
        float silk=Max(Ease(3.5266f,5.3486f,t)*(1-Ease(7.0656f,9.7506f,t)),
                       Ease(20.3396f,22.1856f,t)*(1-Ease(24.8706f,26.6426f,t)));
        if(silk>0)for(int j=0;j<63;j++){
            float u=Repeat(j*.618f+time*.56f,1);
            var a=j%5<2?Cup(j%2):w.Silk(j%3,Repeat(j*.337f,1));
            var p=a+Y(.91f*u)+fx.room.east*(.13f*Sin(beat+j+4*u));
            fx.Dot(p,.026f,Fade(j%2==0?gold:mint,silk*Sin(PI*u)));
        }
        float wind=Max(Ease(9.7506f,11.5176f,t)*(1-Ease(13,15.9241f,t)),
                       Ease(27,29.2646f,t)*(1-Ease(32,33.6956f,t)));
        if(wind>.01f)for(int j=0;j<12;j++){
            float u=Repeat(j*.618f+time*.29f,1);
            var p=Mouth(j%6)+Y(.84f*u)+fx.room.east*(.18f*Sin(beat+j+u));
            fx.Dot(p,.071f,Fade(mint,.36f*wind*Sin(PI*u)));
            fx.Dot(p,.025f,Fade(pearl,wind*Sin(PI*u)));
            var flower=w.petals[j%6].position;
            fx.Ripple(flower+Y(.41f*u),.045f+.11f*u,new Color(.91f,.41f,1,wind*.58f*Sin(PI*u)));
        }
        float curtainCall=Ease(47.0466f,50,t)*(1-Ease(RainAudio.DropSeconds,VanishedAt,t));
        float mist=Max(1-Ease(1.8f,4.4f,t),curtainCall);
        var water=C(0,w.pavilion.gameObject.activeInHierarchy?-.044f:.004f,-.54f);
        if(mist>0)for(int j=0;j<4;j++){
            float u=Repeat(j*.25f+.48f*time,1);
            fx.Ripple(water,.023f+.49f*u,Fade(j%2==0?mint:pearl,.62f*mist*Sin(PI*u)));
        }
        if(mist>0)for(int j=0;j<14;j++){
            float u=Repeat(j*.618f+.34f*time,1);
            V p=C(.34f*Cos(j*2.4f+u),.08f+.51f*u,-.12f+.23f*Sin(j*2.4f));
            fx.Dot(p,.29f+.16f*u,Fade(curtainCall>0?gold:mint,.09f*mist*Sin(PI*u)));
        }
        SendRain(t,water);
    }
    V giftOrigin;
    V EchoSource(int i){
        int k=i/5;
        return (i%5) switch{0=>Cup(k%2),1=>w.Silk(k%3,Repeat(k*.618f,1)),
            2=>Mouth(k%6),3=>Jaw(k%8),_=>w.petals[k%6].position};
    }
#if UNITY_EDITOR
    public double ReturnClock{get;private set;}
    public float ReturnError{get;private set;}
#endif
    void SendRain(float t,V water){
        if(t<52||!dancer)return;
        float forming=Ease(52,ReleaseAt,t);
        if(t<=ReleaseAt||giftOrigin==V.zero){
            var wrist=palm[0].bone;
            V knuckle=middle[0].bone?middle[0].bone.position:wrist.position;
            giftOrigin=V.Lerp(wrist.position,knuckle,.84f)+Y(.046f);
        }
        float u=Ease(ReleaseAt,RainAudio.DropSeconds,t);
        V target=WandTip;
        if(controllerAway||!Finite(target))
            target=eye.position+eye.forward*.60f-Y(.18f);
        V arc=V.Lerp(giftOrigin,target,.48f)+Y(.36f);
        V bead=AlongWind(giftOrigin,arc,target,u);
        float wait=1-Ease(RainAudio.DropSeconds+.44f,VanishedAt,t);
        if(wait>.005f){
            if(u>0&&u<1){
                float start=Max(0,u-.42f);
                var tail=AlongWind(giftOrigin,arc,target,start);
                // Recover the exact control point of this section of the arc.
                var mid=2*AlongWind(giftOrigin,arc,target,(u+start)*.5f)-.5f*(tail+bead);
                fx.Stream(tail,mid,bead,time,gold,.0024f,.87f*Sin(PI*u));
            }
            // Limit angular size as the visitor lifts the controller near their face.
            DrawDew(bead,Min(.039f,.08f*V.Distance(eye.position,bead))*forming*wait);
        }
        // Do not let smoothstep rounding deliver a haptic before the audio cue.
        if(audioTrack.ConcertPosition<RainAudio.DropSeconds)return;
        if(!DropReturned){
            DropReturned=true;
#if UNITY_EDITOR
            ReturnClock=audioTrack.ConcertPosition;
            ReturnError=V.Distance(bead,target);
#endif
            Haptic(HapticKind.Drop,.085f);
            fx.Burst(target,.54f,pearl);
        }
        float ending=Ease(RainAudio.DropSeconds,RainAudio.Duration,t);
        fx.Ripple(water,.026f+ending*.72f,Fade(gold,1-ending));
        // Stagger the release along the silhouette. Each bead follows its
        // own arc to one of the real plants while the mesh dissolves.
        for(int i=0;i<120;i++){
            float f=Ease(RainAudio.DropSeconds+.6f*Repeat(i*.618f,1),VanishedAt,t);
            float a=i*2.4f;
            V from=dancer.position+new V(.15f*Cos(a),.72f*Repeat(i*.317f,1),.12f*Sin(a));
            V to=EchoSource(i);
            V bend=V.Lerp(from,to,.52f)+Y(.28f+.35f*Sin(a))+fx.room.east*(.25f*Cos(a));
            V q=AlongWind(from,bend,to,f);
            if((q-eye.position).sqrMagnitude<.30f)continue;
            fx.Dot(q,.016f+.021f*Sin(PI*f),Fade(i%3==0?pearl:gold,.87f*Sin(PI*f)));
        }

    }
    // A quiet wave rises from all three beds even if the visitor watches.
    // A conducting stroke opens a wider fan and lights the folded petals.
    void DomePetals(float t){
        float elapsed=t-InviteSeconds(2);
        if(elapsed<0||elapsed>4.5f)return;
        var room=fx.room;
        for(int k=0;k<80;k++){
            float u=(elapsed-1.44f*Repeat(k*.618f,1))*.33f;
            if(u<=0||u>=1)continue;
            float theta=k*2.4f+u*2.3f;
            V source=EchoSource(k);
            V side=room.east*Cos(theta)+room.north*Sin(theta);
            V crown=room.apex+side*(.92f+.38f*bloomReply);
            V bend=source+side*.28f+Y(1.8f+.46f*bloomReply);
            V p=AlongWind(source,bend,crown,u);
            if(fx.Behind(p)||(p-eye.position).sqrMagnitude<.36f)continue;
            float size=(.032f+.014f*bloomReply)*Sin(PI*u);
            // The petal follows the rising air and rolls about its own vein.
            // Both eyes see the same 3D form even while the guest turns.
            V axis=(V.up+side*.78f+room.east*Sin(theta+u*6)).normalized;
            V across=V.Cross(axis,room.north).normalized;
            V wing=across*Cos(theta+time)+V.Cross(axis,across)*Sin(theta+time);
            petals.Petal(p,axis*(size*1.51f),wing*(size*.52f),V.Cross(axis,wing)*(size*.37f),
                Ink(k%3==0?0xffbf71:k%3==1?0xd596f7:0xff96bc,.72f));
            fx.Dot(p,size*2.2f,Fade(k%2==0?gold:pearl,.36f+.47f*bloomReply));
        }
    }
    void FlowerRain(float t,float beat){
        if(!OnStage)return;
        DomePetals(t);
        float peak=Ease(3.5266f,32,t)*(1-Ease(44,49.5f,t));
        float glow=Ease(0,2.3f,t)*(1-Ease(RainAudio.DropSeconds,VanishedAt,t));
        float dust=Max(1-Ease(1.8f,4.4f,t),Ease(ReleaseAt,RainAudio.DropSeconds,t));
        for(int k=0;k<106;k++){
            float u=Repeat(k*.618f+time*(.14f+.013f*(k%5)),1);
            float a=2.4f*k+u*4.1f+beat*.32f+.31f*conductPower*Sin(time*4+k);
            float radius=.27f+.52f*u+.19f*peak+.12f*conductPower;
            float size=Sin(PI*u)*glow*(k<23?.016f:.022f*peak);
            V p=dancer.position+new V(radius*Cos(a),-.14f+u*(1.09f+.38f*peak),radius*.76f*Sin(a));
            p=V.Lerp(p,fx.room.apex+new V(.6f*Cos(a),0,.45f*Sin(a)),bloomReply*u);
            p+=Y(.21f*conductPower*Sin(PI*u));
            if(size>.0007f&&V.Distance(p,eye.position)>.58f){
                float floatAngle=a+time*.76f;
                var radial=new V(Cos(a),0,Sin(a));
                var tangent=V.Cross(radial,V.up);
                var dir=tangent*Sin(floatAngle)+Y(Cos(floatAngle));
                float roll=Sin(a*.79f+k+u*6)*1.04f;
                var wing=radial*Cos(roll)+V.Cross(dir,radial)*Sin(roll);
                petals.Petal(p,dir*(size*1.95f),wing*(size*.61f),V.Cross(dir,wing)*(size*.45f),
                    Ink(k%3==0?0xffca76:k%3==1?0xff91c4:0xbbede7,.64f));
                if(k%9==1)fx.Glint(p+dir*size,size*2.14f,Fade(pearl,glow*.65f));
                fx.Dot(p,size*2.2f,Fade(k%3==1?rose:pearl,.41f+.41f*conductPower));
            }
            if(dust>.01f){
                var q=dancer.position+new V(.21f*Cos(a)*u,u*.83f,.25f*Sin(a)*u);
                fx.Dot(q,.026f,Fade(t<4.4f?mint:gold,dust*Sin(PI*u)*glow));
            }
        }
    }
    void Concert(){
        float t=(float)audioTrack.ConcertPosition;
        Conduct(t);
        rain=0;
        float sunset=1-Ease(49.5f,RainAudio.Duration,t);
        RainbowAlpha=(.82f+.18f*Ease(0,3.5266f,t))*sunset;
        fx.Rainbow(1,RainbowAlpha,time);
        float day=WarmSun(t);
        Shader.SetGlobalFloat("_RGDay",day);
        fx.Sunlight(day,time);
        float beat=audioTrack.DancePhase;
        danceAccent=Respond(time);
        Dance(t,beat);
        ReleaseLight(t);
        LightResponses(t);
        // Reserve the first pooled lens for the last droplet.
        GardenEcho(t,beat);
        SkyVoices(Ease(1.3f,2.1f,t)*(.14f+.15f*RainbowAlpha)*sunset*(1-Ease(52.5f,RainAudio.DropSeconds,t)));
        FlowerRain(t,beat);
        if(audioTrack.ConcertPosition>=RainAudio.Duration){
            if(dancer)dancer.gameObject.SetActive(false);
            ClearStage();Set(Moment.Farewell);Shader.SetGlobalFloat("_RGDay",0);
        }
    }
    void AnimatePlants(){
        for(int k=0;k<5;k++)for(int j=0;j<8;j++)ring[k,j]*=Exp(-dt*(k==3?5.7f:3.26f));
        AnimateSilk();Flowers();AnimateTraps();
    }
    void OpenEnsemble(){
        UnlockPlants(1);
        audioTrack.rhythmLevel=3;audioTrack.trapMask=255;
        audioTrack.SetLayer(3,3);
    }
}
}
