using System;
using UnityEngine;

namespace Haven {
    public sealed partial class Mayor {
        bool tradeDetail;
        EmployerClose reviewIdentity;
        ClosedFirm? closureView;
        PayReview? payQuote;

        void StartReview(){
            var r=sim.Report(firmLot);
            reviewIdentity=EmployerClose.At(firmLot,tiles[firmLot],r);
            tradeDetail=true;payQuote=null;
        }

        void TradeReview(float x,float y,Operations r){
            void Row(int i,string label,string value,Color? tint=null){
                float top=y+55+25*i;
                Txt(R(x,top,136,25),label,13,Muted);
                Txt(R(x+135,top,171,25),value,Fit(value,171,14),tint??White,true,2);
            }
            Txt(R(x,y+13,267,36),firmCard.Name,Fit(firmCard.Name,267,18),White,true);
            Row(0,r.TradingState,Money(r.Capital)+" cash",r.Troubled?Rose:Mint);
            Row(1,"Week · loss streak",Money(r.Weekly)+"  ·  "+r.LossWeeks+" wk");
            Row(2,"Local orders",ShareText(r),ShareTint(r));
            Row(3,"Previous sales",r.RevenueBefore>0?AnnualMoney(r.RevenueBefore):"—");
            Row(4,"Last month",r.LastMonth.Days>0?AnnualMoney(r.LastMonth.Revenue):"—");
            int demand=sim.TradeDemand(firmLot);
            Row(5,"Local demand",demand<0?"Disconnected":demand+"%");
            Row(6,"Today's sales",AnnualMoney(r.Today.Revenue));
            Row(7,"Payroll / rent",Money(r.Payroll/30)+" / "+Money(r.Rent));
            Row(8,"Goods / overhead",Money(r.GoodsBill)+" / "+Money(r.Crew.Positions*Operations.Overhead));
            Row(9,"Today's profit",AnnualMoney(r.Today.Profit),r.Today.Profit<0?Rose:Mint);
            string note=r.CashRisk?"Cash covers ≤ 2 weeks at recent losses":
                r.LosingMarket?"Falling order share and repeated losses":
                r.Today.Missed>0?r.Today.Missed+" orders turned away today":
                r.LastMonth.Revenue<r.RevenueBefore?"Sales fell from the previous month":"No clear sales decline on record";
            Txt(R(x,y+307,306,26),note,Fit(note,306,13),Gold,true);
            Fill(R(x,y+338,306,1),Line);
            if(payQuote.HasValue){
                var q=payQuote.Value;
                Row(12,"Company rate",Signed(q.from)+"%  →  "+Signed(q.to)+"%");
                Row(13,"Monthly payroll",Money(q.payroll)+" → "+Money(q.proposed));
                bool stale=q.day!=wallet.Day||q.revision!=sim.Revision;
                Row(14,"Daily profit estimate",stale?"Expired":AnnualMoney(r.Today.Profit+q.DailySaving));
                Txt(R(x,y+433,306,23),"Same staff and sales · no city payment",13,Muted);
                Txt(R(x,y+456,306,23),"Manual pay stops auto promotions and competitive exits.",11,Gold);
                if(Button(R(x,y+488,146,34),"Cancel"))payQuote=null;
                if(stale){
                    if(Button(R(x+155,y+488,151,34),"Refresh quote")){
                        payQuote=sim.ReviewPay(firmLot,q.to-q.from,out var fresh)?fresh:null;
                    }
                }else if(PrimaryButton(R(x+155,y+488,151,34),"Apply rate")){
                    payQuote=null;
                    Notify(sim.ApplyPayReview(q)?"Company rate updated":"Offer changed. Review pay again.");
                }
            }else{
                Row(12,r.ManualTerms?"Manual pay":"Automatic pay",Signed(r.WagePremium)+"%");
                if(r.Crew.Hired>0&&!RegionActive){
                    Txt(R(x,y+384,306,24),"Preview a five-point change to pay",13,Pearl);
                    void PreviewRate(float left,int change){
                        int rate=r.WagePremium+change;
                        if(rate<CitySim.LowestPay||rate>30)return;
                        if(!Button(R(left,y+416,148,34),"Review "+Signed(rate)+"%"))return;
                        if(sim.ReviewPay(firmLot,change,out var q))payQuote=q;
                        else Notify("Payroll is changing. Try after settlement.");
                    }
                    PreviewRate(x,-5);PreviewRate(x+157,5);
                }else Txt(R(x,y+384,306,24),"No local payroll available to preview",13,Muted);
                if(r.ManualTerms&&HudLink(R(x,y+462,306,28),"Return wage decisions to the firm  ›",Mint))
                    sim.SetAutomaticPay(firmLot);
            }
            if(Button(R(x,y+535,86,36),"‹  Firm")){tradeDetail=false;payQuote=null;}
            if(Button(R(x+92,y+535,103,36),"Health map")){
                tradeMode=1;insightRevision=-1;CardLayer(Layer.Productivity);
            }
            if(Button(R(x+201,y+535,105,36),"History"))OpenWorkHistory(firmLot,false);
        }

