#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    // Exercise the regular Windows input path on local virtual devices only.
    IEnumerator CheckControls(){
        // A hidden automation window has no OS focus. Keep the two virtual
        // devices enabled for this check, even when another player is running.
        // Normal launches retain Unity's focus handling.
        var previous=InputSystem.settings.backgroundBehavior;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        var keys=InputSystem.AddDevice<Keyboard>();
        var mouse=InputSystem.AddDevice<Mouse>();
        bool ok=true;
        void Check(bool valid,string label){
            ok&=valid;
            Debug.Log($"KEY_CHECK {label} valid={valid} phase={phase} paused={paused} tour={pcTour}");
        }
        IEnumerator Press(Key key){
            InputSystem.QueueStateEvent(keys,new KeyboardState(key));yield return null;
            InputSystem.QueueStateEvent(keys,new KeyboardState());yield return null;
        }
        yield return new WaitForSecondsRealtime(.75f);
        if(!keys.enabled)InputSystem.EnableDevice(keys);
        if(!mouse.enabled)InputSystem.EnableDevice(mouse);
        keys.MakeCurrent();mouse.MakeCurrent();
        Debug.Log($"KEY_SOURCE focus={Application.isFocused} virtualKeys={keys.enabled} virtualMouse={mouse.enabled}");
        Check(Instruction.Contains("扳机")&&Instruction.Contains("叶尖"),"visitor");
        yield return Press(Key.P);Check(paused,"pause");
        yield return Press(Key.P);Check(!paused,"resume2");
        yield return Press(Key.Digit2);Check(phase==Moment.Wind&&InReach(1),"wind");
        yield return Press(Key.Digit3);Check(phase==Moment.Beat&&InReach(2),"beat");
        yield return Press(Key.Digit4);Check(phase==Moment.Concert&&InReach(2),"concert");
        yield return Press(Key.Tab);Check(pcTour&&phase==Moment.Welcome,"tour");
        yield return Press(Key.Tab);Check(!pcTour&&phase==Moment.Welcome,"manual");
        yield return Press(Key.R);Check(phase==Moment.Welcome&&InReach(0),"restart");
        var start=monitor.WorldToScreenPoint(w.tips[0].position);
        var end=monitor.WorldToScreenPoint(Cup(0));
        for(int i=-3;i<=36;i++){
            Vector2 p=Vector3.Lerp(start,end,Mathf.Clamp01((i-2)/29f));
            InputSystem.QueueStateEvent(mouse,new MouseState{position=p}.WithButton(MouseButton.Left,i>=0&&i<=33));
            yield return null;
        }
        yield return new WaitForSecondsRealtime(1.3f);
        Check(RainMask==1&&GuidedLeafMask==0,"dragLeaf");
        InputSystem.RemoveDevice(mouse);InputSystem.RemoveDevice(keys);
        InputSystem.settings.backgroundBehavior=previous;
        Debug.Log($"WINDOWS_INPUT pass={ok}");
        Application.Quit(ok?0:3);
    }
}
}
#endif
