using System;
namespace Haven {
    public sealed partial class Mayor {
        static bool SixteenQA=>Array.IndexOf(Environment.GetCommandLineArgs(),"-phase16QA")>=0;
        static string StreetOccupancy(Tile t)=>t.kind!=Kind.Homes?Catalog.FilledJobs(t)+" jobs filled":
            t.people+" residents"+(Catalog.Mixed(t)?"   ·   "+Catalog.FilledJobs(t)+" staff":"");
        Edit frontageEdit;
        Edit RecentFrontage(){
            if(resumedFrom!=0)return null;
            for(int i=history.Count-1;i>=0;i--){
                var e=history[i];
                if(!e.street||e.block!=0||e.price<=0||e.common)continue;
                foreach(var p in reviewSites){
                    if(p==null)continue;
                    int k=e.ids.IndexOf(p.street);
                    if(k>=0&&e.before[k].kind==Kind.Empty&&tiles[p.street].kind==Kind.Road)return e;
                }
            }
            return null;
        }
        int StreetRoot(int number){
            for(int i=0;i<wallet.rows.Length;i++){
                int j=Array.FindIndex(wallet.rows,b=>b.number==number);
                if(j<0||wallet.rows[j].parentBlock<=0)break;
                number=wallet.rows[j].parentBlock;
            }
            return number;
        }
        struct StreetSum { public int root,first,count,lots,occupied,land,front,shared,sales,optional,jobs,residents,households,occupiedMetres;
            public int paid=>land+front+shared;
        }
        StreetSum Summarize(int number){
            var s=new StreetSum{root=StreetRoot(number),first=wallet.Day};
            foreach(var b in wallet.rows){
                if(StreetRoot(b.number)!=s.root)continue;
                s.first=Math.Min(s.first,b.day);s.count++;s.land+=b.cost+b.budget.direct;
                s.front+=b.paidFrontage;s.shared+=b.budget.shared;s.sales+=b.now.receipts;
                s.lots+=b.lots.Length-b.now.missing;s.occupied+=b.now.occupied;s.jobs+=b.now.jobs;s.residents+=b.now.residents;
                for(int k=0;k<b.lots.Length;k++){
                    int id=b.lots[k];
                    if(b.fees[k]==-1||(uint)id>=tiles.Length||tiles[id].kind!=b.Use(k))continue;
                    var t=tiles[id];if(t.build>0||t.people+t.jobs==0)continue;
                    if(t.kind==Kind.Homes)s.households+=sim.Property(id).Households;
                    s.occupiedMetres+=FrontageReading.At(tiles,b,k).metres;
                }
                if(HasStage(b))foreach(var d in b.deferred)s.optional+=Catalog.Price(d.plan);
            }
            return s;
        }
        int doorBlock,doorDay,doorOffset,doorLot=-1;
        string doorEvent;
        void ShowDoors(int number,int day){
            doorBlock=number;doorDay=day;doorOffset=0;
        }
        void DoorChanges(float x,float y,BlockSale block){
            int root=StreetRoot(block.number),count=0,delta=0,known=0,expected=0;
            const int pageSize=6;
            if(Button(R(x,y+72,98,30),"‹  Back")){doorDay=0;return;}
            if(doorDay>30&&Button(R(x+114,y+72,43,30),"‹"))ShowDoors(block.number,doorDay-30);
            Txt(R(x+160,y+72,166,30),"City day "+doorDay,15,White,true,1);
            if(doorDay+30<=wallet.Day&&Button(R(x+334,y+72,43,30),"›"))ShowDoors(block.number,doorDay+30);
            foreach(var row in wallet.rows){
                if(StreetRoot(row.number)!=root||row.day>=doorDay)continue;
                expected++;
                if(!row.frontage.Known(doorDay))continue;
                known++;
                foreach(var e in row.frontage.events??Array.Empty<FrontageChange>()){
                    if(e.day!=doorDay||(uint)e.title>=row.lots.Length)continue;
                    delta+=e.Delta;
                    int i=count++-doorOffset;
                    if(i<0||i>=pageSize)continue;
                    int id=row.lots[e.title];
                    var a=e.before;var b=e.after;
                    float top=y+139+i*41;
                    bool visit=row.fees[e.title]!=-1&&(uint)id<tiles.Length&&tiles[id].kind==row.Use(e.title)
                        &&(CardLot(id)||Catalog.ForSale(tiles[id]));
                    string change=$"{a.people} → {b.people} residents   ·   {a.jobs} → {b.jobs} jobs";
                    var rect=R(x,top,378,39);
                    Fill(rect,visit?Soft:Recess,5);
                    Txt(R(x+7,top,270,20),Location(id)+"  ·  "+e.Label,13,White,true);
                    Txt(R(x+7,top+18,310,19),change,12,Pearl);
                    Txt(R(x+276,top,94,38),$"{e.Delta:+0;-0;0} m"+(visit?"  ›":""),14,e.Delta<0?Rose:Mint,true,2);
                    if(!visit||!Action(rect,"Inspect the current building"))continue;
                    int day=doorDay,offset=doorOffset,number=block.number,title=blockTitle,detailDay=closeDetail;
                    RememberCardCamera();var saved=cardCamera;
                    closeOwner=wallet;
                    returnFromClose=()=>{
                        int at=Array.FindIndex(wallet.rows,v=>v.number==number);
                        if(at<0)return;
                        TitleHistory(at,title);accountTab=3;closeBlock=number;closeDetail=detailDay;
                        ShowDoors(number,day);doorOffset=offset;cardCamera=saved;ResumeCardCamera();
                    };
                    doorLot=id;doorEvent=$"Day {day} · {e.Label}  {e.Delta:+0;-0;0} m"+(b.damage>0?$" · {b.damage}% damage":"");
                    StreetCard(id);GoToLot(id);addressTab=3;
                    if(Catalog.ForSale(tiles[id]))Notify(doorEvent+" · showing current listing");
                    return;
                }
            }
            Txt(R(x,y+106,378,29),known==0?"No saved observations for this month":
                $"{count} changes   ·   {delta:+0;-0;0} m"+(known<expected?"   ·   partial history":""),15,Gold,true);
            if(doorOffset>0&&Button(R(x,y+391,110,30),"‹ Previous"))doorOffset-=pageSize;
            if(doorOffset+pageSize<count&&Button(R(x+265,y+391,110,30),"More ›"))doorOffset+=pageSize;
        }
        bool compareCloses;
        int closeDetail,closeBlock;
        void FirstCloseLink(float x,float y,BlockSale row,CityMonth month){
            var plan=row.budget;
            if(!plan.orderRates.known||!month.bill.known){
                Txt(R(x,y,378,25),"No saved rate breakdown",13,Muted);return;
            }
            var (code,impact)=plan.orderRates.LargestChange(month.bill,month.service-plan.orderDebt);
            int title=-1;
            string label=code==20?"City land levy":code==19?"Debt":code<10?BillNames[code]:TaxGroups[code-10];
            if(impact==0){title=plan.firstEmpty-1;label="Rates on plan";}
            else if(code>=10&&code<19)title=plan.firstContributor-1;
            var related=plan.firstSite;
            string rate=impact==0?label:label+" "+Dollars(impact)+"/mo";
            if(!Button(R(x,y,378,27),$"{plan.firstOccupied}/{row.lots.Length} occupied · {rate}  ›"))return;
            closeDetail=0;
            if(title>=0){TitleHistory(blockPage,title);return;}
            if(CityBill.Group(related.kind)==code&&related.kind!=Kind.Empty&&(uint)related.id<tiles.Length&&tiles[related.id].kind==related.kind){
                Close();GoToLot(related.id);InspectLot(related.id);return;
            }
            Open(Panel.Budget);
            if(code<10||code==20){showBill=true;billFocus=code==20?-1:code;billRevision=-1;}
        }
        bool OpeningLink(float x,float y,float width,CityMonth month,bool stages){
            var r=month.opening;
            string cause=!r.known?"Service history unknown":r.cause switch{
                1=>"Utility gap",2=>"Missed pickup",3=>"Growing pile",4=>"Emergency credit",
                _=>r.recurring==0?"Break-even":r.recurring<0?"Recurring deficit":$"{r.streak} positive, served"
            };
            var rect=R(x,y,width,46);
            Fill(rect,Selected,6);
            string amount=r.known?" · "+Dollars(r.recurring)+" recurring":"";
            Txt(R(x+6,y,width-9,22),"Day "+month.day+amount,13,White,true);
            string when=r.cause>0?" · day "+r.firstDay:"";
            Txt(R(x+6,y+22,width-9,22),cause+when+"  ›",13,r.streak>0?Mint:Gold,true);
            if(!Action(rect,"Review the saved cause or open the budget"))return false;
            var camera=(goal,goalAngle,goalTilt,goalDistance);
            int number=closeBlock,title=blockTitle;
            closeOwner=wallet;doorLot=-1;
            returnFromClose=()=>{
                int page=System.Array.FindIndex(wallet.rows??System.Array.Empty<BlockSale>(),s=>s.number==number);
                if(stages&&page>=0){
                    TitleHistory(page,title);accountTab=3;closeBlock=number;closeDetail=month.day;
                }else{Open(Panel.Goals);reportTab=1;showJournal=false;}
                (goal,goalAngle,goalTilt,goalDistance)=camera;
            };
            if(r.known&&r.cause is 1 or 2 or 3&&(uint)r.door<tiles.Length&&tiles[r.door].kind>=Kind.Homes){
                InspectLot(r.door);GoToLot(r.door);Notify(cause+" on day "+r.firstDay+" · showing current service");
            }else{
                Open(Panel.Budget);
                if(r.cause!=4){showBill=true;billFocus=-1;billRevision=-1;}
            }
            return true;
        }
        void CloseBreakdown(float x,float y,BlockSale row,CityMonth month){
            var end=month.settled;
            var prior=Array.Find(wallet.MonthlyAccounts,m=>m.day==month.day-30);
            var start=prior.settled;
            if(month.day==30&&!start.known)start=wallet.accountStart;
            if(OpeningLink(x,y+69,256,month,true))return;
            if(Button(R(x+260,y+68,118,22),"‹  Stages")){closeDetail=0;return;}
            if(Button(R(x+260,y+92,118,22),"Doors  ›")){ShowDoors(row.number,month.day);return;}
            int i=0;
            void Item(string title,long amount,bool key=false){
                float top=y+116+i++*15.5f;
                Txt(R(x,top,244,20),title,13,key?White:Pearl,key);
                Txt(R(x+245,top,133,20),Dollars(amount),14,amount<0?Rose:key?Mint:White,true,2);
            }
            bool known=end.known&&start.known&&start.day==month.day-30;
            Item("Settled operations",month.paid);
            Item("Debt service",-month.service);
            if(known){
                long tax=end.sources.property-start.sources.property;
                long recurring=month.Recurring(tax);
                Item("Property receipts",tax);
                Item(recurring<0?"Recurring shortfall":"Recurring balance",recurring,true);
                Item("Land sales",end.sales-start.sales);
                Item("Permit fees",end.sources.permits-start.sources.permits);
                Item("Transfers",end.sources.transfers-start.sources.transfers);
                Item("Housing aid",start.sources.aid-end.sources.aid);
                Item("Other housing and timing",end.housing-start.housing-(end.sources.Net-start.sources.Net));
                Item("Grants, tickets and parking",end.other-start.other);
                Item("Construction and refunds",start.edits-end.edits);
                Item("Reserves and interest",start.reserve-end.reserve+end.yieldPaid-start.yieldPaid);
                Item("Loans less extra repayments",end.debt-start.debt+month.service-(end.interest-start.interest));
                Item("City cash change",(long)month.cash-start.cash,true);
            }else Txt(R(x,y+161,368,42),"Full cash breakdown unavailable for this month.",13,Muted);
            int at=month.day/30-row.day/30-1;
            if(row.budget.cashForecast is {Length:3} && (uint)at<3){
                long plan=row.budget.cashForecast[at];
                if(!known)i=5;
                Item("Forecast closing cash",plan);
                Item("Actual closing cash",month.cash);
                Item("Actual less forecast",month.cash-plan,true);
                if(at==0&&row.collection.tracked&&end.known&&row.basis.known){
                    long ops=end.operations-row.basis.operations-row.collection.expectedOps;
                    long homes=end.housing-row.basis.housing,sales=end.sales-row.basis.sales;
                    long other=month.cash-plan-ops-homes-sales;
                    string key="operations";long delta=ops;
                    void Compare(string label,long amount){if(Math.Abs(amount)>Math.Abs(delta)){delta=amount;key=label;}}
                    Compare("housing",homes);Compare("land sales",sales);Compare("other flows",other);
                    Txt(R(x,y+383,378,22),"Largest cash miss · "+key+"   "+Dollars(delta),13,Gold,true);
                    FirstCloseLink(x,y+406,row,month);
                }
            }else Txt(R(x,y+392,370,25),"No saved estimate for this close",14,Muted);
        }
        void StreetTotals(float x,float y,BlockSale r){
            if(doorBlock==r.number&&doorDay>0){DoorChanges(x,y,r);return;}
            if(collectionPage==r.number&&r.collection.tracked){CollectionHistory(x,y,r);return;}
            if(closeDetail>0&&closeBlock==r.number&&wallet.MonthlyAccounts!=null){
                var detail=Array.Find(wallet.MonthlyAccounts,m=>m.day==closeDetail);
                if(detail.day>0){CloseBreakdown(x,y,r,detail);return;}
            }
            closeDetail=0;
            if(!midnightPending)ReadStreetRevenue(r);
            if(revenuePage==r.number){StreetReceipts(x,y,r);return;}
            var s=Summarize(r.number);
            void Pair(int i,string title,string value){
                Txt(R(x,y+76+i*18,185,21),title,14,Pearl);
                Txt(R(x+187,y+76+i*18,191,21),value,15,Mint,true,2);
            }
            Pair(0,"Street age",$"{wallet.Day-s.first} days   ·   {s.count} stage{(s.count==1?"":"s")}");
            Pair(1,"Occupied frontage  ›",$"{s.occupied} of {s.lots} · {s.occupiedMetres} m");
            if(wallet.Day>=30&&Action(R(x,y+94,378,18),"Monthly changes by address")){
                ShowDoors(r.number,wallet.Day/30*30);return;
            }
            Pair(2,"Families / people / staff",$"{s.households} / {s.residents} / {s.jobs}");
            Pair(3,"Paid frontage",s.front>0?Money(s.front):"Unlinked");
            Pair(4,"Lots and changes",Money(s.land));
            Pair(5,"Linked works",Money(s.shared));
            Pair(6,"Total linked spending",Money(s.paid));
            Pair(7,"Public sale receipts",Money(s.sales));
            Pair(8,"Net spending",Money(s.paid-s.sales));
            Pair(9,"Optional lots",Money(s.optional));
            Pair(10,"Street tax / mo   ›",midnightPending?"…":Money(hereTax.Total+hereLand));
            if(!midnightPending&&Action(R(x,y+256,378,20),"Nine tax groups and the city land levy")){revenuePage=r.number;return;}
            var history=wallet.MonthlyAccounts;
            void CloseRow(int row,string day,string ops,string debt,string net,long? balance=null){
                float top=y+300+row*21;
                var ink=row==0?Gold:Pearl;
                bool actual=row>0&&debt!="—";
                Txt(R(x,top,72,21),actual?day+"  ›":day,13,ink,true);
                if(actual&&Action(R(x,top,378,21),"Explain city cash for day "+day)){
                    closeBlock=r.number;closeDetail=int.Parse(day);
                }
                Txt(R(x+72,top,100,21),ops,13,ink,true,2);
                Txt(R(x+174,top,98,21),debt,13,ink,true,2);
                Txt(R(x+274,top,104,21),net,13,row==0?Gold:!balance.HasValue?Muted:balance<0?Rose:Mint,true,2);
            }
            if(r.budget.cashForecast is {Length:3}){
                if(Button(R(x,y+278,378,21),compareCloses?"First three closes   ·   View operations  ›":"City closes   ·   HUD is live   ·   Compare cash  ›"))compareCloses=!compareCloses;
                if(compareCloses){
                    CloseRow(0,"City day","Forecast","Actual","Gap");
                    for(int i=0;i<3;i++){
                        int day=(r.day/30+1+i)*30;
                        var m=Array.Find(history??Array.Empty<CityMonth>(),v=>v.day==day);
                        long plan=r.budget.cashForecast[i];
                        CloseRow(i+1,day.ToString(),Dollars(plan),m.day>0?Money(m.cash):"—",m.day>0?Dollars(m.cash-plan):"—",m.day>0?m.cash-plan:null);
                    }
                }
            }else Txt(R(x,y+278,380,22),"City closes   ·   No saved forecast",13,Muted);
            if(!compareCloses||r.budget.cashForecast is not {Length:3}){
                CloseRow(0,"City day","Operations","Debt paid","Net");
                for(int k=0;k<3;k++){
                    int at=(history?.Length??0)-1-k;
                    if(at<0){if(k==0)Txt(R(x,y+325,380,21),"First close pending",14,Pearl);break;}
                    var m=history[at];
                    CloseRow(k+1,m.day.ToString(),Money(m.paid),Money(m.service),Money(m.paid-m.service),m.paid-m.service);
                }
            }
            if(Button(R(x,y+390,116,34),"City cash"))showCash=true;
            if(r.collection.tracked&&Button(R(x+122,y+390,126,34),"Collection"))collectionPage=r.number;
            if(Button(R(x+254,y+390,126,34),"Next stage")){
                for(int i=1;i<wallet.rows.Length;i++){
                    int at=(blockPage+i)%wallet.rows.Length;
                    if(StreetRoot(wallet.rows[at].number)==s.root){blockPage=at;blockTitle=0;break;}
                }
            }
        }
    }
}
