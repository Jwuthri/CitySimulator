using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisTransit
    {
        internal CityPulse.Sheet Observations=>observations;
        internal readonly struct Disruption
        {
            internal readonly Vector3 station;
            internal readonly int start,end,pressure;
            internal Disruption(Vector3 point,int departure,CityPulse.Row update){
                station=point;
                start=departure-10;
                end=departure+(update.cancel?30:Min(45,CeilToInt(update.delay/60f)));
                pressure=update.cancel?18:Clamp(update.delay/120,5,12);
            }
        }

        // Match only departures from Paris on the real service date. No weekday
        // substitution outside the installed timetable and no inferred return trip.
        internal void Departures(DateTime day,List<Disruption> result){
            result.Clear();
            if(trains.Count==0||day<first||day>last)return;
            var seen=new HashSet<(int,int)>();
            for(int offset=-1;offset<=1;offset++){
                DateTime service=day.AddDays(offset);
                int bit=(service-epoch).Days;
                if(bit<0||bit>=64||service<first||service>last)continue;
                int date=service.Year*10000+service.Month*100+service.Day;
                long anchor=(long)Anchor(service);
                foreach(var trip in trips){
                    if((trip.days&(1UL<<bit))==0||trip.path.inbound||
                        !trip.path.line.Mainline||trip.path.line.mode==Eurostar)continue;
                    var key=(date,BitConverter.ToInt32(raw,trip.times-8));
                    if(!trains.TryGetValue(key,out var update)||(!update.cancel&&update.delay<600)||!seen.Add(key))continue;
                    long departure=anchor+trip.start-BitConverter.ToUInt16(raw,trip.times-4);
                    int minute=FloorToInt((float)(location.Local(DateTimeOffset.FromUnixTimeSeconds(departure)).DateTime-day).TotalMinutes);
                    var disruption=new Disruption(trip.path.points[0],minute,update);
                    if(disruption.end>0&&disruption.start<1440)result.Add(disruption);
                }
            }
        }
    }

    // A choice model for displaced rail riders only. Never change measured stock
    // or generate a second observed bike movement in the live map.
    internal sealed class ParisBikeChoices
    {
        ParisVelib.Dock[] stations;
        ParisVelib.Snapshot inventory;
        readonly Dictionary<Vector3,List<int>> catchments=new();
        int[] borrowed,returned;
        double now;
        int expired;
        internal bool Read(ParisVelib.Dock[] docks,ParisVelib.Snapshot frame,double clock){
            if(frame!=null&&(clock-frame.time>195||frame.time>clock+30))frame=null;
            bool changed=inventory!=frame||stations!=docks||frame!=null&&expired!=frame.expired;
            if(stations!=docks){
                stations=docks;catchments.Clear();
                borrowed=new int[docks?.Length??0];returned=new int[borrowed.Length];
            }
            inventory=frame;now=clock;expired=frame?.expired??0;
            return changed;
        }
        internal void Reset(){
            if(inventory==null)return;
            Array.Clear(borrowed,0,borrowed.Length);
            Array.Clear(returned,0,returned.Length);
        }
        internal int Take(Vector3 origin,Vector3 goal,int candidates){
            if(inventory==null||candidates<2||(goal-origin).sqrMagnitude<500*500)return 0;
            if(!catchments.TryGetValue(origin,out var nearby)){
                nearby=catchments[origin]=new List<int>();
                for(int i=0;i<stations.Length;i++)
                    if((stations[i].position-origin).sqrMagnitude<=350*350)nearby.Add(i);
            }
            int demand=(candidates+1)/3,taken=0;
            foreach(int i in nearby){
                var source=inventory.rows[i];
                if(!source.Open||source.Total<=borrowed[i]||!inventory.Fresh(i,now))continue;
                foreach(var option in stations[i].routes){
                    int j=option.to;
                    if(i==j||(stations[j].position-goal).sqrMagnitude>350*350)continue;
                    var destination=inventory.rows[j];
                    if(!destination.Accepts||destination.free<=returned[j]||!inventory.Fresh(j,now))continue;
                    int n=Min(demand-taken,Min(source.Total-borrowed[i],destination.free-returned[j]));
                    borrowed[i]+=n;returned[j]+=n;taken+=n;
                    if(taken==demand)return taken;
                    if(borrowed[i]>=source.Total)break;
                }
            }
            return taken;
        }
    }

    internal sealed partial class ParisMobility
    {
        readonly ParisBikeChoices bikeChoices=new();
        readonly List<ParisTransit.Disruption> disruptions=new();
        CityPulse.Sheet railSheet;
        DateTime railDay;
        internal int AffectedTrains,BikeSwitches;
        internal void ReadTravel(ParisFeeds data,ParisTransit trains,ParisVelib bikes){
            bool current=data!=null&&!off&&!historical&&scenario==null&&!data.Replay&&date==data.local.Date;
            var sheet=current?trains?.Observations:null;
            if(railSheet!=sheet||railDay!=date){
                railDay=date;railSheet=sheet;
                if(sheet==null)disruptions.Clear();
                else trains.Departures(date,disruptions);
                minute=-1;
            }
            var stock=current&&bikes!=null&&!bikes.Historical&&!bikes.replay?bikes.live:null;
            if(bikeChoices.Read(bikes?.stations,stock,data?.now??0))minute=-1;
        }
        void StationPressure(int now){
            AffectedTrains=0;
            foreach(var train in disruptions){
                if(now<train.start||now>=train.end)continue;
                AffectedTrains++;
                Add(train.station,380,train.pressure,0,pickupTraffic);
                hotspots.Add((train.station,train.pressure,train.pressure));
            }
        }
    }
}
