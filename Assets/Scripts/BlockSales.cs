using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    [Serializable] public struct BlockReading {
        public int sold,building,occupied,residents,jobs,receipts,missing;
    }
    [Serializable] public struct ListingChange {
        public int title,age,capacity;
        public Permit permit;
    }
    [Serializable] public struct BlockSale {
        public BlockBudget budget;
        public CashBasis basis;
        public DeferredTitle[] deferred;
        public int[] lastOffers;
        public string stageNotice;
        public int parentBlock,paidFrontage;
        public bool replacement;
        public BlockFamilies families;
        public ListingChange[] changes;
        public int day,cost,opening,forecast,number;
        public int debt,reserve;
        public long operating,interest,landSales,tax;
        public bool tracked;
        public Kind kind;
        public Kind[] uses;
        public Kind Use(int index)=>uses!=null&&(uint)index<uses.Length?uses[index]:kind;
        public bool HasHomes=>kind==Kind.Homes||uses!=null&&Array.IndexOf(uses,Kind.Homes)>=0;
        public int[] lots,fees;
        public Permit[] expected;
        public int[] saleDays;
        public int starts;
        public long construction;
        public BlockReading now,month,quarter;
    }
    public sealed partial class CityState {
        public BlockSale[] rows;
        public int saleCash,rowNumber;
        public long editSpend;
        public long paidOperations,paidInterest,landProceeds,accruedTax;
    }
    public sealed partial class CitySim {
        // Never mutate an array held by a pending autosave.
        void SettleBlocks(int day){
            if(State.rows==null||State.rows.Length==0)return;
            var rows=(BlockSale[])State.rows.Clone();
            for(int j=0;j<rows.Length;j++){
                ref var r=ref rows[j];
                int age=day-r.day;
                if(age<=0||r.lots==null||r.fees==null||r.lots.Length!=r.fees.Length)continue;
                var reading=new BlockReading{receipts=r.now.receipts,sold=r.now.sold};
                bool changed=false,dated=false;
                System.Collections.Generic.List<ListingChange> updates=null;
                for(int k=0;k<r.lots.Length;k++){
                    int id=r.lots[k];if((uint)id>=Tiles.Length)continue;
                    var t=Tiles[id];
                    if(t.kind!=r.Use(k)||t.lotParent!=0||r.fees[k]==-1){
                        reading.missing++;
                        if(r.fees[k]!=-1){
                            if(!changed)r.fees=(int[])r.fees.Clone();
                            changed=true;r.fees[k]=-1;
                        }
                        continue;
                    }
                    if(r.changes!=null&&(r.fees[k]>0||r.fees[k]==-2)){
                        int prior=r.changes.Length-1;
                        while(prior>=0&&r.changes[prior].title!=k)prior--;
                        var reason=t.level==0?WaitingOn(id,out _):Permit.Ready;
                        int size=OpeningSize(t);
                        if(prior<0||r.changes[prior].permit!=reason||r.changes[prior].capacity!=size){
                            updates??=new(r.changes);
                            updates.Add(new ListingChange{title=k,age=age,capacity=size,permit=reason});
                        }
                    }
                    if(t.level==0)continue;
                    if(r.fees[k]>0||r.fees[k]==-2){
                        if(!changed)r.fees=(int[])r.fees.Clone();
                        changed=true;
                        int receipt=age<=90&&r.fees[k]>0?State.ApplyCash(r.fees[k]):0;
                        State.landProceeds+=receipt;
                        State.saleCash+=receipt;reading.receipts+=receipt;
                        r.fees[k]=0;reading.sold++;
                        if(r.saleDays!=null&&k<r.saleDays.Length){
                            if(!dated)r.saleDays=(int[])r.saleDays.Clone();
                            dated=true;r.saleDays[k]=age;
                        }
                    }
                    if(t.build>0)reading.building++;
                    else{
                        if(t.people+t.jobs>0)reading.occupied++;
                        if(t.kind==Kind.Homes)reading.residents+=t.people;
                        reading.jobs+=Catalog.FilledJobs(t);
                    }
                }
                if(updates!=null)r.changes=updates.ToArray();
                r.now=reading;
                if(day%30==0&&r.HasHomes)r.families=ReadFamilies(r,day);
                if(age==30)r.month=reading;
                if(age==90)r.quarter=reading;
            }
            State.rows=rows;
        }
    }
    public sealed partial class Mayor {
        int blockPage,blockTitle,changePage;
        // A replacement at the same address must not inherit an earlier sale.
        void UpdateTitles(Edit edit,bool undo){
            if(wallet.rows==null||edit.ids.Count==0)return;
            if(undo&&edit.retired==null)return;
            System.Collections.Generic.HashSet<int> removed=null;
            if(!undo){
                for(int i=0;i<edit.ids.Count;i++){
                    int id=edit.ids[i];var before=edit.before[i];
                    if(!Zoned(before.kind)||before.lotParent!=0)continue;
                    if(tiles[id].kind!=before.kind||tiles[id].lotParent!=0||id==edit.divided)
                        (removed??=new()).Add(id);
                }
                if(removed==null)return;
            }
            var rows=(BlockSale[])wallet.rows.Clone();
            for(int i=0;i<rows.Length;i++){
                ref var r=ref rows[i];
                if(undo){
                    foreach(var mark in edit.retired)if(mark.row==r.number){
                        r.fees=(int[])r.fees.Clone();r.fees[mark.index]=mark.fee;
                    }
                    continue;
                }
                bool copied=false;
                for(int k=0;k<r.lots.Length;k++)if(r.fees[k]!=-1&&removed.Contains(r.lots[k])){
                    (edit.retired??=new()).Add((r.number,k,r.fees[k]));
                    if(!copied)r.fees=(int[])r.fees.Clone();
                    copied=true;r.fees[k]=-1;
                }
            }
            wallet.rows=rows;
            // The change fee belongs to the original order. Follow new titles
            // separately, without a second land recovery or upfront charge.
            if(!undo&&edit.retired!=null&&edit.saleNumber==0&&edit.block>0&&
                (edit.divided>=0||edit.ids.Exists(id=>removed.Contains(id)&&Catalog.ForSale(tiles[id])))){
                var next=new Edit{ids=edit.divided>=0?edit.ids:edit.ids.FindAll(removed.Contains)};
                TrackBlock(next);
                if(next.saleNumber!=0){
                    edit.saleNumber=next.saleNumber;
                    wallet.rows[0].parentBlock=edit.block;
                    wallet.rows[0].replacement=true;
                }
            }
        }
        void TrackBlock(Edit edit,bool proposal=false){
            var ids=edit.ids.FindAll(id=>Zoned(tiles[id].kind)&&tiles[id].lotParent==0&&tiles[id].level==0);
            if(ids.Count==0)return;
            var r=new BlockSale{basis=CashBasis.At(wallet),day=wallet.Day,kind=tiles[ids[0]].kind,cost=edit.price,opening=wallet.Money,
                tracked=true,operating=wallet.paidOperations,interest=wallet.paidInterest,tax=wallet.accruedTax,
                debt=wallet.Debt,reserve=wallet.Reserve,landSales=wallet.landProceeds,
                number=++wallet.rowNumber,lots=ids.ToArray(),fees=new int[ids.Count]};
            Kind first=r.kind;
            if(ids.Exists(id=>tiles[id].kind!=first))r.uses=ids.ConvertAll(id=>tiles[id].kind).ToArray();
            r.changes=new ListingChange[ids.Count];r.expected=new Permit[ids.Count];r.saleDays=new int[ids.Count];
            r.construction=wallet.editSpend+edit.price;
            var order=new System.Collections.Generic.List<int>();
            for(int i=0;i<ids.Count;i++)order.Add(i);
            order.Sort((a,b)=>DraftRank(tiles[ids[a]],ids[a]).CompareTo(DraftRank(tiles[ids[b]],ids[b])));
            drafts.Clear();
            foreach(int i in order){
                var t=tiles[ids[i]];
                int index=-1;
                if(proposal)for(int j=0;j<reviewTiles.Count;j++)if(RowId(j)==ids[i]){index=j;break;}
                r.expected[i]=index>=0?QuotePermit(index):DraftPermit(t,Footprint.At(ids[i],t),out _,out _,out _);
                r.changes[i]=new ListingChange{title=i,permit=r.expected[i],capacity=CitySim.OpeningSize(t)};
                if(r.expected[i]==Permit.Ready||r.expected[i]==Permit.Review)r.starts++;
            }
            int remaining=edit.price/4;
            for(int i=0;i<ids.Count;i++){
                var t=tiles[ids[i]];
                r.forecast+=CitySim.OpeningSize(t);
                // Sale is a partial recovery of zoning expense. No payment for resale.
                r.fees[i]=Math.Min(remaining,Math.Max(1,Catalog.Price(t)/4));remaining-=r.fees[i];
                if(r.fees[i]==0)r.fees[i]=-2; // Pending sale with no recovery
            }
            if(proposal){
                r.parentBlock=resumedFrom;
                if(frontageEdit!=null&&frontageEdit==RecentFrontage()){
                    r.paidFrontage=frontageEdit.price;frontageEdit.block=r.number;
                }
                r.deferred=DeferredLots();
                if(r.deferred!=null)ReadOffers(ref r);
                var estimate=EstimateStage(works.active?4:stageChoice);
                int basis=works.active?4:estimate.unavailable?0:stageChoice;
                if(estimate.unavailable)estimate=EstimateStage(0);
                r.budget=new BlockBudget{known=true,school=schoolQuote,scenario=basis,quoted=estimate.capital,monthly=estimate.monthly,
                    plannedStarts=QuoteStarts,supplied=servedTitles,places=servedPlaces,upkeep=reviewUpkeep,housing=wallet.HousingRevenue-wallet.HousingSpending};
            }
            edit.saleNumber=r.number;
            var prior=wallet.rows;
            var rows=new BlockSale[(prior?.Length??0)+1];rows[0]=r;
            if(prior!=null)Array.Copy(prior,0,rows,1,prior.Length);
            wallet.rows=rows;blockPage=0;blockTitle=proposal?Mathf.Max(0,ids.IndexOf(RowId(rowIndex))):0;
        }
        void ReverseBlock(int number){
            if(number==0||wallet.rows==null)return;
            foreach(var previous in history)if(previous.block==number&&!previous.common&&previous.street)previous.block=0;
            foreach(var row in wallet.rows)if(row.number==number){
                wallet.landProceeds-=row.now.receipts;wallet.Money-=row.now.receipts;wallet.saleCash-=row.now.receipts;break;
            }
            wallet.rows=Array.FindAll(wallet.rows,r=>r.number!=number);blockPage=0;
        }
        void BlockSheet(){
            var rows=wallet.rows;
            if(rows==null||rows.Length==0)return;
            if(showCash){CashSheet(rows[Mathf.Clamp(blockPage,0,rows.Length-1)].basis,true);return;}
            float x=24,y=110;
            Card(R(x,y,418,HasStage(rows[Mathf.Clamp(blockPage,0,rows.Length-1)])?510:456));x+=17;y+=14;
            blockPage=Mathf.Clamp(blockPage,0,rows.Length-1);
            if(Button(R(x+296,y,38,31),"‹")&&blockPage>0)blockPage--;
            if(Button(R(x+340,y,38,31),"›")&&blockPage+1<rows.Length)blockPage++;
            var r=rows[blockPage];int age=wallet.Day-r.day;
            Txt(R(x,y,212,32),$"Block {r.number}  ·  {(r.uses==null?r.kind.ToString():"Mixed")}  ·  Day {age}",15,White,true);
            if(Button(R(x+215,y,75,31),"Street")){streetFocus=true;return;}
            int tabs=r.budget.school.site>0?5:4;
            if(accountTab>=tabs)accountTab=0;
            float step=384f/tabs;
            for(int tab=0;tab<tabs;tab++)
                if(Button(R(x+tab*step,y+34,step-3,29),tab==0?"Sales":tab==1?"Ledger":tab==3?"Stages":tab==4?"School":"People",tab==accountTab))accountTab=tab;
            if(HasStage(r)){
                bool changed=!string.IsNullOrEmpty(r.stageNotice);
                if(changed&&Button(R(x+343,y+448,37,35),"×"))DismissOffers(blockPage);
                if(Button(R(x,y+448,changed?338:380,35),changed?r.stageNotice:"Review "+r.deferred.Length+" deferred lots  ›")){
                    if(ResumeStage(r))DismissOffers(blockPage);
                    return;
                }
            }
            if(accountTab==3){StreetTotals(x,y,r);return;}
            if(accountTab!=0){AccountPage(x,y,r);return;}
            Txt(R(x,y+64,380,24),$"{r.lots.Length} lots  ·  {r.starts} eligible at sale / {r.forecast} capacity  ·  {Money(r.cost)} paid",14,Pearl);
            Txt(R(x,y+90,380,23),"Day          Sold       Building       In use      People / jobs",13,Muted);
            void LineAt(string label,BlockReading b,int top){
                Txt(R(x,y+top,65,24),label,14,White,true);
                Txt(R(x+77,y+top,50,24),b.sold.ToString(),14,Mint);
                Txt(R(x+151,y+top,63,24),b.building.ToString(),14,Pearl);
                Txt(R(x+237,y+top,53,24),b.occupied.ToString(),14,Pearl);
                Txt(R(x+310,y+top,80,24),$"{b.residents} / {b.jobs}",14,Pearl);
            }
            LineAt("Now",r.now,112);
            if(age>30)LineAt("30",r.month,136);
            if(age>90)LineAt("90",r.quarter,160);
            Fill(R(x,y+186,380,1),Line);
            Txt(R(x,y+198,380,28),$"Sale receipts {Money(r.now.receipts)}   ·   Net cost {Money(r.cost-r.now.receipts)}",16,Gold,true);
            if(r.tracked){
                long tax=(wallet.accruedTax-r.tax)/30;
                long ops=wallet.paidOperations-r.operating-tax;
                long finance=(long)wallet.Debt-r.debt-(wallet.paidInterest-r.interest);
                long transfer=(long)r.reserve-wallet.Reserve;
                long sales=wallet.landProceeds-r.landSales;
                long spend=wallet.editSpend-r.construction;
                long rest=r.basis.known?r.basis.Unexplained(wallet):spend+wallet.Money-(long)r.opening+r.cost-tax-ops-finance-transfer-sales-r.budget.HousingNet(wallet);
                Txt(R(x,y+232,380,22),$"City cash   {Money(r.opening)}  →  {Money(wallet.Money)}    ·    Sales {sales:N0}",14,Pearl,true);
                Txt(R(x,y+258,380,22),$"Taxes {tax:N0}    ·    Other operations {ops:N0}",14,Pearl);
                Txt(R(x,y+284,380,22),$"Net financing {finance:N0}    ·    Reserve transfers {transfer:N0}",14,Pearl);
                if(Button(R(x,y+307,380,26),r.basis.known?$"Housing {Dollars(r.budget.HousingNet(wallet))}  ·  Other {Dollars(rest)}  ›":"Cash details unavailable for older order"))showCash=true;
            }else Txt(R(x,y+232,380,24),"Cash history unavailable for this older order.",13,Muted);
            if(r.lots.Length==0)return;
            int n=r.lots.Length;
            blockTitle=Mathf.Clamp(blockTitle,0,n-1);
            if(Button(R(x,y+383,38,33),"‹"))blockTitle=(blockTitle+n-1)%n;
            if(Button(R(x+342,y+383,38,33),"›"))blockTitle=(blockTitle+1)%n;
            int k=blockTitle,id=r.lots[k];
            bool pending=(r.fees[k]>0||r.fees[k]==-2)&&(uint)id<tiles.Length&&tiles[id].kind==r.Use(k)&&tiles[id].level==0;
            string then=r.expected==null||r.expected.Length!=n?"Forecast unavailable":
                $"Expected {r.starts} starts · Lot {k+1}/{n} · "+(r.expected[k]==Permit.Both?"Power + water":r.expected[k].ToString());
            if(r.changes!=null&&r.changes.Length>0){
                var entries=Array.FindAll(r.changes,e=>e.title==k);
                if(entries.Length>0){
                    changePage=Mathf.Clamp(changePage,0,entries.Length-1);
                    var entry=entries[changePage];
                    string status=entry.permit switch{
                        Permit.Both=>"Power + water",Permit.Size=>"Too large",Permit.Demand=>"Low demand",
                        Permit.Road=>"No road",Permit.Review=>"In review",_=>Short(entry.permit)};
                    then=$"Lot {k+1}  ·  Day {entry.age}  ·  {status}  ·  Capacity {entry.capacity}";
                    if(entries.Length>1&&Button(R(x+322,y+343,58,32),$"{changePage+1}/{entries.Length} ›"))
                        changePage=(changePage+1)%entries.Length;
                }
            }
            Txt(R(x,y+344,320,30),then,13,Pearl,true);
            var slot=R(x+44,y+383,292,33);
            if(pending){
                if(Button(slot,"Inspect waiting property   ›"))Watch(id);
            }else Txt(slot,r.fees[k]==-1?"Title retired":r.saleDays!=null&&k<r.saleDays.Length&&r.saleDays[k]>0?
                $"Sold on day {r.saleDays[k]}":"Sold",14,Mint,true,1);
        }
    }
}
