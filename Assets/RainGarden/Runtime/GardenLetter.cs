using UnityEngine;
using UnityEngine.UI;
using System;

namespace Ningbo.Rain {
// Tint the existing font quads. The strings stay plain and can be audited
// exactly as seen by visitors, including controller and alignment notices.
internal sealed class GardenLetter : Text {
    internal bool title;
    protected override void OnPopulateMesh(VertexHelper mesh){
        base.OnPopulateMesh(mesh);
        bool trigger=text.StartsWith("按住扳机",StringComparison.Ordinal)||
                     text.StartsWith("松开扳机",StringComparison.Ordinal);
        int newline=text.IndexOf('\n');
        if(!title&&!trigger&&newline<0)return;
        Color gold=new Color(1,.84f,.54f),cream=new Color(1,1,.94f);
        UIVertex v=default,opposite=default;bool firstLine=false;
        for(int i=0;i<mesh.currentVertCount;i++){
            mesh.PopulateUIVertex(ref v,i);
            if(title)v.color=Color.Lerp(gold,cream,Mathf.Clamp01(v.position.y/fontSize+.56f));
            else if(trigger&&i<16)v.color=gold;
            else if(newline>=0){
                // Whitespace can be omitted from the dynamic font mesh.
                if((i&3)==0&&i+2<mesh.currentVertCount){
                    mesh.PopulateUIVertex(ref opposite,i+2);
                    firstLine=v.position.y+opposite.position.y>0;
                }
                if(firstLine)v.color=gold;
            }
            mesh.SetUIVertex(v,i);
        }
    }
}
}
