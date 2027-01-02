using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // An opt-in common morning, separate from the archive and real-time feed.
    // Only simulated discharges and queue delays cross the process boundary.
    internal sealed class ParisForecast
    {
        internal const string Header="arc,hour,vehicles,delay_seconds";
        readonly Dictionary<int,ParisReading[]> rows=new();
        internal int Hour {get; private set;}=8;
        internal string Label=>$"Simulation   ·   {Hour:00}:00–{Hour+1:00}:00   ·   Paris";
        internal static ParisForecast Load(){
            var args=Environment.GetCommandLineArgs();
            int i=Array.IndexOf(args,"-parisForecast");
            if(i<0)return null;
            if(i+1==args.Length)throw new InvalidDataException("Missing Paris forecast path");
            using var reader=File.OpenText(args[i+1]);
            return new ParisForecast(reader);
        }
        internal ParisForecast(TextReader input){
            if(input.ReadLine()!=Header)throw new InvalidDataException("Paris forecast header");
            var seen=new HashSet<(int,int)>();
            string line;
            while((line=input.ReadLine())!=null){
                var x=line.Split(',');
                if(x.Length!=4||!int.TryParse(x[0],out int id)||id<0||
                   !int.TryParse(x[1],out int h)||h<6||h>10||
                   !int.TryParse(x[2],out int q)||q<0||q>30000||
                   !float.TryParse(x[3],NumberStyles.Float,CultureInfo.InvariantCulture,out float wait)||
                   !(wait>=0&&wait<=172800)||!seen.Add((id,h)))
                    throw new InvalidDataException("Invalid or repeated Paris forecast interval");
                if(!rows.TryGetValue(id,out var hours))rows.Add(id,hours=new ParisReading[5]);
                int level=wait>=60?3:wait>=20?2:wait>=5?1:0;
                hours[h-6]=new ParisReading(q,0,level,wait);
            }
            if(rows.Count==0||seen.Count!=rows.Count*5)throw new InvalidDataException("Incomplete Paris forecast");
        }
        internal bool Select(int hour){
            int h=Clamp(hour,6,10);
            if(h==Hour)return false;
            Hour=h;return true;
        }
        internal ParisReading Read(int id)=>rows.TryGetValue(id,out var values)?values[Hour-6]:default;
    }

    internal sealed partial class ParisMobility
    {
        internal ParisFeeds forecastSource;
        void ForecastPressure(int hour){
            var data=forecastSource;
            if(data.forecast.Select(hour))data.PublishForecast();
            measuredRoads.Clear();
            // No archived profiles or site-specific event multipliers in this scenario.
            foreach(var site in Data.counters){
                var sample=data.forecast.Read(site.id);
                site.flow=sample.Valid?sample.count:-1;
                site.busy=0;
            }
            intensity=1;parcPeak=1;
            foreach(var arc in data.arcs){
                var q=arc.current;
                if(!q.Valid)continue;
                float load=(Min(45,q.delay)*.65f+q.count*.007f)/TravelSpeed;
                int u=RoundToInt(arc.Focus.x/16),v=RoundToInt(arc.Focus.z/16);
                ProjectPressure(u,v,load);
            }
            Spillback();
        }
        void ProjectPressure(int u,int v,float load){
            for(int z=Max(0,v-7);z<=Min(Grid.N-1,v+7);z++)
            for(int x=Max(0,u-7);x<=Min(Grid.N-1,u+7);x++){
                int cell=Grid.Index(x,z);
                if(city.Tiles[cell].kind!=Kind.Road)continue;
                int n=RoundToInt(load*(1-((u-x)*(u-x)+(v-z)*(v-z))/49f));
                if(n>SensorPressure(cell))measuredRoads[cell]=Min(52,n);
            }
        }
    }

    // Count only accepted forward movements crossing the directed lane.
    // This samples the vehicles actually present around the camera.
    internal sealed class ParisPassages
    {
        internal static ParisPassages active;
        internal sealed class Gate
        {
            internal readonly ParisArc arc;
            readonly Vector3 center,axis;
            internal int count;
            internal Gate(ParisArc road){
                arc=road;center=road.Focus;
                var points=road.points;
                axis=(points[^1]-points[0]).normalized;
            }
            internal bool Cross(Vector3 from,Vector3 to){
                float a=Vector3.Dot(from-center,axis),b=Vector3.Dot(to-center,axis);
                if(a>=0||b<0||b-a<(to-from).magnitude*.72f)return false;
                var p=Vector3.Lerp(from,to,-a/(b-a))-center;
                return Abs(p.y)<3&&p.x*p.x+p.z*p.z<=36;
            }
        }
        readonly Dictionary<(int,int),List<Gate>> cells=new();
        internal readonly List<Gate> gates=new();
        internal int moves,events;
        internal ParisPassages(List<ParisArc> arcs,Vector3 focus){
            foreach(var arc in arcs){
                if(!arc.lane.HasValue||!arc.current.Valid||(arc.Focus-focus).sqrMagnitude>300*300)continue;
                var gate=new Gate(arc);
                gates.Add(gate);
                int x=FloorToInt(arc.Focus.x/32),z=FloorToInt(arc.Focus.z/32);
                for(int u=x-1;u<=x+1;u++)
                for(int v=z-1;v<=z+1;v++){
                    if(!cells.TryGetValue((u,v),out var list))cells.Add((u,v),list=new());
                    list.Add(gate);
                }
            }
        }
        internal void Observe(Vector3 from,Vector3 to){
            float distance=(to-from).sqrMagnitude;
            if(distance<=0||distance>20*20)return;
            moves++;
            if(!cells.TryGetValue((FloorToInt(to.x/32),FloorToInt(to.z/32)),out var list))return;
            foreach(var gate in list)if(gate.Cross(from,to)){gate.count++;events++;}
        }
    }

    public sealed partial class Mayor
    {
        IEnumerator ParisForecastFlight(){
            var data=liveParis.data;
            if(data.forecast==null||sim.mobility==null){
                Debug.LogError("Missing forecast or playable Paris mobility");Application.Quit(1);yield break;
            }
            SetSpeed(0);localTime=8.25f;
            sim.mobility.MeasureRoads(8);
            var center=ParisGeo.Centre;
            var roads=data.arcs.FindAll(a=>a.lane.HasValue&&a.current.Valid&&a.current.count>0&&
                (a.Focus-center).sqrMagnitude<2400*2400);
            roads.Sort((a,b)=>b.current.count.CompareTo(a.current.count));
            if(roads.Count==0){Debug.LogError("Missing mapped forecast");Application.Quit(1);yield break;}
            var point=roads[0].Focus;
            LiveLook(point,195,0,67);
            var probe=new ParisPassages(data.arcs,point);
            bool clean=data.measured==0&&data.comparable==0&&!data.arcs.Exists(a=>a.current.Valid&&!a.current.simulated);
            var fixture=new ParisArc{points=new[]{Vector3.left,Vector3.right},center=Vector3.zero};
            var test=new ParisPassages.Gate(fixture);
            clean&=test.Cross(Vector3.left,Vector3.zero)&&!test.Cross(Vector3.zero,Vector3.right)&&
                !test.Cross(Vector3.right,Vector3.left)&&!test.Cross(Vector3.left+Vector3.forward*9,Vector3.right+Vector3.forward*9);
            SetSpeed(1);
            for(int i=0;i<90;i++)yield return null;
            ParisPassages.active=probe;
            double start=cityHours;
            for(int i=0;i<600&&cityHours-start<.10;i++)yield return null;
            ParisPassages.active=null;SetSpeed(0);
            var csv=new System.Text.StringBuilder("arc,hour,game_seconds,vehicle_crossings,forecast_per_hour\n");
            foreach(var gate in probe.gates)csv.AppendLine(FormattableString.Invariant(
                $"{gate.arc.id},{data.forecast.Hour},{(cityHours-start)*3600:F3},{gate.count},{gate.arc.current.count}"));
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"crossings.csv"),csv.ToString());
            bool passed=clean&&probe.moves>0&&probe.events>0&&cityHours>start&&sim.mobility.measuredRoads.Count>0;
            Debug.Log($"Paris forecast {(passed?"passed":"failed")} · {data.available} arcs · {sim.mobility.measuredRoads.Count} pressure cells · {probe.gates.Count} gates · {probe.moves} moves · {probe.events} crossings");
            Application.Quit(passed?0:1);
        }
    }
}
