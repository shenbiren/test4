#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace Ningbo.Rain {
// Test-only observer. The only visitor-facing canvas is the shared Titles
// instance. No desktop controls or replacement strings are drawn here.
internal sealed class DesktopGuide {
    readonly Text[] lines=UnityEngine.Object.FindObjectsByType<Text>(FindObjectsInactive.Include);
    readonly Text cue;
    int flags;
    bool clean=true;
    string previous;
    static readonly string[] forbidden={"左键","右键","鼠标","键盘","回车","自动演示","操作说明","WASD","Tab ","Esc ","F11","快捷键","空格","切换全屏"};
    internal DesktopGuide(){
        cue=Array.Find(lines,l=>l.name=="题字");
        foreach(var label in UnityEngine.Object.FindObjectsByType<TextMesh>())
            Inspect(label.text);
    }
    void Inspect(string line){
        if(string.IsNullOrEmpty(line))return;
        if(forbidden.Any(word=>line.IndexOf(word,StringComparison.OrdinalIgnoreCase)>=0))clean=false;
    }
    internal void Sample(RainGarden g){
        if(!cue){clean=false;return;}
        string value=cue.text;
        if(value!=previous){
            previous=value;
            foreach(var line in lines)if(line&&line.isActiveAndEnabled)Inspect(line.text);
        }
        if(g.Current!=Moment.Farewell&&(value!=g.Instruction||!cue.isActiveAndEnabled))return;
        if(value.Contains("扳机")&&value.Contains("叶尖"))flags|=1;
        if(value.Contains("扳机")&&value.Contains("亮珠"))flags|=2;
        if(value.Contains("扳机")&&value.Contains("瓶盖"))flags|=4;
        if(value.Contains("扳机")&&value.Contains("八株"))flags|=8;
        if(g.Current==Moment.Farewell&&g.Age>1.5f&&lines.Any(l=>l&&l.isActiveAndEnabled&&l.text=="感谢你与花园合奏"))flags|=16;
    }
    internal bool Report(){
        Debug.Log($"VISITOR_COPY clean={clean} flags={flags}");
        return clean&&flags==31;
    }
}
}
#endif
