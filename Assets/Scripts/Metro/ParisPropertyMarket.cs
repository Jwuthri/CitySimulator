using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisTrade {
        public int day,seller,buyer,price,loan,fees;
        public long address;
        public ParisDeal deal;
    }

    public sealed partial class CityState {
        public ParisTrade[] ParisTrades;
        public int[] ParisPressure;
        public int ParisWeeklyResales,ParisWeeklyBuyers;
    }

    internal sealed partial class ParisRegion
    {
        int MarketZone(long key)=>HubFor(key)+1;
        internal int Pressure(long key){
            int zone=MarketZone(key);
            var heat=sim.State.ParisPressure;
            return heat!=null&&(uint)zone<heat.Length?heat[zone]:0;
        }

        Vector3 Door(long key){
            if(key>0)return places[AddressIndex(key)].point;
            int lot=(int)(-1-key);
            return Grid.Pos(lot%Grid.N,lot/Grid.N);
        }
        int HomeScore(long key,MemberTrip[] party,int children,int monthly,Household next,int id,
            out int minutes,out bool school){
            var home=Door(key);
            int total=0,workers=0,longest=0;
            foreach(var p in party){
                if(p.work==0)continue;
                var work=Door(p.work);
                int travel;
                if(p.trip<0){
                    float metres=Vector3.Distance(home,work)*1.3f;
                    travel=2+(int)(metres<750?metres/82:metres/340+4);
                }else{
                    var route=bookings[p.trip];var legs=route.legs;
                    int mid=legs.Length/2;
                    int ride=End(legs[mid-1])-Start(legs[0]);
                    float walks=Vector2.Distance(new Vector2(home.x,home.z),hubs[route.home].point)+
                        Vector2.Distance(new Vector2(work.x,work.z),hubs[route.work].point);
                    travel=3+Max(1,ride/60)+(int)(walks/84);
                }
                workers++;total+=travel;longest=Max(longest,travel);
            }
            minutes=total/Max(1,workers);
            int j=key>0?AddressIndex(key):-1;
            var tile=j<0?sim.Tiles[(int)(-1-key)]:Building(j);
            school=j<0?tile.education:Connected(j,Kind.School)>=0;
            int jobs=j<0?sim.JobDistance((int)(-1-key)):LocalValue(j,ref tile).WorkDistance;
            // Express time and amenities in comparable monthly costs. A
            // household's priorities stay stable across repeated searches.
            uint seed=Geo.Hash((uint)id);
            int timeWeight=6+(int)(seed%10);
            int burden=monthly*100/Max(1,next.NetIncome);
            return monthly+Max(0,burden-30)*35+timeWeight*(total+longest/2)
                +Min(50,Max(0,jobs))*(workers==0?14:4)
                +(children>0&&!school?550+children*150:0)+(tile.park?0:90)+tile.pollution*3;
        }

        // Prequalify real tenants once per census. The sale and the buyer's
        // financing are rechecked against the exact property before closing.
        readonly List<int> buyers=new();
        readonly Dictionary<int,List<int>> nearbyBuyers=new();
        int buyerVersion=-1;
        void BuyerPool(){
            if(buyerVersion==version)return;
            buyers.Clear();nearbyBuyers.Clear();
            void Consider(Household h){
                if(h.Owner||h.Homeless||h.Arrears>0||h.Savings<4705||h.NetIncome<=h.Essentials+h.Transport)return;
                if(h.Lead<=0)return;
                buyers.Add(h.Lead);
                int zone=MarketZone(Residence(h.Lead));
                if(!nearbyBuyers.TryGetValue(zone,out var local))nearbyBuyers[zone]=local=new List<int>();
                local.Add(h.Lead);
            }
            for(int i=0;i<sim.Market.Households;i++)Consider(sim.AccountAt(i));
            for(int i=0;i<accountCount;i++)Consider(accounts[i]);
            buyerVersion=version;
        }
        void HoldParty(MoveChoice m,MoveRound round,bool add){
            if(m.from==m.to)return;
            if(m.Whole){foreach(var p in m.family)round.Hold(this,p.trip,add);}
            else round.Hold(this,m.trip,add);
        }
        bool SearchMove(int id,bool together,bool central,bool whole,bool buy,MoveRound round,
            out MoveChoice result,out string reason,bool voluntary=false,int adjustment=0){
            if(!FindHome(id,together,central,whole,buy,round,out result,out reason,voluntary))return false;
            if(result.oldPrice<=0)return true;
            var sale=result;
            var holds=round??new MoveRound();
            if(round==null)HoldParty(sale,holds,true);
            BuyerPool();
            Person(id,out _,out var seller);
            int capacity=seller.Members;
            int cashNeeded=Max(0,sale.oldDebt+sale.fee+sale.paid+(sale.Buy?sale.settled.DownPayment:0)-sale.share);
            var listing=ListProperty(sale.from,id,sale.oldPrice,(int)(((long)cashNeeded*100+96)/97),adjustment);
            var area=new DistrictHomes{largest=capacity};
            area.homes.Add(new Listing{key=sale.from,beds=capacity,width=capacity,price=listing.reserve,rent=seller.Rent});
            var resale=new List<DistrictHomes>{area};
            uint seed=Geo.Hash((uint)(id+calendar));
            int start=(int)(seed%(uint)Max(1,buyers.Count));
            nearbyBuyers.TryGetValue(MarketZone(sale.from),out var nearby);
            int localCount=Min(128,nearby?.Count??0);
            int localStart=localCount==0?0:(int)(seed%(uint)nearby.Count);
            var candidates=new List<MoveChoice>(5);
            var offers=new List<ParisBid>(5);
            // Screen the existing catchment first. A random regional sample
            // alone misses tenants whose job is only reachable from here.
            for(int i=0;i<localCount+Min(256-localCount,buyers.Count)&&offers.Count<5;i++){
                int candidate=i<localCount?nearby[(localStart+i)%nearby.Count]:
                    buyers[(start+i-localCount)%buyers.Count];
                if(!Person(candidate,out var c,out var h)||c.Age<18||h.Members>capacity||
                    h.Savings<listing.reserve/10+160+45*h.Members)continue;
                long address=Residence(candidate);
                if(address==sale.from||address==sale.to||holds.used.Contains(address)||
                    i>=localCount&&MarketZone(address)==MarketZone(sale.from))continue;
                if(!FindHome(candidate,false,sale.from<0,true,true,holds,out var bid,out _,false,resale))continue;
                HoldParty(bid,holds,false);
                bid.settled.ExtraUnits=seller.ExtraUnits;
                int monthly=bid.settled.Mortgage+bid.settled.Price/720;
                int premium=monthly-h.Housing+10*(bid.commute-c.Commute);
                if(premium>h.NetIncome/5)continue;
                var budget=bid.settled;
                budget.Savings+=budget.DownPayment;
                budget.Tenure=0;
                budget.Debt=budget.Mortgage=0;
                // Preserve the household's commute-adjusted monthly ceiling.
                budget.Transport=Max(budget.Transport,budget.NetIncome-budget.Essentials-
                    (monthly+h.NetIncome/5-premium));
                var offer=Bid(listing,sale.from,candidate,budget,-premium/200);
                if(offer.final<listing.reserve)continue;
                offers.Add(offer);candidates.Add(bid);
            }
            int pick=Respond(ref listing,offers.ToArray());
            if(pick<0){
                HoldParty(sale,holds,false);result=default;
                reason="No qualified buyer for the current home. Try again next week.";return false;
            }
            var winner=candidates[pick];
            ref var account=ref winner.settled;
            account.Savings+=account.DownPayment;
            account.Tenure=0;account.Mortgage=account.Debt=0;
            account.Price=listing.accepted.final;
            int net=(int)((long)account.Price*97/100)-sale.oldDebt;
            int delta=net-sale.sale;
            if(!CitySim.ApplyTerms(ref account,HousingChoice.Purchase,default,default,false,out _)||
               (long)sale.Cash+delta>int.MaxValue||
               sale.Whole&&((long)sale.settled.Savings+delta>int.MaxValue||sale.settled.Savings+delta<0)){
                HoldParty(sale,holds,false);result=default;reason="Financing changed. Search again.";return false;
            }
            if(sale.Whole)result.settled.Savings+=delta;
            result.oldPrice=account.Price;result.sale=net;result.listing=listing;result.adjustment=adjustment;
            HoldParty(winner,holds,true);
            result.buyer=new[]{winner};
            return true;
        }
        readonly List<ParisTrade> closings=new();
        void RecordTrade(MoveChoice sale,int day){
            var bid=sale.buyer[0];
            closings.Add(new ParisTrade{day=day,seller=sale.id,buyer=bid.id,price=bid.settled.Price,
                address=sale.from,deal=sale.listing,loan=sale.oldDebt,fees=sale.oldPrice-sale.sale-sale.oldDebt});
        }
        void PublishTrades(){
            if(closings.Count==0)return;
            var old=sim.State.ParisTrades??Array.Empty<ParisTrade>();
            int count=Min(128,old.Length+closings.Count);
            var trades=new ParisTrade[count];
            int fresh=Min(count,closings.Count);
            Array.Copy(old,old.Length-(count-fresh),trades,0,count-fresh);
            closings.CopyTo(closings.Count-fresh,trades,count-fresh,fresh);
            sim.State.ParisTrades=trades;closings.Clear();
        }
        int[] supply,stock;
        internal static int MarketSignal(int stock,int supply,int interest,int sales,int old){
            if(stock<=0)return 0;
            int vacancy=100*supply/stock;
            int competition=Min(18,(interest+sales*3)*5/(supply+5));
            int target=Clamp(5-vacancy+competition-3,-18,18);
            return (old*2+target+Sign(target-old))/3;
        }
        void PriceWeek(MoveRound round,List<MoveChoice> movesThisWeek){
            var state=sim.State;
            int[] sales=new int[stock.Length],heat=new int[stock.Length];
            state.ParisWeeklyResales=state.ParisWeeklyBuyers=0;
            foreach(var m in movesThisWeek){
                if(m.Buy){sales[MarketZone(m.to)]++;state.ParisWeeklyBuyers++;}
                if(m.buyer!=null)state.ParisWeeklyResales++;
            }
            for(int i=0;i<heat.Length;i++){
                int prior=i<(state.ParisPressure?.Length??0)?state.ParisPressure[i]:0;
                heat[i]=MarketSignal(stock[i],supply[i],round.interest[i],sales[i],prior);
            }
            state.ParisPressure=heat;
        }
    }

    public sealed partial class CitySim
    {
        internal int JobDistance(int lot)=>sites[lot].WorkDistance;
        void MarketPrices(){
            if(State.ParisPressure==null)return;
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);
                if(Tiles[lot].kind!=Kind.Homes)continue;
                var q=propertyQuotes[lot];q.MarketPressure=Region.Pressure(-1L-lot);propertyQuotes[lot]=q;
            }
        }
    }
}
