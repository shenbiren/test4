using UnityEngine;
using System;
using System.Collections.Generic;
namespace Ningbo.Rain {
// One complete layout per headset. Stage coordinates are independent of the
// visitor's gaze. Never merge anchors from two different calibrations.
internal sealed class Placement {
    const string LayoutKey="rain.ensemble.layout.v2";
    const int Count=3;
    [Serializable]
    internal sealed class Layout {
        public int version=2;
        public Vector3[] positions=new Vector3[Count];
        public Quaternion[] rotations=new Quaternion[Count];
        public float[] widths=new float[Count];
        public string[] ids;
        // Optional fields on v2. Old records still supply the initial three poses.
        // The original wall offsets never change on automatic relocalization.
        public string wallId;
        public Vector3[] wallPositions;
        public Quaternion[] wallRotations;
        static bool GoodPose(Vector3 p,Quaternion q){
            float norm=Quaternion.Dot(q,q);
            return float.IsFinite(p.sqrMagnitude)&&norm>.998f&&norm<1.002f;
        }
        public bool HasWall {
            get {
                if(!Valid||wallId!=LabMarker.Payload||wallPositions?.Length!=Count||wallRotations?.Length!=Count)return false;
                for(int i=0;i<Count;i++)if(!GoodPose(wallPositions[i],wallRotations[i]))return false;
                return true;
            }
        }
        public bool Bind(Pose wall){
            if(!Valid||!GoodPose(wall.position,wall.rotation))return false;
            var inverse=Quaternion.Inverse(wall.rotation);
            wallPositions=new Vector3[Count];wallRotations=new Quaternion[Count];
            for(int i=0;i<Count;i++){
                wallPositions[i]=inverse*(positions[i]-wall.position);
                wallRotations[i]=inverse*rotations[i];
            }
            wallId=LabMarker.Payload;ids=null;
            return HasWall;
        }
        public Layout Resolve(Pose wall){
            if(!HasWall||!GoodPose(wall.position,wall.rotation))return null;
            var next=new Layout{wallId=wallId,wallPositions=wallPositions,wallRotations=wallRotations};
            for(int i=0;i<Count;i++){
                next.positions[i]=wall.position+wall.rotation*wallPositions[i];
                next.rotations[i]=wall.rotation*wallRotations[i];
                next.widths[i]=widths[i];
            }
            return next.HasWall?next:null;
        }

        public bool Valid {
            get {
                if(version!=2||positions?.Length!=Count||rotations?.Length!=Count||widths?.Length!=Count)return false;
                for(int i=0;i<Count;i++){
                    float norm=Quaternion.Dot(rotations[i],rotations[i]);
                    if(!float.IsFinite(positions[i].sqrMagnitude)||!(norm>.998f&&norm<1.002f)||
                       !(widths[i]>=.5499f&&widths[i]<=1.4001f))return false;
                }
                return true;
            }
        }
        public bool Anchored {
            get {
                if(ids?.Length!=Count)return false;
                for(int i=0;i<Count;i++)if(!Guid.TryParse(ids[i],out var id)||id==Guid.Empty)return false;
                return ids[0]!=ids[1]&&ids[0]!=ids[2]&&ids[1]!=ids[2];
            }
        }
        public static Layout Decode(string json){
            if(string.IsNullOrEmpty(json))return null;
            try {
                var data=JsonUtility.FromJson<Layout>(json);
                if(data!=null&&data.Valid)return data;
            }catch(ArgumentException){}
            Debug.LogWarning("RAIN_LAYOUT invalid_record");
            return null;
        }
        public static Layout Read(){
            var data=Decode(PlayerPrefs.GetString(LayoutKey));
            if(data!=null)return data;
            // Existing builds kept only three anchor IDs and widths.
            var old=new Layout{ids=new string[Count],positions=null,rotations=null};
            for(int i=0;i<Count;i++){
                old.ids[i]=PlayerPrefs.GetString("rain.ensemble.anchor."+i);
                old.widths[i]=Mathf.Clamp(PlayerPrefs.GetFloat("rain.ensemble.width."+i,1),.55f,1.4f);
            }
            return old.Anchored?old:null;
        }
        public static Layout Capture(Transform[] beds,Transform space){
            var data=new Layout();
            for(int i=0;i<Count;i++){
                data.positions[i]=space.InverseTransformPoint(beds[i].position);
                data.rotations[i]=Quaternion.Inverse(space.rotation)*beds[i].rotation;
                data.widths[i]=beds[i].localScale.x;
            }
            return data;
        }
        public void Restore(Transform[] beds,Transform space){
            for(int i=0;i<Count;i++){
                beds[i].SetPositionAndRotation(space.TransformPoint(positions[i]),space.rotation*rotations[i]);
                beds[i].localScale=Vector3.one*widths[i];
            }
        }
        public bool Write(){
            if(!Valid||(!string.IsNullOrEmpty(wallId)&&!HasWall))return false;
            try {
                PlayerPrefs.SetString(LayoutKey,JsonUtility.ToJson(this));
                PlayerPrefs.Save();
                return true;
            }catch(PlayerPrefsException){Debug.LogError("RAIN_LAYOUT write_failed");return false;}
        }
    }

