using System;
using System.Collections.Generic;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisMove {
        public int id,name,tier,trip,day;
        public long home,work;
        public Career career;
    }
    [Serializable] public struct ParisTenancy { public long key; public int count; }
    public sealed partial class CityState {
        public bool ParisUnitVacancies;
        public ParisMove[] ParisMoves;
        public ParisTenancy[] ParisTenancies;
        public int ParisHouseholdMoves,ParisPurchases,ParisSales,ParisMovedPeople,ParisLastWeek;
        public int ParisMoveCount,ParisCouples,ParisDepartures,ParisCrossings,LastParisMove;
    }

    // Addresses are permanent map keys. Negative keys encode the central
    // grid, positive keys encode surveyed buildings and player-built sites.
    internal sealed partial class ParisRegion
    {
        internal readonly Dictionary<int,ParisMove> moves=new();
        readonly Dictionary<long,int> tenancies=new();
        readonly Dictionary<long,int> addressIndex=new();
        readonly Dictionary<(int,int),List<int>> connections=new();
        readonly HashSet<int> reservedTrips=new();
        bool loadedMoves,offersChanged;
        internal int AddressIndex(long key)=>addressIndex.TryGetValue(key,out int j)?j:-1;
        internal int LocalPerson(int id)=>index.IsCreated&&index.TryGetValue(id,out int i)&&i<population?i:-1;
        int HubFor(long key){
            if(key<0)return district[(int)(-key-1)]-1;
            int j=AddressIndex(key);return j>=0?places[j].hub:-1;
        }
        internal long Residence(int id){
            if(sim.TryCitizen(id,out var c))return -1L-c.Home;
            int n=LocalPerson(id);return n<0?0:places[people[n].home].key;
        }
        internal long Workplace(int id){
            if(sim.TryCitizen(id,out var c)&&c.Work>=0)return -1L-c.Work;
            int n=PersonById(id);
            return n>=0&&people[n].Employed?places[people[n].work].key:0;
        }

        void LoadMoves(){
            if(loadedMoves)return;
            foreach(var m in sim.State.ParisMoves??Array.Empty<ParisMove>())moves[m.id]=m;
            foreach(var t in sim.State.ParisTenancies??Array.Empty<ParisTenancy>())tenancies[t.key]=t.count;
            for(int i=0;i<bookings.Length;i++){
                var pair=(bookings[i].home,bookings[i].work);
                if(!connections.TryGetValue(pair,out var routes))connections[pair]=routes=new List<int>();
                routes.Add(i);
            }
            loadedMoves=true;offersChanged=true;
        }
        void SaveMoves(CityState state){
            state.ParisMoves=new ParisMove[moves.Count];moves.Values.CopyTo(state.ParisMoves,0);
            state.ParisTenancies=new ParisTenancy[tenancies.Count];
            int i=0;
            foreach(var p in tenancies)state.ParisTenancies[i++]=new ParisTenancy{key=p.Key,count=p.Value};
        }
        void IndexAddresses(){
            addressIndex.Clear();
            for(int i=surveyCount;i<coreStart;i++)addressIndex[places[i].key]=i;
            offersChanged=true;
        }

        internal struct MoveChoice {
            internal int id,partner,trip,share,arrears,sale,fee,rent,revision;
            internal long from,to,work;
            internal MemberTrip[] family;
            internal MoveChoice[] buyer;
            internal ParisDeal listing,purchase;
            internal int adjustment;
            internal int commute,score,compared;
            internal bool school;
            internal Household settled;
            internal int paid,oldPrice,oldDebt;
            internal bool Whole=>family!=null;
            internal bool Buy=>Whole&&settled.Owner;
            internal int Count=>family?.Length??1;
            internal bool SameOffer(MoveChoice b){
                if((buyer==null)!=(b.buyer==null)||buyer!=null&&!buyer[0].SameOffer(b.buyer[0]))return false;
                var a=this;a.buyer=b.buyer=null;
                if(a.listing.Count!=b.listing.Count)return false;
                for(int i=0;i<a.listing.Count;i++)if(!a.listing.At(i).Equals(b.listing.At(i)))return false;
                a.listing.offers=b.listing.offers=null;
                if(!Whole)return a.Equals(b);
                if(!b.Whole||Count!=b.Count)return false;
                for(int i=0;i<Count;i++)if(!family[i].Equals(b.family[i]))return false;
                a.family=b.family=null;
                return a.Equals(b);
            }
            internal bool Together=>partner>0;
            internal int Cash=>share+sale-fee;
        }
        internal string AddressLabel(long key){
            int hub=HubFor(key);
            return key<0?"Paris"+(hub<0?"":" · "+hubs[hub].name):hub<0?"Suburbs":hubs[hub].name;
        }
        internal bool Person(int id,out Citizen c,out Household h){
            h=default;
            if(sim.TryCitizen(id,out c))return sim.TryHousehold(c,out h);
            int n=LocalPerson(id);
            if(n<0||!HouseholdAt(n,out h))return false;
            c=Occupant(n);return true;
        }
        int Member(long key,int slot){
            if(key<0)return sim.TryResident((int)(-1-key),slot,out var c)?c.Id:0;
            int j=AddressIndex(key);
            return j<0||slot>=places[j].residents?0:people[places[j].first+slot].identity;
        }
        int Partner(int id){
            var f=relatives.Member(id);
            if(f.Spouse!=0)return f.Spouse;
            if(index.TryGetValue(id,out int n)){
                var links=contacts[n];
                for(int k=0;k<4&&links[k]!=0;k++){
                    var b=bonds[links[k]-1];
                    if(b.Partner)return b.Other(id);
                }
            }
            return 0;
        }
        internal bool ShareHome(int id,int other){
            return other>0&&Residence(id)==Residence(other)&&Person(id,out _,out var a)&&
                Person(other,out _,out var b)&&a.FirstSlot==b.FirstSlot;
        }
        internal int Apart(int id){
            int partner=Partner(id);
            return partner!=0&&!ShareHome(id,partner)?partner:0;
        }
        internal bool Offer(int id,bool together,bool central,out MoveChoice result,out string reason){
            return SearchMove(id,together,central,false,false,null,out result,out reason);
        }
        internal bool HouseholdOffer(int id,bool central,bool buy,out MoveChoice result,out string reason,int adjustment=0){
            return SearchMove(id,false,central,true,buy,null,out result,out reason,false,adjustment);
        }
    }
}
