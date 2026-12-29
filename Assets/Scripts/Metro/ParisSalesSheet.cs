using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool salesOpen,showBids;
        void OfferBook(float x,float y,ParisDeal d){
            Txt(R(x,y,306,25),ParisShort(d.seller<0?ParisRegion.Firm(d.seller):FamilyName(d.seller),30),17,White,true);
            Txt(R(x,y+29,306,24),"Ask "+Money(d.ask)+"   ·   Value "+Money(d.appraisal),14,Gold,true);
            Txt(R(x,y+61,306,21),"Buyer                      Initial       Counter          Final",12,Muted);
            for(int i=0;i<d.Count;i++){
                var b=d.At(i);float at=y+85+i*35;
                bool won=b.buyer==d.accepted.buyer;
                if(won)Fill(R(x,at,306,32),Soft,6);
                var ink=won?Mint:Pearl;
                Txt(R(x+4,at,89,32),ParisShort(FamilyName(b.buyer),11),12,ink,won);
                Txt(R(x+92,at,65,32),Money(b.opening),12,ink,false,2);
                Txt(R(x+161,at,68,32),b.counter>0?Money(b.counter):"—",12,ink,false,2);
                Txt(R(x+232,at,70,32),Money(b.final),12,ink,won,2);
                if(R(x,at,306,32).Contains(mouseUI))tip=FamilyName(b.buyer)+(won?"  ·  Accepted":"  ·  Outbid");
            }
            Txt(R(x,y+265,306,24),"Accepted   ·   "+ParisShort(FamilyName(d.accepted.buyer),22),14,Mint,true);
            if(d.seller<0){
                var owner=sim.Region.Account(d.seller);
                var (empty,rented)=sim.Region.Portfolio(d.seller);
                Txt(R(x,y+137,306,23),$"{empty:N0} vacant   ·   {rented:N0} rented",13,Muted);
                Txt(R(x,y+165,306,23),$"{owner.unitsSold:N0} units sold   ·   ${owner.proceeds:N0} net",13,Pearl);
            }
        }
        int saleOffset;
        void SalesSheet(float x,float y){
            var trades=wallet.ParisTrades;
            int count=trades?.Length??0;
            Txt(R(x,y,306,27),"Greater Paris sales",18,White,true);
            Txt(R(x,y+32,306,24),$"{wallet.ParisWeeklyResales:N0} resales  /  {wallet.ParisWeeklyBuyers:N0} purchases last week",13,Mint);
            if(count==0){
                Txt(R(x,y+79,300,80),"Completed sales will appear here.",14,Muted);
                return;
            }
            saleOffset=Mathf.Clamp(saleOffset,0,count-1);
            var t=trades[count-1-saleOffset];
            if(showBids&&t.deal.Count>0){
                OfferBook(x,y+76,t.deal);
                if(Button(R(x,y+386,306,34),"Back to closing"))showBids=false;
                return;
            }
            Fill(R(x,y+76,306,74),Soft,9);
            Txt(R(x+12,y+82,282,24),ParisShort(sim.Region.AddressLabel(t.address),32),15,White,true);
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
            int heat=sim.Region.Pressure(t.address);
            Txt(R(x,y+350,306,23),$"Current local price pressure   {heat:+#;-#;0} pts",14,heat>0?Gold:Mint);
            if(t.deal.Count>0&&Button(R(x,y+386,306,34),"Ask "+Money(t.deal.ask)+"   ·   Offers ("+t.deal.Count+")  ›"))showBids=true;
            if(saleOffset<count-1&&Button(R(x,y+442,94,35),"‹ Older"))saleOffset++;
            Txt(R(x+95,y+442,116,35),$"{saleOffset+1} / {count}",14,White,true,1);
            if(saleOffset>0&&Button(R(x+212,y+442,94,35),"Newer ›"))saleOffset--;
        }
    }
}
