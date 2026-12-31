using System;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class ReviewRules
    {
        internal const int Version=1, Calendar=360, Budget=1, Service=2, Road=4;
        internal static CityMonth Month(CityMonth[] rows,int day){
            if(rows!=null)for(int i=rows.Length-1;i>=0;i--)
                if(rows[i].day==day)return rows[i];
            return default;
        }
    }

    public sealed partial class CityState
    {
        public string ReviewOrigin;
        public int ReviewDays,ReviewEvents,ReviewedThrough,ReviewPolicy;
        public bool ReviewStarted;
        internal void RecordReview(bool advance,bool opening){
            int key=LandRate;
            unchecked{
                var r=Rates;
                for(int i=0;i<9;i++)key=key*43+r[i];
                key=key*101+educationCut;key=key*101+healthCut;key=key*101+policeCut;key=key*101+fireCut;
                key=key*31+BusTariffs;key=key*31+(TransitPass?1:0)+(Outreach?2:0)+(Filters?4:0);
            }
            if(ReviewStarted&&key!=ReviewPolicy)ReviewEvents|=ReviewRules.Budget;
            ReviewPolicy=key;ReviewStarted=true;
            if(opening)ReviewEvents|=ReviewRules.Service;
            if(advance)ReviewDays=Math.Min(30,ReviewDays+1);
        }
    }

    internal sealed class AnnualReview
    {
        internal readonly List<(string name,string value,double weight)> changes=new();
        internal readonly CityMonth[] rows=new CityMonth[12];
        internal readonly int end;
        internal int complete,recorded;
        internal long paid,service,sales;
        internal string basis;
        internal AnnualReview(CityMonth[] months,int end){
            this.end=end;
            CityMonth first=ReviewRules.Month(months,end-360),last=default;
            for(int i=0;i<12;i++){
                var m=rows[i]=ReviewRules.Month(months,end-330+i*30);
                if(m.day==0)continue;
                recorded++;if(m.measuredDays==30)complete++;
                paid+=m.paid;service+=m.service;sales+=m.sales;
                if(first.day==0)first=m;
                last=m;
            }
            if(first.day==last.day){basis="Two month closes needed";return;}
            basis=Mayor.ReviewDate(first)+" → "+Mayor.ReviewDate(last);
            // Scale by the opening value, with floors for small or new towns.
            void Add(string name,long a,long b,int floor,string unit,bool dollars=false){
                long d=b-a;if(d==0)return;
                string value=(d>0?"+":"−")+(dollars?"$":"")+Math.Abs(d).ToString("N0")+unit;
                changes.Add((name,value,Math.Abs((double)d)/Math.Max(Math.Abs((double)a),floor)));
            }
            Add("Population",first.people,last.people,100," people");
            Add("Filled jobs",first.workers,last.workers,100," jobs");
            Add("Debt",first.debt,last.debt,10000,"",true);
            Add("Annual GDP",first.gdp,last.gdp,100000," / yr",true);
            Add("Traffic",first.traffic,last.traffic,25," pp");
            Add("Happiness",first.happy,last.happy,25," pp");
            Add("Transit",first.trips,last.trips,50," riders");
            changes.Sort((a,b)=>a.weight==b.weight?string.CompareOrdinal(a.name,b.name):b.weight.CompareTo(a.weight));
        }
    }

    public sealed partial class Mayor
    {
        int reviewBack;
        AnnualReview year;
        CityMonth[] reviewCache;
        internal static string ReviewDate(CityMonth m)=>CloseLabel(m);
        int LastReview=>wallet.Day/360*360;
        bool PendingReview=>LastReview>wallet.ReviewedThrough&&ReviewRules.Month(wallet.MonthlyAccounts,LastReview).rules>0;
        void DismissReview(){wallet.ReviewedThrough=LastReview;cityEdits++;}
        void ReviewNotice(){
            if(!PendingReview||UnityEngine.Time.unscaledTime<noticeEnd)return;
            float x=W/2-147,y=CityBarVisible?54:104;
            Card(R(x,y,294,43),14);
            if(HudLink(R(x+4,y+3,241,37),$"Review {2025+LastReview/360}   ·   Year complete",Mint)){
                Open(Panel.Goals);reportTab=4;reviewBack=0;DismissReview();
            }
            if(Sym(R(x+249,y+4,36,35),24,"Dismiss year review"))DismissReview();
        }
        string NextStar(){
            if(wallet.Stars>=5)return "All five stars earned";
            int n=wallet.Stars+1;var target=CityScores.Target(n);var s=sim.Stats;
            string need=s.Population<target.people?$"{target.people:N0} residents":
                s.Scores.Education<target.school?"Education "+target.school:
                s.Scores.Health<target.health?"Health "+target.health:
                n>1&&!CityScores.DebtWithin(wallet.Debt,s.Gdp,target.ceiling)?"Debt below "+target.ceiling+"% of GDP":"Hold targets until tomorrow";
            return $"Star {n}   ·   {need}";
        }
        static string AnnualMoney(long v)=>(v<0?"−$":"$")+Math.Abs(v).ToString("N0");
        void AnnualSheet(float x,float y){
            int end=LastReview-360*reviewBack;
            if(year==null||year.end!=end||reviewCache!=wallet.MonthlyAccounts)
                year=new AnnualReview(reviewCache=wallet.MonthlyAccounts,end);
            var a=year;
            Txt(R(x,y,312,36),end>0?$"{2025+end/360}   /   Year in review":"First review   /   Dec 2026",20,White,true);
            if(end>360&&reviewBack<19&&Button(R(x+365,y,87,33),"‹ Earlier"))reviewBack++;
            if(reviewBack>0&&Button(R(x+456,y,87,33),"Later ›"))reviewBack--;
            if(reviewBack==0&&PendingReview&&Button(R(x+554,y,112,33),"Dismiss"))DismissReview();
            if(end==0||a.recorded==0){
                Fill(R(x,y+57,666,122),Recess,12);
                Txt(R(x+18,y+71,620,34),end==0?$"December closes in {360-wallet.Day} city days":"No monthly records for this year",17,Mint,true);
                Txt(R(x+18,y+111,620,27),"The review compares month-end readings and totals settled payments.",14,Pearl);
                Txt(R(x+18,y+139,620,27),"Open monthly trends to check current income, spending and reserves.",14,Muted);
            }else{
                Txt(R(x,y+42,330,27),"LARGEST RELATIVE CHANGES",12,Mint,true);
                Txt(R(x+349,y+42,316,27),$"CASH FLOWS    /    {a.complete} of 12 complete",12,a.complete==12?Mint:Gold,true);
                void Row(float left,int i,string label,string amount){
                    float top=y+76+i*38;
                    Fill(R(left,top,319,35),Soft,6);
                    Txt(R(left+8,top,120,35),label,13,Pearl);
                    Txt(R(left+123,top,185,35),amount,14,White,true,2);
                }
                if(a.changes.Count==0)Txt(R(x,y+89,315,30),"No comparable changes",15,Muted);
                for(int i=0;i<Min(3,a.changes.Count);i++)Row(x,i,a.changes[i].name,a.changes[i].value);
                Row(x+348,0,"Operations",AnnualMoney(a.paid));Row(x+348,1,"Debt paid",AnnualMoney(a.service));Row(x+348,2,"Land sales",AnnualMoney(a.sales));
                Txt(R(x,y+195,338,25),a.basis+"   ·   pp = percentage points",12,Muted);
                Txt(R(x+349,y+195,320,25),"Totals include all recorded months.",13,Muted);
                for(int i=0;i<12;i++){
                    var m=a.rows[i];float left=x+i*56;
                    Fill(R(left,y+236,49,59),Recess,6);
                    Txt(R(left,y+238,49,26),Months[i],13,m.day==0?Muted:m.measuredDays==30?White:Gold,true,1);
                    if(m.day==0)Txt(R(left,y+261,49,24),"—",12,Muted,true,1);
                    else for(int j=0;j<3;j++)if((m.markers&(1<<j))!=0)Fill(R(left+6+j*13,y+270,10,10),j==0?Mint:j==1?Gold:Solid(0x90bdff),5);
                }
                Txt(R(x,y+302,116,24),"●  Budget",13,Mint,true);
                Txt(R(x+114,y+302,165,24),"●  Service opened",13,Gold,true);
                Txt(R(x+283,y+302,125,24),"●  Road edit",13,Solid(0x90bdff),true);
                Txt(R(x+409,y+302,257,24),"Gold month = partial or legacy",13,Muted,false,2);
                Txt(R(x,y+338,665,24),"GDP is an annual rate at month close. Cash flows sum posted amounts.",14,Pearl);
            }
            Txt(R(x,y+380,662,30),NextStar(),16,Gold,true);
            if(Button(R(x,y+424,104,39),"Trends")){Open(Panel.Budget);showAccounts=true;}
            if(Button(R(x+108,y+424,96,39),wallet.careMedalYear>0&&wallet.careMedalYear==end/360?"Care ✓":"Decisions")){Neighbourhood(-1,3);return;}
            if(Button(R(x+209,y+424,214,39),$"Saved streets   ·   {streetReadings.Count}"))OpenWatch(streetReadings.Count==0?-1:streetReadings[0].id);
            if(PrimaryButton(R(x+434,y+424,232,39),"Compare saves")){OpenBranches();OpenComparison();}
        }
    }
}
