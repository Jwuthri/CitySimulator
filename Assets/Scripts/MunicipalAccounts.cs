using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable]
    public partial struct CityMonth
    {
        public int day,people,workers,jobs,traffic,happy,trips,land,receipts,spending,reserve,cash,debt,service,paid,transfer,sales;
        public long gdp;
        public CashBasis settled;
        internal long Recurring(long property)=>(long)paid-service+property;
        public int measuredDays,travel,sample,gaps,quality,markers,rules;
        public long Value(int k)=>k switch{
            0=>receipts-spending,1=>people,2=>receipts,3=>spending,4=>land,5=>cash,6=>reserve,7=>debt,8=>gdp,
            9=>workers,10=>jobs,11=>trips,12=>traffic,_=>happy
        };
    }

    public sealed partial class CityState
    {
        public int flowDays;
        public int Reserve,LandRate,SettledOperating,ReserveMovement;
        public CityMonth[] MonthlyAccounts;
    }

    public sealed partial class CitySim
    {
        // Positive transfers fund the reserve. Never count either direction as income.
        internal bool MoveReserve(int sum){
            if(State.Insolvent||sum==0)return false;
            long cash=(long)State.Money-sum,fund=(long)State.Reserve+sum;
            if(cash>int.MaxValue||sum>0&&cash<1||fund<0||fund>int.MaxValue)return false;
            State.Money=(int)cash;State.Reserve=(int)fund;
            State.ReserveMovement+=sum;
            return true;
        }
        internal CityMonth AccountReading(CityStats s,int day)=>new CityMonth{
            day=day,people=s.Population,workers=s.Employed,jobs=s.Jobs,traffic=s.Traffic,happy=s.Happiness,
            trips=s.TransitRiders,land=s.LandTax,receipts=s.Income,spending=s.Expenses+State.DebtService,
            gdp=s.Gdp,reserve=State.Reserve,cash=State.Money,debt=State.Debt,service=State.DebtService,
            sales=State.saleCash,paid=State.SettledOperating,transfer=State.ReserveMovement
        };
        internal CityMonth LiveAccounts=>AccountReading(operating,State.Day);
        void CloseMonth(int day,CityStats result,int service){
            // Cash, reserve and debt include any emergency funding. The payment
            // came from the opening debt, before the principal changed.
            State.previousClose=State.lastClose.known?State.lastClose:State.accountStart;
            State.lastClose=CashBasis.At(State);
            var month=AccountReading(result,day);
            month.settled=State.lastClose;
            month.bill=CurrentBill;State.closingSites=BillSites();
            month.service=service;
            CloseOpening(ref month);
            month.spending=result.Expenses+service;
            var old=State.MonthlyAccounts;
            int keep=Math.Min(old?.Length??0,239);
            var next=new CityMonth[keep+1];
            if(keep>0)Array.Copy(old,old.Length-keep,next,0,keep);
            month.rules=ReviewRules.Version;
            month.measuredDays=State.ReviewDays;
            month.earnedRates=State.earnedRates;month.spentRates=State.spentRates;
            month.flowsKnown=State.flowDays==30;
            State.earnedRates=State.spentRates=State.flowDays=0;
            month.markers=State.ReviewEvents;
            month.travel=result.AverageCommute;month.sample=result.Students+result.Employed;
            month.gaps=result.Unserved;month.quality=result.Scores.Quality;
            next[keep]=month;
            State.ReviewDays=State.ReviewEvents=0;
            State.MonthlyAccounts=next;
            State.saleCash=State.SettledOperating=State.ReserveMovement=0;
        }
    }

    public sealed partial class Mayor
    {
        bool showAccounts;
        int measureA,measureB=1,trendSpan=24,reserveStep=1000,trendBack;
        static readonly string[] AccountMeasures={"Balance","Residents","Receipts","Spending","Land tax","Cash","Reserve","Debt","Annual GDP","Employed","Jobs","Transit riders","Traffic","Happiness"};
        static string TrendNumber(int k,long v)=>(v<0?"−":"")+(k==0||k>=2&&k<=8?"$":"")+Math.Abs(v).ToString("N0")+(k>=12?"%":"");
        static string CloseLabel(CityMonth m)=>Months[(m.day/30-1)%12]+" "+(2026+(m.day/30-1)/12);
        void AccountsSheet(){
            float x=Max(CityBarVisible?0:264,(W-1080)/2),y=Max(CityBarVisible?62:130,(H-594)*.43f);
            Card(R(x,y,1080,594));
            if(Button(R(x+21,y+17,137,34),"‹   City budget")){showAccounts=false;return;}
            Txt(R(x+169,y+12,142,42),"Monthly trends",17,White,true);
            if(Button(R(x+307,y+17,112,34),"Decisions")){Neighbourhood(-1,3);return;}
            if(DesignButton(R(x+750,y+16,196,35),"Departments","See service budgets")){showAccounts=false;showDepartments=true;return;}
            if(Sym(R(x+1025,y+14,36,36),24,"Close")){Close();return;}
            var series=wallet.MonthlyAccounts??Array.Empty<CityMonth>();
            for(int i=0;i<3;i++){
                int span=i==0?12:i==1?24:60;
                if(LotTab(R(x+427+i*92,y+17,86,32),span+" mo",trendSpan==span)){trendSpan=span;trendBack=0;}
            }
            trendBack=Clamp(trendBack,0,Max(0,series.Length-trendSpan));
            int end=series.Length-trendBack,start=Max(0,end-trendSpan);
            float left=x+29,width=665;
            var hoverRect=R(left,y+68,width,354);
            int pick=series.Length==0?-1:hoverRect.Contains(mouseUI)?start+RoundToInt((mouseUI.x-left)/width*(end-start-1)):end-1;
            CityMonth at=pick<0?sim.LiveAccounts:series[pick];
            void Chart(float top,ref int k,Color color){
                Fill(R(left-9,top,685,168),Recess,9);
                if(Button(R(left+2,top+10,32,30),"‹"))k=(k+AccountMeasures.Length-1)%AccountMeasures.Length;
                if(Button(R(left+185,top+10,32,30),"›"))k=(k+1)%AccountMeasures.Length;
                Txt(R(left+34,top+8,151,34),AccountMeasures[k],15,color,true,1);
                Txt(R(left+225,top+7,205,36),TrendNumber(k,at.Value(k)),19,White,true);
                bool prior=pick>=12&&series[pick-12].day==at.day-360;
                long change=prior?at.Value(k)-series[pick-12].Value(k):0;
                Txt(R(left+431,top+8,224,32),prior?"Year change   "+(change>0?"+":"")+TrendNumber(k,change):"Year change    —",13,Pearl,true,2);
                if(end==start){
                    Txt(R(left,top+65,width,43),"Live reading   ·   First month closes in "+(30-wallet.Day%30)+" days",15,Muted,false,1);
                    return;
                }
                int metric=k;
                long lo=at.Value(k),hi=lo;
                for(int i=start;i<end;i++){long v=series[i].Value(k);lo=Math.Min(lo,v);hi=Math.Max(hi,v);}
                if(hi==lo){hi++;lo--;}
                float Y(long v)=>top+137-81f*(v-lo)/(hi-lo);
                float X(int i)=>left+width*(i-start)/Max(1,end-start-1);
                for(int j=0;j<3;j++)Fill(R(left,top+56+j*40,width,1),Line);
                if(lo<0&&hi>0)Fill(R(left,Y(0),width,1),Muted);
                Fill(R(X(pick),top+46,1,100),Gold);
                Vector2 last=default;
                for(int i=start;i<end;i++){
                    var p=new Vector2(X(i),Y(series[i].Value(metric)));
                    if(i!=start)DesignLine(last,p,2.4f,color);
                    float r=i==pick?5:2.4f;Fill(R(p.x-r,p.y-r,r*2,r*2),i==pick?Gold:color,r);
                    last=p;
                }
                Txt(R(left+2,top+143,180,22),CloseLabel(series[start]),12,Muted);
                Txt(R(left+180,top+143,294,22),CloseLabel(at),12,Gold,true,1);
                Txt(R(left+475,top+143,183,22),CloseLabel(series[end-1]),12,Muted,false,2);
            }
            Chart(y+68,ref measureA,Mint);Chart(y+248,ref measureB,Solid(0x90bdff));
            if(Button(R(left-9,y+431,90,31),"‹ Earlier"))trendBack+=trendSpan;
            if(Button(R(left+579,y+431,90,31),"Later ›"))trendBack=Max(0,trendBack-trendSpan);
            Txt(R(left+88,y+430,482,32),"Month-end rates   ·   Separate scales   ·   Hover to compare",13,Pearl,false,1);
            Txt(R(left,y+476,652,24),pick<0?"Current month   /   Cash movements   ·   Land sales "+Money(at.sales):CloseLabel(at)+"   /   Land sales "+Money(at.sales),15,White,true);
            void Flow(float offset,string label,int sum){
                Txt(R(left+offset,y+511,207,24),label,13,Muted);
                Txt(R(left+offset,y+536,207,29),Money(sum),16,sum<0?Gold:Mint,true);
            }
            Flow(0,"Operations settled",at.paid);Flow(220,pick<0?"Debt service due":"Debt service paid",-at.service);Flow(440,"Net into reserves",at.transfer);
            Fill(R(x+723,y+66,1,500),Line);
            float b=x+747;
            Txt(R(b,y+68,309,25),"Reserve fund",17,White,true);
            Txt(R(b,y+98,309,38),Money(wallet.Reserve),25,Mint,true);
            Txt(R(b,y+142,307,23),"Available cash     "+Money(wallet.Money),14,Pearl);
            for(int i=0;i<3;i++){
                int amount=i==0?100:i==1?1000:10000;
                if(LotTab(R(b+105*i,y+177,98,32),Money(amount),reserveStep==amount))reserveStep=amount;
            }
            int draw=Min(wallet.Reserve,reserveStep),save=Min(Max(wallet.Money-1,0),reserveStep);
            if(Button(R(b,y+220,149,36),"Save "+Money(save))&&!sim.MoveReserve(save))Notify("Keep $1 in the treasury");
            if(Button(R(b+159,y+220,149,36),"Use "+Money(draw))&&!sim.MoveReserve(-draw))Notify("No reserve available");
            Txt(R(b,y+269,310,22),"Drawn before emergency borrowing.",13,Pearl);
            Txt(R(b,y+292,310,22),"Earns 0.20% monthly on daily balances.",13,Muted);
            Fill(R(b,y+330,308,1),Line);
            Txt(R(b,y+345,308,25),"Annual city land levy",17,White,true);
            int step=Button(R(b,y+385,40,34),"−")?-1:Button(R(b+268,y+385,40,34),"+")?1:0;
            if(step!=0){
                wallet.LandRate=Clamp(wallet.LandRate+step,0,20);
                sim.Refresh();RefreshMap();
            }
            var s=sim.Stats;
            Txt(R(b+43,y+383,222,38),(wallet.LandRate*.1f).ToString("0.0")+"%",19,Gold,true,1);
            Txt(R(b,y+442,310,26),"Tax base   "+TrendNumber(0,s.LandAssessment),14,White,true);
            Txt(R(b,y+472,310,26),"Receipts   "+Money(s.LandTax)+" / month",15,Mint,true);
            Txt(R(b,y+515,308,22),"Completed local zones only. Land value",13,Muted);
            Txt(R(b,y+537,308,22),"times site area, independent of floors.",13,Muted);
        }
    }
}
