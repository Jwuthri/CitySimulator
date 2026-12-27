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
        public int Instruction=>Crew.Output*24/100;
        public int PendingWork=>math.max(0,MaintenanceCarry+Crew.Positions*6-Crew.Output*8/100);
        public int AverageWait=>Today.Starts==0?0:Today.Wait/Today.Starts;
    }
    public sealed partial class CityState { public Operations[] Businesses; }

    public sealed partial class CitySim
    {
        NativeHashMap<int,Operations> reports;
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

    [BurstCompile]
    internal struct OperationsJob:IJob
    {
        public NativeHashMap<int,Operations> Reports;
        [ReadOnly] public NativeArray<Citizen> People;
        [ReadOnly] public NativeArray<Tile> Map;
        [ReadOnly] public NativeArray<Network> Networks;
        [ReadOnly] public NativeArray<int> Buildings,Counters;
        [ReadOnly] public NativeArray<Site> Sites;
        public bool Advance;
        public int Count,Day;

        public void Execute(){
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
                r.Crew=new Workforce{Positions=Catalog.JobCapacity(t)};
                r.Today=new OperatingTotals{Days=1};r.Enrollment=r.TurnedAway=r.Payroll=r.Qualified=r.Fatigue=0;
                r.Demand=r.Delivered=r.ClosingStock=0;
                Reports[lot]=r;
            }
            for(int i=0;i<Count;i++){
                var c=People[i];
                if(c.Work>=0){
                    var r=Reports[c.Work];r.Today.Staff++;r.Payroll+=c.Salary;
                    r.Crew.Include(c);
                    r.Fatigue+=c.Fatigue;
                    if(c.Qualified)r.Qualified++;
                    if(c.Absent)r.Today.Absent++;
                    Reports[c.Work]=r;
                }
                if(c.Age>=6 && c.Age<18 && Sites[c.Home].SchoolId>=0){
                    int school=Sites[c.Home].SchoolId;
                    var r=Reports[school];
                    if(c.School<0)r.TurnedAway++;
                    else {
                        r.Enrollment++;
                        if(c.ClinicLot<0){
                            r.Today.Attendance++;
                            if(Day-c.BirthDay==18*360-1)r.Today.Graduates++;
                        }
                    }
                    Reports[school]=r;
                }
                if(c.ClinicLot>=0){
                    var r=Reports[c.ClinicLot];var v=c.Visit;
                    if(v.Call>=0){r.Today.Cases++;if(v.Emergency)r.Today.Critical++;}
                    if(v.Start>=0 && v.Start<1440){r.Today.Starts++;r.Today.Wait+=v.Start-v.Arrival;}
                    if(v.Loss(1440)>v.Loss(0))r.Today.Late++;
                    Reports[c.ClinicLot]=r;
                }
            }
            for(int j=0;j<Counters[4];j++){
                int lot=Buildings[j];if(!Reports.TryGetValue(lot,out var r))continue;
                r.Today.ShiftCapacity=r.Crew.Positions;
                r.Today.ShiftOutput=r.Crew.Output;
                Reports[lot]=r;
                if(!IsBusiness(r.Kind) || r.Bankrupt)continue;
                var t=Map[lot];var net=Networks[t.group];
                int capacity=Catalog.JobCapacity(t),workers=r.Today.Staff-r.Today.Absent;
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
                Reports[lot]=r;
            }
        }
        static bool IsBusiness(Kind k)=>k==Kind.Shops||k==Kind.Industry;
    }
}
