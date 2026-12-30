using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Reconstruct three shoe landmarks from the actual skinned mesh. Linear
// blend skinning allows the weighted bind positions to be summed once per
// bone. No readback, BakeMesh, or per-frame allocation is needed.
internal sealed class FootAudit {
    sealed class Landmark {
        readonly List<(Transform bone,V local,float weight)> terms=new();
        public Landmark(int[] ids,Func<V,bool> choose,V[] v,BoneWeight[] bw,Matrix4x4[] bind,Transform[] bones){
            V[] sum=new V[bones.Length];
            float[] weights=new float[bones.Length];
            float total=0;
            void Add(int j,float w,V point){
                if(w<=0)return;
                sum[j]+=w*bind[j].MultiplyPoint3x4(point);
                weights[j]+=w;total+=w;
            }
            foreach(int i in ids){
                V point=v[i];if(!choose(point))continue;
                var b=bw[i];
                Add(b.boneIndex0,b.weight0,point);Add(b.boneIndex1,b.weight1,point);
                Add(b.boneIndex2,b.weight2,point);Add(b.boneIndex3,b.weight3,point);
            }
            if(total<=0)throw new InvalidOperationException("Missing weighted Sylph shoe landmark.");
            for(int i=0;i<weights.Length;i++)if(weights[i]>0)
                terms.Add((bones[i],sum[i]/weights[i],weights[i]/total));
        }
        public V Point(){
            V p=V.zero;
            foreach(var term in terms)p+=term.bone.TransformPoint(term.local)*term.weight;
            if(!float.IsFinite(p.sqrMagnitude))throw new InvalidOperationException("Nonfinite shoe landmark.");
            return p;
        }
    }
    struct Peak {
        float value,time;
        public void Take(float v,float t){
            if(!float.IsFinite(v))throw new InvalidOperationException("Nonfinite foot measurement.");
            if(v>value){value=v;time=t;}
        }
        public override string ToString()=>$"{value:F2}@{time:F3}";
    }
    sealed class Leg {
        public Transform hip,knee,ankle;
        public Landmark heel,ball,tip;
        public V lastBall,lastTip,lastTop;
        public Quaternion lastAnkle;
        public Peak shinToe,shinBall,toeBreak,ankleStep,tipStep,ballStep,topStep,bend,plane,topPlane;
        public int reversed,planeSamples,opposed,topOpposed;
        public void Measure(Transform actor,float t,bool first){
            V origin=heel.Point(),sole=ball.Point()-origin,toe=tip.Point()-origin;
            V upper=(knee.position-hip.position).normalized,shin=(ankle.position-knee.position).normalized;
            V top=ankle.up;
            if(upper.sqrMagnitude<.5f||shin.sqrMagnitude<.5f)
                throw new InvalidOperationException("Broken Sylph leg chain.");
            float angle=V.Angle(shin,toe);
            shinToe.Take(angle,t);shinBall.Take(V.Angle(shin,sole),t);
            toeBreak.Take(V.Angle(sole,toe-sole),t);
            if(angle>90)reversed++;
            float flexion=V.Angle(upper,shin);
            bend.Take(flexion,t);
            // Ignore near-straight knees, where the bend plane is undefined.
            // With a pointed foot the instep is a better reference than the
            // near-axial shoe tip, so track each direction separately.
            V front=V.ProjectOnPlane(upper,shin),point=V.ProjectOnPlane(toe.normalized,shin);
            V instep=V.ProjectOnPlane(top,shin);
            if(front.sqrMagnitude>.09f&&instep.sqrMagnitude>.04f){
                float a=V.Angle(front,instep);topPlane.Take(a,t);
                if(a>120)topOpposed++;
                if(point.sqrMagnitude>.04f){
                    planeSamples++;
                    float b=V.Angle(front,point);plane.Take(b,t);
                    if(b>120)opposed++;
                }
            }
            // Remove the dancer's root spin and banking from the sample.
            V aBall=actor.InverseTransformDirection(sole),aTip=actor.InverseTransformDirection(toe);
            V aTop=actor.InverseTransformDirection(top);
            if(!first){
                ankleStep.Take(Quaternion.Angle(lastAnkle,ankle.localRotation),t);
                tipStep.Take(V.Angle(lastTip,aTip),t);ballStep.Take(V.Angle(lastBall,aBall),t);
                topStep.Take(V.Angle(lastTop,aTop),t);
            }
            lastAnkle=ankle.localRotation;lastTip=aTip;lastBall=aBall;lastTop=aTop;
        }
    }
    readonly Leg[] legs=new Leg[2];
    readonly Transform actor;
    int frames,crossed,swaps;
    float nearest=float.PositiveInfinity,nearestAt;
    bool wasCrossed;
    public FootAudit(Transform actor){
        this.actor=actor;
        var dress=actor.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(r=>r.name=="Dress");
        var mesh=dress.sharedMesh;var bones=dress.bones;
        var v=mesh.vertices;var bind=mesh.bindposes;var bw=mesh.boneWeights;
        int slot=Array.FindIndex(dress.sharedMaterials,m=>m&&m.name=="Shoes");
        var ids=mesh.GetIndices(slot).Distinct().ToArray();
        for(int i=0;i<2;i++){
            string suffix=i==0?".L":".R";
            Transform Bone(string name)=>bones.Single(b=>b&&b.name==name);
            var ankle=Bone(i==0?"foot.l":"foot.r");
            float side=Mathf.Sign(bind[Array.IndexOf(bones,ankle)].inverse.MultiplyPoint3x4(V.zero).x);
            Landmark Region(Func<V,bool> choose)=>new(ids,p=>side*p.x>0&&choose(p),v,bw,bind,bones);
            legs[i]=new Leg{hip=Bone("upper_leg"+suffix),knee=Bone("lower_leg"+suffix),ankle=ankle,
                heel=Region(p=>p.z<-.04f&&p.y<.046f),ball=Region(p=>p.z>.044f&&p.z<.078f&&p.y<.019f),
                tip=Region(p=>p.z>.107f)};
        }
    }
    public void Sample(float t){
        foreach(var leg in legs)leg.Measure(actor,t,frames==0);
        V span=legs[1].knee.position-legs[0].knee.position;
        // Crossing the pelvis midline may be a deliberate ballet position.
        bool cross=V.Dot(span,legs[1].hip.position-legs[0].hip.position)<0;
        if(cross)crossed++;
        if(frames>0&&cross!=wasCrossed)swaps++;
        wasCrossed=cross;
        float gap=actor.InverseTransformVector(span).magnitude;
        if(gap<nearest){nearest=gap;nearestAt=t;}
        frames++;
    }
    public void Report(){
        Debug.Log($"FOOT_AUDIT poses={frames} kneeCrossFrames={crossed} orderChanges={swaps} minKneeGapM={nearest:F4}@{nearestAt:F3}");
        foreach(var l in legs)Debug.Log($"FOOT_SIDE {l.ankle.name} shinToeDeg={l.shinToe} shinBallDeg={l.shinBall} reversed={l.reversed} "+
            $"toeBreakDeg={l.toeBreak} kneeBendDeg={l.bend} peakAnkleStep={l.ankleStep} peakTipStep={l.tipStep} peakBallStep={l.ballStep} "+
            $"peakTopStep={l.topStep} bendPlaneDeg={l.plane} planeOpposed={l.opposed}/{l.planeSamples} instepPlaneDeg={l.topPlane} instepOpposed={l.topOpposed}");
    }
}
}
