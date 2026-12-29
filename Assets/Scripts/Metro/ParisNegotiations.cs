using System;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisBid {
        public int buyer,opening,counter,final;
    }
    [Serializable] public struct ParisDeal {
        public int seller,appraisal,ask,reserve;
        public ParisBid accepted;
        public ParisBid[] offers;
        public int Count=>offers!=null&&offers.Length>0?offers.Length:accepted.buyer==0?0:1;
        public ParisBid At(int i)=>offers==null||offers.Length==0?accepted:offers[i];
    }
    [Serializable] public struct ParisLandlord {
        public long proceeds;
        public int sales,unitsSold;
    }
    public sealed partial class CityState {
        public ParisLandlord[] ParisLandlords;
    }
    internal sealed partial class ParisRegion
    {
        // Household deeds override the freeholder of the building. Vacancies
        // and leases retain the same owner across roster changes and reloads.
        static readonly string[] firms={"Seine Habitat","Lilas Immobilier","Montsouris Logis",
            "Avenir Foncier","Belleville Habitat","Marne Résidences","Rive Gauche Logis","Ourcq Patrimoine"};
        internal static int Freeholder(long address)=>-1-(int)(Geo.Hash((uint)(address^(address>>32)))%firms.Length);
        internal static string Firm(int seller)=>firms[-1-seller];
        internal ParisLandlord Account(int seller)=>sim.State.ParisLandlords?[-1-seller]??default;
        readonly int[] vacancies=new int[firms.Length],leased=new int[firms.Length];
        internal (int vacant,int rented) Portfolio(int seller){
            ListHomes();
            return (vacancies[-1-seller],leased[-1-seller]);
        }
        internal ParisDeal VacancyListing(long key,int price)=>ListProperty(key,Freeholder(key),price);
        static int Percent(int price,int pct)=>(int)(((long)price*pct+5000)/10000)*100;
        ParisDeal ListProperty(long key,int seller,int price,int minimum=0,int adjustment=0){
            uint seed=Geo.Hash((uint)seller);
            int heat=Pressure(key);
            int urgency=0;
            if(seller<0){
                var (empty,rented)=Portfolio(seller);
                urgency=Min(4,empty*10/Max(1,empty+rented));
            }
            int markup=2+(int)(seed%6)+heat/3-urgency+adjustment;
            int ask=Max(minimum,Percent(price,100+markup));
            int floor=Max(minimum,ask-Percent(price,6+(int)((seed>>8)%5)));
            return new ParisDeal{seller=seller,ask=ask,reserve=floor,appraisal=price};
        }
        // The lender caps each response independently of the seller's floor.
        static int Limit(Household budget,int ceiling){
            int low=0,high=(int)Min(ceiling/100,(long)budget.Savings/10);
            int monthly=Min(budget.NetIncome*4/10,budget.NetIncome-budget.Transport-budget.Essentials);
            while(low<high){
                int mid=(low+high+1)/2;
                if(Household.Payment(mid*90)+mid*100/720<=monthly)low=mid;
                else high=mid-1;
            }
            return low*100;
        }
        ParisBid Bid(ParisDeal listing,long key,int id,Household budget,int preference){
            uint seed=Geo.Hash((uint)id^(uint)key);
            int value=Percent(listing.appraisal,100+(int)(seed%9)+Pressure(key)/4+Clamp(preference,-5,4));
            int limit=Limit(budget,value);
            int start=Min(limit,Min(listing.ask,Percent(listing.appraisal,93+(int)((seed>>8)%10)+Pressure(key)/4)));
            return new ParisBid{buyer=id,opening=start,final=limit};
        }
        // Each bidder knows the strongest rival opening, never their limit.
        // Return the seller's preferred acceptable response, or no sale.
        static int Respond(ref ParisDeal deal,ParisBid[] bids){
            int best=-1;
            for(int i=0;i<bids.Length;i++){
                ref var b=ref bids[i];
                int rival=0;
                for(int j=0;j<bids.Length;j++)if(j!=i)rival=Max(rival,bids[j].opening);
                int limit=b.final;
                b.final=b.opening;
                if(b.opening<deal.ask||rival>=b.opening){
                    b.counter=Max(deal.reserve,Max(rival+100,((deal.ask+b.opening)/200)*100));
                    b.final=Max(b.opening,Min(limit,b.counter));
                }
                if(b.final<deal.reserve)continue;
                if(best<0||b.final>bids[best].final||b.final==bids[best].final&&b.opening>bids[best].opening)best=i;
            }
            if(best>=0)deal.accepted=bids[best];
            deal.offers=bids;
            return best;
        }
        internal ParisDeal DirectDeal(long key,int id,Household budget){
            var d=VacancyListing(key,budget.Price);
            var b=Bid(d,key,id,budget,0);
            // One-on-one negotiation for a vacant unit or tenant buyout.
            int limit=b.final;
            if(b.opening<d.ask){
                b.counter=Max(d.reserve,((d.ask+b.opening)/200)*100);
                b.final=Min(limit,b.counter);
            }else b.final=b.opening;
            if(b.final>=d.reserve)d.accepted=b;
            return d;
        }
        internal void PayFreeholder(ParisDeal deal,long key,int units,int day){
            int price=deal.accepted.final;
            int fees=price-(int)((long)price*97/100);
            var state=sim.State;
            var accounts=state.ParisLandlords==null?new ParisLandlord[firms.Length]:
                (ParisLandlord[])state.ParisLandlords.Clone();
            ref var owner=ref accounts[-1-deal.seller];
            owner.proceeds+=price-fees;owner.sales++;owner.unitsSold+=units;
            state.ParisLandlords=accounts;
            closings.Add(new ParisTrade{day=day,seller=deal.seller,buyer=deal.accepted.buyer,
                price=price,address=key,fees=fees,deal=deal});
        }
        internal bool BuyLease(long key,int id,ref Household h,out string message){
            var d=DirectDeal(key,id,h);
            if(d.accepted.final==0){message="The landlord declined your offer";return false;}
            h.Price=d.accepted.final;
            if(!CitySim.ApplyTerms(ref h,HousingChoice.Purchase,default,default,false,out message))return false;
            PayFreeholder(d,key,1+h.ExtraUnits,calendar);
            PublishTrades();
            return true;
        }
    }
}
