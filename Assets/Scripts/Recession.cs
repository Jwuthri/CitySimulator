using static System.Math;

namespace Haven
{
    public sealed partial class CityState
    {
        public int reviewDay,layoffs,frozenJobs,restoredJobs,layoffLot;
    }
    public sealed partial class CitySim
    {
        // A firm reviews its establishment once per monthly quote. A vacant
        // post is removed before anyone loses a job. Keep a core crew.
        void OpenMarket(){
            ref var e=ref State.economy;
            if(e.sampled<=e.applied)return;
            e.Open();
            State.reviewDay=State.Day+1;
            State.layoffLot=State.layoffs=State.restoredJobs=0;
            if(e.phase!=2&&State.frozenJobs==0)return;
            State.frozenJobs=0;
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                var t=Tiles[id];
                if(!Catalog.Business(t.kind)&&!Catalog.Mixed(t))continue;
                int prior=t.condition.suspended;
                t.condition.suspended=0;
                int posts=Catalog.JobCapacity(t),cut=0;
                var firm=Report(id);
                if(posts>1&&!firm.Bankrupt&&t.build==0){
                    if(e.phase==2){
                        bool struggling=firm.LastMonth.Profit<0||firm.Today.Profit<0;
                        int decline=Clamp(100-e.Orders+(struggling?10:-5),0,40);
                        // Profitable firms absorb shallow shocks. More severe
                        // contractions also affect otherwise solvent employers.
                        if(struggling||e.Orders<=87)
                            cut=Min(posts/2,Max(1,(posts*decline+50)/100));
                        cut=Max(cut,Min(posts/2,prior));
                    }else if(e.phase==3)cut=Max(0,prior-Max(1,(posts+9)/10));
                }
                State.frozenJobs+=cut;
                if(prior==cut)continue;
                if(cut<prior)State.restoredJobs+=prior-cut;
                t.condition.suspended=cut;
                t.condition.review=cut>prior?State.reviewDay:0;
                Tiles[id]=map[id]=t;
                stableParcels=false;
            }
        }

        void PublishCuts(){
            if(State.reviewDay!=State.Day)return;
            ref var v=ref State.civic;
            int largest=0;
            if(State.frozenJobs>0)for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(Tiles[id].condition.review!=State.Day)continue;
                var r=Report(id);
                if(r.cutDay!=State.Day)continue;
                State.layoffs+=r.redundancies;
                if(r.redundancies>largest){largest=r.redundancies;State.layoffLot=id+1;}
            }
            if(State.layoffs>0){
                CivicLife.Add(ref v.paper,State.Day,"Employers cut payrolls",
                    $"{State.layoffs:N0} laid off   ·   {State.frozenJobs:N0} posts suspended   ·   Applications reopen in 7 days",State.layoffLot-1);
                if(v.tracked>0&&ChroniclePerson(v.tracked,out var c)&&c.Career.LayoffDay==State.Day)
                    CivicLife.Add(ref v.album,State.Day,c.Name+" was laid off","Job search resumes on day "+c.Career.SearchDay,c.Career.FormerJob-1);
            }else if(State.restoredJobs>0)
                CivicLife.Add(ref v.paper,State.Day,"Employers reopen positions",State.restoredJobs+" positions returned to the job market");
        }
    }
}
