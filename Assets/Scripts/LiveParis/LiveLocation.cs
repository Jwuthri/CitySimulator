using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Runtime.Serialization.Json;
using System.Xml.Linq;
using UnityEngine;

namespace Haven
{
    internal sealed class LiveLocation
    {
        internal readonly int id,offset;
        internal readonly double lat,lon;
        internal readonly string name,stations,bikes,operatorName;
        internal bool Paris=>id==5;
        internal static readonly LiveLocation[] Cities={
            new(5,"Paris",48.859,2.326,1,"LFPB,LFPO,LFPG",null,"Île-de-France Mobilités"),
            new(6,"San Francisco",37.7849,-122.4116,-8,"KSFO,KOAK,KSQL","bay-wheels","Muni · BART"),
            new(7,"New York",40.747,-73.986,-5,"KLGA,KEWR,KJFK","citi-bike-nyc","MTA · NYC Ferry"),
            new(8,"London",51.5102,-.1076,0,"EGLC,EGLL,EGKB","santander-cycles","TfL · GB Transit"),
            new(9,"Tokyo",35.6811,139.7561,9,"RJTT,RJAA,RJTY","docomo-cycle-tokyo","Toei · ODPT"),
            new(10,"Barcelona",41.3939,2.1648,1,"LEBL,LELL,LEGE","bicing","FGC · TRAM"),
            new(11,"Dubai",25.198,55.273,4,"OMDB,OMDW,OMSJ","dubai-careem-bike","RTA · Dubai Pulse"),
            new(12,"Amsterdam",52.3728,4.8936,1,"EHAM,EHRD",null,"Weather and aviation")
        };
        LiveLocation(int id,string name,double lat,double lon,int offset,string metar,string bikes,string op){
            this.id=id;this.name=name;this.lat=lat;this.lon=lon;this.offset=offset;
            stations=metar;this.bikes=bikes;operatorName=op;
        }
        internal string Air=>FormattableString.Invariant($"https://api.adsb.lol/v2/point/{lat}/{lon}/65");
        internal DateTimeOffset Local(DateTimeOffset utc){
            if(Paris||id==10||id==12)return ParisGeo.Local(utc);
            int zone=offset;
            if(id==8)zone=ParisGeo.Local(utc).Offset.Hours-1;
            if(id is 6 or 7){
                DateTimeOffset Sunday(int month,int first,int hour){
                    var day=new DateTimeOffset(utc.UtcDateTime.Year,month,first,hour,0,0,TimeSpan.Zero);
                    return day.AddDays((7-(int)day.DayOfWeek)%7);
                }
                if(utc>=Sunday(3,8,2-zone)&&utc<Sunday(11,1,1-zone))zone++;
            }
            return utc.ToOffset(TimeSpan.FromHours(zone));
        }
        double Radius=>6378137*Math.Cos(lat*Math.PI/180);
        static double Mercator(double angle)=>Math.Log(Math.Tan(Math.PI/4+angle*Math.PI/360));
        internal Vector3 World(double north,double east,float height=0)=>new(
            4088+(float)(Radius*(east-lon)*Math.PI/180),height,4088+(float)(Radius*(Mercator(north)-Mercator(lat))));
        internal string Coordinates(Vector3 p){
            double north=360/Math.PI*Math.Atan(Math.Exp((p.z-4088)/Radius+Mercator(lat)))-90;
            double east=lon+(p.x-4088)/Radius*180/Math.PI;
            return FormattableString.Invariant($"{north:F4}°   {east:F4}°");
        }
        internal string EventsUrl=>id switch{
            6=>"https://media.chp.ca.gov/sa_xml/sa.xml",
            7=>"https://data.cityofnewyork.us/resource/i6b5-j7bu.json?$limit=5000",
            9=>TrafficUrl(),
            8=>"https://api.tfl.gov.uk/Road/all/Disruption",
            _=>null};
        internal int Interval=>id switch{7=>3600,9=>300,5=>300,_=>180};
        internal int Expiry=>id switch{5=>1200,7=>7200,9=>900,_=>600};
        internal string Provider=>id switch{6=>"CHP",7=>"NYC DOT",8=>"TfL",9=>"MLIT / JARTIC",12=>"Amsterdam",_=>"Paris"};
        string TrafficUrl(){
            var t=Local(DateTimeOffset.UtcNow).AddMinutes(-20);
            string clock=t.AddMinutes(-t.Minute%5).ToString("yyyyMMddHHmm",CultureInfo.InvariantCulture);
            string filter=$"時間コード={clock} AND BBOX(ジオメトリ,139.59,35.53,139.92,35.83,'EPSG:4326')";
            return "https://api.jartic-open-traffic.org/geoserver?service=WFS&version=2.0.0&request=GetFeature"+
                "&typeNames=t_travospublic_measure_5m&srsName=EPSG:4326&outputFormat=application/json&exceptions=application/json&cql_filter="+
                Uri.EscapeDataString(filter);
        }
        static XElement Json(string raw){
            using var reader=JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(raw),XmlDictionaryReaderQuotas.Max);
            return XElement.Load(reader);
        }
        [Serializable] sealed class TfL {public Disruption[] items;}
        [Serializable] sealed class Disruption {public string id,point,category,subCategory,comments,startDateTime,endDateTime;}
        static IEnumerable<Disruption> LondonReports(string raw){
            if(!raw.TrimStart().StartsWith("<",StringComparison.Ordinal))
                return JsonUtility.FromJson<TfL>("{\"items\":"+raw+"}").items;
            // The public endpoint can serve cached XML even with a JSON Accept header.
            var root=XElement.Parse(raw);
            if(root.Name.LocalName!="ArrayOfRoadDisruption")throw new InvalidDataException("Unexpected TfL data");
            return root.Elements().Select(item=>{
                string Read(string key)=>item.Elements().FirstOrDefault(x=>
                    string.Equals(x.Name.LocalName,key,StringComparison.OrdinalIgnoreCase))?.Value;
                return new Disruption{id=Read("id"),point=Read("point"),comments=Read("comments"),category=Read("category"),
                    subCategory=Read("subCategory"),startDateTime=Read("startDateTime"),endDateTime=Read("endDateTime")};
            });
        }
        internal List<ParisIncident> Events(string raw,DateTimeOffset utc){
            var list=new List<ParisIncident>();
            void Add(string key,Vector3 p,string note,string road,string kind,DateTimeOffset start,DateTimeOffset end){
                if(ParisGeo.Km(p)>60||end<=utc)return;
                list.Add(new ParisIncident{key=key,position=p,points=new[]{p},note=note,road=road,provider=Provider,
                    kind=kind,from=start,until=end});
            }
            if(id==6){
                foreach(var item in XElement.Parse(raw).Descendants("Log")){
                    string Read(string k)=>item.Element(k)?.Value.Trim('"')??"";
                    var pair=Read("LATLON").Split(':');
                    if(pair.Length!=2||!int.TryParse(pair[0],out int a)||!int.TryParse(pair[1],out int b))continue;
                    string type=Read("LogType");
                    Add(item.Attribute("ID")?.Value,World(a/1e6,-Math.Abs(b/1e6)),type,Read("Location"),
                        type.Contains("Collision")?"Crash":type.Contains("Closure")?"Closure":"Notice",utc,DateTimeOffset.MaxValue);
                }
            }else if(id==7){
                DateTimeOffset Midnight(DateTime day){
                    var noon=new DateTimeOffset(day.Date.AddHours(12),TimeSpan.Zero);
                    return new DateTimeOffset(day.Date,Local(noon).Offset);
                }
                foreach(var row in Json(raw).Elements("item")){
                    string Read(string key)=>row.Element(key)?.Value??"";
                    if(!DateTime.TryParse(Read("work_start_date"),out var from)||!DateTime.TryParse(Read("work_end_date"),out var until))continue;
                    var path=row.Element("the_geom")?.Element("coordinates")?.Element("item");
                    if(path==null)continue;
                    var points=path.Elements("item").Select(p=>World((double)p.Elements().Last(),(double)p.Elements().First())).ToArray();
                    if(points.Length<2||ParisGeo.Km(points[0])>40)continue;
                    list.Add(new ParisIncident{key=Read("uniqueid"),provider=Provider,kind="Roadworks",road=Read("onstreetname"),
                        note="Permitted closure · "+Read("fromstreetname")+" to "+Read("tostreetname")+" · "+Read("purpose"),
                        from=Midnight(from),until=Midnight(until.AddDays(1)),points=points,position=ParisGeo.Midpoint(points)});
                }
                if(list.Count==0)throw new InvalidDataException("No DOT work records");
            }else if(id==9){
                foreach(var row in Json(raw).Element("features").Elements("item")){
                    // JsonReader maps keys such as Japanese field names to <item item="...">.
                    var props=new Dictionary<string,string>();
                    foreach(var field in row.Element("properties").Elements()){
                        string key=field.Attributes().FirstOrDefault(a=>a.Name.LocalName=="item")?.Value??field.Name.LocalName;
                        props[XmlConvert.DecodeName(key)]=field.Value;
                    }
                    var xy=row.Element("geometry").Element("coordinates").Element("item");
                    int Count(string dir){
                        int n=0;
                        foreach(var pair in props){
                            if(!pair.Key.StartsWith(dir,StringComparison.Ordinal))continue;
                            if(pair.Key.EndsWith("欠測")&&pair.Value!="0")return -1;
                            if(pair.Key.EndsWith("交通量")&&int.TryParse(pair.Value,out int count))n+=count;
                        }
                        return n;
                    }
                    int up=Count("上り"),down=Count("下り");
                    if(up<0||down<0||!DateTime.TryParseExact(props["時間コード"],"yyyyMMddHHmm",CultureInfo.InvariantCulture,
                       DateTimeStyles.None,out var t))continue;
                    var date=new DateTimeOffset(t,TimeSpan.FromHours(9));
                    Add(row.Element("id").Value,World((double)xy.Elements().Last(),(double)xy.Elements().First()),
                        $"5 min ending {t:HH:mm} JST   ·   Direction 1   {up}   /   Direction 2   {down}   ·   Indicative volume",
                        $"Station {props["常時観測点コード"]}",$"{up+down} veh",date,date.AddMinutes(45));
                }
                if(list.Count==0)throw new InvalidDataException("No valid Tokyo traffic readings");
            }else if(id==8){
                foreach(var item in LondonReports(raw)){
                    if(string.IsNullOrEmpty(item.point))continue;
                    var coords=item.point.Trim('[',']').Split(',');
                    bool Read(int j,out double result)=>double.TryParse(coords[j],NumberStyles.Float,CultureInfo.InvariantCulture,out result);
                    if(coords.Length!=2||!Read(0,out double east)||!Read(1,out double north))continue;
                    if(!DateTimeOffset.TryParse(item.startDateTime,out var start))start=utc;
                    if(!DateTimeOffset.TryParse(item.endDateTime,out var end))end=DateTimeOffset.MaxValue;
                    Add(item.id,World(north,east),item.comments??"",item.subCategory??item.category??"Road event",
                        item.category=="Works"?"Roadworks":item.subCategory=="Collision"?"Crash":"Notice",start,end);
                }
            }
            return list;
        }
    }
}
