using System.Collections.Generic;
using Unity.Collections;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal int TrafficRoadCount=>counts[1];
        internal void ReadTraffic(TrafficMonitor report,float minute){
            int count=counts[1];
            if(count==0)return;
            if(CityRendering.PriorTrafficMinute){ReadTrafficReference(report,minute);return;}
            // The daily curve depends only on this exact timestamp and the
            // two peak bytes. Reuse the original scalar result within this
            // refresh only. Different floating point codegen can change a
            // rounded value on rush-hour ramps (e.g. minute 428).
            var loads=report.StartProfile();
            var ledger=sites.AsReadOnlySpan();
            var order=roads.AsReadOnlySpan();
            // Most roads only have the citywide adjustment. Mark the union
            // of affected tiles afresh so even overlapping events and
            // closures use the original EventPressure exactly once per road.
            int wide=mobility?.wide??0;
            bool[] local=null;
            if(approaches.Count!=0||mobility!=null&&(mobility.closed.Count!=0||mobility.pressure.Count!=0||
                mobility.busQueues.Count!=0||mobility.measuredRoads.Count!=0||mobility.pickupTraffic.Count!=0)){
                local=report.LocalEvents();
                foreach(int tile in approaches.Keys)local[tile]=true;
                if(mobility!=null){
                    foreach(int tile in mobility.pressure.Keys)local[tile]=true;
                    foreach(int tile in mobility.busQueues.Keys)local[tile]=true;
                    foreach(int tile in mobility.measuredRoads.Keys)local[tile]=true;
                    foreach(int tile in mobility.pickupTraffic.Keys)local[tile]=true;
                    foreach(int tile in mobility.closed)if((uint)tile<Grid.Count)local[tile]=true;
                }
            }
            bool verify=CityRendering.TrafficMinute&&CityRendering.Replay;
            for(int i=0;i<count;i++){
                int tile=order[i];
                ref readonly var q=ref ledger[tile].Queues;
                int key=(q.Morning<<8)|q.Evening;
                int load=loads[key]-1;
                if(load<0){
                    load=RoadQueues.At(minute,q.Morning,q.Evening);
                    loads[key]=(ushort)(load+1);
                }
                int adjustment=local!=null&&local[tile]?EventPressure(tile,minute):wide;
                int pressure=Min(100,load+adjustment+(q.CrashStart==0?0:RoadQueues.Delay(q.CrashStart,minute)));
                bool crash=q.CrashStart!=0&&RoadQueues.Remaining(q.CrashStart,minute)>0;
                bool both=q.Morning>=65&&q.Evening>=65;
                if(verify){
                    var original=sites[roads[i]].Queues;
                    int expected=Congestion(original,roads[i],minute);
                    if(tile!=roads[i]||pressure!=expected||
                       crash!=(RoadQueues.Remaining(original.CrashStart,minute)>0)||
                       both!=(original.Morning>=65&&original.Evening>=65))
                        throw new System.InvalidOperationException($"Traffic mismatch at road {tile}, minute {minute}, pressure {pressure} vs {expected}");
                    report.CheckedRoads++;
                    if(crash)report.CheckedCrashes++;
                    if(both)report.CheckedPeaks++;
                }
                report.Forecast(tile,pressure,crash,both);
            }
        }

        // Original calculation for same-player, simulation-on comparisons.
        void ReadTrafficReference(TrafficMonitor report,float minute){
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
        // Zero is uncomputed. Store pressure + 1 for all pairs of bytes.
        readonly ushort[] profile=new ushort[1<<16];
        internal ushort[] StartProfile(){
            System.Array.Clear(profile,0,profile.Length);
            return profile;
        }
        bool[] localEvents;
        internal bool[] LocalEvents(){
            if(localEvents==null)localEvents=new bool[Grid.Count];
            else System.Array.Clear(localEvents,0,localEvents.Length);
            return localEvents;
        }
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
        readonly HashSet<int> eventBlocks=new();
        internal void EventClosures(HashSet<int> tiles){
            if(eventBlocks.SetEquals(tiles))return;
            eventBlocks.Clear();eventBlocks.UnionWith(tiles);Restrictions++;
        }
        internal bool Restricted=>works.Count+incidents.Count+deep.Count+eventBlocks.Count>0;
        internal bool Avoid(int tile)=>deep.Contains(tile)||works.Contains(tile)||incidents.Contains(tile)||eventBlocks.Contains(tile);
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
        internal int RefreshCount,CheckedCrashes,CheckedPeaks;
        internal long CheckedRoads;
        internal double RefreshMs;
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
                var start=CityRendering.TrafficMinute?System.Diagnostics.Stopwatch.GetTimestamp():0L;
                lastForecast=second/60;
                foreach(var j in history.Values)j.recurring=false;
                nextIncidents.Clear();
                sim.ReadTraffic(this,second/60f);
                if(!incidents.SetEquals(nextIncidents)){
                    incidents.Clear();incidents.UnionWith(nextIncidents);Restrictions++;
                }
                if(CityRendering.TrafficMinute){
                    RefreshMs=(System.Diagnostics.Stopwatch.GetTimestamp()-start)*1000.0/System.Diagnostics.Stopwatch.Frequency;
                    RefreshCount++;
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
