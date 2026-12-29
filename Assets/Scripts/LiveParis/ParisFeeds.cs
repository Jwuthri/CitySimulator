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
        internal double last,next;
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
        internal readonly ParisFeed city=new("Paris"),national=new("Bison Futé"),air=new("ADS-B"),counts=new("Counters");
        internal readonly List<ParisArc> arcs;
        internal readonly DateTime monday;
        internal readonly List<ParisIncident> reports=new();
        internal List<ParisFlight> planes=new();
        internal DateTimeOffset end,bulletin;
        internal int revision,measured,available;
        internal double now,airStamp;
        internal DateTimeOffset local;
        List<ParisIncident> cityRows=new(),nationalRows=new();
        Dictionary<int,ParisReading> readings=new();
        DateTimeOffset? requestEnd;
        DateTimeOffset validUntil;
        bool dirty=true;
        double nextCheck;
        const string Credits="LiveParis.AirCredits";
        const string BudgetDay="LiveParis.AirDay";
        internal ParisFeeds(List<ParisArc> arcs,DateTime monday){
            this.arcs=arcs;this.monday=monday;
            // Publish the archive on its own before the first network tick.
            var utc=DateTimeOffset.UtcNow;
            now=Epoch(utc);local=ParisGeo.Local(utc);
            Publish(utc,ParisGeo.LastWeekEnd(utc));
        }
        static double Epoch(DateTimeOffset t)=>t.ToUnixTimeMilliseconds()*.001;
        internal void Tick(bool foreground){
            var utc=DateTimeOffset.UtcNow;
            now=Epoch(utc);
            local=ParisGeo.Local(utc);
            var wanted=ParisGeo.LastWeekEnd(utc);
            counts.Poll(now);city.Poll(now);national.Poll(now);air.Poll(now);
            if(requestEnd!=wanted){
                requestEnd=wanted;counts.next=0;dirty=true;
            }
            if(wanted is DateTimeOffset countEnd&&counts.Due(now)&&end!=countEnd){
                counts.Begin(ParisData.CountURL(countEnd),now,900,raw=>{
                    var sample=ParisData.Traffic(raw,countEnd);
                    return ()=>{end=countEnd;readings=sample;dirty=true;};
                });
            }
            if(city.Due(now))city.Begin(ParisData.CityURL,now,300,raw=>{
                var sample=ParisData.City(raw);
                return ()=>{cityRows=sample;dirty=true;};
            });
            if(national.Due(now))national.Begin(ParisData.RoadURL,now,180,raw=>{
                var sample=ParisData.Roads(raw,DateTimeOffset.UtcNow,out var stamp);
                return ()=>{nationalRows=sample;bulletin=stamp;dirty=true;};
            });
            if(air.Due(now)&&foreground)PollSky();
            for(int i=planes.Count-1;i>=0;i--)
                if(now-planes[i].timestamp>100)planes.RemoveAt(i);
            if(now>=nextCheck){
                nextCheck=now+5;
                if(now-city.last>1200&&cityRows.Count>0){cityRows.Clear();dirty=true;}
                if(now-national.last>900&&nationalRows.Count>0){nationalRows.Clear();dirty=true;}
                if(utc>=validUntil)dirty=true;
            }
            if(dirty)Publish(utc,wanted);
        }

        // A shared anonymous quota of 500 requests per UTC day. Use a local
        // budget across launches, reserve headroom and honor server backoff.
        void PollSky(){
            int day=(int)(now/86400);
            int used=PlayerPrefs.GetInt(BudgetDay)==day?PlayerPrefs.GetInt(Credits):0;
            if(used>=480){air.issue="Daily limit";air.next=(day+1)*86400.0;return;}
            PlayerPrefs.SetInt(BudgetDay,day);PlayerPrefs.SetInt(Credits,used+1);
            int period=used<360?20:Max(30,CeilToInt((float)(((day+1)*86400.0-now)/(480-used))));
            air.Begin(ParisData.AirURL,now,period,raw=>{
                var sample=ParisData.Flights(raw,Epoch(DateTimeOffset.UtcNow),out var stamp);
                return ()=>AcceptFlights(sample,stamp);
            });
        }
        internal void AcceptFlights(List<ParisFlight> sample,double stamp){
            if(stamp<airStamp)return;
            var old=new Dictionary<string,ParisFlight>();
            foreach(var p in planes)old[p.key]=p;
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
            planes=sample;
        }
        internal Vector3 Locate(ParisFlight p,out float bearing)=>p.At(now,out bearing);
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
            Include(cityRows);Include(nationalRows);
            reports.Sort((a,b)=>a.Rank!=b.Rank?a.Rank.CompareTo(b.Rank):b.from.CompareTo(a.from));
            int h=ParisGeo.Hour(local);
            measured=available=0;
            foreach(var arc in arcs){
                arc.impact=null;
                arc.fromLastWeek=end==wanted&&readings.TryGetValue(arc.id,out arc.current);
                if(!arc.fromLastWeek)arc.current=arc.week[h];
                else measured++;
                if(!arc.current.Valid)continue;
                available++;
                foreach(var r in reports){
                    if(r.Rank>3&&r.kind!="Roadworks")continue;
                    if(!Affects(arc,r))continue;
                    arc.impact=r;break;
                }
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
        public void Dispose(){city.Dispose();national.Dispose();air.Dispose();counts.Dispose();}
    }
}
