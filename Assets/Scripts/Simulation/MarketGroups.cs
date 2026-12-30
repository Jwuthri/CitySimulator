using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    // One purchasing decision for a run of whole households at the same address.
    // The membership key prevents a replacement tenant inheriting the old outlook.
    [Serializable]
    public struct MarketGroup
    {
        public int Home, First, Members;
        public uint Roster;
        public byte Strength, Spending;
        internal int Band => Strength < 38 ? 0 : Strength < 68 ? 1 : 2;
    }

    public sealed partial class CityState
    {
        public MarketGroup[] Markets;
    }

    public struct GroupMarket
    {
        public int Count;
        public int3 Residents;
        internal int purchases;
        public int People => math.csum(Residents);
        public int Spending => People==0 ? 100 : purchases/People;

        internal void Include(MarketGroup group){
            Count++;
            Residents[group.Band]+=group.Members;
            purchases+=group.Members*group.Spending;
        }
        internal void Remove(MarketGroup group){
            Count--;
            Residents[group.Band]-=group.Members;
            purchases-=group.Members*group.Spending;
        }
        internal void Add(GroupMarket other){
            Count+=other.Count;
            Residents+=other.Residents;
            purchases+=other.purchases;
        }
    }

    public partial struct CityStats
    {
        public GroupMarket Groups;
    }

    [BurstCompile(CompileSynchronously=true)]
    internal struct MarketGroupJob : IJob
    {
        [ReadOnly] public NativeArray<Household> Accounts;
        [ReadOnly] public NativeList<MarketGroup> Previous;
        public NativeList<MarketGroup> Next;
        public int Count;
        public bool Settlement;

        // Monthly dollars per resident after housing, commuting, tax and essentials.
        // Cap the effect of reserves so one wealthy owner cannot sustain a whole block.
        internal static int Strength(long balance,long reserves,int members){
            long cushion=math.clamp(reserves/members,-6000L,24000L);
            long margin=math.clamp(balance/members,-1500L,3000L);
            return math.clamp(32+(int)(margin/40)+(int)(cushion/1500),0,100);
        }

        public void Execute(){
            Next.Clear();
            int cursor=0;
            for(int i=0;i<Count;){
                var first=Accounts[i];
                var group=new MarketGroup{Home=first.Home,First=first.FirstSlot,Roster=2166136261u};
                long balance=0,reserves=0;
                // Aim for twelve. Never split a family or cross a property boundary.
                while(i<Count){
                    var h=Accounts[i];
                    if(h.Home!=group.Home || group.Members>0 && group.Members+h.Members>16)break;
                    group.Members+=h.Members;
                    group.Roster=unchecked((group.Roster^h.Trend.members)*16777619u);
                    balance+=h.Balance;
                    reserves+=(long)h.Savings-h.Arrears;
                    i++;
                    if(group.Members>=12)break;
                }
                if(group.Members==0)continue;
                int target=Strength(balance,reserves,group.Members);
                int strength=target;
                while(cursor<Previous.Length){
                    var old=Previous[cursor];
                    if(old.Home>group.Home || old.Home==group.Home && old.First>group.First)break;
                    cursor++;
                    if(old.Home!=group.Home || old.First!=group.First || old.Members!=group.Members ||
                       old.Roster!=group.Roster)continue;
                    // Credit standing moves gradually, only after bills have settled.
                    strength=old.Strength;
                    if(Settlement)strength+=math.clamp(target-strength,-12,12);
                    break;
                }
                group.Strength=(byte)strength;
                // Orders respond to current cash flow sooner than the housing band.
                group.Spending=(byte)math.clamp(100+(strength+target-100)/3,70,130);
                Next.Add(group);
            }
        }
    }

    public sealed partial class CitySim
    {
        NativeList<MarketGroup> markets, previousMarkets;

        void InitGroups(){
            markets=new NativeList<MarketGroup>(Allocator.Persistent);
            previousMarkets=new NativeList<MarketGroup>(Allocator.Persistent);
            if(State.Markets==null)return;
            foreach(var g in State.Markets){
                if((uint)g.Home>=map.Length || g.First<0 || g.Members<=0 ||
                   Tiles[g.Home].kind!=Kind.Homes || Tiles[g.Home].lotParent!=0 ||
                   g.Members>Tiles[g.Home].people-g.First || g.Strength>100 || g.Spending<70 || g.Spending>130)continue;
                if(markets.Length>0){
                    var last=markets[markets.Length-1];
                    if(g.Home<last.Home || g.Home==last.Home && g.First<last.First+last.Members)continue;
                }
                markets.Add(g);
            }
            State.Markets=null;
        }

        JobHandle PlanGroups(int day,bool advance){
            ReopenDay(advance);
            ReopenReports();
            if(!advance)return default;
            // Yesterday's closed accounts are still intact before PrepareFinances
            // swaps buffers. A same-day edit or reload only replays the orders.
            (previousMarkets,markets)=(markets,previousMarkets);
            return new MarketGroupJob{Accounts=households,Count=ledgerCount,Previous=previousMarkets,
                Next=markets,Settlement=day%30==1}.Schedule();
        }
    }

    internal partial struct NetworkJob
    {
        [ReadOnly] public NativeList<MarketGroup> Markets;

        // Road caches can survive a change in purchasing power. Reprice the
        // connected markets without touching flood fills or utility allocation.
        void PriceGroups(){
            for(int j=0;j<Counters[5];j++){
                int g=Districts[j];
                var net=Networks[g];net.Groups=default;Networks[g]=net;
            }
            int cursor=0;
            for(int j=0;j<Counters[4];j++){
                int id=Buildings[j];
                var t=Map[id];
                if(t.kind!=Kind.Homes)continue;
                var site=Sites[id];
                site.Groups=default;
                while(cursor<Markets.Length && Markets[cursor].Home<id)cursor++;
                site.FirstMarket=cursor;
                while(cursor<Markets.Length && Markets[cursor].Home==id){
                    var group=Markets[cursor++];
                    if(group.First+group.Members<=t.people && t.build==0 && t.level>0)
                        site.Groups.Include(group);
                }
                Sites[id]=site;
                if(site.Group==0 || site.Groups.Count==0)continue;
                var net=Networks[site.Group];
                net.Groups.Add(site.Groups);
                Networks[site.Group]=net;
            }
            for(int j=0;j<Counters[5];j++){
                int g=Districts[j];
                var net=Networks[g];net.Demand=net.Measure(Rates);Networks[g]=net;
            }
        }
    }
}
