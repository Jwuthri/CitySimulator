using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public partial struct Citizen
    {
        public byte SocialMood;
    }

    public enum MeetingPlace : byte { Conversation, Home, School, Work, Shopping, Leisure }

    // Save exactly one record per undirected pair. Neither population slots
    // nor the adjacency lists survive a move, reload or change of occupancy.
    [Serializable]
    public struct SocialBond
    {
        public int A,B,LastDay;
        public ushort Days;
        public byte Score;
        public bool Partner,Spoken,Married;
        public MeetingPlace Place;
        internal int Other(int id)=>id==A?B:A;
    }

    public sealed partial class CityState
    {
        public SocialBond[] Bonds;
        public bool SocialStarted;
    }

    public struct SocialTie
    {
        public int Other,Score,Days,LastDay;
        public bool Partner,Married;
        public MeetingPlace Place;
        public string Label=>Other==0?"Not met":Married?"Spouse":Partner?"Partner":Score>=60?"Close friend":Score>=30?"Friend":"Acquaintance";
        public string Where=>Place==MeetingPlace.Work?"At work":Place==MeetingPlace.School?"At school":
            Place==MeetingPlace.Home?"At home":Place==MeetingPlace.Shopping?"Shopping":
            Place==MeetingPlace.Leisure?"Leisure":"In person";
        internal SocialTie(SocialBond b,int id){
            Other=b.Other(id);Score=b.Score;Days=b.Days;Partner=b.Partner;Married=b.Married;Place=b.Place;LastDay=b.LastDay;
        }
    }

    // Most citizen IDs are compact counters. Keep a bounded table for the
    // common case, with a sparse tail for long-running cities and old saves.
    internal struct SocialIndex : IDisposable
    {
        NativeArray<int> slots;
        NativeHashMap<int,int> overflow;

        readonly bool shared;
        // Central IDs occupy even slots, suburban IDs odd slots. Neither
        // the address nor a commuter's current booking is a social key.
        int Key(int id)=>!shared?id:id>=ParisRegion.SuburbId?(id-ParisRegion.SuburbId)*2+1:id*2;
        public SocialIndex(int capacity,bool shared=false){
            this.shared=shared;
            slots=new NativeArray<int>(capacity*2,Allocator.Persistent);
            overflow=new NativeHashMap<int,int>(128,Allocator.Persistent);
        }
        public bool IsCreated=>slots.IsCreated;
        public void Dispose(){slots.Dispose();overflow.Dispose();}
        public void Clear(){
            for(int i=0;i<slots.Length;i++)slots[i]=0;
            overflow.Clear();
        }
        public void Add(int id,int i){
            id=Key(id);
            if((uint)id>=(uint)slots.Length)overflow.TryAdd(id,i);
            else if(slots[id]==0)slots[id]=i+1;
        }
        public bool TryGetValue(int id,out int i){
            id=Key(id);
            if((uint)id>=(uint)slots.Length)return overflow.TryGetValue(id,out i);
            i=slots[id]-1;
            return i>=0;
        }
    }

    // Built alongside outings in parallel. The serial matching pass reads
    // just these fields instead of fetching whole city and transit records.
    internal struct SocialSchedule
    {
        public int Id,Home,Age,BirthDay,Daytime,Start,End;
        public Outing Shopping,Leisure;
        public MeetingPlace Place;
        public bool Available;

        public SocialSchedule(Citizen c){
            Id=c.Id;Home=c.Home;Age=c.Age;BirthDay=c.BirthDay;
            Daytime=c.Daytime;Start=c.StartMinute;End=c.EndMinute;
            Shopping=c.Shopping;Leisure=c.LeisureTrip;
            Place=c.Work>=0?MeetingPlace.Work:c.School>=0?MeetingPlace.School:MeetingPlace.Leisure;
            Available=c.Age>=6&&c.ClinicAddress==0&&!c.RecoveryDay;
        }
    }

    public sealed partial class CitySim
    {
        SocialIndex socialIndex;
        NativeArray<SocialSchedule> socialSchedules;
        NativeList<SocialBond> bonds;
        NativeArray<int4> contacts;
        NativeArray<int4> venues;

        JobHandle MatchNeighbors(int day,bool advance,int population,JobHandle employment,JobHandle outings,out JobHandle estates)
        {
            if(!bonds.IsCreated){
                bonds=new NativeList<SocialBond>(math.max(128,population),Allocator.Persistent);
                if(State.Bonds!=null){
                    for(int i=0;i<math.min(State.Bonds.Length,2*population);i++)bonds.Add(State.Bonds[i]);
                    State.Bonds=null;
                }
                venues=new NativeArray<int4>(map.Length,Allocator.Persistent);
            }
            if(!contacts.IsCreated||contacts.Length<population){
                if(contacts.IsCreated){contacts.Dispose();socialIndex.Dispose();}
                int room=math.ceilpow2(math.max(256,population));
                contacts=new NativeArray<int4>(room,Allocator.Persistent);
                socialIndex=new SocialIndex(room);
            }
            // Employment has resolved moves, birthdays and deaths. Build the
            // contact lists from that immutable snapshot while other workers
            // plan commutes, clinic visits and outings for the same residents.
            var restored=new RestoreBondsJob {
                Plans=plans,Index=socialIndex,Bonds=bonds,Contacts=contacts,Families=families,
                Day=day,Count=population,Advance=advance
            }.Plan(employment);
            if(Region!=null){
                // Settle both sides of an estate against the prior ledgers,
                // before either housing pass can bill the next month.
                restored.Complete();
                bool held=bonds.Length>0;
                Region.PrepareHouseholds(day,advance,population,families,bonds);
                // Paris takes over every friendship when it opens.
                if(held&&bonds.Length==0)contacts.AsSpan().Clear();
                estates=restored;
                State.SocialStarted=true;
                return outings;
            }
            estates=new EstateJob{
                Book=families,Index=socialIndex,Plans=plans,Sites=sites,Quotes=propertyQuotes,
                Accounts=priorHouseholds,Prune=string.IsNullOrEmpty(State.ParisLedger)&&(!advance&&!opening||day%90==0)
            }.Schedule(restored);
            var ready=JobHandle.CombineDependencies(estates,outings);
            if(State.SocialStarted&&!advance)return ready;
            State.SocialStarted=true;
            var job=SocialGraph();
            job.Day=day;
            job.Count=population;
            return job.Schedule(ready);
        }

        JobHandle ScheduleMood(int buildingCount, JobHandle readers,bool poll)
        {
            if(buildingCount==0)return readers;
            // Reduce residents while their records are already in cache.
            return new MoodJob {
                People=residents, Contacts=contacts, Bonds=bonds, Buildings=buildings,
                Map=map, Sites=sites, Properties=propertyQuotes, Stress=stress, Rolls=homeRoll, Poll=poll
            }.Schedule(buildingCount,8,readers);
        }

        SocialJob SocialGraph()=>new SocialJob{Families=families,People=socialSchedules,Bonds=bonds,Contacts=contacts,
            Venues=venues,Count=living,Day=State.Day};

        void DisposeSocial(){
            if(socialSchedules.IsCreated)socialSchedules.Dispose();
            if(contacts.IsCreated)contacts.Dispose();
            if(bonds.IsCreated)bonds.Dispose();
            if(venues.IsCreated)venues.Dispose();
            if(socialIndex.IsCreated)socialIndex.Dispose();
        }

        void CaptureSocial(CityState snapshot){
            snapshot.Bonds=bonds.AsArray().ToArray();
        }

        public int Relations(int id,SocialTie[] buffer){
            if(Region!=null)return Region.ContactsOf(id,buffer);
            if(buffer==null||buffer.Length==0||!socialIndex.TryGetValue(id,out int slot))return 0;
            return ListTies(id,contacts[slot],bonds,buffer);
        }
        internal static int ListTies(int id,int4 table,NativeList<SocialBond> bonds,SocialTie[] buffer){
            int count=0;
            for(int i=0;i<4&&table[i]!=0;i++){
                var tie=new SocialTie(bonds[table[i]-1],id);
                int pos=count;
                while(pos>0 && (buffer[pos-1].Partner==tie.Partner ? buffer[pos-1].Score<tie.Score : tie.Partner)){
                    if(pos<buffer.Length)buffer[pos]=buffer[pos-1];
                    pos--;
                }
                if(pos<buffer.Length)buffer[pos]=tie;
                count=math.min(buffer.Length,count+1);
            }
            return count;
        }

        public SocialTie Relation(int a,int b){
            if(Region!=null)return Region.Pair(a,b);
            if(a==b||!socialIndex.TryGetValue(a,out int i))return default;
            int edge=SocialGraph().Find(i,a,b);
            return edge<0?default:new SocialTie(bonds[edge],a);
        }

        // A live chat adds a single bonus beyond the ordinary scheduled
        // encounter. The guard is on the saved edge, not on the camera.
        public bool Conversation(int a,int b){
            if(Region!=null)return Region.Chat(a,b);
            if(a==b||!socialIndex.TryGetValue(a,out int i)||!socialIndex.TryGetValue(b,out int j))return false;
            var job=SocialGraph();
            if(!job.Meet(i,j,MeetingPlace.Conversation))return false;
            var mood=new MoodJob{People=residents,Contacts=contacts,Bonds=bonds};
            mood.UpdateResident(i);mood.UpdateResident(j);
            return true;
        }
    }

    internal struct RestoreBondsJob
    {
        [ReadOnly] public NativeArray<Citizen> Plans;
        public SocialIndex Index;
        public FamilyBook Families;
        public NativeList<SocialBond> Bonds;
        public NativeArray<int4> Contacts;
        public int Day,Count;
        public bool Advance;

        static bool Eligible(int day,int i,int j,NativeArray<Citizen> plans,NativeArray<SocialSchedule> regional){
            if(regional.IsCreated){
                var x=regional[i];var y=regional[j];
                // Partners may have moved in since their first meeting.
                return SocialJob.Eligible(day,x.Age,y.Age,0,1,x.BirthDay,y.BirthDay);
            }
            var a=plans[i];var b=plans[j];
            return SocialJob.Eligible(day,a.Age,b.Age,a.Home,b.Home,a.BirthDay,b.BirthDay);
        }

        // Looking up a pair needs nothing from the other pairs, so the pairs
        // are read side by side. Only handing out the four places that each
        // resident has for friends follows the saved order.
        internal JobHandle Plan(JobHandle after){
            var ids=new NativeArray<int>(Count,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            var ends=new NativeArray<int3>(Bonds.Length,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            after=new ReadIds{Plans=Plans,Ids=ids}.Schedule(Count,1024,after);
            after=new IndexIds{Ids=ids,Index=Index}.Schedule(after);
            after=new ReadBonds{Plans=Plans,Index=Index,Families=Families,Bonds=Bonds.AsArray(),Ends=ends,
                Day=Day,Advance=Advance}.Schedule(ends.Length,1024,after);
            after=new LinkBonds{Bonds=Bonds,Contacts=Contacts,Ends=ends,Count=Count}.Schedule(after);
            return JobHandle.CombineDependencies(ids.Dispose(after),ends.Dispose(after));
        }

        [BurstCompile]
        struct ReadIds : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Citizen> Plans;
            [WriteOnly] public NativeArray<int> Ids;
            public void Execute(int i)=>Ids[i]=Plans[i].Id;
        }

        [BurstCompile]
        struct IndexIds : IJob
        {
            [ReadOnly] public NativeArray<int> Ids;
            public SocialIndex Index;
            public void Execute(){
                Index.Clear();
                for(int i=0;i<Ids.Length;i++)Index.Add(Ids[i],i);
            }
        }

        [BurstCompile]
        struct ReadBonds : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Citizen> Plans;
            [ReadOnly] public SocialIndex Index;
            [ReadOnly] public FamilyBook Families;
            public NativeArray<SocialBond> Bonds;
            [WriteOnly] public NativeArray<int3> Ends;
            public int Day;
            public bool Advance;
            public void Execute(int e){
                var b=Bonds[e];
                Ends[e]=Read(ref b,Index,Families,Plans,default,Day,Advance);
                Bonds[e]=b;
            }
        }

        [BurstCompile]
        struct LinkBonds : IJob
        {
            public NativeList<SocialBond> Bonds;
            public NativeArray<int4> Contacts;
            [ReadOnly] public NativeArray<int3> Ends;
            public int Count;
            public void Execute()=>Link(Bonds,Contacts,Ends,Count);
        }

        // The slots of both people plus one, or zero when the pair is over.
        // The last value tells whether a couple may stay together.
        static int3 Read(ref SocialBond b,in SocialIndex index,in FamilyBook families,NativeArray<Citizen> plans,
            NativeArray<SocialSchedule> regional,int day,bool advance){
            if(b.A==b.B||b.A<=0||b.B<=0||b.Score==0||b.LastDay>day||
                !index.TryGetValue(b.A,out int i)||!index.TryGetValue(b.B,out int j))return default;
            if(advance){
                b.Spoken=false;
                // A week of missed meetings is harmless. Long separations
                // erode trust and can end a partnership or friendship.
                if(!b.Married&&day-b.LastDay>7){
                    b.Score--;
                    if(b.Score==0)return default;
                }
            }
            bool fits=!b.Partner||(b.Married ? families.Member(b.A).Spouse==b.B&&families.Member(b.B).Spouse==b.A :
                b.Score>=40&&Eligible(day,i,j,plans,regional));
            return new int3(i+1,j+1,fits?1:0);
        }

        static void Link(NativeList<SocialBond> bonds,NativeArray<int4> contacts,NativeArray<int3> ends,int count){
            // The first column has friends by slot, to find a repeated pair
            // without its record. The second has the pair, as in contacts.
            var places=new NativeArray<int4x2>(count,Allocator.Temp);
            bool Taken(int4 links){
                for(int k=0;k<4&&links[k]!=0;k++)if(bonds[links[k]-1].Partner)return true;
                return false;
            }
            int kept=0;
            for(int e=0;e<ends.Length;e++){
                var end=ends[e];
                if(end.x==0)continue;
                int i=end.x-1,j=end.y-1;
                var x=places[i];
                if(x.c0.w!=0||math.any(x.c0==end.y))continue;
                var y=places[j];
                if(y.c0.w!=0)continue;
                var b=bonds[e];
                if(b.Partner&&(end.z==0||Taken(x.c1)||Taken(y.c1)))b.Partner=b.Married=false;
                bonds[kept++]=b;
                int u=math.csum((int4)(x.c0!=0)),v=math.csum((int4)(y.c0!=0));
                x.c0[u]=end.y;x.c1[u]=kept;
                y.c0[v]=end.x;y.c1[v]=kept;
                places[i]=x;places[j]=y;
            }
            for(int i=0;i<count;i++)contacts[i]=places[i].c1;
            bonds.ResizeUninitialized(kept);
            places.Dispose();
        }

        internal void Rebuild(NativeArray<SocialSchedule> regional){
            Index.Clear();
            for(int i=0;i<Count;i++)Index.Add(regional[i].Id,i);
            var ends=new NativeArray<int3>(Bonds.Length,Allocator.Temp,NativeArrayOptions.UninitializedMemory);
            for(int e=0;e<ends.Length;e++){
                var b=Bonds[e];
                ends[e]=Read(ref b,Index,Families,Plans,regional,Day,Advance);
                Bonds[e]=b;
            }
            Link(Bonds,Contacts,ends,Count);
            ends.Dispose();
        }
    }

    [BurstCompile]
    internal struct SocialJob : IJob
    {
        [ReadOnly] public NativeArray<SocialSchedule> People;
        public FamilyBook Families;
        public NativeList<SocialBond> Bonds;
        // 1-based references leave zero as an unused slot.
        public NativeArray<int4> Contacts;
        public NativeArray<int4> Venues;
        int lastVenue;
        public int Day,Count;

        public int Find(int i,int id,int other){
            int4 links=Contacts[i];
            for(int k=0;k<4&&links[k]>0;k++){
                int e=links[k]-1;
                if(Bonds[e].Other(id)==other)return e;
            }
            return -1;
        }

        internal bool Link(int i,int j,int e,int limit){
            var x=Contacts[i];var y=Contacts[j];
            if(x[limit-1]!=0||y[limit-1]!=0)return false;
            int u=0,v=0;
            while(x[u]!=0)u++;
            while(y[v]!=0)v++;
            x[u]=e+1;y[v]=e+1;
            Contacts[i]=x;Contacts[j]=y;
            return true;
        }

        internal bool Taken(int i,int except){
            int4 links=Contacts[i];
            for(int k=0;k<4&&links[k]!=0;k++)
                if(links[k]-1!=except&&Bonds[links[k]-1].Partner)return true;
            return false;
        }

        bool Eligible(int i,int j){
            var a=People[i];var b=People[j];
            return Eligible(Day,a.Age,b.Age,a.Home,b.Home,a.BirthDay,b.BirthDay);
        }

        internal static bool Eligible(int day,int ageA,int ageB,int homeA,int homeB,int birthA,int birthB){
            return ageA>=18&&ageB>=18&&homeA!=homeB&&math.abs(ageA-ageB)<=15
                &&day-math.max(birthA,birthB)>=18*360+8;
        }

        public bool Meet(int i,int j,MeetingPlace place){
            int a=People[i].Id,b=People[j].Id;
            bool personal=place==MeetingPlace.Conversation;
            int e=Find(i,a,b);
            if(e<0){
                // Leave room for a spontaneous conversation even when
                // ordinary work, school and leisure contacts are stable.
                if(!Link(i,j,Bonds.Length,personal?4:3))return false;
                Bonds.Add(new SocialBond{A=a,B=b,Score=(byte)(personal?18:14),Days=1,LastDay=Day,
                    Spoken=personal,Place=place});
                return true;
            }
            var bond=Bonds[e];
            bool repeated=bond.LastDay==Day;
            if(repeated&&(!personal||bond.Spoken))return false;
            if(!repeated&&bond.Days<ushort.MaxValue)bond.Days++;
            bond.LastDay=Day;
            bond.Place=place;
            bond.Spoken=personal;
            bond.Score=(byte)math.min(100,bond.Score+(personal?12:place==MeetingPlace.Leisure?11:8));
            // Compatibility is a persistent property of a pair. Both people
            // must have met repeatedly as adults in different households.
            if(!bond.Partner && bond.Score>=78 && bond.Days>=9 && Eligible(i,j) &&
                math.hash(new uint2((uint)math.min(a,b),(uint)math.max(a,b)))%101<27 &&
                !Taken(i,e)&&!Taken(j,e)&&!Families.Related(a,b))bond.Partner=true;
            if(bond.Partner&&!bond.Married&&bond.Days>=18&&bond.Score>=95&&!Families.Related(a,b)){
                Families.Marry(a,b,Day);
                bond.Married=true;
            }
            Bonds[e]=bond;
            return true;
        }

        // W links only the venues touched in this pass. Entries are one
        // based, -1 terminates the chain and zero means untouched.
        int4 Venue(int lot){
            var entry=Venues[lot];
            if(entry.w==0){
                entry.w=lastVenue;
                lastVenue=lot+1;
            }
            return entry;
        }

        public void Execute(){
            lastVenue=-1;
            // One waiting visitor per venue and activity. Overlapping slots
            // give O(population) matches without enumerating crowded offices.
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(!c.Available)continue;
                int lot=c.Daytime;
                if(lot>=0){
                    var spot=Venue(lot);
                    int j=spot.x-1;
                    bool met=false;
                    if(j>=0){
                        var p=People[j];
                        if((c.Age<18)==(p.Age<18)&&Overlap(c.Start,c.End,p.Start,p.End))
                            met=Meet(i,j,c.Place);
                    }
                    spot.x=met?0:i+1;
                    Venues[lot]=spot;
                }
                if(c.Shopping.Valid)Visit(i,c.Shopping,true);
                if(c.Leisure.Valid)Visit(i,c.Leisure,false);
                if(i>0){
                    var p=People[i-1];
                    if(p.Home==c.Home&&p.Available&&
                        (p.Age<18)==(c.Age<18)&&p.Start>=360&&c.Start>=360)
                        Meet(i,i-1,MeetingPlace.Home);
                }
            }
            while(lastVenue>0){
                int lot=lastVenue-1;
                lastVenue=Venues[lot].w;
                Venues[lot]=default;
            }
        }

        static bool Overlap(int a,int b,int c,int d)=>math.min(b,d)-math.max(a,c)>=10;

        void Visit(int i,Outing visit,bool shop){
            int lot=visit.Lot;
            var spot=Venue(lot);
            int j=(shop?spot.y:spot.z)-1;
            bool met=false;
            if(j>=0){
                var p=People[j];
                var prior=shop?p.Shopping:p.Leisure;
                if(Overlap(visit.Start,visit.End,prior.Start,prior.End)&&(p.Age<18)==(People[i].Age<18))
                    met=Meet(i,j,shop?MeetingPlace.Shopping:MeetingPlace.Leisure);
            }
            int next=met?0:i+1;
            if(shop)spot.y=next;else spot.z=next;
            Venues[lot]=spot;
        }

    }

    [BurstCompile]
    internal struct MoodJob : IJobParallelFor
    {
        // Each home has one unique address and a disjoint range of slots
        // assigned by the census. Fold stress and happiness into that pass.
        [NativeDisableParallelForRestriction] public NativeArray<Citizen> People;
        [NativeDisableParallelForRestriction,WriteOnly] public NativeArray<int> Stress;
        [WriteOnly] public NativeArray<HomeRoll> Rolls;
        public bool Poll;
        [ReadOnly] public NativeArray<int> Buildings;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<PropertyQuote> Properties;
        [ReadOnly] public NativeArray<int4> Contacts;
        [ReadOnly] public NativeList<SocialBond> Bonds;

        public void Execute(int j){
            int home=Buildings[j];
            var t=Map[home];
            if(t.kind!=Kind.Homes){Rolls[j]=default;return;}
            HomeRoll roll=default;
            // Unfinished or empty zones have no census range.
            int count=t.build>0||t.level==0?0:t.people;
            int start=Sites[home].Start, happiness=0, stress=0;
            for(int slot=0;slot<count;slot++){
                var c=UpdateResident(start+slot);
                happiness+=c.Happiness;
                if(c.ShowBonus>0)roll.listeners++;
                if(c.IncomeTier==1)roll.low++;
                else if(c.IncomeTier==2)roll.middle++;
                else roll.high++;
                if(Poll){
                    if(c.HasJob)roll.employed++;
                    if(c.SeekingWork){
                        if(c.Commute>45)roll.both++;
                        else roll.seeking++;
                    }else if(c.Commute>45)roll.longTrip++;
                }
                stress+=math.max(0,60-c.Health)/2+math.max(0,55-c.Leisure)/3;
                if(c.SeekingWork)stress+=14;
            }
            roll.happiness=happiness;
            Rolls[j]=roll;
            Stress[home]=stress/math.max(1,count)+Properties[home].Stress/8;
        }

        public Citizen UpdateResident(int i){
            var c=People[i];
            if(Map.IsCreated){
                int lot=c.ShowLot;
                c.ShowBonus=(uint)lot<Map.Length&&Citizen.HasPerformer(Map[lot])?c.Interest():(byte)0;
            }
            c.SocialMood=Bonus(Contacts[i],Bonds);
            c.Happiness=c.MoodScore;
            People[i]=c;
            return c;
        }

        internal static byte Bonus(int4 links,NativeList<SocialBond> bonds){
            int extra=0;
            for(int k=0;k<4&&links[k]>0;k++){
                var b=bonds[links[k]-1];
                extra+=b.Partner?4:b.Score>=60?3:b.Score>=30?2:0;
            }
            return (byte)math.min(8,extra);
        }
    }
}
