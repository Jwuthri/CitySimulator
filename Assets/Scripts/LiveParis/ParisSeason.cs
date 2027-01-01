using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable] internal sealed class ParisSeason
    {
#pragma warning disable 0649
        [Serializable] internal class Site {public int id,day;public int[] q;public float[] k;}
        [Serializable] internal class Day {public int day;public float[] stress;}
        [Serializable] internal class Work {public long start,end;public int[] xy;}
        [Serializable] internal class Bus {public string group;public float scale;}
        public Site[] sites;
        public Day[] days;
        public Work[] works;
        public Bus[] buses;
#pragma warning restore 0649
        internal readonly Dictionary<(int,int),Site> response=new();
        internal readonly Dictionary<string,float> scale=new();
        internal static ParisSeason Read(){
            var s=new ParisSeason();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Regions","ParisSeason.json")),s);
            foreach(var r in s.sites)s.response.Add((r.id,r.day),r);
            foreach(var b in s.buses)s.scale.Add(b.group,b.scale);
            return s;
        }
    }

    internal sealed partial class ParisMobility
    {
        readonly ParisSeason season=ParisSeason.Read();
        readonly List<ParisSeason.Work> construction=new();
        readonly float[] stress=new float[24];
        readonly Dictionary<int,int> spill=new();
        internal float TravelSpeed=>1-.19f*stress[Clamp(minute/60,0,23)];
        internal int CycleCost=>RoundToInt(130*(stress[8]+stress[17])*.5f);
        internal bool historical;
        internal int worksCount=>construction.Count;
        internal float Weather(int h)=>stress[h];
        internal void SeasonDay(){
            Array.Clear(stress,0,24);
            int key=date.Year*10000+date.Month*100+date.Day;
            int count=0;
            foreach(var d in season.days){
                if(d.day==key){Array.Copy(d.stress,stress,24);count=1;break;}
                if(d.day/100%100!=date.Month)continue;
                for(int i=0;i<24;i++)stress[i]+=d.stress[i];
                count++;
            }
            if(count>1)for(int i=0;i<24;i++)stress[i]/=count;
            construction.Clear();
            foreach(var w in season.works){
                var from=ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(w.start)).DateTime;
                var until=ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(w.end)).DateTime;
                if(from<date.AddDays(1)&&until>date)construction.Add(w);
            }
            if(off&&!historical)return;
            // Bonjour RATP weekend bulletins. Only the documented weekend is encoded.
            if(key==20260502||key==20260503){
                Section("M3",48.865,2.411,1250,1440);
                Section("RER B",48.958,2.565,5850,1440);
                Section("RER D",48.837,2.379,5300,key==20260502?1440:780);
                if(key==20260503)Section("M13",0,0,0,720);
            }
            if(historical&&scenario==null&&key==20260502&&!off&&!today.Exists(Parc))
                today.Add(new Window{row=Sample("football"),start=1020,end=1135});
        }
        void Section(string line,double lat,double lon,float radius,int end){
            if(today.Exists(w=>w.Loss&&w.row.line==line))return;
            var row=new CityPulse.Row{kind="disruption",line=line,text=line+" · scheduled works",
                source="Bonjour RATP",value=1,point=radius==0?Vector3.zero:ParisGeo.World(lat,lon)};
            today.Add(new Window{row=row,start=0,end=end,section=radius==0?float.PositiveInfinity:radius});
        }
        void WorkTraffic(int now){
            foreach(var w in construction){
                if(Local(w.start,date)>now||Local(w.end,date)<=now)continue;
                for(int i=0;i<w.xy.Length;i+=2)Add(new Vector3(w.xy[i],0,w.xy[i+1]),70,6,0);
            }
        }
        // Spread excess pressure only along adjacent connected streets. Max merge
        // prevents repeated detectors at one junction from summing the queue.
        void Spillback(){
            spill.Clear();
            foreach(var pair in measuredRoads){
                if(pair.Value<20)continue;
                int tile=pair.Key;
                Queue(tile-1);Queue(tile+1);Queue(tile-Grid.N);Queue(tile+Grid.N);
                void Queue(int next){
                    if((uint)next>=Grid.Count||Abs(next%Grid.N-tile%Grid.N)>1||city.Tiles[next].kind!=Kind.Road)return;
                    int load=pair.Value-12;
                    if(load>SensorPressure(next)&&(!spill.TryGetValue(next,out int n)||n<load))spill[next]=load;
                }
            }
            foreach(var pair in spill)measuredRoads[pair.Key]=pair.Value;
        }
    }
}
