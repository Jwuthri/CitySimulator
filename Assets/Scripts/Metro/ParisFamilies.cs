using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using static System.Math;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal int CoreAccount(int home,int slot){
            var q=propertyQuotes[home];
            for(int k=q.Start;k<q.Start+q.Households;k++){
                var h=priorHouseholds[k];
                if(slot>=h.FirstSlot&&slot<h.FirstSlot+h.Members)return k;
            }
            return -1;
        }
        internal int HeirAccount(int id){
            if(!socialIndex.TryGetValue(id,out int i))return -1;
            int home=plans[i].Home;
            return CoreAccount(home,i-sites[home].Start);
        }
        internal Household PriorAccount(int i)=>priorHouseholds[i];
        internal void ChangePrior(int i,Household h)=>priorHouseholds[i]=h;
    }

    internal sealed partial class ParisRegion
    {
        internal const int SuburbId=1<<30;
        const long Generation=1L<<44;
        // Most initial birthdays are reproducible from the address. Store
        // exceptions for actual newborns and people replacing a former occupant.
        readonly Dictionary<long,(int generation,int birth)> birthRecords=new();
        readonly Dictionary<int,int> formerNames=new();
        internal string FormerName(int id)=>formerNames.TryGetValue(id,out int name)?Names.FullName(name):"Former resident";
        readonly HashSet<long> fatalities=new();
        readonly HashSet<int> arrivals=new();
        readonly List<int> openings=new();
        bool firstBook,restoredBook;
        int cityCount;
        internal void PrepareHouseholds(int day,bool advance,int count,FamilyBook book,NativeList<SocialBond> local){
            calendar=day;cityCount=count;relatives=book;
            firstBook=!residentsReady;
            restoredBook=firstBook&&!string.IsNullOrEmpty(sim.State.ParisLedger);
            if(firstBook){
                if(!restoredBook)sim.State.ParisUnitVacancies=true;
                bonds=new NativeList<SocialBond>(Max(128,people.Length),Allocator.Persistent);
                bonds.AddRange(local.AsArray());
                local.Clear();
                if(restoredBook){ReadResidents(sim.State.ParisLedger);sim.State.ParisLedger=null;}
                residentsReady=true;
            }
            fatalities.Clear();arrivals.Clear();openings.Clear();
            if(advance)foreach(var pair in cases){
                var v=pair.Value;var r=people[pair.Key];
                if((v.Leave<=1440||v.Start==Haven.Visit.Pending&&v.Call<0)&&v.Fatal(r.name,r.health,day-1))
                    fatalities.Add(r.key);
            }
            Census(day,advance);
            if(identities.Count>population){
                identities.Clear();
                for(int n=0;n<population;n++)identities.Add(people[n].key,people[n].identity);
            }
            if(!index.IsCreated||contacts.Length<population+count){
                DisposeContacts();
                int room=population+count+32768;
                contacts=new NativeArray<int4>(room,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
                schedules=new NativeArray<SocialSchedule>(room,Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
                index=new SocialIndex(room,true);
            }
            if(relatives.Deaths.Length>0){
                index.Clear();
                for(int i=0;i<population;i++)index.Add(people[i].identity,i);
                ResolveEstates();
            }
        }

        Resident Register(int home,int slot,int day,bool advance,int wellbeing){
            ref var a=ref places[home];
            long basis=a.key*1024+slot;
            uint seed=Geo.Hash((uint)basis^(uint)(basis>>32));
            int birth=-(int)(seed%28800),generation=0;
            if(birthRecords.TryGetValue(basis,out var info)){generation=info.generation;birth=info.birth;}
            long key=basis+generation*Generation;
            int name=a.built||a.key>=300000000L?20000000+(int)(seed%500000000):2000000+32*a.source+slot;
            bool exists=identities.TryGetValue(key,out int id);
            if(advance&&exists){
                int years=(day-birth)/360;
                if(years>=81+math.hash(new uint2((uint)id,71))%17||fatalities.Contains(key)){
                    if(relatives.Relatives.ContainsKey(id))formerNames[id]=name+generation*1000000;
                    relatives.Deaths.Add(new int3(id,home,~slot));exists=false;
                    key=basis+(++generation)*Generation;
                }else if(day-birth==65*360){
                    var t=relatives.Totals[0];t.Retirements++;relatives.Totals[0]=t;
                }
            }
            if(!exists){
                id=SuburbId+(++nextIdentity);
                identities.Add(key,id);
                if(advance||!firstBook){
                    arrivals.Add(id);
                    if(advance)openings.Add(personCount);
                    birth=day-(int)(math.hash(new uint2((uint)id,5423u))%(78*360));
                    birthRecords[basis]=(generation,birth);
                }
            }
            return new Resident{key=key,identity=id,name=name+generation*1000000,
                home=home,work=-1,trip=-1,age=Max(0,day-birth)/360,birthday=birth,health=Min(100,wellbeing+(int)(seed%17)-8)};
        }

        void Births(int home,int day,int start){
            if(start==openings.Count)return;
            ref var a=ref places[home];
            int beds=HousingJob.UnitSize(PriceSeed(a.key),Building(home));
            for(int i=start;i<openings.Count;i++){
                int n=openings[i],first=a.first+(n-a.first)/beds*beds;
                ref var child=ref people[n];
                for(int j=first;j<Min(first+beds,a.first+a.residents);j++){
                    ref var parent=ref people[j];
                    if(arrivals.Contains(parent.identity)||!relatives.TryBirth(child.identity,parent.identity,parent.age,parent.health,day))continue;
                    child.age=0;child.birthday=day;
                    long basis=child.key%Generation;
                    birthRecords[basis]=((int)(child.key/Generation),day);
                    break;
                }
            }
        }

        // Account references are signed for this pass only. Zero is missing,
        // negative is central and positive is suburban. No currency is created
        // when the recipient is already part of the same household.
        int LocalAccount(int home,int slot){
            if(!quotes.TryGetValue(places[home].key,out var q))return 0;
            for(int k=q.Start;k<q.Start+q.Households;k++){
                ref var h=ref accounts[k];
                if(slot>=h.FirstSlot&&slot<h.FirstSlot+h.Members)return k+1;
            }
            return 0;
        }
        int Heir(int id){
            if(id<=0)return 0;
            if(sim.CoreIndex(id,out _))return -1-sim.HeirAccount(id);
            if(!index.TryGetValue(id,out int n))return 0;
            int home=people[n].home;
            return LocalAccount(home,n-places[home].first);
        }
        Household Before(int k)=>k>0?accounts[k-1]:sim.PriorAccount(-1-k);
        void Replace(int k,Household h){
            if(k>0)accounts[k-1]=h;else sim.ChangePrior(-1-k,h);
        }
        void ResolveEstates(){
            // Simultaneous deaths use opening savings. Money received from
            // another estate today must not increase the deceased's share.
            var opening=new Dictionary<int,Household>();
            Household Opening(int k){
                if(!opening.TryGetValue(k,out var h))opening.Add(k,h=Before(k));
                return h;
            }
            foreach(var death in relatives.Deaths.AsArray()){
                var f=relatives.Member(death.x);
                relatives.Leave(f,Heir(f.Spouse)!=0,Heir(f.FirstChild)!=0,Heir(f.SecondChild)!=0);
                if(f.Spouse>0){
                    var survivor=relatives.Member(f.Spouse);
                    if(survivor.Spouse==f.Id){survivor.Spouse=0;relatives.Relatives[survivor.Id]=survivor;}
                }
                relatives.Relatives.Remove(f.Id);
                int source=death.z<0?LocalAccount(death.y,~death.z):-1-sim.CoreAccount(death.y,death.z);
                if(source==0)continue;
                int id=f.Spouse,target=Heir(id);
                if(target==0){id=f.FirstChild;target=Heir(id);}
                if(target==0){id=f.SecondChild;target=Heir(id);}
                if(target==0)continue;
                var from=Before(source);var to=Before(target);
                var original=Opening(source);
                Opening(target);
                int share=Min(Max(0,from.Savings),FamilyBook.Share(original,to));
                if(share==0)continue;
                if(source!=target){
                    from.Savings-=share;to.Savings+=share;
                    Replace(source,from);Replace(target,to);
                }
                relatives.RecordTransfer(id,f.Id,share);
            }
            var t=relatives.Totals[0];t.Deaths+=relatives.Deaths.Length;relatives.Totals[0]=t;
            relatives.Deaths.Clear();
        }
    }
}
