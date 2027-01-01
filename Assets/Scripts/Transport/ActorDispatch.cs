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
        internal int ActorGpuDraws=>ActorGpuActive?actorDispatch.draws:0;
        internal int ActorGpuProxyDraws=>ActorGpuActive?actorDispatch.proxyDraws:0;

        // Keep the small CPU batches until submission succeeds. Selection,
        // space reservations and all simulation identities stay CPU-side.
        void SubmitActors(Camera camera){
            // Hysteresis avoids changing LOD policy repeatedly at the
            // crossover when the camera grazes a busy street.
            bool active=ActorGpuActive;
            ActorGpuActive=false;
            if(actorDispatch==null||actorDispatch.count<actorDispatch.Threshold(active))return;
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
            const int Capacity=DrawCapacity+1, Proxies=32, Slots=Proxies+TransitModels.ProxyShapes;
            [StructLayout(LayoutKind.Sequential)]
            struct Pose {
                public Matrix4x4 world;
                public Vector4 stride,info;
            }
            readonly Pose[] poses=new Pose[Capacity];
            readonly int[] shapes=new int[TransitModels.CarDetail];
            readonly Vector4[] planes=new Vector4[6];
            readonly ComputeShader shader;
            readonly int select;
            readonly Bounds[] ranges=new Bounds[Slots];
            ulong mask;
            Matrix4x4 view,projection;
            readonly Mesh[] meshes=new Mesh[Slots];
            readonly Material[] materials=new Material[Slots];
            readonly GraphicsBuffer.IndirectDrawIndexedArgs[] commands=new GraphicsBuffer.IndirectDrawIndexedArgs[Slots];
            readonly Material proxy;
            // Metal can still be drawing last frame's shadow and colour
            // passes when we start compacting the next crowd. Rotate the
            // pose, output and argument buffers together to avoid a
            // write-after-read dependency. Allocate only for active frames.
            sealed class Frame:IDisposable {
                public GraphicsBuffer inputs,transforms,visible,args;
                public readonly MaterialPropertyBlock[] blocks=new MaterialPropertyBlock[Slots];
                public void Dispose(){
                    inputs?.Dispose();transforms?.Dispose();visible?.Dispose();args?.Dispose();
                }
            }
            readonly Frame[] frames=new Frame[3];
            int nextFrame;
            Frame frame;
            bool dirty;
            public int count,draws,proxyDraws;
            readonly bool forced;
            readonly bool metal=SystemInfo.graphicsDeviceType==GraphicsDeviceType.Metal;
            // The Metal rush-hour replay of approximately 150 visible
            // actors runs faster on the regular instanced path.
            internal int Threshold(bool active)=>forced?1:metal?(active?144:176):(active?72:96);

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
                if(!source||!source.HasKernel("SelectActors"))return null;
                int kernel=source.FindKernel("SelectActors");
                if(!source.IsSupported(kernel))return null;
                return new ActorDispatch(source,kernel,Array.IndexOf(flags,"-gpuActors")>=0);
            }
            ActorDispatch(ComputeShader source,int kernel,bool forceGpu){
                shader=UnityEngine.Object.Instantiate(source);
                proxy=new Material(Resources.Load<Shader>("StreetModel")){enableInstancing=true};
                proxy.EnableKeyword("HAVEN_PROXY");
                proxy.SetVectorArray("_ProxyPalette",TransitModels.ProxyPalette());
                TransitModels.BuildProxies(meshes,Proxies);
                // Resolve regional taxi variants once, with the same city
                // and palette that produced this dispatcher's meshes.
                for(int i=0;i<shapes.Length;i++)shapes[i]=TransitModels.ProxyShape(i);
                select=kernel;forced=forceGpu;
            }
            void Advance(){
                frame=frames[nextFrame]??=new Frame();
                nextFrame=(nextFrame+1)%frames.Length;
                if(frame.inputs==null){
                    frame.inputs=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity,Marshal.SizeOf<Pose>());
                    frame.transforms=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity,160);
                    // A single model can account for the entire pool.
                    frame.visible=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Capacity*Slots,4);
                    frame.args=new GraphicsBuffer(GraphicsBuffer.Target.Raw|GraphicsBuffer.Target.IndirectArguments,Slots,20);
                    dirty=true;
                }
                shader.SetBuffer(select,"_ActorArgs",frame.args);
                shader.SetBuffer(select,"_ActorPoses",frame.inputs);
                shader.SetBuffer(select,"_ActorTransforms",frame.transforms);
                shader.SetBuffer(select,"_ActorVisible",frame.visible);
                shader.SetInt("_ActorCapacity",Capacity);
                shader.SetInt("_ActorSlots",Slots);
            }

            public void Add(Matrix4x4 matrix,int model,int distant,Vector4 motion,int id,bool person=false,float crowdFactor=1){
                ref var p=ref poses[count++];
                p.world=matrix;
                // Spread detail switches across the zoom range. Keep each
                // actor's threshold stable even when the visible pool reorders.
                float factor=person?crowdFactor:.92f+(Geo.Hash((uint)id)&255)*(.16f/255);
                p.info=new Vector4(model,shapes[distant],factor*StreetModels.DistanceFactor/(person?SceneDetail.Crowds*SceneDetail.Crowds:1),0);
                p.stride=motion;
            }
            void Bind(Transit source,int slot){
                if(slot<Proxies){
                    var model=source.streetLibrary[slot/2];
                    meshes[slot]=(slot&1)==0?model.near:model.far;
                    materials[slot]=model.ForDetail((slot&1)==0);
                }else{
                    materials[slot]=proxy;
                }
                var mesh=meshes[slot];
                commands[slot]=new GraphicsBuffer.IndirectDrawIndexedArgs{
                    indexCountPerInstance=mesh.GetIndexCount(0),startIndex=mesh.GetIndexStart(0),
                    baseVertexIndex=mesh.GetBaseVertex(0)};
                var block=frame.blocks[slot]=new MaterialPropertyBlock();
                block.SetBuffer("_StreetInputs",frame.transforms);
                block.SetBuffer("_StreetVisible",frame.visible);
                block.SetInteger("_StreetOffset",slot*Capacity);
                dirty=true;
            }
            void Include(int slot,Vector3 position){
                ulong bit=1UL<<slot;
                if((mask&bit)==0){
                    ranges[slot]=new Bounds(position,Vector3.zero);
                    mask|=bit;
                }else ranges[slot].Encapsulate(position);
            }
            void Cull(Transit source,Camera camera,bool upload){
                // Reprojecting a held day must keep using the last uploaded poses.
                if(upload)Advance();
                var eye=camera.transform.position;
                if(!upload)GeometryUtility.CalculateFrustumPlanes(camera,source.planes);
                for(int i=0;i<6;i++){
                    var p=source.planes[i];
                    planes[i]=new Vector4(p.normal.x,p.normal.y,p.normal.z,p.distance);
                }
                // Avoid issuing empty model batches. Conservative bands
                // overlap the exact GPU cutoffs to cover rounding on Metal.
                mask=0;draws=proxyDraws=0;
                for(int i=0;i<count;i++){
                    ref var pose=ref poses[i];
                    int model=(int)pose.info.x;
                    bool car=model<8;
                    ref var m=ref pose.world;
                    var pos=new Vector3(m.m03,m.m13,m.m23);
                    float d=(pos-eye).sqrMagnitude*pose.info.z;
                    if(d<(car?49*49:33*33))Include(model*2,pos);
                    if(car?d>47*47:d>31*31&&d<95*95)Include(model*2+1,pos);
                    if(!car&&d>93*93)Include(Proxies+(int)pose.info.y,pos);
                }
                for(int i=0;i<Slots;i++){
                    if((mask&(1UL<<i))==0)continue;
                    draws++;
                    if(i>=Proxies)proxyDraws++;
                    if(frame.blocks[i]==null)Bind(source,i);
                    // Include the full vehicle on sloped ramps and at map
                    // scale while keeping unrelated shadow cascades out.
                    ranges[i].Expand(12);
                }
                if(dirty){frame.args.SetData(commands);dirty=false;}
                if(upload)frame.inputs.SetData(poses,0,0,count);
                shader.SetInt("_ActorCount",count);
                shader.SetVectorArray("_ActorPlanes",planes);
                shader.SetVector("_ActorEye",eye);
                shader.Dispatch(select,1,1,1);
            }
            public void Render(Transit source,Camera camera,bool upload){
                // Midnight replays reuse both transforms and indirect
                // arguments until the camera or projection actually moves.
                var nextView=camera.worldToCameraMatrix;
                var nextProjection=camera.projectionMatrix;
                if(upload||!view.Equals(nextView)||!projection.Equals(nextProjection)){
                    Cull(source,camera,upload);
                    view=nextView;projection=nextProjection;
                }
                DrawVisible(camera);
            }
            // Reuse the primary view's indirect arguments. Re-culling into
            // the same buffers would change the pending main camera draw.
            public void DrawVisible(Camera camera){
                var draw=new RenderParams(proxy){camera=camera,
                    shadowCastingMode=ShadowCastingMode.On,receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,
                    motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                for(int i=0;i<Slots;i++){
                    if((mask&(1UL<<i))==0)continue;
                    draw.worldBounds=ranges[i];draw.material=materials[i];draw.matProps=frame.blocks[i];
                    Graphics.RenderMeshIndirect(draw,meshes[i],frame.args,1,i);
                }
            }
            public void Dispose(){
                foreach(var item in frames)item?.Dispose();
                for(int i=Proxies;i<Slots;i++)if(meshes[i])UnityEngine.Object.Destroy(meshes[i]);
                UnityEngine.Object.Destroy(shader);
                UnityEngine.Object.Destroy(proxy);
            }
        }
    }
}
