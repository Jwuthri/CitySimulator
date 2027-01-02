using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Completed months only. Wages exclude transfers, home equity and loans.
    [System.Serializable]
    public struct EarningsHistory
    {
        public uint members;
        public int months,first,second,last,priorCash,cash;
        // Midpoints of the three base wages, rounded to the nearest $100.
        // Require two subsequent settlements across a threshold.
        internal static int Band(int wage)=>wage<3600?0:wage<6100?1:2;
        internal int Crossing{
            get{
                if(months<3)return 0;
                int start=Band(first);
                return Band(second)>start&&Band(last)>start?1:Band(second)<start&&Band(last)<start?-1:0;
            }
        }
        internal void Settle(int wages,int savings){
            first=second;second=last;last=wages;
            priorCash=cash;cash=savings;
            months=Min(3,months+1);
        }
    }

    public sealed partial class Mayor
    {
        void ProsperityCard(int id,float y){
            var q=sim.Property(id);
            int count=0,newcomers=0;long a=0,b=0,c=0,burden=0,cash=0;
            for(int j=0;j<q.Households;j++){
                var h=sim.Account(q.Start+j);
                var history=h.Trend;
                if(history.months<3){if(history.months<2)newcomers++;continue;}
                count++;a+=history.first;b+=history.second;c+=history.last;
                cash+=(long)history.cash-history.priorCash;
                burden+=h.Burden;
            }
            LotCard(R(22,y,300,143));
            var groups=sim.AddressMarket(id);
            Txt(R(37,y+9,270,24),"Household earnings",16,White,true);
            if(groups.Count>0){
                var badge=R(192,y+9,115,24);
                Txt(badge,$"Spend {groups.Spending}%",13,groups.Spending>=100?Mint:Gold,true,2);
                if(badge.Contains(mouseUI))
                    tip=$"{groups.Count} buying groups   ·   {groups.People} residents   ·   Low {groups.Residents.x}  /  Middle {groups.Residents.y}  /  High {groups.Residents.z}";
            }
            Txt(R(37,y+35,270,21),$"{count} continuing   ·   {newcomers} new   ·   {q.Households-count-newcomers} pending",13,Muted);
            if(count<3){
                Txt(R(37,y+67,270,23),"Needs 3 continuing households",14,Gold,true);
                Txt(R(37,y+94,270,23),"Compare 3 completed monthly budgets.",13,Pearl);
                return;
            }
            string change=c>b&&b>=a||c>=b&&b>a?"Rising":c<b&&b<=a||c<=b&&b<a?"Falling":c==a?"Steady":"Mixed";
            Txt(R(37,y+59,270,23),$"{change}   ·   {Money((int)(a/count))} → {Money((int)(c/count))} / mo",14,Mint,true);
            Txt(R(37,y+83,270,23),$"Housing {burden/count}%   ·   Savings {cash/count:+#,0;-#,0;0}",13,Pearl);
            Txt(R(37,y+108,270,22),"Mean wages over 3 months · savings Δ 1 mo",12,Muted);
        }
    }
}
