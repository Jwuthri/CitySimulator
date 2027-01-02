using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven {
    public sealed partial class CitySim {
        // Replay only the pinned queue. A household is counted once even with siblings.
        internal (int queue,int reachable,int homes,int overlap) QueueReach(int source,Tile candidate,int id,int group,int minute){
            bool school=candidate.kind==Kind.School;
            int queue=0,reachable=0,homes=0,overlap=0,last=-1;
            for(int j=0;j<living;j++){
                var c=residents[j];
                bool waiting;
                if(school){
                    if(c.Age<6||c.Age>=18)continue;
                    waiting=c.School<0&&sites[c.Home].SchoolId==source;
                    if(!waiting&&c.School!=source)continue;
                }else{
                    if(c.ClinicLot!=source||c.Visit.Arrival>minute||c.Visit.Finish<=minute)continue;
                    waiting=c.Visit.Start>minute;
                }
                if(waiting)queue++;
                if(school&&Catalog.Independent(candidate)&&Journey.HouseholdTier(c,Tiles[c.Home])<2)continue;
                if(group==0||sites[c.Home].Group!=group||
                    Journey.ServiceDistance(c.Home,id,candidate,size,State.Outreach)==int.MaxValue)continue;
                if(!waiting){overlap++;continue;}
                reachable++;
                if(last!=c.Home){last=c.Home;homes++;}
            }
            return(queue,reachable,homes,overlap);
        }
    }
    public sealed partial class Mayor {
        int pinnedFacility=-1;
        (int source,int revision,int id,int width,int depth,int minute,int group,int design) queueKey;
        (int queue,int reachable,int homes,int overlap) catchment;
        void CompareAt(int id){
            var t=tiles[id];
            PickTool((int)t.kind);design[tool]=t.design;
            preferredSize[tool]=new Vector2Int(t.Width,t.Depth);
            queueKey=default;pinnedFacility=id;Preview();
        }
        void CompareCandidate(){
            if(pinnedFacility<0||hover<0||problem!=null||brush.Count==0||!(SingleLot||FreeLot&&frontParcels.Count==1))return;
            var t=ServicePreview();
            if(t.kind!=tiles[pinnedFacility].kind)return;
            int id=FreeLot?frontParcels[0].address:previewLot.Address;
            int group=ServiceGroup(t,previewLot),minute=(int)(localTime*60);
            var key=(pinnedFacility,sim.Revision,id,t.Width,t.Depth,minute,group,t.design);
            if(!queueKey.Equals(key)){
                queueKey=key;catchment=sim.QueueReach(pinnedFacility,t,id,group,minute);
            }
            sim.SiteSupply(group,out int power,out int water);
            bool supplied=group!=0&&power>=Catalog.PowerLoad(t)&&water>=Catalog.WaterLoad(t);
            int posts=Catalog.JobCapacity(t);t.jobs=posts;
            int seats=t.kind==Kind.School?posts*Catalog.PupilsPerTeacher:Catalog.OnDuty(t,minute);
            int gain=supplied?Min(seats,catchment.reachable):0;
            float x=22,y=contextVisible?396:350;
            PlannerSheet(R(x,y,334,194));x+=16;y+=9;
            Txt(R(x,y,302,26),"Second site   ·   pinned queue",16,TypeInk,true);
            Txt(R(x,y+30,302,23),$"{catchment.reachable} of {catchment.queue} waiting in reach   ·   {catchment.homes} homes",13,SecondaryInk);
            Txt(R(x,y+54,302,23),$"{catchment.overlap} already served in overlap",13,SecondaryInk);
            Txt(R(x,y+78,302,23),$"Now +0   ·   After {posts} hires, up to +{gain}",14,AccentInk,true);
            Txt(R(x,y+102,302,23),supplied?$"At least {catchment.queue-gain} still waiting":"Needs road, power and water",13,supplied?SecondaryInk:ErrorInk);
            Txt(R(x,y+126,302,23),$"{Money(price)} once   ·   {Money(Catalog.Upkeep(t))}/mo staffed",13,TypeInk);
            Txt(R(x,y+150,302,23),t.kind==Kind.School?"Existing pupils · lessons depend on reassignment":"Estimate before reassignment and new demand",12,SecondaryInk);
        }
    }
}
