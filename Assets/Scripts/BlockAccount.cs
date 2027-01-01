using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    [Serializable] public struct BlockBudget {
        public bool known;
        public SchoolEstimate school;
        public int nextCitizen,employedAtOrder;
        public CityBill orderRates;
        public int orderDebt,firstOccupied,firstEmpty;
        public BillSite[] serviceQuote;
        public BillSite firstSite;
        public int firstContributor;
        public int plannedStarts,supplied,places,upkeep,scenario,quoted,monthly,shared,sharedMonthly,direct;
        public long housing;
        public long[] cashForecast;
        public long HousingNet(CityState city)=>known?city.HousingRevenue-city.HousingSpending-housing:0;
    }
    [Serializable] public struct BlockFamilies {
        public int cityWorking,cityAdults,cityStudents,cityChildren;
        public int sampled,staying,newHere,lowUp,midUp,down,employed,workingAge,attending,children;
        public long[] prior,current;
        internal void Count(EarningsHistory h){
            if(h.months<3)return;
            staying++;
            if(h.Crossing<0)down++;
            if(h.Crossing>0){if(h.first<3600)lowUp++;else midUp++;}
        }
    }
    public sealed partial class CitySim {
        // Keep the related address at the first close, even after the roster
        // changes. Release the temporary service quote once it has been used.
        internal BillSite[] ServiceQuote(){
            var rates=new List<BillSite>();
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);var t=Tiles[id];
                if(!t.mapped&&CityBill.Group(t.kind) is >=1 and <=6)
                    rates.Add(new BillSite{id=id,kind=t.kind,amount=Catalog.Upkeep(t)});
            }
            return rates.ToArray();
        }
        void FirstContributor(ref BlockSale row){
            ref var b=ref row.budget;
            var (code,impact)=b.orderRates.LargestChange(CurrentBill,State.DebtService-b.orderDebt);
            var quote=b.serviceQuote;b.serviceQuote=null;
            if(impact==0||code==0||code>=19)return;
            var expected=new Dictionary<int,int>();
            if(quote!=null)foreach(var item in quote)if(CityBill.Group(item.kind)==code)expected[item.id]=item.amount;
            var lots=new HashSet<int>(row.lots);
            int largest=0;
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);var t=Tiles[id];
                if(code>=10){
                    if(!lots.Contains(id))continue;
                    int k=Array.IndexOf(row.lots,id);
                    if(row.fees[k]==-1)continue;
                    int amount=TaxBase(t,homeRoll[i])[code-10];
                    if(amount>largest){largest=amount;b.firstContributor=k+1;}
                }else if(quote!=null&&code<=6&&!t.mapped&&CityBill.Group(t.kind)==code){
                    expected.TryGetValue(id,out int prior);
                    int delta=prior-Catalog.Upkeep(t);
                    if(Math.Sign(delta)==Math.Sign(impact)&&Math.Abs(delta)>largest){
                        largest=Math.Abs(delta);b.firstSite=new BillSite{id=id,kind=t.kind,amount=delta};
                    }
                }
            }
        }
        // Match three consecutive month ends at the same home. A wage history
        // brought from another neighborhood is not evidence of local mobility.
        internal BlockFamilies ReadFamilies(BlockSale row,int day){
            var old=row.families;
            var f=new BlockFamilies{sampled=day,prior=old.current,
                cityWorking=Stats.Employed,cityAdults=Stats.Adults,cityStudents=Stats.Students,cityChildren=Stats.SchoolAge};
            var keys=new List<long>();
            for(int k=0;k<row.lots.Length;k++){
                if(row.fees[k]==-1)continue;
                int lot=row.lots[k];
                if((uint)lot>=Count||Tiles[lot].kind!=Kind.Homes||Tiles[lot].build>0)continue;
                var q=Property(lot);
                for(int j=0;j<q.Households;j++){
                    var h=Account(q.Start+j);
                    long key=((long)lot<<32)|(uint)h.Id;
                    keys.Add(key);
                    if(old.current==null||Array.BinarySearch(old.current,key)<0)f.newHere++;
                    else if(old.prior!=null&&Array.BinarySearch(old.prior,key)>=0)f.Count(h.Trend);
                }
                for(int j=0;j<Tiles[lot].people;j++){
                    if(!TryResident(lot,j,out var c))continue;
                    if(c.Age>=18&&c.Age<65){f.workingAge++;if(c.HasJob)f.employed++;}
                    if(c.Age>=6&&c.Age<18){f.children++;if(c.School>=0&&c.ClinicLot<0)f.attending++;}
                }
            }
            keys.Sort();f.current=keys.ToArray();return f;
        }
    }

    public sealed partial class Mayor {
        int accountTab,linkBlock,returnBlock;
        void AccountEdit(Edit edit,bool undo){
            if(wallet.rows==null||edit.ids.Count==0||edit.saleNumber!=0&&(!undo||edit.retired==null))return;
            int page=-1;
            if(!undo){
                bool infrastructure=edit.street;
                for(int j=0;j<edit.ids.Count;j++){
                    int id=edit.ids[j];var t=tiles[id];
                    if(t.kind==Kind.Power||t.kind==Kind.Water||t.kind==Kind.Waste)infrastructure=true;
                    if(!Zoned(edit.before[j].kind))continue;
                    for(int i=0;i<wallet.rows.Length;i++){
                        var r=wallet.rows[i];
                        int k=Array.IndexOf(r.lots,id);
                        if(k<0||r.fees[k]==-1)continue;
                        page=i;break;
                    }
                    if(page>=0)break;
                }
                if(page<0&&infrastructure&&linkBlock!=0){
                    page=Array.FindIndex(wallet.rows,r=>r.number==linkBlock);
                    linkBlock=0;edit.common=true;
                    for(int j=0;j<edit.ids.Count;j++){
                        var t=tiles[edit.ids[j]];var prior=edit.before[j];
                        if(t.lotParent==0)edit.recurring+=Catalog.Upkeep(t);
                        if(prior.lotParent==0)edit.recurring-=Catalog.Upkeep(prior);
                    }
                }
                if(page>=0)edit.block=wallet.rows[page].number;
            }else if(edit.block>0)page=Array.FindIndex(wallet.rows,r=>r.number==edit.block);
            if(page<0)return;
            var rows=(BlockSale[])wallet.rows.Clone();
            ref var b=ref rows[page].budget;
            int sign=undo?-1:1;
            if(edit.common){b.shared+=sign*edit.price;b.sharedMonthly+=sign*edit.recurring;}
            else b.direct+=sign*edit.price;
            wallet.rows=rows;
        }
        void AccountPage(float x,float y,BlockSale r){
            var b=r.budget;var f=r.families;
            void LineAt(int line,string label,string value){
                Txt(R(x,y+76+line*30,230,27),label,14,Pearl);
                Txt(R(x+218,y+76+line*30,160,27),value,15,Mint,true,2);
            }
            if(accountTab==4){
                var q=b.school;int id=q.site-1;
                if((uint)id>=Count||tiles[id].kind!=Kind.School){LineAt(0,"School no longer present","");return;}
                var report=sim.Report(id);
                LineAt(0,"School estimate · "+q.action,Location(id));
                LineAt(1,"Staffed seats · plan / now",$"{q.seats} / {tiles[id].jobs*Catalog.PupilsPerTeacher}");
                LineAt(2,"Payroll · plan / now",Money(q.payroll)+" / "+Money(report.Payroll));
                LineAt(3,"School attendance today",report.Today.Attendance.ToString());
                LineAt(4,"Block pupils · day "+f.sampled,$"{f.attending} / {f.children}");
                LineAt(5,"City net / mo · forecast",Money(q.balance));
                if(wallet.MonthlyAccounts is {Length:>0}){
                    var m=wallet.MonthlyAccounts[^1];LineAt(6,"Last month after debt",AnnualMoney(m.paid-m.service));
                }
                LineAt(7,"City cash · day of purchase",Money(r.opening));
                LineAt(8,"City cash · now",Money(wallet.Money));
                if(Button(R(x,y+385,380,34),"Reconcile city cash"))showCash=true;
                return;
            }
            if(accountTab==1){
                if(!b.known){Txt(R(x,y+100,360,28),"No saved row forecast",15,Pearl);return;}
                if(b.scenario==4)LineAt(0,"Eligible now / after works",$"{r.starts} / {b.plannedStarts} lots");
                else LineAt(0,"Opening supply estimate",$"{b.supplied} lots / {b.places} places");
                LineAt(1,"Forecast "+(b.scenario==0?"row":b.scenario==1?"first half":b.scenario==2?"expansion":b.scenario==4?"linked works":"new supply"),Money(b.quoted)+" · "+Money(b.monthly)+"/mo");
                LineAt(2,"Paid for land and changes",Money(r.cost+b.direct));
                LineAt(3,"Sale receipts",Money(r.now.receipts));
                LineAt(4,"Net direct spending",Money(r.cost+b.direct-r.now.receipts));
                LineAt(5,"Shared infrastructure",Money(b.shared));
                LineAt(6,"Linked upkeep at purchase",Money(b.sharedMonthly+b.upkeep)+"/mo");
                LineAt(7,"Other city edits",AnnualMoney(wallet.editSpend-r.construction-b.direct-b.shared));
                LineAt(8,"City housing payments, net",AnnualMoney(b.HousingNet(wallet)));
                if(r.changes!=null){
                    var first=Array.Find(r.changes,c=>c.age>0);
                    if(first.age>0)LineAt(9,"First change · Lot "+(first.title+1),"Day "+first.age+" · "+first.permit);
                }
                if(Button(R(x,y+385,380,34),linkBlock==r.number?"Cancel next shared purchase":"Link next road or utility edit",linkBlock==r.number))
                    linkBlock=linkBlock==r.number?0:r.number;
            }else{
                if(!r.HasHomes){
                    int k=Array.FindIndex(r.lots,id=>(uint)id<Count&&Catalog.Business(tiles[id].kind)&&r.fees[Array.IndexOf(r.lots,id)]!=-1);
                    if(k>=0){
                        int id=r.lots[k];WorkplaceCard(x+37,y+82,id,tiles[id],r.number);
                        if(Button(R(x,y+382,380,35),"View workplaces on street")){blockTitle=k;streetFocus=true;}
                    }else Txt(R(x,y+106,347,24),"No active workplaces",14,Pearl);
                    return;
                }
                if(f.sampled==0&&r.HasHomes){Txt(R(x,y+104,370,27),"First household reading at month end",15,Pearl);return;}
                LineAt(0,"Monthly sample","Day "+f.sampled);
                LineAt(1,"Residents working",$"{f.employed} / {f.workingAge}");
                LineAt(2,"School attendance",$"{f.attending} / {f.children}");
                LineAt(3,"City workers / adults",$"{f.cityWorking:N0} / {f.cityAdults:N0}");
                LineAt(9,"City students / school age",$"{f.cityStudents:N0} / {f.cityChildren:N0}");
                LineAt(4,"New to this address",f.newHere.ToString());
                LineAt(5,"Three months here",f.staying.ToString());
                if(f.staying>=3){
                    LineAt(6,"Low to higher wages",f.lowUp.ToString());
                    LineAt(7,"Middle to high wages",f.midUp.ToString());
                    LineAt(8,"Dropped a wage band",f.down.ToString());
                }else Txt(R(x,y+286,366,40),"Needs 3 continuing households for wage changes",14,Gold);
                if(Button(R(x,y+385,380,34),"See wage changes on map")){
                    returnBlock=r.number;Open(Panel.Layers);extraLayers=wageMap=true;layer=Layer.Mobility;
                    insightRevision=-1;RefreshMap();GoToLot(r.lots[0],245);
                }
            }
        }
    }
}
