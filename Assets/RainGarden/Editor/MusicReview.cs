using System;
using UnityEngine;
using System.IO;
using System.Security.Cryptography;
using static UnityEngine.Mathf;
namespace Ningbo.Rain.Editor {
internal static class MusicReview {
    const int Rate=48000, Bar=169412, Loop=Bar*8, Length=2760000;
    const int Coda=2400000, Drop=2664000;
    static float[] loop,finale,fill;
    static void Require(bool ok,string message){
        if(!ok)throw new InvalidOperationException("MUSIC_FAIL "+message);
    }
    public static void Assets(RainGarden garden){
        var m=garden.RecordingMap;
        var aria=Array.Find(garden.recordings,c=>c.name=="aria");
        string file=UnityEditor.AssetDatabase.GetAssetPath(aria);
        using(var sha=SHA256.Create())using(var source=File.OpenRead(file)){
            var hash=BitConverter.ToString(sha.ComputeHash(source)).Replace("-","").ToLowerInvariant();
            Require(m.sourceSHA256==hash&&hash=="84804a65c3135e1a125bbeac0cb59af8543701e7993232ea49c58886e4cbf1a4",
                "beat map and source identity");
        }
        Require(m.beats.Length==56&&m.measured>=48&&m.barSource.Length*4==m.beats.Length&&
            m.beats[0]==16485&&m.beats[4]-m.beats[0]==169275&&m.beats[24]==1081392&&
            m.restBegin==1030641&&m.restEnd==1075968&&m.barSource[0]==11&&m.barSource[1]==12,"beat map coverage");
        for(int i=0;i<m.beats.Length;i++){
            Require(m.beats[i]>=0&&m.beats[i]<m.length&&
                (i==0||m.beats[i]>m.beats[i-1])&&Abs((float)m.Phase(m.Seconds(i))-i)<.0001f,
                "non-monotone beat "+i);
            Require(m.beats[i]<m.restBegin||m.beats[i]>m.restEnd,"note in rest");
        }
        var tail=garden.CodaMap;
        Require(tail.rate==Rate&&tail.length==Length-Coda&&tail.envelope.Length==300&&
            tail.beats.Length>0&&tail.beats[tail.beats.Length-1]+Coda==Drop,"coda and last drop");
        for(int i=0;i<tail.beats.Length;i++)Require(tail.beats[i]>=120000&&
            (i==0||tail.beats[i]>tail.beats[i-1])&&tail.parts[i]>=0&&tail.parts[i]<5,"coda cue "+i);

        // Build an independent reference from imported stereo samples, never the live mixer buffers.
        float seam=0;
        float[] Read(string name,int frames,AudioClip supplied=null){
            var clip=supplied?supplied:Resources.Load<AudioClip>("Ensemble/River/"+name);
            Require(clip&&clip.channels==2&&clip.frequency==Rate&&clip.samples==frames&&
                clip.loadType==AudioClipLoadType.DecompressOnLoad,"stereo PCM "+name);
            var data=new float[frames*2];
            Require(clip.GetData(data,0),"read "+name);
            float high=0;
            foreach(float value in data)high=Max(high,Abs(value));
            Require(high>.01f&&high<.89125f,"source level "+name);
            if(frames==Loop)for(int k=0;k<2;k++)seam=Max(seam,Abs(data[k]-data[data.Length-2+k]));
            if(!supplied)Resources.UnloadAsset(clip);
            return data;
        }
        var levels=garden.levels;
        float[] gain={levels.water,levels.strings,levels.pipes,levels.rhythm,levels.violets};
        string[] names={"water","harp","pipes","traps","violets"};
        loop=new float[Loop*2];finale=new float[Length*2];
        int[] ranks={2,3,6,3,6};
        for(int i=0;i<5;i++)for(int rank=1;rank<=ranks[i];rank++){
            var data=Read(names[i]+rank,Loop);
            for(int k=0;k<loop.Length;k++)loop[k]+=data[k]*gain[i];
        }
        var original=Read("aria",2551680,aria);
        fill=Read("fill",Bar+Rate);
        var plants=Read("concert_plants",Length);
        int end=original.Length/2-m.beats[0];
        Require(end==2535195&&plants[^1]==0&&plants[^2]==0,"source duration and release at 57.5");
        for(int i=0;i<Length;i++){
            float concert=.90f*levels.finale*SmoothStep(0,1,i/576f)*SmoothStep(1,0,(i-2486400)/48795f);
            for(int ear=0;ear<2;ear++){
                int k=2*i+ear,source=k+2*m.beats[0];
                float value=plants[k]*levels.finale;
                if(i<end)value+=original[source]*concert;
                if(i<Rate)value+=fill[k+2*Bar]*levels.rhythm;
                finale[k]=value;
            }
        }
        float peak=0;
        foreach(float v in loop)peak=Max(peak,Abs(v));
        foreach(float v in finale)peak=Max(peak,Abs(v));
        Require(seam<=1/32768f&&peak>.2f&&peak<.89125f,"loop boundary or sum");
        Debug.Log($"STEM_PCM_PASS families=5 ranks=20 finale=aria+concert_plants frames={Length} seamLSB={32768*seam} peakDB={20*Log10(peak):F3} originalSHA256={m.sourceSHA256}");
    }
    static void Wave(string name,float[] pcm,int from,int count){
        using var file=new BinaryWriter(File.Create("work/Review/"+name+".wav"));
        void Text(string s)=>file.Write(System.Text.Encoding.ASCII.GetBytes(s));
        Text("RIFF");file.Write(36+count*4);Text("WAVEfmt ");file.Write(16);
        file.Write((short)1);file.Write((short)2);file.Write(48000);file.Write(192000);
        file.Write((short)4);file.Write((short)16);Text("data");file.Write(count*4);
        float peak=0;
        for(int k=from*2;k<(from+count)*2;k++){
            peak=Max(peak,Abs(pcm[k]));
            file.Write((short)Math.Round(pcm[k]*32768));
        }
        Debug.Log($"WAVE_CAPTURE {name} stereo PCM16 48000Hz frames={count} peakDBFS={20*Log10(peak):F3}");
    }
    public static void Compare(RainGarden garden,float[] output,int rate,int entry,int origin,int total){
        var map=garden.RecordingMap;
        var cues=garden.CodaMap;
        Require(rate==Rate&&entry-origin>=Loop+24000,"48 kHz and complete loop");
        double Match(float[] pcm,int at,int captured,int count,int stride){
            double xy=0,xx=0,yy=0;
            for(int i=0;i<count;i+=stride)for(int ear=0;ear<2;ear++){
                double a=output[2*(captured+i)+ear],b=pcm[2*(at+i)+ear];
                xy+=a*b;xx+=a*a;yy+=b*b;
            }
            return xy/Math.Sqrt(Math.Max(1e-20,xx*yy));
        }
        // Find a single fixed output delay on the common take and keep it for all checks.
        int delay=0;double best=-2;
        for(int j=-4096;j<=4096;j++){
            double q=Match(finale,8*Rate,entry+8*Rate+j,8192,31);
            if(q>best){best=q;delay=j;}
        }
        entry+=delay;origin+=delay;
        Debug.Log($"AUDIO_ALIGNMENT peakCorrelation={best:F6} latencyFrames={delay} available={total-entry} cursorReads={garden.AriaReads}");
        Require(best>.999&&entry+Length<=total&&garden.AriaReads>500,"listener correlation and whole take");
        int worst=0;double min=1;
        (int,double) Offset(float[] reference,int at,int capture,int count){
            double bestCorr=-1;int shift=0;
            for(int j=-64;j<=64;j++){
                double c=Match(reference,at,capture+j,count,5);
                if(c>bestCorr){shift=j;bestCorr=c;}
            }
            return (shift,bestCorr);
        }
        for(int k=-1;k<=1;k++){
            int from=k<0?Loop-12000:k*12000;
            var (shift,c)=Offset(loop,from,origin+Loop+12000*k,12000);
            Require(shift==0&&c>.999,"loop wrap shifted "+k+" corr="+c);
        }
        Debug.Log("STEM_WRAP_PASS frames="+Loop+" relativeShift=0");
        using(var csv=new StreamWriter("work/Review/MixerBeatOffsets.csv")){
            csv.WriteLine("quarter,frame,latency_frames,drift_frames,correlation,source");
            for(int i=0;i<garden.ConcertEvents;i++){
                int cue=i-map.beats.Length;
                int frame=cue<0?map.beats[i]-map.beats[0]:Coda+cues.beats[cue];
                var (shift,c)=Offset(finale,frame,entry+frame,16000);
                worst=Max(worst,Abs(shift));min=Math.Min(c,min);
                string source=cue<0?"aria":"coda";
                csv.WriteLine(FormattableString.Invariant($"{i+1},{frame},{delay},{shift},{c:F8},{source}"));
            }
        }
        Debug.Log($"MIXER_SYNC recordingBeats={map.beats.Length} codaCues={cues.beats.Length} latencyFrames={delay} maxDriftFrames={worst} minCorrelation={min:F6}");
        Require(worst==0&&min>.999,"event drift or mismatch");
        int quiet=0,longest=0;
        double bed=0,error=0,power=0,plantError=0,plantPower=0,explore=0,intro=0;
        for(int f=-3*Bar;f<Length;f++){
            int p=entry+f;
            if(Max(Abs(output[2*p]),Abs(output[2*p+1]))>.0001f)quiet=0;
            else longest=Max(longest,++quiet);
            for(int ear=0;ear<2;ear++){
                float value=output[2*p+ear],expected;
                if(f<0){
                    expected=loop[2*((p-origin)%Loop)+ear];
                    if(f>=-960)expected=Lerp(expected,loop[2*(Loop+f)+ear],SmoothStep(0,1,1+f/960f));
                    if(f>=-Bar)expected+=fill[2*(Bar+f)+ear]*garden.levels.rhythm;
                }else expected=finale[2*f+ear];
                double residual=value-expected;
                error+=residual*residual;power+=expected*expected;
                if(f< -Bar)explore+=value*value;
                if(f>=0&&f<10*Rate)intro+=value*value;
                if(f>=2535195){
                    plantError+=residual*residual;plantPower+=expected*expected;
                }
                if(f+map.beats[0]>=map.restBegin&&f+map.beats[0]<map.restEnd)bed+=value*value;
            }
        }
        double delta=10*Math.Log10(intro/(10*Rate)/(explore/(2*Bar)));
        Debug.Log($"ORIGINAL_OVERLAP seconds=52.8165625 bedEnergy={bed:F3} tailError={plantError/plantPower:E3} mixError={error/power:E3} longestQuietFrames={longest} introDeltaDB={delta:F3}");
        Require(delta>=-2&&longest<rate/100,"loss of energy or silent interval "+longest);
        Require(plantPower>1&&plantError/plantPower<1e-8&&error/power<1e-6&&bed>1,"source, edit and complete mix");
        Debug.Log("ORIGINAL_PASS aligned=1 overlap=52.8165625 editFrame="+(map.restBegin-map.beats[0])+" coda=50 lastDropFrame="+Drop);
        Wave("Transition-Aria",output,entry-3*Bar,3*Bar+30*rate);
        Wave("Finale-Aria",output,entry,Length);
        loop=finale=fill=null;
    }
}
}
