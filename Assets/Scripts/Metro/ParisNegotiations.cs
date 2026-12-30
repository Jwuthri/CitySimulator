using System;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisBid {
        public int buyer,opening,counter,final,limit,expires,household,score;
        public long origin;
        public bool withdrawn;
    }
    [Serializable] public struct ParisDeal {
        public int seller,appraisal,ask,reserve,initialAsk,minimum,agreedDay,repairs;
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
    internal partial class HousingMarket
    {
        // Household deeds override the freeholder of the building. Vacancies
        // and leases retain the same owner across roster changes and reloads.
        static readonly string[] paris={"Seine Habitat","Lilas Immobilier","Montsouris Logis",
            "Avenir Foncier","Belleville Habitat","Marne Résidences","Rive Gauche Logis","Ourcq Patrimoine"};
        static readonly string[] local={"Harborview Homes","Linden Residential","Beacon Estates",
            "Crescent Property","Old Town Lettings","Riverside Residences","Westbank Living","Millstone Property"};
        internal static int Freeholder(long address)=>-1-(int)(Geo.Hash((uint)(address^(address>>32)))%HousingBook.Companies);
        internal static bool French;
        internal static string Firm(int seller)=>seller<-HousingBook.Companies?HousingBook.Name(seller):(French?paris:local)[-1-seller];
        internal ParisLandlord Account(int seller){
            var o=Book.Org(seller);
            return new ParisLandlord{proceeds=o.proceeds,sales=o.sales,unitsSold=o.unitsSold};
        }
        readonly int[] vacancies=new int[HousingBook.OrgCount],leased=new int[HousingBook.OrgCount];
        internal (int vacant,int rented) Portfolio(int seller){
            ListHomes();
            return (vacancies[-1-seller],leased[-1-seller]);
        }
        ParisDeal VacancyListing(Listing v,int units){
            int debt=0;
            for(int k=0;k<units;k++)if(Book.titles.TryGetValue(v.Key+k,out var t))debt+=t.debt;
            return ListProperty(v.key,v.owner,v.Price(units),(int)(((long)debt*100+96)/97));
        }
        // The first flat a visitor could buy in this building, if any.
        internal bool Sample(long key,out ParisDeal deal,out long flat){
            ListHomes();
            for(int u=0;u<Units(key);u++)
                if(forRent.TryGetValue(Flat.Key(key,u),out var v)){deal=VacancyListing(v,1);flat=v.Key;return true;}
            deal=default;flat=0;return false;
        }
        internal static int Percent(int price,int pct)=>(int)(((long)price*pct+5000)/10000)*100;
        ParisDeal ListProperty(long key,int seller,int price,int minimum=0,int adjustment=0){
            uint seed=Geo.Hash((uint)seller);
            int heat=Pressure(key);
            int urgency=0;
            if(seller<0){
                var (empty,rented)=Portfolio(seller);
                urgency=Min(4,empty*10/Max(1,empty+rented));
                if(HousingBook.IsBank(seller)||seller==HousingBook.Estate)urgency+=4;
            }else if(Person(seller,out _,out var owner)){
                // Overdue bills make a seller take less. Others hold out.
                urgency=owner.Missed>0||owner.Arrears>0?5:owner.Balance<0?3:(int)((seed>>16)%4)-1;
            }
            int markup=2+(int)(seed%6)+heat/3-urgency+adjustment;
            int ask=Max(minimum,Percent(price,100+markup));
            int floor=Max(minimum,ask-Percent(price,6+(int)((seed>>8)%5)));
            return new ParisDeal{seller=seller,ask=ask,initialAsk=ask,minimum=minimum,reserve=floor,appraisal=price};
        }
        ParisBid Bid(ParisDeal listing,long key,int id,Household budget,int preference){
            uint seed=Geo.Hash((uint)id^(uint)key);
            int value=Percent(listing.appraisal,100+(int)(seed%9)+Pressure(key)/4+Clamp(preference,-5,4));
            int limit=Book.MaxPrice(budget,value);
            int start=Min(limit,Min(listing.ask,Percent(listing.appraisal,93+(int)((seed>>8)%10)+Pressure(key)/4)));
            return new ParisBid{buyer=id,opening=start,final=limit};
        }
        // This is a borrowing estimate. Only the daily market can accept a bid.
        ParisDeal DirectDeal(Listing v,int units,int id,Household budget){
            var d=VacancyListing(v,units);
            var b=Bid(d,v.key,id,budget,0);
            if(b.final>=d.reserve){
                b.final=Min(b.final,d.ask);
                d.accepted=b;
            }
            return d;
        }
        // Terms for a tenant who wants to buy the flat they already rent.
        internal ParisDeal DirectDeal(int id,Household h){
            int owner=h.Unit>0?Book.Landlord(Flat.Key(Residence(id),h.Unit-1)):0;
            if(owner==0||owner==HousingBook.Authority&&!Book.Policy.rightToBuy||h.Owner)return default;
            var v=new Listing{key=Residence(id),unit=h.Unit-1,run=1+h.ExtraUnits,owner=owner,agreed=h.Price};
            h.Savings+=h.Deposit;h.FirstHome=true;
            return DirectDeal(v,1+h.ExtraUnits,id,h);
        }
        internal void PayFreeholder(ParisDeal deal,long key,Household buyer,int day){
            int price=deal.accepted.final;
            int fees=price-(int)((long)price*97/100);
            long flat=Flat.Key(key,buyer.Unit-1);
            int debt=0;
            for(int k=0;k<=buyer.ExtraUnits;k++)if(Book.titles.TryGetValue(flat+k,out var t)&&t.debt>0){
                Book.Discharge(t.loan,t.debt);debt+=t.debt;
            }
            Book.Grant(key,buyer.Grant);
            int net=Book.Transfer(flat,1+buyer.ExtraUnits,deal.seller,deal.accepted.buyer,price,buyer,
                debt,0,fees,day,DeedKind.Sale,true,true);
            if(deal.seller>0)Book.Credit(deal.seller,net);
            closings.Add(new ParisTrade{day=day,seller=deal.seller,buyer=deal.accepted.buyer,down=price-buyer.Debt,
                price=price,address=key,unit=buyer.Unit,loan=debt,fees=fees,deal=deal});
        }
        // Many tenants buy the flat they already live in. About one landlord in
        // three would sell this year, and any who is behind on bills.
        bool BuyOwn(int id,Household h,MoveRound round,int day,System.Collections.Generic.List<ParisListing> active){
            long key=Residence(id),flat=Flat.Key(key,h.Unit-1);
            if(h.Unit==0||h.Homeless||h.Arrears>0||Book.Kept(key)||!Person(id,out var c,out _)||c.Age<18||round.used.Contains(flat)||BusyFlat(flat))return false;
            int owner=Book.Landlord(flat);
            bool pressed=owner>0&&Person(owner,out _,out var landlord)&&landlord.Arrears>0;
            if(!pressed&&Geo.Hash(Flat.Hash(flat)^(uint)(day/360))%3!=0)return false;
            var d=DirectDeal(id,h);
            if(d.accepted.final==0)return false;
            var test=h;test.Savings+=h.Deposit;test.FirstHome=true;
            if(!Book.Finance(ref test,d.accepted.final,d.appraisal))return false;
            active.Add(new ParisListing{from=key,to=key,fromUnit=h.Unit,toUnit=h.Unit,id=id,lease=true,
                motive=(byte)MoveMotive.FirstHome,members=h.Members,extra=h.ExtraUnits,units=h.ExtraUnits+1,opened=day,start=day,purchase=Unpriced(d)});
            round.used.Add(flat);
            return true;
        }
        internal bool BuyLease(long key,int id,ref Household h,out string message){
            var d=DirectDeal(id,h);
            if(d.accepted.final==0){message="The landlord declined your offer";return false;}
            if(h.Owner||h.Homeless||h.Arrears>0||Book.Kept(key)||BusyFlat(Flat.Key(key,h.Unit-1))){
                message="Home unavailable or already in negotiation";return false;
            }
            var pending=new ParisListing{from=key,to=key,fromUnit=h.Unit,toUnit=h.Unit,id=id,lease=true,manual=true,
                motive=(byte)MoveMotive.FirstHome,
                units=h.ExtraUnits+1,opened=Today,start=Today,purchase=Unpriced(d)};
            AddPending(pending);
            message="Offer submitted. Follow it in Housing → Sales.";return true;
        }
    }
}
