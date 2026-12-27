using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using Timer = System.Diagnostics.Stopwatch;

namespace Haven
{
    // Each process owns its Bay/RealRegion globals and exactly one ECS world.
    // A snapshot is a replayable prefix. Reporting never calls Refresh or advances time.
    public sealed class ResearchWorker : MonoBehaviour
    {
        [Serializable] public class Request {
            public int version, region, blocks;
            public Stage[] stages;
        }
        [Serializable] public class Stage {
            public Change[] changes;
            public int days;
        }
        [Serializable] public class Change {
            public string op;
            public int value, line, index, tile;
        }
        [Serializable] class Frame {
            public int day, money, hospitalDeaths, construction;
            public CityStats stats;
            public int riderWeight, transitLegs, unassignedLegs, boardedLegs, commuters, over60;
            public long waitingSeconds, commuteMinutes;
        }
        [Serializable] class Line {
            public int id, minutes, riders, cost, fleet, seats;
            public int[] stops, trips;
            public bool active;
        }
        [Serializable] class Report {
            public int version=1;
            public string build;
            public List<Frame> history=new List<Frame>();
            public List<Frame> checkpoints=new List<Frame>();
            public Line[] rail=new Line[RailNetwork.LineCount];
            public List<double> stepMs=new List<double>();
            public double setupMs;
        }

        static void Require(bool valid,string message){
            if(!valid)throw new ArgumentException(message);
        }

        void Start(){
            int exit=1;
            try {
                var args=Environment.GetCommandLineArgs();
                int slot=Array.IndexOf(args,"-experiment");
                Require(Application.isBatchMode && slot>=0 && slot+2<args.Length,
                    "Use -batchmode -nographics -experiment request.json result.json");
                var request=JsonUtility.FromJson<Request>(File.ReadAllText(args[slot+1]));
                int probe=Array.IndexOf(args,"-commuters");
                var result=Execute(request,probe<0?null:args[probe+1]);
                File.WriteAllText(args[slot+2],JsonUtility.ToJson(result));
                exit=0;
            } catch(Exception error){
                Debug.LogError("Experiment failed: "+error);
            } finally {
                Application.Quit(exit);
            }
        }

