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
                    if(ParcelBook.For(tiles).sites.TryGetValue(id,out var site))s.occupiedMetres+=site.FrontMetres;
                }
                if(HasStage(b))foreach(var d in b.deferred)s.optional+=Catalog.Price(d.plan);
            }
            return s;
        }
        int StreetTax(int number){
            var basis=new TaxBands();int root=StreetRoot(number);
            var seen=new System.Collections.Generic.HashSet<int>();
            foreach(var row in wallet.rows)if(StreetRoot(row.number)==root)
                for(int k=0;k<row.lots.Length;k++){
                    int id=row.lots[k];
                    if(row.fees[k]==-1||(uint)id>=tiles.Length||!seen.Add(id))continue;
                    Tile t=tiles[id];
                    if(Catalog.Business(t.kind)||Catalog.Mixed(t))
                        basis.AddBusiness(t,Catalog.FilledJobs(t)*(Catalog.Mixed(t)?Catalog.ShopTaxYield(t):Catalog.TaxYield(t)));
                }
            return basis.Collect(wallet.Rates).Total;
        }
        bool compareCloses;
        int closeDetail,closeBlock;
        void CloseBreakdown(float x,float y,BlockSale row,CityMonth month){
            var end=month.settled;
            var prior=Array.Find(wallet.MonthlyAccounts,m=>m.day==month.day-30);
            var start=prior.settled;
            if(month.day==30&&!start.known)start=wallet.accountStart;
            Txt(R(x,y+70,249,27),"City close · Day "+month.day,16,Gold,true);
            if(Button(R(x+260,y+69,118,29),"‹  Stages")){closeDetail=0;return;}
            int i=0;
            void Item(string title,long amount,bool key=false){
                float top=y+96+i++*18;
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
                    Txt(R(x,y+407,378,23),"Largest change · "+key+"   "+Dollars(delta),13,Gold,true);
                }
            }else Txt(R(x,y+392,370,25),"No saved estimate for this close",14,Muted);
        }
        void StreetTotals(float x,float y,BlockSale r){
            if(collectionPage==r.number&&r.collection.tracked){CollectionHistory(x,y,r);return;}
            if(closeDetail>0&&closeBlock==r.number&&wallet.MonthlyAccounts!=null){
                var detail=Array.Find(wallet.MonthlyAccounts,m=>m.day==closeDetail);
                if(detail.day>0){CloseBreakdown(x,y,r,detail);return;}
            }
            closeDetail=0;
            var s=Summarize(r.number);
            void Pair(int i,string title,string value){
                Txt(R(x,y+76+i*20,185,21),title,14,Pearl);
                Txt(R(x+187,y+76+i*20,191,21),value,15,Mint,true,2);
            }
            Pair(0,"Street age",$"{wallet.Day-s.first} days   ·   {s.count} stage{(s.count==1?"":"s")}");
            Pair(1,"Occupied lots / frontage",$"{s.occupied} of {s.lots} · {s.occupiedMetres} m");
            Pair(2,"Families / people / staff",$"{s.households} / {s.residents} / {s.jobs}");
            Pair(3,"Paid frontage",s.front>0?Money(s.front):"Unlinked");
            Pair(4,"Lots and changes",Money(s.land));
            Pair(5,"Linked works",Money(s.shared));
            Pair(6,"Total linked spending",Money(s.paid));
            Pair(7,"Public sale receipts",Money(s.sales));
            Pair(8,"Net spending",Money(s.paid-s.sales));
            Pair(9,"Optional lots",Money(s.optional));
            Pair(10,"Est. business tax / mo",Money(StreetTax(r.number)));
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
