using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisMedicalRecord
    {
        public long resident,clinic;
        public int adjustment;
        public Haven.Visit visit;
    }
    public sealed partial class CityState
    {
        public ParisMedicalRecord[] ParisPatients;
    }

    internal sealed partial class ParisRegion
    {
        internal struct Run
        {
            internal Kind kind;
            internal int source,target,unit,person,crew,dispatch,arrival,depart,finish;
            internal string Label=>kind==Kind.Clinic?"Ambulance":kind==Kind.Waste?"Collection":kind==Kind.Fire?"Fire engine":"Police";
            internal string Status(float time)=>time<dispatch?"Queued":time<arrival?"Responding":
                time<depart?"On scene":time<finish?kind==Kind.Clinic?"Taking patient to hospital":"Returning":"Complete";
        }
        internal readonly List<Run> runs=new();
        internal readonly Dictionary<int,Haven.Visit> cases=new();
        readonly Dictionary<long,ParisMedicalRecord> carry=new();
        readonly Dictionary<long,int> facilities=new();
        readonly List<ParisMedicalRecord> tomorrow=new();
        readonly List<int> patients=new(),staff=new(),hospitals=new();
        readonly Dictionary<int,int> hospitalIndex=new();
        readonly Dictionary<int,int> nextUnit=new(),crewFree=new();
        readonly Dictionary<int,List<int>> teams=new(),assignments=new();
        internal int ActiveDuty(int n,float time){
            if(assignments.TryGetValue(n,out var duties))foreach(int id in duties){
                var run=runs[id];
                if(time%86400>=run.dispatch&&time%86400<run.finish)return id;
            }
            return -1;
        }
        internal int medicalCalls,admissions,missedCalls;

        void PrepareCare(bool advance){
            if(advance)sim.State.ParisPatients=tomorrow.ToArray();
            carry.Clear();tomorrow.Clear();cases.Clear();patients.Clear();staff.Clear();
            runs.Clear();nextUnit.Clear();crewFree.Clear();teams.Clear();assignments.Clear();facilities.Clear();hospitals.Clear();hospitalIndex.Clear();
            medicalCalls=admissions=missedCalls=0;
            foreach(var record in sim.State.ParisPatients??Array.Empty<ParisMedicalRecord>())carry[record.resident]=record;
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(a.kind!=Kind.Clinic||!a.Open)continue;
                facilities[a.key]=j;hospitalIndex[j]=hospitals.Count;hospitals.Add(j);
            }
        }
        bool Continuing(int n){
            ref var r=ref people[n];
            if(!carry.TryGetValue(r.key,out var record))return false;
            r.health=Clamp(r.health+record.adjustment,1,100);
            if(record.clinic==0){
                record.adjustment-=Sign(record.adjustment);
                carry[r.key]=record;
                return false;
            }
            if(!facilities.TryGetValue(record.clinic,out int hospital)||places[hospital].hub!=places[r.home].hub){
                // A closure discharges the patient back to their registered address.
                r.health=Max(1,r.health-5);return false;
            }
            r.work=hospital;r.visit=Kind.Clinic;
            return true;
        }
        // Compact only clinicians and patients into the same native triage,
        // shift, bed, ambulance and treatment scheduler used by central Paris.
        void HospitalDay(int day){
            for(int j=0;j<personCount;j++){
                ref var r=ref people[j];
                if(r.work<0||places[r.work].Central)continue;
                var kind=places[r.work].kind;
                if(r.Employed&&Catalog.Response(kind)){
                    if(!teams.TryGetValue(r.work,out var team))teams.Add(r.work,team=new List<int>());
                    team.Add(j);
                    if(r.trip<0){
                        int duration=r.arrive-r.leave;
                        int start=kind==Kind.Waste?21600+team.Count%3*7200:team.Count%3*28800;
                        r.arrive=start;r.leave=start-duration;r.back=start+28800;r.finish=r.back+duration;
                    }
                }
                if(kind!=Kind.Clinic)continue;
                if(r.visit==Kind.Clinic)patients.Add(j);
                else if(r.Employed)staff.Add(j);
            }
            var current=new HashSet<long>();
            foreach(int n in patients)current.Add(people[n].key);
            foreach(var pair in carry)
                if(pair.Value.clinic==0&&pair.Value.adjustment!=0&&!current.Contains(pair.Key))tomorrow.Add(pair.Value);
            if(patients.Count==0)return;
            using var clinicBuffer=new NativeArray<Tile>(hospitals.Count,Allocator.TempJob);
            using var rosterBuffer=new NativeArray<Citizen>(staff.Count+patients.Count,Allocator.TempJob);
            var clinics=clinicBuffer;var roster=rosterBuffer;
            var shifts=new int[hospitals.Count];
            for(int i=0;i<hospitals.Count;i++)clinics[i]=Building(hospitals[i]);
            for(int i=0;i<staff.Count;i++){
                ref var r=ref people[staff[i]];
                int h=hospitalIndex[r.work];
                int shift=r.trip<0?(++shifts[h])%3:Clamp((r.arrive+14400)/28800,0,2);
                roster[i]=new Citizen{Id=r.name,Home=-1,Work=h,Age=r.age,Health=r.health,
                    Employer=Kind.Clinic,Shift=shift,IncomeTier=2};
                if(r.trip<0){
                    int duration=r.arrive-r.leave;
                    r.arrive=shift*28800;r.leave=r.arrive-duration;r.back=r.arrive+28800;r.finish=r.back+duration;
                }
            }
            for(int i=0;i<patients.Count;i++){
                ref var r=ref people[patients[i]];
                int h=hospitalIndex[r.work];
                Haven.Visit visit;
                if(carry.TryGetValue(r.key,out var old)&&old.clinic==places[r.work].key)visit=old.visit;
                else{
                    uint draw=Geo.Hash((uint)(r.name+day*3217));
                    var priority=draw%20==0?Acuity.Critical:draw%5==0?Acuity.Urgent:Acuity.Routine;
                    int travel=priority==Acuity.Critical?TravelSeconds(r.home,r.work)/60+1:Max(1,(r.arrive-r.leave+59)/60);
                    int call=priority==Acuity.Critical?(int)((draw>>6)%1380):Max(0,r.arrive/60-travel);
                    visit=new Haven.Visit{Call=call,Travel=travel,Priority=priority,Service=priority==Acuity.Critical?
                        Department.Trauma:r.age>=65?Department.Geriatrics:Department.General,Ward=(draw>>8)%4==0,
                        Dispatch=priority==Acuity.Critical?Haven.Visit.Pending:call,
                        Arrival=priority==Acuity.Critical?Haven.Visit.Pending:call+travel,
                        Start=Haven.Visit.Pending,Finish=Haven.Visit.Pending,Leave=Haven.Visit.Pending};
                }
                roster[i+staff.Count]=new Citizen{Id=r.name,Home=-1,Work=-1,Health=r.health,
                    Age=r.age,ClinicAddress=h+1,Visit=visit};
            }
            new CareJob{Map=clinics,People=roster,Count=roster.Length}.Schedule().Complete();
            for(int i=0;i<patients.Count;i++){
                int n=patients[i];
                ref var r=ref people[n];
                var v=roster[i+staff.Count].Visit;
                cases[n]=v;
                if(v.Start<1440)admissions++;
                if(v.Emergency){
                    medicalCalls++;
                    r.car=false;
                    if(v.Dispatch>=1440){missedCalls++;areas[places[r.home].hub].unanswered++;}
                    else if(v.Arrival>=0){
                        int arrival=(v.Arrival-v.Travel-6)*60;
                        AddRun(new Run{kind=Kind.Clinic,source=r.work,target=r.home,unit=v.Unit,person=n,crew=-1,
                            dispatch=v.Dispatch*60,arrival=arrival,depart=arrival+360,finish=v.Arrival*60});
                    }
                }
                r.arrive=v.Arrival*60;r.leave=r.arrive-v.Travel*60;
                r.back=v.Leave*60;r.finish=r.back+v.Travel*60;
                int delta=(v.Leave<=1440?v.Benefit:0)-v.Loss(1440)+v.Loss(0);
                if(carry.TryGetValue(r.key,out var history))delta+=history.adjustment;
                var next=new ParisMedicalRecord{resident=r.key,adjustment=Clamp(delta,-60,20)};
                if(v.Leave>1440){
                    v.Roll();next.clinic=places[r.work].key;next.visit=v;
                }
                if(next.clinic!=0||next.adjustment!=0)tomorrow.Add(next);
            }
        }
        int TravelSeconds(int from,int to){
            int a=places[from].node,b=places[to].node,join=Join(a,b);
            float length=Access(from)+Access(to)-2*streets[join].length;
            float delay=streets[a].delay+streets[b].delay-2*streets[join].delay;
            return 15+(int)(length/11+delay*.35f);
        }
        void AddRun(Run run){
            areas[places[run.source].hub].dispatches.Add(runs.Count);
            if(run.crew>=0){
                if(!assignments.TryGetValue(run.crew,out var duties))assignments[run.crew]=duties=new List<int>();
                duties.Add(runs.Count);crewFree[run.crew]=run.finish;
            }
            runs.Add(run);
        }
        void Dispatch(int day){
            HospitalDay(day);
            // Persistent addresses determine the calls. A crew cannot be in
            // two places at once, even for an unattended neighbourhood.
            var calls=new List<(int time,int lot,Kind kind)>();
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(!a.Open||a.filled+a.residents==0)continue;
                uint seed=Geo.Hash((uint)(a.key+day*196613L));
                if(seed%1000<6)calls.Add(((int)(seed%82800),j,Kind.Police));
                if((seed>>10)%1000<(a.kind==Kind.Industry?9:2))calls.Add(((int)((seed>>7)%82800),j,Kind.Fire));
                if((seed>>18)%41==0)calls.Add((21600+(int)(seed%36000),j,Kind.Waste));
            }
            calls.Sort();
            foreach(var call in calls){
                int source=Connected(call.lot,call.kind);
                if(source<0){missedCalls++;areas[places[call.lot].hub].unanswered++;continue;}
                int units=Max(1,places[source].filled/3),start=int.MaxValue,best=-1,member=-1;
                int travel=TravelSeconds(source,call.lot),scene=call.kind==Kind.Fire?900:call.kind==Kind.Police?480:80;
                int duration=travel*2+scene;
                if(teams.TryGetValue(source,out var team))foreach(int n in team){
                    ref var worker=ref people[n];
                    crewFree.TryGetValue(n,out int available);
                    for(int k=0;k<units;k++){
                        nextUnit.TryGetValue(source*256+k,out int free);
                        int time=Max(Max(call.time,free),Max(worker.arrive,available));
                        if(time+duration>worker.back||time>=start)continue;
                        best=k;start=time;member=n;
                    }
                }
                if(member<0||start+duration>=86400){missedCalls++;areas[places[source].hub].unanswered++;continue;}
                int finish=start+duration;
                nextUnit[source*256+best]=finish;
                AddRun(new Run{kind=call.kind,source=source,target=call.lot,unit=best+1,person=-1,crew=member,
                    dispatch=start,arrival=start+travel,depart=start+travel+scene,finish=finish});
            }
        }
    }
}
