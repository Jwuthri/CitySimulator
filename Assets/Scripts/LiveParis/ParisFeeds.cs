using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using static UnityEngine.Mathf;

namespace Haven
{
    // One in-flight request per provider. Parse off the render thread, publish
    // only complete snapshots on the main thread and expire each independently.
    internal sealed class ParisFeed : IDisposable
    {
        internal readonly string name;
        internal double last,next,received;
        internal string issue;
        UnityWebRequest request;
        Task<Action> parsing;
        Func<string,Action> decode;
        internal bool Busy=>request!=null||parsing!=null;
        internal bool Due(double now)=>!Busy&&now>=next;
        internal ParisFeed(string name){this.name=name;}
        internal string Status(double now){
            string age=last==0?"":Age(now-last);
            if(issue!=null)return last==0?issue:issue+" · "+age;
            return last>0?age:Busy?"Connecting":"Waiting";
        }
        internal static string Age(double seconds)=>seconds<60?$"{(int)Math.Max(0,seconds)}s ago":$"{(int)(seconds/60)}m ago";
        internal void Begin(string url,double now,double interval,Func<string,Action> parser){
            next=now+interval;
            decode=parser;
            try{
                request=UnityWebRequest.Get(url);
                request.timeout=22;
                request.SendWebRequest();
            }catch(Exception e){Fail(e);}
        }
        void Release(){
            request?.Dispose();request=null;
        }
        void Fail(Exception ex){
            issue=request?.responseCode==429?"Quota limit":request?.responseCode>=400?"HTTP "+request.responseCode:"Unavailable";
            if(request!=null&&request.responseCode==429){
                double now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if(!int.TryParse(request.GetResponseHeader("Retry-After"),out int seconds))seconds=900;
                next=Math.Max(next,now+Math.Max(60,seconds));
            }
            Debug.LogWarning("Live Paris · "+name+" · "+ex.GetBaseException().Message);
            Release();parsing=null;
        }
        static byte[] Unpack(byte[] bytes){
            if(bytes.Length==0||bytes.Length>16000000)throw new InvalidDataException("Empty or oversized feed");
            if(bytes[0]==31&&bytes.Length>1&&bytes[1]==139){
                using var zip=new GZipStream(new MemoryStream(bytes),CompressionMode.Decompress);
                using var buffer=new MemoryStream();
                byte[] temp=new byte[8192];
                int n;
                while((n=zip.Read(temp,0,temp.Length))>0){
                    if(buffer.Length+n>16000000)throw new InvalidDataException("Oversized feed");
                    buffer.Write(temp,0,n);
                }
                bytes=buffer.ToArray();
            }
            return bytes;
        }
        internal void Poll(double now){
            try{
                if(request!=null){
                    if(request.downloadedBytes>16000000)throw new InvalidDataException("Response too large");
                    if(!request.isDone)return;
                    if(request.result!=UnityWebRequest.Result.Success)throw new IOException(request.error);
                    received=now;
                    var raw=request.downloadHandler.data;
                    Release();
                    var parser=decode;
                    parsing=Task.Run(()=>parser(Encoding.UTF8.GetString(Unpack(raw)).TrimStart('\ufeff')));
                }
                if(parsing!=null&&parsing.IsCompleted){
                    var accept=parsing.GetAwaiter().GetResult();
                    parsing=null;
                    accept();
                    issue=null;
                    last=now;
                }
            }catch(Exception e){Fail(e);}
        }
        public void Dispose(){
            if(request!=null)request.Abort();
            Release();
            // A worker can finish decoding, but cannot publish after exit.
            if(parsing!=null)parsing.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
            parsing=null;
        }
    }

