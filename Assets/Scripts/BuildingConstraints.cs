using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        int watchedStress=-1;
        void CheckRecovery(){
            if(watchedStress>=0&&watchedStress<tiles.Length){
                var t=tiles[watchedStress];
                if(t.distress==0&&t.level>0&&t.connected&&t.power&&t.water&&t.mood>=22&&Zoned(t.kind)){
                    Notify(Location(watchedStress)+" has recovered");watchedStress=-1;
                }
            }
            int id=compareLot>=0?compareLot:selected;
            if(id>=0&&id<tiles.Length&&tiles[id].distress>0)watchedStress=id;
        }
        string LotConstraints(Tile t,int id){
            string a=null,b=null;
            void Flag(string text){
                if(a==null)a=text;else b??=text;
            }
            if(!t.connected)Flag("Road access");
            if(!t.power)Flag("Power");
            if(!t.water)Flag("Water");
            if(t.build>0)Flag("Construction");
            if(t.kind==Kind.Homes){
                var quote=sim.Property(id);
                if(quote.Stress>0)Flag("Housing costs");
                if(!t.health)Flag("Clinic access");
                if(!t.education)Flag("School access");
            }
            if(t.refuse>0&&Zoned(t.kind))Flag(t.refuse.ToString("N0")+" waste waiting");
            if(Catalog.FilledJobs(t)<Catalog.JobCapacity(t))Flag("Vacancies");
            if(t.distress>0)Flag("Decline risk");
            if(t.condition.Active)Flag(StageLabel(t));
            return a==null?"":a+(b==null?"":"   ·   "+b);
        }

        // This is geographic reach among initially uncovered homes, separate
        // from enrolment or clinic admissions, which depend on staffing.
        int reachSource=-1,reachVersion=-1,reachKey;
        string reachLabel;
        CitySim reachCity;
        string FacilityBenefit(Tile t,Footprint site){
            int group=ServiceGroup(t,site),radius=Catalog.Reach(t,wallet.Outreach);
            int code=System.HashCode.Combine(group,radius,t.kind,t.Width,t.Depth,Catalog.JobCapacity(t),Catalog.PowerLoad(t),Catalog.WaterLoad(t));
            if(reachCity==sim&&reachVersion==sim.Revision&&reachSource==site.Address&&reachKey==code)return reachLabel;
            reachCity=sim;reachSource=site.Address;reachKey=code;reachVersion=sim.Revision;
            if(group==0)return reachLabel="Needs a road connection";
            sim.SiteSupply(group,out int power,out int water);
            if(power<Catalog.PowerLoad(t))return reachLabel="Power capacity is too low";
            if(water<Catalog.WaterLoad(t))return reachLabel="Water capacity is too low";
            int hires=Min(sim.LocalApplicants(group),Catalog.JobCapacity(t));
            int served=0;bool school=t.kind==Kind.School;
            var ring=new ServiceRing(N,site.Address,site.SizeTile(t,site.Address),wallet.Outreach);
            while(ring.Next(out int id)){
                ref var home=ref tiles[id];
                if(home.kind!=Kind.Homes||home.group!=group||home.build>0||home.lotParent!=0||(school?home.education:home.health))continue;
                served+=home.people;
            }
            string limit=hires==0?"no local staff":school?(hires*Catalog.PupilsPerTeacher)+" seats":((hires+2)/3)+" rooms";
            return reachLabel=$"+{served:N0} in reach   ·   "+limit;
        }
    }
}