    public bool Searching{get;private set;}
    public bool Saved{get;private set;}
    public bool Saving{get;private set;}
    public bool Failed{get;private set;}
    public bool Missing=>Saved&&(!current||!current.IsTracked);
    readonly Transform stage;
    OVRSpatialAnchor current;
    int generation;
    public Placement(Transform target){stage=target;}
    public void Detach(){
        generation++;Searching=false;Saved=false;Saving=false;Failed=false;
        if(current)UnityEngine.Object.Destroy(current.gameObject);
        current=null;
    }
    public void Sync(){
        if(current&&current.IsTracked&&Saved)
            stage.SetPositionAndRotation(current.transform.position,current.transform.rotation);
    }
    public async void Find(Guid id,float width){
        int stamp=++generation;Searching=true;
        try{
            var list=new List<OVRSpatialAnchor.UnboundAnchor>();
            var status=await OVRSpatialAnchor.LoadUnboundAnchorsAsync(new[]{id},list);
            if(stamp!=generation||!stage||!status.Success||list.Count==0)return;
            var unbound=list[0];
            if(!unbound.Localized&&!await unbound.LocalizeAsync(5))return;
            if(stamp!=generation||!stage||!unbound.TryGetPose(out Pose p))return;
            current=new GameObject("Local display anchor").AddComponent<OVRSpatialAnchor>();
            current.transform.SetPositionAndRotation(p.position,p.rotation);
            unbound.BindTo(current);
            stage.SetPositionAndRotation(p.position,p.rotation);
            stage.localScale=Vector3.one*width;
            Saved=true;
        }catch(Exception e){Debug.LogWarning("RAIN_LAYOUT load_failed "+e.GetType().Name);}
        finally{if(generation==stamp)Searching=false;}
    }
    // Persist the complete stage record before any asynchronous OS call.
    // Only publish matching anchor IDs after all three saves succeed.
    public static async void Store(Placement[] group,Layout layout,Layout previous){
        var stamp=new int[Count];var anchors=new OVRSpatialAnchor[Count];
        var ids=new Guid[Count];
        bool Current(int i)=>stamp[i]==group[i].generation&&group[i].stage&&anchors[i];
        try{
            for(int i=0;i<Count;i++){
                var p=group[i];
                p.Detach();p.Saving=true;stamp[i]=p.generation;
                var origin=new GameObject("Local display anchor");
                origin.transform.SetPositionAndRotation(p.stage.position,p.stage.rotation);
                anchors[i]=p.current=origin.AddComponent<OVRSpatialAnchor>();
            }
            for(int i=0;i<Count;i++){
                if(!Current(i)||!await anchors[i].WhenCreatedAsync()||!Current(i))return;
                ids[i]=anchors[i].Uuid;
            }
            for(int i=0;i<Count;i++)if(!Current(i))return;
            var result=await OVRSpatialAnchor.SaveAnchorsAsync(anchors);
            if(!result.Success){Debug.LogWarning("RAIN_LAYOUT save_anchors="+result.Status);return;}
            for(int i=0;i<Count;i++)if(!Current(i)){
                await OVRSpatialAnchor.EraseAnchorsAsync(null,ids);return;
            }
            layout.ids=Array.ConvertAll(ids,id=>id.ToString());
            if(!layout.Write()){await OVRSpatialAnchor.EraseAnchorsAsync(null,ids);return;}
            foreach(var p in group)p.Saved=true;
            Debug.Log("RAIN_LAYOUT saved=anchors beds=3");
            if(previous!=null&&previous.Anchored)Retire(previous.ids);
        }catch(Exception e){Debug.LogWarning("RAIN_LAYOUT anchor_error "+e.GetType().Name);}
        finally{
            for(int i=0;i<Count;i++){
                var p=group[i];
                if(stamp[i]!=p.generation||!p.Saving)continue;
                p.Saving=false;p.Failed=!p.Saved;
                if(p.Failed&&p.current){UnityEngine.Object.Destroy(p.current.gameObject);p.current=null;}
            }
        }
    }
    static async void Retire(string[] previous){
        try{await OVRSpatialAnchor.EraseAnchorsAsync(null,Array.ConvertAll(previous,Guid.Parse));}
        catch(Exception e){Debug.LogWarning("RAIN_LAYOUT retire_failed "+e.GetType().Name);}
    }
}}
