using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator WingFlight()
        {
            IEnumerator Photo(string name){
                for(int j=0;j<6;j++)yield return null;
                AuditStart(name);
                yield return new WaitForEndOfFrame();
                auditPage=null;
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                img.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);img.Apply();
                File.WriteAllBytes(Path.GetDirectoryName(Application.dataPath)+"/../"+name+".png",img.EncodeToPNG());Destroy(img);
            }
            SetSpeed(0);
            yield return null;yield return null;
            yield return CheckWings(Photo);
            yield return CheckCommons(Photo);
            yield return CheckLife(Photo);
            Application.Quit();
        }

        IEnumerator CheckWings(System.Func<string,IEnumerator> photo)
        {
            void Test(bool ok,string what){if(!ok)Debug.LogError("Wing test failed - "+what);}
            SetSpeed(0);Close();localTime=7.78f;clock=11;noticeEnd=0;
            yield return null;yield return null;
            int stalls=0,visits=0,away=0,sites=0;
            foreach(var p in traffic.Parking.lots.Values){
                if(p.curb)Test(!rail.BlocksCurb(p.id),"curb under rail structure");
                if(!p.curb){
                    Test(p.usable==p.bays.Count&&p.usable>0,$"parking clearance {p.id} {p.usable} of {p.bays.Count}");
                    sites++;
                }
                stalls+=p.bays.Count;
                foreach(var v in p.stays){visits++;if(v.Away)away++;}
            }
            Test(rail.BlocksCurb(Grid.Index(55,58)),"elevated line clearance");
            Test(sites==3,"campus count");
            Debug.Log($"QA Crossbay parking {traffic.Parking.lots.Count} sites, {stalls} spaces, {visits} visits, {away} alternatives");
            Open(Panel.People);yield return photo("PeopleWings");
            yield return Press(W-274,663);
            if(tourPlan==null||!floorActive||tourPlan.WingCount<3){Test(false,"visit wings control, "+panel);yield break;}
            int owner=tourOwner,n=tourPlan.WingCount;
            var origin=wingJourney.Sample(0).WorldPosition;
            int visited=0;
            for(int i=0;i<n;i++){
                var j=wingJourney;
                var error=j.Check();
                Test(error==null,error);
                Test(j.Passage!=null&&tourOwner==owner&&tourHasPerson,"circuit continuity");
                visited|=1<<j.StartPlan.WingIndex;
                if(i==0){
                    float start=Time.realtimeSinceStartup;
                    tourRunning=false;
                    for(int tick=0;tick<180;tick++){
                        SampleTour(tick/179f);
                        yield return null;
                    }
                    Debug.Log($"QA wing crossing {180/(Time.realtimeSinceStartup-start):F1} FPS over 180 frames");
                    SampleTour(Mathf.Lerp(j.ConcourseStart,j.At(IndoorPhase.Concourse,0),.56f));
                    yield return photo("WingLift");
                    SampleTour(j.At(IndoorPhase.Concourse,.48f));
                    Test(wingPose.Concourse&&tourPose.Phase==IndoorPhase.Concourse,"missing concourse");
                    yield return photo("Concourse");
                    SampleTour(1);yield return photo("WingRoom");
                }
                Vector3 end=j.Sample(1).WorldPosition;
                CompleteIndoor();
                Test(Vector3.Distance(end,wingPose.WorldPosition)<.015f,"jump between rooms");
                yield return null;
            }
            Test(visited==(1<<n)-1&&tourOwner==owner&&!tourRunning&&Vector3.Distance(origin,wingPose.WorldPosition)<.015f,"round trip");
            yield return Press(W-164,FloorTop+31);
            Test(wingJourney.Passage!=null&&tourRunning,"next wing");
            var current=wingJourney;yield return Press(W-164,FloorTop+31);
            Test(queuedWing!=null&&wingJourney==current,"queued stop");
            CompleteIndoor();Test(wingJourney!=current&&tourOwner==owner,"queued transfer");
            CompleteIndoor();yield return Press(W-188,FloorTop+591);
            Test(wingsLeft==n-1&&tourRunning,"walk all control");
            Debug.Log($"QA circuit resident {owner} visited all {n} wings and returned to the same room");
            EndPreview();Close();Open(Panel.People);yield return null;
            yield return Press(W-116,663);SetSpeed(0);
            if(panel!=Panel.Street||!following){Test(false,"watch parking control, "+panel);yield break;}
            var stay=traffic.Parking.Stay(subject.Id,subject.VisitLot==subject.Home);
            if(stay==null||stay.Missed){Test(false,"arrival driver "+subject.Id);yield break;}
            Test(stay.Away,"overflow search");
            Debug.Log($"QA overflow [{stay.lot.id%Grid.N},{stay.lot.id/Grid.N}] to [{stay.destination.id%Grid.N},{stay.destination.id/Grid.N}]");
            int id=stay.id;
            localTime=(stay.arrival+stay.walkIn*.44f)/60;
            yield return null;yield return null;
            Test(subject.Id==id&&subject.Parking==ParkingPhase.ToDoor,"walk to door "+subject.Parking);
            FollowStreet();focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
            yield return photo("ParkingToWing");
            localTime=(stay.Inside+.2f)/60;
            yield return null;yield return null;
            if(tourPlan==null||!floorActive||tourVisit!=IndoorVisit.Arrival||!sim.TryCitizen(id,out var c)){
                Test(false,$"driver lost at door {id} {localTime} {panel}");yield break;
            }
            var dest=PlanAt(c,stay.destination.id,stay.HomeStay);
            Test(dest.WingIndex>0&&wingJourney.StartPlan.WingIndex==0&&tourOwner==id,"secondary wing assignment");
            string failure=wingJourney.Check();
            Test(failure==null,failure);
            SampleTour(.999f);yield return photo("WingArrival");
            Test(tourPlan.WingIndex==dest.WingIndex&&tourRoom==dest.TargetRoom&&tourFloor==dest.TargetFloor,"driver room");
            CompleteIndoor();yield return null;yield return null;
            Test(personId==id&&roomActive,"driver activity");
            if(!stay.HomeStay){
                Test(LeaveBuilding(c,true,true),"return departure");
                SetSpeed(0);
                Test(tourVisit==IndoorVisit.Departure&&tourPlan.WingIndex==dest.WingIndex&&
                    tourOwner==id&&wingJourney.Check()==null,"return to lobby");
                CompleteIndoor();SetSpeed(0);yield return null;
                Test(panel==Panel.Street&&following&&subject.Id==id&&subject.Parking==ParkingPhase.ToCar,
                    "departure to remote space "+subject.Parking);
                localTime=(stay.departure+stay.driveOut*.45f)/60;
                yield return null;yield return null;
                Test(subject.Id==id&&subject.Parking==ParkingPhase.Leaving,"driver pickup "+subject.Parking);
                FollowStreet();focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                yield return photo("WingReturn");
            }
            Debug.Log($"QA wing flight finished, driver {id} walked from {(stay.lot.curb?"curb":stay.Away?"shared lot":"on-site")} to wing {dest.WingIndex+1}, floor {dest.TargetFloor+1}, room {dest.TargetRoom+1}");
            StopTour();Close();
        }
    }
}
