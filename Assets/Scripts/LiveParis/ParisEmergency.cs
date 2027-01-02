using System.IO;
using static UnityEngine.Mathf;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    // Public facilities and aggregate inputs. All dispatch resources, vehicle
    // movements, patients and scene locations are synthetic simulation state.
    internal sealed partial class ParisEmergency
    {
        [Serializable] internal sealed partial class Site
        {
            public string id,name,kind;
            public double lat,lon;
            public int capacity;
            public bool pediatric,emergency,pediatricOnly,samu,smur;
            [NonSerialized] internal Vector3 point;
            [NonSerialized] internal int road=-1,units,busy,beds,occupied;
        }
        [Serializable] internal sealed class Directory
        {
            public string source,edition;
            public Site[] sites;
            public int interventions,fires,population;
            public float medicalShare;
        }
        internal sealed partial class Call
        {
            internal int id,road;
            internal string kind,stage;
            internal Vector3 point,position;
            internal Vector3[] path;
            internal Site station,hospital;
            internal bool aed,pediatric,closure;
            internal float start,arrival,finish;
        }
        internal readonly List<Site> stations=new(),hospitals=new(),aeds=new();
        internal readonly List<Call> calls=new();
        internal readonly HashSet<int> blocked=new();
        internal Directory fire,medical;
        internal ParisHealth health;
        internal float now,meanResponse,demand=1,storm,eventLoad;
        internal int served,missed,waiting,admitted;
        internal bool live=true,reinforce,extraBeds;
        internal Vector3 hotspot;
        internal string sourceNote;
        readonly List<int> roads=new();
        readonly List<Vector3> journey=new();
        readonly BusNetwork network;
        readonly TrafficMonitor traffic;
        readonly Tile[] tiles;
        internal ParisEmergency(string seed,BusNetwork buses,TrafficMonitor monitor,Tile[] map){
            network=buses;traffic=monitor;tiles=map;
            health=new ParisHealth(seed);
            var graph=buses.measured;
            for(int tile=0;tile<Grid.Count;tile++){
                if(!map[tile].mapped||map[tile].kind!=Kind.Road)continue;
                for(int i=graph.streets[tile];i>=0;i=graph.spans[i].link){
                    ref var span=ref graph.spans[i];
                    if(span.path||span.underpass||span.half<2)continue;
                    roads.Add(tile);break;
                }
            }
            if(roads.Count==0)throw new InvalidDataException("No mapped streets");
            fire=Load("ParisFire");
            medical=Load("ParisHospitals");
            if(stations.Count==0||hospitals.Count==0)throw new InvalidDataException("No mapped emergency services");
            sourceNote=$"{stations.Count} stations · {hospitals.Count} EDs · {aeds.Count} AEDs on map";
            Debug.Log($"Paris rescue · {sourceNote} · {roads.Count} street access points");
            Directory Load(string name){
                var directory=JsonUtility.FromJson<Directory>(File.ReadAllText(Path.Combine(seed,name+".json")));
                var ids=new HashSet<string>();
                foreach(var site in directory.sites){
                    if(string.IsNullOrEmpty(site.id)||!ids.Add(site.id)||!(site.lat>48&&site.lat<50&&site.lon>1&&site.lon<3))continue;
                    site.point=ParisGeo.World(site.lat,site.lon);
                    if(ParisWorld.Outside(site.point))continue;
                    if(site.kind=="aed"){aeds.Add(site);continue;}
                    site.road=Nearest(site.point,300);
                    if(site.road<0)continue;
                    if(site.kind=="fire"){site.units=3;stations.Add(site);}
                    if(site.kind=="hospital"&&site.emergency){
                        site.beds=site.capacity>0?Clamp(RoundToInt(site.capacity/3000f),8,40):18;
                        if(site.smur)site.units=1;
                        hospitals.Add(site);
                    }
                }
                return directory;
            }
        }
        int Nearest(Vector3 point,float limit){
            int best=-1;
            float min=limit*limit;
            foreach(int road in roads){
                if(!tiles[road].mapped)continue;
                float d=(RoadPoint(road)-point).sqrMagnitude;
                if(d<min){min=d;best=road;}
            }
            return best;
        }
        Vector3 RoadPoint(int road)=>Curves.Center(tiles,road);
        int IncidentRoad(uint seed,Vector3 near){
            if(near!=Vector3.zero)return Nearest(near,800);
            for(int i=0;i<8;i++){
                int road=roads[(int)(Geo.Hash(seed+(uint)i)%roads.Count)];
                if(tiles[road].mapped&&!traffic.Avoid(road))return road;
            }
            return -1;
        }
        bool Route(int from,int to,bool priority,out Vector3[] path,out float minutes){
            minutes=0;path=null;
            if(!tiles[from].mapped||!tiles[to].mapped)return false;
            if(from==to){
                var point=RoadPoint(from);
                path=new[]{point,point};minutes=.25f;return true;
            }
            journey.Clear();
            if(!network.MeasuredJourney(from,to,false,journey,traffic))return false;
            float length=0;
            for(int i=1;i<journey.Count;i++){
                var a=journey[i-1];var b=journey[i];
                float d=Vector3.Distance(a,b);
                int cell=MappedStreets.TileAt((a+b)*.5f);
                if(cell!=from&&cell!=to&&(traffic.Avoid(cell)||blocked.Contains(cell)))return false;
                float congestion=Clamp01(traffic.Cost(cell)/70f);
                length+=d*(1+congestion*(priority?.55f:1.35f));
            }
            if(!(length>0))return false;
            minutes=Max(.25f,length*.06f/(priority?40:28)*(1+storm*.25f));
            path=journey.ToArray();
            return true;
        }
    }

    internal sealed partial class ParisMobility
    {
        readonly HashSet<int> emergencyBlocks=new();
        internal void PublishEmergency(ParisEmergency e,float time,TrafficMonitor roads,ParisFeeds data){
            if(emergencyBlocks.SetEquals(e.blocked))return;
            emergencyBlocks.Clear();emergencyBlocks.UnionWith(e.blocked);
            minute=-1;
            Update(time,roads,data);
        }
    }

    public sealed partial class Mayor
    {
        // Only a saved Paris branch that previously ran Rescue opts back in.
        ParisEmergency savedRescue;
        ParisEmergency emergency=>liveParis==null?savedRescue:liveParis.emergency;
        void RestoreRescue(){
            CloseEmergency();savedRescue=null;
            if(sim.mobility==null||!wallet.rescueLedger.active)return;
            try{
                savedRescue=new ParisEmergency(Path.Combine(Application.streamingAssetsPath,"Regions"),buses,traffic.Conditions,sim.Tiles){
                    live=false,reinforce=wallet.rescueLedger.reinforce,extraBeds=wallet.rescueLedger.extraBeds
                };
            }catch(Exception ex){Debug.LogWarning("Saved Paris rescue unavailable · "+ex.Message);}
        }
        void TickParisEmergency(){
            var s=liveParis;var e=emergency;
            var plan=sim.mobility;
            bool live=ParisPlaying&&e.live&&!s.history.Replay;
            double stamp=s?.data.now??0;
            var weather=s?.weather.current;
            bool recent=live&&weather!=null&&weather.at<=stamp+60&&stamp-weather.at<=7200;
            var air=live?s.pulse.Source("atmosphere")?.Sample(stamp,5400):null;
            e.storm=recent?Clamp01(weather.rain):0;
            e.health.Update(s?.pulse,stamp,plan.date,recent?weather.temperature:float.NaN,e.storm,air?.value??float.NaN,live,sim.localParis?.Cooling?.HeatRelief??0);
            e.demand=e.health.Demand;
            e.hotspot=Vector3.zero;e.eventLoad=0;
            if(live)foreach(var h in plan.hotspots){
                float load=Clamp01(h.gain/25);
                if(load<=e.eventLoad||ParisWorld.Outside(h.point))continue;
                e.hotspot=h.point;e.eventLoad=load;
            }
            if(e.WillAdvance(wallet.Day*1440f+localTime*60))DrainResponses();
            e.RunCity(sim,wallet.Day*1440f+localTime*60);
            plan.PublishEmergency(e,localTime*60,traffic.Conditions,s?.data);
        }
    }
}
