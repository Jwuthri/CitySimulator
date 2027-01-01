using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Frame-local submissions. Reuse storage, never IDs or transforms from a
    // previous frame. Keep alpha-sorted passes as individual draws.
    internal sealed class InstanceStream
    {
        const int Capacity=64;
        sealed class Batch
        {
            internal readonly Matrix4x4[] poses=new Matrix4x4[Capacity];
            internal readonly Vector4[] states=new Vector4[Capacity];
            internal int count;
        }
        readonly Dictionary<(Mesh mesh,Material material,bool motion),Batch> groups=new();
        readonly Stack<Batch> free=new();
        readonly MaterialPropertyBlock single=new(),instances=new();
        readonly bool shadows;
        internal InstanceStream(bool shadows=true){this.shadows=shadows;}

        internal void Add(Camera camera,Mesh mesh,Material material,Matrix4x4 pose,Vector4? motion=null){
            if(CityRendering.Reference||!SystemInfo.supportsInstancing||!material.enableInstancing||material.renderQueue>2500){
                Single(camera,mesh,material,pose,motion);
                return;
            }
            var key=(mesh,material,motion.HasValue);
            if(!groups.TryGetValue(key,out var batch))groups.Add(key,batch=free.Count>0?free.Pop():new Batch());
            batch.poses[batch.count]=pose;
            if(motion.HasValue)batch.states[batch.count]=motion.Value;
            if(++batch.count==Capacity)Submit(camera,mesh,material,motion.HasValue,batch);
        }

        void Single(Camera cam,Mesh mesh,Material ink,Matrix4x4 pose,Vector4? motion){
            if(motion.HasValue)single.SetVector("_Stride",motion.Value);
            Graphics.DrawMesh(mesh,pose,ink,0,cam,0,motion.HasValue?single:null,
                shadows?ShadowCastingMode.On:ShadowCastingMode.Off,shadows);
        }

        void Submit(Camera cam,Mesh mesh,Material ink,bool animated,Batch batch){
            if(batch.count==0)return;
            if(batch.count==1)Single(cam,mesh,ink,batch.poses[0],animated?batch.states[0]:null);
            else{
                if(animated)instances.SetVectorArray("_ActorMotion",batch.states);
                var draw=new RenderParams(ink){camera=cam,matProps=animated?instances:null,
                    shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off,receiveShadows=shadows,
                    lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                Graphics.RenderMeshInstanced(draw,mesh,0,batch.poses,batch.count);
            }
            batch.count=0;
        }

        internal void Flush(Camera cam){
            foreach(var pair in groups){
                var key=pair.Key;
                Submit(cam,key.mesh,key.material,key.motion,pair.Value);
                free.Push(pair.Value);
            }
            groups.Clear();
        }
    }
}
