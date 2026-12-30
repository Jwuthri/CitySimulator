using System;
using static System.Math;

namespace Haven
{
    // The household keeps its reserved beds while one member needs assistance.
    // Use the citizen ID across a rebuild, never the mutable population slot.
    [Serializable]
    public struct FireRescue
    {
        public int day,home,resident,arrival,clinic;
        public bool rescued;
        internal bool Today(int today)=>resident>0&&day==today;
        internal float Seconds(float minute)=>(minute-arrival)*60;
        internal const int Begin=17,ReachGround=74,ClearLadder=91;
        internal string Stage(float minute){
            float seconds=Seconds(minute);
            if(arrival==0||seconds<0)return "Waiting for fire crew";
            if(seconds<23)return "Trapped at window";
            if(seconds<48)return "Ladder rescue";
            if(seconds<ReachGround)return "Descending ladder";
            return clinic<0?"Rescued · No ambulance access":"Rescued";
        }
    }

    public sealed partial class CitySim
    {
        void AwaitLadder(int home,int minute){
            ref var r=ref State.civic.rescue;
            if(r.Today(State.Day)||State.civic.engine<0)return;
            float hour=minute/60f;
            int best=-1;
            for(int i=0;i<Tiles[home].people;i++){
                if(!TryResident(home,i,out var c)||c.RegionalJob!=0||c.ClinicLot>=0||
                    c.Employer==Kind.Clinic||c.Destination(hour)!=home||
                    c.Trip(hour,out _,out _,out _)||c.OutingTrip(hour,out _,out _,out _))continue;
                int need=100-c.Health+(c.Age>=65?80:c.Age<12?55:0);
                if(need<=best)continue;
                best=need;
                r=new FireRescue{day=State.Day,home=home,resident=c.Id,clinic=-1};
            }
        }

        bool StartRescue(ref CivicLife call){
            ref var r=ref call.rescue;
            var o=call.order;
            if(!r.Today(State.Day)||r.arrival!=0||o.arrival<=0)return false;
            if(!ScheduledById(r.resident,out var c,out int slot)||c.Home!=r.home||
                Tiles[r.home].kind!=Kind.Homes){r=default;return false;}
            r.arrival=o.arrival;
            foreach(var front in call.fronts)if(front.lot==r.home)r.arrival=Max(r.arrival,front.start);
            int road=LoadingPoint(Frontage(r.home),out _);
            int distance=int.MaxValue;
            if(road>=0)for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(Tiles[id].kind!=Kind.Clinic)continue;
                int d=Journey.Blocks(r.home,id,size);
                if(d>=distance||!StaffedStation(id,r.arrival))continue;
                int access=Frontage(id);
                if(!EngineRoute(access,road,out _)||!EngineRoute(road,access,out _))continue;
                r.clinic=id;distance=d;
            }
            c.Health=Max(1,c.Health-12);
            residents[sites[r.home].Start+slot]=c;
            CivicLife.Add(ref call.paper,r.day,"Fire crew sent to a window",c.Name+
                (r.clinic<0?" needs assistance · No reachable staffed hospital":" needs rescue and emergency care"),r.home);
            return true;
        }
    }
}
