using System;
using Unity.Mathematics;
using Unity.Collections;
using Unity.Burst;
using Unity.Jobs;

namespace Haven
{
    [Serializable]
    public struct OperatingTotals
    {
        public int Days, Cases, Starts, Wait, Critical, Late, Absent, Staff, Attendance, Graduates, Customers;
        public int Missed; // Orders this firm had to turn away.
        public long Profit, Revenue, ShiftOutput, ShiftCapacity;
        public void Add(OperatingTotals day){
            ShiftOutput+=day.ShiftOutput;ShiftCapacity+=day.ShiftCapacity;
            Days+=day.Days;Cases+=day.Cases;Starts+=day.Starts;Wait+=day.Wait;Critical+=day.Critical;
            Late+=day.Late;Absent+=day.Absent;Staff+=day.Staff;Attendance+=day.Attendance;
            Graduates+=day.Graduates;Customers+=day.Customers;Missed+=day.Missed;Profit+=day.Profit;Revenue+=day.Revenue;
        }
    }

    public enum SupplyPolicy : byte { Automatic, Local, Imports }

    [Serializable]
    public partial struct Operations
    {
        public int Lot;
        public Kind Kind;
        public OperatingTotals Today,Yesterday,Month,Year,LastMonth,LastYear;
        public Workforce Crew;
        public bool ManualHiring;
        public int Resignations, Dismissals, TransfersOut, Recruits;
        public int Payroll, Qualified, Fatigue, Enrollment, TurnedAway, Demand, OpeningStock, Delivered, ClosingStock;
        public int Capital, ClosedUntil, Failures;
        // The last failure, and whether the one before it was in the same year
        // and on as many floors.
        public int FailedDay, FailedLevel;
        public bool FailedAgain;
        public int WagePremium, LastLayoffs, cutDay, redundancies;
        public SupplyPolicy Sourcing;
        // One factory case supplies five retail items. A partner is stored
        // as address + 1 so zero also works in saves predating the exchange.
        public int LocalCases, Imported, Requested, TradePartner, Partners;
        [NonSerialized] internal int FreightHead;
        // First arrival and final departure in quarter-hours. Rebuilt at payroll.
        [NonSerialized] internal byte firstShift,lastShift;
        [NonSerialized] internal bool loaded;
        public int OpeningMinute=>firstShift*15;
        public int ClosingMinute=>lastShift*15;
        public int Shortfall=>math.max(0,Requested-Delivered);
        // Retail receipts include the shop margin over local/import costs.
        // At six sales per post this leaves $192–216 for payroll and overhead.
        internal const int RetailBasket=46;
        // Space, power and insurance for one post, each day.
        internal const int Overhead=12;
        public int DailyCosts=>Payroll/30+Crew.Positions*Overhead+Rent;
        // On top of the overhead, each day. Closed posts still pay it.
        public int Rent;
        public int GoodsBill=>Kind==Kind.Industry?Delivered*19:LocalCases*50+Imported*14;
        public bool Bankrupt=>ClosedUntil!=0;
        public int MaintenanceCarry;
        public int Damage;
        public int ServiceLimit=>(int)((long)Crew.Output*18*(100-Damage)/10000);
        public int Instruction=>Crew.Output*Catalog.PupilsPerTeacher/100;
        public int PendingWork=>math.max(0,MaintenanceCarry+Crew.Positions*6-Crew.Output*8/100);
        public int AverageWait=>Today.Starts==0?0:Today.Wait/Today.Starts;
    }
    public sealed partial class CityState { public Operations[] Businesses; }

