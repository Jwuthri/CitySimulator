using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool salesOpen;
        int saleOffset;
        void SalesSheet(float x,float y){
            var trades=wallet.ParisTrades;
            int count=trades?.Length??0;
            Txt(R(x,y,306,27),"Greater Paris resales",18,White,true);
            Txt(R(x,y+32,306,24),$"{wallet.ParisWeeklyResales:N0} resales  /  {wallet.ParisWeeklyBuyers:N0} purchases last week",13,Mint);
            if(count==0){
                Txt(R(x,y+79,300,80),"No resales yet. Sales appear here when\na tenant buys a moving owner’s home.",14,Muted);
                return;
            }
            saleOffset=Mathf.Clamp(saleOffset,0,count-1);
            var t=trades[count-1-saleOffset];
            Fill(R(x,y+76,306,74),Soft,9);
            Txt(R(x+12,y+82,282,24),ParisShort(sim.Region.AddressLabel(t.address),32),15,White,true);
            Txt(R(x+12,y+112,282,24),$"Day {t.day+1}   ·   {Money(t.price)}",16,Mint,true);
            void Contact(float top,string role,int id){
                Txt(R(x,top,62,34),role,14,Muted);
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
            Txt(R(x,y+381,306,43),"More buyers push prices up.\nMore vacancies bring them down.",13,Muted);
            if(saleOffset<count-1&&Button(R(x,y+442,94,35),"‹ Older"))saleOffset++;
            Txt(R(x+95,y+442,116,35),$"{saleOffset+1} / {count}",14,White,true,1);
            if(saleOffset>0&&Button(R(x+212,y+442,94,35),"Newer ›"))saleOffset--;
        }
    }
}
