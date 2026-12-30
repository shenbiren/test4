using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Ningbo.Rain {
public enum PassthroughMood { [InspectorName("关闭")] Off,[InspectorName("轻度安全")] Light,[InspectorName("中度沉浸")] Medium }

public sealed partial class RainGarden {
    [Header("雨霁 · 天气")]
    public PassthroughMood passthroughMood=PassthroughMood.Light;
    public float WeatherWeight{get;private set;}
    public float RainTime=>fx.WeatherTime;
    public float RainLift=>fx.Lift;
    public bool Hushed=>audioTrack.Silent;
    public Vector4 PlantState(int bed)=>fx.State(bed);
    readonly WeatherMap weather=new();
    static readonly int Temperature=Shader.PropertyToID("_RGWeather");
    void ResetWeather(){
        WeatherWeight=0;weather.Clear();
        Shader.SetGlobalFloat(Temperature,0);
        for(int i=0;i<3;i++)fx.SetStage(i,i==0?1:0,0);
    }
    // Use one solar envelope for the room light and the real camera image.
    static float WarmSun(float t)=>1-Ease(49.5f,RainAudio.Duration,t);
    void Mood(){
        for(int i=0;i<3;i++)fx.SetStage(i,i<area||phase>=Moment.Concert?2:i==area?1:0,dt);
        float sky=phase switch {
            Moment.Across or Moment.Wind=>-.28f,
            Moment.Crossing=>-.48f,
            Moment.Beat when ClimaxAge<0=>-.55f-Charged*.05f,
            Moment.Beat=>Lerp(-.95f,1,Ease(.35f,FillDuration*.82f,ClimaxAge)),
            Moment.Concert=>WarmSun((float)audioTrack.ConcertPosition),
            Moment.Farewell=>0,
            _=>-.87f
        };
        float max=passthroughMood switch {PassthroughMood.Light=>.38f,PassthroughMood.Medium=>.72f,_=>0};
        WeatherWeight=MoveTowards(WeatherWeight,sky*max,dt*.45f);
        Shader.SetGlobalFloat(Temperature,WeatherWeight);
        if(xr)weather.Apply(headset,WeatherWeight);
    }
    // Red is the innermost axis of Meta's RGB cube. Keep detail at both ends
    // of the range and blend the map against the unmodified camera image.
    static Color32[] Cube(bool warm){
        const int n=16;
        var pixels=new Color32[n*n*n];
        for(int k=0;k<pixels.Length;k++){
            float r=(k%16)/15f,g=(k/16%16)/15f,b=(k/256)/15f;
            float y=.26f*r+.65f*g+.09f*b;
            pixels[k]=warm?new Color(.099f+.901f*r,.069f+.931f*g,.014f+.944f*b):
                new Color(.78f*r+.112f*y,.792f*g+.15f*y+.014f,.821f*b+.154f*y+.021f);
        }
        return pixels;
    }
    // Build and release a pair atomically. A failure creating the sun cube
    // must also free the already-created rain resource.
    sealed class Maps<T>:IDisposable where T:class,IDisposable {
        T cold,warm;
        public T Select(float weight)=>weight<0?cold:warm;
        public void Create(Func<Color32[],T> create){
            if(cold!=null)return;
            try {cold=create(Cube(false));warm=create(Cube(true));}
            catch {Dispose();throw;}
        }
        public void Dispose(){
            var a=cold;var b=warm;cold=warm=null;
            try{a?.Dispose();}finally{b?.Dispose();}
        }
    }
    static Vector3 Adjustments(float value)=>new Vector3(.059f*value,0,Min(0,value*.18f));
    sealed class WeatherMap:IDisposable {
        OVRPassthroughLayer layer;
        readonly Maps<OVRPassthroughColorLut> maps=new();
        bool initialized,usingMap;
        int applied;
        public void Apply(OVRCameraRig rig,float value){
            int next=RoundToInt(Clamp(value,-1,1)*256);
            if(next==applied)return;
            if(next==0){Clear();return;}
            if(!layer)layer=rig.GetComponent<OVRPassthroughLayer>();
            if(!layer||!layer.isActiveAndEnabled||!OVRManager.IsInsightPassthroughInitialized())return;
            if(!initialized){
                initialized=true;
                var cap=OVRManager.GetPassthroughCapabilities();
                if(cap!=null&&cap.MaxColorLutResolution>=16){
                    try {
                        maps.Create(pixels=>new OVRPassthroughColorLut(pixels,OVRPassthroughColorLut.ColorChannels.Rgb));
                    }catch(Exception ex){
                        Debug.LogWarning("Passthrough LUT unavailable. "+ex.Message);
                    }
                }
            }
            var lut=maps.Select(next);
            if(lut!=null&&lut.IsValid)layer.SetColorLut(lut,Abs(next/256f));
            else {
                var bcs=Adjustments(value);
                layer.SetBrightnessContrastSaturation(bcs.x,bcs.y,bcs.z);
            }
            applied=next;usingMap=true;
        }
        public void Clear(){
            if(layer&&usingMap)layer.DisableColorMap();
            applied=0;usingMap=false;
        }
        public void Dispose(){
            try{Clear();}finally{maps.Dispose();initialized=false;layer=null;}
        }
    }
#if UNITY_EDITOR
    sealed class Probe:IDisposable {
        public int releases;public void Dispose()=>releases++;
    }
    public static bool ReviewMapLifetime(){
        var maps=new Maps<Probe>();
        int count=0;
        Probe Make(Color32[] colors){count++;return new Probe();}
        maps.Create(Make);maps.Create(Make);
        Probe cold=maps.Select(-.33f),sun=maps.Select(.38f);
        maps.Dispose();maps.Dispose();
        if(count!=2||cold==sun||cold.releases!=1||sun.releases!=1)return false;
        var first=new Probe();
        try{
            maps.Create(p=>++count==3?first:throw new InvalidOperationException());
            return false;
        }catch(InvalidOperationException){
            return first.releases==1&&maps.Select(-1)==null&&maps.Select(1)==null&&
                Abs(Adjustments(-.72f).x)<.05f&&Adjustments(.72f).x<.05f;
        }
    }
    public static Color32[] ReviewCube(bool warm)=>Cube(warm);
    public void ReviewClearWeather(){weather.Dispose();weather.Dispose();}
#endif
}
}
