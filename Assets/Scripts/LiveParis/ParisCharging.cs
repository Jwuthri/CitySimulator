using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A connector is one id_pdc. Only recently updated, recognized states
    // influence play. The actual drivers, batteries and queues are fictional.
    internal sealed class ParisCharging : ParisLocalLayer
    {
        const string Url="https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel/exports/json?select=id_pdc,statut_pdc,last_updated";
        const float KW=7.2f;
#pragma warning disable 0649 // Populated by JsonUtility.
        [Serializable] sealed class DirectoryData { public int version; public string edition; public Location[] sites; }
        [Serializable] sealed class Location { public string name; public double lat,lon; public string[] ids; }
        [Serializable] sealed class Export { public Row[] rows; }
        [Serializable] sealed class Row { public string id_pdc,statut_pdc,last_updated; }
#pragma warning restore 0649

        sealed class Station
        {
            internal Location place;
            internal int road,free,occupied,blocked,extra;
            internal long newest;
            internal int Known=>free+occupied+blocked;
            internal int Slots=>place.ids.Length+extra-blocked;
            internal int Serving=>Min(Slots-occupied,requests.Count);
            internal int Busy=>Serving+occupied;
            internal int Waiting=>requests.Count-Serving;

            // FIFO battery deficits in Wh. If capacity shrinks the tail pauses
            // and retains both its energy balance and its place in the queue.
            internal readonly List<int> requests=new();
            internal void Advance(int minute,int index,bool reset)
            {
                uint sample=Geo.Hash(unchecked((uint)minute*1664525u+(uint)index*1013904223u));
                int hour=(minute/60)%24;
                int demand=hour<6?30:hour<10?97:hour<16?72:hour<21?110:65;
                int ports=place.ids.Length;
                if(reset){
                    requests.Clear();
                    int initial=(ports*(demand+(int)(sample%61)-25))/100;
                    for(int i=0;i<initial;i++){
                        sample=Geo.Hash(sample+1);
                        requests.Add(120+(int)(sample%16000));
                    }
                    return;
                }
                for(int i=Serving-1;i>=0;i--){
                    requests[i]-=120;
                    if(requests[i]<=0)requests.RemoveAt(i);
                }
                // Demand follows the installed network. Added bays do not
                // generate extra arrivals. Overflow beyond six diverts away.
                if(requests.Count<ports+6&&sample%13000<ports*demand)
                    requests.Add(4000+(int)(Geo.Hash(sample)%20001));
            }
        }

        readonly ParisFeed feed=new("Bélib’");
        readonly List<Station> sites=new();
        readonly HashSet<string> ids=new();
        Dictionary<string,(string state,long time)> reports=new();
        int lastMinute=int.MinValue;
        double checkedAt,applied;
        bool wasOnline,expanded;
        internal float PowerKW;

        internal override void Load(string folder)
        {
            source="Ville de Paris · Bélib’";
            action="Extra EV bays";
            effect="+1 charging bay per site · less queuing";
            daily=80;
            var data=JsonUtility.FromJson<DirectoryData>(File.ReadAllText(Path.Combine(folder,"ParisCharging.json")));
            if(data?.version!=1||data.sites==null)throw new InvalidDataException("Unknown Bélib’ directory");
            edition=data.edition;
            foreach(var place in data.sites){
                var p=ParisGeo.World(place.lat,place.lon);
                if(ParisWorld.Outside(p))continue;
                if(place.ids==null||place.ids.Length==0||string.IsNullOrEmpty(place.name))
                    throw new InvalidDataException("Missing Bélib’ location");
                foreach(string id in place.ids)
                    if(string.IsNullOrEmpty(id)||!ids.Add(id))throw new InvalidDataException("Invalid Bélib’ connector");
                sites.Add(new Station{place=place,road=NearestRoad(p)});
                points.Add(p);
            }
            if(sites.Count==0)throw new InvalidDataException("Empty Bélib’ directory");
        }

        int NearestRoad(Vector3 point)
        {
            int tile=MappedStreets.TileAt(point),road=-1;
            float best=80*80;
            for(int z=tile/Grid.N-5;z<=tile/Grid.N+5;z++)
                for(int x=tile%Grid.N-5;x<=tile%Grid.N+5;x++){
                    if(!Grid.Inside(x,z))continue;
                    var t=city.Tiles[Grid.Index(x,z)];
                    if(t.kind!=Kind.Road||!t.mapped||t.publicPath||t.submergedRoad)continue;
                    float d=(Grid.Pos(x,z)-point).sqrMagnitude;
                    if(d<best){best=d;road=Grid.Index(x,z);}
                }
            return road;
        }

        Action Decode(string raw)
        {
            var rows=JsonUtility.FromJson<Export>("{\"rows\":"+raw+"}").rows;
            if(rows==null||rows.Length<1800||rows.Length>8000)throw new InvalidDataException("Incomplete Bélib’ export");
            var next=new Dictionary<string,(string,long)>();
            int matched=0;
            foreach(var row in rows){
                if(string.IsNullOrEmpty(row.id_pdc)||next.ContainsKey(row.id_pdc))throw new InvalidDataException("Invalid Bélib’ ID");
                long time=DateTimeOffset.TryParse(row.last_updated,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var dt)
                    ?dt.ToUnixTimeSeconds():0;
                next.Add(row.id_pdc,(row.statut_pdc,time));
                if(ids.Contains(row.id_pdc))matched++;
            }
            if(matched<ids.Count*.90)throw new InvalidDataException("Low Bélib’ ID coverage");
            return ()=>reports=next;
        }

        static void Count(Station s,string state,long time,double utc)
        {
            if(time<=0||utc-time>1200||utc-time< -60)return;
            switch(state){
                case "Disponible":s.free++;break;
                case "Occupé (en charge)":s.occupied++;break;
                case "En maintenance":case "Mise en service planifiée":s.blocked++;break;
                default:return;
            }
            s.newest=Math.Max(s.newest,time);
        }

        // Data health is read while play is suspended. Re-evaluate age without
        // advancing drivers or starting another request.
        internal (int recent,int total,long newest,double received,string issue) Coverage(double utc){
            var count=new Station();
            if(feed.last>0&&utc>=feed.last&&utc-feed.last<=900)
                foreach(var id in ids)if(reports.TryGetValue(id,out var r))Count(count,r.state,r.time,utc);
            return (count.Known,ids.Count,count.newest,feed.received,feed.issue);
        }

        internal override void Tick(int minute,double utc,float temperature,float rain,bool online)
        {
            feed.Poll(utc);
            if(online&&utc>0&&feed.Due(utc))feed.Begin(Url,utc,300,Decode);
            if(lastMinute==minute&&policy==expanded&&wasOnline==online&&applied==feed.last&&utc>=checkedAt&&utc-checkedAt<15)return;
            bool reset=lastMinute==int.MinValue||minute<lastMinute||(long)minute-lastMinute>180;
            bool use=online&&feed.last>0&&utc>=feed.last&&utc-feed.last<=900;
            wasOnline=online;expanded=policy;applied=feed.last;checkedAt=utc;
            int total=0,waiting=0,known=0;
            long newest=0;
            pressure.Clear();
            for(int i=0;i<sites.Count;i++){
                var s=sites[i];
                s.extra=policy?1:0;
                s.free=s.occupied=s.blocked=0;
                s.newest=0;
                if(use)foreach(string id in s.place.ids)
                    if(reports.TryGetValue(id,out var r))Count(s,r.state,r.time,utc);
                if(reset)s.Advance(minute,i,true);
                else for(int m=lastMinute;m<minute;m++)s.Advance(m+1,i,false);
                total+=s.Busy;waiting+=s.Waiting;known+=s.Known;
                newest=Math.Max(newest,s.newest);
                if(s.Waiting==0||s.road<0||city.Tiles[s.road].kind!=Kind.Road)continue;
                pressure.TryGetValue(s.road,out int old);
                pressure[s.road]=Min(24,old+4*s.Waiting);
            }
            lastMinute=minute;
            PowerKW=total*KW;
            status=known>0?$"{known}/{ids.Count} recent · newest {ParisFeed.Age(utc-newest)}":
                !online?"Offline · modeled":feed.issue!=null?feed.issue+" · modeled":
                feed.last==0?"Connecting · modeled":"No recent reports · modeled";
            summary=$"Model · {total} charging · {waiting} waiting";
        }

        internal override void Describe(int index)
        {
            var s=sites[index];
            title=s.place.name;
            line1=s.Known>0?$"Reported free {s.free}/{s.Known} · newest {ParisFeed.Age(checkedAt-s.newest)}":"No recent ports · modeled only";
            line2=$"Model · {s.Busy}/{s.Slots} charging · {s.Waiting} waiting";
            line3=$"Load {s.Busy*KW:0.#} kW · city {PowerKW/1000:0.00} MW";
        }

        internal override void Check(Action<bool,string> check)
        {
            check(points.Count==sites.Count&&sites.Count>=300&&ids.Count>=1500,"Bélib’ mapped directory");
            check(PowerKW>=0&&PowerKW<=(ids.Count+sites.Count)*KW&&sites.TrueForAll(s=>s.Busy<=s.Slots&&s.Waiting>=0),"Bélib’ load and capacity");
            bool bounded=sites.Exists(s=>s.road>=0);
            foreach(var p in pressure)bounded&=p.Key>=0&&p.Key<Grid.Count&&p.Value>0&&p.Value<=24;
            check(bounded,"Bélib’ mapped street pressure");
            var test=new Station{place=new Location{ids=new[]{"A","B","C"}}};
            Count(test,"Disponible",800,2000);
            Count(test,"En maintenance",1990,2000);
            Count(test,"Occupé (en charge)",2000,2000);
            Count(test,"Disponible",799,2000);
            Count(test,"Disponible",2061,2000);
            Count(test,"Inconnu",2000,2000);
            check(test.free==1&&test.occupied==1&&test.blocked==1,"Bélib’ connector status and expiry");
            test.requests.AddRange(new[]{120,240,360});
            check(test.Waiting==2&&test.Busy==2,"Bélib’ busy bays queue");
            test.extra=1;
            test.Advance(1,0,false);
            check(test.requests[0]==120&&test.requests[1]==360&&test.Busy==3,"Bélib’ extra bay and FIFO charging");

            // Exercise policy and its network effects without changing the player's queue.
            using var probe=new ParisCharging{city=city};
            foreach(var s in sites)probe.sites.Add(new Station{place=s.place,road=s.road});
            probe.Tick(1120,0,0,0,false);
            float before=probe.PowerKW;
            int streets=probe.pressure.Count;
            probe.policy=true;
            probe.Tick(1120,0,0,0,false);
            check(probe.PowerKW>before&&probe.pressure.Count<streets,"Bélib’ expansion trades less queuing for more load");
            probe.policy=false;
            probe.Tick(1120,0,0,0,false);
            check(probe.PowerKW==before&&probe.pressure.Count==streets,"Bélib’ policy toggle does not advance time");
        }

        public override void Dispose()=>feed.Dispose();
    }
}
