using System;

namespace Haven {
    // Saved at the actual letting review. A later change in demand must not
    // rewrite why the last applicant declined these premises.
    public enum TenantWait : byte { None, Failures, Road, Power, Water, Access, Staff, Customers, Demand, Sales }
    public partial struct Operations {
        public TenantWait LastRefusal;
        internal string ViewingNote=>LastRefusal switch{
            TenantWait.Failures=>"Two failures at this size within a year",
            TenantWait.Road=>"No road connection",
            TenantWait.Power=>"No power at the last viewing",
            TenantWait.Water=>"No water at the last viewing",
            TenantWait.Access=>"No reachable labor market",
            TenantWait.Staff=>"Too few reachable workers for this size",
            TenantWait.Customers=>"Too few shoppers within reach",
            TenantWait.Demand=>"Weak demand and no viable fallback",
            TenantWait.Sales=>"Waiting for a month of retail evidence",
            _=>"No recorded refusal"
        };
        // A warning, never a prediction of the actual exit day.
        internal bool CashRisk=>Weekly<0&&Capital<=-2L*Weekly||
            Month.Days>=3&&Month.Profit<0&&(long)Capital*Month.Days<=-14*Month.Profit;
        internal bool Troubled=>!Bankrupt&&(Losing||CashRisk);
        internal string TradingState=>Bankrupt?"To let":CashRisk?"Low cash":LosingMarket?"Losing share":
            Losing?"Losses":Weekly<0?"Watch":Weekly>0?"In profit":"No trend";
        internal int TradingScore=>Bankrupt?0:CashRisk?20:Losing?40:Weekly<=0?60:100;
    }

    internal struct CrewOutcome {
        internal int employed,seeking,inactive,unknown,back;
        internal int Count=>employed+seeking+inactive+unknown;
    }

    internal struct PayReview {
        internal int day,revision,lot,from,to,staff,payroll,proposed;
        internal EmployerClose employer;
        internal int DailySaving=>payroll/30-proposed/30;
    }

    public sealed partial class CitySim {
        internal CrewOutcome TraceCrew(ClosedFirm closed){
            var result=new CrewOutcome();
            foreach(int id in closed.Workers??Array.Empty<int>()){
                if(!TryCitizen(id,out var c))result.unknown++;
                else if(c.HasJob){
                    result.employed++;
                    if(c.Work==closed.Lot)result.back++;
                }else if(c.SeekingWork)result.seeking++;
                else result.inactive++;
            }
            result.unknown+=Math.Max(0,closed.Jobs-result.Count);
            return result;
        }

        // Same worker, grade and personal contract. Only the company rate changes.
        internal bool ReviewPay(int lot,int step,out PayReview q){
            q=default;
            if((uint)lot>=Tiles.Length||Region!=null||Math.Abs((long)step)!=5)return false;
            var r=Report(lot);
            int rate=r.WagePremium+step;
            if(!Catalog.Business(r.Kind)||r.Bankrupt||r.Crew.Hired<=0||rate<LowestPay||rate>30)return false;
            q=new PayReview{day=State.Day,revision=Revision,lot=lot,from=r.WagePremium,to=rate,
                employer=EmployerClose.At(lot,Tiles[lot],r)};
            foreach(ref readonly var worker in ScheduledRoster){
                if(worker.Work!=lot)continue;
                var c=worker;
                q.staff++;q.payroll+=c.Salary;
                c.Career.CompanyRaise=rate;
                q.proposed+=c.Salary;
            }
            return q.staff==r.Crew.Hired&&q.payroll==r.Payroll;
        }
        internal bool ApplyPayReview(PayReview q){
            if(q.day!=State.Day||q.revision!=Revision||!ReviewPay(q.lot,q.to-q.from,out var now)||
                !q.employer.Same(now.employer)||q.from!=now.from||q.staff!=now.staff||
                q.payroll!=now.payroll||q.proposed!=now.proposed)return false;
            return SetBusinessTerms(q.lot,Report(q.lot).Sourcing,q.to,true);
        }
        internal bool RecoveryAt(int zone,int day,out NeighborhoodPoint point){
            foreach(var close in NeighborhoodsOn(day)){
                if(close.zone!=zone)continue;
                point=close;
                return true;
            }
            point=default;return false;
        }
        internal int TradeDemand(int lot){
            var t=Tiles[lot];
            if(!t.connected||t.group==0)return -1;
            if(Catalog.Mixed(t)){t.kind=Kind.Shops;t.design=0;}
            return DemandAt(lot,t.group,t);
        }
    }
}
