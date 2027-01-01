using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        // This ledger contains every street, including roads beyond the
        // camera. Only physical queues can confirm that a junction is stuck.
        internal void ReadTraffic(TrafficMonitor report,float minute){
            for(int i=0;i<counts[1];i++){
                int tile=roads[i];
                var q=sites[tile].Queues;
                report.Forecast(tile,Congestion(q,tile,minute),RoadQueues.Remaining(q.CrashStart,minute)>0,
                    q.Morning>=65&&q.Evening>=65);
            }
        }
    }

    internal sealed class TrafficMonitor
    {
        internal enum Issue { None, BothPeaks, Recurring, LongWait, Gridlock }
        internal sealed class Junction
        {
            internal int id,queued,wait,lastFlow=-1000,episodes,lastEpisode=-1000;
            internal Issue issue;
            internal bool recurring;
            internal string Label=>issue switch {
                Issue.Gridlock=>$"Gridlock risk  ·  {queued} stopped  ·  {wait} s",
                Issue.LongWait=>$"Long wait  ·  {wait} s",
                Issue.Recurring=>$"Bottleneck  ·  {episodes} long queues",
                _=>"High demand at both rush hours"
            };
        }
        readonly Dictionary<int,Junction> history=new();
        readonly List<Junction> alerts=new();
        readonly byte[] forecast=new byte[Grid.Count],live=new byte[Grid.Count];
        readonly List<int> measured=new();
        int last=-1,lastForecast=-1,day=-1,revision=-1;
        internal int Count=>alerts.Count;
        bool ranked;
        internal Junction At(int index){
            // Rank on demand. Only the open traffic map reads the list.
            if(!ranked){ranked=true;alerts.Sort(Rank);}
            return alerts[index%alerts.Count];
        }
        internal Junction Alert(int tile)=>history.TryGetValue(tile,out var j)&&j.issue!=Issue.None?j:null;
        // Publish complete sets, so rising and receding water each invalidate
        // only the corresponding route caches. Works remain motor-only.
        HashSet<int> deep=new(),nextDeep=new(),wet=new(),nextWet=new();
        internal int WalkRestrictions{get;private set;}
        internal bool HasFlood=>wet.Count!=0;
        internal int ClosedRoads=>deep.Count;
        internal int WetStreets=>wet.Count;
        internal bool Flooded(int cell,bool walk)=>walk?wet.Contains(cell):deep.Contains(cell);
        internal void StartRainUpdate(){nextDeep.Clear();nextWet.Clear();}
        internal void Wet(int tile,float depth){
            if(depth>=StreetFlood.Crossing)nextWet.Add(tile);
            if(depth>=StreetFlood.Closed)nextDeep.Add(tile);
        }
        internal void FinishRainUpdate(){
            if(!wet.SetEquals(nextWet))WalkRestrictions++;
            if(!deep.SetEquals(nextDeep))Restrictions++;
            (wet,nextWet)=(nextWet,wet);(deep,nextDeep)=(nextDeep,deep);
        }
        readonly HashSet<int> incidents=new(),works=new(),nextWorks=new(),nextIncidents=new();
        internal int Restrictions{get;private set;}
        internal bool Restricted=>works.Count+incidents.Count+deep.Count>0;
        internal bool Avoid(int tile)=>deep.Contains(tile)||works.Contains(tile)||incidents.Contains(tile);
        internal void Works(Dictionary<int,float> windows,Tile[] map,float now){
            if(windows.Count==0&&works.Count==0)return;
            nextWorks.Clear();
            foreach(var pair in windows){
                int id=pair.Key;
                if(now>=pair.Value-.75f&&now<pair.Value&&map[id].kind==Kind.Road&&map[id].age<=1)nextWorks.Add(id);
            }
            if(works.SetEquals(nextWorks))return;
            works.Clear();works.UnionWith(nextWorks);Restrictions++;
        }
        internal int Cost(int tile)=>Restricted&&Avoid(tile)?1200:Max(forecast[tile],live[tile]);
        internal bool Busy(int tile)=>Cost(tile)>=12;
        Junction Get(int tile){
            if(!history.TryGetValue(tile,out var j))history[tile]=j=new Junction{id=tile};
            return j;
        }
        internal void Forecast(int tile,int pressure,bool crash,bool bothPeaks){
            // Route search units are tenths of a normal city tile.
            if(crash)nextIncidents.Add(tile);
            forecast[tile]=(byte)(crash?70:Clamp((pressure-45)/2,0,26));
            if(bothPeaks)Get(tile).recurring=true;
        }
        internal bool Begin(CitySim sim,int routes,int second){
            if(day!=sim.State.Day||revision!=routes||second<last){
                day=sim.State.Day;revision=routes;last=lastForecast=-1;
                history.Clear();alerts.Clear();
                System.Array.Clear(forecast,0,forecast.Length);
            }
            if(second==last)return false;
            last=second;
            foreach(int tile in measured)live[tile]=0;
            measured.Clear();
            foreach(var j in history.Values)j.queued=j.wait=0;
            if(lastForecast!=second/60){
                lastForecast=second/60;
                foreach(var j in history.Values)j.recurring=false;
                nextIncidents.Clear();
                sim.ReadTraffic(this,second/60f);
                if(!incidents.SetEquals(nextIncidents)){
                    incidents.Clear();incidents.UnionWith(nextIncidents);Restrictions++;
                }
            }
            return true;
        }
        internal void Observe(RoadMotion m,JunctionNetwork net,int second){
            if(!m.live||m.entering)return;
            if(m.next>0){
                var mark=m.stops[m.next-1];var prior=net.Arms[mark.arm];
                int tile=prior.mapped?MappedStreets.TileAt(prior.center):prior.Controller;
                if((uint)tile<Grid.Count){
                    float distance=m.progress-mark.distance;
                    if(distance<6&&m.speed>.5f&&history.TryGetValue(tile,out var cleared))cleared.lastFlow=second;
                    if(m.wait>=1&&distance-RoadMotion.Nose(m.pose)<Max(2*prior.stop,mark.groupSpan)){
                        Record(tile,(int)m.wait);
                        return;
                    }
                }
            }
            if(m.wait<1||m.next>=m.stops.Count)return;
            var next=m.stops[m.next];
            var arm=net.Arms[next.arm];
            if(next.distance-m.progress>80)return;
            int id=arm.mapped?MappedStreets.TileAt(arm.center):arm.Controller;
            if((uint)id<Grid.Count)Record(id,(int)m.wait);
        }
        internal void Record(int tile,int wait){
            var j=Get(tile);j.queued++;j.wait=Max(j.wait,wait);
        }
        internal void Publish(int second){
            alerts.Clear();
            foreach(var j in history.Values){
                if(j.queued>0){
                    measured.Add(j.id);
                    live[j.id]=(byte)Min(90,Max(0,j.wait-10)+4*(j.queued-1));
                }
                if(j.wait>=24){
                    if(second-j.lastEpisode>32)j.episodes++;
                    j.lastEpisode=second;
                }
                j.issue=j.queued>=2&&j.wait>=48&&second-j.lastFlow>=32?Issue.Gridlock:
                    j.wait>=24?Issue.LongWait:j.episodes>=2?Issue.Recurring:
                    j.recurring?Issue.BothPeaks:Issue.None;
                if(j.issue!=Issue.None)alerts.Add(j);
            }
            ranked=false;
        }
        static int Rank(Junction a,Junction b){
            int diff=(int)b.issue-(int)a.issue;
            if(diff==0)diff=b.wait.CompareTo(a.wait);
            return diff==0?a.id.CompareTo(b.id):diff;
        }
    }
}
