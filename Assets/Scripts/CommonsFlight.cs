using System.Collections;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator CheckCommons(System.Func<string,IEnumerator> photo)
        {
            void Test(bool ok,string what){if(!ok)Debug.LogError("Crowd test failed - "+what);}
            bool VerifyPeople(){
                if(tourPlan==null||neighborFloor<0||floorStudio==null){Test(false,"no floor");return false;}
                string error=CrowdLayout.Check(tourPlan,neighborFloor,neighbors,neighborCount);
                Test(error==null,error);
                for(int i=0;i<neighborCount;i++){
                    var actor=neighbors[i];
                    var c=actor.Person;
                    Test(c.Id!=tourOwner&&c.Destination(localTime)==tourPlan.Lot&&!c.Trip(localTime,out _,out _,out _),"visitor schedule");
                    for(int j=0;j<i;j++)Test(neighbors[j].Person.Id!=c.Id,"duplicate person");
                    Test(sim.TryResident(c.Home,actor.Slot,out var actual)&&c.Id==actual.Id,"member lookup");
                    bool atHome=c.Home==tourPlan.Lot&&!(c.Work==c.Home&&c.Working((int)(localTime*60)));
                    var p=PlanAt(c,tourPlan.Lot,atHome);
                    Test(p.WingIndex==tourPlan.WingIndex&&p.TargetFloor==neighborFloor&&p.TargetRoom==actor.Room,"assigned room "+c.Id);
                }
                return true;
            }
            SetSpeed(0);Close();localTime=7.78f;clock=11;noticeEnd=0;
            yield return null;Open(Panel.People);yield return photo("BusyShortcut");
            yield return Press(W-142,132);
            if(!VerifyPeople())yield break;
            Test(!NearStreet&&floorStudio.VisibleNeighbors>=2,"need several visible people");
            Debug.Log($"QA indoor crowd {city} address {tourPlan.Lot} wing {tourPlan.WingIndex+1} floor {neighborFloor+1}, {floorGuests.Count} present, {neighborCount} placed, {floorStudio.VisibleNeighbors} visible");
            yield return photo("Neighbors");
            if(neighborCount==0)yield break;
            Vector3[] start=new Vector3[neighborCount];
            for(int i=0;i<start.Length;i++)start[i]=neighbors[i].Position;
            yield return null;yield return null;
            Test(neighbors[0].Position==start[0],"motion while paused");
            float since=Time.realtimeSinceStartup;
            int moving=0;
            SetSpeed(1);
            for(int frame=0;frame<180;frame++){
                yield return null;
                if(frame%15==0){
                    var error=CrowdLayout.Check(tourPlan,neighborFloor,neighbors,neighborCount);
                    Test(error==null,error);
                }
            }
            SetSpeed(0);
            for(int i=0;i<Mathf.Min(neighborCount,start.Length);i++)if((neighbors[i].Position-start[i]).sqrMagnitude>.0025f)moving++;
            Debug.Log($"QA indoor crowd playback {180/(Time.realtimeSinceStartup-since):F1} FPS over 180 frames, {moving} changed position");
            Test(moving>0,"motion");
            yield return Press(274,H-82);
            Test(neighborList,"floor list");yield return photo("FloorRoster");
            yield return Press(274,H-23-(105+Mathf.Min(5,floorGuests.Count)*55+(floorGuests.Count>5?42:0))+29);
            Test(!neighborList,"collapse");
            int picked=-1;
            for(int i=0;i<neighborCount;i++){
                if(!floorStudio.NeighborScreen(i,out var p))continue;
                var ui=new Vector2(p.x*W,(1-p.y)*H);
                if(ui.x<348||ui.x>W-390||ui.y<96||ui.y>H-106||PickNeighbor(ui)!=i)continue;
                picked=neighbors[i].Person.Id;
                yield return Press(ui.x,ui.y);break;
            }
            Test(picked>0&&neighborPick==picked,"inspect rendered person");
            if(picked<1)yield break;
            yield return photo("IndoorVisitor");
            int roomCount=neighborCount;
            yield return Press(252,H-58);
            if(!VerifyPeople())yield break;
            Test(tourHasPerson&&personId==picked&&tourOwner==picked&&tourProgress==1,"follow identity");
            Test(neighborCount>=1&&neighborCount<=roomCount,"other residents remain");
            yield return photo("FollowInside");
            int wing=tourPlan.WingIndex;
            if(tourPlan.WingCount>1){
                yield return Press(W-164,131);tourRunning=false;
                Test(wingJourney.Passage!=null,"wing link");
                SampleTour(wingJourney.At(IndoorPhase.Concourse));yield return null;yield return null;
                Test(wingPose.Concourse&&neighborCount==0&&floorStudio.VisibleNeighbors==0,"stale residents in passage");
                CompleteIndoor();yield return null;yield return null;
                Test(tourPlan.WingIndex!=wing&&personId==picked,"follow into another wing");
                VerifyPeople();
            }
            StopTour();Close();localTime=12.5f;yield return null;
            Open(Panel.People);yield return null;yield return Press(W-142,132);
            if(!VerifyPeople())yield break;
            yield return photo("Workday");
            int address=tourPlan.Lot;
            Debug.Log($"QA midday {floorGuests.Count} present, {neighborCount} shown at {address}");
            localTime=23;yield return null;yield return null;
            VerifyPeople();
            Debug.Log($"QA occupancy after hours {floorGuests.Count} present at {address}");
            EndPreview();Close();
            Debug.Log($"QA crowd finished, clicked and followed resident {picked}");
        }
    }
}