        static Report Execute(Request input,string commuters){
            Require(input.version==1 && input.stages!=null,"Expected v1 scenario");
            Require(input.region==0 || input.region>=5 && input.region<=11,"Unknown map");
            Require(input.blocks>=0 && input.blocks<=1000 && (input.region==0 || input.blocks==0),"Invalid scale fixture");
            var timer=Timer.StartNew();
            var result=new Report{build=Application.buildGUID};
            Bay.World=input.region;
            Bay.Delta=false;
            RealRegion.Current=Bay.World==0?null:new RealRegion(Bay.World);
            var routes=RealRegion.Current?.Buses();
            Tile[] map;
            bool fixture=input.blocks!=0;
            if(fixture){
                int width=Math.Min(input.blocks,40);
                while(input.blocks%width!=0)width--;
                Require(input.blocks/width<=40,"Use a rectangular fixture up to 40 by 40 blocks");
                map=ResearchDistrict.District(width,input.blocks/width,out routes);
            } else map=Bay.Generate(true);

            using var sim=new CitySim(map,N,fixture?new CityState{Filters=true}:null);
            using var buses=new BusNetwork(sim,null,!fixture,routes);
            using var metro=new MetroNetwork(sim,null,!fixture && !RealRegion.Active);
            using var rail=new RailNetwork(sim,null,RealRegion.Active);
            sim.Refresh();
            using var bookings=new Passengers(sim,buses,metro,rail){RailSeats=new int[RailNetwork.LineCount]};
            int construction=0, bookingRevision=0;
            Frame Observe(){
                var frame=new Frame{day=sim.State.Day,stats=sim.Stats,money=sim.State.Money,
                    hospitalDeaths=sim.State.HospitalDeaths,construction=construction,
                    riderWeight=bookings.RiderWeight,transitLegs=bookings.Count,
                    boardedLegs=bookings.Count-bookings.Unassigned,unassignedLegs=bookings.Unassigned};
                for(int i=0;i<bookings.Count;i++){
                    var t=bookings.Get(i);
                    if(t.seat>=0)frame.waitingSeconds+=Mathf.Max(0,Mathf.RoundToInt(60*(t.enter-t.queue)));
                }
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                    if(c.Work<0 && c.School<0 || c.ClinicLot>=0 || c.Absent)continue;
                    frame.commuters++;
                    frame.commuteMinutes+=c.Commute;
                    if(c.Commute>60)frame.over60++;
                }
                return frame;
            }
            bookings.Plan(bookingRevision);
            result.setupMs=timer.Elapsed.TotalMilliseconds;
            result.checkpoints.Add(Observe());
            foreach(var stage in input.stages){
                Require(stage.days>=0 && stage.days<=36500-sim.State.Day && stage.changes!=null,"Invalid stage");
                bool refresh=false;
                foreach(var change in stage.changes){
                    if(change.op=="rider_weight"){
                        Require(change.value>=1 && change.value<=50,"Expected a rider weight in 1..50");
                        bookings.RiderWeight=change.value;
                    }else if(change.op=="rail_seats"){
                        Require((uint)change.line<RailNetwork.LineCount && change.value>=1 && change.value<=3000,
                            "Expected a valid line and 1..3000 places per train");
                        bookings.RailSeats[change.line]=change.value;
                    }else{
                        construction+=Apply(change,sim,rail);
                        refresh=true;
                    }
                }
                if(refresh)sim.Refresh();
                if(stage.changes.Length>0)bookings.Plan(++bookingRevision);
                for(int day=0;day<stage.days;day++){
                    timer.Restart();
                    sim.Step();
                    bookings.Plan(bookingRevision);
                    result.stepMs.Add(timer.Elapsed.TotalMilliseconds);
                    result.history.Add(Observe());
                }
                result.checkpoints.Add(stage.days==0?Observe():result.history[result.history.Count-1]);
            }
            for(int i=0;i<result.rail.Length;i++){
                var line=rail.Lines[i];
                result.rail[i]=new Line{id=i,active=line.Active,minutes=line.minutes,stops=line.stops,
                    seats=bookings.RailSeats[i]>0?bookings.RailSeats[i]:bookings.lines[Passengers.S+i]?.seats??0,
                    riders=sim.RailRiders[i],trips=rail.Trips(i),cost=line.Active?line.Cost:0,fleet=line.Fleet};
            }
            // Optional demand export for the full regional timetable. This is an observation
            // after the last step and never mutates the replay or the player's save.
            if(commuters!=null){
                Require(input.region==5,"Regional trip export expects the Paris map");
                using var writer=new StreamWriter(commuters);
                writer.WriteLine("id,home,destination,start,end,estimate");
                for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                    if(c.Work<0 && c.School<0 || c.ClinicLot>=0 || c.Absent)continue;
                    writer.WriteLine($"{c.Id},{c.Home},{c.Daytime},{c.StartMinute},{c.EndMinute},{c.Commute}");
                }
            }
            var args=Environment.GetCommandLineArgs();
            int search=Array.IndexOf(args,"-city-search");
            if(search>=0)ResearchSearch.Export(sim,args[search+1]);
            return result;
        }

        static int Apply(Change change,CitySim sim,RailNetwork rail){
            var state=sim.State;
            int v=change.value;
            switch(change.op){
                case "tax":
                    Require(v>=0 && v<=20,"Tax outside 0..20");
                    state.Tax=v;return 0;
                case "transit_pass":state.TransitPass=Flag(v);return 0;
                case "outreach":state.Outreach=Flag(v);return 0;
                case "filters":state.Filters=Flag(v);return 0;
                case "housing_aid":state.HousingAid=Flag(v);return 0;
                case "grid_power":
                    Require(state.ImportedGrid && v>=0 && v<=100000000,"Invalid inherited power capacity");
                    state.InheritedPower=v;return 0;
            }
            int id=change.line;
            Require((uint)id<rail.Lines.Length,"Unknown line");
            var line=rail.Lines[id];
            int cost=0;
            switch(change.op){
                case "headway":
                    Require(v>=3 && v<=30 && line.stops.Length>=2,"Expected an existing line and 3..30 minutes");
                    line.minutes=v;break;
                case "pause":
                    Require(line.stops.Length>=2,"Line has no service");
                    line.paused=Flag(v);break;
                case "station":
                    Require(rail.Suitable(change.tile),"Station must be on an unprotected road on dry land");
                    var stops=new List<int>(line.stops);
                    int index=change.index==-1?stops.Count:change.index;
                    Require(index>=0 && index<=stops.Count && stops.Count<RailNetwork.MaxStops,"Invalid insertion or full line");
                    foreach(int stop in stops)
                        Require((Curves.Center(sim.Tiles,stop)-Curves.Center(sim.Tiles,change.tile)).sqrMagnitude>=48*48,
                            "Stations must be at least three tiles apart");
                    int oldLength=line.Metres;
                    stops.Insert(index,change.tile);
                    line.stops=stops.ToArray();
                    rail.Refresh();
                    Require(!line.Broken,"No valid alignment");
                    cost=RailNetwork.BasePrice(id)+Math.Max(0,line.Metres-oldLength)*(id<RailNetwork.Modes?3:5);
                    Require(state.Money>=cost,"Insufficient construction funds");
                    state.Money-=cost;
                    return cost;
                default:throw new ArgumentException("Unknown intervention "+change.op);
            }
            rail.Refresh();
            Require(!line.Broken,"Broken line");
            return cost;
        }

        static bool Flag(int value){
            Require(value==0 || value==1,"Expected 0 or 1");
            return value==1;
        }
    }
}
