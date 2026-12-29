using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator ParisWorldFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){
                if(!ok)Debug.LogError("Metropolis failed "+what);
            }
            Begin(true,null,false,5);SetSpeed(0);Close();cycle=false;clock=11.2f;
            localTime=7.92f;hideUI=false;
            var g=sim.Region;
            Debug.Log($"Metropolis census {g.population} population, {g.employed} workers, {g.positions} jobs, {g.drivers} drivers, {g.walkers} walkers, {g.pupils} pupils, {g.inbound} inbound, {g.outbound} outbound, {g.outer} outer, {g.receipts} tax, {g.maintenance} costs");
            void Pose(Vector3 p,float zoom){
                goal=focus=p;distance=goalDistance=zoom;angle=goalAngle=-28;tilt=goalTilt=40;
                ParisBounds();PlaceCamera();
            }
            Check(g.population>100000&&g.drivers>0&&g.walkers>0&&g.pupils>0,"suburban population and travel");
            Debug.Log($"Metropolis {g.signals.Arms.Count} signal arms, {g.cases.Count} patients, {g.admissions} admitted, {g.medicalCalls} emergency calls, {g.runs.Count} dispatches, {g.missedCalls} unserved");
            Check(g.cases.Count>0&&g.admissions>0&&g.signals.Arms.Count>100,"care and junctions");
            var available=new System.Collections.Generic.Dictionary<(int,int),int>();
            foreach(var run in g.runs){
                var unit=(run.source,run.unit);
                bool overlap=available.TryGetValue(unit,out int endTime)&&endTime>run.dispatch;
                if(run.kind!=Kind.Clinic){
                    Check(!overlap,"crew overlap");
                    var worker=g.people[run.crew];
                    Check(worker.work==run.source&&worker.arrive<=run.dispatch&&worker.back>=run.finish&&
                        g.Inside(run.crew,run.arrival)<0,"assigned responder is away on duty");
                }
                available[unit]=run.finish;
                Check(g.places[run.source].Open&&g.places[run.source].filled>0&&run.dispatch<=run.arrival&&run.arrival<run.depart&&run.depart<run.finish,"staffed dispatch");
            }
            foreach(var kind in new[]{Kind.Fire,Kind.Police,Kind.Waste,Kind.Clinic})
                Check(g.runs.Exists(r=>r.kind==kind),"available "+kind);
            int call=g.runs.FindIndex(a=>a.kind==Kind.Clinic&&a.dispatch>=21600&&a.finish<80000&&a.depart+30<a.finish);
            if(call>=0){
                var run=g.runs[call];
                localTime=(run.dispatch+run.arrival)/7200f;TrackRun(call);
                for(int i=0;i<50;i++)yield return null;
                Check(outskirts.Pose(-1-call,out var unit)&&unit.Ambulance,"ambulance on road");
                yield return photo("ParisResponse");
                int holds=0;
                float begin=localTime;
                for(int frame=1;frame<=80;frame++){
                    localTime=begin+frame*.125f/3600;JourneyCamera();
                    holds=Mathf.Max(holds,outskirts.StoppedCars());
                }
                Check(outskirts.LiveCars>0&&holds>0,"traffic control during dispatch");
                Debug.Log($"Metropolis {outskirts.LiveCars} through vehicles, peak {holds} held in live traffic");
                localTime=(run.arrival+2)/3600f;JourneyCamera();
                Check(ridePhase=="On scene","arrival at caller");
                localTime=(run.depart+run.finish)/7200f;StartParisRide(-1,-1,run.person);
                Check(walkModel<0&&ridePhase.StartsWith("In ambulance"),"patient rides assigned unit");
                localTime=(run.finish+1)/3600f;JourneyCamera();EnterParisRoom();
                for(int i=0;i<10;i++)yield return null;
                Check(floorActive&&tourPlan.Kind==Kind.Clinic&&parisRoom==run.source,"patient enters clinic");
                yield return photo("ParisClinic");
                if(floorGuests.Count>0){
                    var other=floorGuests[0];
                    Check(SwitchParisGuest(other.Index,true)&&tourOwner==other.Id&&parisRoom==run.source,"switch to person on ward");
                }
                LeaveParisRide();
            }else Check(false,"ambulance to watch");
            int fire=g.runs.FindIndex(a=>a.kind==Kind.Fire&&a.dispatch>=28800&&a.dispatch<70000);
            if(fire>=0){
                var r=g.runs[fire];
                localTime=(r.dispatch+r.arrival)/7200f;StartParisRide(-1,g.people[r.crew].trip,r.crew);
                for(int j=0;j<24;j++)yield return null;
                Check(!atDoor&&walkModel<0&&ridePhase.StartsWith("Fire engine")&&outskirts.Pose(-1-fire,out var engine)&&engine.Response==ResponseKind.Fire,"follow named firefighter");
                yield return photo("ParisFire");
                LeaveParisRide();
            }else Check(false,"day shift fire engine");
            int workers=0,railRiders=0,local=-1,visits=0;
            bool consistent=true;
            for(int i=0;i<g.personCount;i++){
                var r=g.people[i];
                if(r.work<0)continue;
                var home=g.places[r.home];var job=g.places[r.work];
                bool ordered=r.leave<r.arrive&&r.arrive<r.back&&r.back<r.finish||
                    g.cases.TryGetValue(i,out var v)&&v.Arrival==Visit.Pending;
                if(consistent&&!(home.Open&&job.Open&&ordered))
                    Debug.Log($"Metropolis schedule conflict {i} trip {r.trip} {home.Open} {job.Open} {r.leave} {r.arrive} {r.back} {r.finish}");
                consistent&=home.Open&&job.Open&&ordered;
                if(r.Employed)workers++;
                if(r.visit!=Kind.Empty){visits++;consistent&=job.kind==r.visit&&job.filled>0;}
                if(home.Central)consistent&=sim.TryCitizen(r.name,out var paid)&&paid.RegionalJob==r.trip+1&&paid.Work<0&&paid.Salary>0;
                if(r.trip>=0){
                    railRiders++;
                    var b=g.bookings[r.trip];
                    if(consistent&&(b.home!=home.hub||b.work!=job.hub))Debug.Log($"Metropolis hub conflict {i} {r.trip} home {home.hub}/{b.home} job {job.hub}/{b.work}");
                    consistent&=b.home==home.hub&&b.work==job.hub;
                }else if(local<0&&r.Employed&&r.car&&r.arrive-r.leave>140&&g.hubs[home.hub].name.Contains("Vincennes"))local=i;
            }
            int filled=0;
            for(int i=0;i<g.areas.Length;i++){
                var area=g.areas[i];
                for(int j=area.first;j<area.end;j++){
                    var a=g.places[j];filled+=a.filled;
                    if(consistent&&(a.residents>a.homes||a.filled>a.posts))Debug.Log($"Metropolis capacity conflict {a.kind} {a.residents}/{a.homes} {a.filled}/{a.posts}");
                    consistent&=a.residents<=a.homes&&a.filled<=a.posts;
                }
            }
            Debug.Log($"Metropolis employment {workers} expected {g.employed+g.outbound}, positions {filled} expected {workers-g.inbound}, rail {railRiders} expected {sim.Stats.RegionalCommuters}");
            Debug.Log($"Metropolis {visits} visits to staffed clinics, shops or parks");
            Check(visits>0&&consistent&&workers==g.employed+g.outbound&&filled==workers-g.inbound&&railRiders==sim.Stats.RegionalCommuters,"home, work and rail conservation");
            if(local<0)for(int i=0;i<g.personCount;i++)if(g.people[i].Employed&&g.people[i].car&&g.people[i].arrive-g.people[i].leave>140){local=i;break;}
            if(local>=0){
                var driver=g.people[local];
                var home=g.places[driver.home];var office=g.places[driver.work];
                localTime=(driver.leave-20)/3600f;StartParisRide(-1,-1,local);
                Check(atDoor&&Vector3.Distance(walkingAt,home.point)<.1f,"start inside home");
                localTime=(driver.leave+driver.arrive)/7200f;JourneyCamera();
                Check(driving&&walkModel==local,"drive to work");
                distance=goalDistance=62;tilt=goalTilt=47;PlaceCamera();
                for(int i=0;i<65;i++)yield return null;
                yield return photo("ParisDriver");
                Debug.Log($"Metropolis driver {driver.Name} out {TripTime(driver.leave)} work {TripTime(driver.arrive)} to {TripTime(driver.back)} home {TripTime(driver.finish)}, {outskirts.VisiblePeople} nearby travellers");
                localTime=(driver.arrive+1)/3600f;JourneyCamera();
                Check(atDoor&&Vector3.Distance(walkingAt,office.point)<.1f,"local workplace");
                EnterParisRoom();
                for(int i=0;i<30;i++)yield return null;
                Check(floorActive&&parisRoom==driver.work&&tourPlan.TargetRoom>=0,"indoor workplace");
                yield return photo("ParisWorkplace");
                localTime=(driver.back+driver.finish)/7200f;JourneyCamera();TickIndoor(0);
                Check(!floorActive&&followPerson==local,"walk out to commute");
                Check(driving&&walkModel==local,"return by road");
                localTime=(driver.finish+1)/3600f;JourneyCamera();
                Check(atDoor&&Vector3.Distance(walkingAt,home.point)<.1f,"local homecoming");
                EnterParisRoom();CompleteIndoor();
                for(int i=0;i<8;i++)yield return null;
                Check(floorActive&&parisRoom==driver.home&&tourPlan.Home,"indoor homecoming");
                yield return photo("ParisInterior");
                LeaveParisRide();Pose(home.point,140);
                InspectSuburb(new Ray(home.point+Vector3.up*250,Vector3.down),home.point);
                if(household.Contains(local))inspectRow=household.IndexOf(local);
                yield return photo("ParisHousehold");
                LeaveParisRide();
            }
            Pose(new Vector3(8181,1,4040),450);
            for(int j=0;j<55;j++)yield return null;
            yield return photo("ParisSeam");
            Pose(new Vector3(8576,1,4040),300);
            Check(goal.x>8176&&outskirts.Loaded>0,"camera edge and streaming");
            // Select a booked outward journey crossing the eastern boundary.
            int chosen=-1;
            for(int i=0;i<g.bookings.Length;i++){
                var b=g.bookings[i];var leg=b.legs[0];
                if(b.count>0&&g.trains[leg.train].line==17&&g.hubs[b.home].city&&g.hubs[b.work].point.x>11100&&
                    g.hubs[b.work].point.x<21500&&b.legs.Length==2&&g.Start(leg)>6*3600){chosen=i;break;}
            }
            Check(chosen>=0,"RER A cross-border booking");
            if(chosen<0)yield break;
            var trip=g.bookings[chosen];
            var outward=trip.legs[0];var back=trip.legs[1];
            int start=g.Start(outward),end=g.End(outward);
            localTime=(start+2)/3600f;
            Open(Panel.Metro);ShowRegion(17,trip.home);InspectTrain(outward.train);
            manifestPage=g.trains[outward.train].manifest.IndexOf(g.Rider(chosen));
            yield return photo("JourneyChoice");
            yield return Press(W-174,129+68+15+49+60+10+94+15);
            Check(ridePassenger==chosen,"3D passenger action");
            if(!RidingParis)StartParisRide(outward.train,chosen);
            for(int j=0;j<14;j++)yield return null;
            yield return photo("ParisTunnel");
            Vector3 prev=focus;
            float longest=0;
            bool crossed=false;
            for(int t=start+3;t<end;t+=3){
                localTime=t/3600f;JourneyCamera();
                longest=Mathf.Max(longest,Vector3.Distance(focus,prev));
                crossed|=ParisWorld.Outside(focus);
                prev=focus;
                if(t%9<3)yield return null;
            }
            Debug.Log($"Metropolis ride {g.hubs[trip.home].name} to {g.hubs[trip.work].name}, {end-start} s, largest 3s step {longest:F1} m");
            Check(crossed&&longest<290,"continuous passenger movement");
            localTime=(end-37)/3600f;JourneyCamera();
            var heading=outskirts.Direction(outward.train,ParisTime);
            angle=goalAngle=Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg-56;PlaceCamera();
            for(int j=0;j<50;j++)yield return null;
            yield return photo("ParisOutbound");
            localTime=(end+11)/3600f;JourneyCamera();
            Check(walkModel==g.Rider(chosen)&&rideHub==trip.work,"alight");
            distance=goalDistance=37;tilt=goalTilt=36;PlaceCamera();
            yield return photo("ParisAlighting");
            var rider=g.people[g.Rider(chosen)];
            localTime=(rider.arrive+1)/3600f;JourneyCamera();
            Check(atDoor&&Vector3.Distance(walkingAt,g.places[rider.work].point)<.1f,"train passenger arrives at employer");
            localTime=(rider.back+1)/3600f;JourneyCamera();
            Check(!atDoor&&walkModel==g.Rider(chosen),"leaves work for station");
            distance=goalDistance=114;tilt=goalTilt=44;
            localTime=(g.Start(back)+44)/3600f;JourneyCamera();
            Check(rideVehicle==back.train,"return train");
            heading=outskirts.Direction(back.train,ParisTime);
            angle=goalAngle=Mathf.Atan2(heading.x,heading.z)*Mathf.Rad2Deg-48;PlaceCamera();
            yield return photo("ParisReturn");
            localTime=(g.End(back)+50)/3600f;JourneyCamera();
            Check(rideHub==trip.home&&walkModel==g.Rider(chosen),"home arrival");
            LeaveParisRide();
            StartParisRide(outward.train,chosen);
            localTime=((rider.finish+2)%86400)/3600f;JourneyCamera();
            Check(atDoor&&Vector3.Distance(walkingAt,g.places[rider.home].point)<.1f,"train passenger returns to original home");
            Debug.Log($"Metropolis rail passenger {rider.Name} out {TripTime(rider.leave)} work {TripTime(rider.arrive)} to {TripTime(rider.back)} home {TripTime(rider.finish)}");
            LeaveParisRide();
            int hub=g.lines[17].stops.Find(id=>g.hubs[id].name.Contains("Vincennes"));
            Check(hub>=0,"Vincennes station");
            if(hub<0)yield break;
            TravelTo(hub);Pose(goal,430);
            for(int j=0;j<65;j++)yield return null;
            Check(outskirts.Ready(focus),"station survey");
            yield return photo("Vincennes");
            var origin=ParisWorld.Address(focus);
            // Remove a surveyed supply facility and verify that both service
            // coverage and occupancy react, then restore the original snapshot.
            var district=g.areas[hub];
            int utility=-1;
            for(int j=district.first;j<district.end;j++)if(g.places[j].kind==Kind.Water){utility=j;break;}
            if(utility>=0){
                var load=g.service[utility];
                Check(load.load>0&&load.load<=load.capacity,"water plant load");
                int water=district.water,before=district.unserved;
                var oldCleared=wallet.ClearedParisBuildings;
                wallet.ClearedParisBuildings=new[]{(int)g.places[utility].key};
                sim.Refresh();
                Check(district.water<water&&district.unserved>before,"water shortage after utility removal");
                Debug.Log($"Metropolis water {water} to {district.water}, {district.unserved-before} additional unserved addresses");
                wallet.ClearedParisBuildings=oldCleared;sim.Refresh();
                Check(district.water==water&&district.unserved==before,"restore utility supply");
            }else Check(false,"water provider");
            bool built=false;
            Vector2Int testCell=default;
            long tenantKey=0;
            int cash=wallet.Money;
            for(int r=0;r<=20&&!built;r++)for(int x=-r;x<=r&&!built;x++)for(int z=-r;z<=r&&!built;z++){
                if(Mathf.Max(Mathf.Abs(x),Mathf.Abs(z))!=r)continue;
                var cell=origin+new Vector2Int(x,z);
                var choice=new Tile{kind=Kind.Homes,level=2,income=2};
                outskirts.Plan(cell,cell+Vector2Int.right,choice,false);
                if(outskirts.Reason!=null)continue;
                int near=outskirts.Closest(ParisWorld.Point(cell));
                int homes=g.hubs[near].homes;
                if(g.StreetAt(ParisWorld.Point(cell),near,80)<0)continue;
                if(!outskirts.Apply())continue;
                built=outskirts.SiteCount==2;testCell=cell;
                var address=g.places[g.SitePlace(cell)];
                Check(address.Open&&address.residents>0,"utility connection and initial move-in");
                tenantKey=g.people[address.first].key;
                Check(g.hubs[near].homes>homes&&wallet.Money<cash,"new homes in catchment");
                Pose(ParisWorld.Point(cell)+Vector3.right*8,115);
                tilt=goalTilt=74;PlaceCamera();
                for(int j=0;j<20;j++)yield return null;
                yield return photo("VincennesHomes");
                outskirts.Plan(cell,cell,default,true);
                Check(outskirts.Apply()&&outskirts.SiteCount==1&&g.SitePlace(cell)<0&&outskirts.Undo()&&outskirts.SiteCount==2,"demolition and undo");
                Check(g.people[g.places[g.SitePlace(cell)].first].key==tenantKey,"undo restores household");
            }
            Check(built,"suburban construction");
            if(built){
                string temp=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                try{
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    sim.Step();timer.Stop();
                    var savedHome=g.places[g.SitePlace(testCell)];
                    int before=savedHome.residents;
                    Check(before>1&&wallet.ParisHealth!=null,"next day growth and district health");
                    Debug.Log($"Metropolis suburban move-ins {before}, full city step {timer.ElapsedMilliseconds} ms");
                    int pendingWaste=wallet.ParisWaste?.Length??0;
                    Check(pendingWaste>0,"uncollected waste carried forward");
                    int records=wallet.ParisPatients?.Length??0;
                    Check(records>0,"medical carry forward");
                    int handovers=Array.FindAll(wallet.ParisPatients,p=>p.clinic!=0).Length;
                    Check(handovers>0,"patients staying overnight");
                    Debug.Log($"Metropolis {handovers} overnight patients, {records} health records");
                    WriteSave(temp,SnapshotNow());
                    var restored=ReadSave(temp);
                    var old=focus;
                    Begin(false,restored);SetSpeed(0);
                    Check(outskirts.SiteCount==2&&Vector3.Distance(old,focus)<1&&ParisWorld.Outside(focus),"reload outside city");
                    g=sim.Region;
                    Check(sim.State.ParisWaste?.Length==pendingWaste,"restore waste balances");
                    Check(sim.State.ParisPatients?.Length==records,"restore patient records");
                    var restoredHome=g.places[g.SitePlace(testCell)];
                    Check(restoredHome.residents==before&&g.people[restoredHome.first].key==tenantKey,"reload stable people");
                    for(int j=0;j<45;j++)yield return null;
                    yield return photo("VincennesReload");
                }finally{File.Delete(temp);}
            }
            Debug.Log("Metropolis finished");
        }
    }
}
