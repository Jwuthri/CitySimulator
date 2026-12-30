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
        internal override long Residence(int id){
            if(sim.TryCitizen(id,out var c))return -1L-c.Home;
            int n=LocalPerson(id);return n<0?0:places[people[n].home].key;
        }
        internal override long Workplace(int id){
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

        internal override string AddressLabel(long key){
            int hub=HubFor(key);
            return key<0?"Paris"+(hub<0?"":" · "+hubs[hub].name):hub<0?"Suburbs":hubs[hub].name;
        }
        internal override bool Person(int id,out Citizen c,out Household h){
            h=default;
            if(sim.TryCitizen(id,out c))return sim.TryHousehold(c,out h);
            int n=LocalPerson(id);
            if(n<0||!HouseholdAt(n,out h))return false;
            c=Occupant(n);return true;
        }
        protected override int Member(long key,int slot){
            if(key<0)return sim.TryResident((int)(-1-key),slot,out var c)?c.Id:0;
            int j=AddressIndex(key);
            return j<0||slot>=places[j].residents?0:people[places[j].first+slot].identity;
        }
        protected override int Partner(int id){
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
    }
}
