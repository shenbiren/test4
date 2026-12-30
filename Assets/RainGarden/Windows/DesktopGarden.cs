#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
// Windows-only visitor. The same state machine, instruments and audio clock
// handle the pointer and the optional hands-free walkthrough.
public sealed partial class RainGarden {
    bool pcStarted,pcTour,pcFollow,pcMoving,pcAssistance,pcChecking;
    float pcTime,pcStartedAt;
    int pcShot,pcSection=-1;
    string pcFolder;
    Moment pcLast=(Moment)(-1);
    V pcPalm,pcGrab;
    bool pcDown;
    DesktopGuide guideCheck;
    void BeginDesktop(int station,bool tour){
        pcTour=tour;pcDown=false;pcFollow=true;pcMoving=false;
        assistance=!tour&&pcAssistance;
        pcSection=-1;pcLast=(Moment)(-1);pcTime=0;pcPalm=pcGrab=V.zero;
        wasDown=latched=blocked=wasP=wasR=false;
        Chapter(station);
        int bed=Min(station,2);
        eye.position=HallPlan.Eye(bed);
        eye.rotation=Quaternion.LookRotation(w.Center(bed)-eye.position,V.up);
        yaw=eye.eulerAngles.y;pitch=DeltaAngle(0,eye.eulerAngles.x);
        pointer=new Ray(eye.position,eye.forward);
        titles.ResetFollow();
        Cursor.visible=!tour;
        Debug.Log($"DESKTOP_START tour={tour} station={station} xr={xr} sampleRate={AudioSettings.outputSampleRate}");
    }
    void PcLook(V goal,float step,float speed){
        var q=Quaternion.LookRotation(goal-eye.position,V.up).eulerAngles;
        var turn=new Vector2(DeltaAngle(yaw,q.y),-DeltaAngle(pitch,q.x));
        Walk(V.zero,Vector2.ClampMagnitude(turn*(1-Exp(-9f*step)),speed*step)/.14f,step);
    }
    void PcMove(float step){
        var offset=HallPlan.Eye(area)-eye.position;
        var local=Quaternion.Euler(0,-yaw,0)*offset;
        Walk(V.ClampMagnitude(local*4,.84f),Vector2.zero,step);
        PcLook(w.Center(area),step,83);
        if(offset.sqrMagnitude<.00015f&&V.Angle(eye.forward,w.Center(area)-eye.position)<.45f)pcMoving=false;
    }
    void PcCamera(float step){
        if(phase==Moment.Across||phase==Moment.Crossing){
            if(age<step*1.5f&&pcFollow)pcMoving=true;
            if(age<.32f&&pcMoving)return;
        }
        if(pcMoving)PcMove(step);
        if(phase==Moment.Concert&&OnStage&&pcFollow){
            float t=(float)audioTrack.ConcertPosition;
            float dome=Ease(32,38,t)*(1-Ease(42,46,t));
            PcLook(StagePoint+Y(.138f+.071f*dome-.16f*Ease(53.5f,55.5f,t)),step,125);
        }
    }
    bool DesktopFrame(float step){
        if(!pcStarted){
            pcStarted=true;pcAssistance=assistance;
            var args=Environment.GetCommandLineArgs();
            pcChecking=Array.Exists(args,a=>a.Equals("-smokeTest",StringComparison.OrdinalIgnoreCase));
            var index=Array.IndexOf(args,"-gardenShots");
            if(pcChecking&&index>=0&&index+1<args.Length){
                pcFolder=Path.GetFullPath(args[index+1]);Directory.CreateDirectory(pcFolder);
            }
            if(pcChecking)guideCheck=new DesktopGuide();
            pcStartedAt=Time.realtimeSinceStartup;
            BeginDesktop(0,false);
            if(Array.IndexOf(args,"-gardenControlsTest")>=0)StartCoroutine(CheckControls());
        }
        var k=Keyboard.current;
        if(pcChecking){
            if(!pcTour&&Time.realtimeSinceStartup-pcStartedAt>1.5f)BeginDesktop(0,true);
        }else if(k!=null){
            if(k.escapeKey.wasPressedThisFrame)Application.Quit();
            if(k.f11Key.wasPressedThisFrame)Screen.fullScreen=!Screen.fullScreen;
            if(k.tabKey.wasPressedThisFrame)BeginDesktop(0,!pcTour||phase==Moment.Farewell);
            else if(k.rKey.wasPressedThisFrame)BeginDesktop(0,false);
            else if(k.digit1Key.wasPressedThisFrame)BeginDesktop(0,false);
            else if(k.digit2Key.wasPressedThisFrame)BeginDesktop(1,false);
            else if(k.digit3Key.wasPressedThisFrame)BeginDesktop(2,false);
            else if(k.digit4Key.wasPressedThisFrame)BeginDesktop(3,false);
            else if(k.pKey.wasPressedThisFrame)Pause(!paused);
            if(!pcTour&&!paused){
                if(k.fKey.wasPressedThisFrame){pcFollow=true;pcMoving=true;}
                if(k.wKey.isPressed||k.aKey.isPressed||k.sKey.isPressed||k.dKey.isPressed||
                    k.qKey.isPressed||k.eKey.isPressed||Mouse.current?.rightButton.isPressed==true){
                    pcMoving=pcFollow=false;
                }
            }
        }
        if(paused)return true;
        if(pcChecking)CheckDesktop();
        if(pcTour)rotating=false;
        // Developer shortcuts work without adding a second set of captions.
        if(!pcChecking&&k!=null&&(k.pKey.wasPressedThisFrame||k.rKey.wasPressedThisFrame)){
            wasP=k.pKey.isPressed;wasR=k.rKey.isPressed;return true;
        }
        if(phase==Moment.Farewell&&!pcTour&&(Mouse.current?.leftButton.wasPressedThisFrame==true||
            k?.spaceKey.wasPressedThisFrame==true)){
            BeginDesktop(0,false);wasDown=true;return true;
        }
        PcCamera(step);
        if(!pcTour){
            if(pcChecking){blocked=true;Advance(default,step);return true;}
            return false;
        }
        blocked=false;allowStroke=true;
        if(phase==Moment.Beat||phase==Moment.Concert)SetPlane(step);
        Advance(TourGesture(step),step);
        return true;
    }
    Gesture PcGesture(V pad,bool down=false){
        var g=new Gesture(pad,down&&!pcDown,down,!down&&pcDown);pcPalm=pad;pcDown=down;return g;
    }
    Gesture TourGesture(float step){
        int section=phase switch{
            Moment.Weave=>StringMask+(FreeA?8:0),
            Moment.Wind=>Gusts,
            Moment.Beat=>Strokes+SideHits+(Charged>=8?1:0),
            _=>n
        };
        if(pcLast!=phase||pcSection!=section){
            pcTime=0;pcSection=section;pcLast=phase;
            Debug.Log($"GARDEN_TOUR phase={phase} step={section} elapsed={time:F2}");
        }
        float t=pcTime;pcTime+=step;
        V Approach(V p)=>V.Lerp(pcPalm,p,1-Exp(-6*step));
        switch(phase){
            case Moment.Welcome:case Moment.Leaf:{
                if(Dripping)return PcGesture(pcPalm);
                int i=RainMask==0?0:1;
                if(!BendingLeaf)pcGrab=LeafAim(i);
                if(t<1.9f)return PcGesture(Approach(pcGrab));
                return PcGesture(V.Lerp(pcGrab,RimAim(i),Ease(2.15f,3.8f,t)),true);
            }
            case Moment.Weave:{
                if(StringMask==7){
                    V middle=HarpAim(1);
                    if(FreeA)return PcGesture(Approach(middle+V.right*.42f),t<.15f);
                    if(t<1.15f)return PcGesture(Approach(middle-V.right*.43f));
                    float u=Ease(1.21f,1.83f,t);
                    return PcGesture(middle+new V(.86f*u-.43f,.065f*Sin(PI*u)),true);
                }
                int source=n*2+n%2;
                if(t<1.25f)return PcGesture(Approach(BeadAim(source)));
                if(!pcDown)pcGrab=BeadAim(source);
                return PcGesture(V.Lerp(pcGrab,BeadAim(source^1),Ease(1.45f,3.28f,t)),true);
            }
            case Moment.Wind:{
                if(Gusts>=6){
                    if(!FreeB||WindDwell<.8f||WindDwell>4.8f)return PcGesture(pcPalm);
                    return PcGesture(VioletAim(2)+new V(.51f*Sin(t*1.45f),.15f*Cos(t*1.45f)));
                }
                V p=GustAim(NextPipe);
                if(Gusts>0&&t<1.05f)return PcGesture(pcPalm);
                if(t<2.1f)return PcGesture(Approach(p));
                return PcGesture(p+V.up*(.23f*Ease(2.25f,2.6f,t)),true);
            }
            case Moment.Beat:{
                if(!RhythmReady)return PcGesture(V.zero);
                if(TargetTrap>=0){
                    float hover=SideReady?.48f:.86f;
                    return PcGesture(Approach(TrapAim(TargetTrap)+Y(.21f*(1-Ease(hover,hover+.44f,t)))));
                }
                if(!ArcReady)return PcGesture(pcPalm);
                if(t<2.1f)return PcGesture(Approach(TrapAim(0)));
                float u=7*Ease(2.19f,4.25f,t);int j=Min(6,FloorToInt(u));
                return PcGesture(V.Lerp(TrapAim(j),TrapAim(j+1),u-j),true);
            }
            case Moment.Concert:{
                V handTip=new V(0,-.11f);
                for(int i=0;i<3;i++){
                    float u=(float)audioTrack.ConcertPosition-InviteSeconds(i);
                    handTip+=(i==1?V.right*.44f:Y(.36f))*Ease(0,.65f,u)*(1-Ease(.75f,1.6f,u));
                }
                return PcGesture(handTip);
            }
            default:return PcGesture(V.zero);
        }
    }
    void CheckDesktop(){
        guideCheck.Sample(this);
        void Save(int index,string label){
            if(pcShot>index)return;
            if(pcFolder!=null)ScreenCapture.CaptureScreenshot(Path.Combine(pcFolder,label+".png"));
            pcShot=index+1;
        }
        if(!pcTour&&age>.7f)Save(0,"opening");
        if(phase==Moment.Weave&&FreeA)Save(1,"strings");
        if(phase==Moment.Wind&&Gusts==3)Save(2,"flowers");
        if(phase==Moment.Beat&&Charged>=4)Save(3,"rhythm");
        if(phase==Moment.Concert){
            if(age>13.6f)Save(4,"invitation");
            if(age>40.5f)Save(5,"dome");
            if(age>54.8f)Save(6,"return");
        }
        if(phase==Moment.Farewell&&age>1.6f)Save(7,"finale");
        bool timeout=Time.realtimeSinceStartup-pcStartedAt>225||pcTime>25&&phase<Moment.Concert;
        if(!timeout&&(phase!=Moment.Farewell||age<3))return;
        bool complete=guideCheck.Report()&&!timeout&&pcTour&&!xr&&RainMask==3&&StringMask==7&&FreeA&&Gusts==6&&Landings==6&&
            Charged==8&&WaveClaps==8&&GuidedLeafMask==0&&GuidedStringMask==0&&InvitationMask==7&&
            ConcertReplyMask==7&&ConcertReplyCount==3&&LiveConcertReplies==3&&MaxConcertReplyWaitMs<290&&
            DropReturned&&Responses==audioTrack.ConcertEvents;
        Debug.Log($"WINDOWS_TOUR pass={complete} xr={xr} t={time:F2} phase={phase} strings={StringMask} flowers={Landings} traps={Charged} invites={InvitationMask} live={LiveConcertReplies} wait={MaxConcertReplyWaitMs:F2} cues={Responses} returned={DropReturned}");
        Application.Quit(complete?0:2);
    }
}
}
#endif
