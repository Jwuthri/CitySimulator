using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed class ParisCooling : ParisLocalLayer
    {
        #pragma warning disable 0649 // Snapshot fields populated by JsonUtility
        [Serializable] sealed class Inventory {
            public int version;
            public string captured;
            public Site[] sites;
        }
        [Serializable] sealed class Site {
            public string name;
            public double lat,lon;
            public bool tap,available,always,extended,restricted;
            public int gate,first,last;
            public int[] hours;
            [NonSerialized] internal bool open,estimated,extra;
            [NonSerialized] internal int start,end;
            [NonSerialized] internal float walks,served,metres;
        }

        #pragma warning restore 0649

        // Eight tiles to a cell. A walk can lead to shade or water, never both.
        const int Side=Grid.N/8, Width=8*Grid.Size, Count=Side*Side;
        struct Cell {
            internal int site;
            internal float distance,demand,relief;
        }
        readonly Cell[] cells=new Cell[Count];
        Site[] sites=Array.Empty<Site>();
        int lastBucket=int.MinValue,lastHour=int.MinValue;
        bool lastPolicy,missing;
        float heat,total,served;
        internal float HeatRelief {get; private set;}
        internal float LocalExposure(Vector3 point){
            int x=FloorToInt(point.x/Width),z=FloorToInt(point.z/Width);
            return (uint)x<Side&&(uint)z<Side?1-cells[x+z*Side].relief:1;
        }

        internal override void Load(string folder){
            source="Ville & Eau de Paris";
            action="Cool streets"; daily=60;
            effect="Late park access and more water on hot days";
            edition="No snapshot";status="Unavailable";
            points.Clear(); sites=Array.Empty<Site>();
            lastBucket=lastHour=int.MinValue;
            Array.Clear(cells,0,Count);
            HeatRelief=0;
            try {
                var data=JsonUtility.FromJson<Inventory>(File.ReadAllText(Path.Combine(folder,"ParisCooling.json")));
                if(data?.version!=1||data.sites==null||data.sites.Length<500||string.IsNullOrEmpty(data.captured))
                    throw new InvalidDataException("Incomplete cooling inventory");
                foreach(var s in data.sites){
                    var p=ParisGeo.World(s.lat,s.lon);
                    if(!(p.x>=0&&p.z>=0&&p.x<=8176&&p.z<=8176)||string.IsNullOrWhiteSpace(s.name)||
                       (!s.tap&&s.hours?.Length!=28)||s.gate < -1||s.gate>=points.Count||
                       (s.gate>=0&&data.sites[s.gate].tap))
                        throw new InvalidDataException("Invalid cooling site");
                    points.Add(p);
                }
                sites=data.sites;edition=data.captured;status="Snapshot";
            } catch(Exception ex) {
                points.Clear();
                Debug.LogWarning("Paris cooling disabled: "+ex.Message);
            }
        }

        void Hours(Site s,int date,int day,int time){
            s.walks=s.served=s.metres=0;
            s.extra=s.estimated=s.open=false;
            s.start=0;s.end=1440;
            if(!s.available)return;
            if(s.gate>=0){
                var park=sites[s.gate];
                s.open=park.open;s.start=park.start;s.end=park.end;
                s.extra=park.extra;s.estimated=park.estimated;
                return;
            }
            if(s.tap){
                s.estimated=true;
                if(s.restricted){s.start=540;s.end=1020;}
            } else if(!s.always){
                int i=day*4;
                s.estimated=date<s.first||date>s.last||date==0;
                bool split=s.hours[i+3]>0;
                if(split&&time>=s.hours[i+1])i+=2;
                s.start=s.hours[i];s.end=s.hours[i+1];
                if(s.end==0)return;
                if(policy&&heat>0&&(!split||i%4==2)){
                    int close=s.extended?1440:Min(1320,s.end+180);
                    s.extra=time>=s.end&&time<close;
                    s.end=Max(s.end,close);
                }
            }
            s.open=time>=s.start&&time<s.end;
        }

        internal override void Tick(int minute,double utc,float temperature,float rain,bool online){
            if(sites.Length==0)return;
            bool unknown=float.IsNaN(temperature)||float.IsInfinity(temperature);
            float level=unknown?0:Clamp01((temperature-28)/15);
            if(lastBucket==minute/5&&policy==lastPolicy&&unknown==missing&&
               (level>0)==(heat>0)&&Abs(level-heat)<.01f)return;
            lastBucket=minute/5;lastPolicy=policy;missing=unknown;heat=level;
            var local=utc>0?ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds((long)utc)).Date:city.mobility.date;
            int date=local.Year*10000+local.Month*100+local.Day;
            int day=((int)local.DayOfWeek+6)%7,time=minute%1440;
            if(lastHour!=minute/60){
                lastHour=minute/60;
                for(int i=0;i<Count;i++)cells[i].demand=24;
                var tiles=city.Tiles;
                for(int i=0;i<tiles.Length;i++)
                    if(tiles[i].people>0)cells[(i%Grid.N)/8+i/Grid.N/8*Side].demand+=tiles[i].people;
            }
            total=served=HeatRelief=0;
            for(int j=0;j<Count;j++){
                cells[j].site=-1;cells[j].distance=540;cells[j].relief=0;
            }
            for(int i=0;i<sites.Length;i++){
                var s=sites[i];
                Hours(s,date,day,time);
                if(!s.open||heat==0)continue;
                var p=points[i];
                int cx=(int)p.x/Width,cz=(int)p.z/Width;
                for(int z=Max(0,cz-4);z<=Min(Side-1,cz+4);z++)
                for(int x=Max(0,cx-4);x<=Min(Side-1,cx+4);x++){
                    float dx=(x+.5f)*Width-p.x,dz=(z+.5f)*Width-p.z;
                    float walk=1.2f*Sqrt(dx*dx+dz*dz);
                    ref var c=ref cells[x+z*Side];
                    if(walk<c.distance){c.distance=walk;c.site=i;}
                }
            }
            if(heat==0)return;
            float rate=heat*(time>=480&&time<1260 ? .12f : .04f);
            foreach(var c in cells){
                float requests=c.demand*rate;
                total+=requests;
                if(c.site<0)continue;
                var s=sites[c.site];
                s.walks+=requests;s.metres+=requests*c.distance;
            }
            foreach(var s in sites){
                s.served=Min(s.walks,s.tap?(policy?120:60):240);
                served+=s.served;
            }
            float relieved=0;
            for(int i=0;i<Count;i++){
                ref var c=ref cells[i];
                if(c.site<0)continue;
                var s=sites[c.site];
                float benefit=s.tap?(policy ? .68f : .48f):.72f;
                c.relief=benefit*(1-c.distance/900)*s.served/Max(.00001f,s.walks);
                relieved+=c.relief*c.demand*rate;
            }
            HeatRelief=Clamp01(relieved/Max(.00001f,total));
        }

        static string Clock(int m)=>$"{m/60:00}:{m%60:00}";
        internal override void Describe(int index){
            var s=sites[index];
            title=s.name;
            summary=missing?"No temperature · heat demand off":heat==0?"No excess heat demand":
                $"Sim · {served:0}/{total:0} cooled per hour";
            string kind=s.tap?"Water":"Park";
            string window=s.end==0?"No hours":$"{Clock(s.start)}–{Clock(s.end)}";
            line1=!s.available?"Water · offline at capture":
                $"{kind} · {(s.open?"Open":"Closed")} · {window}{(s.extra?" policy":s.estimated?" est.":"")}";
            line2=$"Sim · {s.walks:0} walks/h · {(s.walks>0?s.metres/s.walks:0):0} m avg";
            line3=$"{(s.tap?"Drinks":"Rests")}/h {s.served:0} · area relief {1-LocalExposure(points[index]):0%}";
        }

        internal override void Check(Action<bool,string> check){
            check(sites.Length>500&&sites.Length==points.Count,"Cooling inventory");
            if(sites.Length==0)return;
            const long stamp=1798887600; // 2 January 2027, noon Paris
            bool original=policy;
            policy=false;Tick(720,stamp,float.NaN,0,false);
            check(HeatRelief==0&&total==0&&missing,"Missing weather suppresses heat");
            Tick(720,stamp,35,0,false);
            float warm=total;
            Tick(720,stamp,41,0,false);
            check(total>warm&&served>0&&served<=total&&HeatRelief>0&&HeatRelief<1,"Heat walks and capacity");
            check(Array.Exists(sites,s=>s.tap&&!s.available)&&
                  Array.TrueForAll(sites,s=>(s.open||s.walks==0)&&(s.available||!s.open)),"Closed sites excluded");
            Tick(1140,stamp+25200,38,0,false);
            float baseline=HeatRelief;
            int closed=Array.FindIndex(sites,s=>!s.tap&&!s.open&&s.end>=1020&&s.end<1140);
            policy=true;Tick(1140,stamp+25200,38,0,false);
            check(closed>=0&&sites[closed].open&&HeatRelief>baseline&&HeatRelief<=1,"Evening access and relief");
            check(Array.Exists(sites,s=>s.tap&&s.served>0)&&
                Array.Exists(cells,c=>c.relief>0)&&Array.Exists(cells,c=>c.relief==0),"Local hydration and exposure variation");
            policy=false;Tick(1140,stamp+25200,38,0,false);
            check(Abs(HeatRelief-baseline)<.00001f,"Cooling toggle reversible");
            Tick(1140,stamp+25200,28,0,false);
            check(HeatRelief==0&&served==0&&LocalExposure(points[0])==1,"Cool weather clears relief");
            policy=original;
        }
    }
}
