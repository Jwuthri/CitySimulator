using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void CollectRainRoads(List<int> cells){
            cells.Clear();
            for(int k=0;k<counts[1];k++){
                int i=roads[k];
                ref var t=ref Tiles[i];
                if(!t.mapped&&t.kind==Kind.Road&&t.land==Land.Plain&&t.spanRoot==0&&t.slip==0&&
                   !t.metroStop&&t.Median==0&&!Curves.Curved(t))cells.Add(i);
            }
        }
    }

    // Rainfall on the playable clock. Separate from the saved
    // terrain editor's springs and road closures, and from viewer replay.
    internal sealed class RainStreets : IDisposable
    {
        readonly CitySim city;
        readonly TrafficMonitor traffic;
        readonly EarthField ground;
        readonly List<int> cells=new();
        Dictionary<int,float> grid=new(),next=new();
        StreetFlood paved,survey;
        StormFlow model;
        StormFlow.Run run;
        StormFlow.Frame sample;
        Task<StormFlow> loading;
        readonly MappedStreets map;
        int revision=-1;
        double seconds,rateSeconds;
        Vector3 center;
        internal bool Ready=>loading==null;
        internal int Links=>model?.links??0;
        internal int Pools=>sample?.flooded??0;
        internal int Painted;
        internal float Rate{get;private set;}
        internal RainStreets(CitySim city,TrafficMonitor traffic){
            this.city=city;this.traffic=traffic;ground=EarthField.For(city.Tiles);
            var region=RealRegion.Current;
            if(!RealRegion.Active)return;
            var place=Array.Find(LiveLocation.Cities,c=>c.id==region.world);
            if(place==null)return;
            map=MappedStreets.For(region);
            string seed=Path.Combine(Application.streamingAssetsPath,"Regions");
            var drains=region.drainage;
            var terrain=region.atlas?.life;
            loading=Task.Run(()=>{
                var source=drains??LiveDrainage.Load(seed,place.id);
                if(source==null)return null;
                // A uniform field replaces station interpolation in gameplay.
                var rain=new StormFlow.Rain{city=place.id,minutes=60,start=1,
                    gauges=new[]{new StormFlow.Gauge{mm=new float[3]}}};
                // Ordinary saves reopen without the Live Cities atlas. Use the
                // same packaged terrain in both modes to preserve pond levels.
                byte[] dem=null;
                string relief=Path.Combine(seed,"Relief"+place.id+".bin");
                if(File.Exists(relief)){
                    using var input=new BinaryReader(File.OpenRead(relief));
                    if(new string(input.ReadChars(4))=="RLF1"){
                        input.BaseStream.Position=4+16384;
                        var heights=input.ReadBytes(131072);
                        if(heights.Length==131072)dem=heights;
                    }
                }
                return new StormFlow(source,map,terrain,place,rain,false,dem);
            });
        }
        void FinishLoading(){
            if(loading==null||!loading.IsCompleted)return;
            if(loading.IsFaulted)Debug.LogWarning("Rain drains unavailable · "+loading.Exception.GetBaseException().Message);
            else model=loading.Result;
            loading=null;
            if(model==null)return;
            run=new StormFlow.Run(model);sample=new StormFlow.Frame(model.nodes.Length);
            survey=new StreetFlood(model,map);
        }
        // Each designed road has an illustrative local inlet. Low points
        // collect more adjacent runoff and drain more slowly than slopes.
        void Built(int minutes,float mm){
            next.Clear();
            foreach(int i in cells){
                if(mm==0&&!grid.ContainsKey(i))continue;
                float height=ground.Bed(i),drop=0,rise=0;
                for(int dir=0;dir<4;dir++){
                    int j=Junction.Neighbour(i,dir);
                    if((uint)j>=Grid.Count||city.Tiles[j].kind!=Kind.Road)continue;
                    float delta=ground.Bed(j)-height;
                    drop=Max(drop,-delta);rise=Max(rise,delta);
                }
                float low=Clamp01(.35f+(rise-2*drop)*.65f);
                float condition=(Geo.Hash((uint)i+941u)&1023)/1023f;
                float capture=Lerp(3,7,low);
                float drain=Max(7,19+72*condition-low*18);
                grid.TryGetValue(i,out float depth);
                depth=Clamp(depth+(mm*.8f-drain)*capture*minutes/60000,0,.15f);
                if(depth>.00001f)next[i]=depth;
            }
            (grid,next)=(next,grid);
            if(grid.Count>0)paved??=new StreetFlood(city.Tiles);
            paved?.GridWater(grid,mm);
        }
        internal void Capture(RainState state){
            state.seconds=seconds;state.rateSeconds=rateSeconds;state.rate=Rate;
            state.tiles=new int[grid.Count];state.depths=new float[grid.Count];
            int k=0;
            foreach(var pair in grid){state.tiles[k]=pair.Key;state.depths[k++]=pair.Value;}
            run?.Capture(state);
        }
        internal void Restore(RainState state,int routes,Vector3 focus){
            if(state.seconds>=0&&state.seconds<=86400&&state.rateSeconds>=0&&state.rateSeconds<=state.seconds*1501+.001){
                seconds=state.seconds;rateSeconds=state.rateSeconds;
            }
            if(state.rate>=0&&state.rate<=1500)Rate=state.rate;
            if(state.tiles is {Length:>0} ids&&ids.Length<=Grid.Count&&state.depths?.Length==ids.Length){
                for(int j=0;j<ids.Length;j++){
                    float d=state.depths[j];
                    if((uint)ids[j]<Grid.Count&&d>0&&d<=.15f)grid[ids[j]]=d;
                }
            }
            // Publish closures before dispatching the first trips. The worker
            // reads immutable survey files only, never the Unity main thread.
            if(loading!=null){
                try{loading.GetAwaiter().GetResult();}catch(Exception){/* FinishLoading reports the failure. */}
                FinishLoading();
            }
            if(state.basins is {Length:>0}&&(run==null||!run.Restore(state)))
                Debug.LogWarning("Saved storm drainage no longer matches this survey");
            if(sample!=null){
                run.Step(sample,new Vector4(Rate,0,0,0),0);
                survey.Begin(sample,focus,true);
            }
            Tick(0,0,routes,focus);
        }
        internal void Tick(double elapsed,double rate,int routes,Vector3 focus){
            center=focus;
            survey?.Focus(focus);paved?.Focus(focus);
            FinishLoading();
            bool changed=revision!=routes;
            if(changed){city.CollectRainRoads(cells);revision=routes;}
            double dt=Math.Max(0,elapsed);
            seconds+=dt;rateSeconds+=dt*rate;
            if(!Ready)return;
            int minutes=(int)(seconds/60);
            if(minutes==0&&!changed)return;
            if(minutes>0){
                seconds-=minutes*60;
                double remainder=seconds*rate;
                Rate=(float)Math.Max(0,(rateSeconds-remainder)/(minutes*60));
                rateSeconds=remainder;
            }
            // Bound fast-day catch-up without deleting previously saved water.
            minutes=Min(minutes,180);
            if(minutes>0&&sample!=null){
                run.Step(sample,new Vector4(Rate,0,0,0),minutes);
                survey.Begin(sample,focus,true);
            }
            Built(minutes,Rate);
            traffic.StartRainUpdate();
            foreach(var pair in grid)traffic.Wet(pair.Key,pair.Value);
            if(model!=null)foreach(ref readonly var road in model.roads.AsSpan()){
                float depth=sample.depth[road.basin]-road.sill;
                if(depth<.004f)continue;
                // Sample both ends too, so a tile seam cannot hide a pool.
                traffic.Wet(MappedStreets.TileAt(road.Center),depth);
                traffic.Wet(MappedStreets.TileAt(Vector3.Lerp(road.a,road.b,.15f)),depth);
                traffic.Wet(MappedStreets.TileAt(Vector3.Lerp(road.a,road.b,.85f)),depth);
            }
            traffic.FinishRainUpdate();
        }
        internal bool Drained=>Ready&&grid.Count==0&&rateSeconds<=.000001&&
            (sample==null||sample.surface+sample.stored<.01);
        internal float Depth(Vector3 p){
            if(p.y<-.3f||p.y>.45f)return 0;
            int id=MappedStreets.TileAt(p);
            if(grid.Count!=0&&grid.TryGetValue(id,out var d))return d;
            return sample!=null&&sample.peak>=.004f?survey.At(p):0;
        }
        internal bool Blocks(Vector3 a,Vector3 b){
            int n=Max(1,CeilToInt(Vector3.Distance(a,b)));
            for(int i=0;i<=n;i++)if(Depth(Vector3.Lerp(a,b,i/(float)n))>=StreetFlood.Crossing)return true;
            return false;
        }
        internal bool FindPool(out Vector3 p,out Vector3 dir){
            // Prefer nearby deep stretches with space to look down the road.
            p=dir=default;float best=float.NegativeInfinity;
            float Score(float h,Vector3 at,float view)=>
                (h>=StreetFlood.Closed?2:h>=StreetFlood.Crossing?1:0)+h+view-.00005f*Vector3.Distance(at,center);
            if(grid.Count>0)foreach(var pair in grid){
                int id=pair.Key;
                int mask=Streets.Links(city.Tiles,id%Grid.N,id/Grid.N);
                var at=Curves.Center(city.Tiles,id);
                float score=Score(pair.Value,at,mask==5||mask==10?.12f:0);
                if(score<=best)continue;
                best=score;p=at;dir=(mask&5)!=0?Vector3.forward:Vector3.right;
            }
            if(model!=null)foreach(ref readonly var r in model.roads.AsSpan()){
                float depth=sample.depth[r.basin]-r.sill;
                if(depth<.004f)continue;
                float score=Score(depth,r.Center,Min(20,Vector3.Distance(r.a,r.b))*.006f);
                if(score<=best)continue;
                best=score;p=r.Center;dir=(r.b-r.a).normalized;
            }
            return !float.IsNegativeInfinity(best);
        }
        internal void Wake(StreetActor car){
            if((car.Position-center).sqrMagnitude>45*45||Depth(car.Position)<.01f)return;
            (grid.ContainsKey(car.Tile)?paved:survey)?.Wake(car.Position,car.Forward,car.Speed);
        }
        internal void Draw(Camera camera,float distance){
            survey?.Draw(camera,distance);paved?.Draw(camera,distance);
            Painted=(survey?.patches??0)+(paved?.patches??0);
        }
        public void Dispose(){survey?.Dispose();paved?.Dispose();}
    }
}
