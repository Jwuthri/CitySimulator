using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    public sealed partial class Transit
    {
        // One additive batch of short light footprints, only after dusk.
        // No per-car lights or extra shadow maps.
        readonly Matrix4x4[] pools=new Matrix4x4[128];
        int poolCount;
        bool lampsOn;
        Material beams;
        Mesh footprint;
        static readonly float[] nose={1.93f,2.195f,2.2f,2.215f,2.125f,2.24f,2.66f,2.66f};
        void CollectBeam(Matrix4x4 matrix,int model){
            if(poolCount>=pools.Length)return;
            var origin=matrix.MultiplyPoint3x4(new Vector3(0,.034f,nose[model]));
            matrix.m03=origin.x;matrix.m13=origin.y;matrix.m23=origin.z;
            pools[poolCount++]=matrix;
        }
        void DrawBeams(Camera camera){
            if(poolCount==0||!SystemInfo.supportsInstancing)return;
            if(!beams){
                beams=new Material(Resources.Load<Shader>("Headlight")){enableInstancing=true};
                footprint=new Mesh{name="Low beams",vertices=new[]{
                    new Vector3(-1.2f,0,0),new Vector3(1.2f,0,0),
                    new Vector3(3,0,10),new Vector3(-3,0,10)},
                    triangles=new[]{0,2,1,0,3,2}};
            }
            var draw=new RenderParams(beams){camera=camera,shadowCastingMode=ShadowCastingMode.Off,
                receiveShadows=false,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            Graphics.RenderMeshInstanced(draw,footprint,0,pools,poolCount);
        }
    }
}