        void ClosurePage(float x,float y,ClosedFirm closed){
            // A directory row identifies a particular exit, even after a new lease.
            int lot=closed.Lot;
            var record=wallet.ClosedFirms;
            int index=0;
            while(index<(record?.Length??0)&&(record[index].Lot!=lot||record[index].Day!=closed.Day))index++;
            if(index==(record?.Length??0)){closureView=null;return;}
            closed=record[index];
            Txt(R(x,y+13,265,36),closed.Name,Fit(closed.Name,265,18),White,true);
            string why=closed.Reason==FirmEvent.GaveUp?"Lost to rivals":closed.Reason==FirmEvent.Failed?"Firm failed":"Closed";
            Txt(R(x,y+56,306,26),$"{why} · day {closed.Day} · {closed.Jobs} jobs lost",14,Rose,true);
            var now=sim.Report(lot);
            bool business=Catalog.Business(now.Kind);
            string site=!business?"No trading premises":now.Bankrupt?"To let":"Now "+sim.Business(lot).Name;
            Txt(R(x,y+88,306,25),site,Fit(site,306,14),White,true);
            string wait=closed.Reoccupied>0?$"Next tenant after {closed.Reoccupied-closed.Day} days":
                business&&now.Bankrupt&&now.FailedDay==closed.Day?$"Viewing day {now.ClosedUntil} · {wallet.Day-closed.Day} days vacant":"No next lease recorded";
            Txt(R(x,y+115,306,25),wait,13,Muted);
            Txt(R(x,y+155,306,26),"Former team today",15,Gold,true);
            if(!closed.Tracked)Txt(R(x,y+187,306,28),"No individual record for this closure",13,Muted);
            else{
                var c=sim.TraceCrew(closed);
                Txt(R(x,y+187,306,26),$"{c.employed} employed · {c.back} back at this address",14,White);
                Txt(R(x,y+215,306,26),$"{c.seeking} seeking · {c.inactive} inactive · {c.unknown} unknown",14,Pearl);
            }
            int zone=sim.NeighborhoodOf(lot);
            Txt(R(x,y+261,306,27),"Neighborhood recovery",15,Gold,true);
            Txt(R(x,y+290,306,25),"Day             Filled / posts      Workers     Burdened",12,Muted,true);
            void Sample(int i,int age){
                int day=(closed.Day-1)/30*30+age;
                float top=y+318+i*29;
                Txt(R(x,top,60,26),day.ToString(),13,White,true);
                if(!sim.RecoveryAt(zone,day,out var p)){
                    Txt(R(x+80,top,206,26),day>wallet.Day?"Pending":"Not recorded",13,Muted);return;
                }
                Txt(R(x+74,top,86,26),p.staff+" / "+p.posts,13,White,true);
                Txt(R(x+166,top,60,26),p.work.known?p.work.Employed.ToString():"—",13,Pearl,true,1);
                Txt(R(x+230,top,72,26),p.burdened+" / "+p.households,13,Pearl,true,2);
            }
            Sample(0,0);Sample(1,30);Sample(2,90);Sample(3,360);
            Txt(R(x,y+442,306,25),"Last pre-closure month, then 1, 3 and 12 months",12,Muted);
            Txt(R(x,y+468,306,23),"Workers are counted where they live.",12,Muted);
            if(Button(R(x,y+535,96,36),"‹  Closed"))OpenBusinesses(5);
            if(Button(R(x+103,y+535,96,36),"History")){
                OpenWorkHistory(lot,false);
                if(rewind?.story!=null){
                    int end=rewind.story.FindIndex(p=>p.day>=closed.Day);
                    if(end>=0){rewind.work.end=end;rewind.day=Mathf.Clamp(rewind.story[end].day,rewind.city.First,rewind.city.Last);}
                }
            }
            if(business&&Button(R(x+206,y+535,100,36),"Site today"))ShowBusiness(lot);
        }
    }
}
