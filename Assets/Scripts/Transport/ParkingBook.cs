using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal enum ParkingPhase : byte { None, Searching, Entering, ToDoor, ToCar, Leaving }

    // Arrival is the instant the wheels stop. Departure is when the resident
    // has walked back and starts reversing. Night staff park at home between shifts.
    internal sealed class ParkingVisit
    {
        internal int id,home,member,style,model;
        internal ParkingLot lot;
        internal ParkingBay bay;
        internal ParkingLot destination;
        internal ParkingPath search,remoteWalk;
        internal float cruising;
        internal ParkingPath Walk=>remoteWalk??bay.walk;
        internal bool Missed=>bay==null;
        internal bool Away=>search!=null;
        internal float Approach=>arrival-driveIn;
        internal ParkingPhase Phase(float minute,bool arriving)=>arriving?
            (Missed || minute<Approach?ParkingPhase.Searching:minute<arrival?ParkingPhase.Entering:ParkingPhase.ToDoor):
            (minute<departure?ParkingPhase.ToCar:ParkingPhase.Leaving);
        internal bool HomeStay=>destination.id==home;
        internal float arrival,departure,driveIn,driveOut,walkIn,walkOut;
        // Minutes the driver lost in traffic on the way to this space. The
        // car parks late and the walk to the door makes up the difference.
        internal float late;
        internal bool Expected(float minute)=>late>0&&minute>=arrival&&minute<arrival+late;
        internal float Delayed(float minute)=>late<=0||minute<Approach||minute>=Inside?minute:
            minute<arrival+late?Max(Approach,minute-late):Lerp(arrival,Inside,InverseLerp(arrival+late,Inside,minute));
        // The whole way from the curb to the start of the space, including
        // the turn into the opposite lane at the entrance.
        internal void SearchRoute(Vector3 curb,List<Vector3> path){
            if(TurnAtEntrance(curb,out var side,out var forward))
                for(int i=1;i<8;i++){
                    float theta=PI*i/8;
                    path.Add(curb+side*(Cos(theta)-1)+forward*Sin(theta));
                }
            foreach(var p in search.points)if((p-path[path.Count-1]).sqrMagnitude>.0001f)path.Add(p);
        }
        internal bool Here(float minute)=>!Missed && (arrival>departure?minute>=arrival||minute<departure:
            minute>=arrival&&minute<departure);
        internal float Enter=>Approach-cruising;
        internal float Leave=>departure-walkOut;
        internal float Clear=>departure+driveOut;
        internal float Inside=>arrival+walkIn;
        static float DoorDuration(float minutes)=>Min(minutes*.19f,.03f);
        static float Open(float phase)=>SmoothStep(0,1,Min(phase*4,(1-phase)*2.7f));
        // A car can still be visible when the traveller is outside the
        // crowd budget. Drive both animations from the bay reservation.
        internal float DoorAt(float minute){
            float enter=minute-arrival,leave=departure-minute;
            if(enter<0)enter+=1440;
            if(leave<0)leave+=1440;
            if(enter>=.03f&&leave>=.03f)return 0;
            float span=DoorDuration(enter<=leave?walkIn:walkOut);
            if(span<=0||Min(enter,leave)>=span)return 0;
            var right=new Vector3(bay.forward.z,0,-bay.forward.x);
            return Sign(Vector3.Dot(Walk.First-bay.position,right))*Open(Min(enter,leave)/span);
        }
        internal StreetActor Parked=>new StreetActor{Kind=StreetKind.Parked,Id=id,Home=home,Slot=member,
            Key=id,Tile=lot.id,ParkingLot=lot.id,VisitLot=destination.id,Bay=bay.number,Style=style,Model=model,
            Position=bay.position,Forward=bay.forward,Network=-1};

        // At the original entrance, the chosen street may be behind the
        // driver. Match the opposing lane with a turn instead of sliding
        // sideways across the centre line.
        internal bool TurnAtEntrance(Vector3 curb,out Vector3 side,out Vector3 forward){
            side=(curb-search.First)*.5f;
            forward=Vector3.Cross(side,Vector3.up);
            return Abs(side.sqrMagnitude-1.74f*1.74f)<.04f &&
                Vector3.Dot(forward,search.Direction(0,1))< -1.65f;
        }

        static int Cell(Vector3 position)=>Grid.Index(Clamp(RoundToInt(position.x/Grid.Size),0,Grid.N-1),
            Clamp(RoundToInt(position.z/Grid.Size),0,Grid.N-1));

        internal void Sample(float minute,bool arriving,Vector3 curb,ref StreetActor actor,out float gait){
            actor.DoorFraction=0;actor.Parking=Phase(minute,arriving);
            actor.VisitLot=destination.id;actor.ParkingLot=lot.id;actor.Bay=bay?.number??0;
            if(actor.Parking==ParkingPhase.Searching){
                gait=0;
                bool turn=TurnAtEntrance(curb,out var side,out var forward);
                float lead=turn?PI*side.magnitude:Vector3.Distance(curb,search.First);
                float along=(lead+search.Length)*InverseLerp(Enter,Approach,minute)-lead;
                actor.Speed=(lead+search.Length)/(60*cruising);
                actor.RouteMeter=along;
                actor.Position=along<0?Vector3.Lerp(curb,search.First,1+along/lead):search.Point(along);
                actor.Forward=along<0?(search.First-curb).normalized:search.Direction(along,1.4f);
                if(turn && along<0){
                    float theta=PI*(1+along/lead);
                    actor.Position=curb+side*(Cos(theta)-1)+forward*Sin(theta);
                    actor.Forward=(forward*Cos(theta)-side*Sin(theta)).normalized;
                }
                actor.Tile=Cell(actor.Position);
                return;
            }
            bool walking=actor.Parking==ParkingPhase.ToDoor||actor.Parking==ParkingPhase.ToCar;
            actor.Kind=walking?StreetKind.Walker:StreetKind.Driver;
            if(arriving && Away)curb=search.Last;
            var path=walking?Walk:bay.drive;
            if(!arriving && !walking && lot.curb)curb=path.First;
            float link=walking?0:Vector3.Distance(curb,path.First);
            float length=path.Length+link;
            float minutes=walking?(arriving?walkIn:walkOut):(arriving?driveIn:driveOut);
            float u=walking?(arriving?(minute-arrival)/minutes:(departure-minute)/minutes):
                (arriving?(minute-Approach)/minutes:(Clear-minute)/minutes);
            u=Clamp01(u);
            actor.Speed=length/(minutes*60);
            float pause=0;
            if(walking&&minutes>0){
                // Spend up to 1.8 s stepping across the sill. Keep arrival,
                // work and departure times unchanged, including short stays.
                pause=DoorDuration(minutes)/minutes;
                float phase=Clamp01(u/pause);
                if(phase<1){
                    actor.DoorFraction=Open(phase);
                    actor.Sill=1-SmoothStep(0,1,InverseLerp(.19f,.64f,phase));
                    actor.Speed=0;
                }else actor.Speed/=1-pause;
                u=Clamp01((u-pause)/(1-pause));
            }
            if(!walking){
                // Brake into the space and ease back out of it.
                // Cubic displacement has zero velocity at the parked end.
                // Keep the same scheduled approach and departure instants.
                actor.Speed*=1.5f*(1-u*u);
                u*=1.5f-.5f*u*u;
            }
            float d=length*u-link;
            if(!walking)actor.RouteMeter=d-path.Length;
            // The return path runs in reverse, but footfall time still
            // increases. Keep the same stride while crossing the lot boundary.
            gait=walking?(arriving?d:length-d)*6.4f:0;
            if(d<0){
                actor.Position=Vector3.Lerp(curb,path.First,(d+link)/link);
                actor.Forward=(path.First-curb).normalized;
            }else{
                actor.Position=path.Point(d);
                actor.Forward=path.Direction(d,walking?.3f:.95f);
            }
            if(!arriving){
                if(!walking && lot.curb){
                    var exit=bay.pullOut;
                    float progress=(1-u)*exit.Length;
                    actor.RouteMeter=progress;
                    actor.Position=exit.Point(progress);
                    actor.Forward=exit.Direction(progress,.8f);
                }else if(walking)actor.Forward=-actor.Forward;
                else{
                    // Reverse straight for the length of the stall, then
                    // turn the front of the vehicle toward the exit.
                    float reverse=path.Length-d;
                    float direction=Vector3.SignedAngle(bay.forward,-actor.Forward,Vector3.up);
                    actor.Forward=Quaternion.AngleAxis(direction*SmoothStep(0,1,InverseLerp(2.4f,5.6f,reverse)),Vector3.up)*bay.forward;
                }
            }
            if(!walking){
                // Sample the same aisle path that moves the chassis. Pull-outs use
                // the forward exit spline, stalls reverse until the nose clears.
                bool pull=!arriving&&lot.curb;
                var track=pull?bay.pullOut:path;
                float at=pull?actor.RouteMeter:d;
                float sign=arriving||pull?1:-1;
                Vector3 heading=track.Direction(at,.9f)*sign;
                Vector3 next=track.Direction(at+sign*2.65f,.9f)*sign;
                float turn=heading.z*next.x-heading.x*next.z;
                actor.Steering=Clamp(Atan(turn)*(sign<0&&path.Length-d<4?-1:1),-.48f,.48f);
                actor.Braking=arriving&&path.Length-d<3.2f;
                float lane=0;
                if(arriving&&path.Length-d<6.5f){
                    var lead=path.Direction(Max(0,path.Length-6),1);
                    lane=lead.z*bay.forward.x-lead.x*bay.forward.z;
                }else if(!arriving&&at<4.2f&&pull)lane=turn;
                else if(Abs(turn)>.24f)lane=turn;
                actor.Indicator=(sbyte)(Abs(lane)>.08f?Sign(lane):0);
            }
            if(walking&&(actor.DoorFraction>0||actor.Sill>0)){
                var side=actor.Position-bay.position;side.y=0;
                if(side.sqrMagnitude>.01f){
                    side.Normalize();
                    // Pass behind the moving trailing edge, then straighten
                    // onto the same walk path. Reverse this when boarding.
                    var seat=bay.position+side*.44f;
                    actor.Position=Vector3.Lerp(actor.Position,seat,actor.Sill)-
                        bay.forward*(.34f*Sin(actor.Sill*PI)+.23f*actor.DoorFraction);
                    actor.Forward=Vector3.Slerp(actor.Forward,
                        Vector3.Slerp(-side,bay.forward,actor.Sill),Max(actor.DoorFraction,actor.Sill));
                }
            }
            if(lot.decks>1 && bay.floor>0 && d>=0){
                float look=walking?.32f:1.25f;
                var tangent=(path.Point(d+look)-path.Point(d-look)).normalized;
                actor.Grade=arriving?tangent.y:-tangent.y;
            }
            // Separate physical position from reservation and destination.
            // A remote walker may cross several blocks in either direction.
            actor.Tile=Cell(actor.Position);
        }
    }

    internal sealed partial class ParkingLot
    {
        internal readonly List<ParkingVisit> stays=new List<ParkingVisit>();
        // Visitor holds share the bay calendar with residents. They have no
        // resident identity and are excluded from trips and city receipts.
        internal readonly List<ParkingVisit> eventCars=new();
        internal void ReserveEvents(ParisMobility plan){
            eventCars.Clear();
            if(plan==null||!Public||!open)return;
            foreach(var w in plan.today){
                if(w.row.area||w.Loss||w.row.kind is "march" or "riot" or "rally")continue;
                float strength=w.Strength(center,w.start);
                if(strength<=0)continue;
                int count=RoundToInt(usable*Min(.9f,.3f*strength)*Clamp01(1-fee/40f));
                foreach(var bay in bays){
                    if(count<=0)break;
                    if(!bay.Accessible)continue;
                    int seed=id*257+bay.number;
                    float stagger=(Geo.Hash((uint)seed)%100)*.01f;
                    float start=Max(0,w.start-w.Lead*(.15f+.65f*stagger));
                    float end=Min(1440,w.end+w.Tail*(.85f-.65f*stagger));
                    if(start>=end||!ParkingBook.Available(bay,start,end))continue;
                    var hold=new ParkingVisit{bay=bay,lot=this,destination=this,arrival=start,departure=end,
                        model=StreetVehicles.PrivateModel(seed),member=-1,home=-1};
                    bay.calendar.Add(hold);eventCars.Add(hold);count--;
                }
            }
        }
        internal int Visitors(float minute,int floor=-1){
            int n=0;
            foreach(var v in eventCars)if((floor<0||v.bay.floor==floor)&&v.Here(minute))n++;
            return n;
        }
        internal int overflow;
        internal bool open;
        internal int Taken(float minute){
            int n=Visitors(minute);
            foreach(var v in stays)if(v.Here(minute))n++;
            return n;
        }
        internal ParkingVisit Next(float now,bool arrival,int level=-1){
            ParkingVisit next=null;
            float best=float.MaxValue;
            foreach(var stay in stays){
                if(level>=0 && stay.bay.floor!=level)continue;
                float start=arrival?stay.Enter:stay.Leave;
                float end=arrival?stay.arrival:stay.departure;
                float delay=now>=end?start+1440-now:Max(0,start-now);
                if(delay>=best)continue;
                best=delay;next=stay;
            }
            return next;
        }
        internal readonly List<Citizen> demand=new List<Citizen>();
        internal void Assign(ParkingBook book,CitySim sim){
            // Reserve the two ends of the day for residents first. Employees
            // at a mixed-use address can reuse a vacant bay between them.
            demand.Sort((a,b)=>{
                int order=(b.Home==id).CompareTo(a.Home==id);
                if(order==0)order=a.StartMinute.CompareTo(b.StartMinute);
                return order!=0?order:a.Id.CompareTo(b.Id);
            });
            foreach(var c in demand){
                bool home=c.Home==id;
                float inTime=home?c.ReturnTime:c.Outbound,outTime=home?c.Outbound:c.ReturnTime;
                float start=home?c.RoadDeparture+inTime:c.RoadArrival,end=home?c.RoadArrival-outTime:c.RoadDeparture;
                int choice=-1;
                float best=float.MaxValue;
                float walkIn=0,walkOut=0,driveIn=0,driveOut=0;
                // Keep staggered arrivals inside each real commute. Reserve
                // the aisle approach as well, so consecutive stays can't meet
                // nose to nose in the same bay.
                float variation=(Geo.Hash((uint)c.Id+31)%100)*.004f;
                for(int i=0;i<bays.Count;i++){
                    var bay=bays[i];if(!bay.Accessible)continue;
                    float walk=.12f+bay.walk.Length/69+variation,drive=.18f+bay.drive.Length/126;
                    float enter=Min(inTime*.4f,walk+drive),exit=Min(outTime*.4f,walk+drive);
                    if(!ParkingBook.Available(bay,start-enter,end+exit))continue;
                    float score=bay.walk.Length+.25f*bay.drive.Length+(Geo.Hash((uint)(c.Id*43+i))%32)*.12f;
                    if(score>=best)continue;
                    best=score;choice=i;
                    walkIn=enter*walk/(walk+drive);walkOut=exit*walk/(walk+drive);
                    driveIn=enter-walkIn;driveOut=exit-walkOut;
                }
                if(choice<0){overflow++;book.Queue(this,c);continue;}
                var visit=new ParkingVisit{lot=this,destination=this,bay=bays[choice],id=c.Id,home=c.Home,
                    member=book.Member(c),style=StreetActor.Look(c),model=StreetVehicles.PrivateModel(c.Id,c.IncomeTier),
                    arrival=start-walkIn,departure=end+walkOut,walkIn=walkIn,walkOut=walkOut,driveIn=driveIn,driveOut=driveOut};
                stays.Add(visit);book.Add(visit);
            }
        }
    }

    public sealed partial class CitySim
    {
        internal int MemberSlot(Citizen c){
            if(c.Id>=GuestBase)return c.Id;
            int first=sites[c.Home].Start;
            for(int i=0;i<map[c.Home].people;i++)if(residents[first+i].Id==c.Id)return i;
            return -1;
        }
    }

    internal sealed partial class ParkingBook
    {
        readonly CitySim sim;
        readonly Func<int,Tile,int> facing;
        readonly Func<Citizen,bool> reachable;
        readonly RailNetwork railway;
        internal readonly Dictionary<int,ParkingLot> lots=new Dictionary<int,ParkingLot>();
        internal readonly HashSet<int> missedDrivers=new();
        internal readonly Dictionary<int,int> missedByAddress=new Dictionary<int,int>();
        readonly Dictionary<int,ParkingVisit> visits=new Dictionary<int,ParkingVisit>();
        readonly List<int> removed=new List<int>();
        readonly Dictionary<int,int> members=new Dictionary<int,int>();
        readonly Dictionary<long,bool> connections=new Dictionary<long,bool>();
        internal int Member(Citizen c)=>members.TryGetValue(c.Id,out int slot)?slot:sim.MemberSlot(c);
        internal ParkingBook(CitySim sim,Func<int,Tile,int> facing,Func<Citizen,bool> reachable,Func<ParkingLot,ParkingLot,ParkingPath> walk,RailNetwork railway=null){
            this.railway=railway;link=walk;
            this.sim=sim;this.facing=facing;this.reachable=reachable;
        }
        internal ParkingLot Lot(int tile)=>lots.TryGetValue(tile,out var lot)?lot:null;
        internal ParkingVisit Stay(int id,bool home)=>visits.TryGetValue(home?-id:id,out var v)?v:null;
        internal void Add(ParkingVisit stay){
            visits.Add(stay.HomeStay?-stay.id:stay.id,stay);
            if(!stay.Missed)stay.bay.calendar.Add(stay);
        }
        readonly Dictionary<int,ParkingLot> destinations=new Dictionary<int,ParkingLot>();
        readonly HashSet<int> served=new HashSet<int>();
        internal readonly List<ParkingLot> facilities=new List<ParkingLot>();
        void Catchment(int first){
            var seen=new HashSet<int>{first};
            var roads=new Queue<(int cell,int distance)>();
            roads.Enqueue((first,0));
            while(roads.Count>0){
                var p=roads.Dequeue();served.Add(p.cell);
                if(p.distance==Radius)continue;
                for(int k=0;k<4;k++){
                    int next=p.cell+Step[k];
                    if(Curves.Connected(sim.Tiles,p.cell,k)&&seen.Add(next))roads.Enqueue((next,p.distance+1));
                }
            }
        }
        ParkingLot Destination(int id){
            var onSite=Lot(id);
            if(onSite!=null || served.Count==0 || id<0)return onSite;
            int front=sim.Frontage(id);
            if(!served.Contains(front))return null;
            if(!destinations.TryGetValue(id,out var target)){
                var tile=sim.Tiles[id];
                target=new ParkingLot(id,tile,front,facing(id,tile),false);
                destinations.Add(id,target);
            }
            return target;
        }
        // Step advances both counters. A parcel edit or network refresh
        // advances Revision alone, so even an edit followed by several
        // skipped days invalidates the cached list and garage catchments.
        int lastRevision=-1,lastDay;
        readonly List<int> addresses=new List<int>();
        internal void Begin(){
            int elapsed=sim.State.Day-lastDay;
            bool calendar=lastRevision>=0 && elapsed>0 && sim.Revision-lastRevision==elapsed;
            lastRevision=sim.Revision;lastDay=sim.State.Day;
            destinations.Clear();facilities.Clear();missedByAddress.Clear();missedDrivers.Clear();
            visits.Clear();removed.Clear();requests.Clear();members.Clear();
            // The reachability delegate tests the road connection in both
            // directions. Bound its history as residents change workplaces.
            if(!calendar||connections.Count>32768)connections.Clear();
            if(!calendar){
                served.Clear();addresses.Clear();
                int count=sim.OccupiedCount;
                for(int k=0;k<count;k++){
                    int i=sim.OccupiedId(k);
                    ref Tile t=ref sim.Tiles[i];
                    if(t.kind==Kind.Parking&&!Catalog.Depot(t)||t.wings.site.HasParking)addresses.Add(i);
                }
            }
            foreach(var pair in lots)if(pair.Value.curb||!sim.Tiles[pair.Key].wings.site.HasParking && (sim.Tiles[pair.Key].kind!=Kind.Parking||Catalog.Depot(sim.Tiles[pair.Key])))removed.Add(pair.Key);
            foreach(int key in removed)lots.Remove(key);
            // Re-evaluate openings, demand, reservations, and fees every day.
            // Construction or abandonment may change a private site's status.
            foreach(int i in addresses){
                ref Tile t=ref sim.Tiles[i];
                if(t.kind==Kind.Parking){
                    int yaw=facing(i,t);
                    int gate=Deck.Front(sim.Tiles,Footprint.At(i,t),yaw);
                    if(!lots.TryGetValue(i,out var site)||site.decks!=t.decks||!site.Matches(gate,yaw,t))
                        lots[i]=site=new ParkingLot(i,t,gate,yaw,true);
                    site.fee=t.parkingFee;site.stays.Clear();
                    foreach(var bay in site.bays)bay.calendar.Clear();
                    site.ReserveEvents(sim.mobility);
                    if(site.open){if(!calendar)Catchment(gate);facilities.Add(site);}
                    continue;
                }
                if(!t.wings.site.HasParking)continue;
                int front=sim.Frontage(i),angle=facing(i,t);
                var parcel=t.parcel.Active?ParcelBook.For(sim.Tiles).sites[i]:null;
                if(!lots.TryGetValue(i,out var lot) || lot.Public || !lot.Matches(front,angle,t,parcel))
                    lots[i]=lot=new ParkingLot(i,t,front,angle,parcel);
                lot.stays.Clear();lot.demand.Clear();lot.searches.Clear();lot.overflow=0;
                foreach(var bay in lot.bays)bay.calendar.Clear();
                lot.open=front>=0 && t.build==0 && (!Grid.Zoned(t.kind)||t.level>0);
            }
        }
        internal void Request(Citizen c,int slot=-1,bool match=false){
            if(lots.Count==0 || c.Travel!=TravelMode.Car || c.Visit.Emergency || c.EndMinute>1440 || c.StartMinute<0)return;
            var day=Destination(c.Daytime);var home=match?null:Destination(c.Home);
            if(day?.open!=true && home?.open!=true)return;
            // The routing delegate checks both directions between addresses.
            // Avoid retracing every lane for neighbours with identical trips.
            int from=Min(c.Home,c.Daytime),to=Max(c.Home,c.Daytime);
            long key=((long)from<<32)|(uint)to;
            if(!connections.TryGetValue(key,out bool connected))connections[key]=connected=reachable(c);
            if(!connected)return;
            if(slot>=0)members[c.Id]=slot;
            if(day?.addressOnly==true)Queue(day,c);else if(day?.open==true)day.demand.Add(c);
            if(home?.addressOnly==true)Queue(home,c);else if(home?.open==true)home.demand.Add(c);
        }
        // Each schedule represents one simulated day, including overflow searches
        // at destinations that started without any private bays.
        internal (int visits,int missed) AtDoor(int id){
            int n=Lot(id)?.demand.Count??0;
            if(n==0)foreach(var request in requests)if(request.lot.id==id)n++;
            missedByAddress.TryGetValue(id,out int gaps);
            return (n,gaps);
        }
        internal void Finish(){
            foreach(var lot in lots.Values)if(lot.demand.Count>0)lot.Assign(this,sim);
            FindAlternatives();
        }
    }
}
