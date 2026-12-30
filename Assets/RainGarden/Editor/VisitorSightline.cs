using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain.Editor {
// All angles here are rays from the eye to the performer in a static,
// level frame. They do not estimate the split between head and eye motion.
[InitializeOnLoad]
public static class VisitorSightline {
    const string Key="Rain.Garden.ViewTest";
    static int wait;
    static VisitorSightline(){
        if(SessionState.GetBool(Key,false))EditorApplication.update+=Tick;
    }
    public static void Run(){
        if(!Application.isBatchMode)throw new InvalidOperationException();
        EditorSceneManager.OpenScene(Exhibition.Scene);
        SessionState.SetBool(Key,true);
        EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        EditorApplication.EnterPlaymode();
    }
    static float Angle(V v)=>Rad2Deg*Atan2(v.y,Sqrt(v.x*v.x+v.z*v.z));
    static void Test(RainGarden g,float height,float distance,bool desktop,bool interactive){
        var view=g.monitor.transform;
        var room=g.GetComponent<GardenWorld>();
        var bed=room.beds[2];
        if(!desktop){
            room.pavilion.gameObject.SetActive(false);
            for(int i=0;i<3;i++){
                var q=Quaternion.Euler(0,i==0?68:i==1?-68:0,0);
                room.beds[i].SetPositionAndRotation(V.up*.70f+q*V.forward*(i==2?1.95f:1.65f),q);
                room.beds[i].localScale=V.one;
            }
        }
        view.position=desktop?HallPlan.Eye(2):new V(0,height,1.95f-distance);
        view.LookAt(room.Center(2));
        g.MonitorAudio(7);
        var actor=g.DancerRoot;
        Transform[] bones=actor.GetComponentsInChildren<Transform>(true);
        var a=bones.Single(b=>b.name=="eye.L");var b=bones.Single(b=>b.name=="eye.R");
        const float step=1f/72;
        int above25=0,above30=0,above35=0;
        float peak=-90,when=0,peakChest=-90,other=-90,top=0,baseMax=0,depth=0;
        for(int j=0;j<4142&&g.Current==Moment.Concert;j++){
            g.Rehearse(interactive?Reel.Conduct(g,step):default,step);
            if(!g.OnStage)continue;
            float t=g.AriaPosition;
            V p=(a.position+b.position)*.5f;
            float angle=Angle(p-view.position);
            if(angle>peak){peak=angle;when=t;depth=V.ProjectOnPlane(p-view.position,V.up).magnitude;}
            top=Max(top,p.y-bed.position.y+.7f);
            baseMax=Max(baseMax,actor.position.y-bed.position.y+.7f);
            peakChest=Max(peakChest,Angle(g.DancerChest.position-view.position));
            if(t<32||t>46)other=Max(other,angle);
            if(angle>25)above25++;
            if(angle>30)above30++;
            if(angle>35)above35++;
        }
        if(g.Current!=Moment.Farewell||!float.IsFinite(peak)||top<1.6f||
           interactive&&g.InvitationMask!=7)throw new InvalidOperationException("Incomplete sightline sample");
        Debug.Log($"VIEW_ANGLE desktop={desktop} active={interactive} eye={height:F2} station={distance:F2} root={baseMax:F3} faceHeight={top:F3} faceDepthAtMax={depth:F3} maxFace={peak:F2} maxChest={peakChest:F2} maxOutsideAscent={other:F2} at={when:F2} above25={above25*step:F2} above30={above30*step:F2} above35={above35*step:F2}");
    }
    static void Tick(){
        if(!SessionState.GetBool(Key,false)||!Application.isPlaying||EditorApplication.isCompiling||++wait<12)return;
        SessionState.SetBool(Key,false);
        try{
            AudioListener.volume=0;
            var g=UnityEngine.Object.FindAnyObjectByType<RainGarden>();
            Test(g,1.51f,0,true,true);
            Test(g,1.60f,1.95f,false,true);
            Test(g,1.60f,1.95f,false,false);
            Test(g,1.25f,1.95f,false,true);
            Test(g,1.80f,1.95f,false,true);
            Test(g,1.60f,1.30f,false,true);
            Test(g,1.25f,1.30f,false,true);
            Debug.Log("SIGHTLINE_PASS 7");
            EditorApplication.Exit(0);
        }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
    }
}
}
