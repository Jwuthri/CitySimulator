#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using UnityEditor;
using UnityEngine;

namespace Haven
{
    // Mode shares with real seat bookings, in the default cities. The scale
    // fixture has no bookings, so it cannot show a full or late service.
    public static partial class CommuteChecks
    {
        const int N=28;

        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Commute check failed. "+message);
        }

        public static void Run()
        {
            ParallelService();
            SlowBus();
            Overload();
            Debug.Log("Commute checks passed. Slow bus, overload, recovery, reload and old saves.");
        }

        // One street with homes at one end, jobs at the other and one bus.
        // Detour moves both stops away from the trip they serve.
        static CitySim Town(int detour)
        {
            var map=new Tile[N*N];
            for(int x=0;x<N;x++)map[10*N+x].kind=Kind.Road;
            map[11*N+2].kind=Kind.Power;
            map[11*N+4].kind=Kind.Water;
            for(int i=0;i<3;i++){
                map[9*N+5+i]=new Tile{kind=Kind.Homes,income=2,level=4,people=108};
                map[9*N+20+i]=new Tile{kind=Kind.Shops,level=5};
            }
            int start=10*N+5-detour,end=10*N+21+detour;
            map[start].busMask=map[end].busMask=1;
            var sim=new CitySim(map,N,new CityState{Day=112,Money=100000000});
            sim.StopOrder[start]=0;sim.StopOrder[end]=1;
            sim.Refresh();
            return sim;
        }

        static void ParallelService(){
            int Trial(bool premium){
                using var sim=Town(0);
                sim.FundEmployers();
                int a=Array.FindIndex(sim.Tiles,t=>t.busMask!=0),b=Array.FindLastIndex(sim.Tiles,t=>t.busMask!=0);
                using var services=new NativeArray<RunInfo>(Passengers.Services,Allocator.TempJob);
                using var calls=new NativeArray<TimetableEntry>(4,Allocator.TempJob);
                using var occupied=new NativeArray<ulong>(2048,Allocator.TempJob);
                using var tickets=new NativeList<Ticket>(1024,Allocator.TempJob);
                for(int j=0;j<2;j++){
                    services.AsSpan()[j]=new RunInfo{fleet=1,seats=j==0?0:60,first=2*j,offset=j*1024,stops=2,visits=2,words=1,period=12,interval=12,loop=true};
                    calls.AsSpan()[2*j]=new TimetableEntry{stop=a,dwell=.5f};
                    calls.AsSpan()[2*j+1]=new TimetableEntry{stop=b,arrival=6,dwell=.5f};
                }
                sim.ReservePassengers(new ReservationJob{services=services,calls=calls,occupied=occupied,tickets=tickets,tariffs=premium?2<<3:0});
                int rerouted=0;
                for(int i=0;i<tickets.Length;i+=2){
                    var t=tickets[i];var r=tickets[i+1];
                    if(t.network!=1)continue;
                    Check(t.seat>=0&&r.seat>=0&&r.network==1&&r.id==t.id&&r.back&&!t.back,"incomplete replacement");
                    rerouted++;
                }
                return rerouted;
            }
            Check(Trial(false)>30&&Trial(true)==0,"equal-fare parallel service");
        }

        static void SlowBus()
        {
            using var direct=Town(0);
            using var detour=Town(4);
            int good=direct.Stats.BusRiders,bad=detour.Stats.BusRiders;
            Debug.Log($"Commute bus riders {good} beside the stop, {bad} with a long walk");
            Check(good>30&&direct.Stats.Drivers>10,"everyone made the same choice");
            Check(bad*8<good,"a slow direct bus beat a faster car");
        }

        // Book the bus with real seat masks. The same day can be booked again.
        static void Book(CitySim sim,int seats)
        {
            sim.FundEmployers();
            int start=Array.FindIndex(sim.Tiles,t=>t.busMask!=0),end=Array.FindLastIndex(sim.Tiles,t=>t.busMask!=0);
            var services=new NativeArray<RunInfo>(Passengers.Services,Allocator.TempJob);
            var calls=new NativeArray<TimetableEntry>(2,Allocator.TempJob);
            var occupied=new NativeArray<ulong>(1024,Allocator.TempJob);
            var tickets=new NativeList<Ticket>(1024,Allocator.TempJob);
            try{
                services[0]=new RunInfo{fleet=1,seats=seats,stops=2,visits=2,words=1,period=12,interval=12,loop=true};
                calls[0]=new TimetableEntry{stop=start,dwell=.5f};
                calls[1]=new TimetableEntry{stop=end,arrival=6,dwell=.5f};
                sim.ReservePassengers(new ReservationJob{services=services,calls=calls,occupied=occupied,tickets=tickets});
            }finally{tickets.Dispose();occupied.Dispose();calls.Dispose();services.Dispose();}
        }

