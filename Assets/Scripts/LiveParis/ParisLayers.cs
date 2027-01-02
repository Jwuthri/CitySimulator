using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;

namespace Haven
{
    // Only the catalogue is installed. One spatial query at a time, explicitly
    // requested from the map. No device location, keystrokes or save data sent.
    internal sealed class ParisLayers : IDisposable
    {
        [Serializable] sealed class Index {public Layer[] layers;}
        [Serializable] internal sealed class Layer
        {
            public string host,id,title,publisher,license,date,theme,alias,point,rechecked;
            public string[] keys,labels;
            public bool nearby;
            [NonSerialized] internal string search;
            internal bool Mapped=>!string.IsNullOrEmpty(point);
            internal string Name=>string.IsNullOrEmpty(alias)?title:alias;
            internal string Source=>$"https://{host}/explore/dataset/{id}/information/";
            internal string Query(Vector3 at,int start){
                string location=point+", geom'POINT("+ParisGeo.LonLat(at)+")'";
                string select=point+" as location";
                for(int i=0;i<keys.Length;i++)select+=", "+keys[i]+" as f"+i;
                return $"https://{host}/api/explore/v2.1/catalog/datasets/{id}/records?limit=100&offset={start}"+
                    "&where="+Uri.EscapeDataString($"within_distance({location}, 10000m)")+
                    "&order_by="+Uri.EscapeDataString($"distance({location})")+"&select="+Uri.EscapeDataString(select);
            }
        }
        internal sealed class Place
        {
            internal Vector3 position;
            internal string title,summary;
            internal int available,ports,factPage;
            internal List<(string label,string value)> facts=new();
        }
        internal Layer[] catalog;
        internal List<Layer> matches=new();
        internal List<Place> places=new();
        internal Layer active;
        internal Place selected;
        internal ParisFeed feed=new("Map layers");
        internal string search="";
        internal bool typing,all,nearby;
        internal int page,offset,total;
        internal Vector3 origin;
        internal ParisLayers(string directory,string seed){
            catalog=JsonUtility.FromJson<Index>(File.ReadAllText(Path.Combine(directory,"ParisLayers.json"))).layers;
            // Upgrade only recovered links in older catalogues, including offline
            // users. Preserve the player's edition, mapped queries and metadata.
            if(directory!=seed){
                var updates=new Dictionary<(string,string),Layer>();
                foreach(var layer in JsonUtility.FromJson<Index>(File.ReadAllText(Path.Combine(seed,"ParisLayers.json"))).layers)
                    if(layer.Mapped&&!string.IsNullOrEmpty(layer.rechecked))updates[(layer.host,layer.id)]=layer;
                foreach(var row in catalog){
                    if(row.Mapped||!updates.TryGetValue((row.host,row.id),out var layer))continue;
                    if(string.CompareOrdinal(row.date,layer.date)>0)continue;
                    row.keys=layer.keys;row.labels=layer.labels;row.point=layer.point;row.nearby=layer.nearby;
                }
            }
            foreach(var l in catalog)l.search=Fold($"{l.title} {l.alias} {l.theme} {l.id} {l.host} {l.publisher}");
            Filter();
        }
        static string Fold(string s){
            var result=new StringBuilder();
            foreach(char c in s.Normalize(NormalizationForm.FormD))
                if(CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark)
                    result.Append(char.IsLetterOrDigit(c)?char.ToLowerInvariant(c):' ');
            return result.ToString();
        }
        internal void Filter(){
            page=0;matches.Clear();
            var words=Fold(search).Split(' ',StringSplitOptions.RemoveEmptyEntries);
            foreach(var layer in catalog)
                if((nearby?layer.nearby:all||layer.Mapped)&&Array.TrueForAll(words,word=>layer.search.Contains(word)))matches.Add(layer);
        }
        internal void Clear(){
            feed.Dispose();active=null;selected=null;places.Clear();typing=false;
        }
        internal void Load(Layer layer,Vector3 center,int start,double now){
            if(layer.Mapped&&feed.issue=="Quota limit"&&now<feed.next&&feed.name==layer.host){
                active=layer;places.Clear();selected=null;typing=false;total=0;return;
            }
            Clear();feed=new ParisFeed(layer.host);
            active=layer;origin=center;offset=start;total=0;
            if(!layer.Mapped)return;
            feed.Begin(layer.Query(center,start),now,0,raw=>{
                var snapshot=Parse(layer,raw,out var count);
                return ()=>{places=snapshot;total=count;};
            });
        }
        internal static List<Place> Parse(Layer layer,string raw,out int count){
            using var json=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
            var doc=XElement.Load(json);
            count=(int)doc.Element("total_count");
            var items=new List<Place>();
            var stations=new Dictionary<Vector3,Place>();
            bool charging=layer.id=="belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel";
            foreach(var row in doc.Element("results").Elements("item")){
                var pos=row.Element("location");
                if(pos?.Element("lat")==null||pos.Element("lon")==null)continue;
                var p=new Place{position=ParisGeo.World((double)pos.Element("lat"),(double)pos.Element("lon"))};
                if(charging){
                    // Multiple connectors share one station. Keep the original
                    // connector IDs, states and timestamps within this batch.
                    if(!stations.TryGetValue(p.position,out var station)){
                        station=p;stations.Add(p.position,station);items.Add(station);
                        station.title=(string)row.Element("f0")??layer.Name;
                    }
                    string status=(string)row.Element("f1");
                    if(string.Equals(status,"Disponible",StringComparison.OrdinalIgnoreCase))station.available++;
                    station.ports++;
                    string update=(string)row.Element("f2");
                    if(DateTimeOffset.TryParse(update,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var date))
                        update=ParisGeo.Local(date).ToString("dd MMM HH:mm",CultureInfo.InvariantCulture);
                    station.facts.Add(((string)row.Element("f3")??"Connector",status+"   ·   "+update));
                    station.summary=$"{station.available} of {station.ports} listed connectors available";
                    continue;
                }
                for(int i=0;i<layer.keys.Length;i++){
                    string v=row.Element("f"+i)?.Value.Trim();
                    if(string.IsNullOrEmpty(v))continue;
                    v=v[..Math.Min(v.Length,180)].Replace('\n',' ').Replace('\r',' ').Replace('<','‹').Replace('>','›');
                    p.facts.Add((layer.labels[i],v));
                }
                p.title=p.facts.Count>0?p.facts[0].value:layer.Name;
                p.summary=p.facts.Count>1?p.facts[1].label.Replace('_',' ')+"   ·   "+p.facts[1].value:ParisGeo.Coordinates(p.position);
                items.Add(p);
            }
            foreach(var station in stations.Values)
                station.facts.Insert(0,("In this batch",station.summary));
            return items;
        }
        public void Dispose()=>Clear();
    }
}
