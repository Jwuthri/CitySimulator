#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Haven
{
    // Headless economy benchmark on the Eastbank stress city.
    // ./Tools/mac.sh bench 1000000 32
    // Timings cover the whole synchronous day. A second, separate run of days
    // joins every stage to attribute the cost, which removes job overlap.
    public static class GroupBench
    {
        static int Arg(string name,int fallback){
            var args=Environment.GetCommandLineArgs();
            int at=Array.IndexOf(args,name);
            return at<0?fallback:int.Parse(args[at+1],CultureInfo.InvariantCulture);
        }
        static double At(List<double> sorted,double q)=>sorted[Math.Min(sorted.Count-1,(int)Math.Ceiling(sorted.Count*q)-1)];

        public static void Run(){
            int people=Arg("-people",250000),days=Arg("-days",40);
            Bay.World=0;Bay.Delta=true;
            try{
                long before=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
                var map=DenseScenario.Create(out var lines,out _,people);
                var clock=Stopwatch.StartNew();
                using var sim=new CitySim(map,Grid.N,new CityState{Filters=true});
                using var buses=new BusNetwork(sim,null,false,lines);
                using var metro=new MetroNetwork(sim,null,true);
                sim.Refresh();
                Debug.Log(FormattableString.Invariant($"Group bench open people={sim.Stats.Population} ms={clock.ElapsedMilliseconds} citizen={UnsafeUtility.SizeOf<Citizen>()} household={UnsafeUtility.SizeOf<Household>()} load={LoadAverage()}"));
                Report(sim);
                for(int i=0;i<3;i++)sim.Step();
                var works=new Works(sim);
                var times=new List<double>();var months=new List<double>();
                int collections=GC.CollectionCount(0);
                for(int i=0;i<days;i++){
                    clock.Restart();sim.Step();
                    double ms=clock.Elapsed.TotalMilliseconds;
                    times.Add(ms);if(sim.State.Day%30==1)months.Add(ms);
                    works.Count(sim);
                    if(sim.State.Day%30==0){var c=sim.Stats;Debug.Log($"Group bench month day={sim.State.Day} pop={c.Population} employed={c.Employed} jobless={c.seekingToday} jobs={c.Jobs} commute={c.AverageCommute} income={sim.Market.AverageIncome} phase={sim.State.economy.phase} orders={sim.State.economy.Orders} frozen={sim.State.frozenJobs} held={Held(sim)} {Burnt(sim)} {Firms(sim)} {works.Month(sim)}");}
                }
                times.Sort();
                long bytes=UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()-before;
                Debug.Log(FormattableString.Invariant($"Group bench days people={sim.Stats.Population} n={days} mean={times.Average():F1} median={At(times,.5):F1} p95={At(times,.95):F1} max={times[^1]:F1} settlement={(months.Count==0?0:months.Average()):F1} native={bytes>>20}MiB managed={GC.GetTotalMemory(false)>>20}MiB gc={GC.CollectionCount(0)-collections} load={LoadAverage()}"));
                Report(sim);
                Stages(sim);
            }finally{Bay.Delta=false;MidnightProbe.Stages=false;}
        }

        static string Burnt(CitySim sim){
            int homes=0,firms=0,works=0,beds=0;
            foreach(var t in sim.Tiles){
                beds+=t.condition.guestBeds;
                if(t.condition.damage==0)continue;
                if(t.kind==Kind.Homes)homes++;else firms++;
                if(t.condition.daysLeft>0)works++;
            }
            return $"burntHomes={homes} burntFirms={firms} repairs={works} guestBeds={beds} displaced={sim.State.displacedPeople}";
        }

        static void Stages(CitySim sim){
            var total=new Dictionary<string,double>();
            const int n=8;
            MidnightProbe.Stages=true;
            for(int i=0;i<n;i++){
                MidnightProbe.Begin();sim.Step();
                foreach(var part in MidnightProbe.End().Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                    var pair=part.Split('=');
                    total.TryGetValue(pair[0],out double sum);
                    total[pair[0]]=sum+double.Parse(pair[1],CultureInfo.CurrentCulture);
                }
            }
            MidnightProbe.Stages=false;
            Debug.Log("Group bench stages people="+sim.Stats.Population+" "+string.Join(" ",total.OrderByDescending(p=>p.Value)
                .Select(p=>FormattableString.Invariant($"{p.Key}={p.Value/n:F1}"))));
        }

        static void Report(CitySim sim){
            var s=sim.Stats;
            Returns(sim);
            Debug.Log($"Group bench economy day={sim.State.Day} pop={s.Population} adults={s.Adults} employed={s.Employed} jobless={s.seekingToday} jobs={s.Jobs} car={s.Drivers} bus={s.BusRiders} metro={s.MetroRiders} walk={s.Walkers} bike={s.Cyclists} commute={s.AverageCommute} traffic={s.Traffic} groups={s.Groups.Count} spending={s.Groups.Spending} income={sim.Market.AverageIncome} rent={sim.Market.AverageRent} burden={sim.Market.AverageBurden} net={s.Net} zones={sim.ZoneCount}");
            sim.AuditGrowth();
            Debug.Log($"Group bench digest day={sim.State.Day} moves={sim.State.ParisMoveCount} {sim.Homes.Digest()}");
            Commutes(sim);
        }

        // What another level would earn, for lots whose permit allows one.
        static void Returns(CitySim sim){
            var all=new SortedDictionary<string,List<double>>();
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=sim.Tiles[id];
                if(!Grid.Zoned(t.kind)||t.level==0||t.level>=t.rules.Levels||Viability.Protected(t))continue;
                void Add(string key){if(!all.TryGetValue(key,out var list))all[key]=list=new();list.Add(sim.UpgradeFor(id,sim.DemandAt(id,t.group,t)).Return);}
                Add($"{t.kind}{t.level}");
                if(t.level<t.potential)Add($"able-{t.kind}{t.level}");
            }
            Debug.Log("Group bench returns "+string.Join(" ",all.Select(p=>{p.Value.Sort();
                return FormattableString.Invariant($"{p.Key}={At(p.Value,.1):F0}/{At(p.Value,.5):F0}/{At(p.Value,.9):F0}x{p.Value.Count}");})));
        }

        // Residents' own planned minutes next to the zone table for the same trips.
        static void Commutes(CitySim sim){
            var people=new long[8];var real=new long[8];var zone=new long[8];
            long all=0,hiring=0,commuters=0;var over=new int[4];
            for(int i=0;i<sim.Stats.Population;i++){
                if(!sim.TryScheduled(i,out var c,out _)||c.ClinicAddress>0||c.RecoveryDay)continue;
                int work=c.Work>=0?c.Work:c.School;
                if(work<0||sim.ZoneFor(c.Home)<0||sim.ZoneFor(work)<0)continue;
                var t=sim.ZoneTravel(sim.ZoneFor(c.Home),sim.ZoneFor(work));
                int m=(int)c.Travel,minutes=c.Travel==TravelMode.Walk?t.Walk:c.Travel==TravelMode.Bicycle?t.Cycle:c.MotorTrip?t.Car:t.Transit;
                commuters++;all+=c.Commute;hiring+=sim.ZoneMinutes(sim.ZoneFor(c.Home),sim.ZoneFor(work));
                for(int k=0;k<4;k++)if(c.Work>=0&&c.Commute>60+30*k)over[k]++;
                if(minutes==0)continue;
                people[m]++;real[m]+=c.Commute;zone[m]+=minutes;
            }
            if(commuters==0)return;
            int flows=0;
            for(int i=0;i<sim.CommuteRows;i++)flows+=sim.CommuteRow(i).Count;
            Debug.Log(FormattableString.Invariant($"Group bench commutes day={sim.State.Day} commuters={commuters} flows={flows} mean={all/(double)commuters:F1} zone={hiring/(double)commuters:F1} over60={over[0]} over90={over[1]} over120={over[2]} over150={over[3]} outofreach={sim.Stats.Labor.OutOfReach} open={sim.Stats.Labor.Open} ")+
                string.Join(" ",Enumerable.Range(1,7).Where(m=>people[m]>0).Select(m=>
                    FormattableString.Invariant($"{(TravelMode)m}={people[m]}:{real[m]/(double)people[m]:F1}/{zone[m]/(double)people[m]:F1}"))));
            Debug.Log("Group bench services "+string.Join(" ",Enumerable.Range(0,Passengers.Services).Where(s=>sim.ServiceHeadway(s)>0).Select(s=>{
                var q=sim.ServiceCrowd(s);
                return FormattableString.Invariant($"{ServiceId.Mode(s)}{ServiceId.Line(s)}={q.Wanted}/{q.HourlySeats}+{sim.CommuteDelay(s)/64f:F1}>{q.Delay/64f:F1}");
            }))+FormattableString.Invariant($" road={Enumerable.Range(Passengers.Services,sim.RoadCells).Max(i=>sim.CommuteDelay(i))/64f:F2}s"));
        }

        // Businesses, how many are closed after a bankruptcy, and every
        // bankruptcy so far.
        static string Firms(CitySim sim){
            int firms=0,closed=0,failed=0,empty=0;
            for(int i=0;i<sim.BuildingCount;i++){
                var r=sim.Report(sim.BuildingId(i));
                if(!Catalog.Business(r.Kind))continue;
                firms++;failed+=r.Failures;if(r.Bankrupt)closed++;
                if(sim.Tiles[r.Lot].declineCause==Viability.NoTenant)empty++;
            }
            return $"firms={firms} closed={closed} notenant={empty} failed={failed}";
        }

        static int Held(CitySim sim){
            int sum=0;
            for(int i=0;i<sim.BuildingCount;i++)sum+=sim.Tiles[sim.BuildingId(i)].condition.suspended;
            return sum;
        }

        // Building work since the last monthly line, seen from outside the simulation.
        sealed class Works{
            readonly Dictionary<int,int> last=new();
            // Failures by lot, also across a new building, and the last count seen.
            readonly Dictionary<int,(int all,int seen)> fails=new();
            int starts,upgrades,downgrades;
            internal Works(CitySim sim){Count(sim);starts=upgrades=downgrades=0;}
            internal void Count(CitySim sim){
                for(int i=0;i<sim.BuildingCount;i++){
                    int id=sim.BuildingId(i);var t=sim.Tiles[id];
                    if(!Grid.Zoned(t.kind))continue;
                    last.TryGetValue(id,out var old);
                    if(old==0&&t.level>0)starts++;
                    else if(t.level>old)upgrades++;
                    else if(t.level<old)downgrades++;
                    last[id]=t.level;
                    int now=sim.Report(id).Failures;
                    fails.TryGetValue(id,out var f);
                    if(now!=f.seen)fails[id]=(f.all+Math.Max(0,now-f.seen),now);
                }
            }
            internal string Month(CitySim sim){
                long homes=0,empty=0,posts=0,open=0;
                var pay=new List<double>();var want=new List<double>();var worth=new List<double>();var work=new List<double>();
                var value=new Dictionary<int,(long sum,int lots)>();
                var bare=new SortedDictionary<string,int>(); // Lots without a building, by what they wait for.
                for(int i=0;i<sim.BuildingCount;i++){
                    int id=sim.BuildingId(i);var t=sim.Tiles[id];
                    if(Grid.Zoned(t.kind)&&t.level==0){string why=$"{t.kind}-{sim.WaitingOn(id,out _)}";bare[why]=bare.GetValueOrDefault(why)+1;}
                    if(!Grid.Zoned(t.kind)||t.level==0||sim.ZoneFor(id)<0)continue;
                    value.TryGetValue(sim.ZoneFor(id),out var v);value[sim.ZoneFor(id)]=(v.sum+t.value,v.lots+1);
                }
                foreach(var v in value.Values)worth.Add(v.sum/(double)v.lots);
                for(int z=0;z<sim.ZoneCount;z++){
                    var e=sim.EconomyAt(z);
                    homes+=e.Homes;empty+=e.VacantHomes;posts+=e.Posts;open+=e.Openings;
                    if(e.Residents>=100){pay.Add(e.Wages);want.Add(sim.ShareOfZone(z).Homes.y*100.0/ZoneDemand.Par);work.Add(e.WorkValue);}
                }
                pay.Sort();worth.Sort();want.Sort();work.Sort();
                string Spread(List<double> all)=>all.Count==0?"-":FormattableString.Invariant($"{At(all,.1):F0}/{At(all,.5):F0}/{At(all,.9):F0}");
                string line=FormattableString.Invariant($"starts={starts} upgrades={upgrades} downgrades={downgrades} faillots={fails.Values.Count(f=>f.all>0)} repeat={fails.Values.Count(f=>f.all>1)} emptyhomes={100.0*empty/Math.Max(1,homes):F1}% emptyposts={100.0*open/Math.Max(1,posts):F1}% zoneincome={Spread(pay)} zonevalue={Spread(worth)} homeshare={Spread(want)} zonework={Spread(work)} bare={string.Join(",",bare.Select(b=>b.Key+":"+b.Value))}");
                starts=upgrades=downgrades=0;
                return line;
            }
        }

        static string LoadAverage(){
            try{
                using var p=Process.Start(new ProcessStartInfo("/usr/sbin/sysctl","-n vm.loadavg"){RedirectStandardOutput=true,UseShellExecute=false});
                return p.StandardOutput.ReadToEnd().Trim().Replace(' ','/');
            }catch(Exception){return "unknown";}
        }
    }
}
#endif
