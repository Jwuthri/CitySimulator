using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using static System.Math;

namespace Haven
{
    // Share the contact validation and matching passes while keeping a compact
    // schedule for the region instead of a second full transit plan per citizen.
    [BurstCompile]
    internal struct RestoreParisBonds : IJob
    {
        public RestoreBondsJob restore;
        [ReadOnly] public NativeArray<SocialSchedule> schedules;
        public void Execute()=>restore.Rebuild(schedules);
    }

    internal sealed partial class ParisRegion
    {
        readonly Dictionary<long,int> identities=new();
        int nextIdentity,calendar;
        bool residentsReady;
        SocialIndex index;
        NativeList<SocialBond> bonds;
        NativeArray<int4> contacts,venues;
        NativeArray<SocialSchedule> schedules;
        FamilyBook relatives;
        internal int Weddings=>relatives.Totals[0].Weddings;
        internal int BondCount=>bonds.IsCreated?bonds.Length:0;
        readonly Dictionary<int,int> commuters=new();
        internal bool HasPerson(int id)=>index.IsCreated&&index.TryGetValue(id,out _);
        internal int PersonById(int id){
            if(index.IsCreated&&index.TryGetValue(id,out int n)&&n<population)return n;
            return commuters.TryGetValue(id,out int commuter)?commuter:-1;
        }
        internal SocialTie Relation(int n,int other)=>(uint)n<personCount&&(uint)other<personCount?
            Pair(people[n].identity,people[other].identity):default;
        internal SocialTie Pair(int id,int other){
            if(id==other||!index.TryGetValue(id,out int slot))return default;
            int edge=Graph().Find(slot,id,other);
            return edge<0?default:new SocialTie(bonds[edge],id);
        }
        internal int Relations(int n,SocialTie[] rows)=>ContactsOf(people[n].identity,rows);
        internal int ContactsOf(int id,SocialTie[] rows){
            if(rows==null||rows.Length==0||!index.TryGetValue(id,out int n))return 0;
            return CitySim.ListTies(id,contacts[n],bonds,rows);
        }
        internal bool Conversation(int n,int other)=>(uint)n<personCount&&(uint)other<personCount&&
            Chat(people[n].identity,people[other].identity);
        internal bool Chat(int id,int other){
            if(id==other||!index.TryGetValue(id,out int a)||!index.TryGetValue(other,out int b))return false;
            if(!Graph().Meet(a,b,MeetingPlace.Conversation))return false;
            foreach(int i in new[]{a,b})if(i>=population)sim.SocialBonus(i-population,MoodJob.Bonus(contacts[i],bonds));
            return true;
        }
        long happinessTotal;
        internal int CombinedMood(CityStats core)=>(int)((happinessTotal+(long)core.Population*core.Happiness)/
            Max(1,core.Population+population));
        SocialJob Graph()=>new SocialJob{People=schedules,Families=relatives,Bonds=bonds,
            Contacts=contacts,Venues=venues,Day=calendar,Count=population+cityCount};

        void DisposeContacts(){
            if(index.IsCreated)index.Dispose();
            if(contacts.IsCreated)contacts.Dispose();
            if(schedules.IsCreated)schedules.Dispose();
        }
        void DisposeResidents(){
            DisposeContacts();
            if(venues.IsCreated)venues.Dispose();
            if(bonds.IsCreated)bonds.Dispose();

        }

