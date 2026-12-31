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
        void CollectBeam(Matrix4x4 matrix,int model,int special=0){
            if(poolCount>=pools.Length)return;
            bool bike=special==1||special==2;
            float front=bike?special==1?.93f:1.02f:nose[model];
            var origin=matrix.MultiplyPoint3x4(new Vector3(0,.043f,front));
            // The footprint is flat, so its unused local up scale can mark a
            // single centred lamp without another material or draw batch.
            if(bike)matrix.m11=.1f;
            matrix.m03=origin.x;matrix.m13=origin.y;matrix.m23=origin.z;
            pools[poolCount++]=matrix;
        }
        // Retain only the closest moving lights. Walls, people and cars
        // receive these analytical cones without any additional scene lights.
        readonly Vector4[] coneOrigins=new Vector4[4],coneAxes=new Vector4[4];
        readonly float[] coneDistances=new float[4];
        static readonly int coneCount=Shader.PropertyToID("_TrafficLightCount"),
            conePositions=Shader.PropertyToID("_TrafficLightPositions"),coneDirections=Shader.PropertyToID("_TrafficLightAxes");
        void PublishLights(Camera camera){
            int found=0;
            var eye=camera.transform.position;
            int limit=streetQuality<.65f?2:4;
            if(eye.y<36&&Cutaway<0)for(int i=0;i<poolCount;i++){
                ref var m=ref pools[i];
                var p=new Vector3(m.m03,m.m13+.61f,m.m23);
                float d=(eye-p).sqrMagnitude;
                if(d>45*45||found==limit&&d>=coneDistances[limit-1])continue;
                int k=Mathf.Min(found,limit-1);
                while(k>0&&coneDistances[k-1]>d){
                    conePositionsCopy(k-1,k);k--;
                }
                var f=new Vector2(m.m02,m.m22).normalized;
                coneDistances[k]=d;coneOrigins[k]=new Vector4(p.x,p.y,p.z,1-Mathf.InverseLerp(28*28,45*45,d));
                coneAxes[k]=new Vector4(f.x,f.y,m.m11<.2f?0:.65f,0);found=Mathf.Min(found+1,limit);
            }
            Shader.SetGlobalInt(coneCount,found);
            if(found==0)return;
            Shader.SetGlobalVectorArray(conePositions,coneOrigins);
            Shader.SetGlobalVectorArray(coneDirections,coneAxes);
            void conePositionsCopy(int a,int b){
                coneDistances[b]=coneDistances[a];coneOrigins[b]=coneOrigins[a];coneAxes[b]=coneAxes[a];
            }
        }
        void DrawBeams(Camera camera){
            PublishLights(camera);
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
