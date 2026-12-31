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
        void StreetTotals(float x,float y,BlockSale r){
            var s=Summarize(r.number);
            void Pair(int i,string title,string value){
                Txt(R(x,y+76+i*22,206,25),title,14,Pearl);
                Txt(R(x+181,y+76+i*22,197,25),value,15,Mint,true,2);
            }
            Pair(0,"Street age",$"{wallet.Day-s.first} days   ·   {s.count} stages");
            Pair(1,"Occupied lots / frontage",$"{s.occupied} of {s.lots} · {s.occupiedMetres} m");
            Pair(2,"Households / people / staff",$"{s.households} / {s.residents} / {s.jobs}");
            Pair(3,"Paid frontage",s.front>0?Money(s.front):"Unlinked");
            Pair(4,"Lots and changes",Money(s.land));
            Pair(5,"Linked works",Money(s.shared));
            Pair(6,"Total linked spending",Money(s.paid));
            Pair(7,"Public sale receipts",Money(s.sales));
            Pair(8,"Net spending",Money(s.paid-s.sales));
            Pair(9,"Optional lots",Money(s.optional));
            Pair(10,"Est. business tax / mo",Money(StreetTax(r.number)));
            var history=wallet.MonthlyAccounts;
            for(int k=0;k<3;k++){
                int at=(history?.Length??0)-1-k;
                if(at<0){if(k==0)Pair(11,"City totals","No settled month");break;}
                var m=history[at];
                Pair(11+k,$"D{m.day} city · ops / debt / net",Money(m.paid)+" / "+Money(-m.service)+" / "+Money(m.paid-m.service));
            }
            if(Button(R(x,y+390,184,34),"City cash details"))showCash=true;
            if(Button(R(x+192,y+390,188,34),"Next linked stage")){
                for(int i=1;i<wallet.rows.Length;i++){
                    int at=(blockPage+i)%wallet.rows.Length;
                    if(StreetRoot(wallet.rows[at].number)==s.root){blockPage=at;blockTitle=0;break;}
                }
            }
        }
    }
}
