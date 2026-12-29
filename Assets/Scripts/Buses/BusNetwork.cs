using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable]
    public sealed class BusLine
    {
        public int[] stops = Array.Empty<int>();
        // Keep the paid local stops when running a limited-stop loop.
        public int[] localStops;
        public int coach; // 0 city coach, 1 campus shuttle, 2 school bus
        public int frequency; // 0 automatic, 1 frequent, 2 reduced
        public bool Express => localStops!=null && localStops.Length>=4;
        public bool Active => route != null && route.Length > 0;
        public bool Broken => broken;
        public int Requested { get; internal set; }
        public int Fleet => Active ? vehicles.Length : 0;
        public int Cost => Active ? Fleet * 32 + stops.Length * 3 : 0;
        public int Riders { get; internal set; }
        public int Waiting { get; internal set; }
        public int Onboard { get; internal set; }
        public int Boarded { get; internal set; }
        public int Metres { get; internal set; }

        [SerializeField] internal Coach[] vehicles;
        [SerializeField] internal float[] queue;
        [SerializeField] internal int[] daily;
        [SerializeField] internal int date, signature;
        [NonSerialized] internal bool broken;
        [NonSerialized] internal Leg[] route;
        [NonSerialized] internal int[] stopLeg;
        [NonSerialized] internal Platform[] platforms;
        [NonSerialized] internal ServicePattern pattern;
        [NonSerialized] internal float[] costs;
        [NonSerialized] internal CoachPose[] poses;
        [NonSerialized] internal bool scheduled;

        [Serializable]
        internal sealed class Coach
        {
            public int leg, load, entering, leaving;
            public bool served;
            public float t, dwell, dwellSpan;
            public int[] cargo;
        }

        internal struct CoachPose
        {
            public Vector3 position,forward;
            public float t,speed,dwell,remaining,delay;
            internal TrafficHold hold;
            public int leg,stop;
        }

        internal struct Platform
        {
            public Vector3 center, heading;
        }

        internal struct Leg
        {
            public int tile, enter, exit, stop;
            public int edgeId,before,after;
            public float length, arrival;
        }

        internal BusLine Snapshot()
        {
            var copy=new BusLine { stops=(int[])stops.Clone(), localStops=(int[])localStops?.Clone(), frequency=frequency, coach=coach };
            if(!Active) return copy;
            copy.date=date;
            copy.signature=signature;
            copy.daily=(int[])daily.Clone();
            copy.queue=(float[])queue.Clone();
            copy.vehicles=new Coach[vehicles.Length];
            for(int i=0;i<vehicles.Length;i++)
            {
                var bus=vehicles[i];
                copy.vehicles[i]=new Coach {
                    leg=bus.leg, load=bus.load, t=bus.t, served=bus.served, dwell=bus.dwell,
                    entering=bus.entering, leaving=bus.leaving, dwellSpan=bus.dwellSpan,
                    cargo=(int[])bus.cargo.Clone()
                };
            }
            return copy;
        }
    }

    /// <summary>
    /// User-defined, ordered, cyclic lines. Edits update the stop mask imported
    /// by CitySim.Refresh. The simulation assigns commuters to individual stop
    /// pairs. Coaches then serve those trips on the same roads as other cars.
    /// </summary>
    public sealed partial class BusNetwork : IDisposable
    {
        public const int LineCount = 8, StopPrice = 250, MaxStops = 24, Seats = 52;
        const float Lane = 1.74f;
        public const int MaxFleet = 40;
        public readonly BusLine[] Lines = new BusLine[LineCount];
        public readonly bool[] Traffic = new bool[Count*4];

        static readonly int[] Inks = { 0xff643f,0x12bbcb,0xa576ed,0xf6b92e,0xde5c9c,0x53be57,0x327be8,0x947454 };
        static readonly int[] Stride = { N,1,-N,-1 };
        public static Color32 Color(int line) => Geo.C(Inks[line]);

        readonly CitySim sim;
        readonly Tile[] tiles;
        readonly int[] work = new int[Count];
        readonly int[] previous = new int[Count];
        readonly int[] visits = new int[Count];
        readonly int[] offsets = new int[MaxStops];
        readonly List<int> cells = new List<int>(512);
        int visit;

        public BusNetwork(CitySim sim, Material material, bool starter, BusLine[] saved = null)
        {
            this.sim=sim;
            tiles=sim.Tiles;
            if(RealRegion.Active)measured=MappedStreets.For(RealRegion.Current);
            for(int i=0;i<LineCount;i++)
            {
                BusLine line=Lines[i]=saved!=null && i<saved.Length && saved[i]!=null ? saved[i] : new BusLine();
                if((uint)line.coach>2)line.coach=0;
                if((uint)line.frequency>2)line.frequency=0;
                if(line.localStops!=null){
                    if(line.localStops.Length>MaxStops||line.localStops.Length<4)line.localStops=null;
                    else for(int j=0;j<line.localStops.Length;j++)
                        if((uint)line.localStops[j]>=Count||Array.IndexOf(line.localStops,line.localStops[j])!=j){line.localStops=null;break;}
                }
                if(line.stops==null || line.stops.Length>MaxStops) line.stops=Array.Empty<int>();
                for(int j=0;j<line.stops.Length;j++)
                    if((uint)line.stops[j]>=Count || Array.IndexOf(line.stops,line.stops[j])!=j)
                    { line.stops=Array.Empty<int>(); break; }
            }
            if(starter && saved==null)
            {
                Lines[0].stops=new[] {
                    Index(54,54), Index(58,54), Index(61,56), Index(61,60), Index(58,62),
                    Index(54,62), Index(48,62), Index(46,60), Index(46,56), Index(48,54)
                };
                Lines[1].stops=new[] {
                    Index(58,54), Index(72,54), Index(75,54), Index(77,57),
                    Index(77,61), Index(77,64), Index(74,66),
                    Index(59,66), Index(56,64), Index(56,60), Index(56,56)
                };
            }
            // A null material runs the same timetable and routing headlessly.
            if(material!=null) InitRendering(material);
            Refresh();
        }

        bool ValidRoad(int id) => (uint)id<Count && tiles[id].kind==Kind.Road && tiles[id].land==Land.Plain && tiles[id].design!=Catalog.Pedestrian;

        public string Check(int line,int tile)
        {
            if((uint)line>=LineCount) return "Choose a bus line";
            BusLine l=Lines[line];
            if(l.Express)return "Switch to local service to edit stops";
            if(!ValidRoad(tile)) return "Choose a street on land that allows buses";
            if(tiles[tile].furniture!=0)return "Move the individual sidewalk items first";
            if(Array.IndexOf(l.stops,tile)>=0) return "This stop already serves the line";
            if(l.stops.Length>=MaxStops) return "This line has reached 24 stops";
            if(l.Broken) return "Restore the missing road or remove its stop";
            if(l.stops.Length>0 && (!Walk(l.stops[l.stops.Length-1],tile,null)||!Walk(tile,l.stops[0],null)))
                return "Connect this road to the line first";
            if(sim.State.Money<StopPrice) return "Insufficient funds";
            return null;
        }

        public string Add(int line,int tile)
        {
            string problem=Check(line,tile);
            if(problem!=null) return problem;
            var l=Lines[line];
            int n=l.stops.Length;
            Array.Resize(ref l.stops,n+1);
            l.stops[n]=tile;
            sim.State.Money-=StopPrice;
            Refresh();
            return null;
        }

        public string Remove(int line,int tile)
        {
            if((uint)line>=LineCount) return "Choose a bus line";
            var l=Lines[line];
            if(l.Express)return "Switch to local service to edit stops";
            int pos=Array.IndexOf(l.stops,tile);
            if(pos<0) return "This line has no stop here";
            int[] kept=new int[l.stops.Length-1];
            Array.Copy(l.stops,kept,pos);
            Array.Copy(l.stops,pos+1,kept,pos,l.stops.Length-pos-1);
            l.stops=kept;
            Refresh();
            return null;
        }

        public string SetService(int index,bool express,int frequency)
        {
            if((uint)index>=LineCount || (uint)frequency>2)return "Invalid service";
            var l=Lines[index];
            if(express!=l.Express){
                if(express){
                    int n=l.stops.Length;
                    if(n<4 || !l.Active)return "Connect at least four stops for express service";
                    int[] limited=new int[n/2+1];
                    for(int i=0;i<limited.Length-1;i++)limited[i]=l.stops[2*i];
                    limited[limited.Length-1]=l.stops[n-1];
                    l.localStops=l.stops;l.stops=limited;
                }else{
                    l.stops=l.localStops;l.localStops=null;
                }
            }
            l.frequency=frequency;
            Refresh();
            return null;
        }

        public void Clear(int line)
        {
            if((uint)line>=LineCount) return;
            Lines[line]=new BusLine();
            Refresh();
        }

        // No references to the moving fleet are shared with an asynchronous save.
        public BusLine[] Capture()
        {
            var snapshot=new BusLine[LineCount];
            for(int i=0;i<LineCount;i++) snapshot[i]=Lines[i].Snapshot();
            return snapshot;
        }

        // Preview restricted upgrades without writing to the live map. Check
        // the return leg too, including any local stops skipped by an express.
        internal bool PreservesLines(Dictionary<int,Tile> changes)
        {
            foreach(var line in Lines){
                if(line.Active&&!line.Express){
                    bool touched=false;
                    foreach(var leg in line.route)if(changes.ContainsKey(leg.tile)){touched=true;break;}
                    if(!touched)continue;
                }
                bool Connected(int[] stops){
                    if(stops==null)return true;
                    for(int k=0;k<stops.Length;k++){
                        int a=stops[k],b=stops[(k+1)%stops.Length];
                        if(changes.TryGetValue(a,out var t)&&t.design==Catalog.Pedestrian)return false;
                        if(!line.Broken&&!Walk(a,b,null,changes))return false;
                    }
                    return true;
                }
                if(!Connected(line.stops)||!Connected(line.localStops))return false;
            }
            return true;
        }

        // Unweighted street graph. Search generations avoid a map-sized clear
        // on every mouse movement. A path includes its start but not its end,
        // so adjacent parts of a loop meet at exactly one tile.
        bool Walk(int start,int end,List<int> result,Dictionary<int,Tile> changes=null)
        {
            Tile Road(int i)=>changes!=null&&changes.TryGetValue(i,out var planned)?planned:tiles[i];
            if(start==end) return true;
            if(++visit==int.MaxValue) { Array.Clear(visits,0,Count); visit=1; }
            int first=0,last=1;
            work[0]=start;
            visits[start]=visit;
            while(first<last)
            {
                int id=work[first++];
                int dx=end%N-id%N, dz=end/N-id/N;
                int toward=Abs(dx)>=Abs(dz) ? (dx>0 ? 1 : 3) : (dz>0 ? 0 : 2);
                for(int j=0;j<4;j++)
                {
                    int dir=(toward+(j==2?3:j==3?2:j))&3;
                    if(!Curves.Connected(tiles,id,dir)) continue;
                    int next=id+Stride[dir];
                    if(visits[next]==visit)continue;
                    if(changes==null?!Catalog.CanDrive(tiles[id],tiles[next],dir):
                                     !Catalog.CanDrive(Road(id),Road(next),dir))continue;
                    visits[next]=visit;
                    previous[next]=id;
                    if(next==end)
                    {
                        for(int later=end;previous[later]!=start;later=previous[later]){
                            int center=previous[later];
                            var tile=Road(center);
                            if(tile.noTurns==0||TurnRules.Allowed(tile,Direction(center-previous[center]),Direction(later-center)))continue;
                            var detour=new List<int>();
                            if(!TurnRules.Detour(tiles,start,end,detour,changes))return false;
                            detour.RemoveAt(detour.Count-1);result?.AddRange(detour);
                            return true;
                        }
                        if(result!=null)
                        {
                            int begin=result.Count;
                            while(next!=start) { next=previous[next]; result.Add(next); }
                            result.Reverse(begin,result.Count-begin);
                        }
                        return true;
                    }
                    work[last++]=next;
                }
            }
            return false;
        }

        static int Direction(int step) => step==N ? 0 : step==1 ? 1 : step==-N ? 2 : 3;

        BusLine.Leg Segment(int j, int stop)
        {
            int tile=cells[j];
            int entering=Direction(tile-cells[j==0?cells.Count-1:j-1]);
            int exiting=Direction(cells[j+1==cells.Count?0:j+1]-tile);
            var leg=new BusLine.Leg { tile=tile, enter=entering, exit=exiting, stop=stop };
            // A curved road need not travel exactly one grid spacing per tile.
            // Measure arc lengths once per edit, outside the animation loop.
            int steps=entering==exiting ? 3 : 8;
            Curves.Sample(tiles,tile,entering,exiting,0,Lane,out Vector3 p,out _);
            float length=0;
            for(int k=1;k<=steps;k++)
            {
                Curves.Sample(tiles,tile,entering,exiting,k/(float)steps,Lane,out Vector3 q,out _);
                length+=Vector3.Distance(p,q);
                p=q;
            }
            leg.length=Max(.2f,length);
            int links=Streets.Links(tiles,tile%N,tile/N);
            leg.arrival=entering==exiting && !Streets.Intersection(links) ? .5f : .21f;
            return leg;
        }

        void Build(int index)
        {
            var l=Lines[index];
            int n=l.stops.Length;
            l.Requested=0;l.route=null;
            l.pattern=null;
            l.scheduled=false;
            l.broken=false;
            l.Onboard=l.Waiting=l.Riders=l.Metres=l.Boarded=0;
            l.platforms=new BusLine.Platform[n];
            for(int s=0;s<n;s++)
                if(!ValidRoad(l.stops[s])) { l.broken=true; return; }
            if(n<2) return;

            cells.Clear();
            for(int s=0;s<n;s++)
            {
                offsets[s]=cells.Count;
                if(!Walk(l.stops[s],l.stops[(s+1)%n],cells))
                { l.broken=true; return; }
            }
            if(cells.Count<2) { l.broken=true; return; }
            float length=0;
            int current=0, signature=13;
            var actual=measured!=null?MeasuredRoute(l.stops):null;
            l.route=actual??new BusLine.Leg[cells.Count];
            l.stopLeg=new int[n];
            for(int j=0;j<l.route.Length;j++)
            {
                int stop=actual!=null?actual[j].stop:current<n && offsets[current]==j ? current++ : -1;
                BusLine.Leg leg=l.route[j]=actual!=null?actual[j]:Segment(j,stop);
                length+=leg.length;
                signature=unchecked((signature*31+leg.tile)*31+stop);
                if(leg.edgeId!=0)signature=unchecked(signature*31+leg.edgeId);
                if(stop<0) continue;
                l.stopLeg[stop]=j;
                tiles[leg.tile].busMask |= 1<<index;
                sim.StopOrder[index*Count+leg.tile]=stop;
                l.platforms[stop]=Locate(leg);
            }

            l.Metres=RoundToInt(length);
            int fleet=Clamp(CeilToInt(length/202f),1,MaxFleet);
            if(l.frequency==1)fleet=Min(MaxFleet,fleet+Max(1,fleet/2));
            else if(l.frequency==2)fleet=Max(1,(fleet+1)/2);
            l.Requested=fleet;
            if(sim.State.MunicipalFleet){
                // One contracted coach per route keeps the timetable usable
                // after a road closure. Further departures need depot space.
                int extra=Min(fleet-1,spareCoaches);
                fleet=1+extra;spareCoaches-=extra;
            }
            l.poses=new BusLine.CoachPose[fleet];
            bool resume=l.signature==signature && l.vehicles?.Length==fleet &&
                        l.queue?.Length==n*n && l.daily?.Length==30;
            if(resume)
                foreach(var v in l.vehicles)
                    if(v==null || (uint)v.leg>=l.route.Length || v.cargo?.Length!=n) resume=false;
            if(!resume)
            {
                l.signature=signature;
                l.date=sim.State.Day;
                l.vehicles=new BusLine.Coach[fleet];
                l.queue=new float[n*n];
                for(int slot=0;slot<n*n;slot++)
                    l.queue[slot]=(Geo.Hash((uint)(slot+index*577))%1000)*.001f;
                l.daily=new int[30];
                int j=0;
                float prefix=0;
                for(int k=0;k<fleet;k++)
                {
                    float d=k*length/fleet;
                    while(j+1<l.route.Length && d>=prefix+l.route[j].length) prefix+=l.route[j++].length;
                    float t=Clamp01((d-prefix)/l.route[j].length);
                    l.vehicles[k]=new BusLine.Coach {
                        leg=j, t=t, served=t>=l.route[j].arrival, cargo=new int[n]
                    };
                }
            }
            sim.State.BusCost+=l.Cost;
        }

        // Call before CitySim.Refresh on any change to the road graph. A line
        // cut in two suspends costs and coverage and restarts when reconnected.
        public void Refresh()
        {
            DepotCapacity=0;
            for(int i=0;i<tiles.Length;i++){
                tiles[i].busMask=0;
                if(Catalog.Depot(tiles[i])&&AccessibleDepot(i))DepotCapacity+=Catalog.DepotSlots(tiles[i]);
            }
            spareCoaches=DepotCapacity;
            streetVersion++;junctions=null;
            sim.State.BusCost=0;
            for(int i=0;i<LineCount;i++){Build(i);sim.SetBusTimings(i,Lines[i].Fleet,Lines[i].Metres);}
            if(street!=null) RebuildMeshes();
            ClearLanes();
        }
    }
}
