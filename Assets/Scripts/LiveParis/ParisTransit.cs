using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Timetabled vehicles are independent of the city's economic clock. The
    // compiled feed retains the service calendar, exceptions and times past 24:00.
    internal sealed partial class ParisTransit
    {
        // Persisted indices shared with Tools/Maps/live_transit.py.
        internal const int Metro=0,Rer=1,Bus=2,Tram=3,Transilien=4,Tgv=5,Ter=6,Intercites=7,Eurostar=8,ModeCount=9;
        internal static readonly string[] Names={"Métro","RER","Bus","Tram","Transilien","TGV","TER","Intercités","Eurostar"};
        internal sealed class Line
        {
            internal int mode,colour;
            internal string name;
            internal bool ferry,international;
            internal bool Mainline=>mode>=Tgv;
            internal string Label=>Mainline?name switch{
                "Nuit"=>"Intercités de nuit","IC"=>"Intercités","Lyria"=>"TGV Lyria",_=>name
            }:ferry?"Ferry "+name:international&&mode==Transilien?"Rail "+name:Names[mode]+" "+name;
            internal bool Regional=>Mainline||mode is Rer or Transilien;
            internal bool TramTrain=>mode==Tram&&name is "T4" or "T11" or "T12" or "T13" or "T14";
            internal int active;
        }
        internal sealed class Path
        {
            internal Line line;
            internal Vector3[] points,bearing,sourcePoints;
            internal float[] sourceLength;
            internal float surveyStart,surveyEnd;
            internal List<(float exit,float entry)> excursions;
            internal bool Outside(float m){
                if(bearing==null)return false;
                if(m<surveyStart||m>surveyEnd)return true;
                if(excursions!=null)foreach(var gap in excursions)
                    if(m>gap.exit&&m<gap.entry)return true;
                return false;
            }
            internal Vector3 Heading(float m,float distance){
                if(bearing==null)return Tangent(m,distance);
                int j=Array.BinarySearch(length,m);
                if(j>=0)return bearing[j];
                j=~j;
                if(j==0)return bearing[0];
                if(j==length.Length)return bearing[^1];
                return Vector3.Lerp(bearing[j-1],bearing[j],InverseLerp(length[j-1],length[j],m)).normalized;
            }
            internal float[] length,at;
            internal string[] stops;
            internal string origin,destination;
            internal bool inbound;
            internal string Hall=>inbound?destination:origin;
            // Running-time profile shared with live_trains.py. The first few
            // kilometres through a terminus are much slower than open line.
            static readonly float[] breaks={0,1500,6000,13000,22000,65000};
            static readonly float[] conventional={45,80,105,130,145},fast={45,90,120,155,280};
            float Profile(float x,bool inverse){
                var speeds=line.mode is Tgv or Eurostar?fast:conventional;
                float k=0;
                for(int j=0;j<speeds.Length;j++){
                    float slope=speeds[j]/3.6f;
                    float width=breaks[j+1]-breaks[j];
                    if(inverse){
                        if(x<=k+width/slope)return breaks[j]+(x-k)*slope;
                    }else if(x<=breaks[j+1])return k+(x-breaks[j])/slope;
                    k+=width/slope;
                }
                return inverse?breaks[^1]:k;
            }
            internal float Run(float from,float to,float fraction){
                if(!line.Mainline)return Lerp(from,to,fraction);
                float len=at[^1];
                float a=Profile(inbound?len-from:from,false),b=Profile(inbound?len-to:to,false);
                float m=Profile(Lerp(a,b,fraction),true);
                return inbound?len-m:m;
            }
            internal Vector3 Point(float m){
                bool external=Outside(m);
                var length=external?sourceLength:this.length;
                var points=external?sourcePoints:this.points;
                int j=Array.BinarySearch(length,m);
                if(j>=0)return points[j];
                j=~j;
                if(j==0)return points[0];
                if(j>=length.Length)return points[^1];
                return Vector3.LerpUnclamped(points[j-1],points[j],(m-length[j-1])/(length[j]-length[j-1]));
            }
            internal Vector3 Tangent(float m,float d)=>(Point(m+d)-Point(m-d)).normalized;
        }
        readonly struct Trip
        {
            internal readonly Path path;
            internal readonly ulong days;
            internal readonly int start,duration,times;
            internal Trip(Path path,BinaryReader reader){
                this.path=path;
                days=reader.ReadUInt64();
                start=reader.ReadInt32();
                duration=reader.ReadUInt16();
                if(path.line.Mainline){
                    reader.ReadInt32(); // train number
                    int entry=reader.ReadUInt16(),exit=reader.ReadUInt16();
                    start+=entry;duration-=entry+exit;
                    if(duration<=0)throw new InvalidDataException("Invalid rail approach");
                }
                times=(int)reader.BaseStream.Position;
                reader.BaseStream.Position+=4*(path.at.Length-2);
            }
        }
        internal sealed class Ride
        {
            internal Path path;
            internal Line Line=>path.line;
            internal string Destination=>path.destination??path.stops[^1];
            internal int number,entry,exit,delay;
            internal int ParisTime=>scheduled+(path.inbound?RoundToInt(arrival[^1]):0);
            internal string OtherEnd=>path.inbound?path.origin:Destination;
            internal bool VisibleStop(int i)=>!(i==0&&entry>0||i==arrival.Length-1&&exit>0);
            internal string Stop=>path.stops[call];
            internal Vector3 position;
            internal int call;
            internal bool stopped;
            internal float metres,remaining;
            internal float[] arrival,departure;
            internal double start,end;
            internal int scheduled;
            internal int NextTime=>scheduled+RoundToInt(stopped?departure[call]:arrival[call]);
            internal static string Clock(int t)=>$"{t/3600%24:00}:{t/60%60:00}:{t%60:00}";

            internal void Move(double now){
                float elapsed=(float)(now-start);
                while(call+1<arrival.Length&&elapsed>departure[call])call++;
                stopped=elapsed>=arrival[call]||call==0;
                remaining=Max(0,(stopped?departure[call]:arrival[call])-elapsed);
                if(stopped)metres=path.at[call];
                else{
                    bool entering=call==1&&entry>0, leaving=call==arrival.Length-1&&exit>0;
                    float from=entering?entry:departure[call-1];
                    float duration=arrival[call]-(leaving?exit:0)-from;
                    float t=Clamp01((elapsed-from)/duration);
                    // Trapezoidal speed profile with short acceleration and
                    // braking windows. Always reach the actual stop on time.
                    float ramp=Min(.32f,(Line.mode switch{Bus=>5f,Tram=>7f,Transilien=>18f,>=Tgv=>30f,_=>12f})/duration);
                    float up=entering?0:ramp,down=leaving?0:ramp,area=1-(up+down)*.5f;
                    float u=t<up?t*t/(2*up):t>1-down?area-(1-t)*(1-t)/(2*down):t-up*.5f;
                    metres=path.Run(path.at[call-1],path.at[call],u/area);
                }
                position=path.Point(metres);
            }
        }

        internal readonly List<Path> busPaths=new();
        internal void FitBuses(HeavyRoads roads){
            if(roads==null||busPaths.Count==0)return;
            var time=System.Diagnostics.Stopwatch.StartNew();
            var planner=roads.WithCoachGraph();
            int workers=Min(5,1+busPaths.Count/50);
            var groups=new HeavyRoads[workers];
            System.Threading.Tasks.Parallel.For(0,workers,i=>{
                var search=groups[i]=planner.Fork();
                for(int j=i*busPaths.Count/workers;j<(i+1)*busPaths.Count/workers;j++){
                    var path=busPaths[j];
                    try{search.Match(path);}
                    catch(Exception ex){
                        // A malformed route must not take down every other
                        // line in this feed. Report it and fail the audit.
                        search.misses++;
                        Debug.LogWarning($"Bus match failed {path.line.name} {ex}");
                    }
                }
            });
            foreach(var search in groups){
                roads.busPaths+=search.busPaths;roads.matchedPaths+=search.matchedPaths;
                roads.busLinks+=search.busLinks;roads.misses+=search.misses;
            }
            Debug.Log($"Bus street fit paths={roads.busPaths} matched={roads.matchedPaths} links={roads.busLinks} misses={roads.misses} ms={time.ElapsedMilliseconds}");
        }
        internal readonly Line[] lines;
        internal readonly List<Ride> active=new(6000);
        internal readonly int[] counts=new int[ModeCount];
        internal readonly DateTime first,last;
        internal DateTime serviceDate;
        internal bool archive;
        readonly DateTime epoch;
        readonly Trip[] trips;
        readonly byte[] raw;
        readonly List<(int id,double start,int delay)> starts=new(18000);
        double nextHour=double.MinValue,previous=double.MinValue;
        int cursor;
        static string Text(BinaryReader r)=>System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        readonly LiveLocation location;
        internal ParisTransit(string source,LiveLocation city=null){
            location=city??LiveLocation.Cities[0];
            // Retain the packed stop-time offsets instead of millions of objects.
            using var file=File.OpenRead(source);
            file.Seek(-4,SeekOrigin.End);
            int size=new BinaryReader(file).ReadInt32();
            if(size<20||size>160000000)throw new InvalidDataException("Invalid timetable size");
            file.Position=0;
            raw=new byte[size];
            using(var gz=new GZipStream(file,CompressionMode.Decompress)){
                int pos=0;
                while(pos<size){
                    int n=gz.Read(raw,pos,size-pos);
                    if(n<=0)throw new EndOfStreamException("Truncated timetable");
                    pos+=n;
                }
                if(gz.ReadByte()!=-1)throw new InvalidDataException("Unexpected timetable length");
            }
            using var r=new BinaryReader(new MemoryStream(raw,false));
            int version=r.ReadInt32();
            bool mainline=version==0x3254504c;
            if(!mainline&&version!=0x3154504c)throw new InvalidDataException("Invalid timetable version");
            epoch=DateTime.ParseExact(r.ReadInt32().ToString(),"yyyyMMdd",CultureInfo.InvariantCulture);
            first=epoch.AddDays(r.ReadByte());last=epoch.AddDays(r.ReadByte());
            lines=new Line[r.ReadUInt16()];
            for(int i=0;i<lines.Length;i++){
                int mode=r.ReadByte();
                if(mode>=ModeCount||mainline!=(mode>=Tgv))throw new InvalidDataException("Unknown transit mode");
                lines[i]=new Line{mode=mode,international=!location.Paris,ferry=!location.Paris&&mode==Rer,colour=r.ReadInt32(),name=Text(r)};
            }
            int paths=r.ReadInt32(),k=0;
            trips=new Trip[r.ReadInt32()];
            var names=new Dictionary<string,string>();
            for(int i=0;i<paths;i++){
                var p=new Path{line=lines[r.ReadUInt16()]};
                int n=r.ReadUInt16(),calls=r.ReadUInt16();
                if(mainline){p.inbound=r.ReadBoolean();p.origin=Text(r);p.destination=Text(r);}
                p.points=new Vector3[n];p.length=new float[n];
                for(int j=0;j<n;j++){
                    p.points[j]=new Vector3(r.ReadSingle(),0,r.ReadSingle());
                    if(j>0)p.length[j]=p.length[j-1]+Vector3.Distance(p.points[j-1],p.points[j]);
                }
                p.at=new float[calls];p.stops=new string[calls];
                for(int j=0;j<calls;j++){
                    var label=Text(r);
                    if(!names.TryGetValue(label,out p.stops[j]))names[label]=p.stops[j]=label;
                    p.at[j]=r.ReadSingle();
                }
                int count=r.ReadInt32();
                if(p.line.mode==Bus&&count>0)busPaths.Add(p);
                for(int j=0;j<count;j++)trips[k++]=new Trip(p,r);
            }
            if(k!=trips.Length||r.BaseStream.Position!=raw.Length)throw new InvalidDataException("Incomplete timetable");
        }

        // GTFS measures elapsed time from local noon minus twelve hours, even
        // on the two days when Paris changes clocks.
        double Anchor(DateTime day){
            var noon=new DateTimeOffset(day.AddHours(12),TimeSpan.Zero);
            return noon.ToUnixTimeSeconds()-43200-location.Local(noon).Offset.TotalSeconds;
        }
        CityPulse.Sheet observations;
        readonly Dictionary<(int date,int number),CityPulse.Row> trains=new();
        readonly Dictionary<Line,CityPulse.Row> corrections=new();
        // Only interruptions affect scheduled service. A game crowd changes
        // capacity in the city, never a reported GTFS departure time.
        int eventVersion=-1;
        readonly HashSet<Line> reduced=new();
        internal void Interruptions(CityPulse pulse){
            if(eventVersion==pulse.version)return;
            eventVersion=pulse.version;
            if(pulse.losses.Count==0&&reduced.Count==0)return;
            reduced.Clear();nextHour=double.MinValue;
            foreach(var w in pulse.losses)foreach(var line in lines){
                if(line.mode is not (Metro or Rer or Bus or Tram))continue;
                string code=line.mode==Metro?"M"+line.name:"RER "+line.name;
                if(string.IsNullOrEmpty(w.row.line)||line.mode is Metro or Rer&&w.Serves(code))reduced.Add(line);
            }
        }
        internal bool Reduced(Line line)=>!archive&&reduced.Contains(line);
        internal void Observe(CityPulse.Sheet doc){
            if(observations==doc)return;
            observations=doc;
            if((doc?.adjust==null||doc.adjust.Length==0)&&trains.Count==0&&corrections.Count==0)return;
            trains.Clear();corrections.Clear();nextHour=double.MinValue;
            if(doc?.adjust==null)return;
            foreach(var q in doc.adjust){
                if(q.train>0){
                    var key=(q.day,q.train);
                    if(!trains.TryGetValue(key,out var prior)||!prior.cancel)trains[key]=q;
                    continue;
                }
                foreach(var line in lines){
                    if(line.Mainline||line.mode==Bus||line.ferry)continue;
                    if(string.Equals(line.name,q.text,StringComparison.OrdinalIgnoreCase)
                       ||string.Equals(line.name,q.text+" line",StringComparison.OrdinalIgnoreCase))corrections[line]=q;
                }
            }
        }
        void Reindex(DateTime day,double now){
            active.Clear();starts.Clear();cursor=0;
            foreach(var line in lines)line.active=0;
            Array.Clear(counts,0,counts.Length);
            archive=day<first||day>last;
            serviceDate=day;
            if(archive){
                // Use a complete archived week, with the same weekday.
                serviceDate=last.AddDays(-((int)last.DayOfWeek-(int)day.DayOfWeek+7)%7);
            }
            nextHour=(Math.Floor(now/3600)+1)*3600;
            // Include late services from the preceding night, and a next-day
            // service whose GTFS anchor may precede midnight at the clock change.
            for(int d=-1;d<=1;d++){
                double anchor=Anchor(day.AddDays(d));
                int bit=(serviceDate.AddDays(d)-epoch).Days;
                if(bit<0||bit>=64||anchor>=nextHour)continue;
                ulong key=1UL<<bit;
                var runDay=day.AddDays(d);
                int date=runDay.Year*10000+runDay.Month*100+runDay.Day;
                for(int i=0;i<trips.Length;i++){
                    ref readonly var t=ref trips[i];
                    if((key&t.days)==0)continue;
                    CityPulse.Row update=null;
                    if(!archive){
                        if(t.path.line.Mainline && trains.Count>0)
                            trains.TryGetValue((date,BitConverter.ToInt32(raw,t.times-8)),out update);
                        else if(corrections.Count>0)corrections.TryGetValue(t.path.line,out update);
                    }
                    if(update?.cancel==true)continue;
                    if(Reduced(t.path.line)&&(Geo.Hash((uint)i)&3)==0)continue;
                    int delay=update?.delay??0;
                    double start=anchor+t.start+delay;
                    if(start<nextHour&&start+t.duration>now)starts.Add((i,start,delay));
                }
            }
            starts.Sort((a,b)=>a.start!=b.start?a.start.CompareTo(b.start):a.id.CompareTo(b.id));
        }
        Ride Begin(int index,double start){
            ref readonly var t=ref trips[index];
            int n=t.path.at.Length;
            var v=new Ride{path=t.path,scheduled=t.start,start=start,end=start+t.duration,
                arrival=new float[n],departure=new float[n]};
            if(t.path.line.Mainline){
                v.number=BitConverter.ToInt32(raw,t.times-8);
                v.entry=BitConverter.ToUInt16(raw,t.times-4);
                v.exit=BitConverter.ToUInt16(raw,t.times-2);
                v.scheduled-=v.entry;v.start-=v.entry;
            }
            for(int i=1,j=t.times;i<n-1;i++,j+=4){
                v.arrival[i]=BitConverter.ToUInt16(raw,j);
                v.departure[i]=BitConverter.ToUInt16(raw,j+2);
            }
            v.arrival[^1]=v.departure[^1]=t.duration+v.entry+v.exit;
            // Some operators round several adjacent calls to the same minute.
            // Distribute interior calls over the surrounding timed interval.
            for(int i=0;i<n-1;i++){
                if(v.departure[i]<v.arrival[i+1])continue;
                int a=i,b=i+1;
                while(b<n-1&&v.departure[b]==v.arrival[b+1])b++;
                if(b<n-1)b++;
                else if(a>0)a--;
                for(int j=a+1;j<b;j++)
                    v.departure[j]=v.arrival[j]=Lerp(v.departure[a],v.arrival[b],
                        InverseLerp(t.path.at[a],t.path.at[b],t.path.at[j]));
                i=b-1;
            }
            return v;
        }
        internal void Tick(DateTimeOffset local){
            double now=local.ToUnixTimeMilliseconds()*.001;
            if(now>=nextHour||now<previous)Reindex(local.Date,now);
            previous=now;
            while(cursor<starts.Count&&starts[cursor].start<=now){
                var item=starts[cursor++];
                if(item.start+trips[item.id].duration<=now)continue;
                var v=Begin(item.id,item.start);
                v.delay=item.delay;v.scheduled+=item.delay;
                active.Add(v);counts[v.Line.mode]++;v.Line.active++;
            }
            for(int i=active.Count-1;i>=0;i--){
                var v=active[i];
                if(now>=v.end){
                    v.Line.active--;counts[v.Line.mode]--;
                    active[i]=active[^1];active.RemoveAt(active.Count-1);
                }else v.Move(now);
            }
        }
        internal Ride Continue(Ride ride){
            if(ride==null||ride.end<=previous)return null;
            // Rebind the selection to the same trip after the hourly reindex.
            if(ride.start>previous)return null;
            foreach(var v in active)if(v.path==ride.path&&v.start-v.delay==ride.start-ride.delay&&v.number==ride.number)return v;
            return null;
        }
        // Sparse services may have no train in the Paris window for hours.
        // Preview the next entry without adding it to the active simulation.
        internal Ride NextTrain(DateTime day,int mode,int direction){
            int pick=-1;
            double next=double.MaxValue;
            for(int d=-1;d<=1;d++){
                int bit=(serviceDate.AddDays(d)-epoch).Days;
                if(bit<0||bit>=64)continue;
                double anchor=Anchor(day.AddDays(d));
                ulong key=1UL<<bit;
                for(int i=0;i<trips.Length;i++){
                    ref readonly var t=ref trips[i];
                    if((key&t.days)==0||t.path.line.mode!=mode||
                        direction!=0&&t.path.inbound!=(direction==1))continue;
                    double time=anchor+t.start;
                    if(time>previous&&time<next){next=time;pick=i;}
                }
            }
            return pick<0?null:Begin(pick,next);
        }
    }
}
