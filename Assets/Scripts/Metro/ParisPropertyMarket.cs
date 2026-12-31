using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisTrade {
        public int day,seller,buyer,price,loan,fees,unit,down;
        public long address;
        public ParisDeal deal;
    }

    public sealed partial class CityState {
        public ParisTrade[] ParisTrades;
        public int[] ParisPressure;
        public int[] ParisSalePremium,ParisComparables;
        public int ParisWeeklyResales,ParisWeeklyBuyers;
    }

    internal partial class HousingMarket
    {
        internal int Pressure(long key){
            int zone=MarketZone(key);
            var heat=sim.State.ParisPressure;
            return heat!=null&&(uint)zone<heat.Length?heat[zone]:0;
        }

        // Points of land value that make a move up worth the trouble.
        const int Better=8;
        // Suburbs have no survey of land value. They count as average.
        static int PlaceValue(Tile t)=>t.value>0?t.value:50;
        int HomeScore(long key,ReadOnlySpan<MemberTrip> party,int children,int monthly,Household next,int id,
            out int minutes,out bool school){
            var home=DoorOf(key);
            int total=0,workers=0,longest=0;
            foreach(var p in party){
                if(p.work==0)continue;
                var work=DoorOf(p.work);
                int travel;
                if(p.trip<0){
                    float metres=Vector3.Distance(home,work)*1.3f;
                    travel=2+(int)(metres<750?metres/82:metres/340+4);
                }else{
                    travel=RideTime(p.trip,home,work);
                }
                workers++;total+=travel;longest=Max(longest,travel);
            }
            minutes=total/Max(1,workers);
            var tile=Setting(key,out school,out int jobs);
            // Express time and amenities in comparable monthly costs. A
            // household's priorities stay stable across repeated searches.
            uint seed=Geo.Hash((uint)id);
            int timeWeight=6+(int)(seed%10);
            int burden=monthly*100/Max(1,next.NetIncome);
            // Most people would rather live near their parents, and more so
            // once a parent is old. Worth up to $180 a month.
            int family=0,parent=Kin.Member(id).Parent;
            long theirs=parent>0?Residence(parent):0;
            if(theirs!=0&&theirs!=key&&seed%5!=0){
                bool old=Person(parent,out var elder,out _)&&elder.Age>=65;
                family=(int)Min(90,Vector3.Distance(home,DoorOf(theirs))/40)*(old?2:1);
            }
            return monthly+family+Max(0,burden-30)*35+timeWeight*(total+longest/2)
                +Min(50,Max(0,jobs))*(workers==0?14:4)
                // Each point of land value is worth a seventh of a percent of income.
                +(int)((100-PlaceValue(tile))*(long)Max(0,next.NetIncome)/700)
                +(children>0&&!school?550+children*150:0)+(tile.park?0:90)+tile.pollution*3;
        }

        // Prequalify real tenants once per census. The sale and the buyer's
        // financing are rechecked against the exact property before closing.
        readonly List<int> buyers=new();
        List<int>[] nearbyBuyers=Array.Empty<List<int>>();
        int buyerVersion=-1;
        void BuyerPool(){
            if(buyerVersion==Edition)return;
            buyers.Clear();
            if(nearbyBuyers.Length!=Zones)nearbyBuyers=new List<int>[Zones];
            foreach(var pool in nearbyBuyers)pool?.Clear();
            bool Qualified(in Household h)=>!h.Owner&&!h.Homeless&&h.Arrears<=0&&h.Savings>=2350&&
                h.NetIncome>h.Essentials+h.Transport&&h.Lead>0;
            var rows=Scan(Qualified);
            var leads=new int[rows.Count];var zones=new int[rows.Count];
            System.Threading.Tasks.Parallel.For(0,rows.Count,i=>{
                leads[i]=At(rows[i]).Lead;zones[i]=MarketZone(AddressOf(rows[i]));
            });
            buyers.AddRange(leads);
            for(int i=0;i<leads.Length;i++)(nearbyBuyers[zones[i]]??=new List<int>()).Add(leads[i]);
            buyerVersion=Edition;
        }
        delegate bool Test(in Household h);
        // Accounts that pass a test, in ledger order. Every core reads a part.
        // The test may only read.
        List<int> Scan(Test test){
            const int block=16384;
            int all=Households;
            var found=new List<int>[(all+block-1)/block];
            System.Threading.Tasks.Parallel.For(0,found.Length,b=>{
                var list=new List<int>();var core=Core;
                for(int k=b*block,end=Min(all,k+block);k<end;k++)
                    if(k<core.Length?test(core[k]):test(At(k)))list.Add(k);
                found[b]=list;
            });
            var result=new List<int>();
            foreach(var list in found)result.AddRange(list);
            return result;
        }
        void HoldParty(MoveChoice m,MoveRound round,bool add){
            if(m.from==m.to)return;
            if(m.Whole){foreach(var p in m.family)HoldSeats(round,p.trip,add);}
            else HoldSeats(round,m.trip,add);
        }
        bool SearchMove(int id,bool together,bool central,bool whole,bool buy,MoveRound round,
            out MoveChoice result,out string reason,bool voluntary=false,int adjustment=0){
            if(!FindHome(id,together,central,whole,buy,round,out result,out reason,voluntary))return false;
            if(result.oldPrice<=0)return true;
            int need=Max(0,result.oldDebt+result.fee+result.paid+(result.Buy?result.settled.DownPayment:0)-result.share);
            result.listing=ListProperty(result.from,id,result.oldPrice,(int)(((long)need*100+96)/97),adjustment);
            result.adjustment=adjustment;
            return true;
        }
        readonly List<ParisTrade> closings=new();
        internal event Action<ParisTrade> SaleRecorded;
        void RecordTrade(MoveChoice sale,int day){
            var bid=sale.buyer[0];
            Book.Grant(sale.from,bid.settled.Grant);
            Book.Transfer(sale.FromFlat,1+bid.settled.ExtraUnits,sale.id,bid.id,bid.settled.Price,bid.settled,
                sale.oldDebt,sale.oldLoan,sale.oldPrice-sale.sale-sale.oldDebt,day,DeedKind.Sale,true);
            closings.Add(new ParisTrade{day=day,seller=sale.id,buyer=bid.id,price=bid.settled.Price,
                address=sale.from,unit=sale.fromUnit,down=bid.settled.Price-bid.settled.Debt,deal=sale.listing,loan=sale.oldDebt,fees=sale.oldPrice-sale.sale-sale.oldDebt});
        }
        void PublishTrades(){
            if(closings.Count==0)return;
            var old=sim.State.ParisTrades??Array.Empty<ParisTrade>();
            int count=Min(128,old.Length+closings.Count);
            var trades=new ParisTrade[count];
            int fresh=Min(count,closings.Count);
            Array.Copy(old,old.Length-(count-fresh),trades,0,count-fresh);
            closings.CopyTo(closings.Count-fresh,trades,count-fresh,fresh);
            sim.State.ParisTrades=trades;
            if(SaleRecorded!=null)foreach(var trade in closings)SaleRecorded(trade);
            closings.Clear();
        }
        int[] supply,stock;
        // What a viewer could pay counts, not only that they came. Up to 45% of
        // net income can go to rent. Someone who needs half of that is one
        // viewer, or five points. Nobody counts for more than two.
        internal static int Means(int net,int rent)=>(int)Clamp(net*9L/(8L*Max(1,rent)),0,10);
        // The most a household gives for rent, the limit landlords use at renewal.
        static int Means(in Household h)=>(int)(h.NetIncome*45L/100);
        internal static int MarketSignal(int stock,int supply,int interest,int sales,int old){
            if(stock<=0)return 0;
            int vacancy=100*supply/stock;
            int competition=Min(18,(interest+sales*3)*5/(supply+5));
            int target=Clamp(5-vacancy+competition-3,-18,18);
            return (old*2+target+Sign(target-old))/3;
        }
        // A station district's sale-to-appraisal spread feeds later valuations.
        // Three neutral observations damp isolated sales. Old evidence decays.
        internal static int Comparable(int previous,int total,int sales){
            int sample=Clamp(total/Max(1,3+sales),-10,10);
            int combined=previous*2+sample;
            return sales==0?combined/3:(combined+Sign(combined))/3;
        }
        void PriceWeek(MoveRound round){
            var state=sim.State;
            var sales=state.ParisAreaSales;
            var heat=new int[stock.Length];
            var comparisons=new int[heat.Length];
            state.ParisWeeklyResales=state.ParisPendingResales;
            state.ParisWeeklyBuyers=state.ParisPendingSales;
            state.ParisPendingResales=state.ParisPendingSales=0;
            state.ParisAreaSales=new int[stock.Length];
            for(int i=0;i<heat.Length;i++){
                int prior=i<(state.ParisPressure?.Length??0)?state.ParisPressure[i]:0;
                int count=i<(sales?.Length??0)?sales[i]:0;
                int old=i<(state.ParisComparables?.Length??0)?state.ParisComparables[i]:0;
                int premium=i<(state.ParisSalePremium?.Length??0)?state.ParisSalePremium[i]:0;
                comparisons[i]=Comparable(old,premium,count);
                heat[i]=Clamp(MarketSignal(stock[i],supply[i],(round.interest[i]+2)/5,count,prior-old)+comparisons[i],-20,20);
            }
            state.ParisPressure=heat;
            state.ParisComparables=comparisons;
            state.ParisSalePremium=new int[stock.Length];
        }
    }

    public sealed partial class CitySim
    {
        internal int JobDistance(int lot)=>sites[lot].WorkDistance;
        void MarketPrices(){
            if(State.ParisPressure==null)return;
            var market=Homes;
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);
                if(Tiles[lot].kind!=Kind.Homes)continue;
                var q=propertyQuotes[lot];q.MarketPressure=market.Pressure(-1L-lot);propertyQuotes[lot]=q;
            }
        }
    }
}
