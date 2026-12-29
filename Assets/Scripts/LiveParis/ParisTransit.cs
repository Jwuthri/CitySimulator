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
    internal sealed class ParisTransit
    {
        // Persisted indices shared with Tools/Maps/live_transit.py.
        internal const int Metro=0,Rer=1,Bus=2,Tram=3,Transilien=4,ModeCount=5;
        internal static readonly string[] Names={"Métro","RER","Bus","Tram","Transilien"};
        internal sealed class Line
        {
            internal int mode,colour;
            internal string name;
            internal string Label=>Names[mode]+" "+name;
            internal bool Regional=>mode is Rer or Transilien;
            internal bool TramTrain=>mode==Tram&&name is "T4" or "T11" or "T12" or "T13" or "T14";
            internal int active;
        }
        internal sealed class Path
        {
            internal Line line;
            internal Vector3[] points;
            internal float[] length,at;
            internal string[] stops;
            internal Vector3 Point(float m){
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
                times=(int)reader.BaseStream.Position;
                reader.BaseStream.Position+=4*(path.at.Length-2);
            }
        }
        internal sealed class Ride
        {
            internal Path path;
            internal Line Line=>path.line;
            internal string Destination=>path.stops[^1];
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
                    float duration=arrival[call]-departure[call-1];
                    float t=Clamp01(1-remaining/duration);
                    // Trapezoidal speed profile with short acceleration and
                    // braking windows. Always reach the actual stop on time.
                    float ramp=Min(.32f,(Line.mode switch{Bus=>5f,Tram=>7f,Transilien=>18f,_=>12f})/duration);
                    float u=t<ramp?t*t/(2*ramp):t>1-ramp?1-ramp-(1-t)*(1-t)/(2*ramp):t-ramp*.5f;
                    metres=Lerp(path.at[call-1],path.at[call],u/(1-ramp));
                }
                position=path.Point(metres);
            }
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
        readonly List<(int id,double start)> starts=new(18000);
        double nextHour=double.MinValue,previous=double.MinValue;
        int cursor;
        static string Text(BinaryReader r)=>System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadUInt16()));
        internal ParisTransit(string source){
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
            if(r.ReadInt32()!=0x3154504c)throw new InvalidDataException("Invalid timetable version");
            epoch=DateTime.ParseExact(r.ReadInt32().ToString(),"yyyyMMdd",CultureInfo.InvariantCulture);
            first=epoch.AddDays(r.ReadByte());last=epoch.AddDays(r.ReadByte());
            lines=new Line[r.ReadUInt16()];
            for(int i=0;i<lines.Length;i++){
                int mode=r.ReadByte();
                if(mode>=ModeCount)throw new InvalidDataException("Unknown transit mode");
                lines[i]=new Line{mode=mode,colour=r.ReadInt32(),name=Text(r)};
            }
            int paths=r.ReadInt32(),k=0;
            trips=new Trip[r.ReadInt32()];
            var names=new Dictionary<string,string>();
            for(int i=0;i<paths;i++){
                var p=new Path{line=lines[r.ReadUInt16()]};
                int n=r.ReadUInt16(),calls=r.ReadUInt16();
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
                for(int j=0;j<count;j++)trips[k++]=new Trip(p,r);
            }
            if(k!=trips.Length||r.BaseStream.Position!=raw.Length)throw new InvalidDataException("Incomplete timetable");
        }

        // GTFS measures elapsed time from local noon minus twelve hours, even
        // on the two days when Paris changes clocks.
        static double Anchor(DateTime day){
            var noon=new DateTimeOffset(day.AddHours(12),TimeSpan.Zero);
            return noon.ToUnixTimeSeconds()-43200-ParisGeo.Local(noon).Offset.TotalSeconds;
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
                for(int i=0;i<trips.Length;i++){
                    ref readonly var t=ref trips[i];
                    if((key&t.days)==0)continue;
                    double start=anchor+t.start;
                    if(start<nextHour&&start+t.duration>now)starts.Add((i,start));
                }
            }
            starts.Sort((a,b)=>a.start!=b.start?a.start.CompareTo(b.start):a.id.CompareTo(b.id));
        }
        Ride Begin(int index,double start){
            ref readonly var t=ref trips[index];
            int n=t.path.at.Length;
            var v=new Ride{path=t.path,scheduled=t.start,start=start,end=start+t.duration,
                arrival=new float[n],departure=new float[n]};
            for(int i=1,j=t.times;i<n-1;i++,j+=4){
                v.arrival[i]=BitConverter.ToUInt16(raw,j);
                v.departure[i]=BitConverter.ToUInt16(raw,j+2);
            }
            v.arrival[^1]=v.departure[^1]=t.duration;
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
            foreach(var v in active)if(v.path==ride.path&&v.start==ride.start)return v;
            return null;
        }
    }
}
