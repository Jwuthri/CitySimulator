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
        public long Profit, Revenue, ShiftOutput, ShiftCapacity;
        public void Add(OperatingTotals day){
            ShiftOutput+=day.ShiftOutput;ShiftCapacity+=day.ShiftCapacity;
            Days+=day.Days;Cases+=day.Cases;Starts+=day.Starts;Wait+=day.Wait;Critical+=day.Critical;
            Late+=day.Late;Absent+=day.Absent;Staff+=day.Staff;Attendance+=day.Attendance;
            Graduates+=day.Graduates;Customers+=day.Customers;Profit+=day.Profit;Revenue+=day.Revenue;
        }
    }

    [Serializable]
    public struct Operations
    {
        public int Lot;
        public Kind Kind;
        public OperatingTotals Today,Yesterday,Month,Year,LastMonth,LastYear;
        public Workforce Crew;
        public bool ManualHiring;
        public int Resignations, Dismissals, TransfersOut, Recruits;
        public int Payroll, Qualified, Fatigue, Enrollment, TurnedAway, Demand, OpeningStock, Delivered, ClosingStock;
        public int Capital, ClosedUntil, Failures;
        public bool Bankrupt=>ClosedUntil!=0;
        public int MaintenanceCarry;
        public int ServiceLimit=>Crew.Output*18/100;
        public int Instruction=>Crew.Output*Catalog.PupilsPerTeacher/100;
        public int PendingWork=>math.max(0,MaintenanceCarry+Crew.Positions*6-Crew.Output*8/100);
        public int AverageWait=>Today.Starts==0?0:Today.Wait/Today.Starts;
    }
    public sealed partial class CityState { public Operations[] Businesses; }

    public sealed partial class CitySim
    {
        NativeHashMap<int,Operations> reports;
        NativeArray<DailyStaff> dailyStaff;
        void EnsureStaffRoom(int buildingCount){
            if(dailyStaff.IsCreated && dailyStaff.Length>=buildingCount)return;
            if(dailyStaff.IsCreated)dailyStaff.Dispose();
            dailyStaff=new NativeArray<DailyStaff>(math.ceilpow2(math.max(256,buildingCount)),
                Allocator.Persistent,NativeArrayOptions.UninitializedMemory);
        }
        public Operations Report(int lot)=>reports.TryGetValue(lot,out var r)?r:default;
        void RestoreReports(){
            reports=new NativeHashMap<int,Operations>(256,Allocator.Persistent);
            if(State.Businesses!=null)foreach(var r in State.Businesses)
                if((uint)r.Lot<map.Length)reports[r.Lot]=r;
            State.Businesses=null;
        }
        void SaveReports(CityState snapshot){
            var result=new System.Collections.Generic.List<Operations>();
            for(int j=0;j<counts[4];j++){
                var r=Report(buildings[j]);
                if(r.Kind!=Kind.Empty)result.Add(r);
            }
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
        public int Attendance, Graduates, Cases, Critical, Starts, Wait, Late;
    }

    [BurstCompile]
    internal struct OperationsJob:IJob
    {
        public NativeHashMap<int,Operations> Reports;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Network> Networks;
        [ReadOnly] public NativeArray<int> Buildings,Counters;
        [ReadOnly] public NativeArray<Site> Sites;
        public NativeArray<int> LotIndex;
        public NativeArray<DailyStaff> Staff;
        public bool Advance;
        public int Count,Day;

        public void Execute(){
            // Employment has finished. Its scratch array now maps lot IDs to
            // compact building indices, including all school and clinic roots.
            for(int j=0;j<Counters[4];j++){
                LotIndex[Buildings[j]]=j;
                Staff[j]=default;
            }
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Work>=0){
                    int index=LotIndex[c.Work];var r=Staff[index];
                    int salary=c.Salary,fatigue=c.Fatigue;
                    r.Payroll+=salary;
                    r.Crew.Include(c,salary,fatigue);
                    r.Fatigue+=fatigue;
                    if(c.Qualified)r.Qualified++;
                    Staff[index]=r;
                }
                else if(c.Age>=18 && c.Age<65){
                    int index=LotIndex[c.Home];var r=Staff[index];
                    r.SeekingWork++;
                    Staff[index]=r;
                }
                if(c.Age>=6 && c.Age<18 && Sites[c.Home].SchoolId>=0){
                    int school=Sites[c.Home].SchoolId;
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
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];var t=Map[lot];
                Kind kind=Catalog.Mixed(t)?Kind.Shops:t.kind;
                if(kind<Kind.Shops || t.build>0 || Grid.Zoned(t.kind)&&t.level==0){Reports.Remove(lot);continue;}
                Reports.TryGetValue(lot,out var r);
                if(r.Kind!=kind)r=new Operations{Kind=kind,Lot=lot,Capital=math.max(1,Catalog.JobCapacity(t))*1700};
                if(Advance && r.Today.Days!=0){
                    if(r.Kind==Kind.Park || r.Kind==Kind.Power || r.Kind==Kind.Water)r.MaintenanceCarry=r.PendingWork;
                    r.Yesterday=r.Today;r.Month.Add(r.Today);r.Year.Add(r.Today);
                    if(Day%30==0){r.LastMonth=r.Month;r.Month=default;}
                    if(Day%360==0){r.LastYear=r.Year;r.Year=default;}
                    if(IsBusiness(r.Kind)){
                        r.OpeningStock=r.ClosingStock;
                        r.Capital=(int)math.clamp((long)r.Capital+r.Today.Profit,-1000000000L,1000000000L);
                        if(r.Capital<0 && !r.Bankrupt){r.ClosedUntil=Day+14;r.Failures++;r.OpeningStock=0;}
                        if(r.Bankrupt && r.ClosedUntil<=Day){
                            r.ClosedUntil=0;r.Capital=math.max(1,Catalog.JobCapacity(t))*1700;
                        }
                    }
                }
                var current=Staff[j];
                r.Crew=current.Crew;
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
                if(!IsBusiness(r.Kind) || r.Bankrupt){Reports[lot]=r;continue;}
                var net=Networks[t.group];
                int capacity=r.Crew.Positions,workers=r.Today.Staff-r.Today.Absent;
                bool factory=r.Kind==Kind.Industry;
                int market=math.max(1,factory?net.Industry:net.Shops);
                int serviceLimit=r.ServiceLimit;
                r.Demand=t.connected?(int)((long)(net.Population+20)*capacity*3/market):0;
                r.Delivered=t.power&&t.water?math.min(capacity*24-r.OpeningStock,workers*(20-t.traffic/10)):0;
                r.Delivered=math.max(0,r.Delivered);
                int stock=r.OpeningStock+r.Delivered;
                int sold=math.min(stock,math.min(r.Demand,serviceLimit));
                r.Today.Customers=sold;r.ClosingStock=stock-sold;
                r.Today.Revenue=sold*(factory?52:36);
                r.Today.Profit=r.Today.Revenue-r.Delivered*(factory?19:10)-r.Payroll/30-capacity*12;
                current.OperatingProfit=r.Today.Profit;
                Staff[j]=current;
                Reports[lot]=r;
            }
        }
        static bool IsBusiness(Kind k)=>k==Kind.Shops||k==Kind.Industry;
    }
}
