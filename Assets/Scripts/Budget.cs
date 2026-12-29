using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] TaxGroups={"Low income","Middle income","High income","Basic shops","Basic offices","Basic industry","Adv. shops","Adv. offices","Adv. industry"};
        static readonly int[] TaxOrder={0,1,2,3,6,4,7,5,8};
        bool draggingRepayment;
        int outlookMonths=3;
        int budgetRevision=-1,remainingPayroll,unfilledPosts;
        bool budgetStaff;

        // Today's net already includes current service costs and debt. Hold
        // operations steady and amortise the actual outstanding loan once per
        // month. A separate scenario fills funded posts without adding taxes.
        internal static long CashOutlook(CityState state,int net,int months,int extraCosts){
            long cash=state.Money,debt=state.Debt,operating=(long)net+state.DebtService-extraCosts;
            for(int month=0;month<months;month++){
                long payment=(debt*state.RepayPercent+99)/100;
                cash+=operating-(debt+199)/200-payment;
                debt-=payment;
            }
            return cash;
        }
        void BudgetOutlook(float x,float y){
            if(budgetRevision!=sim.Revision){
                budgetRevision=sim.Revision;
                unfilledPosts=remainingPayroll=0;
                for(int j=0;j<sim.BuildingCount;j++){
                    var t=tiles[sim.BuildingId(j)];
                    if(t.mapped||!Catalog.StaffLimited(t))continue;
                    int current=Catalog.Upkeep(t),limit=Catalog.JobCapacity(t);
                    if(t.jobs>=limit)continue;
                    unfilledPosts+=limit-t.jobs;t.jobs=limit;
                    remainingPayroll+=Catalog.Upkeep(t)-current;
                }
            }
            LotCard(R(x,y,339,395));x+=17;y+=15;
            Txt(R(x,y,303,33),"Cash outlook",19,White,true);
            for(int i=0;i<3;i++){
                int months=i==0?1:i==1?3:12;
                if(LotTab(R(x+i*103,y+47,98,33),months+(months==1?" month":" months"),months==outlookMonths))outlookMonths=months;
            }
            Txt(R(x,y+101,301,21),"SERVICE STAFF",12,Gold,true);
            if(LotTab(R(x,y+132,147,34),"Current",!budgetStaff))budgetStaff=false;
            if(LotTab(R(x+155,y+132,147,34),"Fill vacancies",budgetStaff))budgetStaff=true;
            int extra=budgetStaff?remainingPayroll:0;
            long result=CashOutlook(wallet,sim.Stats.Net,outlookMonths,extra);
            Txt(R(x,y+179,302,25),$"{unfilledPosts:N0} funded vacancies    ·    "+Money(remainingPayroll)+" / mo",13,Pearl);
            Fill(R(x,y+219,304,74),Recess,8);
            Txt(R(x+12,y+225,271,21),"Estimated treasury",13,Pearl,true);
            Txt(R(x+12,y+249,271,34),(result<0?"−$":"$")+System.Math.Abs(result).ToString("N0"),22,result<0?Rose:Mint,true);
            Txt(R(x,y+309,300,24),"Assumes steady receipts and other costs.",13,Pearl);
            Txt(R(x,y+333,300,24),"Includes debt payments. Excludes new loans.",13,Pearl);
        }

        void BudgetSheet(){
            var s=sim.Stats;
            var state=wallet;
            if(showDepartments){DepartmentSheet();return;}
            if(showAccounts){AccountsSheet();return;}
            float x=W-806,y=100;
            if(CityBarVisible)BudgetOutlook(x-357,y);
            Card(R(x,y,784,582));
            Icon(20,x+34,y+36,26,Mint);
            Txt(R(x+56,y+16,143,40),"City budget",20,White,true);
            if(Sym(R(x+732,y+16,38,38),24,"Close")){Close();return;}
            void Figure(float left,string name,string value,Color color,string hint){
                Fill(R(left-14,y+16,1,40),Line);
                Txt(R(left,y+10,155,22),name,12,Muted);
                Txt(R(left,y+30,158,31),value,17,color,true);
                if(R(left,y+10,157,50).Contains(mouseUI))tip=hint;
            }
            Figure(x+214,"Treasury",Money(state.Money),White,"Cash available for construction and city services.");
            Figure(x+391,"Annual GDP","$"+s.Gdp.ToString("N0"),Mint,"Wages and operating profits adjusted for city productivity.");
            Figure(x+576,"Debt / GDP",s.Gdp==0?"No output":(100d*state.Debt/s.Gdp).ToString("N1")+"%",Gold,
                s.Population>0?"GDP per resident   $"+(s.Gdp/s.Population).ToString("N0"):"GDP needs employment and business activity.");
            Fill(R(x+22,y+72,740,1),Line);
            Fill(R(x+403,y+92,1,468),Line);
            float a=x+22,b=x+425;
            Txt(R(a,y+86,180,26),"Tax rates",17,White,true);
            Txt(R(a+200,y+86,158,26),"Revenue / mo",13,Muted,true,2);
            var rates=state.Rates;
            for(int j=0;j<TaxOrder.Length;j++){
                int i=TaxOrder[j],sector=i>=6?i-3:i;
                float top=y+112+j*29;
                int kind=i<3?2:sector==5?4:sector==4?11:3;
                Icon(kind,a+11,top+14,17,sector==4?Solid(0xc6acff):Palette(kind));
                Txt(R(a+28,top,103,28),TaxGroups[i],13,White);
                Txt(R(a+163,top,62,28),(rates[i]*.5f).ToString("0.#")+"%",14,Gold,true,1);
                Txt(R(a+259,top,99,28),Money(s.Taxes[i]),14,Mint,true,2);
                if(i>=3&&R(a,top,130,28).Contains(mouseUI))
                    tip="Budget and standard use basic rates. Premium uses advanced. Open markets split both. Mixed shops follow the site.";
                int delta=Button(R(a+133,top,29,28),"−")?-1:Button(R(a+226,top,29,28),"+")?1:0;
                if(delta!=0 && rates[i]+delta is >=0 and <=40){
                    sim.SetTax(i,rates[i]+delta);RefreshMap();return;
                }
            }
            if(R(a,y+111,358,262).Contains(mouseUI))tip="Advanced = premium. Unrestricted businesses split their tax base equally.";
            Fill(R(a,y+379,358,1),Line);
            Txt(R(a,y+391,160,28),"City loans",17,White,true);
            Txt(R(a+137,y+391,221,28),Money(state.Debt)+" owed",16,Gold,true,2);
            Txt(R(a,y+421,358,21),Money(sim.CreditAvailable)+" available   ·   0.5% monthly interest",13,Muted);
            Txt(R(a,y+450,184,26),"Monthly repayment",14,White);
            Txt(R(a+178,y+450,180,26),state.RepayPercent+"%   ·   "+Money(state.Principal),14,Mint,true,2);
            var track=R(a,y+476,358,26);
            if(Action(track,"Repay 0–10% of principal at the end of each month."))draggingRepayment=true;
            if(draggingRepayment){
                if(!Input.GetMouseButton(0) && Event.current.type!=EventType.Used)draggingRepayment=false;
                else state.RepayPercent=RoundToInt(10*Clamp01((mouseUI.x-a-7)/344));
            }
            Fill(R(a+7,y+487,344,5),Soft,3);
            float paid=state.RepayPercent*34.4f;
            Fill(R(a+7,y+487,paid,5),Mint,3);
            Fill(R(a+paid,y+482,14,15),Mint,8);
            void LoanButton(float left,bool borrow,int amount){
                var r=R(left,y+510,174,36);
                string title=borrow?"Borrow":"Repay";
                if(amount>0){
                    if(Button(r,title+" "+Money(amount),borrow)){
                        if(borrow)sim.Borrow();else sim.Repay();
                    }
                }else{
                    Fill(r,Line,9);Txt(r,title,14,Muted,true,1);
                    if(r.Contains(mouseUI))tip=borrow?"Credit limit reached. Grow GDP to raise it.":"Repayment needs both debt and cash.";
                }
            }
            LoanButton(a,true,Min(CitySim.LoanSize,sim.CreditAvailable));
            LoanButton(a+184,false,Min(CitySim.LoanSize,Min(state.Money,state.Debt)));
            Txt(R(a,y+549,360,24),"At $0, borrow up to $10,000 or face insolvency.",12,Muted);

            Txt(R(b,y+86,184,26),"Monthly balance",17,White,true);
            Txt(R(b+180,y+86,157,26),(s.Net>0?"+":"")+Money(s.Net),18,s.Net>=0?Mint:Rose,true,2);
            void Row(int offset,string name,int amount){
                Txt(R(b,y+offset,203,24),name,14,Muted);
                Txt(R(b+201,y+offset,136,24),(amount>0?"+":"")+Money(amount),14,amount>0?Mint:amount<0?Rose:White,true,2);
            }
            Row(125,"Taxes incl. land",s.Taxes.Total+s.LandTax);
            Row(155,"Transit fares",s.BusRevenue+s.MetroRevenue+s.RailRevenue);
            Row(185,"Networks & services",-(s.Expenses-s.Policies-state.DebtService));
            Row(215,"Policies & housing aid",-s.Policies);
            Row(245,"Loan interest",-state.Interest);
            Row(275,"Principal repayment",-state.Principal);
            Fill(R(b,y+314,337,1),Line);
            if(DesignButton(R(b,y+319,159,28),"Trends & reserves","Review receipts, costs and savings"))showAccounts=true;
            if(DesignButton(R(b+164,y+319,173,28),"Departments","Set service budgets"))showDepartments=true;
            Row(349,"Event tickets this month",state.gateReceipts);
            Fill(R(b,y+379,337,1),Line);
            void Policy(int top,string name,string desc,int cost,ref bool funded){
                var r=R(b-5,y+top,347,52);
                if(r.Contains(mouseUI))Fill(r,Soft,9);
                Txt(R(b,y+top+3,162,22),name,14,White,true);
                Txt(R(b+159,y+top+3,120,22),Money(cost)+" / mo",12,Gold,true,2);
                Txt(R(b,y+top+25,295,21),desc,12,Muted);
                Fill(R(b+296,y+top+14,40,22),funded?Mint:Solid(0x4c6071),11);
                Fill(R(b+(funded?317:299),y+top+17,16,16),funded?Ink:White,8);
                if(Action(r)){funded=!funded;sim.Refresh();RefreshMap();}
            }
            Policy(389,"Transit passes","Free buses and metro. Fewer car trips.",s.TransitCost,ref state.TransitPass);
            Policy(449,"Factory filters","Cut industrial emissions by about half.",s.FilterCost,ref state.Filters);
            Policy(509,"Outreach","Extend staffed service reach by five lots.",s.OutreachCost,ref state.Outreach);
        }

        void InsolvencySheet(){
            float x=(W-456)/2,y=(H-242)/2;
            Card(R(x,y,456,242));
            Txt(R(x+24,y+17,410,36),"City insolvent",22,Rose,true);
            Txt(R(x+24,y+63,410,26),"The treasury ran dry and lenders declined more credit.",14,White);
            Txt(R(x+24,y+91,410,24),"Outstanding debt   "+Money(wallet.Debt),15,Gold,true);
            if(Button(R(x+24,y+134,198,38),"Load save"))Open(Panel.Load);
            if(Button(R(x+234,y+134,198,38),"Restore autosave"))Open(Panel.Restore);
            if(PrimaryButton(R(x+24,y+183,408,38),"Choose a new city"))Open(Panel.New);
        }
    }
}
