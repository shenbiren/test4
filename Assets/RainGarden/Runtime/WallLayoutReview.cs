#if UNITY_EDITOR
using System;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace Ningbo.Rain {
public sealed partial class RainGarden {
    public static void ReviewWallLayout(){
        void Require(bool ok,string failure){if(!ok)throw new Exception("WALL_BIND_FAIL "+failure);}
        var stage=new GameObject("Temporary QR test stage").transform;
        var a=new Pose(new V(3.82f,1.3f,-2.2f),Quaternion.Euler(0,127,0));
        var b=new Pose(new V(-8.1f,2.01f,6.4f),Quaternion.Euler(0,-58,0));
        var root=new Transform[3];
        try{
            stage.SetPositionAndRotation(new V(7,2,-9),Quaternion.Euler(0,-27,0));
            for(int i=0;i<3;i++){
                var t=root[i]=new GameObject("Temporary QR bed").transform;
                t.SetParent(stage,false);
                t.localPosition=new V(i*.71f,1.1f,-1.63f*i);
                t.localRotation=Quaternion.Euler(0,-31*i,0);
                t.localScale=V.one*(.6f+.25f*i);
            }
            var old=Placement.Layout.Capture(root,stage);
            Require(old.Valid&&!old.HasWall,"legacy");
            string legacy=JsonUtility.ToJson(old).Split(new[]{",\"wallId\""},StringSplitOptions.None)[0];
            if(!legacy.EndsWith("}"))legacy+="}";
            var bound=Placement.Layout.Decode(legacy);
            Require(bound!=null&&!bound.HasWall&&bound.Bind(a),"bind");
            string record=JsonUtility.ToJson(bound);
            var json=Placement.Layout.Decode(record);
            Require(json.HasWall&&!json.Anchored,"round trip");
            Require(!Placement.Layout.Decode(record.Replace(LabMarker.Payload,"another")).HasWall,"other id");
            var broken=Placement.Layout.Decode(record);
            broken.wallPositions[2]=new V(0,float.NaN,0);
            Require(!broken.HasWall&&broken.Resolve(b)==null,"nonfinite");
            broken=Placement.Layout.Decode(record);broken.wallRotations[0]=default;
            Require(!broken.HasWall&&broken.Resolve(b)==null,"bad rotation");
            var next=json.Resolve(b);
            next.Restore(root,stage);
            var after=Placement.Layout.Capture(root,stage);
            for(int k=0;k<100;k++)next=next.Resolve(k%2==0?a:b);
            var restored=next.Resolve(a);
            for(int i=0;i<3;i++){
                var pos=b.position+b.rotation*(Quaternion.Inverse(a.rotation)*(old.positions[i]-a.position));
                var rot=b.rotation*Quaternion.Inverse(a.rotation)*old.rotations[i];
                Require(V.Distance(after.positions[i],pos)<.0001f&&Quaternion.Angle(after.rotations[i],rot)<.08f,"wrong frame");
                Require(V.Distance(restored.positions[i],old.positions[i])<.0001f&&Quaternion.Angle(restored.rotations[i],old.rotations[i])<.08f&&
                    Mathf.Abs(after.widths[i]-old.widths[i])<.0001f,"drift");
            }
            root[0].position+=V.forward*.5f;var edited=Placement.Layout.Capture(root,stage);
            Require(edited.Bind(b),"save edit");
            var again=Placement.Layout.Decode(JsonUtility.ToJson(edited)).Resolve(b);
            Require(V.Distance(again.positions[0],edited.positions[0])<.0001f&&V.Distance(again.positions[1],after.positions[1])<.0001f,"edited");
            Debug.Log("WALL_BIND_PASS legacy=1 beds=3 rebase=100 malformed=3 edit=1");
        }finally{UnityEngine.Object.DestroyImmediate(stage.gameObject);}
    }
}
}
#endif