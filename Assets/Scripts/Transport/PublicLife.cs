using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    internal enum StreetActivity : byte {
        None, Serving, ClinicQueue, Shopping, Cafe, Park, School, Break, Balcony, Garden, Receiving, Sanitation,
        Construction, Sweeping, Visiting, Running, Conversation, WalkingDog
    }

    public sealed partial class Transit
    {
        // One compact linked list per destination, rebuilt on roster changes.
        // Keep indices, not copies of the population or an extra set of trips.
        struct Appointment {
            internal int person,previous;
            internal ushort start,end;
            internal StreetActivity activity;
        }
        readonly List<Appointment> visits=new();
        readonly Dictionary<int,int> firstVisit=new();
        readonly Dictionary<int,int> jobSite=new();
        readonly List<int> contractors=new(),gardenCandidates=new();
        readonly Dictionary<int,int> crewSite=new();
        sealed class SiteTrip {
            internal readonly List<Vector3> points=new();
            internal readonly List<float> meters=new();
            internal float length;
        }
        readonly Dictionary<int,SiteTrip> routesToSites=new();
        readonly Stack<SiteTrip> spareTrips=new();
        int routeBudget;
        void DrawSiteTrips(Vector3 target){
            if(OutingRoute==null||hour<7||hour>=18||Rain>.74f)return;
            routeBudget=frameCost>.026f?1:3;
            float minute=hour*60;
            foreach(var pair in jobSite){
                if(!SpaceForPerson)break;
                int site=pair.Key;
                if(site==Draft||(Pos(site%N,site/N)-target).sqrMagnitude>700*700||
                   !sim.TryScheduled(pair.Value,out var c,out int slot))continue;
                float start=Max(420,c.ShiftStart)+10+c.Id%17;
                float end=Min(1080,c.ShiftStart+480)-10;
                if(minute<start||minute>=end||!c.Working((int)minute)||!Available(ref c,c.Work))continue;
                if(!routesToSites.TryGetValue(site,out var trip)){
                    if(routeBudget==0)continue;
                    routeBudget--;
                    trip=spareTrips.Count>0?spareTrips.Pop():new SiteTrip();
                    trip.points.Clear();trip.meters.Clear();trip.length=0;
                    routesToSites.Add(site,trip);
                    if(!OutingRoute(c.Work,site,trip.points)||trip.points.Count<2)continue;
                    trip.meters.Add(0);
                    for(int i=1;i<trip.points.Count;i++){
                        trip.length+=Vector3.Distance(trip.points[i-1],trip.points[i]);
                        trip.meters.Add(trip.length);
                    }
                }
                if(trip.length<.1f||trip.length>720||trip.length*2>(end-start)*75)continue;
                bool back=minute-start>end-minute;
                float d=Min(minute-start,end-minute)*75;
                if(d>=trip.length){
                    WorkCrew(site,c,slot,trip.points[^1]);
                    continue;
                }
                RoadMotion.Sample(trip.points,trip.meters,d,out var p,out var f);
                var walker=PersonAt(c,slot,site,StreetActivity.Construction,p,back?-f:f);
                walker.GardenStop=false;walker.Speed=1.25f;walker.Returning=back;
                walker.RouteMeter=back?trip.length-d:d;
                PlacePerson(walker,walker.RouteMeter*6.4f);
            }
        }
        readonly HashSet<int> onScreen=new();
        internal System.Func<int,int> Access;
        internal int ExtraPeople {get;private set;}
        int extraLimit;
        bool SpaceForPerson=>ExtraPeople<extraLimit&&occupancy<DrawCapacity-4&&Street.Count<DrawCapacity-4;
        void Reserve(int lot,int person,int start,int end,StreetActivity activity){
            start=Max(0,start);end=Min(1440,end);
            if(lot<0||end<=start)return;
            firstVisit.TryGetValue(lot,out int last);
            visits.Add(new Appointment{person=person,start=(ushort)start,end=(ushort)end,activity=activity,previous=last});
            firstVisit[lot]=visits.Count;
        }
        void IndexVisits(){
            visits.Clear();firstVisit.Clear();jobSite.Clear();contractors.Clear();gardenCandidates.Clear();
            for(int i=0;i<sim.Stats.Population;i++){
                if(!sim.TryScheduled(i,out var c,out _))continue;
                var shop=c.Shopping;var park=c.LeisureTrip;
                if(shop.Valid)Reserve(shop.Lot,i,shop.Start,shop.End,StreetActivity.Shopping);
                if(park.Valid&&sim.Tiles[park.Lot].garden==0)Reserve(park.Lot,i,park.Start,park.End,StreetActivity.Park);
                int lot=c.Daytime;
                if((c.Park>=0&&lot==c.Park&&sim.Tiles[lot].garden!=0)||
                   (park.Valid&&sim.Tiles[park.Lot].garden!=0))gardenCandidates.Add(i);
                if(lot<0||lot==c.Home)continue;
                if(c.ClinicAddress>0){
                    var visit=c.Visit;
                    if(!visit.Inpatient&&visit.Arrival>=0&&visit.Arrival<1440)
                        Reserve(lot,i,visit.Arrival,Min(visit.Arrival+8,visit.Start),StreetActivity.ClinicQueue);
                    continue;
                }
                if(c.Absent)continue;
                if(lot==c.Work){
                    if(c.Employer==Kind.Industry&&c.Age>=18)contractors.Add(i);
                    if(c.Employer==Kind.Clinic||c.Employer==Kind.Police||c.Employer==Kind.Fire)continue;
                    Reserve(lot,i,c.ShiftStart,c.ShiftStart+480,StreetActivity.Break);
                }else if(lot==c.School)Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.School);
                else if(lot==c.Park&&sim.Tiles[lot].garden==0)Reserve(lot,i,c.StartMinute,c.EndMinute,StreetActivity.Park);
            }
            ScheduleGardens();
            foreach(var entry in sim.guests){
                var game=entry.Value.match;
                // Keep the rest of the spectator's stay inside the venue.
                Reserve(game.lot,entry.Key,game.arrive,Min((int)game.leave,game.arrive+6),StreetActivity.Visiting);
            }
            // A contractor has one site for the day. Keep the home employer,
            // shift, wages and attendance unchanged.
            int next=0;
            foreach(var trip in routesToSites.Values)spareTrips.Push(trip);
            routesToSites.Clear();crewSite.Clear();
            for(int i=0;i<sim.BuildingCount&&next<contractors.Count;i++){
                int id=sim.BuildingId(i);
                if(jobSite.Count>=128)break;
                if(sim.Tiles[id].build==0)continue;
                int best=-1,dist=33;
                int available=contractors.Count-next;
                int offset=(int)(Geo.Hash((uint)id)%(uint)available);
                for(int k=0;k<Min(48,available);k++){
                    int j=next+(offset+k)%available;
                    if(!sim.TryScheduled(contractors[j],out var worker,out _)||worker.ShiftStart>=1000)continue;
                    int blocks=Abs(id%N-worker.Work%N)+Abs(id/N-worker.Work/N);
                    if(blocks<dist){dist=blocks;best=j;}
                }
                if(best<0)continue;
                int assigned=contractors[best];
                contractors[best]=contractors[next++];
                jobSite[id]=assigned;crewSite[assigned]=id;
            }
        }
        bool Available(ref Citizen c,int lot){
            if(c.Id<=0||onScreen.Contains(c.Id)||c.match.Active(hour*60)||c.RecoveryDay||
                c.Destination(hour)!=lot||StreetTrip(ref c,hour,out _,out _,out _,out _))return false;
            return true;
        }
        StreetActor PersonAt(Citizen c,int slot,int lot,StreetActivity role,Vector3 p,Vector3 forward){
            return new StreetActor{Kind=StreetKind.Walker,Id=c.Id,Key=c.Id,Home=c.Home,Slot=slot,
                Style=StreetActor.Look(c),Tile=lot,VisitLot=lot,Position=p,Forward=forward,Network=-1,Line=-1,
                GardenStop=true,Activity=role};
        }
        bool PlacePerson(StreetActor a,float gait=0){
            if(!SpaceForPerson||a.Id<=0||onScreen.Contains(a.Id))return false;
            int before=Street.Count;
            Submit(a,gait,false,true);
            if(Street.Count==before)return false;
            onScreen.Add(a.Id);ExtraPeople++;return true;
        }
        bool OnDuty(int lot,out Citizen worker,out int slot){
            float minute=hour*60;
            firstVisit.TryGetValue(lot,out int cursor);
            for(int tries=0;cursor>0&&tries<64;tries++){
                var v=visits[cursor-1];cursor=v.previous;
                if(v.activity!=StreetActivity.Break||minute<v.start||minute>=v.end)continue;
                if(sim.TryScheduled(v.person,out worker,out slot)&&worker.Work==lot&&worker.Working((int)minute)
                    &&worker.Age>=18&&Available(ref worker,lot))return true;
            }
            worker=default;slot=-1;return false;
        }
        void ServiceCrews(){
            for(int i=0,n=Street.Count;i<n&&SpaceForPerson;i++){
                var truck=Street.Items[i];
                if(!truck.Collecting||truck.Returning||truck.Speed>.2f||(eye-truck.Position).sqrMagnitude>52*52)continue;
                if(!OnDuty(truck.CollectionDepot,out var c,out int slot))continue;
                var f=truck.Forward;
                var right=new Vector3(f.z,0,-f.x);
                var foot=truck.Position-f*3.36f+right*.94f;
                PlacePerson(PersonAt(c,slot,truck.FreightTo,StreetActivity.Sanitation,foot,(f-right).normalized));
            }
        }

        void DrawVisits(Vector3 target){
            if(hour<5||hour>23.75f||!SpaceForPerson||firstVisit.Count==0)return;
            float minute=hour*60;
            var geometry=sim.Geometry;
            var plots=ParcelBook.For(sim.Tiles);
            int cx=RoundToInt(target.x/Size),cz=RoundToInt(target.z/Size);
            int range=frameCost>.032f?6:10;
            // Expanding rings keep the nearest blocks first when the budget fills.
            for(int r=0;r<=range&&SpaceForPerson;r++)
            for(int k=0;k<(r==0?1:8*r);k++){
                int dx=k<2*r?k-r:k<4*r?r:k<6*r?5*r-k:-r;
                int dz=k<2*r?-r:k<4*r?k-3*r:k<6*r?r:7*r-k;
                int x=cx+dx,z=cz+dz;
                if((uint)x>=N||(uint)z>=N)continue;
                int lot=Index(x,z);
                if(lot==Draft||!firstVisit.TryGetValue(lot,out int cursor))continue;
                ref var t=ref sim.Tiles[lot];
                if(t.build>0||!GeometryUtility.TestPlanesAABB(planes,new Bounds(Pos(x,z),Vector3.one*72)))continue;
                int shown=0,inspected=0,seats=0,station=0;
                bool ready=false;
                Vector3 entry=default,along=default,outward=default;
                BlockEnvelope shell=null;
                while(cursor!=0&&shown<8&&SpaceForPerson&&inspected++<96){
                    var v=visits[cursor-1];cursor=v.previous;
                    if(minute<v.start||minute>=v.end)continue;
                    var role=v.activity;
                    if(role==StreetActivity.Break){
                        float elapsed=minute-v.start;
                        bool lunch=elapsed>=192&&elapsed<275;
                        if(Repeat(elapsed+v.person*7,120)>(lunch?38:9)||Rain>.48f)continue;
                    }
                    if(role==StreetActivity.School&&minute>v.start+10&&minute<v.end-10&&
                        (minute<720||minute>=770))continue;
                    if(!sim.TravelPlan(v.person,out var c,out int slot))continue;
                    if(role==StreetActivity.Break&&Rain<=.74f&&crewSite.TryGetValue(v.person,out int assignment)&&
                       routesToSites.TryGetValue(assignment,out var duty)&&duty.length>=.1f&&duty.length<=720&&
                       minute>=Max(420,c.ShiftStart)+10+c.Id%17&&minute<Min(1080,c.ShiftStart+480)-10)continue;
                    if(role==StreetActivity.Visiting){
                        if(!c.match.Active(minute)||c.match.lot!=lot||onScreen.Contains(c.Id))continue;
                    }else if(!Available(ref c,lot))continue;
                    var outing=c.CurrentOuting(hour);
                    if(role==StreetActivity.Shopping&&(!outing.Shopping||outing.Lot!=lot))continue;
                    if(role==StreetActivity.Break&&!c.Working((int)minute))continue;
                    if(!ready){
                        int street=Access!=null?Access(lot):sim.Frontage(lot);
                        if(street<0)break;
                        entry=geometry.Doorstep(lot,street);
                        if((eye-entry).sqrMagnitude>175*175||!GeometryUtility.TestPlanesAABB(planes,new Bounds(entry,Vector3.one*23)))break;
                        outward=Curves.Center(sim.Tiles,street)-entry;outward.y=0;
                        if(outward.sqrMagnitude<.16f)break;
                        outward.Normalize();
                        along=new Vector3(-outward.z,0,outward.x);
                        if(t.parcel.Active&&plots.sites.TryGetValue(lot,out var p))shell=p.Envelope(t);
                        ready=true;
                    }
                    if(role==StreetActivity.Shopping&&shell!=null&&shell.hasCafe&&seats<2&&Rain<.34f&&
                       Shutter(t,sim.Report(lot),hour)<.15f){
                        var rot=Quaternion.Euler(0,t.parcel.yaw,0);
                        float sign=seats==0?-1:1;
                        var center=t.parcel.Center+rot*new Vector3(shell.cafe.x+.89f*sign,.072f,shell.cafe.y);
                        var guest=PersonAt(c,slot,lot,StreetActivity.Cafe,center,rot*Vector3.left*sign);
                        guest.GardenSeat=true;
                        if(PlacePerson(guest)){
                            seats++;shown++;
                            // Only serve an occupied table. The same employee cannot
                            // also receive freight or appear on a break.
                            if(seats==1&&SpaceForPerson&&Repeat(minute+lot%9,9)<4&&
                               OnDuty(lot,out var staff,out int workerSlot)){
                                var table=t.parcel.Center+rot*new Vector3(shell.cafe.x,.072f,shell.cafe.y);
                                var aisle=table+rot*Vector3.forward*.94f;
                                if(geometry.Dry(aisle)&&geometry.Check(entry,aisle)&&
                                    PlacePerson(PersonAt(staff,workerSlot,lot,StreetActivity.Serving,aisle,rot*Vector3.back)))shown++;
                            }
                            continue;
                        }
                    }
                    if(role==StreetActivity.Break&&t.kind==Kind.Waste){
                        if(shown>0||Rain>.3f)continue;
                        role=StreetActivity.Sweeping;
                    }
                    if(station>=8)break;
                    bool moving=role==StreetActivity.Park&&c.Age>=14&&c.Age<65;
                    float phase=Repeat((minute-v.start)*60+slot,8);
                    float progress=PingPong(phase,4);
                    float side=(station%4<2?1:-1);
                    float offset=side*(1.18f+(station/4*2+station%2)*1.07f);
                    // Stagger pairs along the frontage without changing places every frame.
                    float stagger=(Geo.Hash((uint)c.Id)%97)/97f;
                    var pos=entry+along*(offset+.21f*(stagger-.5f))+outward*(.22f+.69f*stagger);
                    var facing=station%2==0?along*side:-along*side;
                    facing=(facing+outward*(.48f-stagger)).normalized;
                    if(role==StreetActivity.ClinicQueue){
                        if(Rain>.35f||station>=4)break;
                        pos=entry+along*(1.02f+station*.96f)+outward*.5f;
                        facing=-along;
                    }
                    float gait=0;
                    if(moving){
                        var end=pos+along*side*4.8f;
                        if(geometry.Check(pos,end)){
                            pos=Vector3.Lerp(pos,end,progress*.25f);
                            facing=along*(phase<4?side:-side);gait=progress*7.68f;
                            role=StreetActivity.Running;
                        }else moving=false;
                    }
                    station++;
                    if(!geometry.Dry(pos)||!geometry.Check(entry,pos))continue;
                    var visitor=PersonAt(c,slot,lot,role,pos,facing);
                    visitor.GardenStop=!moving;
                    visitor.Speed=moving?1.2f:0;
                    if(!moving&&station%2==0&&shown>0&&role==StreetActivity.Break)visitor.Activity=StreetActivity.Conversation;
                    if(PlacePerson(visitor,gait))shown++;
                }
            }
        }
    }
}
