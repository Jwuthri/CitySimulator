using System;
using UnityEngine;
namespace Haven {
    [Serializable] public struct CollectionReading {
        public int day,need,served,staff,monthly,payroll,firstMiss,priorMissed;
        public long waiting;
    }
    [Serializable] public struct StreetCollection {
        public bool tracked,yardRemoved;
        public long expectedOps;
        public int plannedHires,promised,load,yard,hireCost,firstStaffDay,firstStaffCost,firstPayroll,priorStreet,priorMissed;
        public CollectionReading opening,week,month;
    }
    public sealed partial class CitySim {
        internal int StreetMisses(BlockSale row){
            int missed=0;
            if(row.lots==null||row.fees==null)return 0;
            for(int i=0;i<Math.Min(row.lots.Length,row.fees.Length);i++){
                int id=row.lots[i];
                if(row.fees[i]==-1||(uint)id>=Tiles.Length)continue;
                var t=Tiles[id];
                if(t.kind==row.Use(i)&&t.lotParent==0)
                    missed+=Math.Max(0,Catalog.ServiceDemand(t,Kind.Waste)-t.coverage.x);
            }
            return missed;
        }
        // Value snapshots belong to the purchase. They never follow a new
        // building that happens to reuse a demolished title.
        void ReadCollection(ref BlockSale row,int day){
            ref var trial=ref row.collection;
            if(!trial.tracked||trial.month.day>0)return;
            int yard=trial.yard-1;
            var reading=new CollectionReading{day=day};
            if(!trial.yardRemoved&&(uint)yard<Tiles.Length&&Tiles[yard].kind==Kind.Waste){
                var t=Tiles[yard];
                reading.staff=t.jobs;
                reading.monthly=Catalog.Upkeep(t);reading.payroll=Report(yard).Payroll;
                if(t.build==0&&t.jobs>0&&trial.firstStaffDay==0){
                    trial.firstStaffDay=day;trial.firstStaffCost=reading.monthly;trial.firstPayroll=reading.payroll;
                }
            }
            int age=day-trial.opening.day;
            if(trial.opening.day!=0&&age!=7&&age!=30)return;
            for(int i=0;i<row.lots.Length;i++){
                int id=row.lots[i];
                if(row.fees[i]==-1||(uint)id>=Tiles.Length)continue;
                var t=Tiles[id];
                if(t.kind!=row.Use(i)||t.lotParent!=0)continue;
                int need=Catalog.ServiceDemand(t,Kind.Waste);
                reading.need+=need;reading.served+=t.coverage.x;reading.waiting+=t.refuse;
                if(reading.firstMiss==0&&(need>t.coverage.x||t.refuse>0))reading.firstMiss=i+1;
            }
            if(trial.priorStreet>0){
                reading.priorMissed=-1;
                foreach(var other in State.rows)if(other.number==trial.priorStreet){
                    reading.priorMissed=StreetMisses(other);break;
                }
            }
            if(trial.opening.day==0){
                if(reading.need>0)trial.opening=reading;
            }else if(age==7)trial.week=reading;
            else trial.month=reading;
        }
    }
    public sealed partial class Mayor {
        int collectionPage;
        void CollectionHistory(float x,float y,BlockSale r){
            var c=r.collection;
            Txt(R(x,y+70,254,31),"Collection · first 30 days",16,Gold,true);
            if(Button(R(x+265,y+70,113,31),"‹  Totals")){collectionPage=0;return;}
            Txt(R(x,y+108,378,26),$"Plan at occupancy   {c.promised} / {c.load} units",15,White,true);
            Txt(R(x,y+138,378,22),"Day       Served / need       Missed       Pile     Pay/mo",13,Muted);
            void Show(float top,CollectionReading v,string label){
                if(v.day==0){Txt(R(x,y+top,378,24),label+" pending",14,Muted);return;}
                Txt(R(x,y+top,56,24),v.day.ToString(),14,Pearl);
                Txt(R(x+55,y+top,116,24),$"{v.served} / {v.need}",14,Mint,true);
                Txt(R(x+175,y+top,63,24),(v.need-v.served).ToString(),14,v.need>v.served?Rose:Pearl);
                Txt(R(x+241,y+top,76,24),v.waiting.ToString("N0"),14,Gold);
                Txt(R(x+311,y+top,65,24),c.yard>0?Money(v.payroll):"—",14,Pearl);
            }
            Show(164,c.opening,"First demand");Show(193,c.week,"Day 7");Show(222,c.month,"Day 30");
            string cost=c.firstStaffDay>0?$"Day {c.firstStaffDay} · Pay {Money(c.firstPayroll)} · Upkeep {Money(c.firstStaffCost)}/mo":"First crew pending";
            Txt(R(x,y+255,378,24),c.yardRemoved?"Linked yard removed":c.yard>0?cost:"No linked yard",14,Pearl);
            if(c.hireCost>0)Txt(R(x,y+278,378,21),$"With {Math.Max(1,c.plannedHires)} added staff   {Money(c.hireCost)}/mo",14,Muted);
            if(c.priorStreet>0){
                string Miss(CollectionReading v)=>v.day==0||v.priorMissed<0?"—":v.priorMissed.ToString();
                Txt(R(x,y+298,378,21),$"Street {c.priorStreet} misses   {c.priorMissed} before  ›  {Miss(c.opening)}  ›  {Miss(c.week)}  ›  {Miss(c.month)}",13,Pearl);
            }
            int issue=(c.month.day>0?c.month:c.week.day>0?c.week:c.opening).firstMiss-1;
            if(issue>=0&&issue<r.lots.Length&&r.fees[issue]!=-1&&Button(R(x,y+320,182,34),"Missed door ›")){
                collectionPage=0;TitleHistory(blockPage,issue);return;
            }
            int id=c.yard-1;
            if(!c.yardRemoved&&(uint)id<tiles.Length&&tiles[id].kind==Kind.Waste&&tiles[id].jobs>0&&Button(R(x+191,y+320,187,34),"Follow worker ›")){
                collectionPage=0;ShowPerson(id,0,true);return;
            }
            Txt(R(x,y+365,378,46),"Daily misses and accumulated waste are separate.\nPay and upkeep refer to the linked yard.",13,Muted);
        }
    }
}
