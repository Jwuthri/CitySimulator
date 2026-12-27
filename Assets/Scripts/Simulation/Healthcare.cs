using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public enum Department : byte { General, Trauma, Pediatrics, Geriatrics, Acute }
    public enum Acuity : byte { None, Routine, Urgent, Critical }

    // All times are minutes from today's midnight. Negative times retain the
    // actual wait for patients handed over by the previous day's team.
    [Serializable]
    public struct Visit
    {
        public const int Pending = 1000000;
        public Acuity Priority;
        public Department Service;
        public int Provider;
        public bool Specialist;
        public int Call, Dispatch, Arrival, Start, Finish, Leave, Unit, Bed, Travel;
        public bool Emergency => Priority == Acuity.Critical;
        public bool Inpatient => Emergency || (Priority == Acuity.Urgent && Ward);
        public bool Ward;
        public int Target => Emergency ? 20 : Priority == Acuity.Urgent ? 60 : 120;
        public int Duration => Emergency ? 90 : Priority == Acuity.Urgent ? 45 : 30;
        public int Delay(int now) => math.max(0,math.min(now,Start)-Call);
        public int Loss(int now)
        {
            int late=math.max(0,Delay(now)-Target);
            return math.min(Emergency?85:Priority==Acuity.Urgent?40:15,
                late/(Emergency?3:Priority==Acuity.Urgent?12:30));
        }
        public int Benefit => (Emergency?12:Priority==Acuity.Urgent?7:3)+(Specialist?2:0);
        public int Risk(int health,int now) => !Emergency?0:math.clamp((55-health)/4+Loss(now)/2,0,85);
        public bool Fatal(int id,int health,int day) =>
            math.hash(new uint2((uint)id,(uint)(day*1440+Call)))%100 < Risk(health,1440);
        public string Status(int now) => now<Call?"Expected":now<Dispatch?"Awaiting unit":
            now<Arrival-Travel?"Responding":now<Arrival?"En route":now<Start?"Waiting":
            now<Finish?"In treatment":now<Leave?"Recovering":"Discharged";

        public void Roll()
        {
            Call-=1440;
            if(Dispatch!=Pending)Dispatch-=1440;
            if(Arrival!=Pending)Arrival-=1440;
            if(Start!=Pending){Start-=1440;Finish-=1440;Leave-=1440;}
        }

        // Re-plan today's events on refresh, preserving yesterday's commitments.
        public void Rewind()
        {
            if(Start>=0){Start=Finish=Leave=Pending;Bed=Provider=0;Specialist=false;}
            if(Emergency && Dispatch>=0){Dispatch=Arrival=Pending;Unit=0;}
        }
    }

    [Serializable]
    public struct Handover { public int Slot, Id, Address; public Visit Visit; }
    public sealed partial class CityState { public Handover[] HospitalCases; public int HospitalDeaths; }

    [BurstCompile]
    internal struct CareJob : IJob
    {
        public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<Tile> Map;
        public int Count;
        struct Event : IComparable<Event>
        {
            public int Lot, Minute, Id, Index;
            public int CompareTo(Event other) => Lot!=other.Lot?Lot.CompareTo(other.Lot):
                Minute!=other.Minute?Minute.CompareTo(other.Minute):Id.CompareTo(other.Id);
        }

        public void Execute()
        {
            var teams=new NativeParallelMultiHashMap<int,int>(64,Allocator.Temp);
            var calls=new NativeList<Event>(Allocator.Temp);
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Employer==Kind.Clinic && !c.Absent)teams.Add(3*c.Work+c.Shift,i);
                if(c.ClinicLot>=0)calls.Add(new Event{Lot=c.ClinicLot,Minute=c.Visit.Call,Id=c.Id,Index=i});
            }
            calls.Sort();
            var arrivals=new NativeList<Event>(Allocator.Temp);
            var units=new NativeList<int>(Allocator.Temp);
            var beds=new NativeList<int>(Allocator.Temp);
            var rooms=new NativeList<int2>(Allocator.Temp);
            var waiting=new NativeList<int>(Allocator.Temp);
            for(int first=0;first<calls.Length;){
                int lot=calls[first].Lot,last=first;
                var t=Map[lot];
                arrivals.Clear();waiting.Clear();rooms.Clear();
                Reset(ref units,Catalog.Ambulances(t));
                Reset(ref beds,Catalog.Beds(t));
                while(last<calls.Length && calls[last].Lot==lot){
                    var v=People[calls[last++].Index].Visit;
                    if(v.Unit>0 && v.Unit<=units.Length)units[v.Unit-1]=math.max(units[v.Unit-1],v.Arrival+10);
                    if(v.Bed>0 && v.Bed<=beds.Length)beds[v.Bed-1]=v.Leave;
                    if(v.Start<0 && v.Finish>0)rooms.Add(new int2(v.Finish,v.Provider));
                }
                for(int j=first;j<last;j++){
                    Event e=calls[j];
                    var c=People[e.Index];
                    var v=c.Visit;
                    if(v.Emergency && v.Dispatch==Visit.Pending && t.jobs>0){
                        int unit=Earliest(units);
                        int dispatch=math.max(0,math.max(v.Call,units[unit]));
                        while(dispatch<1440 && !teams.ContainsKey(3*lot+dispatch/480))dispatch=(dispatch/480+1)*480;
                        if(dispatch<1440){
                            v.Dispatch=dispatch;v.Unit=unit+1;
                            v.Arrival=dispatch+2*v.Travel+6;
                            units[unit]=v.Arrival+10;
                        }
                    }
                    c.Visit=v;
                    c.StartMinute=v.Arrival;
                    c.EndMinute=v.Leave;
                    c.Commute=v.Arrival==Visit.Pending?0:v.Travel;
                    if(v.Start==Visit.Pending && v.Arrival<1440){
                        e.Minute=v.Arrival;arrivals.Add(e);
                    }
                    People[e.Index]=c;
                }
                arrivals.Sort();
                // Non-preemptive triage. Skip a bed-blocked case so ambulatory
                // patients can still use a free consulting room.
                int cursor=0;
                for(int now=0;now<1440 && (cursor<arrivals.Length||waiting.Length>0);){
                    while(cursor<arrivals.Length && arrivals[cursor].Minute<=now)
                        waiting.Add(arrivals[cursor++].Index);
                    int next=(now/480+1)*480;
                    if(cursor<arrivals.Length)next=math.min(next,arrivals[cursor].Minute);
                    for(int r=rooms.Length-1;r>=0;r--)
                        if(rooms[r].x<=now)rooms.RemoveAtSwapBack(r);
                        else next=math.min(next,rooms[r].x);
                    while(rooms.Length<Catalog.Rooms(Map[lot]) && rooms.Length<teams.CountValuesForKey(3*lot+now/480) && waiting.Length>0){
                        int bed=Earliest(beds),best=-1,rank=-1;
                        if(beds[bed]>now)next=math.min(next,beds[bed]);
                        for(int w=0;w<waiting.Length;w++){
                            var request=People[waiting[w]].Visit;
                            if(request.Inpatient && beds[bed]>now)continue;
                            int score=(int)request.Priority*10000+math.min(9999,now-request.Arrival);
                            if(score>rank){best=w;rank=score;}
                        }
                        if(best<0)break;
                        int index=waiting[best];waiting.RemoveAt(best);
                        var c=People[index];var v=c.Visit;
                        // Assign a free admitting clinician, favoring the matching
                        // specialty. The oncoming team inherits unfinished visits.
                        int top=-1, pace=100;
                        if(teams.TryGetFirstValue(3*lot+now/480,out int who,out var it)){
                            do{
                                var clinician=People[who];
                                bool free=true;
                                for(int r=0;r<rooms.Length;r++)if(rooms[r].y==clinician.Id)free=false;
                                if(!free)continue;
                                bool match=v.Service!=Department.General && clinician.Specialty==v.Service;
                                int score=(match?300:0)+clinician.Productivity;
                                if(score>top || score==top && clinician.Id<v.Provider){
                                    top=score;pace=clinician.Productivity;v.Provider=clinician.Id;v.Specialist=match;
                                }
                            }while(teams.TryGetNextValue(out who,ref it));
                        }
                        // Each ten points below 90 adds a five-minute handoff buffer.
                        v.Start=now;v.Finish=now+v.Duration+5*(math.max(0,90-pace)/10);v.Leave=v.Finish;
                        if(v.Inpatient){
                            v.Bed=bed+1;
                            v.Leave+=(v.Emergency?1080:360)+v.Loss(now)*6;
                            beds[bed]=v.Leave;
                        }
                        rooms.Add(new int2(v.Finish,v.Provider));next=math.min(next,v.Finish);
                        c.EndMinute=v.Leave;c.Visit=v;People[index]=c;
                    }
                    now=next;
                }
                first=last;
            }
            teams.Dispose();waiting.Dispose();rooms.Dispose();beds.Dispose();units.Dispose();arrivals.Dispose();calls.Dispose();
        }

        static void Reset(ref NativeList<int> list,int count){
            list.Clear();for(int i=0;i<count;i++)list.Add(0);
        }
        static int Earliest(NativeList<int> list){
            int best=0;
            for(int i=1;i<list.Length;i++)if(list[i]<list[best])best=i;
            return best;
        }
    }
}
