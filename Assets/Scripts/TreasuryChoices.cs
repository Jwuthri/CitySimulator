using System;
using UnityEngine;

namespace Haven {
    public sealed partial class CityState {
        // 0.20% per 30-day month. Accumulate reserve-dollar days, retaining
        // fractional interest through withdrawals, month boundaries and saves.
        public long reserveDays;
        internal static int AccrueFund(int balance,ref long days,bool close){
            days+=balance;
            if(!close)return 0;
            int amount=(int)(days/15000);
            days%=15000;
            return amount;
        }
    }

    public sealed partial class Mayor {
        struct CashPath {
            internal long cash,low,income,debt,real,liquid;
            internal int draw,shortfall;
            internal long first,second,third;
        }
        // Quote only settled operating flows and known obligations. Stop
        // short of issuing any new loan when testing a cash shortage.
        static CashPath ProjectCash(CityState s,int net,int months,int monthly,int price=0,int deposit=0,int repay=0){
            long cash=(long)s.Money-price-deposit-repay,reserve=s.Reserve+(long)deposit;
            long carry=s.BalanceRemainder,days=s.reserveDays,debt=s.Debt-repay;
            long daily=(long)net+s.DebtService-monthly;
            var p=new CashPath{low=cash};
            for(int i=1;i<=months*30;i++){
                bool close=(s.Day+i)%30==0;
                carry+=daily;cash+=carry/30;carry%=30;
                int yield=CityState.AccrueFund((int)reserve,ref days,close);
                p.income+=yield;cash+=yield;
                if(close){
                    long principal=(debt*s.RepayPercent+99)/100;
                    cash-=principal+(debt+199)/200;debt-=principal;
                }
                p.low=Math.Min(p.low,cash);
                if(cash<=0&&reserve>0){
                    if(p.draw==0)p.draw=i;
                    long use=Math.Min(1-cash,reserve);cash+=use;reserve-=use;
                }
                if(cash<=0&&p.shortfall==0)p.shortfall=i;
                if(close){
                    if(i<=30)p.first=cash;
                    else if(i<=60)p.second=cash;
                    else if(i<=90)p.third=cash;
                }
            }
            p.cash=cash;p.debt=debt;p.liquid=cash+reserve;
            p.real=(long)Math.Round(p.liquid/Math.Pow(1.0025,months));
            return p;
        }
        bool fundedBalance,showYield;
        StageEstimate? comparedStage;
        // Reprice the other footprint without disturbing the selection, its
        // undo action or the order that the player will actually buy.
        StageEstimate CompareSelection(bool stroke=false){
            var restore=StreetSnapshot();
            int grid=selectedGrid;
            var marks=stroke?new System.Collections.Generic.List<int>(stageStroke):null;
            try{
                bool all=skipped.Count>0;
                if(stroke){
                    if(!includeStroke&&stageStroke.Count>=reviewSites.Count)return new StageEstimate{unavailable=true};
                    MoveTitles(includeStroke);
                    selectedGrid=PlanGrid(rowIndex);
                }else if(all){
                    for(int k=skipped.Count-1;k>=0;k--){
                        var h=skipped[k];
                        if(h.site!=null&&reviewSites.Exists(p=>p.address==h.site.address||p.Overlaps(h.site))||
                           h.site==null&&CheckSite(h.box)!=null)return new StageEstimate{unavailable=true};
                        RestoreTitle(k);
                    }
                }else{
                    int focus=RowId(rowIndex);
                    for(int k=reviewSites.Count-1;k>=0;k--)if(RowId(k)!=focus&&!pinnedLots.Contains(RowId(k))){
                        rowIndex=k;DeferTitle();
                    }
                }
                var result=new StageEstimate{capital=bankPoints.Count*6+(crossing?.Price??0)};
                var cuts=new System.Collections.Generic.HashSet<int>();
                for(int i=0;i<reviewSites.Count;i++){
                    var p=reviewSites[i];var t=reviewTiles[i];
                    if(p!=null){
                        if(tiles[p.address].kind!=Kind.Empty||tiles[p.street].kind!=Kind.Road||
                            ParcelConflict(tiles,ParcelBook.For(tiles),p,allowCut:true)!=null)result.unavailable=true;
                        if(!p.free)foreach(int cell in p.cells)if(cuts.Add(cell)&&earth.grades.TryGetValue(cell,out var g))
                            result.capital+=BendPrice(g);
                    }
                    result.capital+=Catalog.Price(t);result.monthly+=Catalog.FullUpkeep(t);
                }
                WorkOrder order=null;
                if(works.active){
                    order=SurveyWorks();
                    result.unavailable|=order.error!=null;
                    result.capital+=order.price;result.monthly+=order.monthly;
                }
                if(!result.unavailable)result.revenue=ProjectStreet(order);
                return result;
            }finally{
                restore();selectedGrid=grid;
                if(stroke)stageStroke.UnionWith(marks);
            }
        }
        // The same opening cash, debt and service baseline for every option.
        // No speculative tax, sale or loan proceeds in the forecast.
        void PlanBalance(float x,float y){
            if(mixRevision!=sim.Revision){RefreshMix();blockTab=13;}
            var e=EstimateStage(0);
            int repay=Math.Min(CitySim.LoanSize,Math.Min(wallet.Debt,Math.Max(0,wallet.Money)));
            int operating=sim.Stats.Net+wallet.DebtService;
            var other=comparedStage??=CompareSelection();
            int hires=fundedBalance?staffGap:0;
            int included=hires+(fundedBalance&&works.active?orderQuote.extraStaff:0);
            Txt(R(x,y,300,26),"City outlook   ·   Plan "+(alternative?"B":"A"),17,TypeInk,true);
            if(PlannerButton(R(x,y+26,300,24),fundedBalance?"All funded posts · switch to current":"Current crews · switch to funded"))fundedBalance=!fundedBalance;
            void Line(int n,string name,string cost,string net,string cash,bool bad=false){
                float top=y+54+n*26;
                var ink=n==0?SecondaryInk:n==2?AccentInk:TypeInk;
                Txt(R(x,top,85,24),name,13,ink,true);
                Txt(R(x+85,top,64,24),cost,13,ink,true,2);
                Txt(R(x+150,top,67,24),net,13,bad?ErrorInk:ink,true,2);
                Txt(R(x+219,top,81,24),cash,13,ink,true,2);
            }
            void Case(int i,string name,int price,int monthly,int payment=0){
                int debt=wallet.Debt-payment;
                long net=operating-monthly-((long)debt+199)/200-((long)debt*wallet.RepayPercent+99)/100;
                var path=ProjectCash(wallet,sim.Stats.Net,3,monthly,price,0,payment);
                Line(i,name,Dollars(price+payment),Dollars(net),Dollars(path.third),net<0);
            }
            if(PlannerButton(R(x,y+320,143,32),"‹ Two plans")){blockTab=9;return;}
            if(PlannerButton(R(x+149,y+320,151,32),showYield?"Cash outlook":"Tax potential"))showYield=!showYield;
            string comparison=skipped.Count>0?"All lots":"Lot + pins";
            if(showYield){
                void Range(int i,string name,StageEstimate option,StreetYield income){
                    if(option.unavailable){Line(i,name,"—","—","Blocked",true);return;}
                    if(fundedBalance)income.eligible=income.funded;
                    int extra=option.monthly+included-hires;
                    int upper=sim.Stats.Net-hires-extra+income.eligible;
                    Line(i,name,Dollars(extra),"$0–"+income.eligible,Dollars(upper),upper<0);
                    Txt(R(x,y+54+(i+1)*26,300,24),Money(option.capital)+" once · "+income.Gap(extra),12,SecondaryInk);
                }
                Line(0,"Choice","Extra","Tax/mo","Best net");
                Line(1,"Wait","$0","$0",Dollars(sim.Stats.Net-hires),sim.Stats.Net<hires);
                Range(2,"Selection",e,SelectionYield);
                Range(4,comparison,other,other.revenue);
                Txt(R(x,y+216,300,24),"Selection at full occupancy   "+Money(SelectionYield.ceiling)+"/mo",13,TypeInk,true);
                Txt(R(x,y+242,300,72),"Opening estimate uses local demand and jobs.\nBest city net includes debt. Moves may add\nno tax. Cash outlook assumes no gain.",13,SecondaryInk);
                return;
            }
            Line(0,"Choice","Once","Net/mo","3rd close");
            Case(1,"Wait",0,hires);
            if(e.unavailable)Line(2,"Selection","—","—","Blocked",true);
            else Case(2,"Selection",e.capital,e.monthly+included);
            if(other.unavailable)Line(3,comparison,"—","—","Blocked",true);
            else Case(3,comparison,other.capital,other.monthly+included);
            Case(4,"Repay",0,hires,repay);
            var forecast=ProjectCash(wallet,sim.Stats.Net,12,e.monthly+included,e.capital);
            string When(int day)=>day==0?"—":((day+29)/30).ToString();
            Txt(R(x,y+188,300,24),"Plan operations   "+Dollars(operating-e.monthly-included)+"/mo",14,TypeInk,true);
            Txt(R(x,y+214,300,23),$"Interest {Money(wallet.Interest)}   ·   Principal {Money(wallet.Principal)}",13,SecondaryInk);
            Txt(R(x,y+240,300,24),$"First month of 12   ·   Reserve {When(forecast.draw)}   Credit {When(forecast.shortfall)}",13,SecondaryInk);
            Txt(R(x,y+268,300,46),$"Closes   {Dollars(forecast.first)} · {Dollars(forecast.second)} · {Dollars(forecast.third)}\nProperty and transaction receipts excluded.",13,SecondaryInk);
        }
        int fundCase;
        void CompareCash(float x,float y,int extra){
            int pay=Math.Min(CitySim.LoanSize,Math.Min(wallet.Debt,Math.Max(0,wallet.Money)));
            int save=Math.Min(int.MaxValue-wallet.Reserve,Math.Min(CitySim.LoanSize,Math.Max(0,wallet.Money-1)));
            for(int k=0;k<3;k++){
                int sum=k==1?save:pay;
                if(LotTab(R(x+k*103,y+208,99,32),k==0?"Keep":k==1?"Save":"Repay",fundCase==k))fundCase=k;
            }
            var a=ProjectCash(wallet,sim.Stats.Net,outlookMonths,extra,0,fundCase==1?save:0,fundCase==2?pay:0);
            void Entry(int at,string key,string value,Color color){
                Txt(R(x,y+at,186,23),key,13,Pearl);
                Txt(R(x+154,y+at,148,23),value,14,color,true,2);
            }
            Entry(249,"Before debt / mo",Dollars(sim.Stats.Net+wallet.DebtService-extra),White);
            Entry(273,fundCase==0?"No transfer":fundCase==1?"Deposit now":"Repay now",Dollars(fundCase==0?0:fundCase==1?save:pay),Gold);
            Entry(298,"Cash at end",Dollars(a.cash),a.cash<0?Rose:Mint);
            Entry(323,"Lowest before draws",Dollars(a.low),a.low<=0?Rose:White);
            Entry(348,"Debt left",Dollars(a.debt),White);
            Entry(373,"Reserve earnings",Dollars(a.income),Mint);
            Entry(398,"Cash and reserve",Dollars(a.liquid),White);
            Entry(423,"In today’s prices",Dollars(a.real),Mint);
            string risk=a.draw>0?"Draw day +"+a.draw:"No draw";
            Txt(R(x,y+447,310,25),risk+(a.shortfall>0?"   ·   Credit needed +"+a.shortfall:"   ·   No new credit needed"),14,a.shortfall>0?Gold:Mint,true);
            Txt(R(x,y+473,308,22),"0.20% fund yield per month, paid monthly.",13,Pearl);
            Txt(R(x,y+495,308,22),"Works prices +0.25%/mo in this estimate.",13,Pearl);
            Txt(R(x,y+517,308,22),"Steady operations. No sales or new loans.",13,Pearl);
        }
    }
}