        static CitySim Reload(CitySim sim,bool old=false)
        {
            string json=JsonUtility.ToJson(sim.CaptureState());
            if(old){
                int before=json.Length;
                json=Regex.Replace(json,",\"(Trips|Trouble)\":-?[0-9]+","");
                Check(json.Length<before,"the save has no commute memory to remove");
            }
            var copy=new CitySim((Tile[])sim.Tiles.Clone(),N,JsonUtility.FromJson<CityState>(json));
            Array.Copy(sim.StopOrder,copy.StopOrder,sim.StopOrder.Length);
            copy.Refresh();
            return copy;
        }

        static void Same(CitySim a,CitySim b,string stage)
        {
            Check(a.Stats.Equals(b.Stats),stage+" changed the city totals");
            for(int i=0;i<a.Stats.Population;i++){
                a.TryScheduled(i,out var p,out _);b.TryScheduled(i,out var q,out _);
                Check(new CitizenRecord(p).Equals(new CitizenRecord(q))&&p.Travel==q.Travel&&p.Commute==q.Commute&&
                    p.Line==q.Line&&p.OutMinutes==q.OutMinutes&&p.HomeMinutes==q.HomeMinutes,stage+" changed a resident's trip");
            }
        }

        static void Overload()
        {
            const int few=2,many=60;
            using var sim=Town(0);
            using var control=Town(0); // The same town with room for everyone.
            var riders=new List<int>();
            var normal=new List<int>();
            var habits=new Dictionary<int,int>();
            var switches=new Dictionary<int,int>();
            string note=null;
            void Day(int seats){
                sim.Step();Book(sim,seats);
                riders.Add(sim.Stats.BusRiders);
                control.Step();Book(control,many);
                normal.Add(control.Stats.BusRiders);
                for(int i=0;i<sim.Stats.Population;i++){
                    sim.TryScheduled(i,out var c,out _);
                    if(c.Memory.Notice==30){
                        switches[c.Id]=switches.TryGetValue(c.Id,out int n)?n+1:1;
                        if(c.Memory.Reason==TripTrouble.LeftBehind&&c.Memory.Count>=3)note=Mayor.CommuteNote(c);
                    }
                }
            }
            for(int i=0;i<5;i++)Day(many);
            int before=riders[4];
            for(int i=0;i<12;i++)Day(few);

            // The middle of a change, with grudges, notices and a bad day.
            Book(sim,few);
            var full=sim.CaptureState();
            sim.Refresh();Book(sim,few);sim.Refresh();Book(sim,few);
            var again=sim.CaptureState();
            for(int i=0;i<full.Citizens.Length;i++)
                Check(full.Citizens[i].Equals(again.Citizens[i]),"a refresh counted the same trip twice");
            int workers=JobsUtility.JobWorkerCount;
            using(var replay=Reload(sim))
            using(var older=Reload(sim,true)){
                Book(replay,few);
                Same(sim,replay,"Reload");
                for(int i=0;i<10;i++){
                    Day(few);
                    try{JobsUtility.JobWorkerCount=0;replay.Step();}
                    finally{JobsUtility.JobWorkerCount=workers;}
                    Book(replay,few);
                    Same(sim,replay,"Reload after "+(i+1)+" days");
                }
                older.TryScheduled(0,out var person,out _);
                Check(person.Memory.Low==0&&person.Memory.High==0&&older.Stats.Population==full.Citizens.Length,"an old save did not load");
                older.Step();Book(older,few);
                Check(older.Stats.BusRiders>0,"an old save lost its riders");
            }

            for(int i=0;i<20;i++)Day(few);
            var late=riders.GetRange(riders.Count-15,15);late.Sort();
            int low=late[7];
            int busy=0,often=0;foreach(int n in switches.Values){busy=Math.Max(busy,n);if(n>2)often++;}
            Debug.Log($"Commute overload riders {string.Join(" ",riders)}. {switches.Count} residents switched, {often} more than twice, at most {busy} times. {note}");
            Check(low<before*3/4&&riders[5]>=before*9/10,"riders did not leave a full line over several days");
            Check(late[14]-late[0]<=Math.Max(6,before/6),"riders swung back and forth");
            // Leave, try again once the grudge fades, leave again. No more
            // than that in five weeks, and most do not even try.
            Check(busy<=3&&often*4<=switches.Count,"residents kept changing routine");
            Check(note!=null&&note.StartsWith("Switched to ")&&note.EndsWith(" full departures"),"no plain reason");
            for(int i=0;i<60;i++)Day(many);
            Debug.Log($"Commute recovery riders {string.Join(" ",riders.GetRange(riders.Count-60,60))}, never full {string.Join(" ",normal.GetRange(riders.Count-60,60))}");
            // About a fifth keep their new routine. Nobody holds a grudge any
            // more, but the bus is not better by a clear margin for them.
            Check(riders[riders.Count-1]>=normal[riders.Count-1]*3/4,"riders did not return after the service improved");
            for(int i=0;i<sim.Stats.Population;i++){
                sim.TryScheduled(i,out var c,out _);
                Check(!c.Memory.Affected,"a resident never forgave a service that improved");
            }
        }

