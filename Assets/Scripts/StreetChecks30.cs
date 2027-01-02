#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Haven {
    public static partial class StreetChecks23 {
        public static void Metrics30(){
            Guard26();
            var story=new List<NeighborhoodPoint>{new(){day=30},new(){day=3300},new(){day=3600},new(){day=3630}};
            Check(CitySim.ComparisonStart(story,3,3600)==0&&CitySim.ComparisonStart(story,3,360)==1&&CitySim.ComparisonStart(story,3,30)==2,"215 actual closes");
            var a=new EmployerClose{lot=6,sector=Kind.Shops,home=7,staff=5,posts=8};
            var b=a;b.staff=b.posts=0;b.closed=true;
            var drop=new PayrollChange{before=a,after=b,day=90,zone=1};
            var w=new WorkClose();drop.Count(ref w);
            Check(drop.Reason=="Closed"&&w.lost==5&&w.cut==8,"216 closure");
            var grow=a;grow.posts+=2;grow.staff++;
            var gain=new PayrollChange{before=a,after=grow};
            gain.Count(ref w);
            Check(gain.Reason=="Expanded"&&w.gained-w.lost==-4&&w.added-w.cut==-6,"216 gains and losses");
            var successor=a;successor.since=2;
            var change=new PayrollChange{before=a,after=successor};
            change.Count(ref w);
            Check(change.Replaced&&w.lost==10&&w.gained==6&&!a.Same(successor),"216 reused address");
            var mixed=EmployerClose.At(7,new Tile{kind=Kind.Homes,design=4},new Operations{Home=8,Crew=new Workforce{Hired=1,Positions=2}});
            Check(mixed.sector==Kind.Shops&&mixed.market==0&&mixed.staff==1,"217 mixed storefront counted once");
            w.Wages(new EarningsHistory{months=3,first=2000,second=5000,last=2500});
            w.Wages(new EarningsHistory{months=3,first=1800,second=7000,last=7200});
            w.Wages(new EarningsHistory{months=3,first=4800,second=6200,last=6300});
            w.Wages(new EarningsHistory{months=3,first=6400,second=3300,last=3000});
            w.Wages(new EarningsHistory{months=2,first=2100,second=3300,last=6300});
            Check(w.Eligible==4&&w.down==1&&w.middleHigh==1&&w.lowHigh==1&&w.lowMiddle==0,"219 sustained moves only");
            var state=new CityState{Displacements=new[]{new Displacement{day=30,zone=1,left=1},
                new Displacement{day=60,zone=1,moved=1},new Displacement{day=90,zone=1,evicted=1},new Displacement{day=90,zone=2,left=1}}};
            var d=Mayor.DisplacedBetween(state,1,30,90);
            Check(d.moved==1&&d.evicted==1&&d.left==0,"220 open start, inclusive end");
            state.Neighborhoods=story.ToArray();
            state.WorkHistory=new WorkRecord{day=90,first=30};state.WorkHistory.changes.Add(drop);
            state.WorkHistory.firms.Add(a.lot,a);state.WorkHistory.households.Add(17,(1,3));
            CitySim.PackNeighborhoods(state);
            var copy=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(state));
            CitySim.UnpackNeighborhoods(copy);
            Check(copy.WorkHistory.changes[0].Reason=="Closed"&&copy.WorkHistory.households[17].months==3&&
                copy.WorkHistory.firms[6].Same(a),"222 job record reload");
        }
        public static void Phase30(){
            Guard26();
            string folder=Environment.GetEnvironmentVariable("TIDE30");
            Metrics30();
            NeighborhoodChecks.Run();
            Debug.Log("Phase30 comparison and save checks passed");
            var old=Bay.Generated;
            var host=new GameObject("Inactive neighborhood replay");
            host.SetActive(false);
            try{
                var mayor=host.AddComponent<Mayor>();
                var baseline=File.ReadAllLines(Path.Combine(folder,"..","Block29","decade.csv"));
                var annual=Path.Combine(folder,"decade.csv");
                using(var log=File.CreateText(annual))
                using(var months=File.CreateText(Path.Combine(folder,"months.csv")))
                using(var decisions=File.CreateText(Path.Combine(folder,"decisions.csv"))){
                    log.WriteLine(baseline[0]);
                    months.WriteLine("layout,day,staff,posts,closed,residentsEmployed,burdened,insecure,arrivals,departures,changes");
                    decisions.WriteLine("layout,choice,after,day,staff,posts,residentsEmployed,burdened,displaced,cash,sourceStaff,targetStaff");
                    log.AutoFlush=months.AutoFlush=decisions.AutoFlush=true;
                    LaborChecks.Transfer30(decisions);
                    Debug.Log("Phase30 boundary transfer passed");
                    foreach(bool homes in new[]{false,true})mayor.Replay30(homes,log,months,decisions);
                }
                var rows=File.ReadAllLines(annual);
                Check(rows.Length==23&&rows.SequenceEqual(baseline),"222 matched all 22 archived annual closes");
                Debug.Log("Phase30 replay passed");
            }finally{Bay.Generated=old;UnityEngine.Object.DestroyImmediate(host);}
        }
        internal static void Sample30(StreamWriter file,string layout,string choice,int age,CitySim town,int zone,int source,int target){
            Check(town.Neighborhood(zone,out var p)&&p.work.known,"222 recorded branch");
            int Staff(int id)=>id<0?-1:town.Report(id).Crew.Hired;
            file.WriteLine($"{layout},{choice},{age},{p.day},{p.staff},{p.posts},{p.work.Employed},{p.burdened},{town.DisplacedFrom(zone,age).Total},{town.State.Money},{Staff(source)},{Staff(target)}");
        }
    }

    public sealed partial class Mayor {
        internal void Replay30(bool homes,StreamWriter log,StreamWriter months,StreamWriter decisions){
            string layout=homes?"homes":"mixed";
            string save=null;
            int decline=0,area=0;
            NeighborhoodPoint last=default;
            void Close(CitySim town,int zone){
                area=zone;
                int day=town.State.Day;
                Verify26(town.Neighborhood(zone,out var p)&&p.work.known,"222 close "+day);
                var w=p.work;
                var record=town.State.WorkHistory;
                var events=record.changes.Where(e=>e.zone==zone&&e.day==day).ToList();
                Verify26(record.first>=day-720&&record.changes.All(e=>e.day>record.first),"222 address retention");
                if(last.day>0){
                    Verify26(w.linked&&p.staff-last.staff==w.gained-w.lost&&p.posts-last.posts==w.added-w.cut&&
                        events.Sum(e=>e.Staff)==p.staff-last.staff&&events.Sum(e=>e.Posts)==p.posts-last.posts,"222 reconciliation "+day);
                    if(decline==0&&p.staff<last.staff)decline=day;
                }
                string notes=string.Join(" | ",events.Select(e=>$"{e.Lot} {e.Reason} {e.Staff:+0;-0;0}/{e.Posts:+0;-0;0}"));
                months.WriteLine($"{layout},{day},{p.staff},{p.posts},{p.closed},{w.Employed},{p.burdened},{p.insecure},{w.arrivals},{w.departures},{notes}");
                if(decline==0){
                    var snap=new FoundSave26{state=town.CaptureState(),land=new Landscape{version=1,seed=182,layout=3}};
                    for(int i=0;i<tiles.Length;i++)if(tiles[i].kind!=Kind.Empty){
                        snap.ids.Add(i);snap.changed.Add(tiles[i]);
                    }
                    save=JsonUtility.ToJson(snap);
                }
                if(day==3630){
                    var state=town.CaptureState();
                    int bytes=state.NeighborhoodLog.Length;
                    if(homes)Verify26(p.staff==19&&p.posts==19&&events.Any(e=>e.Reason=="Closed"&&e.Staff==-3&&e.Posts==-4),"215 closure and remaining posts");
                    var legacy=new CityState{NeighborhoodLog=CitySim.EncodeNeighborhoods(state,1)};
                    int priorBytes=legacy.NeighborhoodLog.Length;
                    CitySim.UnpackNeighborhoods(legacy);
                    Verify26(legacy.WorkHistory==null&&!legacy.Neighborhoods[^1].work.known&&
                        legacy.Neighborhoods[^1].staff==state.Neighborhoods[^1].staff,"222 legacy totals");
                    double ms=town.WorkTicks*1000.0/System.Diagnostics.Stopwatch.Frequency/122;
                    Debug.Log($"Phase30 {layout} first staff decline {decline}, month history {ms:F3} ms avg, encoded history {bytes} bytes vs v1 {priorBytes}");
                }
                last=p;
            }
            Observe29(homes,log,Close);
            Verify26(decline>0&&save!=null,"222 need a pre-decline save");
            int worker=-1,source=-1,target=-1;
            string expected=null;
            foreach(string choice in new[]{"wait","reload","hire"}){
                var snap=JsonUtility.FromJson<FoundSave26>(save);
                Bay.Generated=new GeneratedMap(snap.land);
                var map=Bay.Generated.tiles;
                for(int i=0;i<snap.ids.Count;i++)map[snap.ids[i]]=snap.changed[i];
                string packed=snap.state.NeighborhoodLog;
                using var town=new CitySim(map,Grid.N,snap.state);
                Verify26(town.CaptureState().NeighborhoodLog==packed,"222 saved comparisons restored");
                sim=town;earth=EarthField.For(tiles);
                using var tube=new MetroNetwork(town,null,false);metro=tube;
                using var trains=new RailNetwork(town,null,false);rail=trains;
                Verify26(wallet.Day==decline-30&&town.State.WorkHistory.day==wallet.Day,"222 pre-decline reload");
                if(choice=="wait"){
                    var pool=new List<Citizen>();
                    foreach(bool transfers in new[]{false,true}){
                        foreach(int lot in town.State.WorkHistory.firms.Keys.OrderBy(id=>id)){
                            if(town.NeighborhoodOf(lot)!=area)continue;
                            town.Candidates(lot,transfers,pool);
                            if(pool.Count==0)continue;
                            worker=pool[0].Id;source=pool[0].Work;target=lot;break;
                        }
                        if(worker>0)break;
                    }
                    Debug.Log($"Phase30 {layout} day {wallet.Day} proposed worker {worker}, source {source}, target {target}");
                }
                if(choice=="hire"){
                    if(worker<0){Debug.Log("Phase30 no eligible hire. Using controlled transfer.");break;}
                    Verify26(town.Recruit(target,worker,source),"222 eligibility changed");
                }
                for(int age=1;age<=360;age++){
                    town.Step();
                    if(age==30||age==90||age==360)StreetChecks23.Sample30(decisions,layout,choice,age,town,area,source,target);
                }
                string result=town.CaptureState().NeighborhoodLog;
                if(choice=="wait")expected=result;
                if(choice=="reload")Verify26(result==expected,"222 reload diverged");
            }
        }
    }

    public static partial class LaborChecks {
        internal static void Transfer30(StreamWriter file){
            foreach(bool transfer in new[]{false,true}){
                var map=Street(64);Utilities(map,64,27);
                int h=Put(map,64,27,Kind.Homes,8),school=Put(map,64,29,Kind.School),shop=Put(map,64,33,Kind.Shops);
                using var town=Town(map,64,Adults(h,8),new Operations{Lot=school,Kind=Kind.School,ManualHiring=true},
                    new Operations{Lot=shop,Kind=Kind.Shops,ManualHiring=true});
                Check(town.Recruit(school,1,-1),"222 source");
                int origin=town.NeighborhoodOf(h),destination=town.NeighborhoodOf(shop);
                town.RecordNeighborhoods(0);
                Check(town.Neighborhood(origin,out var before)&&before.work.publicJobs==1&&before.staff==0,"218 public workforce");
                if(transfer){
                    Check(town.Recruit(shop,1,school)&&town.Report(school).Crew.Hired==0&&town.Report(shop).Crew.Hired==1,"222 teacher moved");
                    town.RecordNeighborhoods(0);
                    Check(town.Neighborhood(origin,out var after)&&town.Neighborhood(destination,out var other)&&
                        after.work.Employed==before.work.Employed&&after.work.outbound==1&&after.work.publicJobs==0&&
                        other.work.incoming==1&&other.staff==1,"218 same resident, different neighborhood");
                }
                for(int day=1;day<=360;day++){
                    town.Step();
                    if(day==30||day==90||day==360)
                        StreetChecks23.Sample30(file,"controlled",transfer?"transfer":"wait",day,town,town.NeighborhoodOf(h),school,shop);
                }
            }
        }
    }
}
#endif