    internal sealed class ParisFeeds : IDisposable
    {
        internal readonly ParisFeed cycleWorks=new("Paris cycle works");
        internal readonly ParisFeed city,national=new("Bison Futé"),air=new("ADS-B"),counts=new("Counters");
        internal readonly List<ParisArc> arcs;
        internal DateTime monday;
        internal readonly List<ParisIncident> reports=new();
        internal readonly LiveLocation place;
        [Serializable] internal sealed class Volume {
            public int x,z,daily;
            public int[] hours;
            public string name;
            internal Vector3 Position=>new(x,0,z);
            internal int Rate(int hour)=>hours?.Length==24?hours[hour]:daily;
        }
        [Serializable] internal sealed class Counts {
            public string source;
            public Volume[] sites;
            internal static Counts Read(string folder,int world)=>world is 7 or 8?JsonUtility.FromJson<Counts>(
                File.ReadAllText(Path.Combine(folder,$"Counts{world}.json"))):null;
        }
        internal Counts volumes;
        internal ParisHistory history;
        internal bool Replay=>history?.Replay==true;
        internal double ViewNow=>Replay?history.cursor:now;
        internal DateTimeOffset ViewUtc=>DateTimeOffset.FromUnixTimeMilliseconds((long)(ViewNow*1000));
        internal List<ParisFlight> planes=>Replay?pastPlanes:livePlanes;
        List<ParisFlight> livePlanes=new(),pastPlanes=new();
        readonly ParisHistory.Channel oldCity=new(),oldRoad=new(),oldCycle=new();
        long oldSky;
        int lastSeek;
        internal bool HasSky=>oldSky>0;
        internal bool HasEvents=>oldCity.stamp+oldRoad.stamp+oldCycle.stamp>0;
        void Playback(){
            if(history==null)return;
            if(lastSeek!=history.seek){dirty=true;lastSeek=history.seek;}
            dirty|=oldCity.Load(history,"city",place.Expiry);
            dirty|=oldRoad.Load(history,"road",900);
            dirty|=oldCycle.Load(history,"cycle",7200);
            long stamp=history.Find("air",100);
            if(stamp!=oldSky){
                oldSky=stamp;pastPlanes.Clear();
                if(stamp>0)try{
                    pastPlanes=ParisData.Flights(history.Read("air",stamp),stamp,out _,place);
                    pastPlanes.Sort((a,b)=>ParisGeo.Km(a.position).CompareTo(ParisGeo.Km(b.position)));
                }catch(Exception){history.failed=true;}
            }
            for(int j=pastPlanes.Count-1;j>=0;j--)if(ViewNow-pastPlanes[j].timestamp>100)pastPlanes.RemoveAt(j);
        }
        internal DateTimeOffset end,bulletin,comparableEnd;
        internal int revision,measured,available,comparable,comparableWeeks;
        internal readonly ParisForecast forecast;
        internal string CounterLabel=>forecast!=null?forecast.Label:comparable>0?
            $"{comparable:N0} {comparableWeeks} weeks ago   ·   {available-comparable:N0} archived":
            $"{measured:N0} last week   ·   {available-measured:N0} archived";
        internal double now,airStamp;
        internal DateTimeOffset local;
        List<ParisIncident> cityRows=new(),nationalRows=new(),cycleRows=new();
        Dictionary<int,ParisReading> readings=new();
        long requestHour=-1,sampleHour=-1;
        bool tryEarlier;
        DateTimeOffset validUntil;
        bool dirty=true;
        double nextCheck;
        const string Credits="LiveParis.AirCredits";
        const string BudgetDay="LiveParis.AirDay";
        internal ParisFeeds(List<ParisArc> arcs,DateTime monday,LiveLocation cityMap=null){
            place=cityMap??LiveLocation.Cities[0];
            city=new ParisFeed(place.Provider);
            this.arcs=arcs;this.monday=monday;
            if(place.Paris)forecast=ParisForecast.Load();
            // Publish the archive on its own before the first network tick.
            var utc=DateTimeOffset.UtcNow;
            now=Epoch(utc);local=place.Local(utc);
            Publish(utc,ParisGeo.LastWeekEnd(utc));
        }
        static double Epoch(DateTimeOffset t)=>t.ToUnixTimeMilliseconds()*.001;
        internal void Tick(bool foreground){
            var utc=DateTimeOffset.UtcNow;
            now=Epoch(utc);
            history?.Advance(now,Time.unscaledDeltaTime);
            utc=ViewUtc;
            local=place.Local(utc);
            Playback();
            var wanted=place.Paris?ParisGeo.LastWeekEnd(utc):DateTimeOffset.FromUnixTimeSeconds(utc.ToUnixTimeSeconds()/3600*3600);
            cycleWorks.Poll(now);
            if(place.Paris&&foreground&&cycleWorks.Due(now))cycleWorks.Begin(ParisData.CycleURL,now,1800,raw=>{
                var sample=ParisData.CycleWorks(raw);
                var record=ParisHistory.Pack(sample);
                return ()=>{history?.Record("cycle",now,record);cycleRows=sample;dirty=true;};
            });
            counts.Poll(now);city.Poll(now);national.Poll(now);air.Poll(now);
            long hour=utc.ToUnixTimeSeconds()/3600;
            if(requestHour!=hour){
                requestHour=hour;tryEarlier=false;dirty=true;
                if(counts.issue!="Quota limit")counts.next=Replay?now+.5:0;
            }
            if(forecast==null&&place.Paris&&hour!=sampleHour&&counts.Due(now))RequestCounts(utc,hour,wanted);
            if(city.Due(now)&&(place.Paris||place.EventsUrl!=null))city.Begin(place.Paris?ParisData.CityURL:place.EventsUrl,now,place.Interval,raw=>{
                var sample=place.Paris?ParisData.City(raw):place.Events(raw,DateTimeOffset.UtcNow);
                var record=ParisHistory.Pack(sample);
                return ()=>{history?.Record("city",now,record);cityRows=sample;dirty=true;};
            });
            if(place.Paris&&national.Due(now))national.Begin(ParisData.RoadURL,now,180,raw=>{
                var sample=ParisData.Roads(raw,DateTimeOffset.UtcNow,out var stamp);
                if(sample==null)return ()=>{
                    bulletin=stamp;
                    throw new InvalidDataException("Road bulletin expired");
                };
                var record=ParisHistory.Pack(sample);
                return ()=>{history?.Record("road",now,record);nationalRows=sample;bulletin=stamp;dirty=true;};
            });
            if(air.Due(now)&&foreground)PollSky();
            for(int i=livePlanes.Count-1;i>=0;i--)
                if(now-livePlanes[i].timestamp>100)livePlanes.RemoveAt(i);
            if(now>=nextCheck){
                nextCheck=now+5;
                if(now-cycleWorks.last>7200&&cycleRows.Count>0){cycleRows.Clear();dirty=true;}
                if(now-city.last>place.Expiry&&cityRows.Count>0){cityRows.Clear();dirty=true;}
                if(nationalRows.Count>0&&(now-national.last>900||Math.Abs(now-Epoch(bulletin))>1800)){nationalRows.Clear();dirty=true;}
            }
            if(utc>=validUntil)dirty=true;
            if(dirty)Publish(utc,wanted);
        }

