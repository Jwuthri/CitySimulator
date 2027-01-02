using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using Row=Haven.CityPulse.Row;

namespace Haven
{
    // One calendar for the real-time viewer and the independent city clock.
    // Keep the date of each announcement. A city day is never a repeating strike.
    internal sealed class ParisAgenda
    {
        readonly Dictionary<string,(long stamp,CityPulse.Sheet sheet)> files=new();
        internal CityPulse.Sheet Source(string name)=>files.TryGetValue(name,out var file)?file.sheet:null;
        internal readonly List<Row> rows=new();
        internal int revision;
        double next;
        static readonly (string name,int hours)[] sources={
            ("stadiums",72),("civic",6),("idfm",1),("events",0),("acled",0),("agenda",48)
        };
        internal void Read(string root,double now){
            if(now<next)return;
            next=now+5;
            bool changed=false;
            foreach(var (name,hours) in sources){
                var file=new FileInfo(Path.Combine(root,name+".json"));
                if(!file.Exists||file.Length>4000000){
                    changed|=files.Remove(name);continue;
                }
                long stamp=file.LastWriteTimeUtc.Ticks;
                if(!files.TryGetValue(name,out var f)||f.stamp!=stamp){
                    try{
                        var sheet=JsonUtility.FromJson<CityPulse.Sheet>(File.ReadAllText(file.FullName));
                        if(sheet?.rows==null||sheet.rows.Length>12000)throw new InvalidDataException();
                        files[name]=f=(stamp,sheet);changed=true;
                    }catch(Exception ex){
                        Debug.LogWarning("Paris calendar · "+name+" · "+ex.Message);
                        files[name]=f=(stamp,null);changed=true;
                    }
                }
                if(hours>0&&f.sheet!=null&&(now-f.sheet.received>hours*3600||now<f.sheet.received-60)){
                    files[name]=(stamp,null);changed=true;
                }
            }
            if(!changed)return;
            rows.Clear();revision++;
            foreach(var (name,_) in sources){
                if(!files.TryGetValue(name,out var f)||f.sheet==null)continue;
                foreach(var q in f.sheet.rows){
                    if(q==null||string.IsNullOrWhiteSpace(q.text)||q.at<1||q.until<=q.at||q.until>4102444800L||
                       !(q.lat>48.45&&q.lat<49.25&&q.lon>1.7&&q.lon<2.95)||!(q.value>0&&q.value<=5))continue;
                    if(name=="acled")q.historical=true;
                    q.point=ParisGeo.World(q.lat,q.lon);
                    q.source=name=="events"?"Local file":q.source??"Paris";
                    if(string.IsNullOrEmpty(q.kind))q.kind="event";
                    if(q.route!=null&&q.route.Length>=4&&q.route.Length<=512&&q.route.Length%2==0){
                        var path=new List<Vector3>();
                        for(int i=0;i<q.route.Length;i+=2)
                            if(q.route[i]>48.45&&q.route[i]<49.25&&q.route[i+1]>1.7&&q.route[i+1]<2.95)
                                path.Add(ParisGeo.World(q.route[i],q.route[i+1]));
                        if(path.Count*2==q.route.Length)q.path=path.ToArray();
                    }
                    // Prefer the venue over an overlapping ticket reseller listing.
                    if(name=="agenda"&&rows.Exists(r=>r.kind is "football" or "stadium"&&
                        Math.Abs(r.at-q.at)<10800&&(r.point-q.point).sqrMagnitude<250*250))continue;
                    rows.Add(q);
                }
            }
            rows.Sort((a,b)=>a.at.CompareTo(b.at));
        }
    }

