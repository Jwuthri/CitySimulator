using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    /// <summary>
    /// Pooled visible trips sample the simulated road loads. The city simulation
    /// remains authoritative even when the number of visible trips is capped.
    /// </summary>
    public sealed class Transit : IDisposable
    {
        const int MaxCars = 384, MaxWalkers = 480, MaxAgents = MaxCars + MaxWalkers;
        const int MaxDepth = 32;
        const int Residential = 1, Business = 2;
        public bool[] BusLanes { get; set; }
        static readonly int[] Offset = { Grid.N, 1, -Grid.N, -1 };
        static readonly Vector3[] Axis = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        struct Trip
        {
            public bool active, goingHome;
            public int tile, entering, leaving, step, length, model;
            public float lane, speed, progress, held, gait, segmentLength;
        }

        readonly Tile[] map;
        readonly Material material;
        readonly Mesh[] models;
        readonly int[] counts = new int[TransitModels.Count];
        readonly Matrix4x4[][] instances = new Matrix4x4[TransitModels.Count][];
        readonly Plane[] planes = new Plane[6];
        readonly WaterRoutes boats;
        readonly MappedFlow mapped;
        readonly byte[] links = new byte[Grid.Count];
        readonly byte[] destinations = new byte[Grid.Count];
        readonly int[] roads = new int[Grid.Count];
        readonly Trip[] trips = new Trip[MaxAgents];
        readonly byte[] routes = new byte[MaxAgents * MaxDepth];
        readonly int[] laneOwners = new int[Grid.Count * 4];
        readonly int[] queue = new int[Grid.Count];
        readonly uint[] visited = new uint[Grid.Count];
        readonly byte[] from = new byte[Grid.Count];
        readonly byte[] depth = new byte[Grid.Count];
        Vector3 eye;
        internal float ViewHeight=>eye.y;
        internal int VesselCount=>boats.Count;
        int roadCount, cars, walkers;
        uint seed = 4815, search;
        float refreshIn, focusIn;
        const int FocusRadius=17, FocusSize=2*FocusRadius+1;
        readonly int[] nearby=new int[FocusSize*FocusSize];

        public Transit(Tile[] map, Material material)
        {
            this.map = map;
            this.material = material;
            models = TransitModels.Build();
            for(int i=0;i<instances.Length;i++)
                instances[i]=new Matrix4x4[MaxWalkers];
            boats = new WaterRoutes(map);
            if(RealRegion.Active)mapped=new MappedFlow(map);
            Refresh();
        }

        // Roads that survive an edit retain their existing traffic. Only trips
        // whose route has been cut need to be replaced.
        public void Refresh()
        {
            mapped?.Changed();
            roadCount=0;
            focusIn=0;
            for(int tile=0;tile<Grid.Count;tile++)
            {
                int mask=map[tile].kind!=Kind.Road ? 0 : Streets.Links(map,tile%Grid.N,tile/Grid.N);
                // Never mix rasterized and measured road geometry. Custom
                // streets built in imported cities keep the native grid solver.
                if(mapped!=null && mask!=0)
                {
                    if(map[tile].mapped)mask=0;
                    else for(int d=0;d<4;d++)
                        if((mask&(1<<d))!=0 && map[tile+Offset[d]].mapped)mask&=~(1<<d);
                }
                links[tile]=(byte)mask;
                if (mask!=0) roads[roadCount++]=tile;
            }
            Array.Clear(laneOwners,0,laneOwners.Length);
            for(int i=0;i<trips.Length;i++)
            {
                ref Trip t=ref trips[i];
                if(!t.active) continue;
                int tile=t.tile;
                t.segmentLength=0;
                t.active=(links[tile] & (1<<(t.entering^2)))!=0;
                for(int k=t.step;k<t.length && t.active;k++)
                {
                    int dir=routes[i*MaxDepth+k];
                    if((links[tile] & (1<<dir))==0) t.active=false;
                    else tile+=Offset[dir];
                }
                if(t.active && i<MaxCars)
                {
                    int key=Lane(t.tile,t.entering);
                    if(laneOwners[key]!=0) t.active=false;
                    else laneOwners[key]=i+1;
                }
            }
            UpdateDemand();
            boats.Refresh();
        }

        void UpdateDemand()
        {
            refreshIn=4;
            int frontages=0, footfall=0, load=0;
            for(int j=0;j<roadCount;j++)
            {
                int i=roads[j], x=i%Grid.N, z=i/Grid.N;
                int purpose=0;
                if(map[i].land!=Land.Sea)
                {
                    for(int d=0;d<4;d++)
                    {
                        int u=x+(int)Axis[d].x, v=z+(int)Axis[d].z;
                        if(!Grid.Inside(u,v)) continue;
                        ref Tile lot=ref map[Grid.Index(u,v)];
                        if(lot.kind==Kind.Homes && lot.level>0) purpose|=Residential;
                        if(lot.kind>=Kind.Shops && (!Grid.Zoned(lot.kind) || lot.level>0)) purpose|=Business;
                        if(lot.kind==Kind.Park || lot.kind==Kind.School || lot.kind==Kind.Shops && lot.level>0)
                            footfall++;
                    }
                }
                if(purpose!=0) frontages++;
                destinations[i]=(byte)purpose;
                load+=map[i].traffic;
            }
            // No cars are spawned just for laying down an empty stretch of road.
            // Leave space to circulate, even on a two-block dead end.
            int capacity=Math.Min(MaxCars,(roadCount+1)/2);
            int wantedCars=Math.Min(capacity, (frontages*7 + load/7 + 7)/20);
            int wantedWalkers=Math.Min(MaxWalkers, (frontages+footfall+1)/2);
            if(mapped!=null)
            {
                wantedCars=Math.Min(wantedCars,MaxCars/2);
                wantedWalkers=Math.Min(wantedWalkers,MaxWalkers/2);
            }
            for(int i=wantedCars;i<cars;i++)
            {
                ref Trip t=ref trips[i];
                if(t.active) laneOwners[Lane(t.tile,t.entering)]=0;
                t.active=false;
            }
            for(int i=wantedWalkers;i<walkers;i++) trips[MaxCars+i].active=false;
            cars=wantedCars;
            walkers=wantedWalkers;
        }

        int RandomIndex(int limit)
        {
            seed=Geo.Hash(seed+1);
            return (int)(seed%(uint)limit);
        }

        int Lane(int tile,int dir)
        {
            // Share one reservation across conflicting junction approaches;
            // two-way through traffic keeps separate lanes in regular blocks.
            int mask=links[tile];
            return tile*4 + (Streets.Intersection(mask) || (mask&(mask-1))==0 ? 0:dir);
        }

        // A bounded BFS picks a shortest route with a preference for built
        // destinations at a plausible distance. No per-search allocations.
        bool Plan(int slot,ref Trip t,bool start)
        {
            bool walk=slot>=MaxCars;
            int desired=walk?2+RandomIndex(5):6+RandomIndex(14);
            int range=walk?10:MaxDepth;
            int purpose=t.goingHome?Residential:Business;
            int best=-1, score=int.MinValue, head=0, tail=1;
            if(++search==0)
            {
                Array.Clear(visited,0,visited.Length);
                search=1;
            }
            visited[t.tile]=search;
            depth[t.tile]=0;
            queue[0]=t.tile;
            int priority=RandomIndex(4);
            while(head<tail)
            {
                int current=queue[head++];
                int dist=depth[current];
                if(dist>0)
                {
                    int local=(destinations[current]&purpose)!=0?12:destinations[current]!=0?4:0;
                    int quality=local-Math.Abs(dist-desired);
                    if(quality>score)
                    {
                        score=quality;
                        best=current;
                        if(score==12) break;
                    }
                    if(dist==range || dist>desired+12-score) break;
                }
                int available=links[current];
                if(dist==0 && !start && (available&(available-1))!=0)
                    available&=~(1<<(t.entering^2));
                for(int j=0;j<4;j++)
                {
                    int dir=(j+priority)&3;
                    if((available&(1<<dir))==0) continue;
                    int next=current+Offset[dir];
                    if(visited[next]==search) continue;
                    visited[next]=search;
                    from[next]=(byte)dir;
                    depth[next]=(byte)(dist+1);
                    queue[tail++]=next;
                }
            }
            if(best<0) return false;
            t.length=depth[best];
            for(int k=t.length-1;k>=0;k--)
            {
                byte dir=from[best];
                routes[slot*MaxDepth+k]=dir;
                best-=Offset[dir];
            }
            t.step=0;
            t.leaving=routes[slot*MaxDepth];
            return true;
        }

        bool BusPresent(int tile,int direction)
        {
            if(BusLanes==null) return false;
            int start=tile*4;
            if(!Streets.Intersection(links[tile])) return BusLanes[start+direction];
            return BusLanes[start] || BusLanes[start+1] || BusLanes[start+2] || BusLanes[start+3];
        }

        // On a large map, shift a fraction of the bounded visual pool to the
        // district being viewed. Only recycle representatives past draw range.
        // This never changes the traffic loads calculated by the simulation.
        void Focus(Vector3 target)
        {
            int x=Mathf.RoundToInt(target.x/Grid.Size), z=Mathf.RoundToInt(target.z/Grid.Size);
            int count=0;
            for(int v=Math.Max(0,z-FocusRadius);v<=Math.Min(Grid.N-1,z+FocusRadius);v++)
            for(int u=Math.Max(0,x-FocusRadius);u<=Math.Min(Grid.N-1,x+FocusRadius);u++)
            {
                int id=Grid.Index(u,v);
                if(links[id]!=0 && (destinations[id]!=0 || map[id].traffic>0)) nearby[count++]=id;
            }
            if(count<18) return;
            int demandCars=Math.Min(cars/2,count/3),demandWalkers=Math.Min(walkers/2,count/2);
            for(int slot=0;slot<MaxAgents;slot++)
            {
                ref Trip t=ref trips[slot];
                if(!t.active || Math.Abs(t.tile%Grid.N-x)>FocusRadius || Math.Abs(t.tile/Grid.N-z)>FocusRadius)continue;
                if(slot<MaxCars)demandCars--;else demandWalkers--;
            }
            int budget=36;
            for(int i=0;i<cars+walkers && budget>0;i++)
            {
                bool walk=i>=cars;
                if(walk?demandWalkers<=0:demandCars<=0)continue;
                int slot=walk?MaxCars+i-cars:i;
                ref Trip t=ref trips[slot];
                if(t.active)
                {
                    Vector3 at=Grid.Pos(t.tile%Grid.N,t.tile/Grid.N);
                    if((eye-at).sqrMagnitude<(walk?360*360:1100*1100))continue;
                    if(!walk)laneOwners[Lane(t.tile,t.entering)]=0;
                    t.active=false;
                }
                Spawn(slot,ref t,count);
                if(walk)demandWalkers--;else demandCars--;
                budget--;
            }
        }

        void Spawn(int slot,ref Trip t,int closeCount=0)
        {
            if(roadCount==0) return;
            bool walk=slot>=MaxCars;
            for(int attempt=0;attempt<4;attempt++)
            {
                int best=-1, score=-1;
                for(int j=0;j<5;j++)
                {
                    int candidate=closeCount>0 ? nearby[RandomIndex(closeCount)] : roads[RandomIndex(roadCount)];
                    int value=(destinations[candidate]!=0?50:0)
                              + (walk?0:map[candidate].traffic)+RandomIndex(35);
                    if(value>score) { best=candidate; score=value; }
                }
                t.tile=best;
                t.goingHome=destinations[best]==Business ||
                             (destinations[best]!=Residential && RandomIndex(2)==0);
                if(!Plan(slot,ref t,true)) continue;
                int mask=links[best];
                int entering=t.leaving;
                // Prefer entering in a straight line, then turns, then U-turn.
                for(int j=0;j<4;j++)
                {
                    int dir=(t.leaving+(j==2?3:j==3?2:j))&3;
                    if((mask & (1<<(dir^2)))==0) continue;
                    entering=dir;
                    break;
                }
                int key=Lane(best,entering);
                if(!walk && (laneOwners[key]!=0 || BusPresent(best,entering))) continue;
                if(!walk) laneOwners[key]=slot+1;
                t.active=true;
                t.entering=entering;
                t.progress=.11f+RandomIndex(56)*.01f;
                t.held=0;
                t.gait=RandomIndex(20)*.1f;
                t.model=walk?TransitModels.Pedestrian+2*RandomIndex(4):RandomIndex(TransitModels.Pedestrian);
                t.segmentLength=0;
                t.lane=walk?4.89f+RandomIndex(50)*.01f:1.74f;
                t.speed=walk?1.02f+RandomIndex(72)*.01f:7.08f+RandomIndex(297)*.01f;
                return;
            }
        }

        void Advance(int slot,ref Trip t,float dt)
        {
            bool walk=slot>=MaxCars;
            int turn=(t.leaving-t.entering)&3;
            if(t.segmentLength==0)
                t.segmentLength=Curves.Travel(map,t.tile,t.entering,t.leaving,t.lane);
            float length=t.segmentLength;
            float speed=t.speed;
            if(!walk)
            {
                speed*=1-.0056f*map[t.tile].traffic;
                if(turn!=0 && !Curves.Curved(map[t.tile])) speed*=.72f;
                if(BusPresent(t.tile,t.entering))
                {
                    laneOwners[Lane(t.tile,t.entering)]=0;
                    t.active=false;
                    return;
                }
            }
            float move=dt*speed;
            t.gait=(t.gait+move*1.6f)%2;
            float progress=t.progress+move/length;
            int next=t.tile+Offset[t.leaving];
            int gate=Lane(next,t.leaving);
            // Give public transport priority and extra space at the stop line.
            bool bus=!walk && BusPresent(next,t.leaving);
            float stop=Mathf.Max(.4f,1f-(bus?6.0f:4.72f)/length);
            if(!walk && progress>stop && (laneOwners[gate]!=0 || bus))
            {
                // Hold the stop line. Recycle a blocked representative after
                // sustained gridlock instead of driving it through other cars.
                t.progress=Mathf.Max(stop,t.progress);
                t.held+=dt;
                if(t.held>7.5f)
                {
                    laneOwners[Lane(t.tile,t.entering)]=0;
                    t.active=false;
                }
                return;
            }
            t.held=0;
            t.progress=progress;
            if(progress<1) return;
            if(!walk)
            {
                laneOwners[Lane(t.tile,t.entering)]=0;
                laneOwners[gate]=slot+1;
            }
            t.segmentLength=0;
            t.progress=progress-1;
            t.entering=t.leaving;
            t.tile=next;
            if(++t.step<t.length)
                t.leaving=routes[slot*MaxDepth+t.step];
            else
            {
                t.goingHome=!t.goingHome;
                if(!Plan(slot,ref t,false))
                {
                    if(!walk) laneOwners[gate]=0;
                    t.active=false;
                }
            }
        }

        void DrawTrip(ref Trip t)
        {
            int model=t.model;
            bool walk=model>=TransitModels.Pedestrian;
            Vector3 center=Grid.Pos(t.tile%Grid.N,t.tile/Grid.N);
            if((eye-center).sqrMagnitude>(walk?360f*360:1100f*1100)) return;
            Curves.Sample(map,t.tile,t.entering,t.leaving,t.progress,t.lane,out var pos,out var direction);
            if(walk)
            {
                model+=(int)t.gait;
                pos.y+=.035f*Mathf.Abs(Mathf.Sin(t.gait*Mathf.PI));
            }
            Submit(model,pos,direction);
        }

        internal void Submit(int model,Vector3 position,Vector3 direction)
        {
            float extent=model>=TransitModels.Sail?20:model>=TransitModels.Pedestrian?2:5;
            if(!GeometryUtility.TestPlanesAABB(planes,new Bounds(position,Vector3.one*(extent*2)))) return;
            Matrix4x4 m=Matrix4x4.identity;
            m.m00=m.m22=direction.z;
            m.m02=direction.x;
            m.m20=-direction.x;
            if(mapped!=null && model<TransitModels.Sail){
                float size=1+Mathf.SmoothStep(0,model>=TransitModels.Pedestrian?.49f:.24f,Mathf.InverseLerp(85,460,eye.y));
                m.m00*=size;m.m02*=size;m.m11=size;m.m20*=size;m.m22*=size;
            }
            m.m03=position.x;
            m.m13=position.y;
            m.m23=position.z;
            instances[model][counts[model]++]=m;
        }

        public void Tick(float simSeconds,Camera camera)
        {
            float dt=Mathf.Clamp(simSeconds,0,.25f);
            refreshIn-=dt;
            if(refreshIn<=0) UpdateDemand();
            eye=camera.transform.position;
            if(dt>0 && roadCount>800 && eye.y<480 && (focusIn-=dt)<=0 && camera!=null)
            {
                focusIn=.7f;
                Vector3 look=camera.transform.forward;
                Focus(eye+look*(eye.y/Mathf.Max(.1f,-look.y)));
            }
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            Array.Clear(counts,0,counts.Length);
            for(int i=0;i<cars+walkers;i++)
            {
                int slot=i<cars?i:i-cars+MaxCars;
                ref Trip t=ref trips[slot];
                if(!t.active) Spawn(slot,ref t);
                if(!t.active) continue;
                if(dt>0) Advance(slot,ref t,dt);
                if(t.active) DrawTrip(ref t);
            }
            if(mapped!=null && eye.y<1500)
            {
                Vector3 look=camera.transform.forward;
                mapped.Tick(this,eye+look*(eye.y/Mathf.Max(.1f,-look.y)),dt,BusLanes,
                    MaxCars-cars,MaxWalkers-walkers);
            }
            boats.Tick(this,dt);

            var draw=new RenderParams(material){
                camera=camera, layer=0, shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true, lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion
            };
            for(int i=0;i<models.Length;i++)
            {
                if(counts[i]==0) continue;
                // Vessels should be visible to the water reflection camera too.
                draw.camera=i>=TransitModels.Sail ? null:camera;
                if(SystemInfo.supportsInstancing && material.enableInstancing)
                    Graphics.RenderMeshInstanced(draw,models[i],0,instances[i],counts[i]);
                else
                    for(int j=0;j<counts[i];j++)
                        Graphics.DrawMesh(models[i],instances[i][j],material,0,draw.camera);
            }
        }

        public void Dispose()
        {
            foreach(Mesh model in models) UnityEngine.Object.Destroy(model);
        }
    }
}
