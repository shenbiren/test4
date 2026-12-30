using System;
using System.Threading;
using UnityEngine;

namespace Ningbo.Rain {
// One audio-thread reader for the five plant families and the original concert take.
// Positions are absolute 48 kHz frames. A dropped render frame cannot shift the downbeat.
[RequireComponent(typeof(AudioSource))]
internal sealed class RiverMixer : MonoBehaviour {
    internal const int Rate=48000, Quarter=42353, Bar=Quarter*4, Loop=Bar*8, Length=57*Rate+Rate/2;
    internal const int CodaStart=50*Rate, CodaFrames=Length-CodaStart;
    const int Join=960, Release=2486400, Attack=576;
    internal const float RecordingGain=.90f;
    internal static readonly string[] Parts={"water","harp","pipes","traps","violets"};
    internal static readonly int[] Rank={0,2,5,11,14,20};
    static readonly int Voices=Rank[Parts.Length];
    readonly short[][] notes=new short[Voices][];
    AudioClip carrier;
    void OnDestroy(){if(carrier)Destroy(carrier);}
    short[] roll,recording,concert;
    int pickup;
    volatile int outputRate;
    void OnEnable()=>AudioSettings.OnAudioConfigurationChanged+=DeviceChanged;
    void OnDisable()=>AudioSettings.OnAudioConfigurationChanged-=DeviceChanged;
    void DeviceChanged(bool changed)=>outputRate=AudioSettings.outputSampleRate;
    internal sealed class Take {
        internal long origin;
        internal long entry=long.MaxValue;
        internal bool solo;
        internal readonly float[] target=new float[Voices],gain=new float[Voices],levels=new float[6];
        internal volatile int trapMask;
        internal float secondJaw;
#if UNITY_EDITOR
        internal long rendered=-1;
        internal int reads;
#endif
    }
    internal volatile Take current;
    public void Initialize(AudioClip aria,int lead){
        outputRate=AudioSettings.outputSampleRate;
        pickup=lead;
        // Copy in small blocks. Discard Unity's decoded copy before loading the next asset.
        var block=new float[65536];
        short[] Load(string name,int frames,AudioClip supplied=null){
            var clip=supplied?supplied:Resources.Load<AudioClip>("Ensemble/River/"+name);
            if(!clip||clip.channels!=2||clip.frequency!=Rate||clip.samples!=frames)
                throw new InvalidOperationException("Bad PCM asset "+name);
            var pcm=new short[frames*2];
            for(int i=0;i<pcm.Length;i+=block.Length){
                if(!clip.GetData(block,i/2))throw new InvalidOperationException("PCM read failed "+name);
                int count=Math.Min(block.Length,pcm.Length-i);
                for(int k=0;k<count;k++)pcm[i+k]=(short)(block[k]*32768f);
            }
            if(!supplied)Resources.UnloadAsset(clip);
            return pcm;
        }
        for(int i=0;i<Parts.Length;i++)
            for(int j=Rank[i];j<Rank[i+1];j++)notes[j]=Load(Parts[i]+(1+j-Rank[i]),Loop);
        roll=Load("fill",Bar+Rate);
        concert=Load("concert_plants",Length);
        recording=Load("aria",aria.samples,aria);
        var source=GetComponent<AudioSource>();
        source.priority=0;source.playOnAwake=false;source.spatialBlend=0;
        carrier=AudioClip.Create("Stereo carrier",4096,2,outputRate,false);
        source.clip=carrier;
        source.loop=true;source.volume=1;source.Play();
    }
    static float Fade(float t)=>t<=0?0:t>=1?1:t*t*(3-2*t);
    static void Add(short[] buffer,int frame,float gain,ref float left,ref float right){
        int j=frame*2;
        left+=buffer[j]*gain;right+=buffer[j+1]*gain;
    }
    void Plants(Take take,int index,float weight,ref float left,ref float right){
        int at=index%Bar;
        for(int j=0;j<notes.Length;j++){
            float g=take.gain[j];
            if(g<.00001f)continue;
            if(j==Rank[3]){
                float gate=Fade((at-Quarter)/960f)*(1-Fade((at-Quarter*3)/960f));
                g*=1-gate*(1-take.secondJaw);
            }
            Add(notes[j],index,g*weight,ref left,ref right);
        }
    }
    void Mix(Take take,long sample,long entry,ref float left,ref float right){
        long f=sample-entry;
        if(!take.solo&&f>=-Bar&&f<Rate)
            Add(roll,(int)f+Bar,take.levels[3],ref left,ref right);
        if(f<0){
            // The visitor may finish on any bar. Cross only the last 20 ms of
            // room tail into the loop seam, never replay the outgoing attack.
            float join=f < -Join?0:Fade((f+Join)/(float)Join);
            Plants(take,(int)(sample%Loop),1-join,ref left,ref right);
            if(join>0)Plants(take,Loop+(int)f,join,ref left,ref right);
            return;
        }
        if(f>=Length)return;
        int frame=(int)f;
        // The score and the untrimmed take share a frame counter. Only the
        // harp part of the new score hands off during the opening 2.8 s.
        float level=take.levels[5];
        Add(concert,frame,level,ref left,ref right);
        int end=recording.Length/2-pickup;
        if(frame<end){
            float envelope=Fade(frame/(float)Attack)*(1-Fade((frame-Release)/(float)(end-Release)));
            Add(recording,frame+pickup,RecordingGain*level*envelope,ref left,ref right);
        }
    }
    // The silent stereo carrier requests two channels even when the hardware layout changes.
    // No allocation, Unity objects, sorting, or scheduler calls in the sample loop.
    void OnAudioFilterRead(float[] data,int channels){
        var take=current;
        Array.Clear(data,0,data.Length);
        int outputRate=this.outputRate;
        if(take==null||channels<1||outputRate<=0)return;
        double clock=AudioSettings.dspTime*Rate;
        double ratio=Rate/(double)outputRate;
        double offset=Math.Round(clock*outputRate/Rate)*ratio-take.origin;
        long entry=Interlocked.Read(ref take.entry);
        int count=data.Length/channels;
        for(int j=0;j<count;j++){
            double exact=offset+j*ratio;
            if(exact<0)continue;
            long frame=(long)exact;
            if(frame<entry){
                take.secondJaw+=(((take.trapMask&16)!=0?1:0)-take.secondJaw)*.002f;
                for(int k=0;k<notes.Length;k++){
                    float g=take.gain[k];
                    float target=take.target[k],updated=g+(target-g)*.00043f;
                    take.gain[k]=updated==g?target:updated;
                }
            }
            float l=0,r=0;
            Mix(take,frame,entry,ref l,ref r);
            if(outputRate!=Rate){
                float a=0,b=0;
                Mix(take,frame+1,entry,ref a,ref b);
                l+=(a-l)*(float)(exact-frame);r+=(b-r)*(float)(exact-frame);
            }
            const float unit=1f/32768;
            data[j*channels]=channels==1?(l+r)*(.5f*unit):l*unit;
            if(channels>1)data[j*channels+1]=r*unit;
        }
#if UNITY_EDITOR
        Interlocked.Exchange(ref take.rendered,(long)(offset+count*ratio));
        Interlocked.Increment(ref take.reads);
#endif
    }
}
}
