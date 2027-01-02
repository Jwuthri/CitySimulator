using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The same local Web Mercator scale and origin as Tools/Maps/regions.py.
    internal static class ParisGeo
    {
        const double Rad=Math.PI/180, Lat=48.859, Lon=2.326;
        static readonly double radius=6378137*Math.Cos(Lat*Rad), origin=Mercator(Lat);
        static double Mercator(double lat)=>Math.Log(Math.Tan((90+lat)*Rad*.5));
        internal static Vector3 World(double lat,double lon,float y=0)=>new(
            4088+(float)(radius*(lon-Lon)*Rad), y,4088+(float)(radius*(Mercator(lat)-origin)));
        internal static readonly Vector3 Centre=World(Lat,Lon);
        internal static float Km(Vector3 p)=>new Vector2(p.x-4088,p.z-4088).magnitude*.001f;
        internal static string LonLat(Vector3 p){
            double lat=2*Math.Atan(Math.Exp((p.z-4088)/radius+origin))/Rad-90;
            double lon=(p.x-4088)/(radius*Rad)+Lon;
            return FormattableString.Invariant($"{lon:F5} {lat:F5}");
        }
        internal static string Coordinates(Vector3 p){
            double lat=2*Math.Atan(Math.Exp((p.z-4088)/radius+origin))/Rad-90;
            double lon=(p.x-4088)/(radius*Rad)+Lon;
            return FormattableString.Invariant($"{lat:F4}° N   {lon:F4}° E");
        }
        internal static Vector3 Midpoint(Vector3[] p){
            float total=0;
            for(int i=1;i<p.Length;i++)total+=Vector3.Distance(p[i-1],p[i]);
            float d=total/2;
            for(int i=1;i<p.Length;i++){
                float length=Vector3.Distance(p[i-1],p[i]);
                if(length>0&&d<=length)return Vector3.Lerp(p[i-1],p[i],d/length);
                d-=length;
            }
            return p[0];
        }

        // Modern Europe/Paris rules, including the two distinct October 02:00 hours.
        // Unity's embedded Mono can lack the host IANA database.
        static DateTimeOffset Switch(int year,int month){
            var last=new DateTimeOffset(year,month,31,1,0,0,TimeSpan.Zero);
            return last.AddDays(-(int)last.DayOfWeek);
        }
        internal static DateTimeOffset Local(DateTimeOffset instant){
            int y=instant.UtcDateTime.Year;
            return instant.ToOffset(TimeSpan.FromHours(instant>=Switch(y,3)&&instant<Switch(y,10)?2:1));
        }
        internal static int Hour(DateTimeOffset time)=>(((int)time.DayOfWeek+6)%7)*24+time.Hour;
        // Match the start of the hour on the Paris clock, then request the
        // counter's UTC end stamp. A change of clocks can shift the UTC hour.
        internal static DateTimeOffset? LastWeekEnd(DateTimeOffset utc,int weeks=1){
            var local=Local(utc);
            DateTime target=local.Date.AddDays(-7*weeks).AddHours(local.Hour);
            // Prefer the current offset if last week's 02:00 occurred twice.
            var start=new DateTimeOffset(target,local.Offset);
            if(Local(start).DateTime!=target){
                start=start.AddHours(local.Offset.Hours==2?1:-1);
                // Last Sunday's spring-forward gap has no matching reading.
                if(Local(start).DateTime!=target)return null;
            }
            return start.ToUniversalTime().AddHours(1);
        }
    }

    internal readonly struct ParisReading
    {
        internal readonly int count,level;
        internal readonly float occupancy;
        internal readonly bool simulated;
        internal readonly float delay;
        internal bool Valid=>level>=0&&level<=3&&(count>0||occupancy>0||simulated);
        internal ParisReading(int count,float occupancy,int level,float delay=-1){
            simulated=delay>=0;this.delay=delay;
            this.count=count;this.occupancy=occupancy;this.level=level;
        }
    }

    internal sealed class ParisArc
    {
        internal int id;
        internal string name;
        internal Vector3[] points;
        internal Vector3 center;
        internal Vector3? lane;
        internal Vector3 Focus=>lane??center;
        internal string Heading{
            get{
                var d=points[^1]-points[0];
                return (RoundToInt(Atan2(d.x,d.z)*Rad2Deg/45)&7) switch{
                    0=>"N",1=>"NE",2=>"E",3=>"SE",4=>"S",5=>"SW",6=>"W",_=>"NW"};
            }
        }
        internal readonly ParisReading[] week=new ParisReading[168];
        internal ParisReading current;
        internal bool fromLastWeek,fromComparable;
        internal ParisIncident impact;
        internal float FreeKmh=>name.StartsWith("BP ")||name.StartsWith("AI ")||name.StartsWith("SI ")?50:30;
        internal bool Closed=>impact?.kind=="Closure";
        internal int Level=>Closed?4:impact!=null?Max(impact.kind=="Roadworks"?1:2,current.level):current.level;
        internal static List<ParisArc> Read(string path,out DateTime monday){
            using var b=new BinaryReader(File.OpenRead(path));
            if(b.ReadUInt32()!=0x3143504c)throw new InvalidDataException("Paris counter format");
            monday=DateTime.ParseExact(b.ReadInt32().ToString(),"yyyyMMdd",CultureInfo.InvariantCulture);
            int n=b.ReadInt32();
            var arcs=new List<ParisArc>(n);
            for(int i=0;i<n;i++){
                var a=new ParisArc{id=b.ReadInt32()};
                int len=b.ReadUInt16(),size=b.ReadUInt16();
                a.name=System.Text.Encoding.UTF8.GetString(b.ReadBytes(len));
                a.points=new Vector3[size];
                for(int j=0;j<size;j++){
                    double lon=b.ReadInt32()*1e-7,lat=b.ReadInt32()*1e-7;
                    a.points[j]=ParisGeo.World(lat,lon);
                }
                a.center=ParisGeo.Midpoint(a.points);
                for(int h=0;h<168;h++)a.week[h]=new ParisReading(b.ReadUInt16(),b.ReadUInt16()*.01f,b.ReadByte());
                arcs.Add(a);
            }
            return arcs;
        }
    }

    internal sealed class ParisIncident
    {
        internal string key,kind,road,note,provider;
        internal DateTimeOffset from,until;
        internal Vector3[] points;
        internal Vector3 position;
        internal bool both;
        internal int Rank=>kind switch {"Crash"=>0,"Hazard"=>1,"Queue"=>2,"Closure"=>3,"Roadworks"=>5,_=>4};
        internal bool Active(DateTimeOffset utc)=>from<=utc&&utc<until;
    }

    internal sealed class ParisFlight
    {
        internal string key,call,type,runway;
        internal float bearing,knots,feet,climb,roll;
        internal Vector3 position,velocity;
        internal double timestamp;
        internal ParisFlight previous;
        internal List<Vector3> trail;
        internal Vector3 correction;
        internal double received;
        internal float priorYaw;
        // Advance on a single timeline. Blend the residual from each new
        // fix away over five seconds and freeze after 30 s without a fix.
        internal Vector3 At(double now,out float yaw){
            float u=previous==null?1:SmoothStep(0,1,(float)(now-received)/5);
            yaw=LerpAngle(priorYaw,bearing,u);
            var p=position+velocity*Clamp((float)(now-timestamp),0,30)+correction*(1-u);
            p.y=Max(10,p.y);
            return p;
        }
    }

    internal static class ParisData
    {
        internal const string AirURL="https://api.adsb.lol/v2/point/48.859/2.326/65";
        internal const string BaseURL="https://opendata.paris.fr/api/explore/v2.1/catalog/datasets/";
        internal const string CycleURL=BaseURL+"chantiers-perturbants/exports/json?select=identifiant,voie,statut,impact_circulation_detail,geo_point_2d,date_debut,date_fin";
        internal const string CityURL=BaseURL+"circulation_evenement/exports/json";
        internal const string RoadURL="https://tipi.bison-fute.gouv.fr/bison-fute-ouvert/publicationsDIR/Evenementiel-DIR/grt/RRN/content.xml";
        internal static string CountURL(DateTimeOffset[] ends){
            var filter=string.Join(" or ",ends.Select(end=>"t_1h=date'"+end.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'",CultureInfo.InvariantCulture)+"'"));
            return BaseURL+"comptages-routiers-permanents/exports/json?select=iu_ac%2Cq%2Ck%2Cetat_trafic%2Cetat_barre%2Ct_1h&where="+
                Uri.EscapeDataString($"({filter}) and q is not null and k is not null");
        }
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static bool Time(string value,out DateTimeOffset time)=>DateTimeOffset.TryParse(value,Inv,DateTimeStyles.AssumeUniversal,out time);
        static bool Number(string s,out double d)=>double.TryParse(s,NumberStyles.Float,Inv,out d)&&!double.IsNaN(d)&&!double.IsInfinity(d);
        static string Clean(string s,int max=120){
            s=(s??"").Replace('_',' ').Replace('\n',' ').Replace('\r',' ').Trim();
            return s.Length>max?s.Substring(0,max-1)+"…":s;
        }
#pragma warning disable 0649
        [Serializable] sealed class ArcRow { public string iu_ac,etat_trafic,etat_barre,t_1h; public float q,k; }
        [Serializable] sealed class CityRow { public string id,starttime,endtime,description,type,street,polyline,direction; }
        [Serializable] sealed class Works { public Work[] rows; }
        [Serializable] sealed class Work {
            public string identifiant,voie,statut,impact_circulation_detail,date_debut,date_fin;
            public Location geo_point_2d;
        }
        [Serializable] sealed class Location { public double lon,lat; }
        [Serializable] sealed class Counts { public ArcRow[] rows; }
        [Serializable] sealed class Events { public CityRow[] rows; }
        [Serializable] sealed class Air { public double now; public Aircraft[] ac; }
        [Serializable] sealed class Aircraft {
            public string hex,flight,t;
            public double lat,lon;
            public float alt_baro,alt_geom,track,gs,geom_rate,baro_rate,seen_pos,roll;
        }
#pragma warning restore 0649
        static string Wrap(string raw){
            if(!raw.TrimStart().StartsWith("["))throw new InvalidDataException("Expected an array");
            return "{\"rows\":"+raw+"}";
        }
        internal static Dictionary<int,ParisReading> Traffic(string raw,DateTimeOffset[] ends,out DateTimeOffset end){
            end=default;
            var data=new Dictionary<int,ParisReading>();
            // Responses can be unordered. Keep a single most recent valid survey
            // so the label and all its directed road sections share one date.
            foreach(var r in JsonUtility.FromJson<Counts>(Wrap(raw)).rows){
                if(!int.TryParse(r.iu_ac,out int id)||!Time(r.t_1h,out var t)||t<end||Array.IndexOf(ends,t)<0||
                    r.etat_barre!="Ouvert"||!(r.q>=0&&r.q<=15000&&r.k>=0&&r.k<=100))continue;
                int level=r.etat_trafic switch {"Fluide"=>0,"Pré-saturé"=>1,"Saturé"=>2,"Bloqué"=>3,_=>-1};
                var reading=new ParisReading(RoundToInt(r.q),r.k,level);
                if(!reading.Valid)continue;
                if(t>end){end=t;data.Clear();}
                data[id]=reading;
            }
            return data;
        }
        internal static List<ParisIncident> City(string raw){
            var result=new List<ParisIncident>();
            foreach(var r in JsonUtility.FromJson<Events>(Wrap(raw)).rows){
                if(string.IsNullOrEmpty(r.id)||string.IsNullOrWhiteSpace(r.polyline)||!Time(r.starttime,out var from))continue;
                var until=DateTimeOffset.MaxValue;
                if(!string.IsNullOrEmpty(r.endtime)&&!Time(r.endtime,out until))continue;
                var xy=r.polyline.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                var line=new List<Vector3>();
                for(int i=0;i+1<xy.Length;i+=2)
                    if(Number(xy[i],out double lat)&&Number(xy[i+1],out double lon)&&lat>48&&lat<50&&lon>1&&lon<4)
                        line.Add(ParisGeo.World(lat,lon));
                if(line.Count==0||line.Count*2!=xy.Length)continue;
                string kind=r.type switch {"CONSTRUCTION"=>"Roadworks","ROAD_CLOSED"=>"Closure","ACCIDENT"=>"Crash",
                    "JAM"=>"Queue","HAZARD"=>"Hazard",_=>"Restriction"};
                var points=line.ToArray();
                result.Add(new ParisIncident{key="paris/"+r.id,road=Clean(r.street),note=Clean(r.description,270),
                    kind=kind,provider="Ville de Paris",points=points,position=ParisGeo.Midpoint(points),from=from,until=until,both=r.direction=="BOTH_DIRECTIONS"});
            }
            return result;
        }

        internal static List<ParisIncident> CycleWorks(string raw){
            var results=new List<ParisIncident>();
            foreach(var w in JsonUtility.FromJson<Works>(Wrap(raw)).rows){
                var note=w.impact_circulation_detail?.ToLowerInvariant()??"";
                if(w.geo_point_2d==null||string.IsNullOrEmpty(w.identifiant)||
                    w.statut is not ("En cours" or "Prolongé")||(!note.Contains("cycl")&&!note.Contains("vélo")))continue;
                if(!Time(w.date_debut,out var first)||!Time(w.date_fin,out var last))continue;
                var point=ParisGeo.World(w.geo_point_2d.lat,w.geo_point_2d.lon);
                // Dates are inclusive civil days. Convert each separately for DST.
                last=last.AddDays(1);
                results.Add(new ParisIncident{key="cycle/"+w.identifiant,kind="Cycle works",road=Clean(w.voie),
                    note=Clean(w.impact_circulation_detail,270),provider="Ville de Paris · Chantiers",
                    points=new[]{point},position=point,from=first-ParisGeo.Local(first).Offset,until=last-ParisGeo.Local(last).Offset});
            }
            return results;
        }

        internal static List<ParisFlight> Flights(string raw,double now,out double stamp,LiveLocation location=null){
            location??=LiveLocation.Cities[0];
            // readsb uses a string in the altitude field for surface targets.
            var data=JsonUtility.FromJson<Air>(raw.Replace("\"ground\"","-9999"));
            if(data?.ac==null)throw new InvalidDataException("Aircraft feed format");
            stamp=data.now>1e11?data.now*.001:data.now;
            if(Math.Abs(now-stamp)>120)throw new InvalidDataException("Aircraft sample expired");
            var result=new List<ParisFlight>();
            foreach(var f in data.ac){
                if(string.IsNullOrEmpty(f.hex)||f.t=="TWR"||f.alt_baro<0||f.seen_pos>45||f.gs<15||f.gs>800||
                    Math.Abs(f.lat-location.lat)>1.3||Math.Abs(f.lon-location.lon)>2.2)continue;
                float feet=f.alt_geom>0?f.alt_geom:f.alt_baro;
                if(feet<100||feet>65000)continue;
                float climb=f.geom_rate!=0?f.geom_rate:f.baro_rate;
                var p=location.World(f.lat,f.lon,Max(10,feet*.3048f-(location.Paris?40:0)));
                var v=new Vector3(Sin(f.track*Deg2Rad),0,Cos(f.track*Deg2Rad))*(f.gs*.514444f)+Vector3.up*(climb*.00508f);
                result.Add(new ParisFlight{key=f.hex,call=Clean(string.IsNullOrWhiteSpace(f.flight)?f.hex.ToUpperInvariant():f.flight,12),
                    type=Clean(f.t,8),position=p,velocity=v,bearing=f.track,knots=f.gs,feet=feet,climb=climb,
                    roll=Clamp(-f.roll,-40,40),timestamp=stamp-f.seen_pos});
            }
            return result;
        }

        static string Field(XElement root,string key)=>root.Descendants().FirstOrDefault(x=>x.Name.LocalName==key)?.Value;
        static string Kind(XElement record){
            string type=record.Attribute(XName.Get("type","http://www.w3.org/2001/XMLSchema-instance"))?.Value.Split(':').Last();
            return type switch {
                "Accident"=>"Crash","AbnormalTraffic"=>"Queue","VehicleObstruction" or "EnvironmentalObstruction" or
                "GeneralObstruction" or "AnimalPresenceObstruction" or "InfrastructureDamageObstruction"=>"Hazard",
                "ConstructionWorks" or "MaintenanceWorks"=>"Roadworks","ReroutingManagement"=>"Diversion",
                "RoadOrCarriagewayOrLaneManagement"=>Field(record,"roadOrCarriagewayOrLaneManagementType") is
                    "roadClosed" or "carriagewayClosed"?"Closure":"Restriction",
                "SpeedManagement"=>"Speed limit",_=>"Advisory"};
        }

        internal static List<ParisIncident> Roads(string raw,DateTimeOffset now,out DateTimeOffset published){
            using var input=XmlReader.Create(new StringReader(raw),new XmlReaderSettings{
                DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16000000});
            var doc=XDocument.Load(input).Root;
            if(!Time(Field(doc,"publicationTime"),out published)&&!Time(Field(doc,"subscriptionStartTime"),out published))
                throw new InvalidDataException("Road bulletin has no date");
            if(Math.Abs((now-published).TotalMinutes)>30)return null; // publish the timestamp only
            var result=new List<ParisIncident>();
            foreach(var situation in doc.Descendants().Where(x=>x.Name.LocalName=="situation")){
                if(Field(situation,"informationStatus") is "test" or "exercise")continue;
                ParisIncident chosen=null;
                foreach(var r in situation.Elements().Where(x=>x.Name.LocalName=="situationRecord")){
                    if(Field(r,"validityStatus")=="suspended"||!Time(Field(r,"overallStartTime"),out var from))continue;
                    if(!Time(Field(r,"overallEndTime"),out var until))until=DateTimeOffset.MaxValue;
                    if(until<=now||from>now)continue;
                    var coords=r.Descendants().FirstOrDefault(x=>x.Elements().Any(c=>c.Name.LocalName=="latitude")&&x.Elements().Any(c=>c.Name.LocalName=="longitude"));
                    if(coords==null||!Number(Field(coords,"latitude"),out var lat)||!Number(Field(coords,"longitude"),out var lon)||
                        lat<48||lat>50||lon<1||lon>4)continue;
                    var pos=ParisGeo.World(lat,lon);
                    if(ParisGeo.Km(pos)>60)continue;
                    string road=Field(r,"roadNumber")??Field(r,"roadName")??"Île-de-France";
                    string area=r.Descendants().FirstOrDefault(x=>x.Value=="townName")?.Parent?.Descendants()
                        .FirstOrDefault(x=>x.Name.LocalName=="value")?.Value;
                    string note=Field(r,"accidentType")??Field(r,"vehicleObstructionType")??Field(r,"abnormalTrafficType")??
                        Field(r,"roadOrCarriagewayOrLaneManagementType")??Field(r,"comment")??"";
                    var next=new ParisIncident{key="dir/"+situation.Attribute("id")?.Value,kind=Kind(r),position=pos,
                        road=Clean(road+(area==null?"":" · "+area)),note=Clean(note,270),provider="Bison Futé",
                        from=from,until=until,points=new[]{pos}};
                    if(chosen==null||next.Rank<chosen.Rank)chosen=next;
                }
                if(chosen!=null)result.Add(chosen);
            }
            return result;
        }
    }
}
