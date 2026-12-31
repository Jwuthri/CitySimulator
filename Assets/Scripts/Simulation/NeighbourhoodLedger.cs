using System;
using System.Collections.Generic;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    // One active intervention, starting on the next published day. Lot keys
    // are one-based so missing fields in old saves never activate a plan.
    [Serializable] public struct CareOrder
    {
        public const int Cost=900;
        public int source,destination,shift,minute,day,end,paid,initial,other,final,otherFinal,served,urgent,afterUrgent;
        public bool challenge,complete,won,cancelled;
        public bool Active(int today)=>source>0&&today>day&&today<=end&&!cancelled;
        public bool Referral=>destination>0;
        public bool Shifted=>complete&&initial>final&&otherFinal>other&&final+otherFinal>=initial+other;
    }
    public sealed partial class CityState
    {
        public CareOrder clinicOrder;
        public int careMedalYear;
        public long earnedRates,spentRates;
    }
    public partial struct CityMonth
    {
        // Amounts accumulated in thirtieths of a dollar. Preserve the rates
        // used by existing charts, debt service and the actual cash postings.
        public long earnedRates,spentRates;
        public bool flowsKnown;
    }
    internal sealed class Catchment
    {
        internal int lot,residents,patients,booked,waiting,treated,urgent,critical,failed,oldest,legs,active,sample,urgentWait;
        internal readonly int[] staff=new int[3];
        internal readonly List<int> delays=new();
        internal int Percentile(int percent)=>delays.Count==0?0:delays[(delays.Count*percent-1)/100];
        internal void Include(Citizen c,int minute){
            var v=c.Visit;
            if(c.ClinicLot<0||v.Priority==Acuity.None||v.Call>minute||v.Finish<0)return;
            patients++;
            if(v.Start>=0&&v.Start<1440)booked++;
            if(v.Start>minute){
                waiting++;
                if(v.Priority>=Acuity.Urgent){urgent++;urgentWait+=v.Delay(minute);}
                if(v.Priority==Acuity.Critical)critical++;
                if(v.Delay(minute)>=oldest){oldest=v.Delay(minute);sample=c.Id;}
            }else if(v.Finish<=minute)treated++;
            else active++;
            if(sample==0)sample=c.Id;
            delays.Add(v.Delay(minute));
            if(v.Arrival==Visit.Pending&&v.Travel==0)failed++;
            if(v.Dispatch!=Visit.Pending&&v.Dispatch<=minute&&v.Travel>0)legs++;
            if(v.Emergency&&v.AtScene<=minute&&v.Unit>0&&v.Travel>0)legs++;
        }
    }

    internal struct RegisterLine
    {
        internal int requests,staff,stock,unknown,paid,available,closed;
        internal static RegisterLine Read(Operations r,int minute,int sold,int available){
            bool end=minute>=1440;
            int open=r.OpeningMinute,close=r.ClosingMinute;
            int requests=end?r.Demand:FreightLedger.DemandAt(r.Demand,minute,open,close);
            int served=end?r.Today.Customers:sold;
            int limit=end?r.ServiceLimit:FreightLedger.DemandAt(Min(r.Demand,r.ServiceLimit),minute,open,close);
            int missed=end?r.Today.Missed:Max(0,requests-served);
            var line=new RegisterLine{requests=requests,paid=served,available=available};
            // Demand is a register of orders, not a count of pedestrians.
            // The service cap applies before stock in the settlement job.
            if(close<=open&&r.Crew.Hired>r.Crew.Absent)line.closed=missed;
            else{
                line.staff=Min(missed,Max(0,requests-limit));
                if(r.Kind==Kind.Shops&&close>open)line.stock=Min(missed-line.staff,Max(0,limit-served));
            }
            line.unknown=missed-line.staff-line.stock-line.closed;
            return line;
        }
    }
    internal sealed class TradingDay
    {
        internal Operations report;
        internal readonly RegisterLine[] till=new RegisterLine[4];
        internal readonly int[] reach=new int[3],local=new int[3],visits=new int[3];
        internal readonly int[] attempted=new int[4],travel=new int[4],closed=new int[4],staff=new int[4],stock=new int[4],unlinked=new int[4];
        internal int unscheduled;
    }

    public sealed partial class CitySim
    {
        internal TradingDay ReadTrading(int lot){
            var r=Report(lot);var d=new TradingDay{report=r};
            for(int i=0;i<4;i++){
                int m=(i+1)*360;
                int available=FreightLedger.Stock(r,deliveries,m,out int sold);
                d.till[i]=RegisterLine.Read(r,m,sold,available);
            }
            int[] coverage=new int[1441];
            for(int i=0;TryWorker(lot,i,out var worker);i++)if(!worker.Absent&&worker.Qualified){
                coverage[Clamp(worker.ShiftStart,0,1440)]++;
                coverage[Clamp(worker.ShiftStart+480,0,1440)]--;
            }
            for(int j=1;j<1440;j++)coverage[j]+=coverage[j-1];
            // The first simulation day has no prior market close. Use the
            // normal household grouping without publishing or changing orders.
            bool opening=markets.Length==0&&ledgerCount>0;
            using var initial=opening?new NativeList<MarketGroup>(Allocator.Temp):default;
            if(opening)new MarketGroupJob{Accounts=households,Count=ledgerCount,Previous=markets,Next=initial}.Execute();
            var groups=opening?initial:markets;
            for(int i=0;i<groups.Length;i++){
                var g=groups[i];
                if(Tiles[g.Home].kind!=Kind.Homes||Journey.Blocks(g.Home,lot,size)>14)continue;
                g.Members=Min(g.Members,Tiles[g.Home].people-g.First);
                if(g.Members<=0)continue;
                int b=g.Band;d.local[b]+=g.Members;
                bool reachable=sites[lot].Group!=0&&sites[g.Home].Group==sites[lot].Group;
                if(reachable)d.reach[b]+=g.Members;
                for(int k=g.First;k<g.First+g.Members;k++){
                    if(!TryResident(g.Home,k,out var c))break;
                    var v=c.shopVisit;
                    if(!v.Valid||v.Lot!=lot){
                        // A group can choose a shop but fail to fit the errand
                        // around work, or visit a fallback. There is no timestamp.
                        int at=sites[g.Home].Start+k;
                        if(shoppingOrders.IsCreated&&(uint)at<shoppingOrders.Length&&shoppingOrders[at]==lot+1)
                            d.unscheduled++;
                        continue;
                    }
                    int m=Clamp(v.Start,0,1439),s=m/360;
                    d.attempted[s]++;d.visits[b]++;
                    if(!reachable||!c.Shopping.Valid)d.travel[s]++;
                    else if(m<r.OpeningMinute||m>=r.ClosingMinute)d.closed[s]++;
                    else if(coverage[m]<=0)d.staff[s]++;
                    else if(ShopStock(lot,m)<=0)d.stock[s]++;
                    else d.unlinked[s]++;
                }
            }
            return d;
        }

        internal List<Catchment> Catchments(int minute){
            var by=new Dictionary<int,Catchment>();
            Catchment Zone(int id){
                if(!by.TryGetValue(id,out var row))by[id]=row=new Catchment{lot=id};
                return row;
            }
            Zone(-1);
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(Tiles[id].kind==Kind.Clinic)Zone(id);
            }
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(c.Employer==Kind.Clinic&&!c.Absent&&c.Work>=0&&(uint)c.Shift<3)Zone(c.Work).staff[c.Shift]++;
                int home=sites[c.Home].Group==0?-1:sites[c.Home].ClinicAddress-1;
                Zone(home).residents++;
                Zone(c.ClinicLot>=0?c.ClinicLot:home).Include(c,minute);
            }
            var list=new List<Catchment>(by.Values);
            foreach(var item in list)item.delays.Sort();
            list.Sort((a,b)=>a.lot.CompareTo(b.lot));
            return list;
        }
        internal int FreeRooms(Catchment row,int minute){
            if(row.lot<0)return 0;
            var t=Tiles[row.lot];
            if(t.kind!=Kind.Clinic||!t.power||!t.water||!t.connected||t.build>0)return 0;
            var order=State.clinicOrder;
            int shift=Clamp(minute/480,0,2);
            int bonus=order.Active(State.Day)&&!order.Referral&&order.source==row.lot+1&&order.shift==shift?1:0;
            return Max(0,Min(Catalog.Rooms(t),row.staff[shift]+bonus)-row.active);
        }
        internal int Alternative(List<Catchment> list,int lot,int minute){
            if(lot<0)return -1;
            int group=Journey.VehicleGroup(sites[lot].Front,sites,map),best=-1,dist=int.MaxValue;
            foreach(var r in list){
                if(r.lot<0||r.lot==lot||group==0||FreeRooms(r,minute)==0||r.waiting>0)continue;
                if(group!=Journey.VehicleGroup(sites[r.lot].Front,sites,map)||Tiles[lot].group!=Tiles[r.lot].group)continue;
                int span=Journey.Blocks(lot,r.lot,size);
                if(span<dist&&span<=2*Catalog.Reach(Tiles[r.lot],State.Outreach)){best=r.lot;dist=span;}
            }
            return best;
        }
        internal string BeginCare(int lot,int target,int shift,bool challenge,int minute){
            if(State.clinicOrder.source>0&&!State.clinicOrder.complete)return "A trial is already scheduled";
            if((uint)lot>=Tiles.Length||Tiles[lot].kind!=Kind.Clinic||!Tiles[lot].connected||Tiles[lot].build>0||
               !Tiles[lot].power||!Tiles[lot].water||State.Insolvent)return "Connect and supply the clinic first";
            var rows=Catchments(minute);
            var source=rows.Find(r=>r.lot==lot);
            if(source==null||(uint)shift>=3)return "No clinic shift";
            if(target>=0&&Alternative(rows,lot,minute)!=target)return "No reachable spare room";
            if(target<0&&State.Money<CareOrder.Cost)return "Reserve $900 for this trial";
            if(challenge&&source.urgent==0)return "Start when urgent residents are waiting";
            State.clinicOrder=new CareOrder{source=lot+1,destination=target+1,shift=shift,day=State.Day,
                end=State.Day+30,initial=source.waiting,other=target<0?0:rows.Find(r=>r.lot==target).waiting,
                urgent=source.urgent,challenge=challenge,minute=minute};
            return null;
        }
        void PublishCare(int day,bool advance){
            var o=State.clinicOrder;
            if(!o.Active(day))return;
            if((uint)(o.source-1)>=Tiles.Length||Tiles[o.source-1].kind!=Kind.Clinic||
                (o.Referral&&((uint)(o.destination-1)>=Tiles.Length||Tiles[o.destination-1].kind!=Kind.Clinic))){
                if(advance){o.complete=o.cancelled=true;State.clinicOrder=o;}return;
            }
            if(!o.Referral){
                operating.Expenses+=CareOrder.Cost;operating.Net-=CareOrder.Cost;
                if(advance)o.paid+=CareOrder.Cost/30;
            }
            if(!advance||o.complete)return;
            o.served+=Report(o.source-1).Today.Starts;
            if(day>=o.end){
                var rows=Catchments(o.minute);
                var a=rows.Find(r=>r.lot==o.source-1);var b=rows.Find(r=>r.lot==o.destination-1);
                o.final=a?.waiting??0;o.otherFinal=o.Referral?b?.waiting??0:0;o.afterUrgent=a?.urgent??0;
                o.complete=true;
                o.won=o.challenge&&a!=null&&o.afterUrgent<o.urgent&&o.paid<=CareOrder.Cost&&!o.Shifted&&
                    o.otherFinal<=o.other&&o.final<=o.initial;
                if(o.won)State.careMedalYear=(day-1)/360+1;
            }
            State.clinicOrder=o;
        }
    }
}
