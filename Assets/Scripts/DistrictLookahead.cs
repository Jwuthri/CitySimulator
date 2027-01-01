using System;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.RealRegion;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class HarborView
    {
        public int DistrictUploads=>region?.uploads??0;
        public int DistrictCacheHits=>region?.cacheHits??0;
        public int DistrictPrefetches=>region?.prefetches??0;
        public int DistrictPrefetchHits=>region?.prefetchHits??0;
        public float DistrictCacheMB=>(region?.retained??0)/1048576f;
        public float DistrictCacheLimitMB=>(region?.retainLimit??0)/1048576f;
    }

    sealed partial class RegionView
    {
        internal int uploads,cacheHits,prefetches,prefetchHits,retained;
        // Mapped districts alternate between two large meshes during a pan.
        // Retain more alternate meshes only on high-memory machines.
        internal readonly int retainLimit=CacheLimit(mapped:true);
        internal static int CacheLimit(bool mapped=false){
            // Honor both budgets on machines where the GPU shares system RAM.
            int gpu=SystemInfo.graphicsMemorySize,ram=SystemInfo.systemMemorySize;
            int mb=Min(gpu>0?gpu/64:64,ram>0?ram/128:64);
            int cap=mapped&&!Mayor.PerfReference&&ram>=32768&&gpu>=16384?256:128;
            return Clamp(mb,16,cap)*1048576;
        }
        internal static int MeshBytes(Mesh m){
            if(!m)return 0;
            int stride=0;
            for(int s=0;s<m.vertexBufferCount;s++)stride+=m.GetVertexBufferStride(s);
            int indices=m.subMeshCount>0?(int)m.GetIndexCount(0):0;
            return m.vertexCount*stride+indices*(m.indexFormat==IndexFormat.UInt16?2:4);
        }

        // Hidden districts and alternate detail levels share one byte budget.
        // A first visit may need an upload. A return can show the parked mesh
        // immediately while a different requested LOD is still being built.
        void ParkDistrict(int i){
            grouped?.Split(i);
            shown[i]=false;
            filters[i].gameObject.SetActive(false);
            filters[i].sharedMesh=null;
            if(dirty[i]){
                Release(ref meshes[i]);Release(ref leaves[i]);
            }else Remember(i);
            meshes[i]=null;walls[i]=null;detail[i]=0;
            ShowPlants(i,null);
        }
        void RestoreDistrict(int i){
            grouped?.Split(i);
            var savedWalls=cachedWalls[i];cachedWalls[i]=null;
            var restore=previous[i];previous[i]=null;
            var plants=previousLeaves[i];previousLeaves[i]=null;
            var level=previousDetail[i];
            int cost=bytes[i];var bounds=cachedBounds[i];
            Unlink(i);
            Remember(i);
            activeBytes[i]=cost;districtBounds[i]=bounds;
            districtRenderers[i].sharedMaterial=FinishFor(level);
            ShowPlants(i,plants);
            walls[i]=savedWalls;
            meshes[i]=restore;detail[i]=level;filters[i].sharedMesh=restore;
            if(!shown[i]){filters[i].gameObject.SetActive(true);shown[i]=true;}
            cacheHits++;
        }

        readonly bool allowPrediction=Array.IndexOf(Environment.GetCommandLineArgs(),"-noDistrictPrefetch")<0;
        Vector3 lastEye,lastFocus,predictedEye,predictedFocus,eyeLead,focusLead;
        float predictedRange;
        bool predicting,lastHigh;
        int candidate,candidateLevel;
        float bestScore;

        static float ViewRange(float distance)=>Min(12500,Max(2050,distance*1.16f+1800));
        static int TargetLevel(float b2,bool high,int current)=>
            high&&b2<Square((current==1?470:410)*SceneDetail.Facades)?1:b2<Square((current==2?1600:1460)*(high?1:.78f)*SceneDetail.Facades)?2:3;

        void PredictCamera(Vector3 eye,Vector3 focus,bool high,bool initial){
            var delta=eye-lastEye;var shift=focus-lastFocus;
            float dt=Time.unscaledDeltaTime;
            candidate=-1;bestScore=float.PositiveInfinity;
            // Do not extrapolate a load, map jump, a quality switch or an
            // interior cut. A changed target still takes the normal fast path.
            predicting=allowPrediction&&!initial&&!syncOnly&&workers.Length>1&&hiddenLot<0&&lastHigh==high&&
                dt>0&&dt<.2f&&delta.sqrMagnitude<Square(200)&&shift.sqrMagnitude<Square(200);
            lastEye=eye;lastFocus=focus;lastHigh=high;
            if(!predicting){eyeLead=focusLead=default;return;}
            float horizon=.32f/Max(dt,1f/240);
            float weight=Clamp(dt*22,.18f,1);
            eyeLead=Vector3.Lerp(eyeLead,Vector3.ClampMagnitude(delta*horizon,360),weight);
            focusLead=Vector3.Lerp(focusLead,Vector3.ClampMagnitude(shift*horizon,360),weight);
            if(Max(eyeLead.sqrMagnitude,focusLead.sqrMagnitude)<4){predicting=false;return;}
            predictedEye=eye+eyeLead;predictedFocus=focus+focusLead;
            predictedRange=ViewRange((predictedEye-predictedFocus).magnitude);
        }

        // Only consider districts for which there is no current demand.
        // No speculative mesh reaches the renderer or goes into the GPU cache.
        // A completed job keeps its worker's existing staging lists until used.
        void ConsiderPrediction(int i,float x,float z,bool high,int current){
            if(!predicting||dirty[i]){CancelDistrict(i);return;}
            var center=new Vector3(x,0,z);
            float range=predictedRange+(current!=0?Span*Grid.Size*.5f:0);
            float d2=Square(x-predictedFocus.x)+Square(z-predictedFocus.z);
            if(d2>range*range){CancelDistrict(i);return;}
            int level=TargetLevel((center-predictedEye).sqrMagnitude,high,current);
            if(level==current||(previousDetail[i]==level&&previous[i])){
                CancelDistrict(i);return;
            }
            var job=pending[i];
            if(job!=null){
                if(job.speculative&&job.lod==level)return;
                CancelDistrict(i);
            }
            // A detail crossing closest to the predicted focus wins the spare
            // worker ahead of a peripheral tile at the distant edge of the map.
            if(d2>=bestScore)return;
            candidate=i;candidateLevel=level;bestScore=d2;
        }
    }
}