        // Regional places occupy the first block of venue IDs. Commuters
        // use the very same home and workplace keys as their local colleagues.
        int VenueId(int j)=>j<0?-1:places[j].Central?coreStart+(int)(-1-places[j].key):j;
        Outing Ventured(Outing o)=>o.Valid?new Outing(coreStart+o.Lot,o.Start,o.End-o.Start,o.Walk,o.Shopping):default;
        void AdvanceRegionalHouseholds(int day,bool advance,int demand,ref CityStats stats){
            int capacity=coreStart+Grid.Count;
            if(!venues.IsCreated||venues.Length<capacity){
                if(venues.IsCreated)venues.Dispose();
                venues=new NativeArray<int4>(capacity+4096,Allocator.Persistent);
            }
            // Lay out the whole central roster once, in household order,
            // including commuters who no longer have a regional assignment.
            for(int k=0;k<cityCount;k++){
                var c=sim.DailySchedule(k);
                c.Home+=coreStart;
                if(c.Daytime>=0)c.Daytime+=coreStart;
                c.Shopping=Ventured(c.Shopping);c.Leisure=Ventured(c.Leisure);
                schedules[population+k]=c;
            }
            commuters.Clear();
            for(int n=population;n<personCount;n++){
                ref var r=ref people[n];
                r.identity=r.name;
                commuters[r.name]=n;
                if(r.work<0||!sim.CoreIndex(r.name,out int k))continue;
                var c=schedules[population+k];
                c.Daytime=VenueId(r.work);c.Place=MeetingPlace.Work;
                c.Start=r.arrive/60;c.End=r.back/60;
                schedules[population+k]=c;
            }
            for(int n=0;n<population;n++){
                ref var r=ref people[n];
                r.account=-1;
                bool outing=r.visit==Kind.Shops||r.visit==Kind.Park;
                int start=r.work<0?570:r.arrive/60,end=r.work<0?615:r.back/60;
                var s=new SocialSchedule{Id=r.identity,Home=r.home,Age=r.age,BirthDay=r.birthday,
                    Available=r.age>=6&&r.visit!=Kind.Clinic,Daytime=outing?-1:VenueId(r.work),
                    Start=start,End=end,Place=r.Employed?MeetingPlace.Work:MeetingPlace.School};
                if(outing){
                    var visit=new Outing(VenueId(r.work),start,Clamp(end-start,1,255),0,r.visit==Kind.Shops);
                    if(visit.Shopping)s.Shopping=visit;else s.Leisure=visit;
                }
                schedules[n]=s;
            }
            // A scheduled job must receive an initialized native container even
            // for the unused central-plan input.
            using var empty=new NativeArray<Citizen>(0,Allocator.TempJob);
            var restoredBonds=new RestoreParisBonds{schedules=schedules,restore=new RestoreBondsJob{
                Plans=empty,Index=index,Bonds=bonds,Contacts=contacts,Families=relatives,
                Count=population+cityCount,Day=day,Advance=advance}}.Schedule();
            var done=advance||firstBook&&!restoredBook?Graph().Schedule(restoredBonds):restoredBonds;
            try{Finances(day,advance,demand,sim.opening);}
            finally{done.Complete();}
            // Include suburban satisfaction in the population-weighted HUD.
            // The central census and local service reports retain their scope.
            happinessTotal=0;
            const int block=8192;
            Parallel.For(0,(population+block-1)/block,()=>0L,(k,_,sum)=>{
                for(int n=k*block,end=Min(population,n+block);n<end;n++)sum+=Occupant(n).Happiness;
                return sum;
            },sum=>System.Threading.Interlocked.Add(ref happinessTotal,sum));
            if(cityCount>0)stats.Happiness=sim.ApplyParisMood(contacts,bonds,population,cityCount);
            sim.State.Milestones=relatives.Totals[0];
            EndOldContracts();
            if(!advance&&!sim.opening||day%90==0){
                using var keys=relatives.Relatives.GetKeyArray(Allocator.Temp);
                foreach(int id in keys){
                    if(!HasPerson(id)){relatives.Relatives.Remove(id);continue;}
                    var f=relatives.Member(id);
                    if(f.Spouse!=0&&!HasPerson(f.Spouse)){f.Spouse=0;relatives.Relatives[id]=f;}
                }
            }
        }
    }
    public sealed partial class CitySim
    {
        internal SocialSchedule DailySchedule(int i)=>socialSchedules[i];
        internal bool CoreIndex(int id,out int i)=>socialIndex.TryGetValue(id,out i);
        internal int ApplyParisMood(NativeArray<int4> links,NativeList<SocialBond> graph,int start,int count){
            // The regional workforce is known only after the central ledger.
            // Publish the final relationship bonus to both layers of the map.
            int sum=0;
            for(int i=0;i<count;){
                int first=i,home=residents[i].Home,happy=0;
                do{
                    happy+=SocialBonus(i,MoodJob.Bonus(links[start+i],graph));
                    i++;
                }while(i<count&&residents[i].Home==home);
                var t=Tiles[home];t.mood=happy/(i-first);
                Tiles[home]=t;map[home]=t;
                sum+=happy;
            }
            return sum/count;
        }
        internal int SocialBonus(int i,byte bonus){
            var c=residents[i];c.SocialMood=bonus;c.Happiness=c.MoodScore;residents[i]=c;
            return c.Happiness;
        }
    }
}