        [MenuItem("Tidehaven/Report commuting")]
        public static void Report()
        {
            // -commuteCity 5 -commuteDays 30 surveys one mapped city.
            var args=Environment.GetCommandLineArgs();
            int Option(string name,int normal){
                int i=Array.IndexOf(args,name);
                return i>=0&&i+1<args.Length&&int.TryParse(args[i+1],out int value)?value:normal;
            }
            int world=Option("-commuteCity",0);
            try{Survey(world==0?"Port Azure":"region "+world,world,Option("-commuteDays",60));}
            finally{Bay.World=0;RealRegion.Current=null;}
            Debug.Log("Commute report finished");
        }

        static void Survey(string name,int world,int days)
        {
            Bay.World=world;Bay.Delta=false;
            RealRegion.Current=world==0?null:new RealRegion(world);
            bool local=!RealRegion.Active;
            using var sim=new CitySim(Bay.Generate(true),Grid.N);
            using var buses=new BusNetwork(sim,null,true,RealRegion.Current?.Buses());
            using var metro=new MetroNetwork(sim,null,local);
            using var rail=new RailNetwork(sim,null,!local);
            sim.Refresh();
            using var seats=new Passengers(sim,buses,metro,rail);
            seats.Plan(0);
            Share(name,sim,seats,0);
            var step=new List<double>();
            var clock=new System.Diagnostics.Stopwatch();
            for(int day=1;day<=days;day++){
                clock.Restart();
                sim.Step();
                step.Add(clock.Elapsed.TotalMilliseconds);
                seats.Plan(0);
                if(day==1||day%10==0)Share(name,sim,seats,step[step.Count-1]);
            }
            step.Sort();
            Debug.Log(FormattableString.Invariant($"Commute {name} median step {step[step.Count/2]:F1} ms of {days} days"));
        }

        static void Share(string name,CitySim sim,Passengers seats,double ms)
        {
            // Yesterday's plan holds this day's experiences and reasons.
            int people=0,strained=0,switched=0;
            var trouble=new int[7];
            for(int i=0;i<sim.Stats.Population;i++){
                if(!sim.TryScheduled(i,out var c,out _))continue;
                if(c.Memory.Habit==0)continue;
                people++;
                trouble[(int)c.Memory.Cause]++;
                if(c.Memory.Affected)strained++;
                if(c.Memory.Notice==30)switched++;
            }
            Debug.Log($"Commute {name} day {sim.State.Day}: {people} routines, left behind {trouble[1]} packed {trouble[2]} wait {trouble[3]} slow {trouble[4]}, {strained} with a grudge, {switched} switched today");
            var s=sim.Stats;
            float n=Math.Max(1,s.Walkers+s.Drivers+s.Cyclists+s.TaxiRiders+s.TransitRiders)/100f;
            Debug.Log(FormattableString.Invariant($"Commute {name} day {sim.State.Day}: {s.Population} residents, walk {s.Walkers/n:F1} car {s.Drivers/n:F1} bike {s.Cyclists/n:F1} taxi {s.TaxiRiders/n:F1} transit {s.TransitRiders/n:F1} %. Boardings bus {s.BusRiders} metro {s.MetroRiders} train {s.TrainRiders}, transfers {s.TransferRiders}. Mean {s.AverageCommute} min, traffic {s.Traffic}, unseated legs {seats.Unassigned} of {seats.Count}, {ms:F1} ms."));
        }
    }

    public sealed partial class CitySim
    {
        // Three shops cannot pay a whole town's workers. A closure or a raise
        // would move them to a new address, where trip memories start afresh.
        internal void FundEmployers()
        {
            for(int i=0;i<BuildingCount;i++){
                if(!reports.TryGetValue(BuildingId(i),out var r))continue;
                r.Capital=1000000;r.ManualTerms=true;
                reports[r.Lot]=r;
            }
        }
    }
}
#endif
