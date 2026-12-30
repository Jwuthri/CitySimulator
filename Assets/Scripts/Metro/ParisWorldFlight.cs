using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    // Controlled turnover in the disposable QA city. Seed one family
    // spanning the boundary, then let the normal daily simulation settle it.
    public sealed partial class CitySim
    {
        internal void RetireFixture(int id){
            socialIndex.TryGetValue(id,out int i);
            var c=residents[i];c.BirthDay=-98*360;residents[i]=c;
        }
    }
    internal sealed partial class ParisRegion
    {
        internal (int parent,int partner,int savings,int core,int toCity,int toSuburb) FamilyFixture(){
            int partner=0,elder=0,parent=0,slot=0;
            Household h=default,local=default,donor=default;
            for(int i=0;i<population;i++){
                var r=people[i];
                if(r.age<24||r.age>37||r.health<65||!HouseholdAt(i,out h)||h.Savings<1000||h.FirstSlot!=0||
                    h.Members<2||places[r.home].first!=i||places[r.home].residents<3)continue;
                parent=r.identity;slot=i;break;
            }
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                if(c.Age<25||c.Age>37||!sim.TryHousehold(c,out local)||member!=0||!Chat(parent,c.Id))continue;
                partner=c.Id;break;
            }
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                if(c.Age<70||member!=1||c.Home==local.Home||!sim.TryHousehold(c,out donor)||donor.Savings<1000)continue;
                elder=c.Id;break;
            }
            if(parent==0||partner==0||elder==0)throw new InvalidOperationException("Family fixture requires two working households");
            int e=Graph().Find(slot,parent,partner);
            var edge=bonds[e];edge.Score=100;edge.Partner=edge.Married=true;bonds[e]=edge;
            relatives.Marry(parent,partner,calendar);
            var previous=people[slot+1];
            birthRecords[previous.key%Generation]=((int)(previous.key/Generation),-98*360);
            sim.RetireFixture(elder);
            void Child(int from,int to){
                var old=relatives.Member(from);old.FirstChild=to;relatives.Relatives[from]=old;
                var adult=relatives.Member(to);adult.Parent=from;relatives.Relatives[to]=adult;
            }
            Child(previous.identity,partner);Child(elder,parent);
            int incoming=FamilyBook.Share(donor,h),outgoing=FamilyBook.Share(h,local);
            return (parent,partner,h.Savings+incoming-outgoing,local.Savings+outgoing,outgoing,incoming);
        }
        internal int MixedCount(){
            int count=0;
            foreach(var b in bonds.AsArray())if((b.A>=SuburbId)!=(b.B>=SuburbId))count++;
            return count;
        }
        internal void CheckValues(){
            int jobs=0,smoke=0,coast=0,parks=0,busy=0;
            for(int j=surveyCount;j<coreStart;j++){
                if(places[j].kind!=Kind.Homes)continue;
                var tile=Building(j);var site=LocalValue(j,ref tile);
                if(site.WorkDistance<24)jobs++;
                if(site.Pollution>0)smoke++;
                if(site.Coast>0)coast++;
                if(site.Park>0)parks++;
                if(site.Traffic>0)busy++;
            }
            Debug.Log($"Metropolis appraisal nearby jobs {jobs}, pollution {smoke}, waterfront {coast}, parks {parks}, busy streets {busy}, cross-boundary ties {MixedCount()}");
            if(jobs==0||smoke==0||coast==0||parks==0||busy==0||MixedCount()==0)Debug.LogError("Metropolis failed local appraisal or shared schedules");
        }
    }
    public sealed partial class Mayor
    {
        IEnumerator ParisWorldFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){
                if(!ok)Debug.LogError("Metropolis failed "+what);
            }
            Begin(true,null,false,5);SetSpeed(0);Close();cycle=false;clock=11.2f;
            localTime=7.92f;hideUI=false;
            var g=sim.Region;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisMovesQA")>=0){
                yield return ParisMoveFlight(photo);yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisPermitQA")>=0){
                yield return ParisPermitFlight(photo);yield break;
            }
            Debug.Log($"Metropolis census {g.population} population, {g.employed} workers, {g.positions} jobs, {g.drivers} drivers, {g.walkers} walkers, {g.pupils} pupils, {g.inbound} inbound, {g.outbound} outbound, {g.outer} outer, {g.receipts} tax, {g.maintenance} costs");
            Debug.Log($"Metropolis household accounts {g.market.Households}, owners {g.market.Owners}, renters {g.market.Renters}, monthly income {g.market.AverageIncome}, bonds {g.BondCount}");
            Check(g.market.Households>100000&&g.market.Owners>0&&g.market.Renters>0&&g.BondCount>100000,"regional finances and social ties");
            g.CheckValues();
            int accounted=0;
            for(int n=0;n<g.personCount;n++){
                var who=g.people[n];
                if(g.places[who.home].Central)continue;
                if(g.HouseholdAt(n,out var family)&&family.Home==who.home&&family.FirstSlot+g.places[who.home].first==n)
                    accounted+=family.Members;
            }
            Check(accounted==g.population,"one account membership per local resident");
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
            int commuteMinutes=0;
            for(int i=0;i<sim.Stats.Population;i++){
                if(sim.TryScheduled(i,out var person,out _) && (person.Work>=0||person.School>=0))
                    commuteMinutes+=person.Commute;
            }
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
                if(home.Central)commuteMinutes+=Math.Max(0,(r.arrive-r.leave+59)/60);
                if(home.Central)consistent&=sim.TryCitizen(r.name,out var paid)&&paid.RegionalJob==r.trip+1&&paid.Work<0&&paid.Salary>0;
                if(r.trip>=0){
                    railRiders++;
                    var b=g.bookings[r.trip];
                    if(consistent&&(b.home!=home.hub||b.work!=job.hub))Debug.Log($"Metropolis hub conflict {i} {r.trip} home {home.hub}/{b.home} job {job.hub}/{b.work}");
                    consistent&=b.home==home.hub&&b.work==job.hub;
                }else if(local<0&&r.Employed&&r.car&&r.arrive-r.leave>140&&g.hubs[home.hub].name.Contains("Vincennes"))local=i;
            }
            Check(sim.Stats.AverageCommute==commuteMinutes/Math.Max(1,sim.Stats.Employed+sim.Stats.Students),
                "Average commute includes outbound regional trips");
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
                Check(CityBarVisible&&InteriorBar,"compact indoor HUD");
                yield return Press(W-350,BarTop+27);
                Check(residentTab==0,"open indoor finances");
                yield return photo("ParisBudget");
                yield return Press(W-208,BarTop+27);
                Check(residentTab==1,"open indoor connections");
                yield return photo("ParisConnections");
                if(g.HouseholdAt(local,out var family)&&family.Members>1){
                    int member=home.first+family.FirstSlot;
                    if(member==local)member++;
                    var other=FloorPlan.Regional(g,driver.home,g.Occupant(member),true,g.FamilyKey(member));
                    Check(other.TargetFloor==tourPlan.TargetFloor&&other.TargetRoom==tourPlan.TargetRoom,"household shares apartment");
                }
                LeaveParisRide();Pose(home.point,140);
                InspectSuburb(new Ray(home.point+Vector3.up*250,Vector3.down),home.point);
                if(household.Contains(local))inspectRow=household.IndexOf(local);
                yield return photo("ParisHousehold");
                LeaveParisRide();
                Open(Panel.Housing);suburbanMarket=true;
                yield return photo("ParisMarket");
                suburbanMarket=false;Close();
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
                // This pass is about residents, so skip the permit and the work.
                var opened=(ParisSite[])wallet.ParisSites.Clone();
                for(int k=0;k<opened.Length;k++)opened[k].ready=0;
                wallet.ParisSites=opened;sim.Refresh();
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
                    var kin=g.FamilyFixture();
                    var timer=System.Diagnostics.Stopwatch.StartNew();
                    sim.Step();timer.Stop();
                    int child=sim.Family(kin.parent).FirstChild;
                    int quote=0;
                    void VerifyFamily(){
                        int n=g.PersonById(kin.parent),baby=g.PersonById(child);
                        Check(baby>=0&&g.people[baby].age==0&&g.people[baby].birthday==1&&g.people[baby].work<0,"newborn identity and age");
                        Check(sim.Family(child).Parent==kin.parent&&sim.Family(child).OtherParent==kin.partner&&
                            sim.Family(kin.partner).FirstChild==child,"parents in both areas");
                        Check(sim.Family(kin.parent).Inherited==kin.toSuburb&&sim.Family(kin.partner).Inherited==kin.toCity,"inheritance both directions");
                        Check(g.HouseholdAt(n,out var h)&&h.Savings==kin.savings&&sim.TryCitizen(kin.partner,out var c)&&
                            sim.TryHousehold(c,out var central)&&central.Savings==kin.core,"cash conserved across accounts");
                        Check(sim.Relation(kin.partner,kin.parent).Married&&sim.Relation(kin.parent,kin.partner).Married,"one reciprocal marriage");
                        if(quote!=0)Check(g.Quote(g.SitePlace(testCell)).Price==quote,"same property quote");
                    }
                    VerifyFamily();
                    Debug.Log($"Metropolis family child {child}, transfers to centre {kin.toCity}, to suburbs {kin.toSuburb}, births {wallet.Milestones.Births}, deaths {wallet.Milestones.Deaths}");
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
                    int tenant=savedHome.first,guest=tenant+1;
                    Check(g.Conversation(tenant,guest)&&!g.Conversation(tenant,guest),"one conversation bonus per day");
                    var friendship=g.Relation(tenant,guest);
                    Check(friendship.Other!=0&&g.Relation(guest,tenant).Score==friendship.Score,"symmetric relationship");
                    int buyer=0;
                    while(buyer<g.population&&(!g.HouseholdAt(buyer,out var loan)||!loan.Owner||loan.Savings<1000||loan.Debt<1000))buyer++;
                    Check(buyer<g.population,"mortgage to inspect");
                    int buyerId=g.people[buyer].identity;
                    g.HouseholdAt(buyer,out var prior);
                    g.Terms(buyer,HousingChoice.Prepay);
                    buyer=g.PersonById(buyerId);
                    g.HouseholdAt(buyer,out var paidLoan);
                    Check(paidLoan.Savings==prior.Savings-1000&&paidLoan.Debt==prior.Debt-1000,"extra principal payment");
                    int edges=g.BondCount,books=g.market.Households;
                    // A prepayment refresh reappraises changed neighbourhoods.
                    // Compare the exact price at capture with the restored price.
                    quote=g.Quote(g.SitePlace(testCell)).Price;
                    Check(quote>0,"appraised home before capture");
                    int shop=Array.FindIndex(tiles,t=>t.mapped&&t.kind==Kind.Shops&&!t.district.Active&&t.groundPlants==0);
                    Check(shop>=0,"surveyed shop for waste recovery");
                    tiles[shop].refuse=137;
                    WriteSave(temp,SnapshotNow());
                    var restored=ReadSave(temp);
                    Check(restored.tiles[shop].refuse==137,"mapped shop collection backlog survives reload");
                    var old=focus;
                    Begin(false,restored);SetSpeed(0);
                    Check(outskirts.SiteCount==2&&Vector3.Distance(old,focus)<1&&ParisWorld.Outside(focus),"reload outside city");
                    g=sim.Region;
                    VerifyFamily();
                    Check(sim.State.ParisWaste?.Length==pendingWaste,"restore waste balances");
                    Check(sim.State.ParisPatients?.Length==records,"restore patient records");
                    var restoredHome=g.places[g.SitePlace(testCell)];
                    Check(restoredHome.residents==before&&g.people[restoredHome.first].key==tenantKey,"reload stable people");
                    tenant=restoredHome.first;guest=tenant+1;
                    var savedTie=g.Relation(tenant,guest);
                    Debug.Log($"Metropolis saved {edges} restored {g.BondCount} bonds, accounts {books}/{g.market.Households}, chat {friendship.Score}/{savedTie.Score}, days {friendship.Days}/{savedTie.Days}");
                    Check(edges==g.BondCount,"same bond count on reload");
                    Check(books==g.market.Households,"same account count on reload");
                    Check(savedTie.Score==friendship.Score&&savedTie.Days==friendship.Days,"individual friendship on reload");
                    Check(!g.Conversation(guest,tenant),"conversation guard on reload");
                    buyer=g.PersonById(buyerId);
                    Check(g.HouseholdAt(buyer,out var loanAfter)&&loanAfter.Debt==paidLoan.Debt&&
                        loanAfter.Savings==paidLoan.Savings&&loanAfter.Balance==paidLoan.Balance,"restore capital and monthly budget");
                    Debug.Log($"Metropolis restored {books} accounts, {edges} bonds, paid loan {loanAfter.Debt}, savings {loanAfter.Savings}, chat {savedTie.Score}");
                    for(int j=0;j<45;j++)yield return null;
                    yield return photo("VincennesReload");
                    OpenConnection(kin.parent,true);
                    for(int j=0;j<22;j++)yield return null;
                    yield return photo("ParisFamily");
                    residentTab=2;yield return null;
                    yield return photo("ParisAppraisal");
                    Debug.Log($"Metropolis verified both estates and family, saved quote {quote} restored {g.Quote(g.SitePlace(testCell)).Price}");
                    OpenConnection(kin.partner,true);
                    Check(personId==kin.partner&&lifeProfile==kin.partner&&familyProfile==kin.partner,"open central family");
                    for(int j=0;j<22;j++)yield return null;
                    yield return photo("ParisCentralFamily");
                    OpenConnection(child,true);
                    Check(followPerson==g.PersonById(child)&&residentTab==3,"follow child back to suburbs");
                    for(int j=0;j<22;j++)yield return null;
                    yield return photo("ParisNewborn");
                    LeaveParisRide();
                    // Exercise the real month boundary with the same resident
                    // and an unmodified read-only refresh immediately after it.
                    if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisLongLife")>=0){
                        int previousWeddings=g.Weddings;
                        for(int i=0;i<18;i++){sim.Step();yield return null;}
                        Check(g.Weddings>previousWeddings,"persistent relationships lead to weddings");
                        Debug.Log($"Metropolis after 18 more days {g.BondCount} bonds, {g.Weddings} weddings");
                        int sample=-1;
                        for(int n=0;n<g.population&&sample<0;n++)
                            if(g.people[n].identity!=kin.parent&&g.Relations(n,parisFriends)>0&&parisFriends[0].Married)sample=n;
                        Check(sample>=0,"spouse is first in contacts");
                        if(sample>=0){
                            StartParisRide(-1,g.people[sample].trip,sample);
                            residentTab=1;
                            for(int frame=0;frame<22;frame++)yield return null;
                            yield return photo("ParisMarriage");LeaveParisRide();
                        }
                        buyer=g.PersonById(buyerId);
                        g.HouseholdAt(buyer,out loanAfter);
                    }
                    wallet.Day=29;sim.Step();
                    buyer=g.PersonById(buyerId);
                    Check(g.HouseholdAt(buyer,out var settled)&&settled.AssetHistory!=0&&
                        settled.PriorAssets==loanAfter.NetAssets&&settled.Debt<loanAfter.Debt,"monthly mortgage settlement");
                    sim.Refresh();buyer=g.PersonById(buyerId);
                    Check(g.HouseholdAt(buyer,out var unchanged)&&unchanged.Debt==settled.Debt&&unchanged.Savings==settled.Savings,"refresh cannot bill twice");
                    Debug.Log($"Metropolis month end debt {settled.Debt}, savings {settled.Savings}");
                }finally{File.Delete(temp);}
            }
            Debug.Log("Metropolis finished");
        }
    }
}
