using System;
using UnityEngine;
using Unity.Collections;
using static System.Math;
using static Haven.Grid;

namespace Haven
{
    internal sealed partial class ParisRegion
    {

        int Vital(int[] values,int i,int initial)=>i<(values?.Length??0)?values[i]:initial;
        int AddResident(Resident r){
            if(personCount==people.Length)Array.Resize(ref people,personCount+32768);
            people[personCount]=r;return personCount++;
        }
        // The hiring job consumes a linked list of guaranteed, paid offers per
        // station. Keep the native scratch copy separate from the live manifest.
        int[] offers,accepted;
        void PrepareOffers(){
            int start=district.Length;
            offers=new int[start+hubs.Length+4*bookings.Length];
            accepted=new int[bookings.Length];
            for(int j=0;j<start;j++)if(district[j]!=0)offers[j]=start+district[j]-1;
            int cursor=start+hubs.Length;
            var reserved=new int[trains.Length];var openings=new int[hubs.Length];
            for(int i=0;i<hubs.Length;i++)openings[i]=areas[i].vacant/4;
            for(int index=offerOrder.Length-1;index>=0;index--){
                int i=offerOrder[index];
                if(reservedTrips.Contains(i)||preference[i]<=0)continue;
                var b=bookings[i];
                if(!hubs[b.home].city||hubs[b.work].city||openings[b.work]==0)continue;
                bool full=false;
                foreach(var leg in b.legs)if(reserved[leg.train]>=trains[leg.train].Capacity)full=true;
                if(full)continue;
                foreach(var leg in b.legs)reserved[leg.train]++;
                openings[b.work]--;
                int head=start+b.home;
                offers[cursor]=i+1;offers[cursor+1]=offers[head];
                offers[cursor+2]=Start(b.legs[0])/60;
                offers[cursor+3]=End(b.legs[b.legs.Length-1])/60;
                offers[head]=cursor;cursor+=4;
            }
            Array.Resize(ref offers,cursor+start);
        }
        internal void OpenJobs(ref NativeArray<int> scratch){
            if(areas==null)ReadLife();
            LoadMoves();
            Layout(sim.State.Day);
            if(offersChanged)PlanContracts();
            if(moves.Count>0)sim.RefreshCommuters(this);
            if(!scratch.IsCreated||scratch.Length!=offers.Length){
                if(scratch.IsCreated)scratch.Dispose();
                scratch=new NativeArray<int>(offers.Length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            }
            scratch.CopyFrom(offers);
        }
        void Census(int day,bool advance){
            if(advance&&nextHealth!=null){sim.State.ParisOccupancy=nextDensity;sim.State.ParisHealth=nextHealth;}
            OpenSites(day);
            PrepareCare(advance);PrepareWaste(advance);
            Array.Fill(accepted,-1);
            version++;placeCount=coreStart;
            population=positions=employed=drivers=walkers=pupils=personCount=receipts=maintenance=0;
            riders.Clear();movedSlots.Clear();
            for(int i=0;i<hubs.Length;i++){
                var h=hubs[i];var d=areas[i];d.Reset();
                h.jobs=h.homes=0;
                d.firstPerson=personCount;
                int density=Vital(sim.State.ParisOccupancy,i,950);
                d.wellbeing=Vital(sim.State.ParisHealth,i,84);
                for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    a.residents=a.filled=a.schoolSeats=0;
                }
                if(d.posts.Count>d.vacant)d.posts.RemoveRange(d.vacant,d.posts.Count-d.vacant);
                for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    if(!a.rising)d.capacity+=a.homes;
                    if(!a.Open||a.homes==0)continue;
                    a.first=personCount;
                    int occupied=a.built?Min(a.homes,Max(1,1+(day-Max(previousSites[a.source].day,previousSites[a.source].ready))*3)):
                        a.key>=300000000L?a.homes:(a.homes*density+(int)(Geo.Hash((uint)a.key)%1000))/1000;
                    // Round vacancy in dwellings, not isolated beds across
                    // unrelated homes. Existing saves keep their old roster.
                    if(sim.State.ParisUnitVacancies&&!a.built&&a.key<300000000L){
                        int beds=a.homes<=6?a.homes:HousingJob.UnitSize(PriceSeed(a.key),Building(j));
                        int scale=1000*beds;
                        int vacant=(a.homes*(1000-density)+(int)(Geo.Hash((uint)a.key)%(uint)scale))/scale;
                        occupied=Max(0,a.homes-vacant*beds);
                    }
                    if(tenancies.TryGetValue(a.key,out int committed))occupied=Min(a.homes,committed);
                    int start=openings.Count;
                    a.residents=occupied;
                    for(int k=0;k<occupied;k++)AddResident(Register(j,k,day,advance,d.wellbeing));
                    Births(j,day,start);
                    for(int n=a.first;n<personCount;n++){
                        int age=people[n].age;
                        if(tenancies.ContainsKey(a.key)&&moves.TryGetValue(people[n].identity,out var moved)){
                            people[n].name=moved.name;
                            movedSlots[moved.id]=n;
                        }
                        if(Continuing(n))continue;
                        if(people[n].Adult)d.adults.Add(n);
                        else if(age>=6&&age<18){d.children++;a.schoolSeats++;}
                    }
                }
                d.endPerson=personCount;
                h.homes=d.endPerson-d.firstPerson;h.jobs=d.posts.Count;
                population+=h.homes;positions+=h.jobs;
            }
        }
        void CentralWorkers(){
            // Use unfilled central jobs and accepted outbound offers. These citizens
            // already count towards the core population and retain their IDs.
            for(int i=0;i<district.Length;i++){
                int hub=district[i]-1;
                if(hub<0)continue;
                var t=sim.Tiles[i];
                if(t.lotParent!=0||!t.power||!t.water||!t.connected||t.build!=0)continue;
                int vacant=Max(0,Catalog.JobCapacity(t)-Catalog.FilledJobs(t));
                if(vacant>0){
                    var employer=sim.Report(i);
                    if(employer.Bankrupt)vacant=0;
                    else if(employer.ManualHiring)vacant=Min(vacant,offers[offers.Length-district.Length+i]);
                }
                if(vacant==0&&t.kind!=Kind.Homes)continue;
                int at=placeCount;
                var p=Pos(i%N,i/N)+Vector3.up*.15f;
                AddPlace(new Address{key=-1-i,point=p,hub=hub,node=streetCount+hub,kind=t.kind,
                    posts=vacant,connected=true,wet=true,powered=true});
                var d=areas[hub];
                for(int k=0;k<vacant;k++)d.posts.Add(at);
                hubs[hub].jobs+=vacant;
                if(t.kind!=Kind.Homes)continue;
                for(int k=0;k<t.people;k++){
                    if(!sim.TryResident(i,k,out var c)||c.RegionalJob==0)continue;
                    accepted[c.RegionalJob-1]=AddResident(new Resident{key=-c.Id,name=c.Id,publicName=c.ParisName,age=c.Age,birthday=c.BirthDay,health=c.Health,
                        home=at,work=-1,trip=-1});
                    hubs[hub].homes++;
                }
            }
        }
        internal int Rider(int trip,int slot=0)=>riders[bookings[trip].first+slot];
        void Hire(int index,int job,int trip){
            ref var r=ref people[index];
            r.work=job;r.trip=trip;
            ref var a=ref places[job];a.filled++;
            var home=areas[places[r.home].hub];
            if(!places[r.home].Central){employed++;home.employed++;}
            if(trip>=0){
                riders.Add(index);
                areas[a.hub].incoming.Add(index);
            }
        }
        int[] nextHealth,nextDensity;
        void DailyLife(int day){
            int income=0,cost=0;
            var rates=sim.State.Rates;
            nextHealth=new int[hubs.Length];nextDensity=new int[hubs.Length];
            for(int i=0;i<hubs.Length;i++){
                var d=areas[i];var h=hubs[i];
                // Rail passengers have already claimed one worker and one job.
                // Local commutes fill the remaining posts, with civic hiring first.
                if(!h.city){
                    int n=Min(d.adults.Count-h.leaving,d.posts.Count-h.visiting);
                    for(int k=0;k<n;k++)Hire(d.adults[k+h.leaving],d.posts[k+h.visiting],-1);
                }
                for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    d.filled+=a.filled;
                    d.load+=a.residents+a.filled;
                    int rate=a.kind==Kind.Industry?rates.Industry:a.kind==Kind.Offices?rates.Offices:rates.Shops;
                    int band=a.built?rates.For(previousSites[a.source].building):rates.Homes;
                    int tax=(a.residents*band+(Zoned(a.kind)?2*a.filled*rate:0))/20;
                    if(a.built){receipts+=tax;if(!a.rising)maintenance+=a.cost;}
                    else{income+=tax;cost+=a.cost;}
                    if(!a.Open)continue;
                    if(a.kind==Kind.Shops&&a.filled>0)d.shops.Add(j);
                }
            }
            System.Threading.Tasks.Parallel.ForEach(areas,LocalServices);
            for(int i=0;i<hubs.Length;i++){
                var d=areas[i];
                Collection(d);
                for(int n=d.firstPerson;n<d.endPerson;n++){
                    ref var r=ref people[n];
                    int school=Connected(r.home,Kind.School);
                    if(r.age>=6&&r.age<18&&school>=0){
                        r.work=school;d.pupils++;pupils++;
                    }
                    // Residents without a shift can make a daytime visit.
                    // Each appointment consumes a real staffed clinic slot.
                    if(r.work<0&&r.age>=18){
                        uint draw=Geo.Hash((uint)(r.name+day*917));
                        int clinic=Connected(r.home,Kind.Clinic),park=Connected(r.home,Kind.Park);
                        if(clinic>=0&&r.health<85&&draw%100<18){
                            r.work=clinic;r.visit=Kind.Clinic;d.visits++;
                        }else if(draw%3==0&&d.shops.Count>0){
                            r.work=d.shops[(int)(draw%((uint)d.shops.Count))];r.visit=Kind.Shops;
                        }else if(draw%3==1&&park>=0){
                            r.work=park;r.visit=Kind.Park;
                        }
                    }
                    if(r.work>=0)d.locals.Add(n);
                }
                int target=45+(d.ResidentsCovered(d.health)*2+d.ResidentsCovered(d.parks)+d.Coverage(d.waste)+
                    d.Coverage(d.fire)+d.Coverage(d.police)+(sim.State.Outreach?50:0))/12;
                int quality=Min(100,target+Min(4,d.visits/10))-CityScores.Percent(d.unserved+d.disconnected,d.end-d.first)/2;
                int jobs=CityScores.Percent(d.employed,d.adults.Count);
                nextHealth[i]=Clamp(d.wellbeing+Sign(quality-d.wellbeing),10,100);
                int occupancy=Vital(sim.State.ParisOccupancy,i,950);
                nextDensity[i]=Clamp(occupancy+Sign(quality+jobs-150-rates.Homes/2),500,1000);
            }
            // Local authorities retain 99% of the legacy tax base and expenses.
            // The player pays full upkeep and collects full tax on their own lots.
            receipts+=income/100;maintenance+=cost/100;
            ScheduleStreets();
            Dispatch(day);
        }
    }
}
