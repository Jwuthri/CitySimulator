using System.Collections.Generic;

namespace Haven
{
    public sealed partial class CitySim
    {
        public bool SetHiring(int lot,bool manual){
            if(!reports.TryGetValue(lot,out var r) || r.Crew.Positions<=0)return false;
            r.ManualHiring=manual;
            reports[lot]=r;
            Refresh();
            return true;
        }

        bool EligibleInGroup(int group,Citizen c)=>c.RegionalJob==0 && c.Age>=18 && c.Age<65 &&
            c.ClinicLot<0 && c.Career.SearchDay<=State.Day && map[c.Home].group==group;
        bool Eligible(int lot,Citizen c)=>c.Work!=lot && EligibleInGroup(map[lot].group,c);

        internal int LocalApplicants(int group){
            if(group==0)return 0;
            int count=0;
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(c.Work<0&&EligibleInGroup(group,c))count++;
            }
            return count;
        }

        internal int LocalVacancies(int lot,Operations report){
            int reserved=Region!=null && regionalOffers.IsCreated && regionalOffers.Length>map.Length
                ?regionalOffers[regionalOffers.Length-map.Length+lot]:0;
            return System.Math.Max(0,report.Crew.Vacancies-reserved);
        }

        public void Candidates(int lot,bool transfers,List<Citizen> result){
            result.Clear();
            if(!reports.TryGetValue(lot,out var r) || r.Bankrupt || LocalVacancies(lot,r)==0 ||
                !map[lot].power || !map[lot].water || map[lot].group==0)return;
            for(int i=0;i<living;i++){
                var c=residents[i];
                if((c.Work>=0)==transfers && Eligible(lot,c))result.Add(c);
            }
        }

        public Citizen Offer(int lot,Citizen c){
            var r=Report(lot);
            c.Career.EndContract();
            c.Career.Assign(r.Kind,c.Age,c.Id);
            c.Career.PlayerContract=true;c.Career.FormerJob=0;
            c.Work=lot;c.Employer=r.Kind;
            c.Career.CompanyRaise=r.WagePremium;
            if(r.Kind==Kind.Clinic)c.Shift=DefaultShift(c);
            return c;
        }

        // Require the same source employer the player saw when choosing a transfer.
        public bool Recruit(int lot,int id,int source){
            if(!reports.TryGetValue(lot,out var r) || r.Bankrupt || LocalVacancies(lot,r)==0 ||
                !map[lot].power || !map[lot].water || map[lot].group==0 ||
                !TryCitizen(id,out var c) || c.Work!=source || !Eligible(lot,c))return false;
            if(source>=0){
                var old=Report(source);
                old.TransfersOut++;
                reports[source]=old;
            }
            r.Recruits++;
            reports[lot]=r;
            residents[lastLookup]=Offer(lot,c);
            Refresh();
            return true;
        }

        public bool Dismiss(int lot,int id){
            if(!reports.TryGetValue(lot,out var r) || !TryCitizen(id,out var c) || c.Work!=lot)return false;
            r.Dismissals++;
            r.ManualHiring=true;
            reports[lot]=r;
            c.Work=-1;
            c.Career.EndContract();
            c.Career.SearchDay=State.Day+3;
            residents[lastLookup]=c;
            Refresh();
            return true;
        }

        int DefaultShift(Citizen c){
            int seat=0;
            for(int i=0;i<living;i++){
                var person=residents[i];
                if(person.Id==c.Id)break;
                if(person.Work==c.Work)seat++;
            }
            return (seat+1)%3;
        }

        public Citizen PreviewContract(Citizen c,int pay,int schedule,bool course){
            c.Career.PlayerContract=true;
            c.Career.PayChange=pay;

            if(c.Employer==Kind.Clinic)c.Shift=schedule>0?schedule-1:
                c.Career.Schedule==0?c.Shift:DefaultShift(c);
            c.Career.Schedule=schedule;
            if(course && c.Grade<2 && c.Career.Lessons==0)c.Career.Lessons=5;
            return c;
        }

        public bool SetContract(int lot,int id,int pay,int schedule,bool course){
            if(lot<0 || pay< -30 || pay>50 || pay%5!=0 || schedule<0 || schedule>3 ||
                !TryCitizen(id,out var c) || c.Work!=lot)return false;
            residents[lastLookup]=PreviewContract(c,pay,schedule,course);
            Refresh();
            return true;
        }
    }
}
