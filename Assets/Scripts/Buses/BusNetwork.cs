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
        public byte ticket; // 0 standard, 1 free, 2..4 explicit dollars
        public bool surveyed;
        public int[] stops = Array.Empty<int>();
        // Keep the paid local stops when running a limited-stop loop.
        public int[] localStops;
        public int coach; // 0 city coach, 1 campus shuttle, 2 school bus
        public bool extraCoach;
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
            var copy=new BusLine { extraCoach=extraCoach,ticket=ticket,surveyed=surveyed, stops=(int[])stops.Clone(), localStops=(int[])localStops?.Clone(), frequency=frequency, coach=coach };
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
        public const int LineCount = 8, StopPrice = 250, MaxStops = 24, Seats = 60;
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
        readonly int[] proposed = new int[MaxStops];
        readonly List<int> cells = new List<int>(512);
        int visit;

        public BusNetwork(CitySim sim, Material material, bool starter, BusLine[] saved = null)
        {
            this.sim=sim;
            tiles=sim.Tiles;
            if(RealRegion.Active)measured=MappedStreets.For(RealRegion.Current);
            BusLine[] originals=null;
            for(int i=0;i<LineCount;i++)
            {
                BusLine line=Lines[i]=saved!=null && i<saved.Length && saved[i]!=null ? saved[i] : new BusLine();
                if(line.ticket>4)line.ticket=0;
                // Migrate only unchanged regional loops. Older saves may have
                // player-built services in one of the starting slots.
                if(measured!=null&&!line.surveyed&&i<3&&line.stops?.Length>0){
                    originals??=RealRegion.Current.Buses();
                    line.surveyed=(line.localStops??line.stops).AsSpan().SequenceEqual(originals[i].stops);
                }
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
            sim.Attaching=true;
        }

        bool ValidRoad(int id) => (uint)id<Count && tiles[id].kind==Kind.Road && tiles[id].land==Land.Plain && tiles[id].design!=Catalog.Pedestrian && !tiles[id].submergedRoad;

        public string Check(int line,int tile)
        {
            if((uint)line>=LineCount) return "Choose a bus line";
            BusLine l=Lines[line];
            if(l.Express)return "Switch to local service to edit stops";
            if(l.surveyed)return "Surveyed route is read-only";
            if(!ValidRoad(tile)) return "Choose a street on land that allows buses";
            if(tiles[tile].slip!=0||tiles[tile].roundabout)return "Place the stop outside the junction";
            if(tiles[tile].loadingMate>0||tiles[tile].spanRoot>0)return "Keep stops outside loading spaces and raised spans";
            if(tiles[tile].furniture!=0)return "Move the individual sidewalk items first";
            if(Array.IndexOf(l.stops,tile)>=0) return "This stop already serves the line";
            if(l.stops.Length>=MaxStops) return "This line has reached 24 stops";
            if(l.Broken) return "Restore the missing road or remove its stop";
            if(l.stops.Length>0){
                l.stops.CopyTo(proposed,0);
                proposed[l.stops.Length]=tile;
                if(!TraceLoop(proposed,l.stops.Length+1,prefix:l))
                    return "Connect this road to the line first";
            }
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
            if(l.surveyed)return "Surveyed route is read-only";
            int pos=Array.IndexOf(l.stops,tile);
            if(pos<0) return "This line has no stop here";
            int[] kept=new int[l.stops.Length-1];
            Array.Copy(l.stops,kept,pos);
            Array.Copy(l.stops,pos+1,kept,pos,l.stops.Length-pos-1);
            if(l.Active&&kept.Length>1&&!TraceLoop(kept,kept.Length))
                return "Keep a route open between the remaining stops";
            l.stops=kept;
            Refresh();
            return null;
        }

        public string SetService(int index,bool express,int frequency)
        {
            if((uint)index>=LineCount || (uint)frequency>2)return "Invalid service";
            var l=Lines[index];
            if(l.surveyed)return "Surveyed route is read-only";
            if(express!=l.Express){
                if(express){
                    int n=l.stops.Length;
                    if(n<4 || !l.Active)return "Connect at least four stops for express service";
                    int[] limited=new int[n/2+1];
                    for(int i=0;i<limited.Length-1;i++)limited[i]=l.stops[2*i];
                    limited[limited.Length-1]=l.stops[n-1];
                    if(!TraceLoop(limited,limited.Length))return "No legal route between express stops";
                    l.localStops=l.stops;l.stops=limited;
                }else{
                    if(l.Active&&!TraceLoop(l.localStops,l.localStops.Length))return "Restore the local route first";
                    l.stops=l.localStops;l.localStops=null;
                }
            }
            l.frequency=frequency;l.extraCoach=false;
            Refresh();
            return null;
        }

        public void Clear(int line)
        {
            if((uint)line>=LineCount) return;
            if(Lines[line].surveyed)return;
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
                        if(changes.TryGetValue(stops[k],out var t)&&(t.kind!=Kind.Road||t.design==Catalog.Pedestrian))return false;
                    }
                    return line.Broken||stops.Length<2||TraceLoop(stops,stops.Length,changes);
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
                                     Road(next).kind!=Kind.Road||!Catalog.CanDrive(Road(id),Road(next),dir))continue;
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

        // The movement at a stop belongs to two legs. Check their join,
        // including the closing edge, before publishing a route or preview.
        bool TraceLoop(int[] stops,int count,Dictionary<int,Tile> changes=null,BusLine prefix=null)
        {
            Tile Road(int i)=>changes!=null&&changes.TryGetValue(i,out var planned)?planned:tiles[i];
            cells.Clear();
            int begin=0;
            // A previous restriction may have rerouted an earlier leg.
            // Recompute it when the closing approach to the first stop changes.
            if(prefix!=null)foreach(int stop in prefix.stops)
                if(tiles[stop].noTurns!=0){prefix=null;break;}
            if(prefix!=null&&prefix.Active&&prefix.route[0].edgeId==0){
                // A hover replaces only the last two legs of the proposed loop.
                begin=count-2;
                Array.Copy(prefix.stopLeg,offsets,begin);
                for(int j=0;j<prefix.stopLeg[begin];j++)cells.Add(prefix.route[j].tile);
            }
            for(int k=begin;k<count;k++){
                offsets[k]=cells.Count;
                if(!Walk(stops[k],stops[(k+1)%count],cells,changes))return false;
            }
            for(int k=0;k<count;k++){
                var tile=Road(stops[k]);
                if(tile.noTurns==0)continue;
                int j=offsets[k];
                int enter=Direction(stops[k]-cells[j==0?cells.Count-1:j-1]);
                int exit=Direction(cells[(j+1)%cells.Count]-stops[k]);
                if(!TurnRules.Allowed(tile,enter,exit))return RerouteStops(stops,count,changes);
            }
            return true;
        }

        // Only used for a forbidden join. Try the shortest available leg
        // first. If it strands the next stop, approach that stop from another
        // direction. Failed arrival states never need to be searched twice.
        bool RerouteStops(int[] stops,int count,Dictionary<int,Tile> changes)
        {
            Tile Road(int i)=>changes!=null&&changes.TryGetValue(i,out var planned)?planned:tiles[i];
            var failed=new int[count];
            var paths=new List<int>[count];
            // Prefer the existing arrival at the first stop. If it has no
            // restrictions, the closing approach is immaterial.
            bool restricted=Road(stops[0]).noTurns!=0;
            int original=Direction(stops[0]-cells[cells.Count-1]);
            for(int i=0;i<(restricted?4:1);i++){
                int first=restricted?(original+i)&3:-1;
                if(first>=0&&!Curves.Connected(tiles,stops[0],first^2))continue;
                Array.Clear(failed,0,count);
                if(!Link(0,first,first))continue;
                cells.Clear();
                for(int k=0;k<count;k++){
                    offsets[k]=cells.Count;
                    cells.AddRange(paths[k]);
                }
                return true;
            }
            return false;

            bool Link(int k,int enter,int first){
                int bit=1<<(enter+1);
                if((failed[k]&bit)!=0)return false;
                failed[k]|=bit;
                int a=stops[k],b=stops[(k+1)%count];
                int arrivals=k==count-1&&first>=0?1<<first:15;
                var path=paths[k]??=new List<int>();
                int start=offsets[k],end=k+1<count?offsets[k+1]:cells.Count;
                int exit=Direction(cells[(start+1)%cells.Count]-a);
                int heading=Direction(b-cells[end-1]);
                // Preserve existing terminal reversals. A detour cannot invent
                // a U-turn at the restricted stop to dodge the turn ban.
                bool reverse=enter>=0&&(enter^2)==exit;
                bool terminal=cells[start==0?cells.Count-1:start-1]==cells[(start+1)%cells.Count];
                if((arrivals&(1<<heading))!=0&&(!reverse||terminal)&&(enter<0||TurnRules.Allowed(Road(a),enter,exit))){
                    path.Clear();
                    for(int j=start;j<end;j++)path.Add(cells[j]);
                    if(Continue(heading))return true;
                    if(Road(b).noTurns==0)return false;
                    arrivals&=~(1<<heading);
                }
                while(arrivals!=0&&TurnRules.Detour(tiles,a,b,path,changes,enter,arrivals)){
                    path.RemoveAt(path.Count-1);
                    heading=Direction(b-path[path.Count-1]);
                    if(Continue(heading))return true;
                    if(Road(b).noTurns==0)return false;
                    arrivals&=~(1<<heading);
                }
                return false;

                bool Continue(int incoming)=>k+1==count||Link(k+1,Road(b).noTurns==0?-1:incoming,first);
            }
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
            int n=cells.Count;
            leg.before=Direction(cells[(j+n-1)%n]-cells[(j+2*n-2)%n]);
            leg.after=Direction(cells[(j+2)%n]-cells[(j+1)%n]);
            int steps=tiles[tile].roundabout?32:tiles[tile].connections!=0?12:entering==exiting ? 3 : 8;
            Curves.RouteSample(tiles,tile,entering,exiting,0,Lane,out Vector3 p,out _,0,leg.before,leg.after);
            float length=0;
            for(int k=1;k<=steps;k++)
            {
                Curves.RouteSample(tiles,tile,entering,exiting,k/(float)steps,Lane,out Vector3 q,out _,0,leg.before,leg.after);
                length+=Vector3.Distance(p,q);
                p=q;
            }
            leg.length=Max(.2f,length);
            int links=Streets.Links(tiles,tile%N,tile/N);
            leg.arrival=entering==exiting && !Streets.Intersection(links) ? .5f : .21f;
            return leg;
        }

        // Municipal coaches must be able to reach the line and return to
        // the same entrance, including at rectangular depots.
        readonly List<(int id,int gate,int spare)> yards=new();
        internal readonly Dictionary<int,int[]> yardRoutes=new();
        internal int AssignedAt(int id){
            foreach(var yard in yards)if(yard.id==id)return Catalog.DepotSlots(tiles[id])-yard.spare;
            return 0;
        }
        internal readonly List<(int yard,int line,int first,int count)> yardAssignments=new();
        int DispatchFromYards(int needed,int stop,int line){
            int supplied=0;
            for(int i=0;i<yards.Count&&supplied<needed;i++){
                var yard=yards[i];
                int gate=yard.gate;
                if(yard.spare==0||gate!=stop&&!TraceLoop(new[]{gate,stop},2))continue;
                if(!yardRoutes.ContainsKey(yard.id))yardRoutes[yard.id]=gate==stop?new[]{gate}:cells.ToArray();
                int take=Min(needed-supplied,yard.spare);
                yardAssignments.Add((yard.id,line,1+supplied,take));
                supplied+=take;yards[i]=(yard.id,gate,yard.spare-take);
            }
            return supplied;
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

            if(!TraceLoop(l.stops,n)) { l.broken=true; return; }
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
            int fleet=Min(MaxFleet,FleetTarget(length,l.frequency)+(l.extraCoach?1:0));
            l.Requested=fleet;
            if(sim.State.MunicipalFleet){
                // One contracted coach per route keeps the timetable usable
                // after a road closure. Further departures need depot space.
                fleet=1+DispatchFromYards(fleet-1,l.stops[0],index);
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
            DepotCapacity=0;yards.Clear();yardRoutes.Clear();yardAssignments.Clear();
            for(int i=0;i<tiles.Length;i++){
                tiles[i].busMask=0;
                if(!Catalog.Depot(tiles[i])||tiles[i].build>0)continue;
                int gate=DepotGate(i,tiles[i]);
                if(gate<0)continue;
                int slots=Catalog.DepotSlots(tiles[i]);DepotCapacity+=slots;
                yards.Add((i,gate,slots));
            }
            streetVersion++;junctions=null;
            sim.State.BusCost=0;
            sim.State.BusTariffs=0;
            for(int k=0;k<LineCount;k++)sim.State.BusTariffs|=Lines[k].ticket<<(3*k);
            for(int i=0;i<LineCount;i++){Build(i);sim.SetBusTimings(i,Lines[i].Fleet,Lines[i].Metres);}
            if(street!=null) RebuildMeshes();
            ClearLanes();
        }
    }
}
