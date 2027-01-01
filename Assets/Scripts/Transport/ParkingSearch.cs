using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParkingLot
    {
        internal readonly List<ParkingVisit> searches=new List<ParkingVisit>();
        internal ParkingLot(int street,int heading){
            id=front=street;yaw=90*heading;curb=open=true;
            width=depth=16;usable=1;
            center=Pos(street%N,street/N);
            var turn=Quaternion.Euler(0,yaw,0);
            Vector3 World(float x,float z)=>center+turn*new Vector3(x,Streets.Surface,z);
            var b=new ParkingBay{number=1,local=new Vector2(4.8f,0),nose=Vector2.up,
                position=World(4.8f,0),forward=turn*Vector3.forward,drive=new ParkingPath(),
                pullOut=new ParkingPath(),toStreet=new ParkingPath()};
            // Parallel parking, with the car straightening as it stops.
            for(int i=0;i<=12;i++){
                float f=i/12f;
                b.drive.Add(World(SmoothStep(1.74f,4.8f,f),-6.1f*(1-f)));
                b.pullOut.Add(World(SmoothStep(4.8f,1.74f,f),6.1f*f));
            }
            b.toStreet.Add(World(6.42f,.04f));b.toStreet.Add(World(6.78f,.04f));
            b.walk=b.toStreet;
            bays.Add(b);
        }

        internal ParkingVisit NextSearch(float now,bool street){
            ParkingVisit best=null;
            float delay=float.MaxValue;
            foreach(var v in searches){
                if(v.Missed||v.lot.curb!=street)continue;
                float wait=now>=v.Approach?1440+v.Enter-now:Max(0,v.Enter-now);
                if(wait<delay){delay=wait;best=v;}
            }
            return best;
        }
    }

    internal sealed partial class ParkingBook
    {
        const int Radius=10;
        readonly Func<ParkingLot,ParkingLot,ParkingPath> link;
        readonly List<(ParkingLot lot,Citizen person)> requests=new List<(ParkingLot,Citizen)>();
        internal void Queue(ParkingLot address,Citizen person)=>requests.Add((address,person));

        // Every path starts at the intended building's access street. A
        // breadth-first expansion follows connected roads rather than radial
        // distance across water, walls or inaccessible adjoining districts.
        sealed class Option
        {
            public ParkingLot host;
            public ParkingPath drive,sidewalk;
            public bool checkedAccess;
            public int cost,node;
        }
        static readonly int[] Step={N,1,-N,-1};
        static int Direction(int delta)=>delta==N?0:delta==1?1:delta==-N?2:3;

        ParkingPath Trace(List<int> road,ParkingLot host){
            var route=new ParkingPath();
            for(int i=0;i<road.Count;i++){
                int tile=road[i];
                int enter=i==0?Direction(road[1]-tile):Direction(tile-road[i-1]);
                int exit=i+1==road.Count?enter:Direction(road[i+1]-tile);
                bool last=i+1==road.Count;
                float start=i==0?.5f:0,end=last?.5f:1;
                if(last && host!=null && host.curb){
                    // If the bay is across the street, pass it and turn
                    // on the road before pulling in on the correct side.
                    if(enter==host.yaw/90)end=(8f-6.1f)/16f;
                    else {
                        for(int k=0;k<=16;k++){
                            float angle=PI*k/16;
                            Vector3 point=host.center+Quaternion.Euler(0,host.yaw,0)*
                                new Vector3(-1.74f*Cos(angle),Streets.Surface,-6.1f-1.74f*Sin(angle));
                            route.Add(point);
                        }
                        continue;
                    }
                }
                int samples=sim.Tiles[tile].roundabout?28:enter!=exit||sim.Tiles[tile].connections!=0?12:
                    Curves.Curved(sim.Tiles[tile])||sim.Tiles[tile].mapped||sim.Tiles[tile].Median!=0||sim.Tiles[tile].lanes!=0?6:1;
                for(int j=0;j<=samples;j++){
                    Curves.RouteSample(sim.Tiles,tile,enter,exit,Lerp(start,end,(float)j/samples),1.74f,out var p,out _,0,
                        i>=2?Direction(road[i-1]-road[i-2]):enter,i+2<road.Count?Direction(road[i+2]-road[i+1]):exit);
                    route.Add(p);
                }
            }
            return route;
        }

        sealed class Area
        {
            internal readonly List<Option> options=new List<Option>();
            internal ParkingPath circuit;
            internal readonly List<(int road,int parent,bool first)> nodes=new List<(int,int,bool)>();
            internal void RoadTo(int index,List<int> path){
                path.Clear();
                for(int i=index;i>=0;i=nodes[i].parent)path.Add(nodes[i].road);
                path.Reverse();
            }
        }

        readonly List<int> searchRoad=new List<int>(Radius+2);

        // Resolve only the candidates that have an available stay. A full
        // neighbourhood can have hundreds of theoretical walking links.
        bool Prepare(Area area,Option option,ParkingLot target){
            if(option.checkedAccess)return option.drive!=null;
            option.checkedAccess=true;
            option.sidewalk=link(option.host,target);
            if(option.sidewalk==null||option.sidewalk.points.Count==0)return false;
            if(sim.Tiles[target.front].design==Catalog.Pedestrian&&option.sidewalk.Length>160)return false;
            area.RoadTo(option.node,searchRoad);
            if(searchRoad.Count==1){
                if(area.nodes.Count<2)return false;
                searchRoad.Add(area.nodes[1].road);searchRoad.Add(area.nodes[0].road);
            }
            option.drive=Trace(searchRoad,option.host);
            return true;
        }

        Area Explore(ParkingLot target,Dictionary<int,List<ParkingLot>> fronts,Dictionary<int,ParkingLot> temporary=null){
            var area=new Area();
            int root=target.front;
            // Drivers search from the vehicle end of the pedestrian link.
            // Keep target.front at the shop for the walking leg.
            if((uint)root<sim.Tiles.Length&&sim.Tiles[root].design==Catalog.Pedestrian){
                root=sim.LoadingPoint(root,out _);
                if(root<0)return area;
            }
            var nodes=area.nodes;
            nodes.Add((root,-1,true));
            // At a restricted intersection a different approach may open
            // another exit. Offer its parking just once, at the shortest cost.
            var seen=new Dictionary<int,int>{{root,15}};
            int begin=0;
            for(int depth=0;depth<=Radius;depth++){
                int limit=nodes.Count;
                for(int n=begin;n<limit;n++){
                    var (at,parent,first)=nodes[n];
                    ref var tile=ref sim.Tiles[at];
                    int enter=parent<0?-1:Direction(at-nodes[parent].road);
                    if(depth<Radius)for(int k=0;k<4;k++){
                        if(!Curves.Connected(sim.Tiles,at,k))continue;
                        int next=at+Step[k];
                        seen.TryGetValue(next,out int mask);
                        if((mask&(1<<k))!=0)continue;
                        // A failed search retraces the same streets, so both
                        // the movement and its reverse must be legal.
                        if(enter>=0&&((enter^2)==k||!TurnRules.Allowed(tile,enter,k)||
                            !TurnRules.Allowed(tile,k^2,enter^2)))continue;
                        ref var dest=ref sim.Tiles[next];
                        if(!Catalog.CanDrive(tile,dest,k)||!Catalog.CanDrive(dest,tile,k^2))continue;
                        seen[next]=dest.noTurns==0?15:mask|(1<<k);
                        nodes.Add((next,n,mask==0));
                    }
                    if(!first)continue;
                    void Offer(ParkingLot candidate){
                        if(candidate==target || !candidate.open || candidate.usable==0 || (target.addressOnly?!candidate.Public:target.fromStreet==null))return;
                        area.options.Add(new Option{host=candidate,node=n,cost=depth*2+candidate.fee});
                    }
                    if(fronts.TryGetValue(at,out var neighbours))foreach(var other in neighbours)Offer(other);
                    if(target.addressOnly||at==root||railway!=null&&railway.BlocksCurb(at))continue;
                    int direction=Streets.CurbDirection(sim.Tiles,at);
                    if(direction<0)continue;
                    if(!lots.TryGetValue(at,out var curb)){
                        var pool=temporary??lots;
                        if(!pool.TryGetValue(at,out curb))pool[at]=curb=new ParkingLot(at,direction);
                    }
                    Offer(curb);
                }
                begin=limit;
                if(begin==nodes.Count)break;
            }
            // Even a fruitless search is visible. Follow a road out and
            // double back, without creating a phantom space at the entrance.
            if(nodes.Count>1){
                area.RoadTo(nodes.Count-1,searchRoad);
                for(int j=searchRoad.Count-2;j>=0;j--)searchRoad.Add(searchRoad[j]);
                area.circuit=Trace(searchRoad,null);
            }
            if(facilities.Count>0)area.options.Sort((a,b)=>a.cost==b.cost?a.host.id.CompareTo(b.host.id):a.cost.CompareTo(b.cost));
            return area;
        }

        // Existing users of each parking site keep priority. The second
        // pass may fill any gap, including between two daytime appointments.
        // Deliveries may use a legal lay-by only when no reserved manoeuvre
        // overlaps their full unloading interval. Do not create parking demand.
        internal bool CanStopAlongside(int road){
            if(railway!=null&&railway.BlocksCurb(road))return false;
            var tile=sim.Tiles[road];
            return tile.lanes==0&&!CycleTracks.Active(tile)&&Streets.CurbDirection(sim.Tiles,road)>=0;
        }
        internal bool LoadingSpace(int road,int arrival,Vector3 door,out Vector3 van,out Vector3 heading,int duration=4){
            van=heading=default;
            int dir=Streets.CurbDirection(sim.Tiles,road);
            if(dir<0||railway!=null&&railway.BlocksCurb(road))return false;
            if(lots.TryGetValue(road,out var site)&&(!site.curb||site.bays.Count==0||
               !Available(site.bays[0],arrival,arrival+duration)))return false;
            // These bays are cardinal. Avoid a native Euler call on each
            // visible delivery and keep the curb and road axes identical.
            var center=Pos(road%N,road/N);
            var forward=dir switch{0=>Vector3.forward,1=>Vector3.right,2=>Vector3.back,_=>Vector3.left};
            var right=MappedStreets.Right(forward);
            if(Vector3.Dot(door-center,right)<5.9f)return false;
            van=center+right*4.8f+Vector3.up*Streets.Surface;
            heading=forward;
            return true;
        }
        static float ClockMinute(float minute)=>minute>=0&&minute<1440?minute:minute-1440*Floor(minute/1440);
        internal static bool Available(ParkingBay bay,float start,float end){
            // Include manoeuvres before minute zero or after 1440. Compare
            // half-open intervals on the same daily clock as overnight stays.
            if(bay.calendar.Count==0)return true;
            if(end-start>=1440)return false;
            start=ClockMinute(start);end=ClockMinute(end);
            bool night=start>end;
            foreach(var prior in bay.calendar){
                float a=prior.Approach,b=prior.Clear;
                if(b-a>=1440)return false;
                a=ClockMinute(a);b=ClockMinute(b);
                if(night){
                    if(a>b||a<end||b>start)return false;
                }else if(a>b){
                    if(start<b||end>a)return false;
                }else if(start<b&&end>a)return false;
            }
            return true;
        }

        ParkingVisit Search(Area area,ParkingLot target,Citizen c,Dictionary<ParkingBay,ParkingBay> planned=null,int first=-1,int second=-1){
            bool home=target.id==c.Home;
            float incoming=home?c.ReturnTime:c.Outbound,outgoing=home?c.Outbound:c.ReturnTime;
            float start=home?c.RoadDeparture+incoming:c.RoadArrival,end=home?c.RoadArrival-outgoing:c.RoadDeparture;
            var visit=new ParkingVisit{destination=target,id=c.Id,home=c.Home,
                member=Member(c),style=StreetActor.Look(c),model=StreetVehicles.PrivateModel(c.Id,c.IncomeTier)};
            foreach(var option in area.options){
                var host=option.host;
                if(host.curb&&(host.id==first||host.id==second))continue;
                // Higher fees deter some drivers even with no closer option.
                if(host.Public && host.fee>3+Geo.Hash((uint)c.Id+719u)%28)continue;
                foreach(var bay in host.bays){
                    if(!bay.Accessible || bay.toStreet==null || !Available(bay,start,end))continue;
                    if(!Prepare(area,option,target))break;
                    // Stagger people with a common shift time along the aisle.
                    float walk=.09f+(Geo.Hash((uint)c.Id+31)%100)*.004f+
                        (bay.toStreet.Length+option.sidewalk.Length+target.fromStreet.Length)/76;
                    float drive=.1f+bay.drive.Length/126;
                    float cruise=.08f+option.drive.Length/219;
                    float enter=Min(1,incoming*.425f/(walk+drive+cruise));
                    float leave=Min(1,outgoing*.425f/(walk+drive));
                    float approach=start-(walk+drive)*enter,clear=end+(walk+drive)*leave;
                    if(host.curb&&CurbWindow.Blocks(sim.Tiles,host.id,approach,clear))continue;
                    if(!Available(bay,approach,clear))continue;
                    visit.lot=host;visit.bay=bay;visit.search=option.drive;
                    visit.cruising=cruise*enter;
                    visit.walkIn=walk*enter;visit.walkOut=walk*leave;
                    visit.driveIn=drive*enter;visit.driveOut=drive*leave;
                    visit.arrival=start-visit.walkIn;visit.departure=end+visit.walkOut;
                    if(planned!=null){
                        if(!planned.TryGetValue(bay,out var shadow))planned[bay]=shadow=new ParkingBay();
                        if(!Available(shadow,approach,clear))continue;
                        shadow.calendar.Add(visit);
                        return visit;
                    }
                    visit.remoteWalk=new ParkingPath();
                    foreach(var p in bay.toStreet.points)visit.remoteWalk.Add(p);
                    foreach(var p in option.sidewalk.points)visit.remoteWalk.Add(p);
                    foreach(var p in target.fromStreet.points)visit.remoteWalk.Add(p);
                    host.stays.Add(visit);target.searches.Add(visit);Add(visit);
                    return visit;
                }
            }
            if(planned!=null)return null;
            // Count only requests still unmet after checking curb and public spaces.
            missedByAddress.TryGetValue(target.id,out int missed);
            missedByAddress[target.id]=missed+1;
            if(!home)missedDrivers.Add(c.Id);
            if(target.addressOnly||area.circuit==null)return null;
            visit.lot=target;visit.search=area.circuit;
            visit.arrival=start;visit.departure=end;
            visit.cruising=Min(incoming*.425f,visit.search.Length/219+.1f);
            target.searches.Add(visit);Add(visit);
            return visit;
        }

        Dictionary<int,List<ParkingLot>> OpenFronts(){
            var fronts=new Dictionary<int,List<ParkingLot>>();

            foreach(var lot in lots.Values){
                if(!lot.open)continue;
                if(!fronts.TryGetValue(lot.front,out var sites))fronts.Add(lot.front,sites=new List<ParkingLot>());
                sites.Add(lot);
            }
            foreach(var sites in fronts.Values)sites.Sort((a,b)=>a.id.CompareTo(b.id));
            return fronts;
        }

        internal (int moved,int lost,float prior,float next) PreviewLoading(int first,int second,int from,int to){
            var moved=new List<ParkingVisit>();
            foreach(var v in visits.Values)
                if(!v.Missed&&v.lot.curb&&(v.lot.id==first||v.lot.id==second)&&CurbWindow.Overlaps(v.Approach,v.Clear,from,to))moved.Add(v);
            if(moved.Count==0)return default;
            moved.Sort((a,b)=>a.Approach!=b.Approach?a.Approach.CompareTo(b.Approach):a.id.CompareTo(b.id));
            var fronts=OpenFronts();
            var temporary=new Dictionary<int,ParkingLot>();
            var planned=new Dictionary<ParkingBay,ParkingBay>();
            float prior=0,next=0;int lost=0;
            foreach(var v in moved){
                var target=v.destination;
                if(!sim.TravelerAt(v.home,v.member,out var c)||c.Id!=v.id){lost++;continue;}
                var alternate=Search(Explore(target,fronts,temporary),target,c,planned,first,second);
                if(alternate==null){lost++;continue;}
                prior+=v.walkIn+v.walkOut;next+=alternate.walkIn+alternate.walkOut;
            }
            return (moved.Count,lost,prior,next);
        }

        void FindAlternatives(){
            if(requests.Count==0)return;
            var fronts=OpenFronts();
            var areas=new Dictionary<int,Area>();
            requests.Sort((a,b)=>{
                int ta=a.person.Home==a.lot.id?a.person.RoadDeparture+a.person.ReturnTime:a.person.RoadArrival;
                int tb=b.person.Home==b.lot.id?b.person.RoadDeparture+b.person.ReturnTime:b.person.RoadArrival;
                return ta!=tb?ta.CompareTo(tb):a.person.Id.CompareTo(b.person.Id);
            });
            foreach(var r in requests){
                if(!areas.TryGetValue(r.lot.id,out var area))areas.Add(r.lot.id,area=Explore(r.lot,fronts));
                Search(area,r.lot,r.person);
            }
        }
    }
}
