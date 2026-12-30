using System;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Record the largest single-frame change as well as cumulative motion.
// A large range alone cannot tell a controlled turn from a wrist flip.
internal sealed class MovementAudit {
    readonly Transform[] bones;
    readonly Quaternion[] prior;
    readonly float[] peak,when;
    readonly Transform[] digits=new Transform[8];
    readonly Transform[] ends=new Transform[4];
    readonly V[] samples=new V[4],velocity=new V[4];
    readonly Transform root;
    readonly V[] tips=new V[8];
    readonly Transform[] eyes=new Transform[2];
    readonly int[] contactFrames=new int[4];
    static readonly float[] contactAt={1.65f,13,15.9241f,51.45f};
    int flights,domeFrames;
    bool high;
    float minDepth=float.PositiveInfinity,ceiling,peakAt,maxLookError;
    readonly Transform terrace;
    readonly RainGarden show;
    readonly V[] upperTotal=new V[2],upperWorst=new V[2],upperTime=new V[2];
    readonly int[,] near=new int[2,3];
    float minHand=10,atHand,minFinger=10,atFinger,peakAcceleration,atPeak,peakTravel,atTravel;
    float peakBone,atBone,curve;
    int poses,peakIndex;
    V oldRoot;
    public MovementAudit(Transform actor,Transform bed){
        terrace=bed;
        root=actor;
        show=actor.GetComponentInParent<RainGarden>(true);
        if(!show)throw new InvalidOperationException("Missing upper-body clearance source");
        var all=root.GetComponentsInChildren<Transform>(true);
        Transform Find(string n)=>Array.Find(all,t=>t.name==n)??throw new InvalidOperationException("Missing "+n);
        var names=new[]{"hips","spine","chest","hair","upper_arm.L","upper_arm.R","lower_arm.L","lower_arm.R",
            "hand.L","hand.R","upper_leg.L","upper_leg.R","lower_leg.L","lower_leg.R","foot.l","foot.r","toes.L","toes.R"};
        bones=Array.ConvertAll(names,Find);
        prior=new Quaternion[bones.Length];peak=new float[bones.Length];when=new float[bones.Length];
        for(int i=0;i<2;i++){
            string side=i==0?".L":".R";
            eyes[i]=Find("eye"+side);
            ends[i]=Find("hand"+side);ends[2+i]=Find("toes"+side);
            int j=0;
            foreach(string digit in new[]{"index","middle","ring","little"})
                digits[4*i+j++]=Find(digit+"_distal"+side+"_end");
        }
    }
    public void Sample(float t,Transform viewer){
        // Compare the same sampled pose immediately before and after the
        // supplementary arm and sleeve rotations. No triangle test is implied.
        for(int pass=0;pass<2;pass++){
            V risk=pass==0?show.UpperRiskBefore:show.UpperRiskAfter;
            upperTotal[pass]+=risk;
            for(int n=0;n<3;n++){
                if(!float.IsFinite(risk[n]))throw new InvalidOperationException("Nonfinite upper-body margin");
                if(risk[n]>.004f)near[pass,n]++;
                if(risk[n]>upperWorst[pass][n]){
                    upperWorst[pass][n]=risk[n];upperTime[pass][n]=t;
                }
            }
        }
        var axis=V.ProjectOnPlane(terrace.position-viewer.position,V.up).normalized;
        float depth=V.Dot(root.position-viewer.position,axis);
        minDepth=Min(depth,minDepth);
        float height=root.position.y-terrace.position.y+.70f;
        if(height>ceiling){ceiling=height;peakAt=t;}
        if(height>2.16f){
            if(t<32||t>44)throw new InvalidOperationException($"MOTION_FAIL mistimed ascent {t}");
            if(!high)flights++;
            high=true;
        }else if(height<2.06f)high=false;
        if(height>=2.26f&&t>=38&&t<=43)domeFrames++;
        for(int i=0;i<contactAt.Length;i++){
            if(Abs(t-contactAt[i])>.24f)continue;
            contactFrames[i]++;
            foreach(var iris in eyes){
                float err=V.Angle(iris.forward,viewer.position-iris.position);
                if(!float.IsFinite(err)||err>1.15f)
                    throw new InvalidOperationException($"MOTION_FAIL {iris.name} gaze error {err:F2} at {t:F3}");
                maxLookError=Max(maxLookError,err);
            }
        }
        for(int i=0;i<bones.Length;i++){
            var current=bones[i].localRotation;
            if(poses>0){
                float d=Quaternion.Angle(prior[i],current);
                if(!float.IsFinite(d))throw new InvalidOperationException($"Invalid joint {bones[i].name} at {t}");
                if(d>peak[i]){peak[i]=d;when[i]=t;}
                if(d>peakBone){peakBone=d;atBone=t;peakIndex=i;}
            }
            prior[i]=current;
        }
        for(int i=0;i<digits.Length;i++)tips[i]=root.InverseTransformPoint(digits[i].position);
        for(int j=0;j<4;j++)for(int k=4;k<8;k++){
            var d=V.Distance(tips[j],tips[k]);
            if(d<minFinger){minFinger=d;atFinger=t;}
        }
        for(int i=0;i<ends.Length;i++){
            var p=root.InverseTransformPoint(ends[i].position);
            var speed=(p-samples[i])*72;
            var acc=((speed-velocity[i])*72).magnitude;
            if(poses>=2){
                if(acc>peakAcceleration){peakAcceleration=acc;atPeak=t;}
                curve+=acc*acc;
            }
            velocity[i]=speed;samples[i]=p;
        }
        float handGap=V.Distance(samples[0],samples[1]);
        if(handGap<minHand){minHand=handGap;atHand=t;}
        float travel=V.Distance(oldRoot,root.position);
        if(poses>0&&travel>peakTravel){peakTravel=travel;atTravel=t;}
        oldRoot=root.position;poses++;
    }
    public void Report(){
        for(int n=0;n<3;n++){
            string part=n==0?"body":n==1?"hair":"wing";
            Debug.Log($"UPPER_MARGIN_PROXY part={part} sampled={poses} before/after nearOver4mm={near[0,n]}/{near[1,n]} "+
                $"meanRigMm={1000*upperTotal[0][n]/Max(1,poses):F3}/{1000*upperTotal[1][n]/Max(1,poses):F3} "+
                $"peakRigMm={1000*upperWorst[0][n]:F2}@{upperTime[0][n]:F3}/{1000*upperWorst[1][n]:F2}@{upperTime[1][n]:F3}");
        }
        Debug.Log($"SYLPH_ROUTE nearDepth={minDepth:F3} flights={flights} ceiling={ceiling:F3} peakSec={peakAt:F3} domeFrames={domeFrames} gaze={string.Join("/",contactFrames)} maxError={maxLookError:F3}");
        if(minDepth<.72f||flights!=1||domeFrames<72||ceiling>2.41f||peakAt<38||peakAt>43||Array.Exists(contactFrames,n=>n<31))
            throw new InvalidOperationException("MOTION_FAIL check forward flight, dome hover and binocular gaze samples");
        for(int i=0;i<bones.Length;i++)
            if(peak[i]>.8f)Debug.Log($"MOTION_PEAK {bones[i].name} degreesPerFrame={peak[i]:F3} t={when[i]:F3}");
        Debug.Log($"MOTION_AUDIT frames={poses} minHand={minHand:F4}@{atHand:F3} minTips={minFinger:F4}@{atFinger:F3} maxAngle={peakBone:F3}({bones[peakIndex].name})@{atBone:F3} maxStep={peakTravel:F4}@{atTravel:F3} maxAcceleration={peakAcceleration:F2}@{atPeak:F3} rmsAcceleration={Sqrt(curve/Max(1,poses-2)/4):F3}");
        if(poses<57*72||peakBone>9||peakTravel>.078f||minFinger<.007f)
            throw new InvalidOperationException("MOTION_FAIL check sampling, joint flips, flight continuity or fingertip separation");
    }
}
}
