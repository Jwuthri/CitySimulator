using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    // Meets the developers through the real HUD: their page, a proposal, an
    // approval with fewer floors, a refusal and the building that follows. Run it
    // with ./Tools/mac.sh developers.
    public sealed partial class Mayor
    {
        IEnumerator DeveloperFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Developers failed "+what);}
            HousingBook.Proof=true;
            int At(Predicate<HousingProject> want)=>sim.Book.projects.FindIndex(want);
            // Runs days until something happens.
            IEnumerator Until(Func<bool> done,int most,string what){
                int d=0;
                for(;d<most&&!done();d++){
                    try{sim.Step();}
                    catch(Exception e){Debug.LogException(e);Application.Quit(1);yield break;}
                    if(d%5==4)yield return null;
                }
                view.Changed();RefreshMap();
                Check(done(),what+" within "+most+" days");
                Debug.Log($"Developers {city} day {wallet.Day}: {what} after {d} days");
            }
            bool Waiting(HousingProject p)=>p.stage==SiteStage.Proposed&&p.plan==PlanState.Waiting;
            IEnumerator Look(long address,float far){
                LocateHome(address);goalDistance=distance=far;focus=goal;PlaceCamera();noticeEnd=0;
                for(int n=0;n<30;n++)yield return null;
            }
            cycle=false;clock=localTime=11.2f;SetSpeed(0);Close();
            yield return Until(()=>At(Waiting)>=0,400,"a proposal");
            if(At(Waiting)<0)yield break;
            Open(Panel.Housing);ShowMarket(BuildersPage);noticeEnd=0;yield return photo("DeveloperCompanies");
            ShowMarket(PlansPage);noticeEnd=0;yield return photo("DeveloperPermits");
            var first=sim.Book.projects[At(Waiting)];
            yield return Look(first.address,150);
            OpenPlan(first.address);yield return photo("DeveloperProposal");
            // One floor less, then approve with the real buttons.
            // The page starts with the address, 30 points high.
            const float terms=174+30-4+24+23+67+21*5+5+22;
            if(first.top>1){
                yield return Press(W-351+164,terms+14);
                Check(planLevel==first.top-1,"fewer floors");
                yield return photo("DeveloperNegotiation");
                bool agrees=sim.Book.Accepts(sim.Book.Lower(first,planLevel),planSocial,planLevy);
                if(!agrees){yield return Press(W-351+291,terms+14);Check(planLevel==first.top,"all floors again");}
            }
            float buttons=terms+31*(first.units>0?3:2)+21+22+26+18;
            yield return Press(W-351+74,buttons);
            Check(sim.Book.projects[At(p=>p.address==first.address)].plan==PlanState.Approved,"approve a proposal");
            yield return photo("DeveloperApproved");Close();
            yield return Until(()=>tiles[(int)(-1-first.address)].build>0&&At(p=>p.address==first.address&&p.stage==SiteStage.None)>=0,240,"work on "+first.kind);
            yield return Look(first.address,130);yield return photo("DeveloperSite");
            yield return Until(()=>tiles[(int)(-1-first.address)].build==0,240,"the finished building");
            yield return Look(first.address,130);yield return photo("DeveloperBuilding");
            yield return Until(()=>At(Waiting)>=0,400,"another proposal");
            int next=At(Waiting);
            if(next>=0){
                var second=sim.Book.projects[next];
                yield return Look(second.address,150);
                OpenPlan(second.address);
                yield return Press(W-351+231,terms+31*(second.units>0?3:2)+21+22+26+18);
                Check(sim.Book.projects[At(p=>p.address==second.address)].plan==PlanState.Refused,"refuse a proposal");
                yield return photo("DeveloperRefused");
            }
            ShowMarket(BuildersPage);noticeEnd=0;yield return photo("DeveloperRecords");Close();
            Debug.Log("Developers finished");
        }
    }
}
