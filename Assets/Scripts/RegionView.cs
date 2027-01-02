using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.RealRegion;
using Object=UnityEngine.Object;
namespace Haven
{
    // One solid mesh and an optional vegetation batch per district. Detail changes and demolition never rebuild the entire region.
    sealed partial class RegionView:IDisposable
    {
        readonly Transform root;
        readonly Material finish=new Material(Resources.Load<Shader>("AtlasGeometry"));
        readonly Material streetFinish;
        Material FinishFor(int lod)=>lod==1 && streetFinish ? streetFinish : finish;
        Tile[] tiles;
        internal void Show(Tile[] map)=>tiles=map;
        readonly RealRegion source;
        readonly PlantBatch mainPlants;
        readonly Geo geometry=new Geo();
        readonly Plane[] visiblePlanes=new Plane[6];
        readonly MeshFilter[] filters=new MeshFilter[Chunks];
        readonly MeshRenderer[] districtRenderers=new MeshRenderer[Chunks];
        readonly Bounds[] districtBounds=new Bounds[Chunks],cachedBounds=new Bounds[Chunks];
        readonly int[] activeBytes=new int[Chunks];
        readonly Mesh[] meshes=new Mesh[Chunks];
        readonly byte[] detail=new byte[Chunks];
        readonly bool[] dirty=new bool[Chunks],shown=new bool[Chunks];
        readonly Mesh landmark,landmarkPlants;
        readonly Geo monument;
        readonly Transform monumentTransform;
        readonly int landmarkLot;
        public RegionView(Transform parent,Tile[] lots,Material city,float[] heights,Material surfaces,Material foliage){
            this.foliage=foliage;
            if(foliage){
                mainPlants=new PlantBatch();
                finish.EnableKeyword("GARDEN_TURF");
                finish.SetTexture("_LawnMap",foliage.GetTexture("_Grass"));
            }
            if(surfaces){
                // A long road can pass under the camera even if its owning
                // district is still displaying a distant building mesh.
                finish.SetFloat("_RoadSurvey",1);
                finish.SetTexture("_Asphalt",surfaces.GetTexture("_Asphalt"));
                finish.SetTexture("_Aggregate",surfaces.GetTexture("_Aggregate"));
                streetFinish=new Material(finish);
                streetFinish.EnableKeyword("URBAN_SURFACES");
                streetFinish.SetTexture("_Fabric",Resources.Load<Texture2DArray>("Eastbank/fabric"));
                foreach(string key in new[]{"_Asphalt","_Aggregate","_Pavers","_Concrete","_Brick"})
                    streetFinish.SetTexture(key,surfaces.GetTexture(key));
            }
            tiles=lots;root=parent;source=Current;
            if(!CityRendering.Reference&&!Mayor.PerfReference){
                // Paris has many medium-sized mapped districts. The old
                // per-mesh cutoff only admitted the sparse outskirts. Give
                // each district a fixed allowance for one readable overview
                // source and independently cap the GPU copies.
                bool paris=source.world==5&&!CityRendering.PriorOverview;
                readableLimit=retainLimit/(Chunks*(paris?1:4));
                grouped=new CityBlocks(root,Across,paris?retainLimit/2:retainLimit/3,meshes,filters,finish);
            }
            if(source.world==9)FindPlatforms();
            if(source.world==5||source.world==8||source.world==10||source.world==11){
                bool paris=source.world==5;
                var geo=new Geo{plants=mainPlants};
                if(source.world==10)MapMonuments.Basilica(geo);
                else if(source.world==11)MapMonuments.Spire(geo);
                else Landmarks.Draw(geo,paris?1:4,0);
                monument=geo;landmark=geo.Bake();
                var item=Create("Monument",city);item.sharedMesh=landmark;
                item.transform.position=source.world==11?source.pinnacle:new Vector3(source.focal.x,.01f,source.focal.z);
                if(paris || source.world==8 || source.world==10){
                    var lamps=new MaterialPropertyBlock();
                    lamps.SetFloat("_Floodlight",paris ? .77f:.52f);
                    item.GetComponent<MeshRenderer>().SetPropertyBlock(lamps);
                }
                if(mainPlants!=null&&mainPlants.Triangles>0){
                    landmarkPlants=new Mesh();
                    mainPlants.Upload(landmarkPlants);
                    landmarkPlants.UploadMeshData(true);
                    var garden=Create("Landmark planting",foliage);
                    garden.sharedMesh=landmarkPlants;
                    garden.transform.SetParent(item.transform,false);
                }
                geo.plants=null;
                monumentTransform=item.transform;
                // The initial camera target is offset from the actual Dubai
                // pinnacle. Use the model's address for both picking and UI.
                var at=monumentTransform.position;
                landmarkLot=Index(Clamp(RoundToInt(at.x/Size),0,N-1),Clamp(RoundToInt(at.z/Size),0,N-1));
                item.transform.localScale=Vector3.one*(paris?3.18f:1);
                item.transform.rotation=Quaternion.Euler(0,paris?36:source.world==8?5:0,0);
            }
            for(int i=0;i<Count;i++)if(tiles[i].mapped)heights[i]=source.heights[i];
        }
        internal int hiddenLot=-1;
        // Keep the previous mesh when crossing a detail boundary. A short
        // pan back or a wheel reversal then takes a mesh swap. Bound the
        // extra GPU storage even if the camera traverses the whole map.
        // Plant meshes travel with the corresponding district through every
        // cache swap. Parenting also hides the batch on cross-town jumps.
        readonly Material foliage;
        readonly MeshFilter[] greenery=new MeshFilter[Chunks];
        readonly Mesh[] leaves=new Mesh[Chunks],previousLeaves=new Mesh[Chunks];
        static void Release(ref Mesh mesh){
            if(mesh)Object.Destroy(mesh);
            mesh=null;
        }
        void ShowPlants(int i,Mesh mesh){
            leaves[i]=mesh;
            if(mesh&&!greenery[i]){
                greenery[i]=Create("Map plants "+i,foliage);
                greenery[i].transform.SetParent(filters[i].transform,false);
            }
            if(greenery[i])greenery[i].sharedMesh=mesh;
        }
        static void BeginDistrict(Geo g,int lod,PlantBatch batch){
            g.Clear();g.low=lod!=1;
            g.streetFocus=lod==1?(MappedArt.workerRegion??Current)?.surveyedStreets?.focus:null;
            g.plants=lod==3?null:batch;
            if(g.plants==null)return;
            batch.Reset();batch.Lod=lod==1?0:2;
        }
        readonly Mesh[] previous=new Mesh[Chunks];
        readonly byte[] previousDetail=new byte[Chunks];
        // Fixed links allow a zoom reversal to remove a district from the
        // middle of the eviction queue without scanning the city or allocating.
        readonly int[] older=new int[Chunks],newer=new int[Chunks],bytes=new int[Chunks];
        int oldest=-1,newest=-1;
        void Unlink(int i){
            int a=older[i],b=newer[i];
            if(a<0)oldest=b;else newer[a]=b;
            if(b<0)newest=a;else older[b]=a;
            retained-=bytes[i];
        }
        void Forget(int i){
            if(!previous[i])return;
            Unlink(i);
            cachedWalls[i]=null;
            Release(ref previousLeaves[i]);
            Object.Destroy(previous[i]);previous[i]=null;
        }
        void Remember(int i){
            Forget(i);
            if(!meshes[i])return;
            int cost=activeBytes[i];
            if(cost>retainLimit){Release(ref meshes[i]);Release(ref leaves[i]);return;}
            while(retained+cost>retainLimit)Forget(oldest);
            cachedWalls[i]=walls[i];
            cachedBounds[i]=districtBounds[i];
            previousLeaves[i]=leaves[i];previous[i]=meshes[i];previousDetail[i]=detail[i];
            older[i]=newest;newer[i]=-1;bytes[i]=cost;
            if(newest<0)oldest=i;else newer[newest]=i;
            newest=i;
            retained+=cost;
        }
        public void Invalidate(int tile){
            int i=Chunk(tile);
            CancelDistrict(i);
            settled=false;dirty[i]=true;Forget(i);
        }
        MeshFilter Create(string name,Material material){
            var go=new GameObject(name);go.transform.SetParent(root,false);
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
            return go.AddComponent<MeshFilter>();
        }
        // The active meshes already reside on the GPU. Reuse the exact
        // selection only after the last requested upload and speculative job
        // have drained. An edit, a lens/detail change or any camera movement
        // resumes the normal scheduling path immediately.
        internal readonly CityBlocks grouped;
        readonly int readableLimit;
        bool settled;
        int settledDetail;
        float settledRange;
        bool started;
        public void Render(Camera cam,float distance,bool high,bool initial=false){
            bool prime=initial&&!started&&!syncOnly&&workers.Length>1;
            started=true;
            int batch=0;
            if(initial)WatchDistricts(cam);
            Vector3 p=cam.transform.position;
            var aim=cam.transform.forward;
            var focus=p+aim*distance;
            if(settled&&!initial&&high==lastHigh&&SceneDetail.value==settledDetail&&
                distance==settledRange&&p.Equals(lastEye)&&focus.Equals(lastFocus))return;
            settled=false;
            if(source.surveyedStreets!=null)MoveStreetSurvey(p);
            double budget=initial?double.PositiveInfinity:Time.realtimeSinceStartupAsDouble+.0017;
            float far=ViewRange(distance);
            bool moving=(p-lastEye).sqrMagnitude>.36f||(focus-lastFocus).sqrMagnitude>.36f;
            PredictCamera(p,focus,high,initial);
            bool complete=!CityRendering.Reference&&!initial&&!predicting;
            int count=0,readyCount=0;
            requestCount=0;
            bool planesReady=false;
            // Build the destination first after a cross-town camera jump.
            // The same fixed frame budget covers both this patch and the rest.
            const int span=Span*Size;
            int cx=Clamp(FloorToInt((focus.x+8)/span),0,Across-1);
            int cz=Clamp(FloorToInt((focus.z+8)/span),0,Across-1);
            for(int order=-9;order<Chunks;order++){
                int i;
                if(order<0){
                    int slot=order==-9?4:order==-5?0:order+9;
                    int u=cx+slot%3-1,v=cz+slot/3-1;
                    if((uint)u>=Across||(uint)v>=Across)continue;
                    i=u+v*Across;
                }else{
                    i=order;
                    if(Abs(i%Across-cx)<=1&&Abs(i/Across-cz)<=1)continue;
                }
                if(source.regions[i]==null)continue;
                float x=(i%Across+.5f)*span-8,z=(i/Across+.5f)*span-8;
                float d2=(x-focus.x)*(x-focus.x)+(z-focus.z)*(z-focus.z);
                // Leave a half-district margin on the way out so repeated
                // small pans don't toggle entire renderer hierarchies.
                float range=shown[i]?far+span*.5f:far;
                if(d2>range*range){
                    if(shown[i]){ParkDistrict(i);complete=false;}
                    ConsiderPrediction(i,x,z,high,0);
                    continue;
                }
                float b2=(x-p.x)*(x-p.x)+(z-p.z)*(z-p.z)+p.y*p.y;
                int lod=TargetLevel(b2,high,detail[i]);
                if(greenery[i]){
                    bool visible=SceneDetail.Level(1)>0||b2<Square(680);
                    if(greenery[i].gameObject.activeSelf!=visible)greenery[i].gameObject.SetActive(visible);
                }
                if(detail[i]==lod&&!dirty[i]&&!streetRefresh[i]){
                    ConsiderPrediction(i,x,z,high,lod);
                    continue;
                }
                complete=false;
                var job=pending[i];
                if(job!=null&&(job.lod!=lod||initial||dirty[i]||syncOnly)){
                    CancelDistrict(i);job=null;
                }
                if(!dirty[i]&&!streetRefresh[i]&&previous[i]&&(previousDetail[i]==lod||detail[i]==0)){
                    RestoreDistrict(i);
                    if(detail[i]==lod){CancelDistrict(i);continue;}
                }
                if(job!=null&&job.speculative){
                    job.speculative=false;
                    job.promoted=true;
                }
                // Keep the displayed mesh (and picking LOD) until its replacement
                // is ready. Initial loading and edits still finish immediately.
                if(!initial&&!dirty[i]&&!syncOnly){
                    if(job!=null&&!job.done)continue;
                    if(job==null||job.error==null){
                        // A close district behind the camera can wait for a
                        // visible street. Build missing districts first after
                        // a jump, then refine the meshes already on screen.
                        if(!planesReady){
                            GeometryUtility.CalculateFrustumPlanes(cam,visiblePlanes);
                            planesReady=true;
                        }
                        var bounds=new Bounds(new Vector3(x,180,z),new Vector3(span+96,448,span+96));
                        bounds.center+=Vector3.up*CityGrade.Rise(bounds.center);
                        bool visible=GeometryUtility.TestPlanesAABB(visiblePlanes,bounds);
                        float priority=d2+(visible?0:far*far*2);
                        if(detail[i]!=0){
                            // Keep missing visible geometry first, then the
                            // one partially filled replacement, then new work.
                            priority=job!=null&&job==copying?far*far:priority+far*far+1;
                        }
                        if(job==null)RequestDistrict(i,lod,priority);
                        else PrioritizeUpload(job,priority,readyCount++);
                        continue;
                    }
                    Debug.LogException(job.error);
                    syncOnly=true;
                    CancelDistrict(i);job=null;
                }
                if(!dirty[i]&&!initial&&count>0&&(count>=10||Time.realtimeSinceStartupAsDouble>budget))continue;
                // During the first load reuse the streaming buffers in small
                // batches. Mesh creation and publication stay on Unity's thread.
                if(prime){
                    var slot=workers[batch]??=new DistrictJob(source,mainPlants!=null);
                    slot.Prepare(i,lod,tiles,hiddenLot,false);
                    if(++batch==workers.Length){PublishBatch(batch);batch=0;}
                    continue;
                }
                PublishDistrict(i,lod,job);
                count++;
            }
            if(batch>0)PublishBatch(batch);
            if(readyCount>0&&(count==0||Time.realtimeSinceStartupAsDouble<budget))
                PublishReady(readyCount,moving,budget);
            DispatchDistricts(budget);
            if(!moving&&!predicting&&grouped?.Pending==true)
                grouped.Join(Math.Min(budget,Time.realtimeSinceStartupAsDouble+.00035));
            if(complete&&grouped?.Pending!=true&&copying==null&&requestCount==0&&Array.TrueForAll(pending,job=>job==null)){
                settled=true;settledRange=distance;settledDetail=SceneDetail.value;
            }
        }
        void PublishBatch(int count){
            System.Threading.Tasks.Parallel.For(0,count,j=>DistrictJob.Build(workers[j]));
            for(int j=0;j<count;j++){
                var job=workers[j];
                if(job.error!=null)throw new InvalidOperationException("Initial district "+job.index,job.error);
                PublishDistrict(job.index,job.lod,job);
            }
        }
        void PublishDistrict(int i,int lod,DistrictJob job){
            Geo ready;
            if(job!=null){
                ready=job.buffer;
                if(job.promoted)prefetchHits++;
                pending[i]=null;job.index=-1;
            }else{
                BeginDistrict(geometry,lod,mainPlants);
                foreach(var f in source.regions[i]){
                    if(f.type==1 && (f.tile==hiddenLot || !tiles[f.tile].mapped))continue;
                    Emit(geometry,f,lod);
                    geometry.MarkFeature(f);
                }
                MappedArt.Canopy(geometry,source,i,lod);
                ready=geometry;
            }
            var solidUpload=job==null?ready.PrepareDistrict():job.solidUpload;
            bool staged=job!=null&&job==copying;
            var m=staged?stagedSolid:new Mesh();
            if(!staged){
                if(solidUpload.Ready)solidUpload.Write(m);
                else ready.Write(m);
            }
            // Retain only small overview sources for grouping. Bound extra
            // CPU mesh data across active and parked districts together.
            bool readable=grouped!=null&&lod==3&&MeshBytes(m)<=readableLimit;
            if(source.grade!=null){
                var box=m.bounds;box.Expand(new Vector3(0,1050,0));m.bounds=box;
            }
            m.UploadMeshData(!readable);
            grouped?.Split(i);
            uploads++;
            if(!filters[i]){
                filters[i]=Create("Map district "+i,FinishFor(lod));
                districtRenderers[i]=filters[i].GetComponent<MeshRenderer>();
            }else{
                if(detail[i]!=lod)districtRenderers[i].sharedMaterial=FinishFor(lod);
                if(!shown[i])filters[i].gameObject.SetActive(true);
            }
            if(dirty[i]||streetRefresh[i]){Release(ref meshes[i]);Release(ref leaves[i]);streetRefresh[i]=false;}
            else Remember(i);
            Mesh plantsMesh=null;
            if(ready.plants!=null&&ready.plants.Triangles>0){
                plantsMesh=staged?stagedPlants:new Mesh();
                if(!staged){
                    var plantUpload=job==null?ready.plants.PrepareDistrict():job.plantUpload;
                    plantUpload.Write(plantsMesh);
                }
                if(source.grade!=null){
                    var box=plantsMesh.bounds;box.Expand(new Vector3(0,1050,0));plantsMesh.bounds=box;
                }
                plantsMesh.UploadMeshData(true);
            }
            if(staged){
                copying=null;stagedSolid=stagedPlants=null;
            }
            ShowPlants(i,plantsMesh);
            detail[i]=(byte)lod;dirty[i]=false;shown[i]=true;
            walls[i]=lod==3?null:job==null?ready.GatherWalls():job.walls;
            // Sample immutable native metadata once, never on a zoom reversal.
            activeBytes[i]=MeshBytes(m)+MeshBytes(plantsMesh)+64*(walls[i]?.Length??0);
            districtBounds[i]=m.bounds;
            filters[i].sharedMesh=meshes[i]=m;
        }
        static float Square(float v)=>v*v;
        public void Dispose(){
            grouped?.Dispose();
            StopWatching();
            DropCopy();
            foreach(var job in workers)if(job!=null)job.cancelled=true;
            foreach(Mesh m in leaves)if(m)Object.Destroy(m);
            foreach(Mesh m in previousLeaves)if(m)Object.Destroy(m);
            foreach(Mesh m in previous)if(m)Object.Destroy(m);
            foreach(Mesh m in meshes)if(m)Object.Destroy(m);
            foreach(var train in platforms)if(train!=null)Object.Destroy(train.carriage);
            if(landmark)Object.Destroy(landmark);
            if(landmarkPlants)Object.Destroy(landmarkPlants);
            if(streetFinish)Object.Destroy(streetFinish);
            Object.Destroy(finish);
        }
    }
}
