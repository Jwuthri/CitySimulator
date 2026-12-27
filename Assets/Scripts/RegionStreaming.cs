using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static Haven.RealRegion;

namespace Haven
{
    // Large districts already have separate, densely packed channel lists.
    // SetVertices/SetNormals/SetColors progressively repack the whole mesh.
    // Instead give each channel its own stream and compute bounds on the
    // geometry worker. Small batches keep Unity's compact 16-bit path.
    internal readonly struct DistrictUpload
    {
        static readonly VertexAttributeDescriptor[] solid={
            new(VertexAttribute.Position,VertexAttributeFormat.Float32,3,0),
            new(VertexAttribute.Normal,VertexAttributeFormat.Float32,3,1),
            new(VertexAttribute.Color,VertexAttributeFormat.UNorm8,4,2)
        };
        static readonly VertexAttributeDescriptor[] mapped={
            solid[0],solid[1],solid[2],
            new(VertexAttribute.TexCoord1,VertexAttributeFormat.Float32,1,3)
        };
        static readonly VertexAttributeDescriptor[] foliage={
            solid[0],solid[1],solid[2],
            new(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,3,3)
        };

        readonly List<Vector3> positions,normals,uv;
        readonly List<Color32> colors;
        readonly List<float> lots;
        readonly List<int> indices;
        readonly Bounds bounds;
        internal bool Ready=>positions!=null;

        internal DistrictUpload(List<Vector3> positions,List<Vector3> normals,
            List<Color32> colors,List<int> indices,List<Vector3> uv=null,List<float> lots=null)
        {
            this.positions=positions;
            this.normals=normals;
            this.colors=colors;
            this.indices=indices;
            this.uv=uv;this.lots=lots;
            var lo=positions[0];var hi=lo;
            for(int i=1;i<positions.Count;i++){
                var p=positions[i];
                if(p.x<lo.x)lo.x=p.x;
                if(p.x>hi.x)hi.x=p.x;
                if(p.y<lo.y)lo.y=p.y;
                if(p.y>hi.y)hi.y=p.y;
                if(p.z<lo.z)lo.z=p.z;
                if(p.z>hi.z)hi.z=p.z;
            }
            var box=new Bounds();
            box.SetMinMax(lo,hi);
            bounds=box;
        }

        // Main thread only. Each Set*BufferData copies into Unity-owned
        // storage before returning. DispatchDistricts may then reuse the lists.
        internal void Write(Mesh mesh){
            int n=positions.Count;
            const MeshUpdateFlags flags=MeshUpdateFlags.DontRecalculateBounds;
            mesh.SetVertexBufferParams(n,lots!=null?mapped:uv==null?solid:foliage);
            mesh.SetVertexBufferData(positions,0,0,n,0,flags);
            mesh.SetVertexBufferData(normals,0,0,n,1,flags);
            mesh.SetVertexBufferData(colors,0,0,n,2,flags);
            if(lots!=null)mesh.SetVertexBufferData(lots,0,0,n,3,flags);
            else if(uv!=null)mesh.SetVertexBufferData(uv,0,0,n,3,flags);
            mesh.SetIndexBufferParams(indices.Count,IndexFormat.UInt32);
            mesh.SetIndexBufferData(indices,0,0,indices.Count,flags);
            mesh.subMeshCount=1;
            mesh.SetSubMesh(0,new SubMeshDescriptor(0,indices.Count){
                bounds=bounds,vertexCount=n
            },flags);
            mesh.bounds=bounds;
        }
#if UNITY_EDITOR
        internal void CheckAgainst(Mesh reference){
            var actual=new Mesh();
            try{
                Write(actual);
                var a=new List<Vector3>();var b=new List<Vector3>();
                if(uv!=null){reference.GetUVs(0,a);actual.GetUVs(0,b);}
                if(!System.Linq.Enumerable.SequenceEqual(reference.vertices,actual.vertices)||
                   !System.Linq.Enumerable.SequenceEqual(reference.normals,actual.normals)||
                   !System.Linq.Enumerable.SequenceEqual(reference.colors32,actual.colors32)||
                   !System.Linq.Enumerable.SequenceEqual(reference.triangles,actual.triangles)||
                   !System.Linq.Enumerable.SequenceEqual(a,b)||
                   (actual.bounds.min-reference.bounds.min).sqrMagnitude>1e-6f||
                   (actual.bounds.max-reference.bounds.max).sqrMagnitude>1e-6f)
                    throw new Exception("District stream mismatch");
            }finally{UnityEngine.Object.DestroyImmediate(actual);}
        }
#endif
    }

    sealed partial class RegionView
    {
        // Jobs own only managed buffers and an immutable survey. Snapshot the
        // 16x16 building visibility bits before queueing, including cutaways.
        sealed class DistrictJob
        {
            public readonly Geo buffer=new Geo();
            public DistrictUpload solidUpload,plantUpload;
            public DistrictWall[] walls;
            readonly bool[] visible=new bool[Span*Span];
            readonly RealRegion map;
            public int index=-1,lod;
            public volatile bool done,cancelled;
            public bool speculative,promoted;
            public Exception error;

            readonly PlantBatch plants;
            public DistrictJob(RealRegion source,bool textured){
                map=source;
                if(textured)plants=new PlantBatch();
            }

            public void Prepare(int district,int level,Tile[] tiles,int hidden,bool prediction){
                speculative=prediction;promoted=false;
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
                        g.MarkFeature(f);
                    }
                    if(!job.cancelled){
                        job.walls=job.lod==3?null:g.GatherWalls();
                        job.solidUpload=g.PrepareDistrict();
                        job.plantUpload=g.plants==null?default:g.plants.PrepareDistrict();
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

        bool QueueDistrict(DistrictJob job,int index,int level,bool prediction){
            job.Prepare(index,level,tiles,hiddenLot,prediction);
            if(!ThreadPool.QueueUserWorkItem(DistrictJob.Build,job)){
                job.index=-1;
                syncOnly=true;
                return false;
            }
            pending[index]=job;
            return true;
        }

        void DispatchDistricts(double budget){
            if(syncOnly)return;
            int next=0,forecast=0;
            DistrictJob spare=null;
            for(int i=0;i<workers.Length;i++){
                var job=workers[i];
                if(job!=null&&job.index>=0&&(!job.cancelled||!job.done)){
                    if(job.speculative&&!job.cancelled)forecast++;
                    continue;
                }
                if(next<requestCount){
                    job??=workers[i]=new DistrictJob(source,mainPlants!=null);
                    var request=requests[next++];
                    if(!QueueDistrict(job,request.index,request.lod,false))return;
                }else if(candidate>=0&&spare==null){
                    spare=job??=workers[i]=new DistrictJob(source,mainPlants!=null);
                }
            }
            // Reclaim speculative staging buffers first on a jump. The volatile
            // completion flag must be seen before a worker can be reused.
            if(next<requestCount){
                foreach(var job in workers){
                    if(job==null||!job.speculative||job.cancelled||job.index<0)continue;
                    CancelDistrict(job.index);
                    if(!job.done)continue;
                    var request=requests[next++];
                    if(!QueueDistrict(job,request.index,request.lod,false)||next==requestCount)return;
                }
                return;
            }
            // At most one new prediction per frame. Keep at least half the
            // workers available for visible uploads and newly requested LODs.
            if(spare!=null&&forecast<workers.Length/2&&Time.realtimeSinceStartupAsDouble<budget&&
               QueueDistrict(spare,candidate,candidateLevel,true))prefetches++;
        }
    }
}
