using System;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    [Serializable] public struct BlockReading {
        public int sold,building,occupied,residents,jobs,receipts,missing;
    }
    [Serializable] public struct BlockSale {
        public int day,cost,opening,forecast,number;
        public Kind kind;
        public int[] lots,fees;
        public BlockReading now,month,quarter;
    }
    public sealed partial class CityState {
        public BlockSale[] rows;
        public int saleCash,rowNumber;
    }
    public sealed partial class CitySim {
        // Never mutate an array held by a pending autosave.
        void SettleBlocks(int day){
            if(State.rows==null||State.rows.Length==0)return;
            var rows=(BlockSale[])State.rows.Clone();
            for(int j=0;j<rows.Length;j++){
                ref var r=ref rows[j];
                int age=day-r.day;
                if(age>90||age<=0||r.lots==null||r.fees==null||r.lots.Length!=r.fees.Length)continue;
                var reading=new BlockReading{receipts=r.now.receipts,sold=r.now.sold};
                bool changed=false;
                for(int k=0;k<r.lots.Length;k++){
                    int id=r.lots[k];if((uint)id>=Tiles.Length)continue;
                    var t=Tiles[id];
                    if(t.kind!=r.kind||t.lotParent!=0||r.fees[k]<0){
                        reading.missing++;
                        if(r.fees[k]>=0){
                            if(!changed)r.fees=(int[])r.fees.Clone();
                            changed=true;r.fees[k]=-1;
                        }
                        continue;
                    }
                    if(t.level==0)continue;
                    if(r.fees[k]>0){
                        if(!changed)r.fees=(int[])r.fees.Clone();
                        changed=true;
                        int receipt=State.ApplyCash(r.fees[k]);
                        State.saleCash+=receipt;reading.receipts+=receipt;
                        r.fees[k]=0;reading.sold++;
                    }
                    if(t.build>0)reading.building++;
                    else{
                        if(t.people+t.jobs>0)reading.occupied++;
                        if(t.kind==Kind.Homes)reading.residents+=t.people;
                        reading.jobs+=t.jobs;
                    }
                }
                r.now=reading;
                if(age==30)r.month=reading;
                if(age==90)r.quarter=reading;
            }
            State.rows=rows;
        }
    }
    public sealed partial class Mayor {
        int blockPage;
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
                if(wallet.Day-r.day>90)continue;
                if(undo){
                    foreach(var mark in edit.retired)if(mark.row==r.number){
                        r.fees=(int[])r.fees.Clone();r.fees[mark.index]=mark.fee;
                    }
                    continue;
                }
                bool copied=false;
                for(int k=0;k<r.lots.Length;k++)if(r.fees[k]>=0&&removed.Contains(r.lots[k])){
                    (edit.retired??=new()).Add((r.number,k,r.fees[k]));
                    if(!copied)r.fees=(int[])r.fees.Clone();
                    copied=true;r.fees[k]=-1;
                }
            }
            wallet.rows=rows;
        }
        void TrackBlock(Edit edit){
            var ids=edit.ids.FindAll(id=>Zoned(tiles[id].kind)&&tiles[id].lotParent==0&&tiles[id].level==0);
            if(ids.Count==0)return;
            var r=new BlockSale{day=wallet.Day,kind=tiles[ids[0]].kind,cost=edit.price,opening=wallet.Money,
                number=++wallet.rowNumber,lots=ids.ToArray(),fees=new int[ids.Count]};
            int remaining=edit.price/4;
            for(int i=0;i<ids.Count;i++){
                var t=tiles[ids[i]];
                r.forecast+=CitySim.OpeningSize(t);
                // Sale is a partial recovery of zoning expense. No payment for resale.
                r.fees[i]=Math.Min(remaining,Math.Max(1,Catalog.Price(t)/4));remaining-=r.fees[i];
            }
            edit.saleNumber=r.number;
            var prior=wallet.rows;
            var rows=new BlockSale[(prior?.Length??0)+1];rows[0]=r;
            if(prior!=null)Array.Copy(prior,0,rows,1,prior.Length);
            wallet.rows=rows;blockPage=0;
        }
        void ReverseBlock(int number){
            if(number==0||wallet.rows==null)return;
            foreach(var row in wallet.rows)if(row.number==number){
                wallet.Money-=row.now.receipts;wallet.saleCash-=row.now.receipts;break;
            }
            wallet.rows=Array.FindAll(wallet.rows,r=>r.number!=number);blockPage=0;
        }
        void BlockSheet(){
            var rows=wallet.rows;
            if(rows==null||rows.Length==0)return;
            float x=24,y=110;
            Card(R(x,y,418,383));x+=17;y+=14;
            blockPage=Mathf.Clamp(blockPage,0,rows.Length-1);
            if(Button(R(x+296,y,38,31),"‹")&&blockPage>0)blockPage--;
            if(Button(R(x+340,y,38,31),"›")&&blockPage+1<rows.Length)blockPage++;
            var r=rows[blockPage];int age=wallet.Day-r.day;
            Txt(R(x,y,290,32),$"Block {r.number}   ·   {r.kind}   ·   Day {age}",18,White,true);
            Txt(R(x,y+37,380,24),$"{r.lots.Length} titles   ·   Opening demand {r.forecast}   ·   {Money(r.cost)} paid",14,Pearl);
            Txt(R(x,y+67,380,23),"Day          Sold       Building       In use      People / jobs",13,Muted);
            void LineAt(string label,BlockReading b,int top){
                Txt(R(x,y+top,65,24),label,14,White,true);
                Txt(R(x+77,y+top,50,24),b.sold.ToString(),14,Mint);
                Txt(R(x+151,y+top,63,24),b.building.ToString(),14,Pearl);
                Txt(R(x+237,y+top,53,24),b.occupied.ToString(),14,Pearl);
                Txt(R(x+310,y+top,80,24),$"{b.residents} / {b.jobs}",14,Pearl);
            }
            LineAt(age>=90?"Final":"Now",r.now,95);
            if(age>=30)LineAt("30",r.month,123);
            if(age>=90)LineAt("90",r.quarter,151);
            Fill(R(x,y+186,380,1),Line);
            Txt(R(x,y+198,380,28),$"Sale receipts {Money(r.now.receipts)}   ·   Net cost {Money(r.cost-r.now.receipts)}",16,Gold,true);
            Txt(R(x,y+232,380,24),"One payment per title during its first 90 days.",13,Muted);
            Txt(R(x,y+258,380,24),$"Other cash changes {Money(wallet.Money-r.opening+r.cost-r.now.receipts)}",14,Pearl);
            int target=-1;
            for(int k=0;k<r.lots.Length;k++)if(r.fees[k]>0&&(uint)r.lots[k]<tiles.Length&&tiles[r.lots[k]].kind==r.kind&&tiles[r.lots[k]].level==0){target=k;break;}
            if(target>=0&&Button(R(x,y+300,378,34),"Inspect waiting property   ›"))Watch(r.lots[target]);
            if(target<0)Txt(R(x,y+300,378,30),$"No waiting titles   ·   {r.now.missing} removed",14,Mint);
        }
    }
}