    public sealed partial class CitySim
    {
        NativeHashMap<int,Operations> reports;
        NativeArray<DailyStaff> dailyStaff;
        NativeArray<HomeRoll> homeRoll;
        void EnsureStaffRoom(int buildingCount){
            if(dailyStaff.IsCreated && dailyStaff.Length>=buildingCount)return;
            if(dailyStaff.IsCreated)dailyStaff.Dispose();
            if(homeRoll.IsCreated)homeRoll.Dispose();
            homeRoll=new NativeArray<HomeRoll>(math.ceilpow2(math.max(256,buildingCount)),
                Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
            dailyStaff=new NativeArray<DailyStaff>(math.ceilpow2(math.max(256,buildingCount)),
                Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
        }
        public Operations Report(int lot)=>reports.TryGetValue(lot,out var r)&&!r.Cleared?r:default;
        // A new raise, or any click on the pay buttons, puts pay under player control.
        public bool SetBusinessTerms(int lot,SupplyPolicy policy,int premium,bool pay=false){
            if(!reports.TryGetValue(lot,out var r)||r.Bankrupt||premium<LowestPay||premium>30||premium%5!=0||
                (byte)policy>(byte)SupplyPolicy.Imports || !Catalog.Business(r.Kind) ||
                r.Kind!=Kind.Shops&&policy!=SupplyPolicy.Automatic)return false;
            if(pay||premium!=r.WagePremium)r.ManualTerms=true;
            r.Sourcing=policy;r.WagePremium=premium;
            reports[lot]=r;
            Refresh();
            return true;
        }
        void RestoreReports(){
            reports=new NativeHashMap<int,Operations>(256,Allocator.Persistent);
            deliveries=new NativeList<Delivery>(256,Allocator.Persistent);
            firmNews=new NativeList<int>(256,Allocator.Persistent);
            discharged=new NativeList<int2>(32,Allocator.Persistent);
            if(State.Businesses!=null)foreach(var r in State.Businesses)
                if((uint)r.Lot<map.Length){
                    var saved=r;
                    if(r.Kind==Kind.Shops && Tiles[r.Lot].kind==Kind.Offices){
                        saved.Kind=Kind.Offices;saved.Sourcing=SupplyPolicy.Automatic;
                    }
                    // Before firms reviewed their own pay, every raise came from the player.
                    if(r.WagePremium>0&&r.Move==FirmMove.None)saved.ManualTerms=true;
                    if(r.Held>0)Tiles[r.Lot].condition.suspended=r.Held;
                    // Firms from older saves take the name on their sign.
                    if(r.Home==0&&!r.Cleared&&Catalog.Business(saved.Kind))saved.Home=r.Lot+1;
                    if(!r.Cleared)Tiles[r.Lot].brand=saved.Brand;
                    saved.loaded=saved.Kind==r.Kind&&r.Today.Days!=0;
                    reports[r.Lot]=saved;
                }
            State.Businesses=null;
        }
        // The first edit or new day after loading works out its own results.
        // Saves without the day's traffic cannot repeat it, so they start over.
        bool booked=true;
        void ReopenReports(){
            if(!booked||opening&&resumed)return;
            booked=false;
            using var lots=reports.GetKeyArray(Allocator.Temp);
            foreach(int lot in lots){var r=reports[lot];r.loaded=false;reports[lot]=r;}
        }
        void SaveReports(CityState snapshot){
            var result=new System.Collections.Generic.List<Operations>();
            for(int j=0;j<counts[4];j++){
                if(!reports.TryGetValue(buildings[j],out var r)||r.Kind==Kind.Empty)continue;
                r.Held=Tiles[r.Lot].condition.suspended;
                result.Add(r);
            }
            // Background saves run on a managed worker without a Unity
            // Temp scope. Sort only the sparse set of retained failures.
            var lots=new System.Collections.Generic.List<int>();
            foreach(var entry in reports){
                if(entry.Value.Cleared&&Tiles[entry.Key].kind==Kind.Empty&&entry.Value.Failed(State.Day))
                    lots.Add(entry.Key);
            }
            lots.Sort();
            foreach(int lot in lots)result.Add(reports[lot]);
            snapshot.Businesses=result.ToArray();
        }
    }

    // Keep the hot counters contiguous. Historical accounts, inventory and
    // balance sheets stay in the report table until each lot is settled once.
    internal struct DailyStaff
    {
        public Workforce Crew;
        public int Payroll, Qualified, Fatigue, Enrollment, TurnedAway, SeekingWork;
        public long OperatingProfit;
        public int Offered, NextSupplier, LocalCases, Partner, Partners, FreightHead;
        public Kind Trade;
        public int Attendance, Graduates, Cases, Critical, Starts, Wait, Late;
        public int firstShift,lastShift;
    }

    [BurstCompile]
    internal partial struct OperationsJob:IJob
    {
        public NativeHashMap<int,Operations> Reports;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Network> Networks;
        [ReadOnly] public NativeArray<int> Buildings;
        public NativeArray<int> Counters;
        [ReadOnly] public NativeArray<Site> Sites;
        public NativeArray<int> LotIndex;
        public NativeArray<DailyStaff> Staff;
        public NativeArray<int> Shelves,Patrons;
        public bool Advance;
        public int Count,Day,Size,OrderIndex;
        public FreightSample ReceivingSample;
        public NativeList<Delivery> Shipments;
        [ReadOnly] public NativeArray<ushort> Route;

        public void Execute(){
            Shipments.Clear();
            // An edit can remove a shop from the building list altogether.
            if(!Advance)for(int i=0;i<Shelves.Length;i++)Shelves[i]=-1;
            // Employment has finished. Its scratch array now maps lot IDs to
            // compact building indices, including all school and clinic roots.
            for(int j=0;j<Counters[4];j++){
                LotIndex[Buildings[j]]=j;
                Shelves[Buildings[j]]=-1;Patrons[Buildings[j]]=0;
                Staff[j]=default;
            }
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Work>=0){
                    int index=LotIndex[c.Work];var r=Staff[index];
                    int salary=c.Salary,fatigue=c.Fatigue;
                    r.Payroll+=salary;
                    r.Crew.Include(c,salary,fatigue);
                    if(!c.Absent){
                        int first=c.ShiftStart/15;
                        r.firstShift=r.lastShift==0?first:math.min(first,r.firstShift);
                        r.lastShift=math.max(first+32,r.lastShift);
                    }
                    r.Fatigue+=fatigue;
                    if(c.Qualified)r.Qualified++;
                    Staff[index]=r;
                }
                else if(c.SeekingWork){
                    int index=LotIndex[c.Home];var r=Staff[index];
                    r.SeekingWork++;
                    Staff[index]=r;
                }
                if(c.Age>=6 && c.Age<18 && Sites[c.Home].SchoolId>=0){
                    // Enrolment and attendance belong to the accepting school.
                    int school=c.School>=0?c.School:Sites[c.Home].SchoolId;
                    int index=LotIndex[school];var r=Staff[index];
                    if(c.School<0)r.TurnedAway++;
                    else {
                        r.Enrollment++;
                        if(c.ClinicLot<0){
                            r.Attendance++;
                            if(Day-c.BirthDay==18*360-1)r.Graduates++;
                        }
                    }
                    Staff[index]=r;
                }
                if(c.ClinicLot>=0){
                    int index=LotIndex[c.ClinicLot];var r=Staff[index];var v=c.Visit;
                    if(v.Call>=0){r.Cases++;if(v.Emergency)r.Critical++;}
                    if(v.Start>=0 && v.Start<1440){r.Starts++;r.Wait+=v.Start-v.Arrival;}
                    if(v.Loss(1440)>v.Loss(0))r.Late++;
                    Staff[index]=r;
                }
            }
            // A loaded day is already in the books. Its customers were counted
            // before the day's growth, so counting again gives other results.
            var books=new NativeList<Operations>(Allocator.Temp);
            for(int j=0;!Advance&&j<Counters[4];j++)
                if(Reports.TryGetValue(Buildings[j],out var book)&&book.loaded)books.Add(book);
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];var t=Map[lot];
                Kind kind=Catalog.Mixed(t)?Kind.Shops:t.kind;
                if(kind<Kind.Shops || t.build>0 || Grid.Zoned(t.kind)&&t.level==0){Operations.Clear(Reports,lot,kind,Day);continue;}
                Reports.TryGetValue(lot,out var r);
                if(r.Kind!=kind||r.Cleared){
                    r=new Operations{Kind=kind,Lot=lot,Capital=math.max(1,Catalog.JobCapacity(t))*1700}.After(r);
                    if(Catalog.Business(kind))Found(ref r,t);
                }
                if(Advance && r.Today.Days!=0){
                    if(r.Kind==Kind.Park || r.Kind==Kind.Power || r.Kind==Kind.Water)r.MaintenanceCarry=r.PendingWork;
                    r.Yesterday=r.Today;r.Month.Add(r.Today);r.Year.Add(r.Today);
                    if(Day%30==0){r.RevenueBefore=r.LastMonth.Revenue;r.LastMonth=r.Month;r.Month=default;}
                    if(Day%360==0){r.LastYear=r.Year;r.Year=default;}
                    if(Catalog.Business(r.Kind)){
                        r.OpeningStock=r.ClosingStock;
                        r.Capital=(int)math.clamp((long)r.Capital+r.Today.Profit,-1000000000L,1000000000L);
                        if(r.Capital<0 && !r.Bankrupt){
                            r.Fail(Day,t.level);
                            r.Remember(FirmEvent.Failed,Day,r.LastLayoffs);
                            News.Add(lot);
                        }
                        if(r.Bankrupt && r.ClosedUntil<=Day){
                            // A different firm, with its own books and terms.
                            r=new Operations{Kind=kind,Lot=lot,Capital=math.max(1,Catalog.JobCapacity(t))*1700,
                                LastLayoffs=r.LastLayoffs,cutDay=r.cutDay,redundancies=r.redundancies}.After(r);
                            Found(ref r,t);
                        }
                    }
                }
                // Premises on offer tomorrow need the daily look at every lot,
                // which a city of surveyed buildings can skip.
                if(r.Bankrupt&&r.ClosedUntil<=Day+1)Counters[8]=0;
                var current=Staff[j];
                r.Crew=current.Crew;
                r.firstShift=(byte)current.firstShift;r.lastShift=(byte)current.lastShift;
                r.Crew.Positions=Catalog.JobCapacity(t);
                r.Today=new OperatingTotals{
                    Days=1,Staff=r.Crew.Hired,Absent=r.Crew.Absent,
                    ShiftCapacity=r.Crew.Positions,ShiftOutput=r.Crew.Output,
                    Cases=current.Cases,Critical=current.Critical,Starts=current.Starts,
                    Wait=current.Wait,Late=current.Late,Attendance=current.Attendance,Graduates=current.Graduates
                };
                r.Enrollment=current.Enrollment;r.TurnedAway=current.TurnedAway;
                r.Payroll=current.Payroll;r.Qualified=current.Qualified;r.Fatigue=current.Fatigue;
                r.Demand=r.Delivered=r.ClosingStock=0;
                r.FreightHead=r.LocalCases=r.Imported=r.Requested=r.TradePartner=r.Partners=0;
                if(!Catalog.Business(r.Kind) || r.Bankrupt){Reports[lot]=r;continue;}
                var net=Networks[t.group];
                int capacity=r.Crew.Positions,workers=r.Today.Staff-r.Today.Absent;
                bool factory=r.Kind==Kind.Industry;
                int market=factory?net.trading.y:r.Kind==Kind.Offices?net.trading.z:net.trading.x;
                r.Damage=t.condition.damage;
                r.Demand=t.connected&&t.power&&t.water&&market>0?
                    (int)((long)(math.round(net.OrderBase)+20)*net.SalesWeight(t,capacity,r.Appeal)*3*(OrderIndex>0?OrderIndex:100)/(market*100L)):0;
                if(r.Kind==Kind.Offices){
                    // A staffed office sells services directly, without warehouse stock.
                    r.Today.Customers=t.power&&t.water?math.min(r.Demand,r.ServiceLimit):0;
                    r.Today.Missed=r.Demand-r.Today.Customers;
                    r.Today.Revenue=r.Today.Customers*36;
                    r.Today.Profit=r.Today.Revenue-r.DailyCosts;
                    current.OperatingProfit=r.Today.Profit;
                    Staff[j]=current;Reports[lot]=r;continue;
                }
                int loading=math.max(0,math.min(capacity*24-r.OpeningStock,workers*(20-t.traffic/10)));
                r.Requested=t.connected&&t.power&&t.water?loading:0;
                if(factory){
                    r.Delivered=r.Requested;
                    if(t.connected&&t.power&&t.water)
                        current.Offered=math.min(r.OpeningStock+r.Delivered,r.ServiceLimit);
                }
                current.Trade=r.Kind;
                // The last employee lookup has completed. Reuse its scratch
                // array for supply queues, clearing only occupied networks.
                int zone=FreightGroup(lot);
                if(zone>0&&zone<=LotIndex.Length)LotIndex[zone-1]=0;
                Staff[j]=current;
                Reports[lot]=r;
            }
            Exchange();
            for(int j=0,k=0;k<books.Length;j++){
                var book=books[k];
                if(Buildings[j]!=book.Lot)continue;
                k++;
                if(!Reports.TryGetValue(book.Lot,out var r)||r.Kind!=book.Kind)continue;
                // Shifts and deliveries are not in the save.
                book.firstShift=r.firstShift;book.lastShift=r.lastShift;book.FreightHead=r.FreightHead;
                Reports[book.Lot]=book;
                if(Shelves[book.Lot]>=0)Shelves[book.Lot]=Operations.Flaws(book);
                if(!Catalog.Business(book.Kind))continue;
                var team=Staff[j];team.OperatingProfit=book.Today.Profit;Staff[j]=team;
            }
        }

        // The utility district can cross a foot street or a one-way cut.
        // Allocate each factory's stock only to frontages its trucks can
        // reach and return from, even outside the shortest-path cache.
        int FreightGroup(int lot){
            int street=Sites[lot].Front;
            if(Map[lot].kind==Kind.Shops)street=ShopAccess.Receive(lot,street,Sites,Map,Size,out _);
            return Journey.VehicleGroup(street,Sites,Map);
        }

        int municipal;
        int Head(int group)=>group>LotIndex.Length?municipal:LotIndex[group-1];
        void SetHead(int group,int value){
            if(group>LotIndex.Length)municipal=value;
            else LotIndex[group-1]=value;
        }

        // No pairwise search. Every match consumes a whole supplier or fills
        // the order. Rotate the first buyer daily to share scarce local stock.
        void Exchange(){
            int count=Counters[4];
            var dockTimes=new NativeHashMap<int,int>(8,Allocator.Temp);
            municipal=0;
            for(int j=0;j<count;j++){
                var supplier=Staff[j];
                if(supplier.Offered==0)continue;
                int group=FreightGroup(Buildings[j]);
                if(group==0)continue;
                supplier.NextSupplier=Head(group);
                SetHead(group,j+1);
                Staff[j]=supplier;
            }
            int first=count==0?0:(int)(math.hash(new uint2((uint)Day,377u))%(uint)count);
            for(int n=0;n<count;n++){
                int j=first+n;if(j>=count)j-=count;
                var buyer=Staff[j];
                if(buyer.Trade!=Kind.Shops)continue;
                int lot=Buildings[j],group=FreightGroup(lot);
                var r=Reports[lot];
                int wanted=r.Sourcing==SupplyPolicy.Imports?0:r.Requested/5;
                int head=group==0?0:Head(group);
                while(wanted>0&&head>0){
                    int id=head-1;
                    var supplier=Staff[id];
                    int shipped=math.min(wanted,supplier.Offered);
                    supplier.Offered-=shipped;supplier.LocalCases+=shipped;
                    supplier.Partners++;supplier.Partner=lot+1;
                    r.LocalCases+=shipped;r.Partners++;r.TradePartner=Buildings[id]+1;
                    int factory=Buildings[id];
                    int blocks=Journey.Distance(factory,lot,Size,Sites,Route);
                    int delay=Journey.QueueMinutes(factory,lot,Size,blocks,480,600,Sites,Route);
                    int street=ShopAccess.Receive(lot,Sites[lot].Front,Sites,Map,Size,out int walk);
                    int bay=-1,opens=0,closes=0,key=0,free=0;
                    if(street>=0&&Map[street].loadingMate>0){
                        var road=Map[street];int mate=road.loadingMate-1;
                        if((uint)mate<Map.Length&&CurbWindow.Pair(street,road,mate,Map[mate],Size)&&
                            Journey.VehicleGroup(mate,Sites,Map)==group&&CurbWindow.Serves(street,road.loadingSide,lot,Size)){
                            bay=street;key=math.min(street,mate);
                            opens=road.loadingStart*60;closes=road.loadingEnd*60;
                            dockTimes.TryGetValue(key,out free);
                        }
                    }
                    if(ReceivingSample.Matches(factory,lot,bay,Day)&&Map[bay].loadingMate==ReceivingSample.mate+1){
                        blocks=0;delay=ReceivingSample.minutes;
                    }
                    FreightLedger.Send(ref r,ref supplier,factory,shipped,Shipments,Day,blocks,delay+walk,bay,opens,closes,free);
                    if(bay>=0)dockTimes[key]=Shipments[r.FreightHead-1].Arrival;
                    Staff[id]=supplier;
                    wanted-=shipped;
                    if(supplier.Offered==0){head=supplier.NextSupplier;SetHead(group,head);}
                }
                int local=r.LocalCases*5;
                bool stranded=group==0&&Sites[lot].Front>=0&&Map[Sites[lot].Front].design==Catalog.Pedestrian;
                r.Imported=r.Sourcing==SupplyPolicy.Local||stranded?0:r.Requested-local;
                r.Delivered=local+r.Imported;
                Settle(j,ref r,buyer);
            }
            dockTimes.Dispose();
            for(int j=0;j<count;j++){
                var supplier=Staff[j];
                if(supplier.Trade!=Kind.Industry)continue;
                var r=Reports[Buildings[j]];
                r.LocalCases=supplier.LocalCases;r.Partners=supplier.Partners;r.FreightHead=supplier.FreightHead;
                r.TradePartner=supplier.Partner;
                Settle(j,ref r,supplier);
            }
        }
        void Settle(int index,ref Operations r,DailyStaff team){
            bool factory=r.Kind==Kind.Industry;
            int stock=r.OpeningStock+r.Delivered;
            int priority=factory?r.LocalCases:0;
            int sold=math.min(math.min(stock,r.ServiceLimit),math.max(priority,r.Demand));
            if(!factory && r.FreightHead!=0)FreightLedger.Stock(r,Shipments,1440,out sold);
            r.Today.Customers=sold;r.ClosingStock=stock-sold;r.Today.Missed=math.max(0,r.Demand-sold);
            r.Today.Revenue=priority*50+(sold-priority)*(factory?52:Operations.RetailBasket);
            r.Today.Profit=r.Today.Revenue-r.GoodsBill-r.DailyCosts;
            if(!factory&&Map[r.Lot].power&&Map[r.Lot].water&&r.ClosingMinute>r.OpeningMinute)Shelves[r.Lot]=Operations.Flaws(r);
            team.OperatingProfit=r.Today.Profit;
            Staff[index]=team;
            Reports[r.Lot]=r;
        }
    }
}
