using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // One local service day, independent of simulation speed and of the
    // editable city's water transport. Times below are Paris wall-clock times.
    internal sealed partial class ParisSeine : IDisposable
    {
        internal const int Shuttle=0,Mouches=1,Parisiens=2;
        internal static readonly string[] Names={"Batobus","Bateaux-Mouches","Bateaux Parisiens"};
        internal static readonly string[] Badges={"BB","BM","BP"};
        internal static readonly string[] Stops={"Tour Eiffel","Invalides","Musée d’Orsay","Saint-Germain-des-Prés",
            "Notre-Dame","Jardin des Plantes","Hôtel de Ville","Louvre","Concorde","Tour Eiffel"};
        static readonly string[] ids={"eiffel","invalides","orsay","saint-germain","notre-dame","jardin","hotel","louvre","concorde"};
        // Batobus FAQ: the nine approximate legs (13,9,7,15,15,15,10,10,15)
        // total 109 minutes. Preserve the first 13-minute leg, then proportionally
        // fit the rest to the advertised 102-minute loop and round each call.
        static readonly int[] calls={0,13,21,28,42,56,70,79,88,102};
        internal const string BoardUrl="https://www.batobus.com/fr";
        internal const string MouchesUrl="https://www.bateaux-mouches.fr/fr/croisiere/informations";
        internal const string ParisiensUrl="https://www.bateauxparisiens.com/fr/croisieres-promenade.html";
        internal readonly ParisFeed board=new("Batobus");
        internal static string Clock(float sec)=>ParisTransit.Ride.Clock(RoundToInt(sec))[..5];
        internal static string Dock(int line)=>line==Shuttle?Stops[0]:line==Mouches?"Port de la Conférence":"Port de la Bourdonnais";
        [Serializable] sealed class Itineraries { public Course[] routes=null; }
        [Serializable] internal sealed class Course
        {
            public float[] xz=null,calls=null,quay=null;
            [NonSerialized] internal Vector3[] points;
            float[] metres,time;
            internal float Length=>metres[^1];
            internal void Init(int line){
                if(xz.Length<100||xz.Length%2!=0||calls.Length!=(line==Shuttle?10:2))throw new InvalidDataException("Invalid river course");
                if(line==Shuttle&&quay?.Length!=9)throw new InvalidDataException("Invalid Batobus piers");
                points=new Vector3[xz.Length/2];metres=new float[points.Length];time=new float[points.Length];
                for(int i=0;i<points.Length;i++){
                    points[i]=new Vector3(xz[2*i],Grid.SeaLevel,xz[2*i+1]);
                    if(i>0)metres[i]=metres[i-1]+Vector3.Distance(points[i-1],points[i]);
                }
                if(Abs(calls[^1]-Length)>.1f||points[0]!=points[^1])throw new InvalidDataException("Incomplete Seine loop");
                calls[^1]=Length;
                // Add running time in tight turns. This is rescaled to fit the
                // advertised trip or stop interval, with no stops at turnarounds.
                for(int i=1;i<points.Length;i++){
                    float d=metres[i]-metres[i-1],m=metres[i]-.5f*d;
                    float bend=Vector3.Angle(Point(m)-Point(m-28),Point(m+28)-Point(m));
                    time[i]=time[i-1]+d*(1+Min(2,bend/37));
                }
            }
            static int Segment(float[] values,float x){
                int i=Array.BinarySearch(values,x);
                return Clamp(i<0?~i:i,1,values.Length-1);
            }
            static float Sample(float[] src,float[] dst,float x){
                int j=Segment(src,x);
                return Lerp(dst[j-1],dst[j],InverseLerp(src[j-1],src[j],x));
            }
            internal float Advance(int call,float t){
                float a=Sample(metres,time,calls[call-1]),b=Sample(metres,time,calls[call]);
                return Sample(time,metres,Lerp(a,b,t));
            }
            internal Vector3 Point(float at){
                at=Repeat(at,Length);
                int j=Segment(metres,at);
                return Vector3.Lerp(points[j-1],points[j],InverseLerp(metres[j-1],metres[j],at));
            }
            internal Vector3 Direction(float m,float d)=>(Point(m+d)-Point(m-d)).normalized;
        }
        internal sealed class Sailing
        {
            internal Course course;
            internal int line,departure,duration,next;
            internal string service;
            internal Vector3 position,forward;
            internal float metres,remaining,speed,adjustment;
            internal bool stopped,forecast,visible;
            internal string Next=>line==Shuttle?Stops[next]:Dock(line);
            internal float Due=>departure+(line==Shuttle?calls[next]*60-(stopped||next==9?0:55):duration)-adjustment;
            internal void Move(float now){
                float age=now+adjustment-departure;
                next=1;
                if(line==Shuttle)while(next<9&&age>=calls[next]*60)next++;
                float begin=line==Shuttle?calls[next-1]*60:0;
                float end=line==Shuttle?calls[next]*60:duration;
                float arrive=end-(line==Shuttle&&next!=9?55:0);
                stopped=age>=arrive&&arrive<end;
                remaining=Max(0,(stopped?end:arrive)-age);
                float span=arrive-begin;
                float ramp=Min(.2f,27/span);
                float Distance(float s){
                    float t=Clamp01((s-begin)/span);
                    float u=t<ramp?t*t/(2*ramp):t>1-ramp?1-ramp-(1-t)*(1-t)/(2*ramp):t-ramp*.5f;
                    return course.Advance(next,u/(1-ramp));
                }
                metres=Distance(age);
                speed=stopped?0:Max(0,(Distance(age+1)-Distance(age-1))*.5f);
                position=course.Point(metres);
                forward=course.Direction(metres,line==Shuttle?9.5f:18.6f);
            }
        }
        internal readonly Course[] routes;
        internal readonly List<Sailing> daily=new(),active=new(),matches=new();
        internal Sailing selected,upcoming;
        internal bool follow,markers=true,lines=true;
        internal int filter=-1;
        internal DateTime date;
        internal bool Archived=>date<new DateTime(2026,11,2)||date>new DateTime(2027,3,25);
        internal bool CanUseBoard=>sample!=null&&fresh;
        int[][] sample;
        double observed,changed;
        string signature;
        bool fresh;
        [Serializable] sealed class Calendar {public DepartureDay[] days;}
        [Serializable] sealed class DepartureDay {public int line;public string date;public int[] times;}
        DepartureDay[] departures=Array.Empty<DepartureDay>();
        internal void ReadCalendar(string folder){
            string path=Path.Combine(folder,"ParisBoats.json");
            if(!File.Exists(path))return;
            var rows=JsonUtility.FromJson<Calendar>(File.ReadAllText(path)).days;
            foreach(var row in rows){
                if(row.line<0||row.line>2||row.times.Length<2||row.times.Length>80)
                    throw new InvalidDataException("Invalid boat calendar");
                int prev=-1;
                foreach(int t in row.times){
                    if(t<=prev||t>=1440)throw new InvalidDataException("Invalid sailing time");
                    prev=t;
                }
            }
            departures=rows;date=default;
        }
        internal ParisSeine(string file){
            routes=JsonUtility.FromJson<Itineraries>(File.ReadAllText(file)).routes;
            if(routes.Length!=3)throw new InvalidDataException("Missing Seine itinerary");
            for(int i=0;i<3;i++)routes[i].Init(i);
            InitArt();
        }
        internal void Clear(){selected=null;follow=false;}
        internal void Filter(int value){filter=value;Clear();ListBoats();}
        void Add(int line,int minute,int minutes,string service){
            daily.Add(new Sailing{course=routes[line],line=line,departure=minute*60,duration=minutes*60,service=service});
        }
        // Bateaux Parisiens winter departure table, Port de la Bourdonnais.
        static readonly int[] weekday={630,675,720,765,810,855,900,940,980,1020,1060,1100,1140,1180,1220,1260,1300};
        static readonly int[] friday={630,675,720,765,810,855,900,940,980,1020,1050,1080,1110,1140,1200,1230,1260,1290,1320};
        static readonly int[] busy={600,640,680,720,750,810,840,870,900,930,960,990,1020,1050,1080,1110,1140,1200,1230,1260,1290,1320};
        static readonly int[] sunday={600,640,680,720,750,810,840,870,900,930,960,990,1020,1050,1080,1110,1140,1180,1220,1260,1300};
        void Timetable(DateTime day){
            Clear();daily.Clear();date=day;
            var dow=day.DayOfWeek;
            bool weekend=dow is DayOfWeek.Saturday or DayOfWeek.Sunday;
            bool holiday=day>=new DateTime(2026,12,19)&&day<=new DateTime(2027,1,3)||
                day>=new DateTime(2027,2,6)&&day<=new DateTime(2027,2,21);
            bool summer=day.Month>=4&&day.Month<=10;
            // Only the first and last departures are fixed. Spread the intervening
            // loops across the advertised hours at about 25-26 minute intervals.
            int last=summer||weekend||dow==DayOfWeek.Friday?1140:1020;
            int n=RoundToInt((last-600)/25.5f);
            string key=day.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
            int[] Times(int line)=>Array.Find(departures,row=>row.date==key&&row.line==line)?.times;
            if(Times(Shuttle) is int[] shuttle){
                foreach(int t in shuttle)Add(Shuttle,t,102,"Nine-stop shuttle");
            }else for(int i=0;i<=n;i++)Add(Shuttle,600+RoundToInt((last-600)*i/(float)n),102,"Nine-stop shuttle");
            if(Times(Mouches) is int[] tours){
                foreach(int t in tours)Add(Mouches,t,60,"Sightseeing");
            }else for(int t=summer?600:615;t<=1290;t+=summer||holiday&&t>=930?30:45)
                Add(Mouches,t,60,"Sightseeing");
            if(Times(Mouches)==null&&(holiday||day.Month==10&&dow==DayOfWeek.Saturday))
                Add(Mouches,1320,60,"Sightseeing");
            if(weekend)Add(Mouches,750,105,"Lunch cruise");
            Add(Mouches,1230,135,"Dinner cruise");
            if(Times(Parisiens) is int[] cruises){
                foreach(int t in cruises)Add(Parisiens,t,60,"Sightseeing");
            }else if(summer){
                int final=weekend||day.Month is 7 or 8?1380:1350;
                for(int t=600;t<=final;t+=30)if(t!=780&&t!=1170)Add(Parisiens,t,60,"Sightseeing");
            }else{
                bool late=day>=new DateTime(2027,2,22)&&day<=new DateTime(2027,3,25);
                var times=holiday||late||dow==DayOfWeek.Saturday?busy:dow==DayOfWeek.Sunday?sunday:
                    dow==DayOfWeek.Friday?friday:weekday;
                foreach(int t in times){
                    if(t==1320&&day.Year==2026&&day.Month==12&&day.Day is 24 or 31)continue;
                    Add(Parisiens,t,60,"Sightseeing");
                }
                if(day==new DateTime(2026,12,24))Add(Parisiens,1170,60,"Sightseeing");
                if(late&&dow is DayOfWeek.Friday or DayOfWeek.Saturday)Add(Parisiens,1350,60,"Sightseeing");
            }
            daily.Sort((a,b)=>a.departure!=b.departure?a.departure.CompareTo(b.departure):a.line.CompareTo(b.line));
        }
        // Read only the public next-departure list. An all-closed board,
        // stale page, missing stations or malformed countdowns cannot supply fixes.
        internal static int[][] ParseBoard(string html){
            if(html.Length>500000)return null;
            var values=new int[ids.Length][];
            int open=0;
            foreach(Match row in Regex.Matches(html,@"<li\b[^>]*data-station=['""]([\w-]+)['""][^>]*>(.*?)</li>",RegexOptions.Singleline)){
                int k=Array.IndexOf(ids,row.Groups[1].Value);
                if(k<0||row.Value.Contains("station--closed"))continue;
                var raw=Regex.Replace(row.Groups[2].Value,"<[^>]+>"," ").Replace("&nbsp;"," ");
                var minutes=Regex.Matches(raw,@"\b(\d{1,2})\s*min",RegexOptions.IgnoreCase);
                if(minutes.Count==0)continue;
                var v=new int[Min(2,minutes.Count)];
                for(int i=0;i<v.Length;i++)v[i]=int.Parse(minutes[i].Groups[1].Value);
                if(v[0]>55||v.Length==2&&v[1]<=v[0])continue;
                values[k]=v;open++;
            }
            return open>=3?values:null;
        }
        internal void ReadBoard(int[][] data,double time){
            sample=data;observed=time;
            if(data==null)return;
            string key="";
            foreach(var row in data)key+=(row==null?"-":string.Join(",",row))+"|";
            if(signature!=key){signature=key;changed=time;}
        }
        internal void Tick(DateTimeOffset local,double now,bool online,float dt){
            if(local.Date!=date){
                sample=null;signature=null;
                Timetable(local.Date);
            }
            float seconds=(float)local.TimeOfDay.TotalSeconds;
            board.Poll(now);
            if(online&&seconds>=9.9f*3600&&seconds<=21.75f*3600&&board.Due(now))
                board.Begin(BoardUrl,now,90,html=>{
                    var parsed=ParseBoard(html);
                    return ()=>ReadBoard(parsed,now);
                });
            fresh=online&&now-observed<=165&&now-changed<=165&&now>=observed;
            active.Clear();
            foreach(var trip in daily){
                float age=seconds-trip.departure;
                if(age<0||age>=trip.duration){trip.visible=false;continue;}
                float correction=0;
                trip.forecast=false;
                if(trip.line==Shuttle&&CanUseBoard){
                    // Match the next stop to its public countdown. Bound the
                    // correction below half a headway to avoid swapping boats.
                    for(int i=1;i<=9;i++){
                        float until=calls[i]*60-age;
                        if(until<0||until>1200)continue;
                        var times=sample[i%9];
                        if(times==null)continue;
                        foreach(int mins in times){
                            float delta=until-(mins*60-(float)(now-observed));
                            if(Abs(delta)>480||until-delta<0)continue;
                            correction=delta;trip.forecast=true;break;
                        }
                        if(trip.forecast)break;
                    }
                }
                // Correct gradually while watched. Do not reverse a vessel.
                correction*=SmoothStep(0,1,Min(age,trip.duration-age)/600);
                bool moving=trip.visible&&Abs(current-seconds)<5;
                trip.adjustment=moving?MoveTowards(trip.adjustment,correction,dt*.6f):correction;
                trip.adjustment=Clamp(trip.adjustment,-age,trip.duration-age);
                trip.visible=true;
                trip.Move(seconds);active.Add(trip);
            }
            if(selected!=null&&!active.Contains(selected))Clear();
            ListBoats(seconds);
        }
        float current;
        void ListBoats(float now=-1){
            if(now>=0)current=now;
            matches.Clear();upcoming=null;
            foreach(var v in active)if(filter==-1||v.line==filter)matches.Add(v);
            foreach(var v in daily)if(v.departure>current&&(filter==-1||v.line==filter)){upcoming=v;break;}
        }
        public void Dispose(){gauge.Dispose();board.Dispose();ReleaseArt();}
    }
}
