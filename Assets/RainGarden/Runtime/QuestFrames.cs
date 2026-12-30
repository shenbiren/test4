using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Management;
using static UnityEngine.Mathf;

namespace Ningbo.Rain {
// Aggregates only timing, display data and the current chapter. No file,
// external service, position, image or controller sample is needed.
internal sealed class QuestFrames {
    readonly int[] histogram=new int[201]; // half-millisecond bins, end bin >=100 ms
    XRDisplaySubsystem display;
    int samples,gpuSamples;
    long startDropped=-1;
    float elapsed,gpuSeconds,refresh;
    Moment phase;
    public void Reset(){
        System.Array.Clear(histogram,0,histogram.Length);
        samples=gpuSamples=0;elapsed=gpuSeconds=0;startDropped=-1;
    }
    public void Frame(Moment current,float delta){
        if(delta<=0||!float.IsFinite(delta))return;
        if(display==null||!display.running){
            display=XRGeneralSettings.Instance?.Manager?.activeLoader?.GetLoadedSubsystem<XRDisplaySubsystem>();
            if(display==null||!display.running)return;
            Reset();
        }
        if(current!=phase&&samples>0){
            if(elapsed>=1)Report();
            Reset();
        }
        if(samples==0){
            phase=current;
            refresh=display.TryGetDisplayRefreshRate(out var hz)&&hz>1?hz:-1;
            if(display.TryGetDroppedFrameCount(out var dropped))startDropped=dropped;
        }
        histogram[Clamp(RoundToInt(delta*2000),0,histogram.Length-1)]++;
        elapsed+=delta;samples++;
        if((samples&7)==1&&display.TryGetAppGPUTimeLastFrame(out var gpu)&&gpu>0&&float.IsFinite(gpu)){
            gpuSamples++;gpuSeconds+=gpu;
        }
        if(elapsed>=12){Report();Reset();}
    }
    void Report(){
        int rank=CeilToInt(samples*.95f),bin=0;
        while(bin<histogram.Length-1&&rank>histogram[bin])rank-=histogram[bin++];
        long dropped=-1;
        if(startDropped>=0&&display.TryGetDroppedFrameCount(out var now)&&now>=startDropped)dropped=now-startDropped;
        float gpuMs=gpuSamples==0?-1:1000*gpuSeconds/gpuSamples;
        Debug.Log(System.FormattableString.Invariant($"RAIN_QUEST stage={phase} seconds={elapsed:F2} frames={samples} refreshHz={refresh:F2} updateHz={samples/elapsed:F2} frameP95ms={bin*.5f:F1} appGpuMeanMs={gpuMs:F2} gpuSamples={gpuSamples} dropped={dropped}"));
    }
}
}
