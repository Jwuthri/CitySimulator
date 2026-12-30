using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool salesOpen,showBids,showListings=true,showLinked;
        int listingIndex,trackedListing;
        long trackedAddress;
        int listingGroup,bidPage;
        readonly System.Collections.Generic.List<int> matchesForSale=new();
        void LiveListings(float x,float y){
            var list=wallet.ParisListings;
            void Filter(int group,float offset,float width,string text){
                if(!Button(R(x+offset,y+37,width,29),text,listingGroup==group))return;
                listingGroup=group;listingIndex=trackedListing=bidPage=0;trackedAddress=0;showLinked=false;
            }
            Filter(0,0,47,"All");Filter(1,50,78,"Reduced");Filter(2,131,95,"Agreed");Filter(3,229,77,"Mine");
            matchesForSale.Clear();
            int tracked=-1;
            for(int i=0;i<(list?.Length??0);i++){
                ref var item=ref list[i];
                bool cut=item.sale.ask<item.sale.initialAsk||item.purchase.ask<item.purchase.initialAsk;
                if(listingGroup==1&&(!cut||item.closingDay>0)||listingGroup==2&&item.closingDay==0||
                   listingGroup==3&&!item.manual)continue;
                if(trackedListing!=0?item.id==trackedListing:trackedAddress!=0&&item.to==trackedAddress)
                    tracked=matchesForSale.Count;
                matchesForSale.Add(i);
            }
            int count=matchesForSale.Count;
            if(count==0){
                Txt(R(x,y+90,306,60),listingGroup==3?"Start a listing from Move home.":"No matching listings today.",14,Muted);
                return;
            }
            if(tracked>=0)listingIndex=tracked;
            else if(trackedListing!=0||trackedAddress!=0){
                Txt(R(x,y+86,306,90),"This home left the current list.\nSee Closed for completed sales.",14,Pearl);
                if(Button(R(x,y+180,306,36),"Show available listings")){trackedListing=listingIndex=bidPage=0;trackedAddress=0;}
                return;
            }
            listingIndex=Mathf.Clamp(listingIndex,0,count-1);
            var a=list[matchesForSale[listingIndex]];trackedListing=a.id;trackedAddress=a.to;
            bool both=a.sale.seller!=0&&a.purchase.seller!=0;
            bool buy=a.sale.seller==0||both&&showLinked;
            var d=buy?a.purchase:a.sale;
            int age=wallet.Day-a.start;
            string stage=age==0?"Listed":age==1?"Opening bids":age==2?"Counters":"Final bids";
            Txt(R(x,y+73,306,23),ParisShort(sim.Homes.FlatLabel(buy?a.ToFlat:a.FromFlat),32)+"  ›",15,White,true);
            if(Action(R(x,y+73,306,23),"Open this home’s record")){OpenFlat(buy?a.ToFlat:a.FromFlat);return;}
            string status=a.closingDay>0?$"Financing   ·   Closing day {a.closingDay+1}   ·   {a.closingDay-wallet.Day}d left":
                $"{stage}   ·   {wallet.Day-a.opened}d listed   ·   {a.viewings} viewings";
            Txt(R(x,y+96,305,22),status,13,Mint);
            OfferBook(x,y+120,d,true);
            if(both&&Button(R(x,y+413,306,29),buy?"View linked sale  ›":"View linked purchase  ›")){showLinked=!showLinked;bidPage=0;}
            if(listingIndex>0&&Button(R(x,y+449,87,32),"‹ Prev")){listingIndex--;trackedListing=bidPage=0;trackedAddress=0;showLinked=false;}
            Txt(R(x+88,y+449,130,32),$"{listingIndex+1:N0} / {count:N0}",14,White,true,1);
            if(listingIndex<count-1&&Button(R(x+219,y+449,87,32),"Next ›")){listingIndex++;trackedListing=bidPage=0;trackedAddress=0;showLinked=false;}
        }
        void OfferBook(float x,float y,ParisDeal d,bool live=false,int closedDay=0){
            Txt(R(x,y,306,25),ParisShort(d.seller<0?ParisRegion.Firm(d.seller):FamilyName(d.seller),30),17,White,true);
            Txt(R(x,y+29,306,24),"Ask "+Money(d.ask)+"   ·   Value "+Money(d.appraisal),14,Gold,true);
            if(live&&d.initialAsk>d.ask)Txt(R(x,y+51,306,17),"Reduced from "+Money(d.initialAsk),12,Mint);
            Txt(R(x,y+68,306,17),"Buyer                      Initial       Counter          Final",12,Muted);
            int pages=Mathf.Max(1,(d.Count+4)/5);
            bidPage=Mathf.Clamp(bidPage,0,pages-1);
            if(pages>1&&Button(R(x+217,y,89,24),$"{bidPage+1} / {pages}  ›"))bidPage=(bidPage+1)%pages;
            for(int i=5*bidPage;i<Mathf.Min(d.Count,5*bidPage+5);i++){
                var b=d.At(i);float at=y+85+(i%5)*35;
                bool won=b.buyer==d.accepted.buyer;
                if(won)Fill(R(x,at,306,32),Soft,6);
                int comparisonDay=d.agreedDay>0?d.agreedDay:live?wallet.Day:closedDay;
                bool expired=b.expires>0&&comparisonDay>b.expires;
                var ink=expired?Muted:won?Mint:Pearl;
                var name=FamilyName(b.buyer);
                int space=name.IndexOf(' '),last=name.LastIndexOf(' ');
                if(last>space&&space>0)name=name.Substring(0,space)+name.Substring(last);
                Txt(R(x+4,at,89,32),ParisShort(name,12),12,ink,won);
                Txt(R(x+92,at,65,32),Money(b.opening),12,ink,false,2);
                Txt(R(x+161,at,68,32),b.counter>0?Money(b.counter):"—",12,ink,false,2);
                Txt(R(x+232,at,70,32),expired?"Expired":b.withdrawn?"Withdrew":b.final>0?Money(b.final):"—",12,ink,won,2);
                if(live&&d.agreedDay==0&&!expired)Txt(R(x+4,at+21,290,14),$"Valid through day {b.expires+1}",10,Muted);
                if(R(x,at,306,32).Contains(mouseUI))tip=FamilyName(b.buyer)+"  #"+b.buyer+(expired?"  ·  Expired":won?"  ·  Accepted":"");
            }
            if(live&&d.agreedDay>0){
                Txt(R(x,y+265,306,24),ParisShort(FamilyName(d.accepted.buyer),20)+"   ·   "+Money(d.accepted.final),14,Mint,true);
            }else if(live){
                if(d.Count==0)Txt(R(x,y+113,306,55),"Waiting for qualified buyers",14,Pearl);
                Txt(R(x,y+268,306,22),$"{wallet.ParisExpiredBids:N0} expired bids   ·   {wallet.ParisCuts:N0} cuts citywide",12,Muted);
            }else if(d.accepted.buyer>0)Txt(R(x,y+265,306,24),"Accepted   ·   "+ParisShort(FamilyName(d.accepted.buyer),22),14,Mint,true);
            else Txt(R(x,y+101,306,58),"Bidding opens the day after listing.\nReview takes four days per round.",14,Pearl);
            if(d.seller<0){
                var owner=sim.Homes.Account(d.seller);
                var (empty,rented)=sim.Homes.Portfolio(d.seller);
                if(d.Count<=1)Txt(R(x,y+179,306,23),$"{empty:N0} vacant   ·   {rented:N0} rented",13,Muted);
                if(d.Count>1&&!live)Txt(R(x,y+286,306,20),$"{empty:N0} vacant   ·   {rented:N0} rented   ·   {owner.unitsSold:N0} sold",12,Muted);
                if(d.Count<=1)Txt(R(x,y+206,306,23),$"{owner.unitsSold:N0} units sold   ·   ${owner.proceeds:N0} net",13,Pearl);
            }
        }
        int saleOffset;
        void SalesSheet(float x,float y){
            var trades=wallet.ParisTrades;
            int count=trades?.Length??0;
            if(Button(R(x,y,148,32),"Listings",showListings))showListings=true;
            if(Button(R(x+158,y,148,32),"Closed",!showListings)){showListings=false;showBids=false;}
            if(showListings){LiveListings(x,y);return;}
            Txt(R(x,y+39,306,24),$"{wallet.ParisWeeklyResales:N0} resales  /  {wallet.ParisWeeklyBuyers:N0} purchases last week",13,Mint);
            if(count==0){
                Txt(R(x,y+79,300,80),"Completed sales will appear here.",14,Muted);
                return;
            }
            saleOffset=Mathf.Clamp(saleOffset,0,count-1);
            var t=trades[count-1-saleOffset];
            if(showBids&&t.deal.Count>0){
                OfferBook(x,y+76,t.deal,false,t.day);
                if(Button(R(x,y+386,306,34),"Back to closing"))showBids=false;
                return;
            }
            Fill(R(x,y+76,306,74),Soft,9);
            Txt(R(x+12,y+82,282,24),ParisShort(sim.Homes.FlatLabel(Flat.Key(t.address,Mathf.Max(0,t.unit-1))),32)+"  ›",15,White,true);
            if(Action(R(x+12,y+82,282,24),"Open this home’s record")){OpenFlat(Flat.Key(t.address,Mathf.Max(0,t.unit-1)));return;}
            Txt(R(x+12,y+112,282,24),$"Day {t.day+1}   ·   {Money(t.price)}",16,Mint,true);
            void Contact(float top,string role,int id){
                Txt(R(x,top,62,34),role,14,Muted);
                if(id<0){
                    if(Button(R(x+66,top,240,34),ParisRegion.Firm(id)+"  ›"))showBids=true;
                    return;
                }
                if(Button(R(x+66,top,240,34),ParisShort(FamilyName(id),25)+"  ›")){
                    salesOpen=false;OpenConnection(id,true);
                }
            }
            Contact(y+167,"Seller",t.seller);Contact(y+208,"Buyer",t.buyer);
            void Amount(int n,string label,int cash){
                Txt(R(x,y+258+27*n,174,24),label,14,Muted);
                Txt(R(x+162,y+258+27*n,144,24),Money(cash),14,n==2?Mint:White,true,2);
            }
            Amount(0,"Loan repaid",t.loan);Amount(1,"Selling costs",t.fees);
            Amount(2,"Net to seller",t.price-t.loan-t.fees);
            int heat=sim.Homes.Pressure(t.address);
            string delay=t.deal.agreedDay>0?$"Closed in {t.day-t.deal.agreedDay}d   ·   ":"";
            Txt(R(x,y+350,306,23),$"{delay}Local pressure   {heat:+#;-#;0} pts",14,heat>0?Gold:Mint);
            if(t.deal.Count>0&&Button(R(x,y+386,306,34),"Ask "+Money(t.deal.ask)+"   ·   Offers ("+t.deal.Count+")  ›"))showBids=true;
            if(saleOffset<count-1&&Button(R(x,y+442,94,35),"‹ Older")){saleOffset++;bidPage=0;}
            Txt(R(x+95,y+442,116,35),$"{saleOffset+1} / {count}",14,White,true,1);
            if(saleOffset>0&&Button(R(x+212,y+442,94,35),"Newer ›")){saleOffset--;bidPage=0;}
        }
    }
}
