#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

namespace Haven
{
    // Two towns on separate streets. Homes stand in the west of the large one
    // and shops in the east, so nearly everyone needs the long street between.
    public static class ZoneTripChecks
    {
        internal const int N=96,Street=48;
        const int Other=10;
        static readonly int[] Stops={6,13,20,70,76,82,88};

        static void Check(bool ok,string message){
            if(!ok)throw new InvalidOperationException("Zone trip check failed. "+message);
        }

        static Tile[] Map(bool bus){
            var t=new Tile[N*N];
            void Row(int z,int from,int to,int homes,int shops){
                for(int x=from;x<=to;x++)t[z*N+x].kind=Kind.Road;
                for(int x=from;x<from+homes;x++)for(int side=-1;side<=1;side+=2)
                    t[(z+side)*N+x]=new Tile{kind=Kind.Homes,level=5,people=130};
                for(int x=to-shops+1;x<=to;x++)for(int side=-1;side<=1;side+=2)
                    t[(z+side)*N+x]=new Tile{kind=Kind.Shops,level=5};
                for(int k=0;k<4;k++){
                    t[(z+1)*N+from+homes+2+k].kind=Kind.Power;
                    t[(z-1)*N+from+homes+2+k].kind=Kind.Water;
                }
            }
            Row(Street,4,91,20,24);
            Row(Other,4,60,6,8);
            // A few jobs at the end of the homes are close enough to walk to.
            for(int side=-1;side<=1;side+=2)t[(Street+side)*N+24]=new Tile{kind=Kind.Shops,level=5};
            t[(Street+1)*N+34]=new Tile{kind=Kind.School,jobs=12};
            if(bus)foreach(int x in Stops)t[Street*N+x].busMask=1;
            return t;
        }

        static CitySim Town(bool bus,int fleet=2,Tile[] tiles=null,CityState state=null){
            var sim=new CitySim(tiles??Map(bus),N,state??new CityState{Money=1000000});
            if(bus){
                for(int k=0;k<Stops.Length;k++)sim.StopOrder[Street*N+Stops[k]]=k;
                sim.SetBusTimings(0,fleet,0);sim.Refresh();
            }
            return sim;
        }

        // Free tickets fill the only bus beyond its seats.
        static CitySim Crowded()=>Corridor(true);

        // A ride-choice experiment needs existing long commutes. New applicants
        // may now reject distant offers, or fill only the nearest shops. Seed
        // incumbent workers along this corridor without assigning travel modes.
        internal static CitySim Corridor(bool bus,System.Action<Tile[]> edit=null){
            var tiles=Map(bus);edit?.Invoke(tiles);
            var people=new List<CitizenRecord>();
            for(int home=0;home<tiles.Length;home++){
                if(tiles[home].kind!=Kind.Homes)continue;
                // Keep both a walkable job and a distant job in the fixture.
                int work=home/N==Other-1||home/N==Other+1?home+49:home%N==23?home+1:home+64;
                int jobs=Catalog.JobCapacity(tiles[work]);
                for(int i=0;i<tiles[home].people;i++){
                    people.Add(new CitizenRecord{Id=people.Count+1,Home=home,Work=i<jobs?work:-1,
                        BirthDay=-30*360,Health=95,Leisure=90});
                }
            }
            return Town(bus,1,tiles,new CityState{Money=1000000,TransitPass=bus,Citizens=people.ToArray()});
        }
        static int Lot(int x,int side=1)=>(Street+side)*N+x;
        static ZoneTrip Travel(CitySim sim,int home,int work)=>sim.ZoneTravel(sim.ZoneFor(home),sim.ZoneFor(work));

        // Everything a later day can depend on, plus the flows themselves.
        static List<string> Record(CitySim sim,bool delaysOnly=false){
            var all=new List<string>{"day "+sim.State.Day};
            for(int i=0;i<Passengers.Services+sim.RoadCells;i++)all.Add($"delay {i}: {sim.CommuteDelay(i)} then {sim.CommuteDelayNext(i)}");
            if(delaysOnly)return all;
            for(int i=0;i<sim.ZoneCount;i++)for(int j=0;j<sim.ZoneCount;j++){
                var t=sim.ZoneTravel(i,j);
                all.Add($"zone {i} to {j}: {sim.ZoneMinutes(i,j)} walk {t.Walk} cycle {t.Cycle} car {t.Car} transit {t.Transit} fare {t.Fare} served {t.Served}");
            }
            for(int i=0;i<sim.CommuteRows;i++){
                var row=sim.CommuteRow(i);
                for(int j=row.First;j<row.First+row.Count;j++){
                    var f=sim.CommuteFlow(j);
                    all.Add($"flow {i} to {f.To}: {f.People} students {f.Students}");
                }
            }
            return all;
        }

