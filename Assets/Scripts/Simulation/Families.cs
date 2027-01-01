using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // Only residents with a recorded family event need a family record.
    // Relationship keys are permanent resident IDs, never building slots.
    [Serializable]
    public struct FamilyMember
    {
        public int Id, Parent, OtherParent, Spouse, WeddingDay;
        public int FirstChild, SecondChild, LastBirth;
        public int Benefactor, Inherited;
        internal bool CanRaise(int day)=>SecondChild==0 && (FirstChild==0||day-LastBirth>=360);
        internal void Raise(int id,int day){
            if(FirstChild==0)FirstChild=id;else SecondChild=id;
            LastBirth=day;
        }
        internal bool ParentIs(int id)=>id>0&&(Parent==id||OtherParent==id);
    }

    [Serializable]
    public struct FamilyTotals
    {
        public int Births, Weddings, Deaths, Retirements, Estates;
        public int LatestBirth, LatestWedding;
        public long Inherited;
    }

    public sealed partial class CityState
    {
        public FamilyMember[] Families;
        public FamilyTotals Milestones;
    }

    public sealed partial class CitySim
    {
        FamilyBook families;
        public FamilyMember Family(int id)=>families.Member(id);
        void InitFamilies(){
            families=new FamilyBook{
                Relatives=new NativeHashMap<int,FamilyMember>(math.max(128,State.Families?.Length??0),Allocator.Persistent),
                Deaths=new NativeList<int3>(16,Allocator.Persistent),
                Heirs=new NativeList<int3>(16,Allocator.Persistent),
                Totals=new NativeArray<FamilyTotals>(1,Allocator.Persistent)
            };
            families.Totals[0]=State.Milestones;
            if(State.Families!=null){
                foreach(var f in State.Families)if(f.Id>0)families.Relatives[f.Id]=f;
                State.Families=null;
            }
        }

        // Everyone who died today, with up to two surviving heirs.
        internal int3[] TakeHeirs(){
            var list=families.Heirs.AsArray().ToArray();families.Heirs.Clear();return list;
        }
        void CaptureFamilies(CityState state){
            var result=new System.Collections.Generic.List<FamilyMember>(families.Relatives.Count);
            // Departed relatives still decide who can marry or have a child,
            // until the quarterly review removes them.
            foreach(var entry in families.Relatives)result.Add(entry.Value);
            result.Sort((a,b)=>a.Id.CompareTo(b.Id));
            state.Families=result.ToArray();
        }
    }

    internal struct FamilyBook
    {
        public NativeHashMap<int,FamilyMember> Relatives;
        public NativeList<int3> Deaths,Heirs;
        public NativeArray<FamilyTotals> Totals;

        public void Dispose(){
            if(Relatives.IsCreated)Relatives.Dispose();
            if(Deaths.IsCreated)Deaths.Dispose();
            if(Heirs.IsCreated)Heirs.Dispose();
            if(Totals.IsCreated)Totals.Dispose();
        }

        public FamilyMember Member(int id)=>Relatives.TryGetValue(id,out var member)?member:new FamilyMember{Id=id};

        public bool Related(int a,int b){
            var x=Member(a);var y=Member(b);
            if(x.ParentIs(b)||y.ParentIs(a)||y.ParentIs(x.Parent)||y.ParentIs(x.OtherParent))return true;
            return x.Parent>0 && Member(x.Parent).ParentIs(b) || x.OtherParent>0 && Member(x.OtherParent).ParentIs(b)
                || y.Parent>0 && Member(y.Parent).ParentIs(a) || y.OtherParent>0 && Member(y.OtherParent).ParentIs(a);
        }

        public void Marry(int a,int b,int day){
            var x=Member(a);var y=Member(b);
            x.Spouse=b;y.Spouse=a;
            x.WeddingDay=y.WeddingDay=day;
            Relatives[a]=x;Relatives[b]=y;
            var t=Totals[0];t.Weddings++;t.LatestWedding=a;Totals[0]=t;
        }

        // A new bed from housing growth or natural turnover can support
        // a birth in an existing household. Other openings take migrants.
        public bool Birth(int id,int home,int slot,int day,int start,int previousCount,
            NativeArray<Citizen> previous,Tile tile)
        {
            int beds=tile.design==1?math.max(4,3+tile.level):2+(home%5<3?1:0);
            int first=slot/beds*beds;
            for(int j=first;j<math.min(first+beds,tile.people);j++){
                if(start+j>=previousCount||previous[start+j].Home!=home)break;
                if(j==slot)continue;
                var adult=previous[start+j];
                if(TryBirth(id,adult.Id,adult.Age,adult.Health,day))return true;
            }
            return false;
        }
        public bool TryBirth(int id,int parent,int age,int health,int day){
            if(age<21||age>44||health<45)return false;
            var a=Member(parent);
            if(!a.CanRaise(day))return false;
            if(a.Spouse==0){
                // A subset of single adults plan to raise a child alone.
                if(math.hash(new uint2((uint)a.Id,7364u))%7!=0)return false;
            }else{
                var b=Member(a.Spouse);
                if(b.Spouse!=a.Id||!b.CanRaise(day))return false;
                b.Raise(id,day);Relatives[b.Id]=b;
            }
            a.Raise(id,day);Relatives[a.Id]=a;
            Relatives[id]=new FamilyMember{Id=id,Parent=a.Id,OtherParent=a.Spouse};
            var t=Totals[0];t.Births++;t.LatestBirth=id;Totals[0]=t;
            return true;
        }
        // A surviving partner inherits the homes, then the children in equal parts.
        public void Leave(FamilyMember f,bool spouse,bool first,bool second)=>Heirs.Add(spouse?new int3(f.Id,f.Spouse,0):
            new int3(f.Id,first?f.FirstChild:second?f.SecondChild:0,first&&second?f.SecondChild:0));
        public void RecordTransfer(int id,int source,int share){
            var recipient=Member(id);
            recipient.Benefactor=source;
            recipient.Inherited=(int)math.min((long)int.MaxValue,(long)recipient.Inherited+share);
            Relatives[id]=recipient;
            var t=Totals[0];t.Estates++;t.Inherited+=share;Totals[0]=t;
        }
        public static int Share(Household from,Household dest){
            int share=math.max(0,from.Savings)/math.max(1,from.Members);
            return math.min(share,math.max(0,int.MaxValue-math.max(0,dest.Savings)));
        }
    }

    // Deaths are rare. Resolve estates by ID once the new population index
    // exists, before today's rent, loan payments and salaries are settled.
    [BurstCompile]
    internal struct EstateJob : IJob
    {
        public FamilyBook Book;
        [ReadOnly] public SocialIndex Index;
        [ReadOnly] public NativeArray<Citizen> Plans;
        [ReadOnly] public NativeArray<Site> Sites;
        [ReadOnly] public NativeArray<PropertyQuote> Quotes;
        public NativeArray<Household> Accounts;
        public bool Prune;

        int Account(int lot,int slot){
            var q=Quotes[lot];
            for(int i=q.Start;i<q.Start+q.Households;i++){
                var h=Accounts[i];
                if(slot>=h.FirstSlot && slot<h.FirstSlot+h.Members)return i;
            }
            return -1;
        }

        void Settle(int3 death){
            var f=Book.Member(death.x);
            Book.Leave(f,Index.TryGetValue(f.Spouse,out _),Index.TryGetValue(f.FirstChild,out _),Index.TryGetValue(f.SecondChild,out _));
            if(f.Spouse>0){
                var survivor=Book.Member(f.Spouse);
                if(survivor.Spouse==f.Id){
                    survivor.Spouse=0;
                    Book.Relatives[survivor.Id]=survivor;
                }
            }
            Book.Relatives.Remove(death.x);
            if(!Index.TryGetValue(f.Spouse,out int heir)&&!Index.TryGetValue(f.FirstChild,out heir)
                &&!Index.TryGetValue(f.SecondChild,out heir))return;
            var to=Plans[heir];
            int source=Account(death.y,death.z),target=Account(to.Home,heir-Sites[to.Home].Start);
            if(source<0||target<0)return;
            var from=Accounts[source];var dest=Accounts[target];
            int share=FamilyBook.Share(from,dest);
            if(share<=0)return;
            if(source!=target){
                from.Savings-=share;dest.Savings+=share;
                Accounts[source]=from;Accounts[target]=dest;
            }
            Book.RecordTransfer(to.Id,f.Id,share);
        }

        public void Execute(){
            for(int j=0;j<Book.Deaths.Length;j++)Settle(Book.Deaths[j]);
            var totals=Book.Totals[0];totals.Deaths+=Book.Deaths.Length;Book.Totals[0]=totals;
            Book.Deaths.Clear();
            if(!Prune||Book.Relatives.Count==0)return;
            var keys=Book.Relatives.GetKeyArray(Allocator.Temp);
            for(int i=0;i<keys.Length;i++){
                var id=keys[i];
                if(!Index.TryGetValue(id,out _))Book.Relatives.Remove(id);
                else{
                    var member=Book.Member(id);
                    if(member.Spouse>0&&!Index.TryGetValue(member.Spouse,out _)){
                        member.Spouse=0;Book.Relatives[id]=member;
                    }
                }
            }
            keys.Dispose();
        }
    }
}
