using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain {
public sealed partial class RainGarden {
    readonly Transform[] wingPivots=new Transform[4],sideLocks=new Transform[2];
    readonly Transform[] lockHinges=new Transform[2],lockEnds=new Transform[2];
    readonly Transform[] curlMid=new Transform[2],curlEnd=new Transform[2],
                         cuffRoot=new Transform[2],cuffTip=new Transform[2],fingerTip=new Transform[2];
    readonly YieldMotion[] shoulderEase=new YieldMotion[2],foreEase=new YieldMotion[2],cuffEase=new YieldMotion[2];
    readonly YieldMotion[] curlEase=new YieldMotion[2],tailEase=new YieldMotion[2];
#if UNITY_EDITOR
    public V UpperRiskBefore {get;private set;}
    public V UpperRiskAfter {get;private set;}
#endif
    readonly YieldMotion[] wingYield=new YieldMotion[4],lockYield=new YieldMotion[2],
                           armYield=new YieldMotion[2],foreYield=new YieldMotion[2];
    bool upperRigCached;

    // Smooth only the small additive rotation. In particular, a switch of
    // the closest sleeve sample must never delay the authored wrist motion.
    struct YieldMotion {
        V angle,velocity;
        public V Follow(V goal,float step,float response,float maxSpeed){
            if(step<=0||!Finite(angle)||!Finite(velocity)){
                velocity=V.zero;
                return angle=goal;
            }
            angle=V.SmoothDamp(angle,goal,ref velocity,response,maxSpeed,step);
            return angle;
        }
    }

    // Use the posed bones after the cloth springs. Every correction is a rotation
    // on top of this frame's pose, never a translation or an accumulated offset.
    void GuardUpperBody(){
        if(!upperRigCached){
            foreach(var part in cloth){
                if(part.kind==Fabric.Wing&&part.depth==0)
                    wingPivots[2*part.side+(part.lower?1:0)]=part.joint.bone;
                if(part.kind==Fabric.Braid){
                    var strand=part.joint.bone;
                    if(strand.name.EndsWith(".002"))curlMid[part.side]=strand;
                    if(strand.name.EndsWith(".005"))curlEnd[part.side]=strand.GetChild(0);
                    if(strand.name.EndsWith(".008"))lockHinges[part.side]=strand;
                    if(strand.name.EndsWith(".010"))sideLocks[part.side]=strand;
                    if(strand.name.EndsWith(".012"))lockEnds[part.side]=strand.GetChild(0);
                }
                if(part.kind==Fabric.Sleeve){
                    if(part.depth==0)cuffRoot[part.side]=part.joint.bone;
                    if(part.depth==3)cuffTip[part.side]=part.joint.bone.GetChild(0);
                }
            }
            for(int i=0;i<2;i++){
                var distal=fingers[i,1,2];
                fingerTip[i]=distal&&distal.childCount>0?distal.GetChild(0):distal;
            }
            upperRigCached=true;
        }
        // Work in chest space so banking, changing stage scale and turning
        // towards the visitor leave the clearances unchanged.
        var frame=chest.bone;
        var local=frame.worldToLocalMatrix;
        float step=OnStage?Min(dt,.08f):0;
        V At(Transform joint)=>local.MultiplyPoint3x4(joint.position);
        V crown=local.MultiplyPoint3x4(head.bone.TransformPoint(new V(0,.058f,-.006f)));
        V bust=new V(0,.033f,-.018f);
        V bend=At(knee[1].bone),ankle=At(foot[1].bone),shoe=At(toe[1].bone);
        V calf=V.Lerp(bend,ankle,.53f);
        float raised=Ease(.08f,.68f,V.Dot((foot[1].bone.position-knee[1].bone.position).normalized,dancer.up))
                    *Ease(.045f,.18f,-calf.z);
        for(int i=0;i<2;i++){
            float side=2*i-1;
            var shoulderPivot=arm[i].bone;
            var hinge=elbow[i].bone;
            V a=At(shoulderPivot),b=At(hinge),c=At(palm[i].bone);
            var tip=fingers[i,1,2];
            V d=tip?At(tip):c+(c-b)*.56f;
            V outward=V.right*side;

            // The upper arm joins the torso at the shoulder. Test only the
            // free part of the arm there, leaving the seam at rest.
            V start=V.Lerp(a,b,.39f);
            V away=ClearSegment(start,b,crown,.144f,outward)
                  +ClearSegment(start,b,bust,.124f,outward);
            if(sideLocks[i]){
                // As the free foot rises behind the back, deflect only the
                // lower length of a lock that actually approaches the shoe.
                if(lockHinges[i]&&lockEnds[i]){
                    V root=At(lockHinges[i]),end=At(lockEnds[i]);
                    V spread=ClearSegment(root,end,calf,.089f,outward)
                            +ClearSegment(root,end,ankle,.081f,outward)
                            +ClearSegment(root,end,shoe,.077f,outward);
                    TurnClear(lockHinges[i],frame,end-root,spread*raised,13,ref lockYield[i],step);
                }
                V lockPoint=At(sideLocks[i]);
                away+=ClearSegment(start,b,lockPoint,.049f,outward+V.forward);
                away+=ClearSegment(b,c,lockPoint,.064f,outward+V.forward);
            }
            // Let each wing yield independently before asking a rearward
            // arm to come forward. Keep the high arched reach over the wing.
            float pressure=0;
            for(int k=0;k<2;k++){
                var wing=wingPivots[i*2+k];
                if(!wing)continue;
                var toWing=wing.worldToLocalMatrix*frame.localToWorldMatrix;
                float Need(V point,float radius){
                    V p=toWing.MultiplyPoint3x4(point);
                    float x=side*p.x,y=k==0?p.y:-p.y;
                    // Tapered envelope of the upper and lower mesh islands.
                    float zone=Ease(-.028f,.069f,x)*Ease(-.15f,-.043f,y-.32f*x)
                              *(1-Ease(.025f,.147f,y-1.97f*x));
                    float gap=p.z+(k==0?.295f:.39f)*x+.04f*y;
                    return zone*Ease(-.013f,.115f,radius-gap);
                }
                float fold=Max(Need(V.Lerp(a,b,.65f),.037f),Need(b,.044f));
                fold=Max(fold,Need(V.Lerp(b,c,.62f),.072f));
                fold=Max(fold,Max(Need(c,.042f),Need(d,.025f)));
                // The rising calf is behind the lower membrane. Reserve
                // its space first, allowing the arm to yield instead.
                float Behind(V point){
                    V p=toWing.MultiplyPoint3x4(point);
                    float x=side*p.x;
                    float zone=Ease(-.145f,-.01f,x)*(1-Ease(.30f,.47f,x))
                              *Ease(-.56f,-.40f,p.y)*(1-Ease(.025f,.14f,p.y));
                    return zone*Ease(-.17f,-.038f,p.z+.39f*x-.04f*p.y);
                }
                float room=0;
                if(k==1&&raised>0)
                    room=raised*Max(Max(Behind(bend),Behind(calf)),Max(Behind(ankle),Behind(shoe)));
                float yaw=Lerp(fold*24,-10,room);
                V tilt=wingYield[2*i+k].Follow(new V(0,side*yaw,side*8*room),step,.065f,245);
                if(tilt.sqrMagnitude>1e-8f)
                    wing.localRotation=SafeRotation(wing.localRotation*Quaternion.Euler(tilt),wing.localRotation);
                pressure=Max(pressure,fold);
            }
            away+=V.forward*(.027f*Ease(.42f,1,pressure));
            if(TurnClear(shoulderPivot,frame,b-a,away,9,ref armYield[i],step)){
                b=At(hinge);c=At(palm[i].bone);d=tip?At(tip):c+(c-b)*.56f;
            }
            // The wrist can pass in front of the dress during the bow. Bias
            // out towards the viewer to preserve that intentional overlap.
            V reach=ClearSegment(b,c,bust,.137f,V.forward)
                   +ClearSegment(c,d,bust,.127f,V.forward)
                   +ClearSegment(b,c,crown,.154f,outward)
                   +ClearSegment(c,d,crown,.139f,outward);
            TurnClear(hinge,frame,c-b,reach,12,ref foreYield[i],step);
        }
        // Refine the settled pose, after both locks and all four membranes
        // have yielded. A hand crossing the centre can approach either curl.
#if UNITY_EDITOR
        UpperRiskBefore=UpperRiskAfter=V.zero;
#endif
        for(int i=0;i<2;i++){
            var pose=UpperMargins(i,local,crown,bust);
#if UNITY_EDITOR
            UpperRiskBefore=V.Max(UpperRiskBefore,pose.risk);
#endif
            TurnClear(arm[i].bone,frame,pose.upper,pose.shoulderPush,4,ref shoulderEase[i],step);
            TurnClear(elbow[i].bone,frame,At(palm[i].bone)-At(elbow[i].bone),pose.forePush,5,ref foreEase[i],step);
            if(cuffRoot[i]&&cuffTip[i])
                TurnClear(cuffRoot[i],frame,At(cuffTip[i])-At(cuffRoot[i]),pose.clothPush,8,ref cuffEase[i],step);
        }
        // The loose locks can clear a passing cuff without pushing the
        // arm past its small correction budget. Keep the raised shoe's
        // existing priority at the back of the head.
        for(int i=0;i<2;i++){
            V side=V.right*(2*i-1);
            void Comb(Transform hinge,Transform tip,V bias,float weight,ref YieldMotion ease){
                if(!hinge||!tip)return;
                V from=At(hinge),to=At(tip),shift=V.zero;
                for(int j=0;j<2;j++){
                    V a=At(arm[j].bone),b=At(elbow[j].bone),c=At(palm[j].bone);
                    V d=fingerTip[j]?At(fingerTip[j]):c+(c-b)*.6f;
                    V edge=cuffRoot[j]?At(cuffRoot[j]):V.Lerp(b,c,.58f);
                    V end=cuffTip[j]?At(cuffTip[j]):edge;
                    V Away(V p)=>-ClearSegment(V.Lerp(a,b,.38f),b,p,.058f,-bias)
                       -ClearSegment(b,c,p,.086f,-bias)-ClearSegment(c,d,p,.05f,-bias)
                       -ClearSegment(edge,end,p,.062f,-bias);
                    shift+=Away(V.Lerp(from,to,.48f))+.82f*Away(to);
                }
                TurnClear(hinge,frame,to-from,shift*weight,11,ref ease,step,.075f,105);
            }
            Comb(curlMid[i],curlEnd[i],V.forward+.28f*side,.72f,ref curlEase[i]);
            Comb(lockHinges[i],lockEnds[i],V.back-.32f*side,1-raised,ref tailEase[i]);
        }
#if UNITY_EDITOR
        for(int i=0;i<2;i++)
            UpperRiskAfter=V.Max(UpperRiskAfter,UpperMargins(i,local,crown,bust).risk);
#endif
    }
    // Approximate clearance using the posed cuff edge and limb segments.
    // The three risk components are shortfalls from padded body, hair and
    // wing envelopes in rig units. These are not mesh intersections.
    struct UpperMargin {
        public V upper,shoulderPush,forePush,clothPush,risk;
    }
    UpperMargin UpperMargins(int i,Matrix4x4 local,V crown,V bust){
        V At(Transform t)=>local.MultiplyPoint3x4(t.position);
        V a=At(arm[i].bone),b=At(elbow[i].bone),c=At(palm[i].bone);
        V d=fingerTip[i]?At(fingerTip[i]):c+(c-b)*.6f;
        V edge=cuffRoot[i]?At(cuffRoot[i]):V.Lerp(b,c,.58f);
        V end=cuffTip[i]?At(cuffTip[i]):edge;
        float side=i*2-1;
        V outwards=V.right*side,front=V.forward+outwards*.52f;
        V start=V.Lerp(a,b,.48f);
        V shoulderPush=V.zero,forePush=V.zero,clothPush=V.zero;
        // Project the centre of each obstacle onto the moving arm and
        // sleeve. Share the response with the elbow and the fabric hem.
        float Avoid(V p,float radius,V bias){
            V upper=ClearSegment(start,b,p,radius+.032f,bias);
            V sleeve=ClearSegment(b,c,p,radius+.057f,bias);
            V hand=ClearSegment(c,d,p,radius+.025f,bias);
            V cloth=ClearSegment(edge,end,p,radius+.031f,bias);
            shoulderPush+=upper+.37f*sleeve+.23f*cloth;
            forePush+=.74f*sleeve+.56f*hand+.36f*cloth;
            clothPush+=.64f*cloth;
            return Sqrt(Max(Max(upper.sqrMagnitude,hand.sqrMagnitude),Max(sleeve.sqrMagnitude,cloth.sqrMagnitude)));
        }
        float body=Max(Avoid(bust,.093f,front),Avoid(crown,.107f,outwards));
        float hair=0;
        for(int j=0;j<2;j++){
            if(curlMid[j]&&curlEnd[j]){
                V p=At(curlMid[j]),q=At(curlEnd[j]);
                hair=Max(hair,Avoid(p,.019f,front));
                hair=Max(hair,Avoid((p+q)*.5f,.018f,front));
                hair=Max(hair,Avoid(q,.014f,front));
            }
        }
        if(sideLocks[i]&&lockEnds[i]){
            V p=At(sideLocks[i]),q=At(lockEnds[i]);
            hair=Max(hair,Avoid(p,.026f,front));
            hair=Max(hair,Avoid((p+q)*.5f,.021f,front));
            hair=Max(hair,Avoid(q,.016f,front));
        }
        float wingRisk=0;
        for(int k=0;k<2;k++){
            var wing=wingPivots[2*i+k];
            if(!wing)continue;
            var toWing=wing.worldToLocalMatrix*chest.bone.localToWorldMatrix;
            float Gap(V point,float padding){
                V p=toWing.MultiplyPoint3x4(point);
                float x=side*p.x,y=k==0?p.y:-p.y;
                float zone=Ease(.012f,.07f,x)*(1-Ease(.44f,.56f,x))
                    *Ease(-.135f,-.042f,y-.32f*x)*(1-Ease(.032f,.137f,y-1.97f*x));
                float gap=p.z+(k==0?.295f:.39f)*x+.04f*y;
                // A reach well behind a translucent wing is clear too.
                // Measure closeness to either side of the local membrane.
                return zone*Max(0,padding-Abs(gap));
            }
            float sleeve=Max(Gap(V.Lerp(b,c,.56f),.067f),Gap(b,.049f));
            float cloth=Max(Gap(edge,.037f),Gap(end,.033f));
            float hand=Max(Gap(c,.039f),Max(Gap(V.Lerp(c,d,.5f),.029f),Gap(d,.022f)));
            float pressure=Max(sleeve,Max(cloth,hand));
            wingRisk=Max(wingRisk,pressure);
            shoulderPush+=V.forward*(.43f*pressure);
            forePush+=V.forward*(.46f*pressure);
            clothPush+=V.forward*(.51f*cloth);
        }
        return new UpperMargin{upper=b-a,shoulderPush=shoulderPush,forePush=forePush,
            clothPush=clothPush,risk=new V(body,hair,wingRisk)};
    }
    static V ClearSegment(V a,V b,V centre,float clearance,V bias){
        V axis=b-a;
        V delta=a+axis*Clamp01(V.Dot(centre-a,axis)/Max(1e-9f,axis.sqrMagnitude))-centre;
        if(delta.sqrMagnitude>=clearance*clearance)return V.zero;
        float depth=clearance-delta.magnitude;
        V direction=delta+bias*.032f;
        return direction*(depth*Ease(0,.012f,depth)/Max(.021f,direction.magnitude));
    }
    static bool TurnClear(Transform pivot,Transform frame,V lever,V push,float limit,
                          ref YieldMotion motion,float step,float response=.098f,float maxSpeed=55){
        V goal=V.zero;
        if(push.sqrMagnitude>1e-12f&&UnitDirection(lever,out V from)&&UnitDirection(lever+push,out V to)){
            V axis=V.Cross(from,to);
            float length=axis.magnitude;
            if(length>1e-7f)goal=axis*(Min(limit,Atan2(length,V.Dot(from,to))*Rad2Deg)/length);
        }
        // Use a chest-space rotation vector, continuous through zero. Keep
        // stepping towards zero on release and clear any history on re-entry.
        V correction=motion.Follow(goal,step,response,maxSpeed);
        float degrees=correction.magnitude;
        if(degrees<.0001f)return false;
        var turn=Quaternion.AngleAxis(Min(limit,degrees),frame.TransformDirection(correction/degrees));
        pivot.rotation=SafeRotation(turn*pivot.rotation,pivot.rotation);
        return true;
    }
}
}
