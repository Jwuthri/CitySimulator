using System;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        ComputeShader exposure;
        GraphicsBuffer exposureSamples;
        int[] exposureValues;
        int exposureKernel;
        bool exposureFallback;

        bool GpuExposure(){
            if(exposureFallback||CityRendering.Reference||!SystemInfo.supportsComputeShaders||
                !SystemInfo.SupportsRandomWriteOnRenderTextureFormat(RenderTextureFormat.ARGB32))return false;
            try{
                if(!exposure){
                    var source=Resources.Load<ComputeShader>("Exposure");
                    if(!source||!source.HasKernel("Exposure"))return false;
                    exposureKernel=source.FindKernel("Exposure");
                    if(!source.IsSupported(exposureKernel))return false;
                    exposure=Instantiate(source);
                    exposureValues=new int[Count];
                    exposureSamples=new GraphicsBuffer(GraphicsBuffer.Target.Structured,Count,4);
                    exposure.SetBuffer(exposureKernel,"_Samples",exposureSamples);
                    exposure.SetInt("_Size",N);
                    var weights=new Vector4[3];
                    for(int i=0;i<12;i++)weights[i/4][i%4]=exposureWeights[i];
                    exposure.SetVectorArray("_Weights",weights);
                    var scale=new Vector4[PollutionScale.Length];
                    for(int i=0;i<scale.Length;i++){
                        Color32 c=Solid(PollutionScale[i]);
                        scale[i]=new Vector4(c.r,c.g,c.b,255);
                    }
                    exposure.SetVectorArray("_Scale",scale);
                    fieldTexture=new RenderTexture(N,N,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear){
                        name="Neighborhood exposure",enableRandomWrite=true,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                }
                var target=(RenderTexture)fieldTexture;
                if(!target.IsCreated()&&!target.Create())throw new InvalidOperationException("Exposure target unavailable");
                Array.Fill(exposureValues,-1);
                foreach(var (id,value) in fieldSamples)exposureValues[id]=value;
                exposureSamples.SetData(exposureValues);
                exposure.SetTexture(exposureKernel,"_Field",target);
                exposure.Dispatch(exposureKernel,(N+7)/8,(N+7)/8,1);
                return true;
            }catch(Exception e){
                ReleaseExposure();exposureFallback=true;
                Debug.LogWarning("Falling back to CPU exposure. "+e.Message);
                return false;
            }
        }
        void ReleaseExposure(){
            if(fieldTexture)Destroy(fieldTexture);
            fieldTexture=null;
            exposureSamples?.Dispose();exposureSamples=null;
            if(exposure)Destroy(exposure);
            exposure=null;exposureValues=null;
        }

        // Run only in the benchmark, outside the measured interval.
        void CheckExposure(RenderTexture target){
            var data=UnityEngine.Rendering.AsyncGPUReadback.Request(target,0,TextureFormat.RGBA32);
            data.WaitForCompletion();
            if(data.hasError)throw new InvalidOperationException("Could not verify exposure texture");
            var pixels=data.GetData<Color32>();
            int max=0,changed=0,coverage=0;
            for(int i=0;i<Count;i++){
                Color32 a=pixels[i],b=fieldTint[i];
                int delta=Max(Max(Abs(a.r-b.r),Abs(a.g-b.g)),Max(Abs(a.b-b.b),Abs(a.a-b.a)));
                if(delta!=0)changed++;
                if(a.a!=b.a)coverage++;
                max=Max(max,delta);
            }
            Debug.Log($"Exposure verification cells={Count} changed={changed} maxChannelDelta={max} coverageDifferences={coverage}");
            if(max>1||coverage!=0)throw new InvalidOperationException("Exposure mismatch");
        }
    }
}
