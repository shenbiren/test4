using System;
using UnityEditor;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;

namespace Ningbo.Rain.Editor {
// Bake a short-range ambient term into the existing colour stream. A small
// patch of self shade is anchored to each leaf instead of a shadow map in MR.
// Colliders are temporary and confined to an otherwise unused layer in batch.
internal static class PlantOcclusion {
    const int Samples=48;
    static readonly V[] rays=new V[Samples];
    internal static void Bake(GardenWorld w){
        for(int i=0;i<Samples;i++){
            float y=(i+.5f)/Samples,angle=i*2.39996323f;
            rays[i]=new V(Cos(angle)*Sqrt(1-y*y),y,Sin(angle)*Sqrt(1-y*y));
        }
        int layer=31;
        var existing=UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Include);
        while(layer>7&&Array.Exists(existing,c=>c.gameObject.layer==layer))--layer;
        if(layer<8)throw new InvalidOperationException("Need an unused layer in the isolated bake scene.");
        var previous=Physics.queriesHitBackfaces;
        try{
            Physics.queriesHitBackfaces=true;
            foreach(var bed in w.beds){
                var filters=Array.FindAll(bed.GetComponentsInChildren<MeshFilter>(true),
                    f=>f.sharedMesh&&f.GetComponent<Renderer>().sharedMaterial==BotanicalAtlas.Material);
                var root=new GameObject("Temporary contact bake"){hideFlags=HideFlags.HideAndDontSave};
                try{
                    foreach(var f in filters){
                        // The stems extend during play. A folded flower must
                        // not become a permanent shadow stamped on the crown.
                        if(f.transform.lossyScale.y<.18f)continue;
                        var obstacle=new GameObject("Leaf"){layer=layer,hideFlags=HideFlags.HideAndDontSave};
                        var t=obstacle.transform;t.SetParent(root.transform,false);
                        t.SetPositionAndRotation(f.transform.position,f.transform.rotation);t.localScale=f.transform.lossyScale;
                        var collider=obstacle.AddComponent<MeshCollider>();collider.sharedMesh=f.sharedMesh;
                    }
                    Physics.SyncTransforms();
                    foreach(var f in filters)Shade(f,bed,1<<layer);
                }finally{UnityEngine.Object.DestroyImmediate(root);}
            }
        }finally{Physics.queriesHitBackfaces=previous;}
    }
    static void Shade(MeshFilter f,Transform bed,int mask){
        var mesh=f.sharedMesh;var pts=mesh.vertices;var paint=mesh.colors32;
        if(f.transform.lossyScale.y<.18f)return;
        var m=f.transform.localToWorldMatrix;
        var ambient=new float[pts.Length];var avg=new float[pts.Length];var neighbours=new int[pts.Length];
        for(int j=0;j<pts.Length;j++){
            if(paint[j].a>235)continue;
            V p=m.MultiplyPoint3x4(pts[j]);float blocked=0;
            for(int i=0;i<Samples;i++){
                V dir=bed.TransformDirection(rays[i]);
                if(Physics.Raycast(p+dir*.0045f,dir,out var hit,.197f,mask,QueryTriggerInteraction.Ignore)){
                    blocked+=1-SmoothStep(0,1,InverseLerp(.022f,.197f,hit.distance));
                }
            }
            ambient[j]=blocked/Samples;
        }
        var triangles=mesh.triangles;
        for(int i=0;i<triangles.Length;i++){
            int a=triangles[i],b=triangles[i-i%3+(i+1)%3];
            avg[a]+=ambient[b];avg[b]+=ambient[a];neighbours[a]++;neighbours[b]++;
        }
        for(int j=0;j<paint.Length;j++){
            var color=paint[j];
            float ao=Lerp(ambient[j],avg[j]/Max(1,neighbours[j]),.39f);
            ao=SmoothStep(0,1,InverseLerp(.025f,.87f,ao));
            color.r=(byte)RoundToInt(color.r*(1-.55f*ao));
            color.g=(byte)RoundToInt(color.g*(1-.46f*ao));
            color.b=(byte)RoundToInt(color.b*(1-.32f*ao));
            paint[j]=color;
        }
        mesh.colors32=paint;mesh.UploadMeshData(false);EditorUtility.SetDirty(mesh);
    }
}
}
