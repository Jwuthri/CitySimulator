using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // GBFS reports aggregate inventory. No rider identifiers or GPS tracks.
    internal sealed partial class ParisVelib : IDisposable
    {
        internal const string Url="https://velib-metropole-opendata.smovengo.cloud/opendata/Velib_Metropole/station_status.json";
        internal const string Source="https://www.velib-metropole.fr/fr/donnees-open-data-gbfs-du-service-velib-metropole";
        internal static readonly string[] Facility={"Street link","Bike lane","Cycle track","Shared lane","Contraflow","Greenway"};
        internal sealed class Dock
        {
            internal long id;
            internal string name;
            internal Vector3 position,access;
            internal Option[] routes;
        }
        internal struct Option
        {
            internal int to,length;
            internal float share;
            internal int[] edges;
        }
        internal struct Segment
        {
            internal Vector3 position;
            internal float offset;
            internal byte kind;
            internal bool signal;
        }
        internal struct Stock
        {
            internal long reported;
            internal bool stale;
            internal int classic,electric,free,flags;
            internal bool Open=>!stale&&(flags&3)==3;
            internal bool Accepts=>!stale&&(flags&5)==5&&free>0;
            internal int Total=>classic+electric;
            internal int Slots=>Total+free;
        }
        internal sealed class Snapshot
        {
            internal long time,reported;
            internal Stock[] rows;
            internal int count,bikes,electric,free,expired;
            internal int lifetime=195;
            long lastCheck;
            internal Snapshot(int size){rows=new Stock[size];}
            internal void Set(int i,Stock s){
                rows[i]=s;
                if(s.reported>0&&s.reported<=time+30)reported=Math.Max(reported,s.reported);
                if(s.Open){count++;bikes+=s.Total;electric+=s.electric;}
                if(s.Accepts)free+=s.free;
            }
            internal bool Fresh(int i,double clock){
                var s=rows[i];
                return !s.stale&&s.reported>0&&s.reported<=clock+30&&clock-s.reported<=lifetime;
            }
            // A recently published GBFS file can contain hours-old reports.
            // Expire the station itself, including all aggregate availability.
            internal void Expire(double clock){
                if(lastCheck==(long)clock)return;
                lastCheck=(long)clock;
                for(int i=0;i<rows.Length;i++){
                    ref var s=ref rows[i];
                    if(s.stale||Fresh(i,clock))continue;
                    if(s.Open){count--;bikes-=s.Total;electric-=s.electric;expired++;}
                    if(s.Accepts)free-=s.free;
                    s.stale=true;
                }
            }
        }

        internal readonly Dock[] stations;
        readonly Segment[] geometry;
        readonly Dictionary<long,int> index=new();
        readonly List<Ride> current=new(),examples=new();
        internal readonly ParisFeed feed;
        readonly ParisFeed city=new("Paris Data · Vélib");
        internal Snapshot backup;
        internal long reported;
        internal bool Delayed=>live==null?place.Paris&&reported>0&&now-reported>195:
            now-live.time>195||place.Paris&&(live.count==0||now-live.reported>195);
        internal bool UsingBackup=>!Historical&&showDocks&&backup!=null&&backup.count>0&&now-backup.time<420&&(live==null||Delayed);
        internal readonly List<Ride> visible=new();
        internal readonly List<int> nearby=new();
        internal readonly List<ParisIncident> works=new();
        readonly HashSet<Vector2Int> affected=new();
        int incidentVersion=-1;
        static Vector2Int Cell(Vector3 p)=>new(FloorToInt(p.x/30),FloorToInt(p.z/30));
        internal void UpdateWorks(ParisFeeds feeds){
            if(incidentVersion==feeds.revision)return;
            incidentVersion=feeds.revision;works.Clear();affected.Clear();
            foreach(var report in feeds.reports){
                if(report.kind!="Cycle works")continue;
                works.Add(report);
                var at=Cell(report.position);
                for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                    affected.Add(at+new Vector2Int(x,y));
            }
        }
        internal Snapshot sortFrame;
        internal int sortFilter;
        internal bool sortDocks;
        internal Vector3 sortedAt;
        internal Snapshot live,archive;
        internal Ride selected;
        internal int station=-1,type;
        internal bool follow,markers=true,lines=true,showDocks,replay;
        internal int increases,decreases,successive;
        internal double now;
        double replayStart;
        internal bool Ready=>successive>0&&live!=null&&!Delayed;
        internal Snapshot Counts=>Historical?past:replay?archive:UsingBackup?backup:Delayed?null:live;
        internal string Status=>Historical?past==null?"No recording":"Recorded inventory":feed.issue??(Delayed?"Station data delayed":live==null?"Connecting":!Ready?"Collecting changes":"Station feed");
        internal static string Clock(long stamp)=>ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(stamp)).ToString("HH:mm");
        internal static string Stamp(long stamp)=>ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(stamp)).ToString("d MMM HH:mm",System.Globalization.CultureInfo.InvariantCulture);
        static BinaryReader Open(string path,string magic){
            using var compressed=File.OpenRead(path);
            using var gz=new GZipStream(compressed,CompressionMode.Decompress);
            var buffer=new MemoryStream();
            gz.CopyTo(buffer);buffer.Position=0;
            var reader=new BinaryReader(buffer);
            if(Encoding.ASCII.GetString(reader.ReadBytes(4))!=magic)throw new InvalidDataException("Bad Vélib data header");
            return reader;
        }
        internal readonly LiveLocation place;
        internal ParisHistory history;
        internal bool Historical=>history?.Replay==true;
        readonly List<Ride> prior=new();
        Snapshot past;
        long at;
        internal ParisVelib(string folder,LiveLocation cityMap=null){
            place=cityMap??LiveLocation.Cities[0];
            feed=new ParisFeed(place.Paris?"Vélib":"CityBikes");
            using var r=Open(Path.Combine(folder,place.Paris?"ParisVelib.bin":$"Bikes{place.id}.bin"),"VEL1");
            geometry=new Segment[r.ReadInt32()];
            stations=new Dock[r.ReadInt32()];
            for(int i=0;i<geometry.Length;i++){
                var p=new Vector3(r.ReadSingle(),.105f,r.ReadSingle());
                byte kind=r.ReadByte();
                float right=r.ReadByte()*.1f;
                if(r.ReadByte()!=0)p.y+=.14f;
                geometry[i]=new Segment{position=p,kind=kind,offset=right,signal=r.ReadByte()!=0};
            }
            for(int i=0;i<stations.Length;i++){
                var d=stations[i]=new Dock{id=r.ReadInt64(),name=Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16())),
                    position=new Vector3(r.ReadSingle(),.12f,r.ReadSingle()),access=new Vector3(r.ReadSingle(),.105f,r.ReadSingle())};
                index.Add(d.id,i);
                d.routes=new Option[r.ReadByte()];
                for(int j=0;j<d.routes.Length;j++){
                    ref var o=ref d.routes[j];
                    o.to=r.ReadUInt16();o.length=r.ReadUInt16();o.share=r.ReadByte()/255f;
                    o.edges=new int[r.ReadUInt16()];
                    var bytes=r.ReadBytes(4*o.edges.Length);
                    Buffer.BlockCopy(bytes,0,o.edges,0,bytes.Length);
                }
            }
            if(!place.Paris)return;
            using var sample=Open(Path.Combine(folder,"ParisVelibSample.bin"),"VS01");
            int frames=sample.ReadUInt16();
            for(int i=0;i<frames;i++){
                var next=new Snapshot(stations.Length){time=sample.ReadInt64()};
                int n=sample.ReadUInt16();
                for(int k=0;k<n;k++){
                    long id=sample.ReadInt64();
                    var s=new Stock{classic=sample.ReadUInt16(),electric=sample.ReadUInt16(),free=sample.ReadUInt16(),flags=sample.ReadByte()};
                    if(index.TryGetValue(id,out int key))next.Set(key,s);
                }
                if(archive!=null&&Comparable(archive,next))Infer(archive,next,examples);
                archive=next;
            }
            if(archive==null||examples.Count==0)throw new InvalidDataException("No sample rides");
            increases=decreases=0;
        }

        [Serializable] sealed class Payload { public long lastUpdatedOther=0,last_updated=0;public Rows data=null; }
        [Serializable] sealed class Rows { public Entry[] stations=null; }
        [Serializable] sealed class Entry {
            public long station_id=0,last_reported=0;
            public int num_bikes_available=0,num_docks_available=0,is_installed=0,is_renting=0,is_returning=0;
            public BikeCount[] num_bikes_available_types=null;
        }
        [Serializable] sealed class BikeCount {public int mechanical=0,ebike=0;}
        [Serializable] sealed class WorldFeed {public Network network;}
        [Serializable] sealed class Network {public WorldStation[] stations;}
        [Serializable] sealed class WorldStation {public string id,timestamp;public int free_bikes,empty_slots;}
        Snapshot WorldStock(string json){
            var frame=new Snapshot(stations.Length);
            var seen=new HashSet<int>();
            foreach(var row in JsonUtility.FromJson<WorldFeed>(json).network.stations){
                if(row.id==null||row.id.Length<15||!index.TryGetValue(Convert.ToInt64(row.id[..15],16)^Convert.ToInt64(row.id[^15..],16),out int i)||
                    !seen.Add(i)||row.free_bikes<0||row.empty_slots<0||row.free_bikes+row.empty_slots>500)continue;
                if(!DateTimeOffset.TryParse(row.timestamp?.Replace("+00:00Z","Z"),out var date))continue;
                frame.time=Math.Max(frame.time,date.ToUnixTimeSeconds());
                frame.Set(i,new Stock{classic=row.free_bikes,free=row.empty_slots,flags=7});
            }
            if(frame.count<stations.Length*.55)throw new InvalidDataException("Partial bike-share feed");
            frame.reported=frame.time;
            return frame;
        }
        internal Snapshot Parse(string json){
            if(!place.Paris)return WorldStock(json);
            var p=JsonUtility.FromJson<Payload>(json);
            if(p?.data?.stations==null)throw new InvalidDataException("Missing Vélib stations");
            var frame=new Snapshot(stations.Length){time=Math.Max(p.last_updated,p.lastUpdatedOther)};
            var seen=new HashSet<long>();
            foreach(var item in p.data.stations){
                if(!index.TryGetValue(item.station_id,out var i)||item.num_bikes_available_types==null||!seen.Add(item.station_id))continue;
                var s=new Stock{reported=item.last_reported,free=item.num_docks_available,flags=item.is_installed+2*item.is_renting+4*item.is_returning};
                foreach(var c in item.num_bikes_available_types){s.classic+=c.mechanical;s.electric+=c.ebike;}
                if(s.classic<0||s.electric<0||s.free<0||s.Total!=item.num_bikes_available||s.Slots>400)continue;
                frame.Set(i,s);
            }
            if(frame.count<stations.Length*.7f||frame.time<=0)throw new InvalidDataException("Incomplete Vélib snapshot");
            return frame;
        }
        // The City mirror has no equivalent network publication timestamp.
        // Keep its observations separate. Never use them to generate trips.
        [Serializable] sealed class Mirror { public CityStation[] rows=null; }
        [Serializable] sealed class Coordinate {public double lat=0,lon=0;}
        [Serializable] sealed class CityStation {
            public string is_installed=null,is_renting=null,is_returning=null,duedate=null;
            public Coordinate coordonnees_geo=null;
            public int mechanical=0,ebike=0,numdocksavailable=0,numbikesavailable=0;
        }
        internal void QueryBackup(double clock){
            if(!city.Due(clock))return;
            city.Begin(ParisData.BaseURL+"velib-disponibilite-en-temps-reel/exports/json",clock,180,raw=>{
                var rows=JsonUtility.FromJson<Mirror>("{\"rows\":"+raw+"}").rows;
                var result=new Snapshot(stations.Length){time=(long)clock,lifetime=420};
                var positions=new Dictionary<Vector2Int,int>();
                Vector2Int Key(Vector3 v)=>new(RoundToInt(v.x),RoundToInt(v.z));
                for(int i=0;i<stations.Length;i++)positions[Key(stations[i].position)]=i;
                foreach(var row in rows){
                    var coord=row.coordonnees_geo;
                    if(coord==null||row.mechanical+row.ebike!=row.numbikesavailable||row.numdocksavailable<0)continue;
                    var key=Key(ParisGeo.World(coord.lat,coord.lon));
                    if(!positions.TryGetValue(key,out int j))continue;
                    positions.Remove(key);
                    var flags=(row.is_installed=="OUI"?1:0)+(row.is_renting=="OUI"?2:0)+(row.is_returning=="OUI"?4:0);
                    if(!DateTimeOffset.TryParse(row.duedate,out var time))continue;
                    result.Set(j,new Stock{reported=time.ToUnixTimeSeconds(),classic=row.mechanical,electric=row.ebike,free=row.numdocksavailable,flags=flags});
                }
                if(result.count<stations.Length*.7f||result.reported<=0)throw new InvalidDataException("Incomplete Paris bike inventory");
                return ()=>{result.Expire(now);backup=result;};
            });
        }
        static bool Comparable(Snapshot a,Snapshot b)=>b.time-a.time>=30&&b.time-a.time<=180;
        internal static bool Comparable(Stock a,Stock b)=>a.Open&&b.Open&&a.flags==b.flags&&a.Slots==b.Slots&&
            (a.reported==0&&b.reported==0||a.reported>0&&b.reported>a.reported&&b.reported-a.reported<=180)&&
            (a.classic-b.classic)*(a.electric-b.electric)>=0&&
            Abs(a.classic-b.classic)+Abs(a.electric-b.electric)<=3;
        internal bool Accept(Snapshot next,double clock){
            reported=next.reported;
            if(next.time>clock+30||clock-next.time>195||next.time<=(live?.time??0))return false;
            if(live!=null&&next.time-live.time<30)return false;
            if(place.Paris)next.Expire(clock);
            if(live!=null&&live.count>0&&next.count>0&&Comparable(live,next)){
                Infer(live,next,current);
                successive++;
            }else successive=0;
            live=next;return next.count>0;
        }
        void Infer(Snapshot prev,Snapshot next,List<Ride> pool){
            increases=decreases=0;
            int n=stations.Length;
            var drops=new int[n];
            var reserved=new int[n];
            for(int i=0;i<n;i++){
                var a=prev.rows[i];var b=next.rows[i];
                if(!Comparable(a,b))continue;
                drops[i]=Max(0,b.electric-a.electric)+Max(0,b.classic-a.classic);
                increases+=drops[i];
            }
            var random=new System.Random(unchecked((int)next.time));
            // Net losses of each type are potential starts. Bias the destination
            // toward return activity, room to dock, nearby routes and cycle paths.
            // Never claim a link to a specific bike coming back.
            for(int i=0;i<n;i++){
                var a=prev.rows[i];var b=next.rows[i];
                if(!Comparable(a,b))continue;
                for(int k=0;k<2;k++){
                    bool electric=k==1;
                    int loss=electric?a.electric-b.electric:a.classic-b.classic;
                    for(int j=0;j<loss;j++){
                        decreases++;
                        float total=0;
                        Option? route=null;
                        foreach(var o in stations[i].routes){
                            var dest=next.rows[o.to];
                            if(!dest.Accepts||dest.free<=reserved[o.to])continue;
                            float scale=electric?3650:2450;
                            float score=(1+3*drops[o.to])*(.35f+o.share*1.7f)*Min(1,dest.free*.22f)*Exp(-o.length/scale);
                            // Point notices can mean temporary lanes, so discount
                            // nearby candidates without treating the road as closed.
                            if(pool==current&&affected.Count>0)
                                foreach(int edge in o.edges)
                                    if(affected.Contains(Cell(geometry[edge].position))){score*=.38f;break;}
                            total+=score;
                            if(random.NextDouble()*total<score)route=o;
                        }
                        if(route==null)continue;
                        var chosen=route.Value;
                        reserved[chosen.to]++;
                        double start=prev.time+(.08+.84*random.NextDouble())*(next.time-prev.time);
                        pool.Add(new Ride(this,i,chosen,electric,start,random));
                    }
                }
            }
        }

        internal void Clear(){follow=false;selected=null;station=-1;}
        internal void SetReplay(bool use){
            replay=use&&!Historical&&archive!=null;replayStart=now;Clear();Refresh();
        }
        internal void Tick(double clock,bool online,bool open){
            now=clock;
            feed.Poll(clock);city.Poll(clock);
            if(place.Paris){
                live?.Expire(clock);backup?.Expire(clock);
                if(Delayed){current.Clear();successive=0;}
                if(online&&(feed.issue!=null||Delayed))QueryBackup(clock);
            }
            if(!open)type=0;
            if(online&&feed.Due(clock))feed.Begin(place.Paris?Url:"https://api.citybik.es/v2/networks/"+place.bikes,clock,place.Paris?62:90,raw=>{
                var frame=Parse(raw);
                var packed=ParisHistory.Pack(raw);
                return ()=>{if(Accept(frame,now))history?.Record("bikes",now,packed);};
            });
            long stamp=history?.Find("bikes",195)??0;
            if(stamp!=at){
                past=null;prior.Clear();at=stamp;
                if(at>0)try{
                    var next=Parse(history.Read("bikes",stamp));
                    if(place.Paris)next.Expire(stamp);
                    long previous=history.Find("bikes",380,1);
                    if(previous>0){
                        var before=Parse(history.Read("bikes",previous));
                        if(place.Paris)before.Expire(previous);
                        int up=increases,down=decreases;
                        if(Comparable(before,next))Infer(before,next,prior);
                        increases=up;decreases=down;
                    }
                    past=next;
                }catch(Exception){history.failed=true;}
            }
            if((!open||Historical)&&replay)SetReplay(false);
            if(replay&&open&&Ready&&!manual&&selected==null&&station<0)SetReplay(false);
            if(replay&&now-replayStart>165&&selected==null)replayStart=now;
            Refresh();
        }
        internal bool manual;
        void Refresh(){
            visible.Clear();
            double time=Historical?history.cursor:replay?archive.time+now-replayStart:now;
            for(int i=current.Count-1;i>=0;i--)
                if(now-current[i].start>=current[i].Duration)current.RemoveAt(i);
            foreach(var ride in Historical?prior:replay?examples:current){
                float age=(float)(time-ride.start);
                if(age<0||age>=ride.Duration)continue;
                ride.Move(age);
                if(type==0||(type==2)==ride.electric)visible.Add(ride);
            }
            if(selected!=null&&!visible.Contains(selected)||station>=0&&Counts==null)Clear();
        }
        public void Dispose(){feed.Dispose();city.Dispose();ReleaseArt();}
    }
}
