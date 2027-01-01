using System.Collections.Generic;
using System;
using UnityEngine;
using System.Text;
using System.IO;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Observation files are only read by the external scorer after gameplay.
        sealed class ParisReplay
        {
            readonly StringBuilder roads=new("match,hour,arc,vehicles,occupancy\n");
            readonly StringBuilder daily=new("match,mode,id,name,entries,extra,transfers\n");
            internal void Day(ParisRegion r,ParisMobility p,int game){
                int visitors=0;
                foreach(var g in p.Data.gates){
                    daily.AppendLine($"{game},metro,{g.id},{g.name},{g.entries},{g.visitors},0");
                    visitors+=g.visitors;
                }
                if(visitors!=r.gateBoarded+r.gateWaiting)throw new InvalidOperationException("Gate balance");
                int moved=0;
                for(int i=0;i<p.surface.Length;i++){
                    var l=p.Data.lines[i];var d=p.surface[i];
                    int transfers=0,total=0;
                    for(int h=0;h<24;h++){
                        if(d.board[h]<0||d.transfers[h]<0||d.runs[h]==0&&d.board[h]+d.transfers[h]!=0)
                            throw new InvalidOperationException("Surface inventory "+l.name);
                        transfers+=d.transfers[h];
                        total+=d.Boardings(h);
                    }
                    moved+=transfers;
                    daily.AppendLine($"{game},{(l.tram?"tram":"bus")},{l.group},\"{l.name.Replace("\"","\"\"")}\",{total},0,{transfers}");
                }
                if(r.adjustedRiders==0||moved!=p.busTransfers+p.tramTransfers)
                    throw new InvalidOperationException("Paris assignment");
                Debug.Log($"Paris replay {game} · {r.weighted} OD itineraries · {r.adjustedRiders} riders in adjusted groups · {r.timedOut} infeasible connections · {p.busTransfers} bus and {p.tramTransfers} tram transfers · {r.gateBoarded} gate boardings · {r.gateWaiting} waiting");
            }
            internal void Hour(CitySim city,ParisMobility p,int game,int h){
                foreach(var s in p.Data.counters)if(s.flow>=0)
                    roads.AppendLine(FormattableString.Invariant($"{game},{h},{s.id},{s.flow},{s.busy:F3}"));
                if(h!=16)return;
                int changed=0;
                var before=new Dictionary<int,int>(p.measuredRoads);
                try{
                    foreach(var tile in before.Keys){
                        int actual=city.Congestion(tile,h*60);
                        p.measuredRoads.Remove(tile);
                        if(city.Congestion(tile,h*60)<actual)changed++;
                    }
                }finally{foreach(var pair in before)p.measuredRoads[pair.Key]=pair.Value;}
                if(changed==0||p.busHour==0||p.tramHour==0)
                    throw new InvalidOperationException("Playable road and surface calibration missing");
                Debug.Log($"Paris replay roads · {changed} cells changed · density {p.intensity:F2} · {p.busHour} bus · {p.tramHour} tram");
            }
            internal void Save(string folder){
                File.WriteAllText(Path.Combine(folder,"daily.csv"),daily.ToString());
                File.WriteAllText(Path.Combine(folder,"roads.csv"),roads.ToString());
            }
        }
    }
}
