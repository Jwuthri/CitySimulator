using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        int followPerson=-1,followVersion;
        long followKey;
        int followIdentity;
        bool driving,atDoor;
        bool ResolveFollow(){
            var g=sim.Region;
            if(followVersion==g.version)return true;
            // A demolition, move or birthday can change the dense roster.
            int n=g.PersonById(followIdentity);
            if(n>=0){
                followKey=g.people[n].key;followPerson=n;followVersion=g.version;ridePassenger=g.people[n].trip;
                if(ridePassenger<0)rideService=-1;
                return true;
            }
            if(sim.TryCitizen(followIdentity,out _)){OpenConnection(followIdentity,true);return false;}
            LeaveParisRide();Notify("This resident has moved away");return false;
        }
        string TripTime(int sec)=>ClockText(((sec%86400+86400)%86400)/60);
        Vector3 FollowPerson(float time){
            var g=sim.Region;var r=g.people[followPerson];
            float now=ParisRegion.Today(r,time);
            var home=g.places[r.home];
            rideVehicle=-1;walkModel=followPerson;walkingDir=Vector3.forward;
            bool outside=r.work>=0&&now>=r.leave&&now<r.finish;
            bool working=outside&&now>=r.arrive&&now<r.back;
            if(!outside||working){
                var a=working?g.places[r.work]:home;
                atDoor=true;rideHub=a.hub;
                ridePhase=working?"At "+r.Destination+(r.back>=86400?"   ·   Overnight":"   ·   Leaves "+TripTime(r.back)):
                    r.work<0||r.leave>=86400?"At home":"At home   ·   Leaves "+TripTime(r.leave);
                return walkingAt=a.point;
            }
            if(r.trip<0){
                bool back=now>=r.back;
                float u=back?InverseLerp(r.finish,r.back,now):InverseLerp(r.leave,r.arrive,now);
                driving=r.car;rideHub=home.hub;
                walkingAt=g.StreetPoint(r.home,r.work,u,out walkingDir,r.car,back);
                if(back)walkingDir=-walkingDir;
                ridePhase=(driving?"Driving":"Walking")+(back?" home":" to "+r.Destination);
                return walkingAt;
            }
            var legs=g.bookings[r.trip].legs;
            int k=0;while(k<legs.Length&&now>=g.End(legs[k]))k++;
            bool finished=k==legs.Length;
            var leg=legs[Min(k,legs.Length-1)];
            rideService=leg.train;
            if(!finished&&now>=g.Start(leg)){
                rideVehicle=leg.train;walkModel=-1;return default;
            }
            bool change=!finished&&k>0&&k!=legs.Length/2;
            bool leaving=k==0||k==legs.Length/2&&now>=r.back;
            if(!change&&!leaving)leg=legs[k-1];
            rideService=leg.train;
            rideHub=leaving||change?g.Origin(leg):g.Destination(leg);
            var station=outskirts.Station(g.trains[leg.train].line,rideHub);
            var along=outskirts.Direction(leg.train,ParisRegion.ServiceTime(leaving||change?g.Start(leg):g.End(leg)));
            var side=Vector3.Cross(Vector3.up,along).normalized;
            var platform=station+side*3+Vector3.up*.34f;
            if(change){
                var prev=legs[k-1];
                var prior=outskirts.Station(g.trains[prev.train].line,g.Destination(prev))+side*3+Vector3.up*.34f;
                float u=InverseLerp(g.End(prev),g.Start(leg),now);
                walkingDir=(platform-prior).sqrMagnitude>1?(platform-prior).normalized:along;
                ridePhase="Changing trains";
                return walkingAt=Vector3.Lerp(prior,platform,u)+side*(6*Sin(PI*u));
            }
            bool work=k==legs.Length/2;
            int place=work?r.work:r.home;
            float door=work?(leaving?r.back:r.arrive):(leaving?r.leave:r.finish);
            float train=leaving?g.Start(leg):g.End(leg);
            float gap=Abs(train-now),stairs=leaving?65:38;
            if(gap<stairs){
                walkingDir=leaving?side:-side;
                ridePhase=leaving?(gap<25?"Waiting until "+TripTime((int)train):"Walking to platform"):"Leaving platform";
                var entrance=new Vector3(station.x,.12f,station.z);
                return walkingAt=Vector3.Lerp(platform,entrance,InverseLerp(leaving?25:0,stairs,gap));
            }
            float progress=InverseLerp(Abs(door-train),stairs,gap);
            walkingAt=g.AccessPoint(place,progress,out walkingDir,!leaving);
            if(!leaving)walkingDir=-walkingDir;
            driving=g.Drives(place);
            ridePhase=(driving?"Driving":"Walking")+(leaving?" to station":work?" to work":" home");
            return walkingAt;
        }
        void FollowBar(){
            var g=sim.Region;
            bool individual=followPerson>=0;
            if(individual&&!ResolveFollow())return;
            var rider=individual?g.people[followPerson]:default;
            int line=rideService>=0?g.trains[rideService].line:-1;
            float x=W*.5f-336;
            Card(R(x,80,672,individual?110:80));
            Fill(R(x+15,94,6,individual?78:52),line>=0?RouteInk(line):Mint,3);
            string subject=individual?rider.Name+"   ·   ":followRun>=0?
                g.runs[followRun].Label+" "+g.runs[followRun].unit+"   ·   ":"";
            if(line>=0&&rideVehicle>=0)subject+=RegionCode(line)+"   /   ";
            Txt(R(x+34,87,430,32),ParisShort(subject+g.hubs[rideHub].name,47),17,White,true);
            Txt(R(x+34,119,430,27),ridePhase+"   ·   "+ClockText((int)(localTime*60)),14,Mint,true);
            if(individual){
                string schedule=rider.work<0?"No journey scheduled":
                    "Home "+TripTime(rider.leave)+"    ›    "+(rider.Destination+" ")+TripTime(rider.arrive)+
                    " – "+TripTime(rider.back)+"    ›    Home "+TripTime(rider.finish);
                if(g.cases.TryGetValue(followPerson,out var v))
                    schedule=v.Priority+"   ·   "+v.Status((int)(cityHours*60))+(v.Bed>0?"   ·   Bed "+v.Bed:"")+
                        (v.Unit>0?"   ·   Ambulance "+v.Unit:"");
                int duty=g.ActiveDuty(followPerson,ParisTime);
                if(duty>=0){
                    var run=g.runs[duty];
                    schedule="Dispatch "+TripTime(run.dispatch)+"   ›   On scene "+TripTime(run.arrival)+"   ›   Return "+TripTime(run.finish);
                }
                Txt(R(x+34,149,462,26),schedule,14,Pearl);
                int depart=localTime*3600<rider.leave?rider.leave:rider.back;
                if(atDoor&&depart<86400&&depart>localTime*3600+5&&!midnightPending&&
                    Button(R(x+509,148,149,30),"Skip to "+TripTime(depart))){
                    localTime=depart/3600f;JourneyCamera();if(rate==0)SetSpeed(1);
                    return;
                }
            }
            if(followRun>=0){
                var run=g.runs[followRun];
                if(run.dispatch>cityHours*3600&&run.dispatch<86400&&!midnightPending){
                    if(Button(R(x+457,103,102,34),TripTime(run.dispatch)))localTime=run.dispatch/3600f;
                }else if(run.person>=0&&Button(R(x+457,103,102,34),"Patient")){StartParisRide(-1,-1,run.person);return;}
                else if(run.crew>=0&&Button(R(x+457,103,102,34),"Crew")){
                    StartParisRide(-1,g.people[run.crew].trip,run.crew);return;
                }
            }
            if(individual&&Button(R(x+465,148,40,30),"…",residentTab>=0)){
                residentTab=residentTab<0?0:-1;return;
            }
            if(individual&&atDoor&&RoomAvailable(g.Inside(followPerson,ParisTime))&&Button(R(x+465,103,93,34),"Inside")){
                EnterParisRoom();return;
            }
            if(line>=0&&!atDoor&&Button(R(x+468,103,90,34),"Route")){
                int id=rideService,person=followPerson;
                var t=g.trains[id];
                Open(Panel.Metro);ShowRegion(t.line,t.calls[0].hub);InspectTrain(id);
                if(person>=0)manifestPage=Max(0,t.manifest.IndexOf(person));
                regionTrack=true;return;
            }
            if(Button(R(x+568,103,90,34),"Release"))LeaveParisRide();
        }
    }
}
