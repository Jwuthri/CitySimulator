using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A foreground exercise on the mapped network. Its calls, staffing and
    // treatment spaces are independent of the ordinary resident care scheduler.
    internal sealed partial class ParisEmergency
    {
        internal sealed partial class Call
        {
            internal bool rescue,cardiac,evacuate;
            internal float depart,distance,ready;
            internal uint seed;
            internal int skip;
        }

        internal int diverted,assisted,rescued;
        internal int UnitCount(Site site)=>site.road<0||site.units<=0?0:site.units+(reinforce&&site.kind!="hospital"?1:0);
        internal int BedCount(Site site)=>site.road<0||!site.emergency?0:site.beds+(extraBeds?CeilToInt(site.beds*.25f):0);
        readonly List<(Site site,float until)> treatments=new();
        readonly List<(Site site,float cost)> candidates=new();
        int lastMinute=int.MinValue,serial;
        const float CorePeople=1450000f,ParisPeople=2100000f;
        static float Draw(uint key)=> (Geo.Hash(key)>>8)*(1f/16777216f);

        // Process the same sequence of whole game minutes regardless of FPS.
        // A first visit or large seek primes a short local window, never replays
        // months of fictitious incidents against the current weather or traffic.
        internal void Step(float totalMinutes){
            int target=FloorToInt(totalMinutes);
            if(lastMinute==int.MinValue||target<lastMinute||target-lastMinute>180){
                foreach(var station in stations)station.busy=0;
                foreach(var h in hospitals)h.occupied=h.busy=0;
                treatments.Clear();calls.Clear();blocked.Clear();
                ResetTotals();
                serial=0;
                lastMinute=target-75;
                // Approximate the routine ED workload already in treatment.
                int beds=0;
                foreach(var h in hospitals)if(BedCount(h)>0)beds+=h.beds;
                float load=Clamp(WalkIns()*180f/(1440*Max(1,beds)),0,.9f);
                foreach(var h in hospitals)if(BedCount(h)>0){
                    int count=RoundToInt(load*h.beds);
                    for(int i=0;i<count;i++)Occupy(h,lastMinute+(i+.5f)*180/count);
                }
            }
            while(lastMinute<target){
                int minute=++lastMinute;
                posting=city!=null&&minute>city.State.rescueLedger.through;
                if(minute%1440==0)ResetTotals();
                now=minute;
                Discharge();
                Generate(minute);
            }
            now=totalMinutes;
            foreach(var c in calls)if(c.path!=null)c.position=Along(c,now);
        }
        void ResetTotals(){
            served=admitted=missed=waiting=diverted=assisted=rescued=0;
            meanResponse=0;
        }

        float DailyCalls(){
            float people=fire?.population>0?fire.population:7000000;
            int days=int.TryParse(fire?.edition,out int year)&&year is >0 and <10000&&DateTime.IsLeapYear(year)?366:365;
            return Clamp((fire?.interventions>0?fire.interventions:486294)/(float)days*CorePeople/people,80,420);
        }
        float WalkIns(){
            float visits=health?.DailyVisits>0?health.DailyVisits:2090;
            // Allow for out-of-map destinations, arrivals not occupying a
            // treatment bay and patients already represented by our crews.
            return Clamp((visits*CorePeople/ParisPeople*.7f-DailyCalls()*.72f)*demand,0,1900);
        }
        void Generate(int minute){
            uint seed=Geo.Hash(unchecked((uint)minute+0xa93775u));
            // Mean multiplier 1 over the civil day. No real caller locations.
            int hour=(minute%1440+1440)%1440/60;
            float hourWeight=hour<6?.55f:hour<10?1.05f:hour<18?1.25f:hour<22?1.2f:.85f;
            float medical=fire?.medicalShare>0?Clamp(fire.medicalShare,.5f,.96f):.82f;
            float fireShare=fire?.interventions>0&&fire.fires>0?Clamp((float)fire.fires/fire.interventions,.005f,.10f):.023f;
            float rate=DailyCalls()*hourWeight/1440;
            // Independent draws keep the regular fire stream stable when a
            // health surge or storm adds a separate set of calls.
            float roll=Draw(seed+4);
            if(roll<rate*medical*Clamp(demand,.4f,3)){
                var cooling=city?.localParis?.Cooling;
                if(cooling!=null&&health.HeatDemand>0&&roll>=rate*medical*(demand-health.HeatDemand))
                    HeatCall(seed+5,cooling);
                else Spawn("Medical",seed+5);
            }
            if(Draw(seed+6)<rate*fireShare)Spawn("Fire",seed+7);
            var risk=city?.localParis?.Risk;
            float crashes=risk==null?rate*.052f*(1+storm):risk.DailyCrashes(storm)*risk.HourFactor(hour)/1440f;
            if(Draw(seed+8)<crashes)Spawn("Crash",seed+9,risk?.CrashPoint(seed+30,hour,storm)??default);
            if(Draw(seed+10)<rate*.35f*storm*storm)Spawn("Flood",seed+11);
            if(eventLoad>0&&Draw(seed+12)<rate*.46f*eventLoad)
                Spawn("Medical",seed+13,hotspot);
            Advance();
            float walk=WalkIns()*hourWeight/1440;
            for(int i=0;i<FloorToInt(walk+Draw(seed+1));i++)WalkIn(Geo.Hash(seed+(uint)i+2));
        }
        // Weighted reservoir sample on reachable roads. Only the excess due
        // to heat is redistributed, keeping ordinary incidents on their stream.
        void HeatCall(uint seed,ParisCooling cooling){
            float weight=0;
            int selected=-1;
            for(uint i=0;i<4;i++){
                int road=IncidentRoad(Geo.Hash(seed+i),default);
                if(road<0)continue;
                float exposure=cooling.LocalExposure(RoadPoint(road));
                weight+=exposure;
                if(Draw(seed+60+i)*weight<exposure)selected=road;
            }
            if(selected>=0)NewCall("Medical",selected,RoadPoint(selected),seed);
            else Spawn("Medical",seed);
        }
        void Spawn(string kind,uint seed,Vector3 near=default){
            int road=IncidentRoad(seed,near);
            if(road>=0)NewCall(kind,road,RoadPoint(road),seed);
        }
        internal void Trigger(string kind,Vector3 point){
            if(kind is not ("Fire" or "Medical" or "Crash" or "Flood")||calls.Count>=96)return;
            int count=calls.Count;
            Spawn(kind,Geo.Hash((uint)(FloorToInt(now)*117+serial)),point);
            if(calls.Count==count)return;
            var c=calls[count];
            c.current=true;
            if(kind=="Fire")c.evacuate=true;
            if(kind=="Medical")c.cardiac=true;
            Respond(c);
            Recount();
        }
        Call NewCall(string kind,int road,Vector3 point,uint seed,bool rescue=false){
            var c=new Call{id=++serial,kind=kind,seed=seed,road=road,point=point,position=point,
                current=posting, start=now,arrival=-1,ready=now,finish=now,stage="Queued",rescue=rescue,
                closure=kind!="Medical",evacuate=kind=="Fire"&&Draw(seed+21)<.35f,
                cardiac=kind=="Medical"&&!rescue&&Draw(seed+22)<.08f,
                pediatric=kind=="Medical"&&Draw(seed+23)<.14f};
            calls.Add(c);
            return c;
        }

        // Reserve the treatment place before leaving the scene. The reservation
        // survives the handover until a separate treatment clock expires.
        void Occupy(Site h,float until){
            h.occupied++;
            treatments.Add((h,until));
        }
        void Discharge(){
            for(int i=treatments.Count-1;i>=0;i--){
                if(treatments[i].until>now)continue;
                treatments[i].site.occupied--;
                treatments[i]=treatments[^1];
                treatments.RemoveAt(treatments.Count-1);
            }
        }
        void WalkIn(uint seed){
            Site best=null;
            float score=float.MaxValue;
            int offset=(int)(seed%(uint)Max(1,hospitals.Count));
            for(int i=0;i<hospitals.Count;i++){
                var h=hospitals[(i+offset)%hospitals.Count];
                int capacity=BedCount(h);
                if(h.occupied>=capacity)continue;
                float load=(float)h.occupied/capacity;
                if(load<score){score=load;best=h;}
            }
            if(best!=null)Occupy(best,now+90+180*Draw(seed));
        }

        static int ByDistance((Site site,float cost) a,(Site site,float cost) b){
            int order=a.cost.CompareTo(b.cost);
            return order!=0?order:string.CompareOrdinal(a.site.id,b.site.id);
        }
        // Try plausible candidates in distance order, with a real road path
        // required for every leg. Limit searches on disconnected maps.
        bool Find(Call c,bool transfer){
            candidates.Clear();
            float full=float.MaxValue;
            foreach(var s in transfer?hospitals:stations){
                if(s.road<0)continue;
                float cost=(s.point-c.point).sqrMagnitude;
                if(transfer){
                    if(BedCount(s)<=0||(c.pediatric?!s.pediatric:s.pediatricOnly))continue;
                    if(s.occupied>=BedCount(s)){full=Min(full,cost);continue;}
                }else if(s.busy>=UnitCount(s))continue;
                candidates.Add((s,cost));
            }
            // For critical medical cases a simulated mobile hospital team
            // can respond instead of occupying another fire station crew.
            if(!transfer&&(c.cardiac||c.rescue))
                foreach(var s in hospitals)
                    if(s.smur&&s.busy<UnitCount(s))candidates.Add((s,(s.point-c.point).sqrMagnitude));
            candidates.Sort(ByDistance);
            // Rotate after a failed attempt to reach stations beyond the
            // first few if a bridge or one-way approach is impassable.
            int first=c.skip;
            for(int i=0;i<Min(3,candidates.Count);i++){
                var (s,cost)=candidates[(first+i)%candidates.Count];
                if(!Leg(c,transfer?c.road:s.road,transfer?s.road:c.road,true))continue;
                c.skip=0;
                if(transfer){
                    if(full<cost)diverted++;
                    c.hospital=s;
                    c.stage="Transport";
                    c.closure=false;
                    Occupy(s,c.finish+90+180*Draw(c.seed+27));
                }else{
                    c.station=s;s.busy++;
                    c.stage="Responding";c.arrival=c.finish;
                }
                return true;
            }
            c.skip=candidates.Count>3?(first+3)%candidates.Count:0;
            c.finish=now+3;
            return false;
        }
        void Respond(Call c){
            if(!Find(c,false))return;
            if(c.cardiac)foreach(var a in aeds)if((a.point-c.point).sqrMagnitude<=175*175){
                c.aed=true;
                break;
            }
        }
        delegate bool Router(int from,int to,bool priority,out Vector3[] path,out float duration);
        Router router;
        ParisEmergency(Router router){this.router=router;}
        bool Leg(Call c,int from,int to,bool priority){
            router??=Route;
            if(!router(from,to,priority,out var path,out float duration)||path==null||path.Length<2||
                !(duration>=0&&duration<1440))return false;
            c.path=path;c.depart=now;c.finish=now+Max(1,duration);
            c.distance=0;
            for(int i=1;i<path.Length;i++)c.distance+=Vector3.Distance(path[i-1],path[i]);
            c.position=path[0];
            return true;
        }
        static Vector3 Along(Call c,float time){
            var line=c.path;
            float rest=c.distance*InverseLerp(c.depart,c.finish,time);
            for(int i=1;i<line.Length;i++){
                float d=Vector3.Distance(line[i-1],line[i]);
                if(rest<=d&&d>0)return Vector3.Lerp(line[i-1],line[i],rest/d);
                rest-=d;
            }
            return line[^1];
        }
        void Scene(Call c){
            if(c.kind is "Fire" or "Flood")Resolve(c,false);
            served++;
            meanResponse+=(c.arrival-c.start-meanResponse)/served;
            c.position=c.point;c.path=null;
            c.stage=c.evacuate?"Rescue":"On scene";
            int duration=c.kind switch{"Fire"=>65,"Flood"=>42,"Crash"=>35,_=>27};
            if(c.aed){assisted++;duration-=5;}
            c.finish=now+duration+FloorToInt(15*Draw(c.seed+25));
            if(c.evacuate)NewCall("Medical",c.road,c.point,Geo.Hash(c.seed+26),true);
            if(c.rescue)rescued++;
        }
        void Return(Call c){
            c.closure=false;
            c.stage="Returning";
            if(!Leg(c,c.hospital?.road??c.road,c.station.road,false)){
                // Out of sector until remobilization. Never draw a straight
                // return through closed streets, rivers or buildings.
                c.path=null;c.finish=now+30;c.stage="Repositioning";
            }
        }
        void Advance(){
            // Free resources before admitting new assignments. All runs reserve
            // their crew through the return leg, including hospital handover.
            for(int i=calls.Count-1;i>=0;i--){
                var c=calls[i];
                if(c.finish>now)continue;
                switch(c.stage){
                    case "Responding":Scene(c);break;
                    case "Rescue":
                    case "On scene":
                        if(c.kind is "Medical" or "Crash"){
                            c.stage="Awaiting bed";c.ready=now;
                        }else Return(c);
                        break;
                    case "Transport":
                        Resolve(c,false);
                        admitted++;c.path=null;c.position=c.hospital.point;
                        c.stage="Handover";c.finish=now+10;break;
                    case "Handover":Return(c);break;
                    case "Returning":
                    case "Repositioning":
                        c.station.busy--;calls.RemoveAt(i);break;
                }
            }
            // Ambulances already at a scene have first claim on a free bay.
            foreach(var c in calls){
                if(c.stage!="Awaiting bed"||c.finish>now)continue;
                if(!Find(c,true)&&now-c.ready>=60){Resolve(c,true);missed++;Return(c);}
            }
            for(int priority=1;priority>=0;priority--)
                foreach(var c in calls){
                    if(c.stage!="Queued"||c.finish>now||(c.rescue||c.cardiac?1:0)!=priority)continue;
                    Respond(c);
                }
            for(int i=calls.Count-1;i>=0;i--){
                var c=calls[i];
                if(c.stage=="Queued"&&now-c.start>=60){Resolve(c,true);missed++;calls.RemoveAt(i);}
            }
            Recount();
        }
        void Recount(){
            waiting=0;blocked.Clear();
            foreach(var c in calls){
                if(c.stage is "Queued" or "Awaiting bed")waiting++;
                if(c.closure)blocked.Add(c.road);
            }
        }
    }
}
