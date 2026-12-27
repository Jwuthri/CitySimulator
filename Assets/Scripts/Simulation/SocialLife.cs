using System;
using Unity.Burst;
using Unity.Collections;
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
        public bool Partner,Spoken;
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
        public bool Partner;
        public MeetingPlace Place;
        public string Label=>Other==0?"Not met":Partner?"Partner":Score>=60?"Close friend":Score>=30?"Friend":"Acquaintance";
        public string Where=>Place==MeetingPlace.Work?"At work":Place==MeetingPlace.School?"At school":
            Place==MeetingPlace.Home?"At home":Place==MeetingPlace.Shopping?"Shopping":
            Place==MeetingPlace.Leisure?"Leisure":"In person";
        internal SocialTie(SocialBond b,int id){
            Other=b.Other(id);Score=b.Score;Days=b.Days;Partner=b.Partner;Place=b.Place;LastDay=b.LastDay;
        }
    }

    public sealed partial class CitySim
    {
        NativeHashMap<int,int> socialIndex;
        NativeList<SocialBond> bonds;
        NativeArray<int4> contacts;
        NativeArray<int3> venues;

        JobHandle MatchNeighbors(int day,bool advance,int population,JobHandle dependency)
        {
            if(!bonds.IsCreated){
                bonds=new NativeList<SocialBond>(math.max(128,population),Allocator.Persistent);
                if(State.Bonds!=null){
                    for(int i=0;i<math.min(State.Bonds.Length,2*population);i++)bonds.Add(State.Bonds[i]);
                    State.Bonds=null;
                }
                venues=new NativeArray<int3>(map.Length,Allocator.Persistent);
            }
            if(!contacts.IsCreated||contacts.Length<population){
                if(contacts.IsCreated){contacts.Dispose();socialIndex.Dispose();}
                int room=math.ceilpow2(math.max(256,population));
                contacts=new NativeArray<int4>(room,Allocator.Persistent);
                socialIndex=new NativeHashMap<int,int>(room,Allocator.Persistent);
            }
            var job=SocialGraph();
            job.Day=day;
            job.Count=population;
            job.Advance=advance;
            job.Seed=!State.SocialStarted;
            State.SocialStarted=true;
            return job.Schedule(dependency);
        }

        SocialJob SocialGraph()=>new SocialJob{People=residents,Index=socialIndex,Bonds=bonds,Contacts=contacts,
            Venues=venues,Count=living,Day=State.Day};

        void DisposeSocial(){
            if(contacts.IsCreated)contacts.Dispose();
            if(bonds.IsCreated)bonds.Dispose();
            if(venues.IsCreated)venues.Dispose();
            if(socialIndex.IsCreated)socialIndex.Dispose();
        }

        void CaptureSocial(CityState snapshot){
            snapshot.Bonds=bonds.AsArray().ToArray();
        }

        public int Relations(int id,SocialTie[] buffer){
            if(buffer==null||buffer.Length==0||!socialIndex.TryGetValue(id,out int slot))return 0;
            int count=0;
            int4 table=contacts[slot];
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
            if(a==b||!socialIndex.TryGetValue(a,out int i))return default;
            int edge=SocialGraph().Find(i,a,b);
            return edge<0?default:new SocialTie(bonds[edge],a);
        }

        // A live chat adds a single bonus beyond the ordinary scheduled
        // encounter. The guard is on the saved edge, not on the camera.
        public bool Conversation(int a,int b){
            if(a==b||!socialIndex.TryGetValue(a,out int i)||!socialIndex.TryGetValue(b,out int j))return false;
            var job=SocialGraph();
            if(!job.Meet(i,j,MeetingPlace.Conversation))return false;
            job.Mood(i);job.Mood(j);
            return true;
        }
    }

    [BurstCompile]
    internal struct SocialJob : IJob
    {
        public NativeArray<Citizen> People;
        public NativeHashMap<int,int> Index;
        public NativeList<SocialBond> Bonds;
        // 1-based references leave zero as an unused slot.
        public NativeArray<int4> Contacts;
        public NativeArray<int3> Venues;
        public int Day,Count;
        public bool Advance,Seed;

        public void Execute(){
            Index.Clear();
            for(int i=0;i<Count;i++){
                Index.TryAdd(People[i].Id,i);
                Contacts[i]=default;
            }
            int kept=0;
            for(int e=0;e<Bonds.Length;e++){
                var b=Bonds[e];
                if(b.A==b.B||b.A<=0||b.B<=0||b.Score==0||b.LastDay>Day||
                    !Index.TryGetValue(b.A,out int i)||!Index.TryGetValue(b.B,out int j))continue;
                if(Advance){
                    b.Spoken=false;
                    // A week of missed meetings is harmless. Long separations
                    // erode trust and can end a partnership or friendship.
                    if(Day-b.LastDay>7){
                        b.Score--;
                        if(b.Score==0)continue;
                    }
                }
                if(!Link(i,j,kept,b.A,b.B,4))continue;
                if(b.Partner && (b.Score<40||!Eligible(i,j)||Taken(i,kept)||Taken(j,kept)))b.Partner=false;
                Bonds[kept++]=b;
            }
            Bonds.ResizeUninitialized(kept);
            if(Seed||Advance)CrossPaths();
            for(int i=0;i<Count;i++)Mood(i);
        }

        public int Find(int i,int id,int other){
            int4 links=Contacts[i];
            for(int k=0;k<4&&links[k]>0;k++){
                int e=links[k]-1;
                if(Bonds[e].Other(id)==other)return e;
            }
            return -1;
        }

        bool Link(int i,int j,int e,int a,int b,int limit){
            var x=Contacts[i];var y=Contacts[j];
            if(x[limit-1]!=0||y[limit-1]!=0||Find(i,a,b)>=0)return false;
            int u=0,v=0;
            while(x[u]!=0)u++;
            while(y[v]!=0)v++;
            x[u]=e+1;y[v]=e+1;
            Contacts[i]=x;Contacts[j]=y;
            return true;
        }

        bool Taken(int i,int except){
            int4 links=Contacts[i];
            for(int k=0;k<4&&links[k]!=0;k++)
                if(links[k]-1!=except&&Bonds[links[k]-1].Partner)return true;
            return false;
        }

        bool Eligible(int i,int j){
            var a=People[i];var b=People[j];
            return a.Age>=18&&b.Age>=18&&a.Home!=b.Home&&math.abs(a.Age-b.Age)<=15
                &&Day-math.max(a.BirthDay,b.BirthDay)>=18*360+8;
        }

        public bool Meet(int i,int j,MeetingPlace place){
            int a=People[i].Id,b=People[j].Id;
            bool personal=place==MeetingPlace.Conversation;
            int e=Find(i,a,b);
            if(e<0){
                // Leave room for a spontaneous conversation even when
                // ordinary work, school and leisure contacts are stable.
                if(!Link(i,j,Bonds.Length,a,b,personal?4:3))return false;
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
                !Taken(i,e)&&!Taken(j,e))bond.Partner=true;
            Bonds[e]=bond;
            return true;
        }

        void CrossPaths(){
            // One waiting visitor per venue and activity. Overlapping slots
            // give O(population) matches without enumerating crowded offices.
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Age<6||c.ClinicAddress!=0||c.RecoveryDay)continue;
                int lot=c.Daytime;
                if(lot>=0){
                    var spot=Venues[lot];
                    int j=spot.x-1;
                    bool met=false;
                    if(j>=0){
                        var p=People[j];
                        if((c.Age<18)==(p.Age<18)&&Overlap(c.StartMinute,c.EndMinute,p.StartMinute,p.EndMinute))
                            met=Meet(i,j,c.Work>=0?MeetingPlace.Work:c.School>=0?MeetingPlace.School:MeetingPlace.Leisure);
                    }
                    spot.x=met?0:i+1;
                    Venues[lot]=spot;
                }
                if(c.Shopping.Valid)Visit(i,c.Shopping,true);
                if(c.LeisureTrip.Valid)Visit(i,c.LeisureTrip,false);
                if(i>0){
                    var p=People[i-1];
                    if(p.Home==c.Home&&p.Age>=6&&p.ClinicAddress==0&&!p.RecoveryDay&&
                        (p.Age<18)==(c.Age<18)&&p.StartMinute>=360&&c.StartMinute>=360)
                        Meet(i,i-1,MeetingPlace.Home);
                }
            }
            // Clear only visited venues, even on a 512 x 512 map.
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Daytime>=0)Venues[c.Daytime]=default;
                if(c.Shopping.Valid)Venues[c.Shopping.Lot]=default;
                if(c.LeisureTrip.Valid)Venues[c.LeisureTrip.Lot]=default;
            }
        }

        static bool Overlap(int a,int b,int c,int d)=>math.min(b,d)-math.max(a,c)>=10;

        void Visit(int i,Outing visit,bool shop){
            int lot=visit.Lot;
            var spot=Venues[lot];
            int j=(shop?spot.y:spot.z)-1;
            bool met=false;
            if(j>=0){
                var p=People[j];
                var prior=shop?p.Shopping:p.LeisureTrip;
                if(Overlap(visit.Start,visit.End,prior.Start,prior.End)&&(p.Age<18)==(People[i].Age<18))
                    met=Meet(i,j,shop?MeetingPlace.Shopping:MeetingPlace.Leisure);
            }
            int next=met?0:i+1;
            if(shop)spot.y=next;else spot.z=next;
            Venues[lot]=spot;
        }

        public void Mood(int i){
            var c=People[i];
            var links=Contacts[i];
            int extra=0;
            for(int k=0;k<4&&links[k]>0;k++){
                var b=Bonds[links[k]-1];
                extra+=b.Partner?4:b.Score>=60?3:b.Score>=30?2:0;
            }
            c.SocialMood=(byte)math.min(8,extra);
            c.Happiness=c.MoodScore;
            People[i]=c;
        }
    }
}
