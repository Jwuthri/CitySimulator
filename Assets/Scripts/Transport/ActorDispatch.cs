using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    public sealed partial class Transit
    {
        ActorDispatch actorDispatch;
        public bool ActorGpuSupported=>actorDispatch!=null;
        public bool ActorGpuActive{get;private set;}
        public int ActorGpuInputs=>actorDispatch?.count??0;

        // Keep the small CPU batches until submission succeeds. Selection,
        // space reservations and all simulation identities stay CPU-side.
        void SubmitActors(Camera camera){
            ActorGpuActive=false;
            if(actorDispatch==null||actorDispatch.count<actorDispatch.minimum)return;
            try{
                actorDispatch.Render(this,camera,true);
                Array.Clear(counts,0,TransitModels.Ambulance);
                ActorGpuActive=true;
            }catch(Exception ex){
                actorDispatch.Dispose();
                actorDispatch=null;
                Debug.LogWarning("Using CPU traffic batches. "+ex);
            }
        }

        sealed class ActorDispatch:IDisposable
        {
            const int Capacity=DrawCapacity+1, Proxies=32, Slots=Proxies+TransitModels.CarDetail;
            [StructLayout(LayoutKind.Sequential)]
            struct Pose {
                public Matrix4x4 world;
                public Vector4 stride,info;
            }
            readonly Pose[] poses=new Pose[Capacity];
            readonly Vector4[] planes=new Vector4[6];
            readonly ComputeShader shader;
            readonly int clear,select;
            readonly Mesh[] meshes=new Mesh[Slots];
            readonly Material[] materials=new Material[Slots];
            readonly MaterialPropertyBlock[] blocks=new MaterialPropertyBlock[Slots];
            readonly GraphicsBuffer.IndirectDrawIndexedArgs[] commands=new GraphicsBuffer.IndirectDrawIndexedArgs[Slots];
            readonly Material proxy;
            GraphicsBuffer inputs,transforms,visible,args;
            bool dirty;
            public int count;
            public readonly int minimum;

            public static ActorDispatch Create(){
                var flags=Environment.GetCommandLineArgs();
                if(Array.IndexOf(flags,"-cpuActors")>=0||!SystemInfo.supportsComputeShaders||
                   !SystemInfo.supportsInstancing||!SystemInfo.supportsIndirectArgumentsBuffer||
                   SystemInfo.graphicsShaderLevel<45||GraphicsBuffer.IndirectDrawIndexedArgs.size!=20)return null;
                switch(SystemInfo.graphicsDeviceType){
                    case GraphicsDeviceType.Metal:case GraphicsDeviceType.Vulkan:
                    case GraphicsDeviceType.Direct3D11:case GraphicsDeviceType.Direct3D12:break;
                    default:return null;
                }
                var source=Resources.Load<ComputeShader>("ActorCull");
                if(!source||!source.HasKernel("ClearActors")||!source.HasKernel("SelectActors"))return null;
                int a=source.FindKernel("ClearActors"),b=source.FindKernel("SelectActors");
                if(!source.IsSupported(a)||!source.IsSupported(b))return null;
                return new ActorDispatch(source,a,b,Array.IndexOf(flags,"-gpuActors")>=0?1:36);
            }
            ActorDispatch(ComputeShader source,int a,int b,int threshold){
                shader=UnityEngine.Object.Instantiate(source);
                proxy=new Material(Resources.Load<Shader>("StreetModel")){enableInstancing=true};
                proxy.SetFloat("_Kind",-1);
                clear=a;select=b;minimum=threshold;
            }
            void Allocate(){
                inputs=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity,Marshal.SizeOf<Pose>());
                transforms=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity,160);
                // Each command has room for the entire crowd, even if all
                // travellers share the same model and cross an LOD together.
                visible=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity*Slots,4);
                args=new GraphicsBuffer(GraphicsBuffer.Target.Raw|GraphicsBuffer.Target.IndirectArguments,Slots,20);
                shader.SetBuffer(clear,"_ActorArgs",args);
                shader.SetBuffer(select,"_ActorArgs",args);
                shader.SetBuffer(select,"_ActorPoses",inputs);
                shader.SetBuffer(select,"_ActorTransforms",transforms);
                shader.SetBuffer(select,"_ActorVisible",visible);
                shader.SetInt("_ActorCapacity",Capacity);
                shader.SetInt("_ActorSlots",Slots);
            }

            public void Add(Matrix4x4 matrix,int model,int distant,int pose,int id){
                ref var p=ref poses[count++];
                p.world=matrix;
                // Spread detail switches across the zoom range. Keep each
                // actor's threshold stable even when the visible pool reorders.
                float factor=.92f+(Geo.Hash((uint)id)&255)*(.16f/255);
                p.info=new Vector4(model,distant,factor,0);
                p.stride=pose<0?Vector4.zero:StreetModels.Stride(model-8,pose);
            }
            void Bind(Transit source,int slot){
                if(slot<Proxies){
                    var model=source.streetLibrary[slot/2];
                    meshes[slot]=(slot&1)==0?model.near:model.far;
                    materials[slot]=model.material;
                }else{
                    meshes[slot]=source.models[slot-Proxies];
                    materials[slot]=proxy;
                }
                var mesh=meshes[slot];
                commands[slot]=new GraphicsBuffer.IndirectDrawIndexedArgs{
                    indexCountPerInstance=mesh.GetIndexCount(0),startIndex=mesh.GetIndexStart(0),
                    baseVertexIndex=mesh.GetBaseVertex(0)};
                var block=blocks[slot]=new MaterialPropertyBlock();
                block.SetBuffer("_StreetInputs",transforms);
                block.SetBuffer("_StreetVisible",visible);
                block.SetInteger("_StreetOffset",slot*Capacity);
                dirty=true;
            }
            public void Render(Transit source,Camera camera,bool upload){
                if(inputs==null)Allocate();
                var eye=camera.transform.position;
                if(!upload)GeometryUtility.CalculateFrustumPlanes(camera,source.planes);
                for(int i=0;i<6;i++){
                    var p=source.planes[i];
                    planes[i]=new Vector4(p.normal.x,p.normal.y,p.normal.z,p.distance);
                }
                // Avoid issuing all 56 possible calls. Conservative bands
                // overlap the exact GPU cutoffs to cover rounding on Metal.
                ulong mask=0;
                for(int i=0;i<count;i++){
                    ref var pose=ref poses[i];
                    int model=(int)pose.info.x;
                    bool car=model<8;
                    ref var m=ref pose.world;
                    float d=(new Vector3(m.m03,m.m13,m.m23)-eye).sqrMagnitude*pose.info.z;
                    if(d<(car?71*71:41*41))mask|=1UL<<(model*2);
                    if(d>(car?69*69:39*39)&&d<(car?165*165:111*111))mask|=1UL<<(model*2+1);
                    if(d>(car?163*163:109*109))mask|=1UL<<(Proxies+(int)pose.info.y);
                }
                for(int i=0;i<Slots;i++)if((mask&(1UL<<i))!=0&&blocks[i]==null)Bind(source,i);
                if(dirty){args.SetData(commands);dirty=false;}
                if(upload)inputs.SetData(poses,0,0,count);
                shader.SetInt("_ActorCount",count);
                shader.SetVectorArray("_ActorPlanes",planes);
                shader.SetVector("_ActorEye",eye);
                shader.Dispatch(clear,(Slots+63)/64,1,1);
                shader.Dispatch(select,(count+63)/64,1,1);
                var draw=new RenderParams(proxy){camera=camera,worldBounds=new Bounds(eye,Vector3.one*4096),
                    shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,
                    motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                for(int i=0;i<Slots;i++){
                    if((mask&(1UL<<i))==0)continue;
                    draw.material=materials[i];draw.matProps=blocks[i];
                    Graphics.RenderMeshIndirect(draw,meshes[i],args,1,i);
                }
            }
            public void Dispose(){
                inputs?.Dispose();transforms?.Dispose();visible?.Dispose();args?.Dispose();
                UnityEngine.Object.Destroy(shader);
                UnityEngine.Object.Destroy(proxy);
            }
        }
    }
}
