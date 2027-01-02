using System;
using Unity.Mathematics;

namespace Haven
{
    // This ledger contains only completed days. A refresh may change today's
    // assignment, but cannot award experience or count an absence twice.
    [Serializable]
    public struct Career
    {
        public Kind Field;
        public int Practice, Strain, Days, Missed, Medical;
        public int SchoolDays, SchoolCredit;
        // Store only the deficit so pre-ledger attendance retains its earned value.
        public int RatedDays, LostLessonUnits;
        internal const int Unit=65536;
        internal int InstructionUnits=>math.max(0,SchoolDays*Unit-LostLessonUnits);
        internal int FullLessons=>InstructionUnits/Unit;
        public int EntryCredit=>math.clamp(FullLessons/30,0,10);

        public int PayChange, Schedule, Lessons, SearchDay, CompanyRaise;

        public bool PlayerContract;
        // Pay level this adult has reached, 1 to 3. Newcomers take the level of
        // their first home; from then on it only rises with a promotion.
        public byte Level;
        public int LayoffDay,FormerJob;
        // Day of the last search that found no post worth the trip, plus one.
        // Negative when nothing was open and others changed jobs afterwards.
        public int Looked;
        // Search once a day. A reload or an edit does not repeat a failed search.
        internal bool Searching(int day,bool advance)=>day>=SearchDay&&(advance||math.abs(Looked)!=day+1);

        internal void EndContract(){
            PlayerContract=false;
            CompanyRaise=PayChange=Schedule=Lessons=0;
        }

        internal void Assign(Kind field,int age,int id)
        {
            if(field==Kind.Empty || field==Field)return;
            // Experienced workers carry up to half a training month across
            // trades. They still have to qualify at the new workplace.
            int prior=Field==Kind.Empty?math.min(math.max(0,age-18)*30,
                (int)(math.hash(new uint2((uint)id,4381u))%241)):math.min(15,math.max(0,Practice-SchoolCredit)/12);
            SchoolCredit=Field==Kind.Empty?EntryCredit:0;
            prior+=SchoolCredit;
            Field=field;
            Practice=prior;
        }

        internal void SettleDay(Citizen worker,Unity.Collections.NativeHashMap<int,Operations> reports)
        {
            int credit=0;
            if(worker.School>=0&&worker.Age<18&&reports.TryGetValue(worker.School,out var r)&&
                r.Kind==Kind.School&&!r.Cleared)credit=SchoolDay.Share(r);
            Complete(worker,credit);
        }

        internal void Complete(Citizen worker,int credit=Unit)
        {
            if(worker.Age>=6&&worker.Age<18&&worker.School>=0&&worker.ClinicLot<0)
            {
                if(SchoolDays<4320){
                    SchoolDays++;RatedDays++;LostLessonUnits+=Unit-credit;
                }
            }
            else if(Level==0&&worker.Age>=18)Level=(byte)worker.IncomeTier;
            bool hired=worker.HasJob;
            Days=((Days<<1)|(hired?1:0))&0x1fffffff;
            Missed=((Missed<<1)|(worker.Absent?1:0))&0x1fffffff;
            Medical=((Medical<<1)|(hired && worker.ClinicLot>=0?1:0))&0x1fffffff;
            if(!hired || worker.Absent){
                Strain=math.max(0,Strain-42);
                return;
            }
            Practice++;
            // Regional shifts have no local training or recovery scheduler.
            if(worker.RegionalJob!=0){
                Strain=math.max(0,Strain-42);
                return;
            }
            if(Lessons>0){
                Practice+=5;
                Lessons=Practice>=180?0:Lessons-1;
            }
            Strain=math.min(65,Strain+1+worker.Commute/45+(worker.Night?1:0));
        }
    }

