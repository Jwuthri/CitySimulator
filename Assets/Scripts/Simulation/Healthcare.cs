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
        public const int PickupMinutes=6;
        public int LeaveScene=>Arrival-Travel;
        public int AtScene=>LeaveScene-PickupMinutes;
        // The last minute of transport covers wheeling the patient from the
        // ambulance bay to admissions. The triage clock starts at Arrival.
        public int AtBay=>Arrival-1;
        internal bool Parked(float minute)=>Emergency&&Unit>0&&minute>=AtScene&&minute<Arrival&&
            (minute<LeaveScene||minute>=AtBay);
        public int ResponseMinutes => math.max(1,Arrival-Travel-PickupMinutes-Dispatch);
        public string Status(int now) => now<Call?"Expected":Emergency&&Travel==0?"No road route":
            now<Dispatch?"Awaiting unit":
            Emergency&&now<AtScene?"Responding":Emergency&&now<LeaveScene?"At scene":
            Emergency&&now>=AtBay&&now<Arrival?"Hospital handoff":now<Arrival?"En route":now<Start?"Waiting":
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
        public int Count,Day;
        public CareOrder Plan;
        struct Event : IComparable<Event>
        {
            public int Lot, Minute, Id, Index;
            public int Lane, Next;
            public int CompareTo(Event other) => Lot!=other.Lot?Lot.CompareTo(other.Lot):
                Minute!=other.Minute?Minute.CompareTo(other.Minute):Id.CompareTo(other.Id);
        }

        // Arrival order breaks ties, including waits capped at 9999 minutes.
        // At each acuity keep separate FIFO lists for patients needing a bed
        // and those who can start without one. Entries point into the sorted
        // arrival list and use one-based indices so zero is an empty link.
        const int Lanes=((int)Acuity.Critical+1)*2;
        static void Enqueue(NativeArray<int2> queues,NativeList<Event> arrivals,int position){
            int lane=arrivals[position].Lane;
            int2 ends=queues[lane];
            if(ends.y==0)ends.x=position+1;
            else{
                var tail=arrivals[ends.y-1];
                tail.Next=position+1;
                arrivals[ends.y-1]=tail;
            }
            ends.y=position+1;
            queues[lane]=ends;
        }

        static int Admit(NativeArray<int2> queues,NativeList<Event> arrivals,bool bedFree){
            for(int lane=Lanes-2;lane>=0;lane-=2){
                int head=queues[lane].x,ward=queues[lane+1].x;
                if(bedFree&&ward>0&&(head==0||ward<head))head=ward;
                if(head==0)continue;
                var next=arrivals[head-1];
                queues[next.Lane]=next.Next==0?default:new int2(next.Next,queues[next.Lane].y);
                return next.Index;
            }
            return -1;
        }

        struct Clinician
        {
            public int Id, Pace;
            public Department Specialty;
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
            if(calls.Length==0){teams.Dispose();calls.Dispose();return;}
            calls.Sort();
            var arrivals=new NativeList<Event>(Allocator.Temp);
            var units=new NativeList<int>(Allocator.Temp);
            var beds=new NativeList<int>(Allocator.Temp);
            var rooms=new NativeList<int2>(Allocator.Temp);
            var queues=new NativeArray<int2>(Lanes,Allocator.Temp);
            var staff=new NativeList<Clinician>(Allocator.Temp);
            for(int first=0;first<calls.Length;){
                int lot=calls[first].Lot,last=first;
                var t=Map[lot];
                arrivals.Clear();rooms.Clear();
                for(int lane=0;lane<Lanes;lane++)queues[lane]=default;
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
                    if(v.Emergency && v.Dispatch==Visit.Pending && v.Travel>0 && t.jobs>0){
                        int unit=Earliest(units);
                        int dispatch=math.max(0,math.max(v.Call,units[unit]));
                        while(dispatch<1440 && !teams.ContainsKey(3*lot+dispatch/480))dispatch=(dispatch/480+1)*480;
                        if(dispatch<1440){
                            v.Dispatch=dispatch;v.Unit=unit+1;
                            int response=c.HomeMinutes>0?c.HomeMinutes:v.Travel;
                            v.Arrival=dispatch+response+Visit.PickupMinutes+v.Travel;
                            units[unit]=v.Arrival+10;
                        }
                    }
                    c.Visit=v;
                    c.StartMinute=v.Arrival;
                    c.EndMinute=v.Leave;
                    c.Commute=v.Arrival==Visit.Pending?0:v.Travel;
                    if(v.Start==Visit.Pending && v.Arrival<1440){
                        e.Minute=v.Arrival;
                        e.Lane=2*math.min((int)Acuity.Critical,(int)v.Priority)+(v.Inpatient?1:0);
                        arrivals.Add(e);
                    }
                    People[e.Index]=c;
                }
                arrivals.Sort();
                // Non-preemptive triage. Skip a bed-blocked case so ambulatory
                // patients can still use a free consulting room.
                int cursor=0,admitted=0,shift=-1,bed=Earliest(beds);
                int capacity=Catalog.Rooms(t);
                for(int now=0;now<1440 && admitted<arrivals.Length;){
                    while(cursor<arrivals.Length && arrivals[cursor].Minute<=now)
                        Enqueue(queues,arrivals,cursor++);
                    // A clinician's productivity and specialty are fixed for
                    // the shift. Only room occupancy changes between arrivals.
                    if(shift!=now/480){
                        shift=now/480;
                        staff.Clear();
                        // A temporary locum uses one real room and the same admission queue.
                        if(Plan.Active(Day)&&!Plan.Referral&&Plan.source==lot+1&&Plan.shift==shift&&t.power&&t.water&&t.connected)
                            staff.Add(new Clinician{Id=-1,Pace=100,Specialty=Department.General});
                        if(teams.TryGetFirstValue(3*lot+shift,out int who,out var it)){
                            do{
                                var person=People[who];
                                staff.Add(new Clinician{Id=person.Id,Pace=person.Productivity,Specialty=person.Specialty});
                            }while(teams.TryGetNextValue(out who,ref it));
                        }
                    }
                    int next=(now/480+1)*480;
                    if(cursor<arrivals.Length)next=math.min(next,arrivals[cursor].Minute);
                    for(int r=rooms.Length-1;r>=0;r--)
                        if(rooms[r].x<=now)rooms.RemoveAtSwapBack(r);
                        else next=math.min(next,rooms[r].x);
                    while(rooms.Length<capacity && rooms.Length<staff.Length && admitted<cursor){
                        if(beds[bed]>now)next=math.min(next,beds[bed]);
                        int index=Admit(queues,arrivals,beds[bed]<=now);
                        if(index<0)break;
                        admitted++;
                        var c=People[index];var v=c.Visit;
                        // Assign a free admitting clinician, favoring the matching
                        // specialty. The oncoming team inherits unfinished visits.
                        int top=-1, pace=100;
                        for(int k=0;k<staff.Length;k++){
                            var clinician=staff[k];
                            bool free=true;
                            for(int r=0;r<rooms.Length;r++)
                                if(rooms[r].y==clinician.Id){free=false;break;}
                            if(!free)continue;
                            bool match=v.Service!=Department.General && clinician.Specialty==v.Service;
                            int score=(match?300:0)+clinician.Pace;
                            if(score>top || score==top && clinician.Id<v.Provider){
                                top=score;pace=clinician.Pace;v.Provider=clinician.Id;v.Specialist=match;
                            }
                        }
                        // Each ten points below 90 adds a five-minute handoff buffer.
                        v.Start=now;v.Finish=now+v.Duration+5*(math.max(0,90-pace)/10);v.Leave=v.Finish;
                        if(v.Inpatient){
                            v.Bed=bed+1;
                            v.Leave+=(v.Emergency?1080:360)+v.Loss(now)*6;
                            beds[bed]=v.Leave;
                            bed=Earliest(beds);
                        }
                        rooms.Add(new int2(v.Finish,v.Provider));next=math.min(next,v.Finish);
                        c.EndMinute=v.Leave;c.Visit=v;People[index]=c;
                    }
                    now=next;
                }
                first=last;
            }
            teams.Dispose();queues.Dispose();staff.Dispose();rooms.Dispose();beds.Dispose();units.Dispose();arrivals.Dispose();calls.Dispose();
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