    internal sealed partial class ParisMobility
    {
        internal sealed class Window
        {
            internal Row row;
            internal float start,end,section;
            internal int nine,ten;
            internal bool Stadium=>row.kind is "football" or "stadium";
            internal bool Loss=>row.kind is "strike" or "disruption";
            internal bool Major=>Stadium||Loss||row.kind is "march" or "riot" or "rally" or "concert";
            internal float Lead=>Stadium?150:Loss?0:60;
            internal float Tail=>Stadium?80:45;
            internal bool During(float m)=>m>=start&&m<end;
            internal float Wave(float m){
                if(m<start)return Lead==0?0:Clamp01(1-(start-m)/Lead);
                if(m>=end)return Clamp01(1-(m-end)/Tail);
                if(Loss||row.kind is "riot" or "march")return 1;
                float low=Stadium?.12f:.54f;
                return Lerp(1,low,Clamp01(Min(m-start,end-m)/22));
            }
            internal Vector3 Point(float m){
                var path=row.path;
                if(path==null)return row.point;
                float progress=InverseLerp(start,end,m)*(path.Length-1);
                int i=Min(path.Length-2,(int)progress);
                return Vector3.Lerp(path[i],path[i+1],progress-i);
            }
            internal bool Serves(string code){
                if(!string.IsNullOrEmpty(row.line))return code==row.line;
                if(Stadium&&row.point.x<0)return code is "M9" or "M10";
                if(Stadium&&row.point.z>8176)return code is "M13" or "M14" or "RER B" or "RER D";
                return false;
            }
            // Off-grid stadium traffic enters the central map on the connecting corridors.
            internal Vector3 Gateway(float m){
                var p=Point(m);
                if(Stadium&&p.x<0)return ParisGeo.World(48.8467,2.272);
                if(Stadium&&p.z>8176)return ParisGeo.World(48.895,2.359);
                return p;
            }
            internal float Reach=>Stadium?1550:Major?760:460;
            internal float Strength(Vector3 p,float m){
                float w=Wave(m);
                if(w<=0)return 0;
                if(row.area)return w*(Loss?.8f:.15f);
                float d=(p-Point(m)).sqrMagnitude;
                if(Stadium)d=Min(d,(p-Gateway(m)).sqrMagnitude);
                return w*row.value*Clamp01(1-d/(Reach*Reach));
            }
        }
        internal ParisWalks walks;
        internal readonly ParisAgenda cache=new();
        internal readonly List<Window> today=new();
        internal readonly HashSet<int> closed=new();
        internal readonly Dictionary<int,int> pressure=new();
        internal readonly List<(Vector3 point,float gain,float cars)> hotspots=new();
        internal DateTime date;
        readonly DateTime epoch;
        readonly CitySim city;
        internal Window scenario;
        internal int active,wide,peak,version,blocked,visitors,regional,scenarioDay;
        internal bool open,off,dirty=true;
        int dailySignature;
        int Signature(ParisAgenda agenda,DateTime day){
            var signature=new HashCode();
            foreach(var row in agenda.rows){
                if(row.historical||Local(row.at,day)>=1590||Local(row.until,day)<=-80)continue;
                signature.Add(row.at);signature.Add(row.until);signature.Add(row.kind);signature.Add(row.line);
                signature.Add(row.point);signature.Add(row.value);signature.Add(row.area);
                if(row.path!=null)foreach(var point in row.path)signature.Add(point);
            }
            return signature.ToHashCode();
        }
        internal int selected;
        internal bool all;
        internal readonly List<Row> choices=new();
        readonly List<Row> notices=new();
        int feedVersion=-1;
        string reportKeys="";
        internal void Reports(ParisFeeds data){
            if(data==null||data.Replay||data.revision==feedVersion)return;
            feedVersion=data.revision;
            var current=new List<Row>();
            string keys="";
            foreach(var r in data.reports){
                string text=(r.note??"").ToLowerInvariant();
                bool riot=text.Contains("émeute")||text.Contains("emeute")||text.Contains("violences urbaines");
                bool march=text.Contains("manifestation")||text.Contains("cortège");
                bool strike=text.Contains("grève")||text.Contains("mouvement social");
                if(!riot&&!march&&!strike)continue;
                keys+=r.key+"|"+r.until.ToUnixTimeSeconds()+"|"+text;
                // A road notice is evidence of local disruption only. Never
                // extrapolate a citywide transit strike from a blocked road.
                current.Add(new Row{kind=riot?"riot":march?"march":"rally",point=r.position,report=true,
                    text=ParisTitle(r),source=r.provider+" · road report",value=2,
                    at=r.from.ToUnixTimeSeconds(),until=Math.Min(r.until.ToUnixTimeSeconds(),(long)data.now+7200)});
            }
            if(keys==reportKeys)return;
            reportKeys=keys;notices.Clear();notices.AddRange(current);dirty=true;
            static string ParisTitle(ParisIncident r)=>string.IsNullOrEmpty(r.road)?r.note:r.road+" · "+r.note;
        }
        internal void Choices(){
            choices.Clear();choices.AddRange(notices);
            if(prior==null)return;
            foreach(var q in prior.rows){
                if(!all&&(q.historical||string.IsNullOrEmpty(q.kind)||q.kind=="event"||Local(q.until,date)<0))continue;
                choices.Add(q);
            }
            if(choices.Count==0&&!all)foreach(var q in prior.rows)if(!q.historical&&Local(q.until,date)>=0)choices.Add(q);
        }
        int lastDay=-1,calendar=-1,minute=-1,reports=-1;
        ParisAgenda prior;
        internal ParisMobility(CitySim city,DateTime? startDate=null){
            this.city=city;
            var args=Environment.GetCommandLineArgs();
            int replay=Array.IndexOf(args,"-parisHistoryDay");
            if(!startDate.HasValue&&replay>=0&&replay+1<args.Length&&DateTime.TryParseExact(args[replay+1],"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out var selected)){
                startDate=selected;historical=true;
            }
            epoch=(startDate??ParisGeo.Local(DateTimeOffset.UtcNow).Date).Date.AddDays(-city.State.Day);
        }
        internal void Read(ParisAgenda agenda){
            if(agenda==null){
                agenda=cache;
                agenda.Read(Path.Combine(Application.persistentDataPath,"LiveParis","History","5"),DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            }
            if(prior!=agenda||calendar!=agenda.revision){
                calendar=agenda.revision;prior=agenda;
                if(lastDay<0||!off&&Signature(agenda,date)!=dailySignature)dirty=true;
                else Choices();
            }
        }
        internal IReadOnlyList<Row> Calendar=>prior.rows;
        static float Local(long stamp,DateTime date)=>(float)(ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(stamp)).DateTime-date).TotalMinutes;
        internal bool Prepare(int day){
            if(day==lastDay&&!dirty)return false;
            lastDay=day;dirty=false;date=epoch.AddDays(day);
            today.Clear();minute=-1;version++;
            Choices();
            if(prior!=null)dailySignature=Signature(prior,date);
            if(!off&&prior!=null)foreach(var q in prior.rows){
                if(q.historical)continue;
                float start=Local(q.at,date),end=Local(q.until,date);
                if(start>=1590||end<=-80)continue;
                var w=new Window{row=q,start=start,end=Max(start+1,end)};
                if(w.start-w.Lead<1440&&w.end+w.Tail>0)today.Add(w);
            }
            if(!off)foreach(var q in notices){
                float a=Local(q.at,date),b=Local(q.until,date);
                if(a<1440&&b>0)today.Add(new Window{row=q,start=a,end=b});
            }
            if(scenario!=null){
                int offset=(day-scenarioDay)*1440;
                if(scenario.end+scenario.Tail<=offset)scenario=null;
                else today.Add(new Window{row=scenario.row,start=scenario.start-offset,end=scenario.end-offset});
            }
            SeasonDay();
            PlanSurface();
            return true;
        }
        internal void TryNow(Row q,float now){
            float duration=Clamp((q.until-q.at)/60f,30,1440);
            float start=now+(q.kind is "football" or "stadium" or "concert"?25:-5);
            scenario=new Window{row=q,start=start,end=start+duration};
            scenarioDay=city.State.Day;dirty=true;
        }
        internal static Row Sample(string kind){
            var rep=ParisGeo.World(48.8675,2.3639);
            var q=new Row{kind=kind,source="Scenario",point=rep,value=2,until=7200};
            switch(kind){
                case "football":q.text="Football · Parc des Princes";q.point=ParisGeo.World(48.8414,2.253);q.value=3;q.until=6900;break;
                case "stadium":q.text="Concert · Stade de France";q.point=ParisGeo.World(48.9245,2.3601);q.value=3;q.until=9000;break;
                case "strike":q.text="Grève · public transport";q.area=true;q.until=28800;break;
                case "march":q.text="Manifestation · République to Bastille";
                    q.path=new[]{rep,ParisGeo.World(48.864,2.367),ParisGeo.World(48.8591,2.3701),ParisGeo.World(48.8532,2.3691)};break;
                case "riot":q.text="Émeute · République";q.value=2.6f;break;
                case "concert":q.text="Concert · Bercy";q.point=ParisGeo.World(48.8386,2.3785);break;
                default:q.text="Festival · Hôtel de Ville";q.point=ParisGeo.World(48.8566,2.3522);break;
            }
            return q;
        }

        // Modest, additive local pressure. Street searches use only the current
        // closure set. The daily passenger planner samples each scheduled call.
        internal void Update(float m,TrafficMonitor roads,ParisFeeds data){
            int now=FloorToInt(m),rev=data?.revision??0;
            if(now==minute&&rev==reports)return;
            if(scenario!=null&&m+(lastDay-scenarioDay)*1440>=scenario.end+scenario.Tail)scenario=null;
            if(minute/3!=now/3)version++;
            minute=now;reports=rev;active=wide=peak=0;
            pressure.Clear();closed.Clear();hotspots.Clear();ApplyDiversions(now);
            int h=Clamp(now/60,0,23);SurfaceHour(h);BusSnapshot(now);MeasureRoads(h);WorkTraffic(now);
            foreach(var w in today){
                if(w.section>0)continue;
                float wave=w.Wave(m);
                if(wave<=0)continue;
                active++;
                if(w.row.area){
                    wide=Min(45,wide+CeilToInt(wave*(w.Loss?(string.IsNullOrEmpty(w.row.line)?36:6):3)));
                    continue;
                }
                var p=w.Gateway(m);
                bool block=w.During(m)&&!w.row.report&&(w.row.kind=="riot"||w.row.kind=="march"&&w.row.path!=null);
                int load=CeilToInt(wave*w.row.value*(w.Major?25:13));
                // Keep the walking crowd independent of vehicle throughput.
                bool calibrated=Parc(w)&&Data!=null;
                int cars=calibrated?CeilToInt(load*parcPeak):load;
                hotspots.Add((p,load,cars));
                if(w.Stadium&&p!=w.Point(m))hotspots.Add((w.Point(m),load,cars));
                Add(p,w.Reach,cars,block?95:0,unmeasuredOnly:calibrated);
            }
            if(!off&&data!=null&&!data.Replay&&date==data.local.Date){
                foreach(var r in data.reports){
                    if(r.kind=="Cycle works")continue;
                    string note=(r.note??"").ToLowerInvariant();
                    bool unrest=note.Contains("émeute")||note.Contains("emeute")||note.Contains("violences urbaines");
                    bool march=note.Contains("manifestation")||note.Contains("cortège");
                    if(!unrest&&!march&&(r.kind is "Crash" or "Closure" or "Queue" or "Roadworks"))
                        Add(r.position,180,17,0);
                }
                foreach(var arc in data.arcs)if(arc.Closed&&!ParisWorld.Outside(arc.center))
                    closed.Add(MappedStreets.TileAt(arc.center));
            }
            city.localParis?.AddPressure(pressure);
            closed.UnionWith(emergencyBlocks);
            roads.EventClosures(closed);
        }
        void Add(Vector3 p,float radius,int amount,int closure,Dictionary<int,int> target=null,bool unmeasuredOnly=false){
            target??=pressure;
            int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16),r=CeilToInt(radius/16);
            for(int j=Max(0,z-r);j<=Min(Grid.N-1,z+r);j++)
            for(int i=Max(0,x-r);i<=Min(Grid.N-1,x+r);i++){
                float d=(Grid.Pos(i,j)-p).sqrMagnitude;
                if(d>=radius*radius)continue;
                int tile=Grid.Index(i,j);
                if(d<closure*closure)closed.Add(tile);
                if(city.Tiles[tile].kind!=Kind.Road)continue;
                if(unmeasuredOnly&&measuredRoads.ContainsKey(tile))continue;
                target.TryGetValue(tile,out int old);
                int load=Min(100,old+CeilToInt(amount*(1-d/(radius*radius))));
                target[tile]=load;peak=Max(peak,load);
            }
        }
        internal int Road(int tile)=>closed.Contains(tile)?100:wide+BusQueue(tile)+(pressure.TryGetValue(tile,out var n)?n:0)
            +(pickupTraffic.TryGetValue(tile,out var taxi)?taxi:0);
        internal float Footfall(Vector3 p){
            float value=wide*.0005f+WalkingDiversions(p)+SurfaceFoot(p);
            foreach(var h in hotspots)value+=h.gain*.003f*Clamp01(1-(p-h.point).sqrMagnitude/160000);
            return value*(1-.32f*stress[Clamp(minute/60,0,23)]);
        }
        internal int Cars(Vector3 p){
            float score=wide;
            foreach(var h in hotspots)score+=h.cars*Clamp01(1-(p-h.point).sqrMagnitude/2250000);
            return Clamp(RoundToInt(score),0,90);
        }
        internal int Headway(int slot,string code,int usual){
            if(usual==0)return 0;
            foreach(var w in today)
                if(w.section==0&&w.Loss&&(string.IsNullOrEmpty(w.row.line)||w.Serves(code))&&(w.During(510)||w.During(1050)))
                    return Min(90,usual*(w.row.kind=="strike"?4:2));
            // Mode choice compares half-headways. Price the expected extra
            // wait here without changing the actual operating frequency.
            var data=city.Region?.entries;
            var path=data?.Pattern(slot);
            if(path==null||path.Length==0)return usual;
            data.Select(date);
            int seats=city.MetroSeats[slot];
            if(seats<=0)return usual;
            int capacity=seats+Passengers.Aisle*(seats/54);
            float missed=0;
            for(int peak=510;peak<=1050;peak+=540){
                int extra=0;
                foreach(var w in today)
                    if(!w.Loss&&w.Serves(code))extra+=CeilToInt(w.Wave(peak)*seats*.27f);
                foreach(int link in path){
                    int demand=data.Estimate(link,peak,seats,true).riding+extra;
                    missed+=Clamp(demand/(float)capacity-1,0,2);
                }
            }
            return usual+RoundToInt(usual*missed/path.Length);
        }
    }

    public sealed partial class CitySim
    {
        internal ParisMobility mobility;
    }
}