        static void Same(List<string> a,List<string> b,string message){
            for(int i=0;i<Math.Max(a.Count,b.Count);i++){
                string x=i<a.Count?a[i]:"nothing",y=i<b.Count?b[i]:"nothing";
                Check(x==y,$"{message}. {x} became {y}");
            }
        }

        static void Totals(CitySim sim){
            var stats=sim.Stats;
            var modes=new int[8];
            var expected=new Dictionary<int3,int>();
            for(int i=0;i<stats.Population;i++){
                sim.TryScheduled(i,out var c,out _);
                if(!c.HasJob&&c.School<0)continue;
                var key=new int3(sim.ZoneFor(c.Home)+1,c.Work>=0?sim.ZoneFor(c.Work)+1:c.RegionalJob!=0?0:sim.ZoneFor(c.School)+1,
                    c.ClinicAddress>0||c.RecoveryDay?0:(int)c.Travel);
                expected.TryGetValue(key,out int n);expected[key]=n+1;
            }
            int commuters=0,students=0;
            for(int i=0;i<sim.CommuteRows;i++){
                var row=sim.CommuteRow(i);
                var places=new HashSet<int>();
                for(int m=0;m<8;m++)modes[m]+=row.Others[m>>2][m&3];
                for(int j=row.First;j<row.First+row.Count;j++){
                    var f=sim.CommuteFlow(j);
                    Check(places.Add(f.To),"one destination is listed twice");
                    commuters+=f.Total;students+=f.Students;
                    for(int m=0;m<8;m++){
                        modes[m]+=f.By((TravelMode)m);
                        expected.TryGetValue(new int3(i,f.To,m),out int n);
                        Check(n==f.By((TravelMode)m),"a flow differs from its residents");
                    }
                    if(i>0&&f.To>0)Check(sim.ZoneAt(i-1).Group==sim.ZoneAt(f.To-1).Group&&sim.ZoneMinutes(i-1,f.To-1)>0,
                        "a commuter crosses between separate towns");
                }
            }
            Check(commuters>0&&commuters==stats.Employed+stats.Students&&students==stats.Students,"commuters differ from the city total");
            Check(modes[(int)TravelMode.Walk]==stats.Walkers&&modes[(int)TravelMode.Car]==stats.Drivers&&
                modes[(int)TravelMode.Taxi]==stats.TaxiRiders&&modes[(int)TravelMode.Bicycle]==stats.Cyclists&&
                modes[(int)TravelMode.Bus]+modes[(int)TravelMode.Metro]+modes[(int)TravelMode.Train]==stats.TransitRiders,
                "travel modes differ from the city statistics");
        }

        // Zone times against each resident's own minutes, for the way they
        // really travel. Habit and taste may differ, elapsed time may not.
        static void Rules(CitySim sim,int slack,bool oneService=true){
            var rules=sim.TripRules;
            long real=0,zone=0;
            int compared=0,seen=0;
            for(int i=0;i<sim.Stats.Population;i++){
                sim.TryScheduled(i,out var c,out _);
                int work=c.Work>=0?c.Work:c.School;
                if(work<0||c.RegionalJob!=0||c.ClinicAddress>0||c.RecoveryDay)continue;
                int blocks=rules.Blocks(c.Home,work);
                float minutes=c.Travel==TravelMode.Walk?math.min(75,rules.Walk(c.Home,blocks)):
                    c.Travel==TravelMode.Bicycle?TripTimes.Cycle(blocks):
                    c.Travel==TravelMode.Car?rules.Car(c.Home,work,blocks,c.StartMinute,c.EndMinute):
                    c.UsesTransit?rules.Transit(c.Home,work,blocks,out _):c.Commute;
                // Zones take the fastest service. A resident may prefer another,
                // but must never beat it.
                float off=minutes-c.Commute;
                Check(off<=(c.UsesTransit?slack:0)&&(c.UsesTransit&&!oneService||off>=(c.UsesTransit?-slack:0)),
                    $"{c.Travel} takes {c.Commute} min for a resident and {minutes} in the zone rules");
                seen|=1<<(int)c.Travel;
                var t=Travel(sim,c.Home,work);
                int typical=c.Travel==TravelMode.Bicycle?t.Cycle:c.MotorTrip?t.Car:c.UsesTransit?t.Transit:0;
                if(typical==0)continue;
                compared++;real+=c.Commute;zone+=typical;
            }
            Check((seen&1<<(int)TravelMode.Car)!=0&&(seen&1<<(int)TravelMode.Walk)!=0,"no drivers or walkers to compare");
            Check(compared>500&&math.abs(zone-real)*100<=real*12,$"zone times average {zone/(float)compared:F1} min against {real/(float)compared:F1}");
        }

