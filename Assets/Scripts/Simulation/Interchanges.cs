using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    internal static class ServiceId
    {
        internal const int Slots = MetroNetwork.MaxStops, Nodes = Passengers.Services * Slots;
        internal const int Pairs = Nodes * Nodes, WalkPenalty = 4;
        // Mapped transfers include concourses, two platform approaches
        // and street crossings omitted by the tile-to-tile distance.
        internal static bool ParisService(int service)=>service>=Passengers.M+MetroNetwork.Editable&&service<Passengers.S;
        internal static int TransferExtra(int from,int to,int blocks)=>
            ParisService(from)||ParisService(to)?16+blocks:0;
        internal static TravelMode Mode(int service) => service < Passengers.M ? TravelMode.Bus :
            service < Passengers.R ? TravelMode.Metro : TravelMode.Train;
        internal static int Line(int service) => 1 + service - (service < Passengers.M ? 0 :
            service < Passengers.S ? Passengers.M : service < Passengers.R ? Passengers.S : Passengers.R);
    }

    internal struct InterchangeStop
    {
        public int Tile, Offset;
    }

    // One compact label per pair of stations. Exit and Entry identify the
    // first and final platforms. Via names the optional middle service + 1.
    // Elapsed time and walking are stored separately in tenths of a minute.
    internal struct ChangePath
    {
        public ushort Time;
        public byte Walk, Exit, Entry, Via, ViaFrom, ViaTo;
        public int Score(int penalty) => Time + Walk * penalty;
    }

    internal struct TransferLink
    {
        public int From, To, Walk;
    }

    // Only the best transfer between two addresses is time-independent.
    // Keep its score separate from the changing cost of a direct commute.
    // Destination is signed to include the walking preference. Zero means
    // this resident has not searched the current graph yet.
    internal struct TransferChoice
    {
        public int Home, Destination;
        public ushort Start, End, Minutes, Score;
        public byte Detour;
    }

    internal struct WalkLink
    {
        public ushort Node, Time;
    }

    public sealed partial class CitySim
    {
        NativeArray<InterchangeStop> transitNodes;
        NativeArray<ChangePath> changes;
        NativeArray<int2> walkRanges, busTimings;
        NativeArray<int> metroPlatforms, serviceCounts, walkingDistance, fares;
        NativeArray<ushort> legTimes;
        NativeList<WalkLink> walkLinks;
        bool hasInterchanges;

        internal void SetMetroStops(int line, int[] ordered)
        {
            if ((uint)line >= MetroNetwork.LineCount) return;
            int start = line * MetroNetwork.MaxStops;
            for (int i = 0; i < MetroNetwork.MaxStops; i++)
                metroPlatforms[start + i] = ordered != null && i < ordered.Length ? ordered[i] : -1;
        }

        internal void SetBusTimings(int line, int fleet, int metres)
        {
            if ((uint)line < BusNetwork.LineCount) busTimings[line] = new int2(fleet, metres);
        }

        public int FareRiders(int service) =>
            fares.IsCreated && (uint)service < Passengers.Services ? fares[service] : 0;

        void InitInterchanges()
        {
            const int n = ServiceId.Nodes;
            transitNodes = new NativeArray<InterchangeStop>(n, Allocator.Persistent);
            changes = new NativeArray<ChangePath>(2*ServiceId.Pairs, Allocator.Persistent);
            walkRanges = new NativeArray<int2>(map.Length, Allocator.Persistent);
            walkLinks = new NativeList<WalkLink>(512, Allocator.Persistent);
            walkingDistance = new NativeArray<int>(map.Length, Allocator.Persistent);
            serviceCounts = new NativeArray<int>(Passengers.Services + 1, Allocator.Persistent);
            fares = new NativeArray<int>(Passengers.Services, Allocator.Persistent);
            legTimes = new NativeArray<ushort>(n*ServiceId.Slots, Allocator.Persistent);
            busTimings = new NativeArray<int2>(BusNetwork.LineCount, Allocator.Persistent);
            metroPlatforms = new NativeArray<int>(MetroNetwork.LineCount*MetroNetwork.MaxStops, Allocator.Persistent);
            for (int i=0; i<MetroNetwork.LineCount; i++) SetMetroStops(i,null);
        }

        void DisposeInterchanges()
        {
            if (transitNodes.IsCreated) transitNodes.Dispose();
            if (changes.IsCreated) changes.Dispose();
            if (walkRanges.IsCreated) walkRanges.Dispose();
            if (walkLinks.IsCreated) walkLinks.Dispose();
            if (walkingDistance.IsCreated) walkingDistance.Dispose();
            if (serviceCounts.IsCreated) serviceCounts.Dispose();
            if (fares.IsCreated) fares.Dispose();
            if (legTimes.IsCreated) legTimes.Dispose();
            if (busTimings.IsCreated) busTimings.Dispose();
            if (metroPlatforms.IsCreated) metroPlatforms.Dispose();
        }

        void BuildInterchanges()
        {
            new InterchangeGraph {
                Map = map, Size = size, Imported = State.ImportedGrid, Roads = roads, Buildings = buildings,
                Counters = counts, BusOrder = stopOrder, Bus = stops, BusTimings = busTimings,
                M = metroAccess, MStops = metroPlatforms, MIntervals = metroHeadways,
                Atlas = stations, Rail = railAccess, Nodes = transitNodes, Counts = serviceCounts,
                Changes = changes, Ranges = walkRanges, Access = walkLinks, Queue = queue,
                Walk = walkingDistance, Ride = legTimes
            }.Run();
            hasInterchanges = serviceCounts[Passengers.Services] != 0;
        }
    }

    // Rebuild after network edits, never per traveller or per frame. Boarding
    // choices are a sparse list per address, including currently vacant zones.
    [BurstCompile(CompileSynchronously=true)]
    internal struct InterchangeGraph : IJob
    {
        const int Stride = ServiceId.Slots, Total = ServiceId.Nodes;
        public int Size;
        public bool Imported;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<int> Roads, Buildings, Counters, BusOrder, Bus, M, MStops, MIntervals;
        [ReadOnly] public NativeArray<int2> BusTimings;
        [ReadOnly] public NativeArray<RailStop> Atlas;
        [ReadOnly] public NativeArray<ulong> Rail;
        public NativeArray<InterchangeStop> Nodes;
        public NativeArray<int> Counts, Queue, Walk;
        public NativeArray<ChangePath> Changes;
        public NativeArray<int2> Ranges;
        public NativeArray<ushort> Ride;
        public NativeList<WalkLink> Access;

        public void Execute()
        {
            Access.Clear();
            for (int i=0; i<Counts.Length; i++) Counts[i]=0;
            for (int i=0; i<Total; i++) Nodes[i]=new InterchangeStop { Tile=-1 };
            for (int j=0; j<Counters[1]; j++)
            {
                int tile=Roads[j], mask=Map[tile].busMask;
                if (mask==0) continue;
                for (int line=0; line<Passengers.M; line++)
                {
                    if ((mask & (1<<line))==0) continue;
                    int k=BusOrder[line*Map.Length+tile];
                    if ((uint)k>=Stride) continue;
                    Nodes[line*Stride+k]=new InterchangeStop { Tile=tile };
                    Counts[line]=math.max(Counts[line],k+1);
                }
            }
            for (int line=Passengers.M; line<Passengers.S; line++)
            {
                int m=line-Passengers.M;
                if (MIntervals[m]<=0) continue;
                for (int k=0; k<MetroNetwork.MaxStops; k++)
                {
                    int tile=MStops[m*MetroNetwork.MaxStops+k];
                    if ((uint)tile>=Map.Length) break;
                    int descriptor=M[tile*(M.Length/Map.Length)+m];
                    if ((descriptor & 524287)!=tile+1) break;
                    Nodes[line*Stride+k]=new InterchangeStop { Tile=tile, Offset=(int)((uint)descriptor>>19) };
                    Counts[line]=k+1;
                }
            }
            for (int line=Passengers.S; line<Passengers.Services; line++)
            {
                int first=(line-Passengers.S)*16;
                Counts[line]=Atlas[first].Count;
                for (int k=0; k<Counts[line]; k++)
                {
                    var stop=Atlas[first+k];
                    Nodes[line*Stride+k]=new InterchangeStop { Tile=stop.Tile, Offset=stop.Distance };
                }
            }
            int lines=0;
            for (int line=0; line<Passengers.Services; line++)
            {
                if (Counts[line]<2) { Counts[line]=0; continue; }
                for (int k=0; k<Counts[line]; k++)
                    if (Nodes[line*Stride+k].Tile<0) Counts[line]=0;
                if (Counts[line]==0) continue;
                EstimateRides(line);
                lines++;
            }
            if (lines<2) return;
            var links=new NativeList<TransferLink>(128,Allocator.Temp);
            var firstLink=new NativeArray<int>(Passengers.Services+1,Allocator.Temp);
            for (int line=0; line<Passengers.Services; line++)
            {
                firstLink[line]=links.Length;
                for (int k=0; k<Counts[line]; k++) Connect(line,k,links);
            }
            firstLink[Passengers.Services]=links.Length;
            if (links.Length>0)
            {
                Routes(links,firstLink,0,0);
                Routes(links,firstLink,ServiceId.Pairs,ServiceId.WalkPenalty);
                Counts[Passengers.Services]=1;
            }
            firstLink.Dispose();
            links.Dispose();
            if (Counts[Passengers.Services]==0) return;

            for (int j=0; j<Counters[4]; j++)
            {
                int lot=Buildings[j], start=Access.Length;
                for (int line=0; line<Passengers.M; line++)
                {
                    int tile=Bus[lot*Passengers.M+line]-1;
                    if (tile>=0) Add(lot,line,BusOrder[line*Map.Length+tile]);
                }
                int mask=Map[lot].metroMask;
                if (mask!=0)
                for (int m=0; m<MetroNetwork.LineCount; m++)
                {
                    if ((mask & (1<<m))==0) continue;
                    int tile=(M[lot*(M.Length/Map.Length)+m]&524287)-1;
                    int line=m+Passengers.M;
                    for (int k=0; k<Counts[line]; k++)
                        if (Nodes[line*Stride+k].Tile==tile) { Add(lot,line,k); break; }
                }
                ulong rail=Rail[lot];
                if (rail!=0)
                    for (int r=0; r<RailNetwork.LineCount; r++)
                        Add(lot,Passengers.S+r,(int)((rail>>(r*8))&255)-1);
                Ranges[lot]=new int2(start,Access.Length);
            }
        }

        void Add(int lot,int line,int ordinal)
        {
            if ((uint)ordinal>=(uint)Counts[line]) return;
            int node=line*Stride+ordinal;
            int blocks=Journey.Blocks(lot,Nodes[node].Tile,Size);
            Access.Add(new WalkLink { Node=(ushort)node, Time=(ushort)Walking(blocks) });
        }

        int Walking(int blocks) => 5+(Imported?(blocks*5+1)/2:(blocks*28+2)/5);

        // Minutes for one bus to complete its loop.
        internal static float BusCycle(int circuit,int stops,int2 timing)
        {
            float dwell=.15f+.48f*stops, minutes=dwell+math.max(circuit*16,timing.y)/122f;
            return timing.x>0?math.max(dwell,math.clamp(minutes,2.1f*timing.x,6f*timing.x)):minutes;
        }

        // Shuttle services reverse at each end. A bus returning along a loop
        // travels the remainder of the circuit, even across the final stop.
        void EstimateRides(int line)
        {
            int first=line*Stride, n=Counts[line];
            bool loop=line<Passengers.M;
            int circuit=0;
            float wait, scale;
            if (loop)
            {
                for (int k=1; k<n; k++)
                {
                    var stop=Nodes[first+k];
                    circuit+=math.max(1,Journey.Blocks(Nodes[first+k-1].Tile,stop.Tile,Size));
                    stop.Offset=circuit;
                    Nodes[first+k]=stop;
                }
                circuit+=math.max(1,Journey.Blocks(Nodes[first+n-1].Tile,Nodes[first].Tile,Size));
                var timing=BusTimings[line];
                int fleet=math.max(1,timing.x);
                float minutes=BusCycle(circuit,n,timing);
                wait=timing.x>0?minutes/(2*fleet):2;
                scale=(minutes-.36f*n)/circuit;
            }
            else
            {
                wait=.5f*(line<Passengers.S?MIntervals[line-Passengers.M]:Atlas[(line-Passengers.S)*16].Headway);
                scale=line<Passengers.S?1f/(Imported?8:6):line<Passengers.R?1f/(Imported?8:4):1f/(Imported?12:7);
            }
            for (int a=0; a<n; a++)
            for (int b=0; b<n; b++)
            {
                if (a==b) continue;
                int d=Nodes[first+b].Offset-Nodes[first+a].Offset;
                int hops=b-a;
                float minutes;
                if (loop)
                {
                    if (hops<0) { d+=circuit; hops+=n; }
                    float outward=d*scale+hops*.36f;
                    float homeward=(circuit-d)*scale+(n-hops)*.36f;
                    minutes=(outward*3+homeward*2)/5;
                }
                else minutes=math.abs(d)*scale+math.abs(hops)*(line<Passengers.S?.36f:1f);
                Ride[(first+a)*Stride+b]=(ushort)math.clamp((int)math.round((wait+minutes)*10),1,60000);
            }
        }

        // A bounded walk between stations must remain on land or a bridge.
        // Compute it once per stop and share the links between route profiles.
        void Connect(int line,int ordinal,NativeList<TransferLink> links)
        {
            int source=Nodes[line*Stride+ordinal].Tile;
            int tail=1, radius=Imported?24:7;
            Queue[0]=source; Walk[source]=1;
            for (int j=0; j<tail; j++)
            {
                int t=Queue[j];
                if (Walk[t]>radius) continue;
                if (t%Size>0) Visit(t-1,t,ref tail);
                if (t%Size<Size-1) Visit(t+1,t,ref tail);
                if (t>=Size) Visit(t-Size,t,ref tail);
                if (t<Map.Length-Size) Visit(t+Size,t,ref tail);
            }
            for (int next=0; next<Passengers.Services; next++)
            {
                if (next==line) continue;
                for (int k=0; k<Counts[next]; k++)
                {
                    int reach=Walk[Nodes[next*Stride+k].Tile];
                    if (reach==0) continue;
                    links.Add(new TransferLink { From=line*Stride+ordinal, To=next*Stride+k,
                        Walk=Walking(reach-1)+ServiceId.TransferExtra(line,next,reach-1) });
                }
            }
            for (int i=0; i<tail; i++) Walk[Queue[i]]=0;
        }

        // Relax one transfer at a time. Freeze arrivals for each round so
        // a newly reached line cannot be used for a third change. Several
        // nearby exits often feed the same boarding platform. Keep only the
        // cheapest arrival there before expanding that service's destinations.
        void Routes(NativeList<TransferLink> links,NativeArray<int> firstLink,int offset,int penalty)
        {
            var pending=new NativeArray<ChangePath>(Total,Allocator.Temp);
            var targets=new NativeList<int>(Total,Allocator.Temp);
            for (int service=0; service<Passengers.Services; service++)
            for (int a=0; a<Counts[service]; a++)
            {
                int start=service*Stride+a, row=offset+start*Total;
                for (int i=0; i<Total; i++) Changes[row+i]=default;
                for (int pass=0; pass<2; pass++)
                {
                    int begin=pass==0?firstLink[service]:0;
                    int end=pass==0?firstLink[service+1]:links.Length;
                    for (int i=begin; i<end; i++)
                    {
                        var link=links[i];
                        ChangePath path;
                        if (pass==0)
                        {
                            if (link.From==start) continue;
                            int exit=link.From%Stride;
                            path=new ChangePath { Exit=(byte)exit, Time=Ride[start*Stride+exit] };
                        }
                        else
                        {
                            path=Changes[row+link.From];
                            // Besides being a cycle, reusing a line would let
                            // the trip compete for its own seat reservation.
                            if (path.Time==0 || link.To/Stride==service) continue;
                            path.Via=(byte)(1+link.From/Stride);
                            path.ViaFrom=path.Entry;
                            path.ViaTo=(byte)(link.From%Stride);
                        }
                        path.Time=(ushort)(path.Time+link.Walk+8);
                        path.Walk=(byte)(path.Walk+link.Walk);
                        path.Entry=(byte)(link.To%Stride);
                        var old=pending[link.To];
                        if (old.Time==0) targets.Add(link.To);
                        else if (old.Score(penalty)<=path.Score(penalty)) continue;
                        pending[link.To]=path;
                    }
                    if (targets.Length==0) break;
                    for (int i=0; i<targets.Length; i++)
                    {
                        int node=targets[i];
                        Extend(row,node,pending[node],penalty);
                        pending[node]=default;
                    }
                    targets.Clear();
                }
            }
            targets.Dispose();
            pending.Dispose();
        }

        void Extend(int row,int node,ChangePath path,int penalty)
        {
            int line=node/Stride, first=line*Stride, n=Counts[line];
            int elapsed=path.Time;
            for (int j=0; j<n; j++)
            {
                if (j==path.Entry) continue;
                int time=elapsed+Ride[node*Stride+j];
                if (time>1500) continue;
                var current=Changes[row+first+j];
                path.Time=(ushort)time;
                // Prefer fewer changes on a tie.
                if (current.Time==0 || path.Score(penalty)<current.Score(penalty))
                    Changes[row+first+j]=path;
            }
        }

        void Visit(int tile,int from,ref int tail)
        {
            if (Walk[tile]!=0 || (Map[tile].land!=Land.Plain && Map[tile].kind!=Kind.Road)) return;
            Queue[tail++]=tile;
            Walk[tile]=Walk[from]+1;
        }
    }
}
