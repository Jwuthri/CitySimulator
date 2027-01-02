using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // A transient field per map cell. Network IDs are the first road index plus one,
    // so zero is always the unconnected network, even if the corner is a road.
    internal struct Site
    {
        public int Openings, FirstMarket;
        public GroupMarket Groups;
        public int Group, DriveGroup, Front, Depth, Park, Clinic, School, Pollution, Coast, Retail;
        public int Parent, Trips, Flow, WorkDistance, Traffic;
        public int Rank, RouteBase, SchoolId, ClinicAddress, ParkId, Start, Basis, BaseMood;
        public RoadQueues Queues;
        public static int Fingerprint(Tile t) => (t.kind == Kind.Homes ? t.people * 8 : 0) + t.level + t.condition.closed*104729;
    }

    internal partial struct Network
    {
        public int Generation, Supply, PowerLoad, WaterLoad;
        public int Population, Shops, Offices, Industry;
        // Preference-weighted retail, factory and office positions taking orders today.
        // Permanent zoned capacity still drives planning and permits.
        internal int3 trading;
        public ZoneDemand Demand;
        public GroupMarket Groups;
        public int EmployerStart, EmployerCount;
        public int Jobs => Shops + Offices + Industry;

        internal const int RotationDays=4;
        internal void UtilitiesAt(int address,int day,out bool power,out bool water){
            // Move each address through all 100 priority ranks. Hashing the
            // date into the high bits left some blocks dry for months.
            uint seed=math.hash(new uint2((uint)address,0u));
            uint window=(uint)(day/RotationDays)%100;
            power=(seed%100+37*window)%100<PowerCoverage;
            water=((seed>>16)+43*window)%100<WaterCoverage;
        }

        public int PowerCoverage => Generation == 0 ? 0 : Generation >= PowerLoad ? 100 : 100 * Generation / PowerLoad;
        public int WaterCoverage => Supply == 0 ? 0 : Supply >= WaterLoad ? 100 : 100 * Supply / WaterLoad;

    }

    [BurstCompile(CompileSynchronously = true)]
    internal partial struct NetworkJob : IJob
    {
        public NativeArray<Tile> Map;
        public NativeArray<int> Active, ActivePrefix, Counters, Stops, Roads, Buildings, Districts;
        public int Supply, Generation, Day;
        internal const int RotatingOutages=8; // Counters[6] above the three policy bits.
        public NativeArray<ushort> Route;
        public bool Advance;
        public NativeArray<Site> Sites;
        public NativeArray<Network> Networks;
        public NativeArray<int> Queue;
        public int Size;
        public bool TransitPass, Filters, Outreach;
        public TaxBands Rates;

        public void Execute()
        {
            // Sample yesterday’s completed lots before construction ticks.
            // No reading depends on a neighbour’s new score or iteration order.
            if(Advance&&Day%7==0)ReviewBlocks();
            UpdateNetworks();
            PriceGroups();
        }

        internal static bool SameBlock(in Tile t,in Tile n,int dx,int dz){
            if(n.kind!=Kind.Homes||n.mapped||n.level<=0||n.build!=0||n.lotParent!=0)return false;
            int u=dx*1600+n.parcel.x-t.parcel.x,v=dz*1600+n.parcel.z-t.parcel.z;
            return math.abs(u)<=4000&&math.abs(v)<=4000&&u*u+v*v<=16000000;
        }

        void ReviewBlocks(){
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                var t=Map[id];
                if(t.mapped||t.kind!=Kind.Homes||t.level<=0||t.build!=0)continue;
                int broken=0,waste=0,vacant=0,homes=0,gardens=0,occupied=0;
                int x=id%Size,z=id/Size;
                for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++){
                    if((uint)(x+dx)>=Size||(uint)(z+dz)>=Size)continue;
                    var n=Map[id+dx+dz*Size];
                    if(!SameBlock(t,n,dx,dz))continue;
                    homes++;
                    if(!n.connected||!n.water||!n.power)broken++;
                    if(n.refuse>=math.max(7,n.people*3))waste++;
                    if(n.condition.closed>0||n.people==0&&n.age>21)vacant++;
                    if(n.people>0)occupied++;
                    if(n.park)gardens++;
                }
                int threshold=math.max(2,(homes+2)/3);
                int issue=homes<3?0:broken>=threshold?1:waste>=threshold?2:vacant>=threshold?3:
                    gardens*2>=homes&&occupied*4>=homes*3&&broken==0&&waste==0?5:4;
                t.blockCause=(byte)issue;
                // Restoring essentials heals a block to neutral. Investment
                // beyond that needs a lived-in street with shared green space.
                int target=issue==5?3:issue>=1&&issue<=3?-3:0;
                t.blockWeeks+=math.clamp(target-t.blockWeeks,-1,1);
                Map[id]=t;
            }
        }

        void UpdateNetworks(){
            if (!Advance) RebuildRoads();
            int policies = (TransitPass ? 1 : 0) | (Filters ? 2 : 0) | (Outreach ? 4 : 0);
            int cached=Counters[6];
            bool rebuild = !Advance || Counters[3] != 0 || (cached & ~RotatingOutages) != policies ||
                (cached & RotatingOutages)!=0 && Day%Network.RotationDays==0;
            if (Advance)
            {
                for (int j = 0; j < Counters[4]; j++)
                {
                    int i = Buildings[j];
                    Tile t = Map[i];
                    // Notice last night's moves today, as a reload does.
                    if (Sites[i].Basis != Site.Fingerprint(t)) rebuild = true;
                    if (t.build <= 0 || t.kind == Kind.Homes && Sites[i].Group == 0) continue;
                    t.build--;
                    if (t.build == 0){
                        if(Grid.Zoned(t.kind)&&!t.mapped&&!t.retainShell&&t.constructionEra==0)
                            t.constructionEra=(byte)(Day<1080?1:Day<2520?2:3);
                        rebuild=true;
                        if(Catalog.Civic(t)||t.kind==Kind.Waste)Counters[10]=1;
                    }
                    Map[i] = t;
                }
            }

            // Keep flood fills and influence maps on unchanged days. New buildings,
            // occupancy changes and service policies invalidate the cached fields.
            Networks[0] = new Network{Demand=default(Network).Measure(Rates)};
            for (int j = 0; j < Counters[5]; j++)
            {
                int g = Districts[j];
                Network net = rebuild ? default : Networks[g];
                net.EmployerCount = 0;net.trading=default;
                Networks[g] = net;
            }
            Counters[11] = rebuild ? 1 : 0;
            if (!rebuild) return;
            Counters[3] = 0;
            Counters[6] = policies;
            Networks[Map.Length + 1] = new Network { Generation = Generation, Supply = Supply };
            for (int i = 0, next = 0; i < Map.Length; i++)
            {
                Site old = Sites[i];
                if (next == Counters[0] || Active[next] != i)
                {
                    // Smoke, shops and services would add up on empty land.
                    if ((old.Pollution | old.Retail | old.Park | old.Clinic | old.School) == 0) continue;
                    old.Pollution = old.Retail = old.Park = old.Clinic = old.School = old.ClinicAddress = 0;
                    old.SchoolId = old.ParkId = -1;
                    Sites[i] = old;
                    continue;
                }
                next++;
                Sites[i] = new Site
                {
                    Group = old.Group, DriveGroup = old.DriveGroup, Front = old.Front, Depth = old.Depth, Coast = old.Coast,
                    Rank = old.Rank, RouteBase = old.RouteBase, WorkDistance = 50,
                    Queues = new RoadQueues { Capacity = old.Queues.Capacity },
                    SchoolId = -1, ParkId = -1, Basis = Site.Fingerprint(Map[i])
                };
            }
            CalculateDistricts();
            for(int j=0;j<Counters[5];j++){
                int id=Districts[j];
                var district=Networks[id];
                // Even a day when every home has utilities can be followed by
                // a different outage pattern, including at civic buildings.
                if(district.Generation>0 && district.Generation<district.PowerLoad ||
                    district.Supply>0 && district.Supply<district.WaterLoad)
                    Counters[6]|=RotatingOutages;
            }
        }

        void RebuildRoads()
        {
            Counters[4] = 0; // occupied and zoned lots
            Counters[5] = 1; // utility and employment districts
            Counters[7] = 0; // monthly street maintenance
            Districts[0] = Map.Length + 1; // inherited municipal grid
            for (int i = 0; i < Map.Length; i++)
                Sites[i] = new Site { Front = -1, WorkDistance = 50 };

            int municipalGrids = 0;
            for (int i = 0; i < Map.Length; i++)
            {
                if (Map[i].kind != Kind.Road || Sites[i].Group != 0) continue;
                LabelRoads(i);
                if (Sites[i].Group == Map.Length + 1) municipalGrids++;
            }

            int tail = 0, active = 0;
            bool pedestrian = false, oneWay = false;
            for (int i = 0; i < Map.Length; i++)
            {
                if(Map[i].walkEdges!=0){
                    Tile cleared=Map[i];cleared.walkEdges=0;Map[i]=cleared;
                }
                ActivePrefix[i] = active;
                if (Map[i].kind == Kind.Empty || Map[i].lotParent != 0) continue;
                Active[active++] = i;
                for (int line = 0; line < 8; line++) Stops[i * 8 + line] = 0;
                if (Map[i].kind != Kind.Road)
                {
                    Buildings[Counters[4]] = i;
                    Counters[4] = Counters[4] + 1;
                    continue;
                }
                if (!Map[i].mapped) Counters[7] = Counters[7] + Catalog.FullUpkeep(Map[i]);
                oneWay |= Map[i].design == Catalog.OneWay;
                pedestrian |= Map[i].design == Catalog.Pedestrian || Map[i].submergedRoad;
                Roads[tail] = i;
                var s = Sites[i];
                s.Rank = tail;
                s.RouteBase = -1;
                s.Queues.Capacity = Capacity(i);
                Sites[i] = s;
                Queue[tail++] = i;
            }
            ActivePrefix[Map.Length] = active;
            Counters[0] = active;
            Counters[1] = tail;

            // Utilities and non-residential uses reach two plots inland.
            // Check residential frontage after collecting all footprint cells.
            for (int head = 0; head < tail; head++)
            {
                int p = Queue[head];
                Site road = Sites[p];
                if (road.Depth == 2 || Map[p].slip!=0) continue;
                for (int d = 0; d < 4; d++)
                {
                    int n = Adjacent(p, d);
                    if (n < 0 || Sites[n].Group != 0 || Map[n].land != Land.Plain) continue;
                    Site site = Sites[n];
                    site.Group = road.Group;
                    site.Front = road.Front;
                    site.Depth = road.Depth + 1;
                    Sites[n] = site;
                    Queue[tail++] = n;
                }
            }

            for (int i = 0; i < Map.Length; i++)
                if (Map[i].land == Land.Sea && Map[i].kind != Kind.Road) Coast(i);
            // Surveyed buildings may be set back farther than two cells. Their
            // municipal connection survives raster gaps even without a frontage.
            for (int j = 0; j < Counters[4]; j++)
            {
                int i = Buildings[j];
                if (!Map[i].mapped) continue;
                Site s = Sites[i];
                s.Group = Map.Length + 1;
                Sites[i] = s;
            }
            // Choose the closest served edge before assigning routes. One
            // site belongs to exactly one district even if it fronts two roads.
            for (int j = 0; j < active; j++)
            {
                int i = Active[j];
                Tile t = Map[i];
                if (t.parcel.Active)
                {
                    // A different district across the back garden cannot serve
                    // a parcel whose entrance interval has been demolished.
                    int street = t.parcel.street;
                    Tile parent = Map[street];
                    bool linked = parent.kind == Kind.Road && (t.curveA==t.curveB ? parent.curveTo==0 : parent.curveTo>0) &&
                        parent.curveA == t.curveA && parent.curveC == t.curveC && parent.curveB == t.curveB;
                    Site access = Sites[i];
                    access.Group = linked ? Sites[street].Group : 0;
                    access.Front = linked ? street : -1;
                    access.Depth = linked ? 1 : 0;
                    Sites[i] = access;
                    continue;
                }
                bool home=t.kind==Kind.Homes&&!t.mapped;
                if (t.Area == 1&&!home) continue;
                Site site = Sites[i];
                int corner = i - t.west - t.south * Size;
                for (int z = 0; z < t.Depth; z++)
                for (int x = 0; x < t.Width; x++)
                {
                    int address=corner+x+z*Size;
                    if(t.garden!=0&&address!=i&&Map[address].lotParent!=i+1)continue;
                    Site edge = Sites[address];
                    if (edge.Group == 0 || site.Group != 0 && site.Depth <= edge.Depth) continue;
                    site.Group = edge.Group;
                    site.Front = edge.Front;
                    site.Depth = edge.Depth;
                }
                if(home&&site.Depth!=1){
                    site.Group=site.Depth=0;site.Front=-1;
                    // Only an existing, physically reserved passage can
                    // serve a rear home. A nearby street alone never does.
                    int d=t.homeWalk-1;
                    if((uint)d<4&&t.level>0&&HomeFronts.CanShare(t)&&t.turns==0){
                        int step=HomeFronts.Step(d,Size),middle=i+step,street=i+2*step;
                        if((uint)street<Map.Length&&math.abs(i%Size-street%Size)+math.abs(i/Size-street/Size)==2&&
                           Map[street].kind==Kind.Road&&HomeFronts.CanShare(Map[middle])){
                            var host=Map[middle];
                            host.walkEdges|=(byte)(1<<((d+1)&3));Map[middle]=host;
                            t.walkEdges|=(byte)(HomeFronts.RearFlag|(1<<d));Map[i]=t;
                            site.Group=Sites[street].Group;site.Front=street;site.Depth=2;
                        }
                    }
                }
                Sites[i] = site;
            }
            // A street can carry utilities in both directions while allowing
            // traffic in just one. Keep the two kinds of access independent.
            // Separate imported street grids also share municipal utilities.
            if (pedestrian || oneWay || municipalGrids > 1) LabelDriveGroups();
            int offset = 0;
            for (int j = 0; j < active; j++)
            {
                int i = Active[j];
                Tile t = Map[i];
                if (t.kind == Kind.Road && t.busMask != 0) LinkStops(i, t.busMask);
                if (!Catalog.Civic(t) && !Catalog.Business(t.kind) && !Catalog.Mixed(t)) continue;
                int front = Sites[i].Front;
                if (front < 0 || Sites[front].RouteBase >= 0 || offset + Counters[1] > Route.Length ||
                    Counters[1] > 16384) continue;
                CachePaths(front, offset);
                offset += Counters[1];
            }
            // Preserve workplace priority and the existing routing memory cap.
            // A different path home matters only on directional networks.
            if (oneWay && Counters[1] <= 16384)
            {
                for (int j = 0; j < Counters[4] && offset + Counters[1] <= Route.Length; j++)
                {
                    int i = Buildings[j], front = Sites[i].Front;
                    if (Map[i].kind != Kind.Homes || front < 0 || Sites[front].RouteBase >= 0) continue;
                    CachePaths(front, offset);
                    offset += Counters[1];
                }
            }
        }

        // The trip counts represent a sample of each city's population. Real
        // regions distribute that sample over many more streets per resident.
        byte Capacity(int i)
        {
            int mask = 0, branches = 0, adjustment=0;
            for (int d = 0; d < 4; d++)
            {
                int n = Adjacent(i,d);
                if (n < 0 || Map[n].kind != Kind.Road) continue;
                mask |= 1 << d;
                branches++;
                // Capacity at the approach reflects its own right of way.
                if(Map[n].junction!=0 && Inbound(i,n,d^1)){
                    int arms=0;
                    for(int k=0;k<4;k++){
                        int j=Adjacent(n,k);
                        if(j>=0&&Map[j].kind==Kind.Road)arms++;
                    }
                    if(arms>=3){
                        var sign=Junction.Rule(Map[n].junction,Approach(d));
                        adjustment+=sign==RoadSign.Stop?-38:sign==RoadSign.Yield?-15:sign==RoadSign.Priority?18:0;
                    }
                }
            }
            Tile road = Map[i];
            int flow = branches >= 4 ? 55 : branches == 3 ? 68 :
                branches == 2 && mask != 3 && mask != 12 ? 84 : 108;
            flow=flow*math.clamp(100+adjustment,45,120)/100;
            if (road.land == Land.Sea) flow = math.min(flow, 52);
            if (road.curveTo > 0) flow = math.min(flow, 86);
            return (byte)(road.mapped ? flow / 4 : flow * Catalog.RoadFlow(road) / 100);
        }

        void LinkStops(int stop, int mask)
        {
            int cx = stop % Size, cy = stop / Size;
            int radius = Sites[stop].Group == Map.Length + 1 ? 14 : 5;
            for (int y = math.max(0, cy - radius); y <= math.min(Size - 1, cy + radius); y++)
            for (int x = math.max(0, cx - radius); x <= math.min(Size - 1, cx + radius); x++)
            {
                int i = x + y * Size;
                if (Map[i].kind == Kind.Empty || Map[i].lotParent != 0 || Sites[stop].Group != Sites[i].Group) continue;
                int d = (x - cx) * (x - cx) + (y - cy) * (y - cy);
                if (d > radius * radius) continue;
                for (int line = 0; line < 8; line++)
                {
                    if ((mask & (1 << line)) == 0) continue;
                    int prev = Stops[i * 8 + line] - 1;
                    int dx = prev % Size - x, dy = prev / Size - y;
                    if (prev < 0 || d < dx * dx + dy * dy) Stops[i * 8 + line] = stop + 1;
                }
            }
        }

        // Adjacent visits W,E,S,N while vehicle headings run clockwise from
        // north. Inbound takes the position of the predecessor relative to 'to'.
        static int Approach(int d)=>d==0?1:d==1?3:d==2?0:2;
        bool Inbound(int from,int to,int d)=>Catalog.CanDrive(Map[from],Map[to],Approach(d));

        // Kosaraju's two passes label streets that can reach each other,
        // even when neither address fits in the bounded shortest-path cache.
        // The first pass stores its next edge as a negative temporary label.
        // An explicit stack also handles very long one-way corridors.
        void LabelDriveGroups()
        {
            int n = Counters[1], count = 0;
            var order = new NativeArray<int>(n, Allocator.Temp, NativeArrayOptions.UninitializedMemory);
            for (int j = 0; j < n; j++)
            {
                int start = Roads[j];
                Site root = Sites[start];
                if (root.DriveGroup != 0) continue;
                root.DriveGroup = -1;
                Sites[start] = root;
                int top = 0;
                Queue[0] = start;
                while (top >= 0)
                {
                    int p = Queue[top];
                    Site at = Sites[p];
                    int d = -at.DriveGroup - 1;
                    if (d == 4)
                    {
                        order[count++] = p;
                        top--;
                        continue;
                    }
                    at.DriveGroup--;
                    Sites[p] = at;
                    int next = Adjacent(p, d);
                    if (next < 0 || Map[next].kind != Kind.Road || Sites[next].DriveGroup != 0 ||
                        !Inbound(p, next, d ^ 1)) continue;
                    Site child = Sites[next];
                    child.DriveGroup = -1;
                    Sites[next] = child;
                    Queue[++top] = next;
                }
            }
            while (count > 0)
            {
                int start = order[--count];
                Site root = Sites[start];
                if (root.DriveGroup > 0) continue;
                root.DriveGroup = start + 1;
                Sites[start] = root;
                Queue[0] = start;
                int tail = 1;
                for (int head = 0; head < tail; head++)
                {
                    int p = Queue[head];
                    for (int d = 0; d < 4; d++)
                    {
                        int prev = Adjacent(p, d);
                        if (prev < 0 || Map[prev].kind != Kind.Road || Sites[prev].DriveGroup > 0 ||
                            !Inbound(prev, p, d)) continue;
                        Site road = Sites[prev];
                        road.DriveGroup = root.DriveGroup;
                        Sites[prev] = road;
                        Queue[tail++] = prev;
                    }
                }
            }
            order.Dispose();
        }

        // A compact destination tree stores distance plus the next turn for every approach.
        // Rebuild only on edits. Cache size is bounded independently of total map area.
        void CachePaths(int front, int offset)
        {
            int n = Counters[1];
            for (int j = 0; j < n; j++) Route[offset + j] = 0;
            var end = Sites[front];
            end.RouteBase = offset;
            Sites[front] = end;
            Queue[0] = front;
            int tail = 1;
            for (int head = 0; head < tail; head++)
            {
                int p = Queue[head];
                int distance = 1 + (Route[offset + Sites[p].Rank] >> 2);
                if (distance > 16383) continue;
                for (int d = 0; d < 4; d++)
                {
                    int q = Adjacent(p, d);
                    if (q < 0 || q == front || Map[q].kind != Kind.Road) continue;
                    int at = offset + Sites[q].Rank;
                    if (Route[at] != 0 || !Inbound(q,p,d)) continue;
                    Route[at] = (ushort)((distance << 2) | (d ^ 1));
                    Queue[tail++] = q;
                }
            }
        }

        void CalculateDistricts()
        {
            for (int j = 0; j < Counters[0]; j++)
            {
                int i = Active[j];
                var t = Map[i];
                if (t.build > 0 || (Grid.Zoned(t.kind) && t.level == 0)) continue;
                if (t.kind == Kind.Industry && t.level > 0) Influence(i, t.kind, 5, Filters ? Catalog.Emissions(t) * 2 / 5 : Catalog.Emissions(t));
                int g = Sites[i].Group;
                if (g == 0 || t.kind == Kind.Empty || t.kind == Kind.Road) continue;
                if (t.kind == Kind.Shops && t.level > 0) Influence(i, t.kind, 5, 8 + 2 * math.min(t.level, 3));
                if (Catalog.Mixed(t)) Influence(i, Kind.Shops, 4, 5 + math.min(t.level, 3));
                var net = Networks[g];
                net.PowerLoad += Catalog.PowerLoad(t);
                net.WaterLoad += Catalog.WaterLoad(t);
                switch (t.kind)
                {
                    case Kind.Power: net.Generation += Catalog.Supply(t); break;
                    case Kind.Water: net.Supply += Catalog.Supply(t); break;
                    case Kind.Homes:
                        net.AddHomes(t);
                        if (Catalog.Mixed(t)) net.AddJobs(t,Catalog.JobCapacity(t));
                        break;
                    case Kind.Shops: case Kind.Offices: case Kind.Industry:
                        net.AddJobs(t,Catalog.JobCapacity(t)); break;
                }
                Networks[g] = net;
            }

            BalanceTunnels();
            for (int j = 0; j < Counters[0]; j++)
            {
                int i = Active[j];
                var kind = Map[i].kind;
                if (Map[i].build > 0 || (kind != Kind.Park && kind != Kind.Clinic && kind != Kind.School)) continue;
                int g = Sites[i].Group;
                if (g == 0) continue;
                var net = Networks[g];
                int radius = Catalog.Reach(Map[i], Outreach);
                if(radius<=0)continue;
                if(kind!=Kind.Park){
                    net.UtilitiesAt(i,Day,out bool power,out bool water);
                    if(!power||!water)continue;
                }
                Influence(i,kind,radius,100);
            }

            RouteTrips(Kind.Shops, 2);
            RouteTrips(Kind.Industry, 4);
            for (int j = 0; j < Counters[1]; j++)
            {
                int i = Roads[j];
                Site road = Sites[i];
                road.Queues.Forecast(EstimatedDrivers(road.Trips));
                Sites[i] = road;
            }
            for (int j = 0; j < Counters[0]; j++)
            {
                int i = Active[j];
                Site s = Sites[i];
                if (s.Front < 0) continue;
                Site road = Sites[s.Front];
                int trips = TransitPass ? road.Trips * 3 / 5 : road.Trips;
                // Chronic queues reduce frontage value and neighborhood mood.
                int peak = (road.Queues.ExpectedAM + road.Queues.ExpectedPM) / 2;
                s.Traffic = math.min(100, 100 * trips / (115 + trips) + math.max(0,peak - 45) / 5);
                s.WorkDistance = road.WorkDistance;
                Sites[i] = s;
            }
        }

        int Adjacent(int p, int direction)
        {
            switch (direction)
            {
                case 0: return p % Size == 0 ? -1 : p - 1;
                case 1: return p % Size == Size - 1 ? -1 : p + 1;
                case 2: return p < Size ? -1 : p - Size;
                default: return p >= Map.Length - Size ? -1 : p + Size;
            }
        }

        void LabelRoads(int start)
        {
            int id = start + 1;
            Networks[id] = default;
            bool imported = false;
            Queue[0] = start;
            Sites[start] = new Site { Front = start, Group = id, WorkDistance = 50 };
            int tail = 1;
            for (int head = 0; head < tail; head++)
            {
                int p = Queue[head];
                imported |= Map[p].mapped;
                for (int d = 0; d < 4; d++)
                {
                    int n = Adjacent(p, d);
                    if (n < 0 || Map[n].kind != Kind.Road || Sites[n].Group != 0) continue;
                    Sites[n] = new Site { Front = n, Group = id, WorkDistance = 50 };
                    Queue[tail++] = n;
                }
            }
            if (!imported)
            {
                Districts[Counters[5]] = id;
                Counters[5] = Counters[5] + 1;
                return;
            }
            for (int j = 0; j < tail; j++)
            {
                int i = Queue[j];
                Site road = Sites[i];
                road.Group = Map.Length + 1;
                Sites[i] = road;
            }
        }

        void Coast(int p)
        {
            for (int d = 0; d < 4; d++)
            {
                int n = Adjacent(p, d);
                if (n < 0 || Map[n].land != Land.Plain) continue;
                Site s = Sites[n];
                s.Coast = 9;
                Sites[n] = s;
            }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        void Influence(int source, Kind kind, int radius, int amount)
        {
            Tile origin = Map[source];
            int cx = 2 * (source % Size - origin.west) + origin.Width - 1;
            int cy = 2 * (source / Size - origin.south) + origin.Depth - 1;
            int r2 = 4 * radius * radius;
            int group = Sites[source].Group;
            for (int y = math.max(0, cy / 2 - radius); y <= math.min(Size - 1, cy / 2 + radius); y++)
            for (int x = math.max(0, cx / 2 - radius); x <= math.min(Size - 1, cx / 2 + radius); x++)
            {
                int dx = 2*x - cx, dy = 2*y - cy;
                if (!Catalog.InRange(dx,dy,radius)) continue;
                int dist = dx*dx + dy*dy;
                int n = y * Size + x;
                Site s = Sites[n];
                int influence = math.max(1, amount * (r2 - dist) / r2);
                // Smoke crosses roads and rivers. Schools and clinics serve their road district.
                if (kind == Kind.Industry) s.Pollution = math.min(100, s.Pollution + influence);
                else if (kind == Kind.Park)
                {
                    if (influence > s.Park)
                    {
                        s.Park = influence;
                        s.ParkId = s.Group == group ? source : -1;
                    }
                }
                else if (s.Group != group) continue;
                else if (kind == Kind.Shops) s.Retail += influence;
                else if (kind == Kind.Clinic)
                {
                    if (influence > s.Clinic)
                    {
                        s.Clinic = influence;
                        s.ClinicAddress = source + 1;
                    }
                }
                else if (influence > s.School) { s.School = influence; s.SchoolId = source; }
                Sites[n] = s;
            }
        }

        // One breadth-first shortest path forest per workplace category. Walking
        // the queue backwards accumulates all commute flows in linear time.
        int EstimatedDrivers(int trips) => TransitPass ? (trips * 2 + 2) / 5 : (trips * 2 + 1) / 3;

        void RouteTrips(Kind destination, int workersPerTen)
        {
            int tail = 0;
            for (int j = 0; j < Counters[1]; j++)
            {
                int i = Roads[j];
                Site r = Sites[i];
                r.Parent = -1;
                r.Flow = 0;
                r.Depth = 0;
                r.Queues.Wave = 0;
                Sites[i] = r;
            }

            for (int j = 0; j < Counters[4]; j++)
            {
                int i = Buildings[j];
                var t = Map[i];
                // Office and shop commutes share the service-sector traffic pass.
                bool target=t.kind==destination || destination==Kind.Shops && (t.kind==Kind.Offices || Catalog.Mixed(t));
                if (t.build > 0 || t.level == 0 || (t.kind != Kind.Homes && !target)) continue;
                int front = Sites[i].Front;
                if (front < 0 || Map[front].design==Catalog.Pedestrian) continue;
                Site road = Sites[front];
                if (t.kind == Kind.Homes)
                {
                    int trips = (t.people * workersPerTen + (t.mapped ? 5 : 0)) / 10;
                    road.Flow += trips;
                    road.Trips += trips / 3;
                }
                // A single mixed-use lot supplies commuter origins and destinations.
                if (target)
                {
                    road.Trips += Catalog.JobCapacity(t) / 4;
                    if (road.Parent < 0)
                    {
                        Queue[tail++] = front;
                        road.Parent = front;
                    }
                }
                Sites[front] = road;
            }

            for (int head = 0; head < tail; head++)
            {
                int p = Queue[head];
                Site a = Sites[p];
                a.WorkDistance = math.min(a.WorkDistance, a.Depth);
                Sites[p] = a;
                for (int d = 0; d < 4; d++)
                {
                    int n = Adjacent(p, d);
                    if (n < 0 || Map[n].kind != Kind.Road || Sites[n].Parent >= 0 ||
                        Sites[n].DriveGroup != a.DriveGroup || !Inbound(n,p,d)) continue;
                    Site s = Sites[n];
                    s.Parent = p;
                    s.Depth = a.Depth + 1;
                    Sites[n] = s;
                    Queue[tail++] = n;
                }
            }
            for (int head = tail - 1; head >= 0; head--)
            {
                int p = Queue[head];
                Site a = Sites[p];
                a.Trips += a.Flow;
                // In the evening, journeys run away from workplaces. An
                // obstruction on the way home backs up toward the parent.
                int local = a.Queues.Pressure(EstimatedDrivers(a.Trips));
                a.Queues.Wave = (byte)math.max(local, (int)a.Queues.Wave);
                a.Queues.TowardHomes = (byte)math.max((int)a.Queues.TowardHomes, a.Queues.Wave);
                Sites[p] = a;
                if (a.Parent == p) continue;
                Site parent = Sites[a.Parent];
                parent.Flow += a.Flow;
                if (a.Flow > 0)
                    parent.Queues.Wave = (byte)math.max((int)parent.Queues.Wave, RoadQueues.Upstream(a.Queues.Wave));
                Sites[a.Parent] = parent;
            }
            // Morning queues propagate in the opposite direction. A parent
            // always precedes its feeders, so no iterative relaxation is needed.
            for (int head = 0; head < tail; head++)
            {
                int p = Queue[head];
                Site a = Sites[p];
                int pressure = a.Queues.Pressure(EstimatedDrivers(a.Trips));
                if (a.Parent != p && a.Flow > 0)
                    pressure = math.max(pressure, RoadQueues.Upstream(Sites[a.Parent].Queues.Wave));
                a.Queues.Wave = (byte)pressure;
                a.Queues.TowardJobs = (byte)math.max((int)a.Queues.TowardJobs, pressure);
                Sites[p] = a;
            }
        }
    }
}
