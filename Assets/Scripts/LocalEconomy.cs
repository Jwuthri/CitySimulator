using System;
using static System.Math;

namespace Haven
{
    // Close the month against observed values. Move the new quote into the
    // operating snapshot on the next morning so a reload cannot reprice a day.
    [Serializable] public struct LocalEconomy
    {
        public int phase,orders,premium,priorJobs,priorIncome,priorRent,priorPopulation;
        public int unemployment,vacancy,burden,jobGrowth,purchasingPower,credit,pressure,heat;
        public int sampled,applied,activeOrders,activePremium;
        internal int Orders=>orders==0?100:orders;
        internal string Label=>phase switch{1=>"Speculative boom",2=>"Recession",3=>"Recovery",_=>"Steady trade"};
        static int Growth(int now,int before)=>before<=0?0:(int)Clamp(100L*(now-before)/before,-15,15);
        static int Share(int n,int total)=>total<=0?0:(int)Clamp(n*100L/total,0,100);
        internal void Open(){
            if(sampled<=applied)return;
            applied=sampled;activeOrders=Orders;activePremium=premium;
        }
        internal void Close(int day,CityStats s,MarketReport m,int rate,int jobless,int workers,int damaged){
            if(day<=sampled)return;
            unemployment=Share(jobless,workers);
            vacancy=m.Units>0?Share(m.Units-m.Households,m.Units):8;
            burden=Share(m.Burdened,m.Households);
            credit=rate==0?0:Clamp((rate-Loan.Legacy)/25,-6,12);
            jobGrowth=Growth(s.Employed,priorJobs);
            purchasingPower=Growth(m.AverageIncome,priorIncome)-Growth(m.AverageRent,priorRent);
            int migration=Growth(s.Population,priorPopulation);
            int outages=Share(s.Unserved,s.Population);
            int losses=Min(10,damaged*100/Max(50,s.Homes+s.Jobs));
            // A job loss also changes next month's household spending,
            // earned income, rent burden and hiring. Limit the extra confidence
            // shock when we have data on actual household purchasing power.
            bool observed=s.Groups.People>0;
            int confidence=observed?Clamp(s.Groups.Spending-100,-10,10)/2:0;
            int slack=observed?Min(10,(unemployment+1)/2):unemployment;
            pressure=Clamp(5+confidence+jobGrowth+Clamp(purchasingPower,-8,8)+migration/2+
                (s.Happiness-65)/4-slack-burden/4-credit-outages/2-losses,-40,24);
            if(s.Population==0)pressure=0;
            // Price momentum attracts buyers until vacancy, dear credit or
            // loss of purchasing power unwinds the premium.
            int bids=m.Units==0?0:Clamp((8-vacancy)*2+Clamp(m.Change*3,-12,12)+
                migration+pressure/2-credit-burden/5,-22,22);
            heat=Clamp((heat*3+2*bids)/4,-24,32);
            if(heat>=18&&(vacancy>=12||pressure<0||burden>=35)){
                heat=-8;pressure=Min(pressure,-25);
            }
            int next=Clamp((Orders*2+100+pressure+1)/3,65,120);
            int previous=phase;
            phase=next<=90||previous==2&&next<95?2:
                (previous==2||previous==3)&&next<100?3:heat>=16&&next>100?1:0;
            orders=next;premium=Clamp(heat+(orders-100)/3,-20,28);
            priorJobs=s.Employed;priorPopulation=s.Population;priorIncome=m.AverageIncome;priorRent=m.AverageRent;
            sampled=day;
        }
    }
    public sealed partial class CityState { public LocalEconomy economy; }
}
