using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        int moveProfile;
        bool moveEveryone,moveBids,viewPurchase;
        string moveReason;
        ParisRegion.MoveChoice parisChoice;
        void ParisMoveMenu(int id,bool everyone=false){
            moveBids=viewPurchase=false;SetSpeed(0);moveProfile=id;moveEveryone=everyone;
            parisChoice=default;moveReason=null;
        }
        void ParisMoveOptions(float x,float y,int id){
            var g=sim.Homes;bool paris=sim.Region!=null;
            if(!g.Person(id,out _,out var h)){moveProfile=0;return;}
            int partner=g.Apart(id);
            const float w=306;
            Txt(R(x,y,w,26),"Move home",18,White,true);
            Txt(R(x,y+26,w,22),ParisShort("From "+g.AddressLabel(g.Residence(id)),37),13,Muted);
            if(Button(R(x,y+55,148,32),"Just me",!moveEveryone))ParisMoveMenu(id);
            if(Button(R(x+156,y+55,150,32),$"Household  ·  {h.Members}",moveEveryone))ParisMoveMenu(id,true);
            void Search(bool central,bool buy,int adjustment=0){
                if(moveEveryone)g.HouseholdOffer(id,central,buy,out parisChoice,out moveReason,adjustment);
                else g.Offer(id,false,central,out parisChoice,out moveReason);
            }
            if(moveBids&&parisChoice.id==id){
                var m=parisChoice;
                bool both=m.Buy&&m.oldPrice>0;
                if(both){
                    if(Button(R(x,y+51,148,32),"Selling",!viewPurchase))viewPurchase=false;
                    if(Button(R(x+156,y+51,150,32),"Buying",viewPurchase))viewPurchase=true;
                }
                bool selling=m.oldPrice>0&&!viewPurchase;
                OfferBook(x,y+90,selling?m.listing:ParisRegion.Unpriced(m.purchase));
                if(selling&&m.Whole){
                    void Adjust(int change){
                        var old=parisChoice;
                        Search(m.to<0,m.Buy,Mathf.Clamp(m.adjustment+change,-9,9));
                        if(parisChoice.id==0){parisChoice=old;Notify("No agreement. Previous offer retained.");}
                    }
                    if(Button(R(x,y+380,148,28),"Lower ask  3%"))Adjust(-3);
                    if(Button(R(x+156,y+380,150,28),"Raise ask  3%"))Adjust(3);
                }
                if(Button(R(x,y+415,w,32),"Back to move"))moveBids=false;
                return;
            }
            bool rent=parisChoice.id!=0&&!parisChoice.Together&&!parisChoice.Buy;
            if(!paris){
                if(Button(R(x,y+94,moveEveryone?148:w,32),"Rent a home",rent))Search(true,false);
                if(moveEveryone&&Button(R(x+156,y+94,150,32),"Buy a home",parisChoice.Buy))Search(true,true);
            }
            if(paris&&Button(R(x,y+94,148,32),"Rent in Paris",rent&&parisChoice.to<0))Search(true,false);
            if(paris&&Button(R(x+156,y+94,150,32),"Rent in suburbs",rent&&parisChoice.to>0))Search(false,false);
            if(moveEveryone&&paris){
                if(Button(R(x,y+132,148,32),"Buy in Paris",parisChoice.Buy&&parisChoice.to<0))Search(true,true);
                if(Button(R(x+156,y+132,150,32),"Buy in suburbs",parisChoice.Buy&&parisChoice.to>0))Search(false,true);
            }else if(!moveEveryone&&partner!=0&&Button(R(x,y+132,w,32),ParisShort("Join "+FamilyName(partner),32),parisChoice.Together)){
                g.Offer(id,true,false,out parisChoice,out moveReason);
            }
            if(parisChoice.id==id){
                var choice=parisChoice;
                int extra=choice.settled.ExtraUnits;
                string where=extra==0?ParisShort(g.AddressLabel(choice.to),33):
                    ParisShort(g.AddressLabel(choice.to),21)+"  ·  "+(extra+1)+" units";
                Txt(R(x,y+172,w,24),where,15,Mint,true);
                float row=y+197;
                void Cost(string label,int amount){
                    Txt(R(x,row,198,20),label,13,Pearl);
                    Txt(R(x+192,row,114,20),Money(amount),13,amount<0?Rose:White,true,2);
                    row+=18;
                }
                if(choice.Whole){
                    var account=choice.settled;
                    if(choice.oldPrice>0){
                        Cost("Est. net after loan and fee",choice.sale);
                        if(R(x,row-21,w,21).Contains(mouseUI))
                            tip=Money(choice.oldPrice)+" sale   ·   "+Money(choice.oldDebt)+" loan payoff";
                    }
                    Cost(choice.paid>0?"Move and overdue bills":"Moving cost",-choice.fee-choice.paid);
                    if(account.Arrears>0)Cost("Bills carried",account.Arrears);
                    if(choice.Buy){
                        Cost("Estimated purchase",account.Price);
                        Cost("Down payment  ·  "+Mathf.RoundToInt(100f*account.DownPayment/Mathf.Max(1,account.Price))+"%",-account.DownPayment);
                        Cost("Loan and upkeep / mo",account.Mortgage+account.Price/720);
                    }else Cost("Rent / mo",choice.rent);
                    Cost("Projected savings",account.Savings);
                    string travel=account.Workers==0?"No commute":$"{choice.commute} min avg. commute";
                    Txt(R(x,y+306,w,20),travel+(choice.school?"  ·  School nearby":"  ·  No school nearby"),13,Pearl);
                    string detail=$"{choice.compared} homes compared  ·  {account.Workers} jobs kept";
                    if(choice.oldPrice>0||choice.Buy){
                        var d=choice.oldPrice>0?choice.listing:choice.purchase;
                        if(Button(R(x,y+327,w,23),"Ask "+Money(d.ask)+"   ·   Review terms  ›")){
                            moveBids=true;viewPurchase=choice.oldPrice==0;
                        }
                    }else Txt(R(x,y+328,w,20),ParisShort(detail,37),13,Mint,true);
                }else{
                    Cost("Savings share",choice.share);
                    if(choice.oldPrice>0)Cost("Est. net after loan and fee",choice.sale);
                    Cost("Moving cost",-choice.fee);
                    Cost("Arrears carried",choice.arrears);
                    if(!choice.Together)Cost("Monthly rent",choice.rent);
                    else Txt(R(x,row,w,22),"Share the existing household account",13,Muted);
                    if(choice.oldPrice>0)Txt(R(x,y+297,w,22),"Asking "+Money(choice.listing.ask),13,Mint);
                    Txt(R(x,y+323,w,22),choice.work==0?"No current employer":choice.trip>=0?"Same employer  ·  Rail commute":"Same employer  ·  Local commute",14,Mint,true);
                }
                string action=choice.Together?"Move in together":choice.Buy?"Buy and move":"Sign lease and move";
                bool pending=choice.oldPrice>0||choice.Buy;
                if(pending)action=choice.oldPrice>0?"List home for sale":"Submit offer";
                if(PrimaryButton(R(x,y+354,w,36),action)){
                    if(!g.Relocate(choice)){parisChoice=default;moveReason="The offer has changed. Please search again.";return;}
                    moveProfile=0;following=false;
                    Close();StopTour();InvalidateDailyRoutes();traffic.Refresh();view.Changed();RefreshMap();
                    if(pending){
                        Open(Panel.Housing);salesOpen=showListings=true;listingGroup=3;bidPage=0;showLinked=false;trackedListing=id;
                        Notify("Listed. Resume time to receive offers.");return;
                    }
                    OpenConnection(id,true);Notify("Moved to "+g.AddressLabel(choice.to));return;
                }
            }else{
                Txt(R(x,y+177,w,69),moveReason??(moveEveryone?
                    "Everyone on this account moves together. The new home must fit the household and every worker’s commute.":
                    "Choose a rental or join a partner. Use Household to move everyone or buy a home."),14,moveReason==null?Pearl:Gold);
                Txt(R(x,y+249,w,73),moveEveryone?
                    "Selling pays off the old loan after a 3% fee. Down payments depend on credit history. Loan payments and upkeep must fit 40% of net income.":
                    "Savings and bills are split by household size. The mortgage stays with anyone remaining at home.",13,Muted);
                Txt(R(x,y+332,w,23),$"{wallet.ParisLastWeek:N0} moves last week",14,Mint,true);
                Txt(R(x,y+358,w,23),$"{wallet.ParisPurchases:N0} purchases   ·   {wallet.ParisSales:N0} sales on moves",13,Muted);
            }
            if(Button(R(x,y+405,w,34),"Back to family"))moveProfile=0;
        }
    }
}
