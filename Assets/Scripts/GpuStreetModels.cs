using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    public sealed partial class HarborView
    {
        // Only the detailed chunk set owns model placements. Camera movement
        // alone changes six planes and an eye position, never the input buffers.
        bool streetDirty=true,streetGpuTested;
        StreetDispatch streetDispatch;
        public bool StreetGpuSupported=>streetDispatch!=null;
        public bool StreetGpuActive{get;private set;}
        public int StreetGpuInputs{get;private set;}
        bool TryGpuStreetModels(){
            StreetGpuActive=false;
            try{
                if(!streetGpuTested){
                    streetGpuTested=true;
                    streetDispatch=StreetDispatch.Create();
                }
                if(streetDirty){
                    streetDirty=false;
                    int count=0;
                    for(int i=0;i<Chunks;i++)if(!coarse[i])count+=streetsByChunk[i]?.Count??0;
                    StreetGpuInputs=count;
                    if(count>=128)streetDispatch?.Upload(this,count);
                }
                if(StreetGpuInputs==0)return true;
                if(streetDispatch==null||StreetGpuInputs<128)return false;
                streetDispatch.Draw(this);
                return StreetGpuActive=true;
            }catch(Exception e){
                streetDispatch?.Dispose();
                streetDispatch=null;
                Debug.LogWarning("Street compute disabled. Using CPU batches. "+e);
                return false;
            }
        }

        sealed class StreetDispatch:IDisposable
        {
            const int Models=StreetModels.Count,Slots=Models*2;
            [StructLayout(LayoutKind.Sequential)]
            struct Placement {
                public Matrix4x4 world,inverse;
                public Vector4 center,extent;
            }
            Placement[] data=Array.Empty<Placement>();
            readonly ComputeShader shader;
            readonly int reset,cull;
            readonly GraphicsBuffer.IndirectDrawIndexedArgs[] commands=new GraphicsBuffer.IndirectDrawIndexedArgs[Slots];
            readonly MaterialPropertyBlock[] props=new MaterialPropertyBlock[Slots];
            readonly Mesh[] meshes=new Mesh[Slots];
            readonly Bounds[] bounds=new Bounds[Models];
            readonly Vector4[] planes=new Vector4[6],ranges=new Vector4[Models];
            GraphicsBuffer inputs,visible,args;
            bool culled;
            Matrix4x4 lastProjection,lastView;
            Vector3 lastPosition;
            static readonly int Inputs=Shader.PropertyToID("_StreetInputs"),Visible=Shader.PropertyToID("_StreetVisible"),
                Offset=Shader.PropertyToID("_StreetOffset"),Args=Shader.PropertyToID("_StreetArgs");

            public static StreetDispatch Create(){
                if(!SystemInfo.supportsComputeShaders||!SystemInfo.supportsInstancing||
                   !SystemInfo.supportsIndirectArgumentsBuffer||SystemInfo.graphicsShaderLevel<45||
                   GraphicsBuffer.IndirectDrawIndexedArgs.size!=20||Models>128||
                   Array.IndexOf(Environment.GetCommandLineArgs(),"-cpuStreets")>=0)return null;
                switch(SystemInfo.graphicsDeviceType){
                    case GraphicsDeviceType.Metal:case GraphicsDeviceType.Vulkan:
                    case GraphicsDeviceType.Direct3D11:case GraphicsDeviceType.Direct3D12:break;
                    default:return null;
                }
                var asset=Resources.Load<ComputeShader>("StreetCull");
                if(!asset||!asset.HasKernel("ResetCounts")||!asset.HasKernel("CullStreets"))return null;
                int clear=asset.FindKernel("ResetCounts"),draw=asset.FindKernel("CullStreets");
                if(!asset.IsSupported(clear)||!asset.IsSupported(draw))return null;
                return new StreetDispatch(asset,clear,draw);
            }
            StreetDispatch(ComputeShader source,int clear,int draw){
                reset=clear;cull=draw;
                shader=UnityEngine.Object.Instantiate(source);
            }
            public void Upload(HarborView view,int count){
                culled=false;
                if(count>data.Length){
                    // Most generated cities cross 512 and 1024 on their first
                    // zoom. Avoid disposing in-flight buffers at both crossings.
                    int capacity=Mathf.Max(2048,Mathf.NextPowerOfTwo(count));
                    data=new Placement[capacity];
                    inputs?.Dispose();visible?.Dispose();
                    inputs=new GraphicsBuffer(GraphicsBuffer.Target.Structured,capacity,Marshal.SizeOf<Placement>());
                    visible=new GraphicsBuffer(GraphicsBuffer.Target.Structured,capacity*2,4);
                    args??=new GraphicsBuffer(GraphicsBuffer.Target.IndirectArguments|GraphicsBuffer.Target.Raw,
                        Slots,GraphicsBuffer.IndirectDrawIndexedArgs.size);
                    shader.SetBuffer(reset,Args,args);
                    shader.SetBuffer(cull,Args,args);
                    shader.SetBuffer(cull,Inputs,inputs);
                    shader.SetBuffer(cull,Visible,visible);
                    shader.SetInt("_StreetSlots",Slots);
                }
                Array.Clear(ranges,0,Models);
                int cursor=0;
                for(int i=0;i<Chunks;i++){
                    var list=view.streetsByChunk[i];
                    if(view.coarse[i]||list==null)continue;
                    foreach(var item in list){
                        int model=item.index;
                        var m=item.matrix;
                        bool car=model<8;
                        var center=new Vector3(m.m03,m.m13+(car?1:item.height*.5f),m.m23);
                        var extent=car?new Vector3(3,1.5f,3):new Vector3(9,item.height*.5f+1,9);
                        data[cursor++]=new Placement{world=m,inverse=item.inverse,
                            center=new Vector4(center.x,center.y,center.z,model),
                            extent=new Vector4(extent.x,extent.y,extent.z,0)};
                        if(ranges[model].y++==0)bounds[model]=new Bounds(center,2*extent);
                        else{bounds[model].Encapsulate(center-extent);bounds[model].Encapsulate(center+extent);}
                    }
                }
                // Each LOD gets space for every placement of that model. A
                // sudden camera jump can never overflow a compacted list.
                int start=0;
                for(int model=0;model<Models;model++){
                    if(ranges[model].y==0)continue;
                    ranges[model].x=start;
                    var library=view.streetLibrary[model];
                    for(int lod=0;lod<2;lod++){
                        int slot=model*2+lod;
                        var mesh=meshes[slot]=lod==0?library.near:library.far;
                        commands[slot]=new GraphicsBuffer.IndirectDrawIndexedArgs{indexCountPerInstance=mesh.GetIndexCount(0),
                            startIndex=mesh.GetIndexStart(0),baseVertexIndex=mesh.GetBaseVertex(0)};
                        var block=props[slot]??=new MaterialPropertyBlock();
                        block.SetBuffer(Inputs,inputs);block.SetBuffer(Visible,visible);
                        block.SetInteger(Offset,start);
                        start+=(int)ranges[model].y;
                    }
                }
                args.SetData(commands);
                inputs.SetData(data,0,0,count);
                shader.SetVectorArray("_StreetRanges",ranges);
                shader.SetInt("_StreetCount",count);
            }
            public void Draw(HarborView view){
                var eye=view.cam.transform.position;
                var projection=view.cam.projectionMatrix;
                var worldToCamera=view.cam.worldToCameraMatrix;
                // Static placements survive a quiet frame. A changed lens,
                // camera, or new upload always invalidates the GPU result.
                if(!culled||!projection.Equals(lastProjection)||!worldToCamera.Equals(lastView)||!eye.Equals(lastPosition)){
                    for(int i=0;i<6;i++){
                        var p=view.streetPlanes[i];
                        planes[i]=new Vector4(p.normal.x,p.normal.y,p.normal.z,p.distance);
                    }
                    shader.SetVectorArray("_StreetPlanes",planes);
                    shader.SetVector("_StreetEye",eye);
                    shader.Dispatch(reset,(Slots+63)/64,1,1);
                    shader.Dispatch(cull,(view.StreetGpuInputs+63)/64,1,1);
                    culled=true;lastProjection=projection;lastView=worldToCamera;lastPosition=eye;
                }
                var draw=new RenderParams(view.material){camera=view.cam,shadowCastingMode=ShadowCastingMode.On,
                    receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
                for(int model=0;model<Models;model++){
                    if(ranges[model].y==0)continue;
                    // The box contains every instance origin. When even
                    // its nearest point is beyond the compute LOD threshold,
                    // the corresponding near draw must be empty. Leave
                    // a one-metre margin for CPU/GPU rounding differences.
                    float nearest=bounds[model].SqrDistance(eye);
                    bool car=model<8;
                    if(car&&nearest>211*211)continue;
                    int first=model*2+(nearest>(car?51*51:95*95)?1:0);
                    draw.worldBounds=bounds[model];
                    for(int slot=first;slot<model*2+2;slot++){
                        draw.material=view.streetLibrary[model].ForDetail((slot&1)==0);
                        draw.matProps=props[slot];
                        Graphics.RenderMeshIndirect(draw,meshes[slot],args,1,slot);
                    }
                }
            }
            public void Dispose(){
                inputs?.Dispose();visible?.Dispose();args?.Dispose();
                UnityEngine.Object.Destroy(shader);
            }
        }
    }
}
