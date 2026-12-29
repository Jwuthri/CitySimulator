using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    internal enum StreetActivity : byte {
        None, Shopping, Cafe, Park, School, Break, Balcony, Garden, Receiving, Sanitation,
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
        readonly HashSet<int> onScreen=new();
        internal System.Func<int,int> Access;
        internal int ExtraPeople {get;private set;}
        int extraLimit;
        bool SpaceForPerson=>ExtraPeople<extraLimit&&occupancy<DrawCapacity-4&&Street.Count<DrawCapacity-4;
        void Reserve(int lot,int person,int start,int end,StreetActivity activity){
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
                if(lot<0||lot==c.Home||c.Absent||c.ClinicAddress>0)continue;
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
            for(int i=0;i<sim.BuildingCount&&next<contractors.Count;i++){
                int id=sim.BuildingId(i);
                if(sim.Tiles[id].build>0)jobSite[id]=contractors[next++];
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
                if(!OnDuty(truck.FreightFrom,out var c,out int slot))continue;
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
                        if(PlacePerson(guest)){seats++;shown++;continue;}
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
                    var pos=entry+along*offset+outward*(.27f+.24f*(station%3));
                    var facing=station%2==0?along*side:-along*side;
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
