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

        internal string ApplicantBlock(int group,in Citizen c){
            if(c.Age<18||c.Age>=65)return "Outside working age";
            if(c.RegionalJob!=0)return "Employed outside the city";
            if(c.ClinicLot>=0)return "In medical care";
            if(c.Career.SearchDay>State.Day)return "Waiting to resume job search";
            if(group==0||map[c.Home].group!=group)return "Disconnected streets";
            return null;
        }
        bool EligibleInGroup(int group,Citizen c)=>ApplicantBlock(group,c)==null;
        bool Eligible(int lot,Citizen c)=>c.Work!=lot && EligibleInGroup(map[lot].group,c);

        internal string VacancyBlock(int lot){
            if(!reports.TryGetValue(lot,out var r))return "No employer here";
            if(r.Bankrupt)return "Business closed";
            if(map[lot].group==0)return "No connected street";
            if(!map[lot].power||!map[lot].water)return !map[lot].power?"Power unavailable":"Water unavailable";
            if(r.Crew.Vacancies==0)return r.Crew.Positions==0?"No positions":"All positions filled";
            return LocalVacancies(lot,r)==0?"Reserved for regional workers":null;
        }

        // Same home slot, household strength and pay-adjusted threshold as
        // EmploymentJob.Seekers / Rank. This is a filter, not a reservation.
        internal (int minutes,int limit) JobAccess(int lot,in Citizen c){
            int from=ZoneFor(c.Home),to=ZoneFor(lot);
            if(to<0||map[c.Home].group==0||map[c.Home].group!=map[lot].group)return default;
            if(from<0){
                int best=int.MaxValue;
                for(int z=0;z<zones.Length;z++){
                    if(zones[z].Group!=map[c.Home].group)continue;
                    int d=Journey.Blocks(c.Home,zones[z].Anchor,size);
                    if(d<best){best=d;from=z;}
                }
            }
            if(from<0)return default;
            int strength=50;
            if(ScheduledById(c.Id,out _,out int slot)){
                for(int i=sites[c.Home].FirstMarket;i<markets.Length&&markets[i].Home==c.Home;i++){
                    var m=markets[i];
                    if(m.First<=slot&&slot<m.First+m.Members&&m.First+m.Members<=map[c.Home].people){
                        strength=m.Strength;break;
                    }
                }
            }
            int reserve=LaborRules.Reserve(strength,c.Career,State.Day);
            var field=c.Career.Field;
            var trade=Catalog.Mixed(map[lot])?Kind.Shops:map[lot].kind;
            int raise=Catalog.Business(trade)?Report(lot).WagePremium:0;
            int bonus=LaborRules.Bonus(field,field==Kind.Empty?0:c.Grade,trade,raise);
            return (ZoneMinutes(from,to),LaborRules.Limit(reserve)-LaborRules.Level(0,bonus));
        }

        internal int LocalApplicants(int group){
            if(group==0)return 0;
            int count=0;
            for(int i=0;i<living;i++){
                var c=residents[i];
                if(c.Work<0&&EligibleInGroup(group,c))count++;
            }
            return count;
        }

        internal static int OpenLocalPosts(int vacancies,int reserved)=>System.Math.Max(0,vacancies-reserved);

        internal int LocalVacancies(int lot,Operations report){
            int reserved=Region!=null && regionalOffers.IsCreated && regionalOffers.Length>map.Length
                ?regionalOffers[regionalOffers.Length-map.Length+lot]:0;
            return OpenLocalPosts(report.Crew.Vacancies,reserved);
        }

        public void Candidates(int lot,bool transfers,List<Citizen> result){
            result.Clear();
            if(VacancyBlock(lot)!=null)return;
            for(int i=0;i<living;i++){
                var c=residents[i];
                if((c.Work>=0)==transfers && Eligible(lot,c))result.Add(c);
            }
        }

        // Proposed yards have no operations entry yet. Match the hiring list's
        // eligibility and ordering, taking each resident at most once.
        internal List<Citizen> YardApplicants(int id,int group,int slots){
            var result=new List<Citizen>(2);
            if(group==0)return result;
            if(map[id].kind==Kind.Waste){
                if(!reports.TryGetValue(id,out var r)||r.Bankrupt||!map[id].power||!map[id].water)return result;
                slots=System.Math.Min(slots,LocalVacancies(id,r));
            }
            int limit=System.Math.Min(2,slots);
            for(int pass=0;pass<2;pass++)for(int j=0;j<living&&result.Count<limit;j++){
                var c=residents[j];
                if((c.Work>=0)==(pass==1)&&c.Work!=id&&EligibleInGroup(group,c))result.Add(c);
            }
            return result;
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
            if(VacancyBlock(lot)!=null ||
                !TryCitizen(id,out var c) || c.Work!=source || !Eligible(lot,c))return false;
            int recruited=lastLookup;
            if(Tiles[lot].kind==Kind.School)TrackQueue(lot,lot,Tiles[lot],Tiles[lot].group,0,0,source);
            else if(source>=0&&Tiles[source].kind==Kind.School)TrackQueue(source,source,Tiles[source],Tiles[source].group,0);
            if(source>=0){
                var old=Report(source);
                old.TransfersOut++;
                reports[source]=old;
            }
            var r=reports[lot];
            r.Recruits++;
            reports[lot]=r;
            residents[recruited]=Offer(lot,c);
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