    public partial struct Citizen
    {
        public Career Career;
        public int ShiftStart;
        public bool Night => Employer==Kind.Clinic && Shift==0;
        public bool RecoveryDay => Work>=0 && Career.Strain>=55;
        public bool Absent => Work>=0 && (ClinicLot>=0 || RecoveryDay);
        public int ScheduledDays => math.countbits((uint)Career.Days)+(HasJob?1:0);
        public int MissedDays => math.countbits((uint)Career.Missed)+(Absent?1:0);
        public int MedicalDays => math.countbits((uint)Career.Medical)+(Work>=0 && ClinicLot>=0?1:0);
        public bool Qualified => Career.Practice>=30;
        public int Grade => Career.Practice>=180?2:Qualified?1:0;
        public string GradeName => Grade==2?"Senior":Grade==1?"Trained":"Trainee";
        public int Fatigue => math.clamp(Career.Strain+Commute/2+(100-Health)/2+(Night?15:0),0,100);
        public int BasePay => PayOf(IncomeTier);
        internal static int PayOf(int level)=>level==1?2650:level==3?7650:4480;
        public int TrainingLoss => Grade==2?0:Grade==1?5:15;
        public int PayLoss => PayLossFor(Salary);
        internal int PayLossFor(int salary) => math.clamp((BasePay-salary)*50/BasePay,0,10);
        public int FatigueLoss => Fatigue/4;
        public int Satisfaction => SatisfactionFor(Salary,Fatigue);
        internal int SatisfactionFor(int salary,int fatigue) => math.clamp(76+math.clamp((salary-BasePay)*50/BasePay,-25,10)
            +Career.PayChange-fatigue/2-(Night?8:0)+(Career.Lessons>0?7:0),0,100);
        // Daily draw in tenths of a percent. Persistent dissatisfaction
        // accumulates across shifts, and a resignation costs three search days.
        public const int QuitDrawRange=1000;
        public float QuitRisk => Work<0?0:RiskFor(Satisfaction)*100f/QuitDrawRange;
        internal bool PlansResignation(int day){
            int risk=Work<0?0:RiskFor(Satisfaction);
            return risk>0&&Age<65&&math.hash(new uint3((uint)Id,(uint)day,947u))%QuitDrawRange<risk;
        }
        internal static int RiskFor(int satisfaction) => math.clamp((48-satisfaction+2)/3,0,15);
        public int MoraleLoss => MoraleLossFor(Satisfaction);
        internal static int MoraleLossFor(int satisfaction) => math.max(0,60-satisfaction)/3;
        public int CourseLoss => Career.Lessons>0?20:0;
        public int Productivity => Work<0 || Absent?0:100-TrainingLoss-PayLoss-FatigueLoss-MoraleLoss-CourseLoss;
        public int ShiftMinutes => (Productivity*480+50)/100;
    }

    [Serializable]
    public struct Workforce
    {
        public int Positions, Hired, Absent, TrainingLoss, FatigueLoss, PayLoss, Output;
        public int Night, Day, Evening, SatisfactionSum, AtRisk, MoraleLoss, CourseLoss;
        internal int Contracts; // Terms the player agreed by hand. Counted again with every payroll.
        public int Satisfaction => Hired==0?0:SatisfactionSum/Hired;
        public int Vacancies => math.max(0,Positions-Hired);
        public int Efficiency => Positions==0?0:(Output+Positions/2)/Positions;
        public int OnDuty(int minute)=>minute<480?Night:minute<960?Day:Evening;
        public void Include(Citizen c) => Include(c,c.Salary,c.Fatigue);

        // Reuse payroll inputs and the individual deductions when accumulating
        // workforce totals. Salary includes a deterministic per-worker hash.
        internal void Include(Citizen c,int salary,int fatigue)
        {
            Hired++;
            if(c.Career.PlayerContract)Contracts++;
            int satisfaction=c.SatisfactionFor(salary,fatigue);
            SatisfactionSum+=satisfaction;
            if(c.Work>=0&&Citizen.RiskFor(satisfaction)>0)AtRisk++;
            if(c.Absent){Absent++;return;}
            int training=c.TrainingLoss, pay=c.PayLossFor(salary), tired=fatigue/4;
            int morale=Citizen.MoraleLossFor(satisfaction), course=c.CourseLoss;
            TrainingLoss+=training;
            FatigueLoss+=tired;
            PayLoss+=pay;
            MoraleLoss+=morale;
            CourseLoss+=course;
            if(c.Work>=0)Output+=100-training-pay-tired-morale-course;
            if(c.Employer==Kind.Clinic){
                if(c.Shift==0)Night++;else if(c.Shift==1)Day++;else Evening++;
            }
        }
    }
}