        void RequestCounts(DateTimeOffset utc,long hour,DateTimeOffset? wanted){
            // Only request older weeks when a valid response has no readings,
            // or the last-week local hour was skipped by daylight saving time.
            bool earlier=tryEarlier||!wanted.HasValue;
            var dates=new List<DateTimeOffset>(3);
            if(!earlier)dates.Add(wanted.Value);
            else for(int week=2;week<=4;week++)
                if(ParisGeo.LastWeekEnd(utc,week) is DateTimeOffset date)dates.Add(date);
            var ends=dates.ToArray();
            counts.Begin(ParisData.CountURL(ends),now,900,raw=>{
                var sample=ParisData.Traffic(raw,ends,out var stamp);
                return ()=>{
                    if(hour!=ViewUtc.ToUnixTimeSeconds()/3600)return;
                    if(sample.Count==0){
                        if(earlier)throw new InvalidDataException("No comparable traffic readings");
                        tryEarlier=true;counts.next=now;return;
                    }
                    sampleHour=hour;end=stamp;readings=sample;dirty=true;
                };
            });
        }

        // A shared anonymous quota of 500 requests per UTC day. Use a local
        // budget across launches, reserve headroom and honor server backoff.
        void PollSky(){
            int day=(int)(now/86400);
            int used=PlayerPrefs.GetInt(BudgetDay)==day?PlayerPrefs.GetInt(Credits):0;
            if(used>=480){air.issue="Daily limit";air.next=(day+1)*86400.0;return;}
            PlayerPrefs.SetInt(BudgetDay,day);PlayerPrefs.SetInt(Credits,used+1);
            int period=used<360?20:Max(30,CeilToInt((float)(((day+1)*86400.0-now)/(480-used))));
            air.Begin(place.Air,now,period,raw=>{
                var sample=ParisData.Flights(raw,Epoch(DateTimeOffset.UtcNow),out var stamp,place);
                var record=ParisHistory.Pack(raw);
                return ()=>{if(stamp>=airStamp)history?.Record("air",now,record);AcceptFlights(sample,stamp);};
            });
        }
        internal void AcceptFlights(List<ParisFlight> sample,double stamp){
            if(stamp<airStamp)return;
            var old=new Dictionary<string,ParisFlight>();
            foreach(var p in livePlanes)old[p.key]=p;
            for(int i=0;i<sample.Count;i++){
                var p=sample[i];
                if(!old.TryGetValue(p.key,out var prev))continue;
                float seconds=(float)(p.timestamp-prev.timestamp);
                if(seconds<=0){sample[i]=prev;continue;}
                if(seconds<55&&(p.position-prev.position).magnitude<seconds*380+300){
                    p.received=now;
                    var residual=prev.At(now,out p.priorYaw)-p.At(now,out _);
                    p.correction=Vector3.ClampMagnitude(residual,Max(30,p.velocity.magnitude*3));
                    p.trail=prev.trail??new List<Vector3>(16);
                    if(p.trail.Count>=16)p.trail.RemoveAt(0);
                    p.trail.Add(prev.position);
                    prev.trail=null;prev.previous=null;p.previous=prev;
                }
            }
            airStamp=stamp;
            sample.Sort((a,b)=>ParisGeo.Km(a.position).CompareTo(ParisGeo.Km(b.position)));
            livePlanes=sample;
        }
        internal DistrictLife runwaySurvey;
        internal Vector2 runwayWind;
        internal Vector3 Locate(ParisFlight p,out float bearing){
            var point=p.At(ViewNow,out bearing);
            p.runway=null;
            if(runwaySurvey==null||point.y>1150||p.knots>275)return point;
            return runwaySurvey.Approach(p,point,ref bearing,runwayWind,(float)(ViewNow-p.timestamp));
        }
        internal void ReplaceArchive(List<ParisArc> updated,DateTime first){
            monday=first;arcs.Clear();arcs.AddRange(updated);
            var utc=ViewUtc;
            Publish(utc,ParisGeo.LastWeekEnd(utc));
        }
        internal void PublishForecast(){
            revision++;available=measured=comparable=comparableWeeks=0;
            foreach(var arc in arcs){
                arc.current=forecast.Read(arc.id);
                arc.fromLastWeek=arc.fromComparable=false;arc.impact=null;
                if(arc.current.Valid)available++;
            }
        }
        void Publish(DateTimeOffset utc,DateTimeOffset? wanted){
            dirty=false;revision++;
            reports.Clear();
            validUntil=utc.AddHours(1);
            void Include(List<ParisIncident> data){
                foreach(var r in data){
                    if(r.from>utc&&r.from<validUntil)validUntil=r.from;
                    if(!r.Active(utc))continue;
                    if(r.until<validUntil)validUntil=r.until;
                    reports.Add(r);
                }
            }
            if(Replay){Include(oldCity.rows);Include(oldRoad.rows);Include(oldCycle.rows);}
            else{Include(cityRows);Include(nationalRows);Include(cycleRows);}
            reports.Sort((a,b)=>a.Rank!=b.Rank?a.Rank.CompareTo(b.Rank):b.from.CompareTo(a.from));
            if(forecast!=null){PublishForecast();return;}
            int h=ParisGeo.Hour(local);
            measured=available=comparable=comparableWeeks=0;comparableEnd=default;
            bool sameHour=sampleHour==utc.ToUnixTimeSeconds()/3600;
            bool earlier=sameHour&&end!=wanted;
            var observed=earlier?ParisGeo.Local(end.AddHours(-1)).DateTime:default;
            var archive=monday.AddHours(h);
            foreach(var arc in arcs){
                arc.impact=null;
                bool matched=sameHour&&(!earlier||observed>=archive||!arc.week[h].Valid)&&readings.TryGetValue(arc.id,out arc.current);
                arc.fromLastWeek=matched&&!earlier;
                arc.fromComparable=matched&&earlier;
                if(!matched)arc.current=arc.week[h];
                else if(earlier)comparable++;
                else measured++;
                if(!arc.current.Valid)continue;
                available++;
                foreach(var r in reports){
                    if(r.Rank>3&&r.kind!="Roadworks")continue;
                    if(!Affects(arc,r))continue;
                    arc.impact=r;break;
                }
            }
            if(comparable>0){
                comparableEnd=end;
                comparableWeeks=(local.Date-observed.Date).Days/7;
            }
        }
        // A point-only bulletin does not specify a carriageway. Show its pin,
        // but never close a street based on its proximity to that pin.
        internal static bool Affects(ParisArc a,ParisIncident e){
            var dir=(a.points[^1]-a.points[0]).normalized;
            for(int j=1;j<e.points.Length;j++){
                var u=e.points[j-1];var delta=e.points[j]-u;
                float dot=Vector3.Dot(delta.normalized,dir);
                if((e.both?Abs(dot):dot)<.8f)continue;
                float t=Clamp01(Vector3.Dot(a.center-u,delta)/Max(.01f,delta.sqrMagnitude));
                if((a.center-(u+t*delta)).sqrMagnitude<10*10)return true;
            }
            return false;
        }
        public void Dispose(){cycleWorks.Dispose();city.Dispose();national.Dispose();air.Dispose();counts.Dispose();}
    }
}
