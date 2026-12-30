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
            }
            p.cash=cash;p.debt=debt;p.liquid=cash+reserve;
            p.real=(long)Math.Round(p.liquid/Math.Pow(1.0025,months));
            return p;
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
