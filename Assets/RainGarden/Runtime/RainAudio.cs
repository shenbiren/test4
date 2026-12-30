using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
// Voicings and the original staging coordinate are read from the local score.
[Serializable] public class RainScore {
    [Serializable] public class Bar { public int[] pitch; }
    public float harp;
    public Bar[] bars;
}
[Serializable] public class Levels {
    [Range(0,1),InspectorName("环境雨声")] public float rain=.53f;
    [Range(0,.4f),InspectorName("环境雨声 · 互动减弱")] public float rainDucking=.26f;
    [Range(0,1),InspectorName("猪笼草 · 水滴")] public float water=.74f;
    [Range(0,1),InspectorName("茅膏菜 · 弦")] public float strings=.82f;
    [Range(0,1),InspectorName("瓶子草 · 风")] public float pipes=.76f;
    [Range(0,1),InspectorName("捕蝇草 · 节拍")] public float rhythm=.85f;
    [Range(0,1),InspectorName("捕虫堇 · 黏露")] public float violets=.76f;
    [Range(0,1),InspectorName("旋律与合奏")] public float finale=.96f;
}
// Timestamps are relative to the corresponding untrimmed stereo PCM clip.
// The recording includes the pickup and edit. Coda cues also name their plants.
[Serializable] public sealed class AriaMap {
    public int rate,length,restBegin,restEnd,tail,measured;
    public float cents,crossWindowMAE,crossWindowMax;
    public string sourceSHA256;
    public int[] beats,barSource,parts;
    public float[] envelope;
    public double Seconds(int beat)=>beats[beat]/(double)rate;
    public double Phase(double position){
        double f=position*rate;
        int i=Array.BinarySearch(beats,(int)Math.Floor(f));
        if(i<0)i=~i-1;
        if(i<0)return (f-beats[0])/(beats[1]-beats[0]);
        if(i==beats.Length-1)return i+(f-beats[i])/(beats[i]-beats[i-1]);
        double end=beats[i+1];
        // Hold a fermata through the digital rest. The next attack still falls
        // exactly on the following bar, without a spurious beat in the gap.
        if(beats[i]<restBegin&&end>restEnd){
            if(f>=restBegin)return i+1;
            end=restBegin;
        }
        return i+(f-beats[i])/(end-beats[i]);
    }
}
internal sealed class RainAudio {
    const int Count=22;
    public const float Entry=229.36559f,DropSeconds=55.5f,Duration=57.5f,
                       LastDrop=Entry+DropSeconds,End=Entry+Duration;
    const double CodaStart=RiverMixer.CodaStart/(double)RiverMixer.Rate,CodaHandoff=52.5;
    internal static readonly float[] FillBeats={0,1,1.5f,2,2.5f,3,3.5f,3.75f};
    const double bar=RiverMixer.Bar/(double)RiverMixer.Rate,step=bar/16;
    static readonly int[] Answers={2,6,9,10,13,14};
    static readonly int[] PipeRoots={48,50,43,48,41,50,43,48},PipeIntervals={0,7,16,12,19,24};
    readonly int[] bellOrder=new int[6];
    readonly Dictionary<string,AudioClip> bank=new();
    readonly AudioSource[] pool=new AudioSource[Count];
    readonly RiverMixer river;
    RiverMixer.Take take;
    readonly int[] layers=new int[5];
    // Keep each arrival independent. Six lids can open before the first flower blooms.
    readonly double[] entered=new double[RiverMixer.Rank[^1]];
    readonly float[] accent=new float[RiverMixer.Rank[^1]];
    double answerAt;
    int answerFamily,answerPlant;
    bool running;
    double origin;
    readonly double[] ends=new double[Count],lastNote=new double[5];
    // Keep contours independent of source reuse. A short clap can finish and
    // its player can be reassigned before that clap's rain fade has released.
    const int AccentCount=32;
    readonly double[] accents=new double[AccentCount];
    readonly float[] accentPower=new float[AccentCount];
    int accentCursor;
    readonly float[] focus=new float[5];
    readonly GardenWorld w;
    readonly GameObject sourceRoot;
    readonly AudioSource air,taut;
    readonly AudioClip pipeAttack;
    public readonly RainScore score;
    public readonly AriaMap recordingMap,codaMap;
    readonly Levels mix;
    public int waterMask,stringMask,pipeMask,violetMask,rhythmLevel,trapMask;
    public readonly float[] meter=new float[6];
    public readonly int[] hits=new int[6];
    public int entries{get;private set;}
    public int ConcertEvents=>recordingMap.beats.Length+codaMap.beats.Length;
    public float Beat=>(float)(step*4);
    public float Now {get;private set;}
    public float GridTime=>Now;
    public bool Silent=>!running;
    public float swelling;
    public Action<int,int,float> Pulse;
    double start,elapsed,entryAt,trackTime,position;
    double Clock=>AudioSettings.dspTime;
    int next,pipeCursor,trapCursor,concertCursor,subdivision,releaseCue,trapsPlayed;
    float harpAir,pipeAir;
    bool clearing,final,virtualFrame;
    public double ConcertPosition=>position;
    public double ToEntry=>entryAt-elapsed;
    public double BeatPosition=>(elapsed-origin)/(step*4);
    double AriaPos=>position+recordingMap.Seconds(0);
    // Phase already extrapolates beat 55 at its measured final interval.
    // Continue that same phase through the handoff and the sparse coda cues.
    public float DancePhase=>(float)(Math.PI*recordingMap.Phase(AriaPos));
    float Mix(int ch)=>ch switch{0=>mix.water,1=>mix.strings,2=>mix.pipes,3=>mix.rhythm,4=>mix.violets,5=>mix.finale,_=>.85f};
    static T Asset<T>(string name) where T:UnityEngine.Object{
        var asset=Resources.Load<T>("Ensemble/"+name);
        if(!asset)throw new InvalidOperationException("Missing ensemble asset "+name);
        return asset;
    }
    public RainAudio(GardenWorld world,AudioClip[] clips,TextAsset sheet,Levels levels){
        w=world;mix=levels;
        score=JsonUtility.FromJson<RainScore>(sheet.text);
        recordingMap=JsonUtility.FromJson<AriaMap>(Asset<TextAsset>("AriaMap").text);
        codaMap=JsonUtility.FromJson<AriaMap>(Asset<TextAsset>("River/CodaMap").text);
        if(codaMap.rate!=RiverMixer.Rate||codaMap.length!=RiverMixer.CodaFrames||
           codaMap.envelope.Length*1200<codaMap.length||codaMap.parts.Length!=codaMap.beats.Length||
           codaMap.beats.Length==0||codaMap.Seconds(0)<CodaHandoff-CodaStart)
            throw new InvalidOperationException("Coda envelope or plant cues do not match the concert");
        foreach(var c in clips)bank.Add(c.name,c);
        foreach(string name in new[]{"wet_thread","wet_jar","wet_bell","wet_treble"})
            bank.Add(name,Asset<AudioClip>(name));
        bank.Add("puff",Asset<AudioClip>("River/puff"));
        // The mapping spans almost two octaves below the recorded pipe.
        // Limit its articulation even at the lowest pitch so a quick series
        // of lifts cannot leave six sustained notes across the next chord.
        var pipe=bank["pipe"];
        int count=RoundToInt(.45f*pipe.frequency);
        var attack=new float[count];
        if(pipe.channels!=1||!pipe.GetData(attack,0))throw new InvalidOperationException("Invalid pipe sample");
        for(int j=0;j<count;j++){
            float u=j/(float)(count-1);
            attack[j]*=SmoothStep(0,1,u/.024f)*SmoothStep(1,0,(u-.24f)/.76f);
        }
        pipeAttack=AudioClip.Create("Pipe attack",count,1,pipe.frequency,false);
        pipeAttack.SetData(attack,0);bank.Add("pipeAttack",pipeAttack);
        sourceRoot=new GameObject("音乐  ·  世界声源");
        AudioSource New(string label,AudioClip clip=null,bool loop=false,float spatial=0){
            var o=new GameObject(label);o.transform.SetParent(sourceRoot.transform,false);
            var a=o.AddComponent<AudioSource>();a.playOnAwake=false;a.loop=loop;a.dopplerLevel=0;
            a.rolloffMode=AudioRolloffMode.Logarithmic;a.minDistance=1.45f;a.maxDistance=12;
            a.spatialBlend=spatial;a.spread=32;a.volume=0;a.clip=clip;return a;
        }
        air=New("温室雨声",Asset<AudioClip>("loop_forest"),true);
        taut=New("绷丝",Asset<AudioClip>("loop_taut"),true,.64f);
        for(int i=0;i<Count;i++)pool[i]=New("共鸣 "+i,null,false,.68f);
        if(bank["aria"].frequency!=recordingMap.rate||bank["aria"].samples!=recordingMap.length)
            throw new InvalidOperationException("Aria recording does not match its beat map");
        river=sourceRoot.AddComponent<RiverMixer>();
        river.Initialize(bank["aria"],recordingMap.beats[0]);
    }
    public void Dispose(){
        Pulse=null;river.current=null;
        if(pipeAttack)UnityEngine.Object.Destroy(pipeAttack);
        if(sourceRoot)UnityEngine.Object.Destroy(sourceRoot);
    }
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
    internal int concertReplyMask,concertReplyCount,liveConcertReplies;
    internal double maxConcertReplyWaitMs;
#endif
#if UNITY_EDITOR
    internal int stringContactCount;
    internal float layerAccentPeak,layerAccentNow,layerBedMinimum;
    public int pluckSamples,trebleStarts,scheduledNotes,sampleReads;
    public void ProbeWind(int i){
        HarpWind(.76f);
        Petal(i%6,.82f);
        Blow(i%6,.94f);
        Pluck(i%3);
    }
    public float pipeGain;
    public float AriaGain=>RiverMixer.RecordingGain*take.levels[5];
    public double maxGridMs,maxAriaMs;
    public int Layer(int part)=>layers[part];
    public long EntryFrame=>take.origin+take.entry;
    public long OriginFrame=>take.origin;
    public int PlayingStems{
        get{
            if(take.rendered<=0)return 0;
            int count=0;
            for(int i=0;i<5;i++)if(take.gain[RiverMixer.Rank[i]]>.001f)count++;
            return count;
        }
    }
    public int AriaFrame=>(int)(take.rendered-take.entry);
    public readonly int[,] loops=new int[5,8];
    public bool Stretching=>taut.volume>.001f;
    bool simulate;
    public void Simulate(float dt){simulate=true;}
#endif
    public void Reset(){
        foreach(var a in pool)a.Stop();
        Array.Clear(ends,0,Count);Array.Clear(meter,0,6);Array.Clear(hits,0,6);
        Array.Clear(accentPower,0,AccentCount);accentCursor=0;
        Array.Fill(entered,double.NegativeInfinity);
        answerAt=double.PositiveInfinity;
        Array.Clear(focus,0,5);Array.Fill(lastNote,-100d);
        waterMask=stringMask=pipeMask=violetMask=rhythmLevel=trapMask=entries=0;
        pipeCursor=trapCursor=next=concertCursor=subdivision=releaseCue=trapsPlayed=0;
        for(int i=0;i<6;i++)bellOrder[i]=i;
        swelling=harpAir=pipeAir=0;
        clearing=final=virtualFrame=false;
        river.current=null;
        take=new RiverMixer.Take();
        Array.Clear(layers,0,5);running=false;
        foreach(var a in new[]{air,taut}){a.Stop();a.volume=0;a.Play();}
        start=Clock;entryAt=elapsed=origin=position=trackTime=Now=0;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        concertReplyMask=concertReplyCount=liveConcertReplies=0;maxConcertReplyWaitMs=0;
#endif
#if UNITY_EDITOR
        stringContactCount=0;layerAccentPeak=layerBedMinimum=layerAccentNow=1;
        simulate=false;pluckSamples=trebleStarts=scheduledNotes=sampleReads=0;pipeGain=0;
        maxGridMs=maxAriaMs=0;Array.Clear(loops,0,loops.Length);
#endif
    }
    void StartClock(){
        if(running)return;
        running=true;
        take.origin=(long)Math.Round((start+elapsed+.065)*RiverMixer.Rate);
        origin=take.origin/(double)RiverMixer.Rate-start;
        Now=(float)(trackTime=elapsed-origin);
        for(int i=0;i<6;i++)take.levels[i]=Mix(i);
        if(!virtualFrame)river.current=take;
    }
    public void SetLayer(int part,int count){
        StartClock();
        // Bulk unlocks are rehearsal presets. The fourth harp state is a sweep,
        // not another string. Only a genuinely new stem receives an accent.
        int voice=RiverMixer.Rank[part]+count-1;
        if(count==layers[part]+1&&voice<RiverMixer.Rank[part+1]&&Mix(part)>0){
            entered[voice]=elapsed;
            // A dry, unpitched contact at the knot while the pitched response
            // waits for the grid. Replaying the string never repeats this tick.
            if(part==1&&Play(1,"pluck",w.Silk(count-1,.5f),.36f,1,0)){
#if UNITY_EDITOR
                stringContactCount++;
#endif
            }
        }
        layers[part]=Max(count,layers[part]);
        AnnouncePart(part);
    }
    // Ranks unlock in landing order even when visitors start on the far right.
    public void Bloom(int flower,int rank){
        bellOrder[rank-1]=flower;
        SetLayer(4,rank);
    }
    public void ClearRain(){
        if(clearing||final)return;
        StartClock();
        clearing=true;
        // Reserve one complete bar for all eight attacks. The five families
        // keep their original indices until the shared downbeat, including wraps.
        double clock=virtualFrame?elapsed:Math.Max(elapsed,Clock-start);
        long currentFrame=(long)Math.Round((clock-origin)*RiverMixer.Rate);
        long barNumber=currentFrame<0?1:currentFrame/RiverMixer.Bar+2;
        long frame=barNumber*RiverMixer.Bar;
        entryAt=origin+frame/(double)RiverMixer.Rate;
        System.Threading.Interlocked.Exchange(ref take.entry,frame);
    }
    public void EndRain(float at=Entry){
        if(final)return;
        final=true;
        if(!clearing){
            // Staff rehearsal and the motion test may enter directly.
            running=true;
            take=new RiverMixer.Take{solo=true,entry=0,trapMask=255,secondJaw=1};
            take.origin=(long)Math.Round((start+elapsed+Entry-at)*RiverMixer.Rate);
            entryAt=origin=take.origin/(double)RiverMixer.Rate-start;
            for(int i=0;i<6;i++)take.levels[i]=Mix(i);
            for(int i=0;i<5;i++)
                for(int j=RiverMixer.Rank[i];j<RiverMixer.Rank[i+1];j++)take.gain[j]=take.target[j]=Mix(i);
            if(!virtualFrame)river.current=take;
        }
        // A seek skips earlier cues without counting them. A late first frame
        // after the fill must still deliver the downbeat to the plants.
        if(at>Entry){
            while(concertCursor<ConcertEvents&&EventTime(concertCursor)<at-Entry)concertCursor++;
            while(subdivision<recordingMap.beats.Length*4&&SubTime(subdivision)<at-Entry)subdivision++;
            while(releaseCue<ReleaseTimes.Length&&ReleaseTimes[releaseCue]<at-Entry)releaseCue++;
        }
        UpdateConcert(0);
        Now=(float)trackTime;
    }
    void UpdateConcert(float dt){
        position=elapsed-entryAt;
        trackTime=Entry+position;
        bool coda=position>=CodaHandoff;
        var envelope=coda?codaMap.envelope:recordingMap.envelope;
        double local=coda?position-CodaStart:AriaPos;
        int f=Clamp((int)(local*40),0,envelope.Length-1);
        // Sample before the dancer is posed, on the same frame as DancePhase.
        swelling=dt>0?Lerp(swelling,envelope[f],1-Exp(-21.68f*dt)):envelope[f];
    }
    public void BeginFrame(float dt){
        virtualFrame=false;
#if UNITY_EDITOR
        virtualFrame=simulate;simulate=false;
#endif
        elapsed=virtualFrame?elapsed+dt:Clock-start;
        trackTime=running?elapsed-origin:0;
        if(final){
            UpdateConcert(dt);
#if UNITY_EDITOR
            if(!virtualFrame&&take.rendered>take.entry){
                sampleReads=take.reads;
                maxAriaMs=Math.Max(maxAriaMs,1000*Math.Abs(AriaFrame/(double)RiverMixer.Rate-position));
            }
#endif
        }
        Now=(float)trackTime;
        for(int i=0;i<5;i++)focus[i]=MoveTowards(focus[i],0,dt*.67f);
        for(int i=0;i<meter.Length;i++)meter[i]*=Exp(-4.2f*dt);
        harpAir=MoveTowards(harpAir,0,dt*2);
        pipeAir=MoveTowards(pipeAir,0,dt*2);
    }
    public void AnnouncePart(int part){focus[part]=1;}
    public float GridAfter(float earliest,int steps=1){
        double period=steps*step;
        return (float)(Math.Ceiling(earliest/period-1e-6)*period);
    }
    void Mark(int part,int plant,float power,bool loop=false){
        if(Mix(part)<=0)return;
        meter[part]=Max(meter[part],power);hits[part]++;
        if(part<5)Pulse?.Invoke(part,plant,power);
#if UNITY_EDITOR
        if(loop&&part<5)loops[part,plant]++;
#endif
    }
    bool Play(int ch,string which,V loc,float amp,float pitch,double dsp){
        if(amp<=0||Mix(ch)<=0)return false;
#if UNITY_EDITOR
        if(which=="wet_treble"&&ch==4)trebleStarts++;
        if(which=="pluck")pluckSamples++;
#endif
        if(virtualFrame)return true;
        double clock=Clock;
        int i=0;
        while(i<Count&&ends[i]>clock)i++;
        if(i==Count)return false; // Never steal a sounding note, especially during a dense sweep.
        var a=pool[i];
        a.Stop();a.clip=bank[which];a.pitch=pitch;a.transform.position=loc;
        a.volume=Clamp01(amp*Mix(ch));
        // An unusually late frame drops a musical grace note. Never convert a
        // missed musical deadline into a free-running attack.
        if(dsp>clock)a.PlayScheduled(dsp);
        else if(which.StartsWith("wet_",StringComparison.Ordinal))return false;
        else a.Play();
        double onset=Math.Max(dsp,clock);
        ends[i]=onset+a.clip.length/pitch;
        // Only a voice that actually started or was scheduled can move the
        // rain. Anchor to its audible onset, which may be a later grid point.
        accents[accentCursor]=onset;
        accentPower[accentCursor]=Clamp01(amp*Mix(ch)*5.5f);
        accentCursor=(accentCursor+1)%AccentCount;
        return true;
    }
    void Bell(int ch,string sample,int key,int pitch,V point,float level,double dsp){
        Play(ch,sample,point,level,Pow(2,(pitch-key+recordingMap.cents*.01f)/12),dsp);
    }
    void Adorn(int ch,int voice,V point,float gain,float wait=0,int octave=0,int grid=1){
        if(final||clearing||!running)return;
        // Leave a mixer buffer for live input. The sweep may have already
        // selected a grid point, so floating-point jitter must not defer it.
        double at=trackTime+Math.Max(wait,.044f);
        double length=step*grid;
        long slot=Math.Max(0,(long)Math.Ceiling((at-.0001)/length))*grid;
        double due=slot*step;
        if(ch!=2&&ch!=4&&due-lastNote[ch]<step*.95)return;
        lastNote[ch]=due;
        int chord=(int)((slot/16)%8);
        int pitch=ch==2?PipeRoots[chord]+PipeIntervals[voice]-(chord==1&&voice==2?1:0):
            score.bars[11+chord].pitch[voice]+octave;
        double dsp=(take.origin+Math.Round(due*RiverMixer.Rate))/RiverMixer.Rate;
        var (sample,key)=ch switch{0=>("wet_jar",48),4=>("wet_treble",72),2=>("pipeAttack",64),_=>("wet_thread",60)};
        Bell(ch,sample,key,pitch,point,gain,dsp);
#if UNITY_EDITOR
        scheduledNotes++;
        double frame=dsp*RiverMixer.Rate-take.origin;
        maxGridMs=Math.Max(maxGridMs,Math.Abs(Math.Round(frame)-slot*step*RiverMixer.Rate)*1000/RiverMixer.Rate);
#endif
    }
    public void Brush(V p,float amount=.52f,float pitch=1)=>Play(6,"touch",p,.38f*amount,pitch,0);
    public void Miss(V p)=>Play(6,"drip",p,.079f,.79f,0);
    public void GuideBell(V p)=>Adorn(1,3,p,.17f,0,0,2);
    public void Tension(V p,float fraction,float dt){
        if(fraction>=0){
            taut.transform.position=p;
            taut.pitch=Lerp(taut.pitch,Lerp(.73f,1.38f,fraction),1-Exp(-dt*13));
        }
        taut.volume=MoveTowards(taut.volume,fraction<0?0:mix.strings*Lerp(.043f,.14f,fraction),dt*2.6f);
    }
    public void Petal(int i,float power=1,float wait=0){
        AnnouncePart(4);
        Adorn(4,2+i%3,w.petals[i].position,.21f*power,wait,12);
    }
    public void HarpWind(float power){
        harpAir=Clamp01(power);
        if(harpAir>.16f){
            int index=(int)Math.Floor(trackTime/(step*4)+.5)%3;
            Adorn(1,2+index,w.Silk(index,.5f),harpAir*.088f,0,12,4);
        }
    }
    public void Breeze(V p,float strength){pipeAir=Clamp01(strength);}
    public void Drop(int i,float amp=1,bool wet=true,float wait=0){
        V p=w.lips[i].position;
        if(wet)Play(0,i==0?"waterL":"waterR",p,.52f*amp,1,Clock+wait);
        Adorn(0,i,p,amp*.39f,wait);
    }
    public void Pluck(int i,float amp=1,float wait=0,bool hand=true){
        Adorn(1,2+i,w.Silk(i,.5f),.29f*amp,wait);
    }
    public void Blow(int i,float amp=1,bool hand=true,float wait=0){
        if(wait<=0)Play(2,"puff",w.mouths[i].position,.47f*amp,.89f+.061f*i,0);
        Adorn(2,i,w.mouths[i].position,.24f*amp,wait);
    }
    public void Snap(int i,bool echo=false,float wait=0,float gain=1){
        Adorn(3,2+i%3,w.AtTrap(i),gain*.115f,wait);
        Play(3,"leaf",w.AtTrap(i),gain*.34f,.91f+.023f*i,Clock+wait);
        Play(3,"clap",w.AtTrap(i),gain*.24f,.87f+.031f*i,Clock+wait);
    }
    public void ConcertFanfare(){for(int i=0;i<5;i++)focus[i]=1;}
    public void AnswerConductor(int invitation,bool right){
        if(!final||mix.finale<=0)return;
        // Use the take's measured subdivisions, including its local rubato.
        // Leave enough DSP lead for the same spatial pool used in exploration.
        double now=virtualFrame?position:Math.Max(position,Clock-start-entryAt);
        int tick=subdivision,limit=recordingMap.beats.Length*4;
        while(tick<limit&&SubTime(tick)<now+.044)tick++;
        if(tick==limit)return;
        double when=SubTime(tick),dsp=start+entryAt+when;
        bool accepted;
        switch(invitation){
            case 0:
                answerFamily=0;answerPlant=0;
                accepted=Play(0,"waterL",w.lips[0].position,.52f*mix.finale,1,dsp);
                break;
            case 1:
                answerFamily=2;answerPlant=right?4:1;
                accepted=Play(2,"puff",w.mouths[answerPlant].position,.36f*mix.finale,.89f+.061f*answerPlant,dsp);
                break;
            case 2:
                answerFamily=3;answerPlant=right?4:3;
                V jaw=w.AtTrap(answerPlant);
                accepted=Play(3,"leaf",jaw,.23f*mix.finale,.91f+.023f*answerPlant,dsp);
                accepted|=Play(3,"clap",jaw,.16f*mix.finale,.87f+.031f*answerPlant,dsp);
                break;
            default:return;
        }
        if(!accepted)return;
        // The invitation windows are several seconds apart. One pending pulse
        // is enough, and it follows the audible cue without adding a score beat.
        answerAt=when;
#if UNITY_EDITOR || UNITY_STANDALONE_WIN
        concertReplyMask|=1<<invitation;concertReplyCount++;
        if(!virtualFrame)liveConcertReplies++;
        maxConcertReplyWaitMs=Math.Max(maxConcertReplyWaitMs,1000*(when-now));
#endif
    }
    static int Rotate(int mask,ref int cursor,int count){
        for(int j=0;j<count;j++){
            int i=cursor;cursor=(cursor+1)%count;
            if((mask&(1<<i))!=0)return i;
        }
        return -1;
    }
    void Explore(){
        take.trapMask=trapMask;
        // Feature the new stem for the first beat, then smoothly return by
        // the second. Rapid arrivals share one boost instead of stacking it.
        float strongest=0,total=0;
        for(int j=0;j<accent.Length;j++){
            float age=(float)((elapsed-entered[j])/Beat);
            float a=age>=2?0:SmoothStep(1,0,age-1);
            accent[j]=a;total+=a;strongest=Max(strongest,a);
        }
        float bed=1-.10f*strongest,featured=1+.24f/Max(1,total);
#if UNITY_EDITOR
        layerAccentNow=1+(featured-1)*strongest;
        layerAccentPeak=Max(layerAccentPeak,layerAccentNow);
#endif
        for(int i=0;i<5;i++){
            float level=i==1?(layers[1]>=4?1+.22f*harpAir:.68f):i==2?1+.15f*pipeAir:1;
            float rest=bed*(1+.10f*focus[i]*(1-strongest));
            for(int j=RiverMixer.Rank[i];j<RiverMixer.Rank[i+1];j++){
                if(j-RiverMixer.Rank[i]>=layers[i]){take.target[j]=0;continue;}
                float scale=Lerp(rest,featured,accent[j]);
                take.target[j]=Mix(i)*level*scale;
#if UNITY_EDITOR
                layerBedMinimum=Min(layerBedMinimum,scale);
#endif
            }
        }
#if UNITY_EDITOR
        pipeGain=take.target[5];
#endif
        int current=(int)Math.Floor(trackTime/step);
        next=Max(next,current-1);
        for(;next<=current;next++){
            int slot=next%16;
            int jar=slot%8==0?0:1;
            if(slot%4==0&&(waterMask&(1<<jar))!=0)Mark(0,jar,.5f,true);
            int strand=(slot%8) switch{2 or 5=>0,3 or 6=>1,_=>2};
            if(layers[1]>strand)Mark(1,strand,.31f+.54f*harpAir,true);
            if(pipeMask!=0&&slot%8==0)Mark(2,Rotate(pipeMask,ref pipeCursor,6),.56f,true);
            if(trapMask!=0&&slot%(rhythmLevel==1?8:rhythmLevel==2?4:2)==0&&(trapMask!=8||slot==0))Mark(3,Rotate(trapMask,ref trapCursor,8),.58f,true);
            int violet=Array.IndexOf(Answers,slot);
            if(violet>=0&&violet<layers[4])Mark(4,bellOrder[violet],.52f,true);
        }
    }
    double EventTime(int i)=>i<recordingMap.beats.Length?
        (recordingMap.beats[i]-recordingMap.beats[0])/(double)RiverMixer.Rate:
        CodaStart+codaMap.Seconds(i-recordingMap.beats.Length);
    // Subdivide the measured intervals, never an averaged tempo. Beat 23
    // releases at the edit, leaving the held chord free of extra attacks.
    double SubTime(int tick){
        int beat=tick>>2;
        int a=recordingMap.beats[beat];
        int b=beat==23?recordingMap.restBegin:beat+1<recordingMap.beats.Length?
            recordingMap.beats[beat+1]:recordingMap.beats[0]+2436000;
        return Math.Round(a-recordingMap.beats[0]+(tick&3)*(b-a)*.25)/RiverMixer.Rate;
    }
    static readonly double[] ReleaseTimes={50,50.54,50.98,51.46,52.06};
    void PlaySubdivision(int tick){
        int beat=tick>>2,slot=tick&15;
        bool high=position>=38&&position<44;
        float breath=high?1:beat<24?.85f:.62f+.17f*swelling;
        if((tick&3)==0){
            Mark(0,beat%2,breath*(slot==0?1:.77f));
            Mark(2,beat%6,breath*.91f);
            if((beat&1)==0)Mark(2,(beat+3)%6,breath*.73f);
        }
        int strand=(slot%8) switch{2 or 5=>0,3 or 6=>1,_=>2};
        Mark(1,strand,breath*(.61f+.14f*swelling));
        if((tick&3)==0||((tick&3)==2&&(beat<24||high)))
            Mark(3,trapsPlayed++%8,breath*((tick&3)==0?1:.81f));
        int bell=Array.IndexOf(Answers,slot);
        if(bell>=0)Mark(4,bell,breath*.85f);
    }
    void Finale(){
        meter[5]=swelling;
        if(position>=answerAt){
            Mark(answerFamily,answerPlant,1);
            answerAt=double.PositiveInfinity;
        }
        while(subdivision<recordingMap.beats.Length*4&&SubTime(subdivision)<=position+1e-9)
            PlaySubdivision(subdivision++);
        // Let the final chord breathe as the dancer bows. The remaining
        // impulses are individual hits from the rendered tail.
        while(releaseCue<ReleaseTimes.Length&&ReleaseTimes[releaseCue]<=position+1e-9){
            int i=releaseCue++;
            switch(i){
                case 0: Mark(2,0,.59f);Mark(2,2,.48f);Mark(2,3,.44f);break;
                case 1: Mark(0,1,.59f);break;
                case 2: Mark(3,trapsPlayed++%8,.5f);break;
                case 3: Mark(1,0,.48f);Mark(1,1,.39f);break;
                case 4: Mark(4,5,.44f);break;
            }
        }
        while(concertCursor<ConcertEvents&&EventTime(concertCursor)<=position+1e-9){
            int cue=concertCursor++-recordingMap.beats.Length;
            if(cue>=0){
                int part=codaMap.parts[cue];
                int plant=part switch{0=>cue==codaMap.beats.Length-1?0:cue%2,1=>cue%3,3=>trapsPlayed++%8,_=>cue%6};
                Mark(part,plant,.22f+.25f*swelling);
            }
            Mark(5,0,swelling);
            entries++;
        }
    }
    float RainFocus(double clock){
        // Smooth the ambient bed, never the plant signal. Overlapping swipes
        // share the strongest contour so the rain cannot pump or vanish.
        float depth=0;
        for(int i=0;i<AccentCount;i++){
            if(accentPower[i]<=depth)continue;
            float age=(float)(clock-accents[i]);
            if(age<=-.032f||age>=.76f)continue;
            float contour=SmoothStep(0,1,(age+.032f)/.082f)*SmoothStep(1,0,(age-.17f)/.59f);
            depth=Max(depth,accentPower[i]*contour);
        }
        return 1-depth*mix.rainDucking;
    }
    public void Tick(bool started,float rainfall){
        float end=final?1-InverseLerp(LastDrop,End,Now):1;
        float rainGain=started?.46f*rainfall:.12f;
        if(started&&running&&rainGain>0&&mix.rainDucking>0)rainGain*=RainFocus(Clock);
        air.volume=mix.rain*rainGain*end;
        if(!started||!running)return;
        for(int i=0;i<6;i++)take.levels[i]=Mix(i);
        if(final)Finale();else Explore();
    }
}
}