        public static void Run(){
            Check(TripTimes.BusWait(0)==2&&TripTimes.BusWait(13)==7,"headway must set expected bus wait");
            Check(TripTimes.QueueCost(3*TripTimes.Unit)==30&&TripTimes.QueueCost(0)==0,"seat queue cost units");
            Check(TripTimes.RoadMinutes(60,4*TripTimes.Unit,2*TripTimes.Unit)==3,"endpoint congestion weighting");
            int home=Lot(12),work=Lot(82);
            List<string> first;
            using(var sim=Town(false)){
                Totals(sim);Rules(sim,0);
                int far=(Other+1)*N+4;
                Check(sim.ZoneFor(far)>=0&&sim.ZoneMinutes(sim.ZoneFor(home),sim.ZoneFor(far))==0&&
                    sim.ZoneMinutes(sim.ZoneFor(far),sim.ZoneFor(home))==0,"separate towns have a travel time");
                var t=Travel(sim,home,work);
                // Hiring can fill the nearer shops first. Reconstruct all
                // occupied zone pairs from workers, independently of the map
                // lists, including their inbound and outbound directions.
                var pairs=new Dictionary<(int from,int to),int>();
                var lots=new Dictionary<int,int>();
                for(int i=0;i<sim.Stats.Population;i++){
                    sim.TryScheduled(i,out var c,out _);
                    if(!c.HasJob||c.Work<0)continue;
                    int from=sim.ZoneFor(c.Home),to=sim.ZoneFor(c.Work);
                    lots[from]=c.Home;lots[to]=c.Work;
                    pairs.TryGetValue((from,to),out int prior);
                    pairs[(from,to)]=prior+1;
                }
                Check(pairs.Count>0,"no employment flows to check");
                var places=new List<KeyValuePair<int,int>>();
                for(int direction=0;direction<2;direction++){
                    bool arriving=direction==1;
                    int listed=0;
                    foreach(var lot in lots){
                        int all=sim.Commuters(lot.Value,arriving,places,out var ways),count=0;
                        foreach(var item in places){
                            var pair=arriving?(item.Key,lot.Key):(lot.Key,item.Key);
                            Check(pairs.TryGetValue(pair,out int expected)&&expected==item.Value,
                                $"incorrect commuter count for {pair}");
                            count+=item.Value;
                        }
                        Check(count==all&&(all==0||math.csum(ways)>0),"the commute list does not add up");
                        listed+=count;
                    }
                    Check(listed==sim.Stats.Employed,"commute list omitted workers");
                }
                Check(t.Walk>t.Car&&t.Car>0&&t.Transit==0&&t.Served==0&&t.Fare==0,"a town without transit offers a service");
            }
            using(var slow=Town(true,1))
            using(var fast=Town(true,8)){
                Totals(slow);Totals(fast);Rules(slow,2);
                var a=Travel(slow,home,work);var b=Travel(fast,home,work);
                Check(a.Transit>0&&a.Served==4&&a.Fare==100,$"the bus line is missing from the zone times: {a.Transit} min, {a.Served} served, fare {a.Fare}, headway {slow.ServiceHeadway(0)}");
                Check(b.Transit<a.Transit&&b.Car==a.Car,"more buses did not shorten the trip");
            }
            Metro(home,work);
            using(var sim=Corridor(true))
            using(var metro=Line(sim)){
                sim.Refresh();sim.Step();Totals(sim);Rules(sim,2,false);
                Check(sim.Stats.BusRiders>0&&sim.Stats.MetroRiders>0,"nobody chooses between the bus and the metro");
            }
            Crowding(home,work);
            Reload();
            using(var sim=Town(true)){for(int i=0;i<4;i++)sim.Step();first=Record(sim);}
            using(var sim=Town(true)){for(int i=0;i<4;i++)sim.Step();Same(first,Record(sim),"two runs of the same town differ");}
            Debug.Log("Zone trip checks passed.");
        }

