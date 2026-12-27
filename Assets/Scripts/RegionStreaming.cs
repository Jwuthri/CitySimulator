using System;
using System.Threading;
using static Haven.Grid;
using static Haven.RealRegion;

namespace Haven
{
    sealed partial class RegionView
    {
        // Jobs own only managed buffers and an immutable survey. Snapshot the
        // 16x16 building visibility bits before queueing, including cutaways.
        sealed class DistrictJob
        {
            public readonly Geo buffer=new Geo();
            readonly bool[] visible=new bool[Span*Span];
            readonly RealRegion map;
            public int index=-1,lod;
            public volatile bool done,cancelled;
            public Exception error;

            readonly PlantBatch plants;
            public DistrictJob(RealRegion source,bool textured){
                map=source;
                if(textured)plants=new PlantBatch();
            }

            public void Prepare(int district,int level,Tile[] tiles,int hidden){
                index=district;lod=level;
                int first=district%Across*Span+district/Across*Span*N;
                for(int z=0;z<Span;z++)
                for(int x=0;x<Span;x++){
                    int id=first+z*N+x;
                    visible[z*Span+x]=id!=hidden&&tiles[id].mapped;
                }
                error=null;cancelled=false;done=false;
            }

            public static readonly WaitCallback Build=state=>{
                var job=(DistrictJob)state;
                try{
                    MappedArt.workerRegion=job.map;
                    var g=job.buffer;
                    BeginDistrict(g,job.lod,job.plants);
                    foreach(var f in job.map.regions[job.index]){
                        if(job.cancelled)break;
                        if(f.type==1&&!job.visible[f.tile%Span+f.tile/N%Span*Span])continue;
                        if(job.lod==3)MappedArt.Distant(g,f,job.map.world);
                        else MappedArt.Draw(g,f,job.map.world);
                    }
                }catch(Exception e){
                    job.error=e;
                }finally{
                    MappedArt.workerRegion=null;
                    // Publish all writes before the main thread uploads or
                    // reuses this slot. No worker touches the job after this.
                    job.done=true;
                }
            };
        }

        readonly DistrictJob[] pending=new DistrictJob[Chunks];
        const int MaxWorkers=4;
        readonly DistrictJob[] workers=new DistrictJob[Math.Max(1,Math.Min(MaxWorkers,Environment.ProcessorCount/2))];
        readonly (int index,int lod,float distance)[] requests=new (int,int,float)[MaxWorkers];
        int requestCount;
        bool syncOnly;

        void CancelDistrict(int i){
            var job=pending[i];
            if(job==null)return;
            job.cancelled=true;
            pending[i]=null;
        }

        // Keep just the nearest candidates this frame. Never build a FIFO of
        // hundreds of obsolete chunks when the camera crosses town.
        void RequestDistrict(int index,int lod,float distance){
            int at=requestCount;
            while(at>0&&requests[at-1].distance>distance)at--;
            if(at>=workers.Length)return;
            if(requestCount<workers.Length)requestCount++;
            for(int i=requestCount-1;i>at;i--)requests[i]=requests[i-1];
            requests[at]=(index,lod,distance);
        }

        void DispatchDistricts(){
            if(syncOnly)return;
            int next=0;
            for(int i=0;i<workers.Length&&next<requestCount;i++){
                var job=workers[i]??=new DistrictJob(source,mainPlants!=null);
                if(job.index>=0&&(!job.cancelled||!job.done))continue;
                var request=requests[next++];
                job.Prepare(request.index,request.lod,tiles,hiddenLot);
                if(!ThreadPool.QueueUserWorkItem(DistrictJob.Build,job)){
                    syncOnly=true;
                    return;
                }
                pending[request.index]=job;
            }
        }
    }
}
