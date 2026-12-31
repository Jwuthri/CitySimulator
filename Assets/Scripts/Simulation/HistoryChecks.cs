#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Haven
{
    // Unity -batchmode -quit -projectPath . -executeMethod Haven.HistoryChecks.Run
    public static class HistoryChecks
    {
        const int n=64;
        static void Check(bool ok,string detail){
            if(!ok)throw new InvalidOperationException("History check failed. "+detail);
        }
        // What a player would notice, compared field by field and not by hash.
        static string Seen(in Tile t)=>t.kind==Kind.Empty?"":t.lotParent!=0?$"{t.kind} of {t.lotParent}":
            $"{t.kind} {t.level} {t.design} {t.income} {t.build>0} {t.mapped} {t.lotWidth}x{t.lotDepth} {t.west},{t.south} {t.layout} {t.turns} {t.quality} {t.finish} {t.facade} {t.packStyle} "+
            $"{t.rules.minFloors} {t.rules.maxFloors} {t.rules.building} {t.rules.parking} {t.rules.bands} {t.wings.a} {t.wings.b} {t.wings.c} {t.wings.d} {t.wings.e} {t.wings.f} "+
            $"{t.wings.site.floors} {t.wings.site.rows0} {t.wings.site.rows1} {t.wings.site.rows2} {t.wings.site.rows3} {t.wings.site.planting} {t.wings.site.species} {t.wings.site.parkingAngle} "+
            $"{t.shellPlate} {t.garageArea} {t.blockForm} {t.retainShell} {t.decks} {t.lanes} {t.corridor} {t.junction} {t.noTurns} {t.roundabout} {t.ringSize} {t.slip} {t.furniture} {t.metroStop} "+
            $"{t.curveA} {t.curveB} {t.curveC} {t.curveFrom} {t.curveTo} {t.spanRoot} {t.raised.radius} {t.raised.axis} {t.raised.height} {t.raised.start} {t.raised.end} {t.raised.tunnel} "+
            $"{t.parcel.address} {t.parcel.street} {t.parcel.x} {t.parcel.z} {t.parcel.yaw} {t.parcel.span} {t.parcel.run} {t.parcel.area} {t.homeWalk} {t.loadingMate} {t.benchCut}";
        static byte[] Raw(Tile[] map)=>System.Runtime.InteropServices.MemoryMarshal.AsBytes(map.AsSpan()).ToArray();
        static string Titles(Tile[] map)=>string.Join("\n",ParcelBook.For(map).sites.OrderBy(p=>p.Key).Select(p=>JsonUtility.ToJson(p.Value)));
        static CitySim Reload(CitySim from){
            var tiles=(Tile[])from.Tiles.Clone();
            foreach(var site in ParcelBook.For(from.Tiles).sites.Values)ParcelBook.For(tiles).Add(tiles,site);
            return new CitySim(tiles,from.Tiles.Length==n*n?n:Grid.N,JsonUtility.FromJson<CityState>(JsonUtility.ToJson(from.CaptureState())));
        }
        static void Match(PastCity past,Tile[] real,string titles,int day,List<int> touched){
            past.MoveTo(day,touched);
            for(int i=0;i<real.Length;i++){
                string was=Seen(real[i]),shown=Seen(past.Tiles[i]);
                Check(was==shown,$"Lot {i} on day {day}\nstood {was}\nshown {shown}");
                Check(MapHistory.Look(in real[i],i)==MapHistory.Look(in past.Tiles[i],i),$"Lot {i} on day {day} has another look");
            }
            Check(Titles(past.Tiles)==titles,"Curved sites on day "+day);
        }

        public static void Run(){
            var sim=new CitySim(NewBuildingChecks.Plots(),n,new CityState{Money=50000000});
            CitySim twin=null;
            try{
                var kept=new SortedDictionary<int,Tile[]>();
                Check(sim.Past.Opening==0,"The record opens with the city");
                void Edit(Action<Tile[]> change){change(sim.Tiles);sim.Refresh();kept[sim.State.Day]=(Tile[])sim.Tiles.Clone();}
                const int days=4*360;
                for(int day=1;day<=days;day++){
                    sim.Step();
                    if(day%30==0||day%97<2)kept[day]=(Tile[])sim.Tiles.Clone();
                    if(day==200)Edit(t=>{for(int x=6;x<58;x++)if(t[45*n+x].kind==Kind.Empty)t[45*n+x]=new Tile{kind=Kind.Road};});
                    if(day==260)Edit(t=>{t[46*n+9]=new Tile{kind=Kind.Park};t[46*n+12]=new Tile{kind=Kind.School};});
                    if(day==500)Edit(t=>{for(int x=10;x<20;x++)t[9*n+x]=default;});
                    if(day==600)Edit(t=>{for(int x=10;x<20;x++)t[9*n+x]=new Tile{kind=Kind.Offices};});
                    if(day==700){
                        int home=Array.FindIndex(sim.Tiles,t=>t.kind==Kind.Homes&&t.level>0);
                        sim.Restyle(home,new BuildingStyle{finish=3,bands=2});kept[day]=(Tile[])sim.Tiles.Clone();
                    }
                    // Saving and loading halfway through must not disturb the record.
                    if(day==800){var old=sim;sim=Reload(old);Check(sim.Past.Pack()==old.Past.Pack(),"A reload changes the record");old.Dispose();}
                    // Whoever moved in or had work done today has the same budget after a reload.
                    if(day%97==0)using(var copy=Reload(sim))for(int i=0;i<sim.LedgerCount;i++){
                        Household a=sim.AccountAt(i),b=copy.AccountAt(i);
                        Check(a.Essentials==b.Essentials&&a.Price==b.Price&&a.Stress==b.Stress&&sim.Property(a.Home).Stress==copy.Property(a.Home).Stress,
                            $"Household {i} on day {day}: living costs {a.Essentials} {b.Essentials}, value {a.Price} {b.Price}, stress {a.Stress} {b.Stress}");
                    }
                    // An edit undone the same day leaves no trace.
                    if(day==900){
                        int before=sim.Past.Changes().Length;var was=sim.Tiles[50*n+30];
                        Edit(t=>t[50*n+30]=new Tile{kind=Kind.Park});Edit(t=>t[50*n+30]=was);
                        Check(sim.Past.Changes().Length==before,"An undone edit is on record");
                    }
                }
                Check(kept.Values.Select(m=>m.Sum(t=>t.kind==Kind.Homes?t.level:0)).Distinct().Count()>5,"The town must grow for this check to mean anything");

                twin=Reload(sim);
                string state=JsonUtility.ToJson(sim.CaptureState());var raw=Raw(sim.Tiles);int revision=sim.Revision;
                var past=new PastCity(sim);var touched=new List<int>();
                foreach(var p in kept.Reverse())Match(past,p.Value,"",p.Key,touched);
                foreach(var p in kept)Match(past,p.Value,"",p.Key,touched);
                Match(past,kept[270],"",270,touched);
                int order=0;
                foreach(var p in kept.OrderBy(p=>(p.Key*7919)%1009).Take(20)){Match(past,p.Value,"",p.Key,touched);order++;}
                var different=new List<int>();
                past.MoveTo(days,touched);past.Differences(different);
                Check(different.Count==0&&Raw(past.Tiles).SequenceEqual(raw),"The last day must be the present, bit for bit");
                past.MoveTo(100,touched);
                Check(sim.Revision==revision&&Raw(sim.Tiles).SequenceEqual(raw)&&JsonUtility.ToJson(sim.CaptureState())==state,"Rewinding changed the present");

                // The same save, once from a city that rewound and once from one that never did.
                Check(JsonUtility.ToJson(twin.CaptureState().MapLog)==JsonUtility.ToJson(sim.CaptureState().MapLog),"A save keeps the record");
                var other=new PastCity(twin);
                foreach(int day in new[]{30,210,510,720,1200})Match(other,kept[kept.Keys.Last(k=>k<=day&&kept.ContainsKey(k))],"",kept.Keys.Last(k=>k<=day),touched);
                for(int i=0;i<60;i++){sim.Step();twin.Step();}
                Check(sim.Homes.Digest()==twin.Homes.Digest()&&sim.State.Money==twin.State.Money&&sim.Past.Pack()==twin.Past.Pack(),"The city after a rewind lives on differently");

                var none=twin.CaptureState();none.MapLog=null;
                using(var old=new CitySim((Tile[])twin.Tiles.Clone(),n,none))
                    Check(old.Past.Opening==old.State.Day&&old.Past.Changes().All(c=>c.day==old.State.Day),"An older save starts its record on the day it is loaded");
                string packed=sim.Past.Pack();
                foreach(string bad in new[]{"!",packed[..(packed.Length/2&~3)],Convert.ToBase64String(new byte[64])}){
                    bool refused=false;
                    try{MapHistory.Open(bad,n*n);}catch(Exception e)when(e is InvalidDataException||e is FormatException||e is IOException){refused=true;}
                    Check(refused,"A damaged record was accepted");
                }
                Curved();
                Stories();
                Debug.Log($"History checks passed. {kept.Count} days of {days/360} years rebuilt exactly, {sim.Past.Changes().Length} changes, {sim.Past.Looks} looks, {packed.Length/1024f:F1} KB in the save.");
            }finally{sim.Dispose();twin?.Dispose();}
        }

        // A surveyed lot keeps its outline, and comes back after demolition.
        static void Curved(){
            const int w=Grid.N;
            var map=new Tile[w*w];
            for(int x=40;x<70;x++)map[Grid.Index(x,58)].kind=Kind.Road;
            map[Grid.Index(42,59)].kind=Kind.Power;map[Grid.Index(44,59)].kind=Kind.Water;
            using var sim=new CitySim(map,w,new CityState{Money=50000000});
            sim.Step();
            var p=CurveParcel.Rectangle(new Vector2Int(856,936),Vector2Int.right,Vector2Int.up,40,40,Grid.Index(54,58));
            p.streetLot=false;p.ring[3].x-=1300;
            Check(p.SurveyShape()==null&&Curves.AttachShape(sim.Tiles,p),"Survey the test lot");
            p.Assign(Grid.Index(55,59));
            var book=ParcelBook.For(sim.Tiles);
            book.Add(sim.Tiles,p);sim.Tiles[p.address]=p.Plan(new Tile{kind=Kind.Homes,level=1,design=1,rules=LotRules.Preset(1)});sim.Refresh();
            for(int i=0;i<200;i++)sim.Step();
            var standing=(Tile[])sim.Tiles.Clone();string titles=Titles(sim.Tiles);int day=sim.State.Day;
            sim.Step();book.Remove(p.address);sim.Tiles[p.address]=default;sim.Refresh();sim.Step();
            using var loaded=Reload(sim);
            foreach(var city in new[]{sim,loaded}){
                var past=new PastCity(city);var touched=new List<int>();
                Match(past,standing,titles,day,touched);
                past.MoveTo(0,touched);Check(Titles(past.Tiles)==""&&past.Tiles[p.address].kind==Kind.Empty,"The lot was empty at first");
                Match(past,sim.Tiles,"",sim.State.Day,touched);
            }
        }

        static void Stories(){
            var h=new List<NeighborhoodPoint>();
            for(int m=1;m<=120;m++)h.Add(new NeighborhoodPoint{day=30*m,zone=1,homes=m<6?0:m,people=m<6?0:m<40?10*m:m<60?400+60*(m-40):Math.Max(500,1600-20*(m-60))});
            var found=CitySim.Milestones(h,30);
            string text=string.Join(", ",found.Select(m=>m.day/30+" "+m.title));
            Check(text=="6 First homes, 52 Fastest growth, 60 Most people, 72 Sharpest decline",text);
            Check(CitySim.Milestones(h.GetRange(10,1),330).Count==0,"One record tells no story");
            Check(CitySim.At(h,95,out var at)&&at.day==90&&!CitySim.At(h,29,out _),"The close in force");
        }

        // Far busier than any real city: every day some lots are cleared, others
        // start building and others open or gain a floor, for forty years.
        // Unity ... -executeMethod Haven.HistoryChecks.Churn
        public static void Churn(){
            foreach(int perDay in new[]{3,10,30}){
                const int w=Grid.N;
                var map=new Tile[w*w];var random=new System.Random(7);var past=new MapHistory(map.Length);
                var lots=Enumerable.Range(0,20000).Select(_=>random.Next(map.Length)).Distinct().ToArray();
                Tile Plan(int lot){
                    var t=new Tile{kind=(Kind)new[]{Kind.Homes,Kind.Homes,Kind.Shops,Kind.Offices}[random.Next(4)],level=random.Next(1,6),design=random.Next(4),
                        finish=(byte)random.Next(6),lotWidth=(byte)random.Next(1,3),lotDepth=(byte)random.Next(1,3),rules=LotRules.Preset(random.Next(1,4))};
                    t.wings=t.rules.Layout(1+random.Next(6),t.design,random.Next(2)==0);return t;
                }
                foreach(int lot in lots)map[lot]=Plan(lot);
                past.NoteAll(map,0);
                for(int day=1;day<=40*360;day++)for(int k=0;k<perDay;k++){
                    int lot=lots[random.Next(lots.Length)];
                    if(map[lot].kind==Kind.Empty){map[lot]=Plan(lot);map[lot].build=30;}
                    else if(map[lot].build>0)map[lot].build=0;
                    else if(random.Next(3)==0)map[lot]=default;
                    else map[lot].level=random.Next(1,6);
                    past.Note(map,lot,day);
                }
                var clock=Stopwatch.StartNew();string packed=past.Pack();double pack=clock.Elapsed.TotalMilliseconds;
                clock.Restart();var opened=MapHistory.Open(packed,map.Length);double open=clock.Elapsed.TotalMilliseconds;
                Check(opened.Pack()==packed,"A busy record survives a reload");
                Debug.Log(FormattableString.Invariant($"History measure churn={perDay} a day, buildings={lots.Length}, 40 years: changes={past.Changes().Length} looks={past.Looks} save={packed.Length/1048576f:F2}MB pack={pack:F0}ms open={open:F0}ms"));
            }
            var region=RealRegion.Current;int world=Bay.World;
            try{
                Bay.World=5;RealRegion.Current=new RealRegion(5);
                using var paris=new CitySim(Bay.Generate(true),Grid.N);paris.Refresh();
                Debug.Log(FormattableString.Invariant($"History measure Paris at the start: buildings={paris.BuildingCount} changes={paris.Past.Changes().Length} looks={paris.Past.Looks} save={paris.Past.Pack().Length/1048576f:F2}MB tile={System.Runtime.InteropServices.MemoryMarshal.AsBytes(paris.Tiles.AsSpan(0,1)).Length}B"));
                MidnightProbe.Stages=true;
                for(int i=0;i<3;i++){MidnightProbe.Begin();paris.Step();string all=MidnightProbe.End();
                    Debug.Log("History measure Paris day "+string.Join(" ",all.Split(' ').Where(p=>p.StartsWith("history")||p.StartsWith("moves"))));}
            }finally{MidnightProbe.Stages=false;RealRegion.Current=region;Bay.World=world;}
        }

        // Storage and daily cost of a busy city over forty years. Not part of the suite.
        // Unity ... -executeMethod Haven.HistoryChecks.Measure -people 100000 -years 40
        public static void Measure(){
            var args=Environment.GetCommandLineArgs();
            int Arg(string name,int other){int at=Array.IndexOf(args,name);return at<0?other:int.Parse(args[at+1]);}
            Bay.World=0;Bay.Delta=true;
            try{
                using var sim=new CitySim(DenseScenario.Create(out _,out _,Arg("-people",100000)),Grid.N,new CityState{Money=2000000000,Filters=true});
                sim.Refresh();
                int years=Arg("-years",40);
                Debug.Log($"History measure start people={sim.Stats.Population} changes={sim.Past.Changes().Length} looks={sim.Past.Looks} save={sim.Past.Pack().Length>>10}KB");
                for(int y=1;y<=years;y++){
                    for(int d=0;d<360;d++)sim.Step();
                    var clock=Stopwatch.StartNew();string packed=sim.Past.Pack();double pack=clock.Elapsed.TotalMilliseconds;
                    clock.Restart();for(int i=0;i<20;i++)for(int k=0;k<sim.BuildingCount;k++)sim.Past.Note(sim.Tiles,sim.BuildingId(k),sim.State.Day);
                    double daily=clock.Elapsed.TotalMilliseconds/20;
                    if(y%5==0||y==1)Debug.Log(FormattableString.Invariant($"History measure year={y} people={sim.Stats.Population} buildings={sim.BuildingCount} changes={sim.Past.Changes().Length} looks={sim.Past.Looks} save={packed.Length>>10}KB pack={pack:F0}ms daily={daily:F2}ms"));
                }
                var open=Stopwatch.StartNew();var past=new PastCity(sim);double ms=open.Elapsed.TotalMilliseconds;
                var touched=new List<int>();double worst=0,sum=0;int steps=0;
                for(int day=past.First;day<=past.Last;day+=90,steps++){
                    open.Restart();past.MoveTo(day,touched);
                    if(day>past.First){double t=open.Elapsed.TotalMilliseconds;worst=Math.Max(worst,t);sum+=t;}
                }
                Debug.Log(FormattableString.Invariant($"History measure rewind open={ms:F0}ms steps={steps} of 90 days mean={sum/steps:F1}ms worst={worst:F1}ms"));
            }finally{Bay.Delta=false;}
        }
    }
}
#endif