        internal static MetroNetwork Line(CitySim sim)=>new(sim,null,false,
            new[]{new MetroLine{stops=new[]{Street*N+12,Street*N+48,Street*N+82}}});

        // A faster line shortens the affected pairs and commuters move to it.
        static void Metro(int home,int work){
            using var sim=Corridor(false);
            int before=0,after=0,drive=sim.ZoneMinutes(sim.ZoneFor(home),sim.ZoneFor(work)),near=sim.ZoneMinutes(sim.ZoneFor(home),sim.ZoneFor(home));
            int Riders(){
                int n=0;
                for(int i=0;i<sim.CommuteRows;i++){
                    var row=sim.CommuteRow(i);
                    for(int j=row.First;j<row.First+row.Count;j++)n+=sim.CommuteFlow(j).By(TravelMode.Metro);
                }
                return n;
            }
            before=Riders();
            using var metro=Line(sim);
            sim.Refresh();
            after=Riders();
            Totals(sim);Rules(sim,1);
            var t=Travel(sim,home,work);
            Check(before==0&&after>200,$"commuters ignore the new line ({before} to {after} of {sim.Stats.Employed})");
            Check(t.Transit>0&&t.Fare==200&&sim.ZoneMinutes(sim.ZoneFor(home),sim.ZoneFor(work))<drive,"the new line did not shorten the zone time");
            Check(sim.ZoneMinutes(sim.ZoneFor(home),sim.ZoneFor(home))==near,"the new line changed a local walk");
        }

        // More riders than seats. The wait must grow in small steps to a steady value.
        static void Crowding(int home,int work){
            using var sim=Crowded();
            bool full=false;
            int start=Travel(sim,home,work).Transit,last=0,aim=0;
            Check(sim.CommuteDelay(0)==0,"a new town starts with a delay");
            for(int day=0;day<30;day++){
                sim.Step();
                var q=sim.ServiceCrowd(0);
                Check(q.Carried<=q.HourlySeats&&(q.Wanted<q.HourlySeats||q.Carried==q.HourlySeats),
                    $"{q.Carried} carried with {q.HourlySeats} seats for {q.Wanted}");
                int now=sim.CommuteDelay(0);
                Check(now>=math.min(last,aim)&&now<=math.max(last,aim)&&(now!=last||last==aim),"the wait overshot or stalled");
                aim=q.Delay;last=now;
                // Riders may give up on a full line, so judge the worst days.
                if(now<TripTimes.Unit)continue;
                full=true;
                Check(Travel(sim,home,work).Transit>=start+now/TripTimes.Unit-1,"a full bus line is as quick as an empty one");
            }
            int eased=0,days=0;
            while(eased!=2779&&++days<40)eased=CrowdJob.Ease(eased,2779);
            Check(eased==2779&&CrowdJob.Ease(eased,2779)==2779,"steady demand never settles");
            Totals(sim);
            Check(full,"the line never filled up");
            sim.SetBusTimings(0,0,0);
            foreach(int stop in Stops)sim.Tiles[Street*N+stop].busMask=0;
            sim.Refresh();
            Check(Travel(sim,home,work).Transit==0,"a closed line still runs");
            sim.Step();
            Check(Travel(sim,home,work).Transit==0&&sim.CommuteDelayNext(0)==0,"a closed line kept its queue");
        }

        static void Reload(){
            using var sim=Crowded();
            for(int i=0;i<5;i++)sim.Step();
            var tiles=(Tile[])sim.Tiles.Clone();
            string json=JsonUtility.ToJson(sim.CaptureState());
            var today=Record(sim,true);
            sim.Refresh();
            Same(today,Record(sim,true),"a refresh changed the day");
            using(var saved=Town(true,1,(Tile[])tiles.Clone(),JsonUtility.FromJson<CityState>(json))){
                Check(saved.CommuteDelay(0)>0,"the delays were not saved");
                Same(today,Record(saved,true),"a reload changed the day");
                for(int i=0;i<3;i++){
                    sim.Step();saved.Step();
                    Same(Record(sim),Record(saved),"a reloaded town took another course on day "+sim.State.Day);
                }
            }
            var old=JsonUtility.FromJson<CityState>(json);
            old.CommuteDelays=null;
            using(var saved=Town(true,1,tiles,old)){
                Check(saved.CommuteDelay(0)==0,"an older save has a delay");
                saved.Step();Totals(saved);
                Check(saved.CommuteDelayNext(0)>0,"an older save never learns about crowding");
            }
        }
    }
}
#endif
