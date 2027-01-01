using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Count approaching drivers by stop bar before adding background trips.
    // Look beyond the first junction so a feeder cannot refill a queue
    // while its tail is still blocking a different street.
    internal sealed class ApproachLoad
    {
        const float Horizon=280;
        readonly Dictionary<int,int> inbound=new();
        internal void Clear()=>inbound.Clear();
        internal void Add(RoadMotion m){
            for(int i=m.next;i<m.stops.Count;i++){
                var mark=m.stops[i];
                if(mark.distance-m.progress>Horizon)break;
                inbound.TryGetValue(mark.arm,out int count);
                inbound[mark.arm]=count+(i==m.next&&m.wait>=12?2:1);
            }
        }
        internal bool Full(RoadMotion m,JunctionNetwork signals){
            for(int i=m.next;i<m.stops.Count;i++){
                var mark=m.stops[i];
                if(mark.distance-m.progress>Horizon)break;
                if(!inbound.TryGetValue(mark.arm,out int count))continue;
                int lanes=Max(1,FloorToInt(signals.Arms[mark.arm].halfWidth/3.2f));
                // Long crossings discharge fewer vehicles per green.
                if(count>=(mark.groupSpan>0?2:3)*lanes)return true;
            }
            return false;
        }
    }

    // Non-resident journeys use the road graph, not fabricated household
    // members or a second source of demand in the economy. Populate the
    // neighborhood once, then introduce new trips on its outer streets.
    internal sealed class ThroughTraffic
    {
        internal const int Limit=160;
        internal sealed class Trip
        {
            internal readonly RoadMotion motion=new RoadMotion();
            internal readonly List<Vector3> points=new List<Vector3>(196);
            internal readonly List<float> meters=new List<float>(196);
            internal float cruise,length;
            internal readonly List<(float start,float end)> tunnels=new();
            internal bool InTunnel(){
                foreach(var interval in tunnels)
                    if(motion.progress>=interval.start&&motion.progress<interval.end)return true;
                return false;
            }
            internal readonly List<int> cells=new(56);
            internal readonly List<float> entries=new(56);
            internal int heading,exit,stream;
            internal float review;
            internal void Point(Vector3 p){
                if(points.Count!=0){
                    float d=Vector3.Distance(p,points[points.Count-1]);
                    if(d<.025f)return;
                    length+=d;
                }
                points.Add(p);meters.Add(length);
            }
        }
        internal readonly Trip[] trips=new Trip[Limit];
        readonly ApproachLoad load=new();
        readonly Tile[] tiles;
        readonly MappedStreets mapped;
        TrafficMonitor water;
        Vector3 seedCenter;
        int sequence,cursor,seeding,streetCapacity,reviewCursor;
        readonly List<int> alternate=new(80);
        uint hash;
        static readonly int[] Delta={N,1,-N,-1};
        internal ThroughTraffic(Tile[] map){
            tiles=map;
            if(RealRegion.Active)mapped=MappedStreets.For(RealRegion.Current);
            for(int i=0;i<trips.Length;i++)trips[i]=new Trip();
        }
        internal void Reset(){
            foreach(var t in trips)t.motion.live=false;
            sequence=cursor=seeding=0;
        }

        int RandomInt(int n){
            hash=unchecked(hash*1664525u+1013904223u);
            return (int)((hash>>8)%(uint)n);
        }

        internal static int Demand(float hour,float density){
            float peak=Clamp01(1-Min(Abs(hour-8),Abs(hour-17.4f))*.56f);
            float day=Clamp01(Min(hour-4.5f,23-hour)*.6f);
            return Min(Limit,CeilToInt((23+day*67+peak*65)*density));
        }

        readonly int[] routeCells=new int[54],routeTurns=new int[54];
        void GridRoute(Trip trip,int cell,int heading)
        {
            int incoming=heading,count=0;
            for(int i=0;i<54;i++){
                int mask=Streets.Links(tiles,cell%N,cell/N);
                int exits=mask&~(1<<(incoming^2));
                // Never send a through trip back around a block it just
                // entered. Small islands can otherwise fill their own exits.
                for(int d=0;d<4;d++){
                    if((exits&(1<<d))==0)continue;
                    int to=cell+Delta[d];
                    if(water?.Flooded(to,false)==true||!Catalog.CanDrive(tiles[cell],tiles[to],d)||!TurnRules.Allowed(tiles[cell],incoming,d)||
                       System.Array.IndexOf(routeCells,to,0,count)>=0)exits&=~(1<<d);
                }
                if(exits==0)break;
                int turn=incoming;
                if((exits&(1<<incoming))==0 || RandomInt(100)<25){
                    turn=RandomInt(4);
                    while((exits&(1<<turn))==0)turn=(turn+1)&3;
                }
                routeCells[count]=cell;routeTurns[count++]=turn;
                cell+=Delta[turn];incoming=turn;
                if(tiles[cell].mapped)break;
            }
            // Keep through trips from circling three sides of a junction
            // to reach an adjacent road. Check both ends of the shortcut.
            for(int i=count-3;i>=0;i--){
                if(i+2>=count)continue;
                int from=routeCells[i],to=routeCells[i+2]+Delta[routeTurns[i+2]];
                int direct=TurnRules.Heading(to-from),entry=i==0?heading:routeTurns[i-1];
                if(to-from!=Delta[direct]||direct==(entry^2)||!Curves.Connected(tiles,from,direct)||
                   !Catalog.CanDrive(tiles[from],tiles[to],direct)||!TurnRules.Allowed(tiles[from],entry,direct))continue;
                if(i+3<count&&(routeTurns[i+3]==(direct^2)||!TurnRules.Allowed(tiles[to],direct,routeTurns[i+3])))continue;
                routeTurns[i]=direct;
                count-=2;
                System.Array.Copy(routeCells,i+3,routeCells,i+1,count-i-1);
                System.Array.Copy(routeTurns,i+3,routeTurns,i+1,count-i-1);
            }
            trip.cells.Clear();
            if(count==0)return;
            for(int i=0;i<count;i++)trip.cells.Add(routeCells[i]);
            trip.heading=heading;trip.exit=routeTurns[count-1];trip.stream=sequence;
            SampleGrid(trip);
        }

        internal void SampleGrid(Trip trip){
            var cells=trip.cells;
            trip.points.Clear();trip.meters.Clear();trip.entries.Clear();trip.length=0;
            int Heading(int i)=>i<0?trip.heading:i+1>=cells.Count?trip.exit:TurnRules.Heading(cells[i+1]-cells[i]);
            for(int i=0;i<cells.Count;i++){
                trip.entries.Add(trip.length);
                int cell=cells[i],turn=Heading(i),incoming=Heading(i-1);
                int stream=LaneConnections.SelectStream(tiles,cells,i,trip.stream);
                int prior=LaneConnections.SelectStream(tiles,cells,i-1,trip.stream);
                int following=LaneConnections.SelectStream(tiles,cells,i+1,trip.stream);
                int steps=tiles[cell].roundabout?28:tiles[cell].connections!=0?12:turn==incoming&&!Curves.Curved(tiles[cell])&&tiles[cell].Median==0&&tiles[cell].lanes==0?1:8;
                for(int j=i==0?0:1;j<=steps;j++){
                    Curves.RouteSample(tiles,cell,incoming,turn,(float)j/steps,1.74f,out var point,out _,stream,
                        Heading(i-2),Heading(i+1),false,prior,following);
                    trip.Point(point);
                }
            }
        }

        int Cost(List<int> route,int start,TrafficMonitor conditions){
            int cost=0;
            for(int i=start+1;i<route.Count;i++){
                int id=route[i];
                cost+=300/Catalog.RoadSpeed(tiles[id].design)+conditions.Cost(id);
                if(i>=2&&id-route[i-1]!=route[i-1]-route[i-2])cost+=2;
            }
            return cost;
        }

        // Keep the travelled prefix, current lane, stop cursor and exit.
        // Reconsider only a turn far enough ahead to signal and change lanes.
        internal bool Reroute(Trip trip,JunctionNetwork net,RailNetwork routing,TrafficMonitor conditions){
            var m=trip.motion;var cells=trip.cells;
            if(m.entering||m.pose.Passing||m.AtJunction(net)||cells.Count<5)return false;
            int start=1;
            while(start<cells.Count&&trip.entries[start]<m.progress+48)start++;
            if(start+2>=cells.Count)return false;
            bool busy=false;
            for(int i=start+1;i<cells.Count-1;i++){
                if(tiles[cells[i]].mapped)return false;
                if(conditions.Busy(cells[i]))busy=true;
            }
            if(!busy)return false;
            alternate.Clear();
            for(int i=0;i<=start;i++)alternate.Add(cells[i]);
            if(!routing.RoadPath(cells[start],cells[^1],alternate,conditions:conditions)||alternate.Count>80)return false;
            int incoming=TurnRules.Heading(alternate[^1]-alternate[^2]);
            if((incoming^2)==trip.exit||!TurnRules.Allowed(tiles[cells[^1]],incoming,trip.exit))return false;
            for(int i=start+1;i<alternate.Count;i++)if(tiles[alternate[i]].mapped)return false;
            if(Cost(alternate,start,conditions)+10>=Cost(cells,start,conditions))return false;
            m.pose.Diverted=true;
            cells.Clear();cells.AddRange(alternate);
            SampleGrid(trip);
            net.Collect(trip.points,trip.meters,m.stops);
            m.next=0;
            while(m.next<m.stops.Count&&m.stops[m.next].distance<m.progress+RoadMotion.Nose(m.pose)-.05f)m.next++;
            return true;
        }

        void RegionalRoute(Trip trip,int edge)
        {
            int back=-1;
            float clear=0,begin=-1;
            for(int i=0;i<110&&trip.length<900||mapped.spans[edge>>1].underpass||trip.length<clear;i++){
                ref var s=ref mapped.spans[edge>>1];
                Vector3 dir=mapped.Dir(edge);
                int chosen=s.underpass?mapped.TunnelExit(edge):-1;
                if(s.underpass){
                    if(begin<0)begin=trip.length;
                    clear=trip.length+s.length+24;
                }else if(begin>=0){
                    trip.tunnels.Add((begin,trip.length));
                    begin=-1;
                }
                float best=-10;
                if(!s.underpass)for(int e=mapped.first[edge];e>=0;e=mapped.next[e]){
                    if((e>>1)==(edge>>1)||!mapped.CanDrive(e))continue;
                    ref var next=ref mapped.spans[e>>1];
                    if(Abs(s.y-next.y)>.25f||next.underpass&&(i>=110||trip.length>=900||!mapped.HasExit(e)))continue;
                    if(!next.underpass&&next.y<=.13f&&water?.Flooded(next.tile,false)==true)continue;
                    float dot=Vector3.Dot(dir,mapped.Dir(e));
                    if(dot<-.8f)continue;
                    float score=dot+RandomInt(190)*.01f;
                    if(score>best){best=score;chosen=e;}
                }
                int steps=CeilToInt(s.length/3);
                for(int j=i==0?0:1;j<=steps;j++){
                    mapped.Sample(back,edge,chosen,s.length*j/steps,false,0,out var p,out _);
                    trip.Point(p);
                }
                if(chosen<0){
                    if(begin>=0)trip.tunnels.Add((begin,trip.length));
                    break;
                }
                back=edge;edge=chosen;
            }
        }

        internal void Review(JunctionNetwork network,RailNetwork routing,TrafficMonitor conditions,float now){
            // Spread searches over frames and avoid route oscillation.
            for(int i=0;i<Limit;i++){
                var t=trips[reviewCursor];reviewCursor=(reviewCursor+1)%Limit;
                if(!t.motion.live||t.cells.Count==0||t.review>now&&t.review-now<30)continue;
                t.review=now+12;
                Reroute(t,network,routing,conditions);
                break;
            }
        }

        internal void Populate(JunctionNetwork network,Vector3 target,float hour,CitySim sim,int selected,bool running,StreetIndex street,Transit local=null)
        {
            int population=sim.Stats.Population;
            if(population<30&&sequence==0)return;
            water=local?.Conditions.ClosedRoads>0?local.Conditions:null;
            if(running&&local?.Routing!=null)Review(network,local.Routing,local.Conditions,hour*3600);
            int active=0;
            foreach(var t in trips){
                if(!t.motion.live)continue;
                if(t.motion.progress>=t.length-.01f ||
                   (t.motion.pose.Id!=selected&&(t.motion.pose.Position-target).sqrMagnitude>254*254&&!t.InTunnel())){
                    t.motion.live=false;continue;
                }
                active++;
            }
            if(sequence==0||(seedCenter-target).sqrMagnitude>115*115){
                seedCenter=target;seeding=820;
                // A waterfront and a dense grid cannot carry the same local
                // traffic. Budget one passing car per 55 m of usable lane.
                streetCapacity=Limit;
                if(mapped==null){
                    int cx=RoundToInt(target.x/Size),cz=RoundToInt(target.z/Size),lanes=0;
                    for(int z=cz-11;z<=cz+11;z++)
                    for(int x=cx-11;x<=cx+11;x++){
                        if(!Inside(x,z)||(Pos(x,z)-target).sqrMagnitude>183*183)continue;
                        ref var road=ref tiles[Index(x,z)];
                        if(road.kind!=Kind.Road||road.design==Catalog.Pedestrian)continue;
                        lanes+=road.lanes!=0?LaneLayout.Cars(road.lanes):road.design==Catalog.OneWay?1:2;
                    }
                    streetCapacity=lanes*Size/55;
                }
            }
            bool initial=seeding>0;
            if(!initial&&!running)return;
            int usual=Demand(hour,Clamp01(population/1350f));
            int demand=Min(streetCapacity,(sim.mobility?.PassingDemand(usual)??usual)+(sim.mobility?.Cars(target)??0));
            if(active>=demand){seeding=0;return;}
            load.Clear();
            local?.CountApproaches(load);
            foreach(var t in trips)if(t.motion.live)load.Add(t.motion);
            int tries=initial?75:10;
            int built=0;
            while(active<demand && tries-->0 && built<(initial?7:2)){
                int id=++sequence;
                if(seeding>0)seeding--;
                int n=(int)((uint)id*173u%529);
                int x=RoundToInt(target.x/Size)+n%23-11,z=RoundToInt(target.z/Size)+n/23-11;
                if(!Inside(x,z))continue;
                int cell=Index(x,z);
                hash=Geo.Hash((uint)(cell+id*13));
                Vector3 p=Pos(x,z);
                float sq=(p-target).sqrMagnitude;
                if(sq>183*183||!initial && sq<128*128)continue;
                int dir=RandomInt(4),edge=-1;
                if(mapped!=null && (tiles[cell].mapped||tiles[cell].kind!=Kind.Road)){
                    edge=mapped.Closest(p,dir==0?Vector3.forward:dir==1?Vector3.right:dir==2?Vector3.back:Vector3.left,out _);
                    if(edge<0||!mapped.CanDrive(edge)||mapped.spans[edge>>1].length<5)continue;
                }else{
                    if(tiles[cell].kind!=Kind.Road||tiles[cell].mapped)continue;
                    int mask=Streets.Links(tiles,x,z);
                    if(mask!=5&&mask!=10)continue;
                    if(tiles[cell].design==Catalog.Pedestrian)continue;
                    dir=tiles[cell].design==Catalog.OneWay?tiles[cell].turns&3:(mask==5?0:1)+RandomInt(2)*2;
                }
                while(trips[cursor].motion.live)cursor=(cursor+1)%Limit;
                var trip=trips[cursor];
                trip.points.Clear();trip.meters.Clear();trip.tunnels.Clear();trip.length=0;
                trip.cells.Clear();trip.review=hour*3600+3;
                if(edge<0)GridRoute(trip,cell,dir);
                else RegionalRoute(trip,edge);
                built++;
                if(trip.length<90)continue;
                float start=Min(trip.length*.4f,2.5f+RandomInt(90)*.1f);
                var m=trip.motion;
                m.ResetLane();m.progress=start;m.Position(trip.points,trip.meters);
                bool clear=true;
                if(local!=null&&!CityRendering.PriorClock)clear=!local.CoachNear(m.pose.Position,15*15);
                else for(int b=0;b<street.Count;b++){
                    ref var bus=ref street.Items[b];
                    if(bus.Kind==StreetKind.Bus && (bus.Position-m.pose.Position).sqrMagnitude<15*15){clear=false;break;}
                }
                foreach(var other in trips){
                    if(!other.motion.live)continue;
                    var diff=other.motion.pose.Position-m.pose.Position;
                    if(other.motion.pose.Passing && diff.sqrMagnitude<90*90){clear=false;break;}
                    // Joining traffic must not continually refill the space
                    // a queued driver needs to clear the next intersection.
                    float spacing=other.motion.speed<1?32:15;
                    if(diff.sqrMagnitude<spacing*spacing && Abs(Vector3.Dot(diff,MappedStreets.Right(m.pose.Forward)))<2.6f){clear=false;break;}
                }
                if(!clear)continue;
                int key=-10000-id;
                trip.cruise=(sim.mobility?.TravelSpeed??1)*4.35f*(.85f+RandomInt(33)*.01f);
                var a=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=sim.mobility?.PassingVehicle(key)??StreetVehicles.PassingModel(key),
                    Position=m.pose.Position,Forward=m.pose.Forward,Tile=m.pose.Tile,Speed=trip.cruise*.7f,Network=-1};
                // Retain the lane reservation, headway and signals of the
                // through trip. Only the body and wheel contact points change.
                uint body=Geo.Hash((uint)key+1941u)%32;
                if(a.Model<6&&body<(sim.mobility==null?4:RoundToInt(32*sim.mobility.twoWheel)))a.Special=(byte)(1+body%2);
                if(a.Model>=6){trip.cruise*=.61f;a.Speed=trip.cruise*.7f;}
                m.Start(network,trip.points,trip.meters,a,start);
                // Do not materialize on the wrong side of a stop line.
                if(m.next>0&&m.stops[m.next-1].distance>start-6||load.Full(m,network)){m.live=false;continue;}
                load.Add(m);
                active++;
            }
        }
    }
}
