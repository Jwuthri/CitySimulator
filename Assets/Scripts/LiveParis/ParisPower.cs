using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Haven
{
    // RTE éCO2mix regional series, Île-de-France (11). The source publishes
    // empty quarter-hours in advance. Never turn a null MW reading into zero.
    internal sealed class ParisPower : IDisposable
    {
        const string Url="https://odre.opendatasoft.com/api/explore/v2.1/catalog/datasets/eco2mix-regional-tr/records?"+
            "select=code_insee_region,date_heure,consommation,ech_physiques&where=code_insee_region%3D%2711%27"+
            "%20AND%20consommation%20IS%20NOT%20NULL%20AND%20ech_physiques%20IS%20NOT%20NULL&order_by=date_heure%20DESC&limit=4";
        internal readonly ParisFeed feed=new("RTE");
        internal DateTimeOffset at;
        internal int demand,exchange;
        internal static (DateTimeOffset,int,int) Parse(string raw,double now){
            using var json=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
            var rows=XElement.Load(json).Element("results");
            foreach(var row in rows.Elements("item")){
                if((string)row.Element("code_insee_region")!="11"||
                   !DateTimeOffset.TryParse((string)row.Element("date_heure"),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var time)||
                   time.ToUnixTimeSeconds()>now||!int.TryParse((string)row.Element("consommation"),out int load)||load<0||
                   !int.TryParse((string)row.Element("ech_physiques"),out int flow))continue;
                return (ParisGeo.Local(time),load,flow);
            }
            throw new InvalidDataException("No complete regional power reading");
        }
        internal void Tick(double now,bool online){
            feed.Poll(now);
            if(online&&feed.Due(now))feed.Begin(Url,now,3600,raw=>{
                var sample=Parse(raw,now);
                return ()=>{(at,demand,exchange)=sample;};
            });
        }
        internal bool Recent(double now)=>at!=default&&demand>0&&now>=at.ToUnixTimeSeconds()&&now-at.ToUnixTimeSeconds()<=10800;
        internal string Reading(double now){
            if(at==default)return "RTE   ·   "+feed.Status(now);
            if(!Recent(now))return "RTE   ·   No recent regional reading";
            return $"{at:HH:mm}   {demand:N0} MW used   ·   {Math.Abs((long)exchange):N0} MW net {(exchange<0?"out":"in")}";
        }
        public void Dispose()=>feed.Dispose();
    }
}
