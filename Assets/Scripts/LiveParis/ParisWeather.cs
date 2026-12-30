using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // METAR reports are observations at the airports, not a Paris weather grid.
    internal sealed class ParisWeather : IDisposable
    {
        readonly string endpoint,stations;
        internal readonly ParisFeed feed=new("Aviation Weather Center");
        readonly string file;
        // AWC truncates a busy multi-airport query to its latest 400 rows.
        // Cache overlapping dated windows independently of the ten-minute poll.
        readonly ParisFeed backfill=new("METAR history");
        readonly List<Report>[] windows=new List<Report>[4];
        readonly double[] due=new double[4];
        string Cache(int i)=>i==0?file:file+"."+i;
        internal bool Fetching=>feed.Busy||backfill.Busy;
        void Combine(){
            var unique=new Dictionary<(long,string),Report>();
            for(int i=windows.Length-1;i>=0;i--)
                if(windows[i]!=null)foreach(var r in windows[i])unique[(r.at,r.station)]=r;
            readings=new List<Report>(unique.Values);
            readings.Sort((a,b)=>a.at.CompareTo(b.at));
        }
        internal sealed class Report {
            internal string station,condition;
            internal long at;
            internal float temperature,wind,direction,visibility,cloud,rain,mist,snow;
            internal Vector2 Drift{
                get{
                    if(direction<0)return Vector2.zero;
                    float a=direction*Deg2Rad;
                    return new Vector2(-Sin(a),-Cos(a))*Min(9,wind/3.6f);
                }
            }
        }
        // Compare one station only. Never substitute a later observation
        // or bridge an outage with a report from a different airport.
        internal static Report Prior(List<Report> sorted,string station,double time){
            int lo=0,hi=sorted.Count;
            while(lo<hi){
                int mid=(lo+hi)/2;
                if(sorted[mid].at<=time)lo=mid+1;else hi=mid;
            }
            for(int i=lo-1;i>=0&&time-sorted[i].at<=5400;i--)
                if(sorted[i].station==station)return sorted[i];
            return null;
        }
        internal Report current;
        internal float wet;
        internal List<Report> readings=new();
        internal ParisWeather(string folder,LiveLocation location){
            stations=location.stations;
            endpoint="https://aviationweather.gov/api/data/metar?ids="+stations+"&format=json&hours=48";
            file=Path.Combine(folder,"weather.json");
            for(int i=0;i<windows.Length;i++)try{
                string cache=Cache(i);
                if(!File.Exists(cache))continue;
                windows[i]=Parse(File.ReadAllText(cache));
                due[i]=new DateTimeOffset(File.GetLastWriteTimeUtc(cache)).ToUnixTimeSeconds()+3*3600;
            }catch(Exception e){Debug.LogWarning("Live Paris · weather cache · "+e.Message);}
            Combine();
        }
        internal List<Report> Parse(string raw){
            using var stream=System.Runtime.Serialization.Json.JsonReaderWriterFactory.CreateJsonReader(
                Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
            var list=new List<Report>();
            foreach(var item in XElement.Load(stream).Elements("item")){
                string Read(string k)=>item.Element(k)?.Value??"";
                float Number(string k,float fallback=0)=>float.TryParse(Read(k).TrimEnd('+'),NumberStyles.Float,
                    CultureInfo.InvariantCulture,out float f)&&float.IsFinite(f)?f:fallback;
                if(!long.TryParse(Read("obsTime"),out long stamp)||Read("icaoId").Length!=4||!stations.Contains(Read("icaoId")))continue;
                float temp=Number("temp",-200);
                if(temp< -65||temp>60)continue;
                string wx=Read("wxString"),cover=Read("cover");
                bool snow=wx.Contains("SN")||wx.Contains("SG");
                bool precip=snow||wx.Contains("RA")||wx.Contains("DZ")||wx.Contains("PL");
                float rain=!precip?0:wx.Contains("+")?1:wx.Contains("-")?.34f:.71f;
                float fog=wx.Contains("FG")?1:wx.Contains("BR")?.55f:0;
                float km=Number("visib",6.214f)*1.609344f;
                float cloud=cover switch{"OVC" or "VV"=>1,"BKN"=>.8f,"SCT"=>.45f,"FEW"=>.2f,_=>0};
                list.Add(new Report{station=Read("icaoId"),at=stamp,temperature=temp,cloud=Max(cloud,fog,rain),
                    wind=Clamp(Number("wspd"),0,150)*1.852f,direction=Number("wdir",-1),rain=rain,
                    visibility=km,mist=Max(fog,1-InverseLerp(.25f,6,km)),snow=snow?1:0,
                    condition=wx.Contains("TS")?"Thunderstorm":snow?"Snow":wx.Contains("DZ")?"Drizzle":
                        precip?"Rain":fog>.8f?"Fog":fog>0?"Mist":cloud>.9f?"Overcast":cloud>.6f?"Cloudy":cloud>0?"Partly cloudy":"Clear"});
            }
            if(list.Count==0)throw new InvalidDataException("No local airport observations");
            list.Sort((a,b)=>a.at.CompareTo(b.at));
            return list;
        }
        internal void Select(double time){
            current=null;wet=0;
            int Priority(string code)=>-stations.IndexOf(code,StringComparison.Ordinal);
            for(int i=readings.Count-1;i>=0;i--){
                var r=readings[i];double age=time-r.at;
                if(age<0)continue;
                if(age>7200)break;
                if(age<=5400&&(current==null||r.at==current.at&&Priority(r.station)>Priority(current.station)))current=r;
                if(r.rain>0)wet=Max(wet,(1-(float)age/7200)*Max(.55f,r.rain));
            }
        }
        internal void Tick(double now,double time,bool online){
            bool busy=feed.Busy;
            feed.Poll(now);
            if(busy&&!feed.Busy&&feed.issue!=null&&feed.issue!="Quota limit")feed.next=Math.Min(feed.next,now+75);
            if(online&&feed.Due(now))feed.Begin(endpoint,now,600,raw=>{
                var reports=Parse(raw);
                if(reports[^1].at<now-86400||reports[^1].at>now+300||readings.Count>0&&reports[^1].at<readings[^1].at)throw new InvalidDataException("Stale METAR response");
                try{File.WriteAllText(file,raw);}catch(IOException){}catch(UnauthorizedAccessException){}
                return ()=>{windows[0]=reports;Combine();};
            });
            backfill.Poll(now);
            if(online&&!feed.Busy&&feed.issue!="Quota limit"&&backfill.Due(now)){
                for(int i=1;i<=3;i++){
                    if(now<due[i])continue;
                    int index=i;
                    due[i]=now+300;
                    long end=(long)now-43*3600*i;
                    string at=DateTimeOffset.FromUnixTimeSeconds(end).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture);
                    backfill.Begin(endpoint+"&date="+at,now,1,raw=>{
                        var reports=Parse(raw);
                        if(reports[^1].at>end+300||reports[^1].at<end-86400)throw new InvalidDataException("Wrong METAR window");
                        try{File.WriteAllText(Cache(index),raw);}catch(IOException){}catch(UnauthorizedAccessException){}
                        return ()=>{windows[index]=reports;due[index]=now+3*3600;Combine();};
                    });
                    break;
                }
            }
            Select(time);
        }
        public void Dispose(){backfill.Dispose();feed.Dispose();}
    }
}
