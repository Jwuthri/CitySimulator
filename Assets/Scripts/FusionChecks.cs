using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // These checks run inside the player against diagnostic saves only.
        void CheckRoutes()
        {
            passengers.Plan(FastRouteRevision);
            int seen=0,seenBack=0;
            var path=new List<Vector3>();
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                if(c.Commute<=0||c.Work==c.Home)continue;
                if(c.UsesTransit&&(c.OutMinutes<=0||c.HomeMinutes<=0))continue;
                int mode=1<<(int)c.Travel;
                for(int j=1;j<c.LegCount;j++)mode|=1<<(int)ServiceId.Mode(c.ServiceAt(j));
                if((seen&mode)==mode)continue;
                if(!BuildDailyRoute(c,false,path,out int board,out int alight))continue;
                bool transit=c.UsesTransit;
                if(!sim.TryResident(c.Home,member,out var resident)||c.Id!=resident.Id||
                    transit!=(board>=0&&alight>board))Debug.LogError("Scheduled origin failed "+c.Id);
                float departure=c.RoadArrival-c.Outbound;
                if(c.Trip((departure-.1f)/60,out _,out _,out _)
                    ||!c.Trip((departure+.35f*c.Outbound)/60,out int from,out int to,out _)
                    ||from!=c.Home||to!=c.Destination((c.StartMinute+1)/60f)
                    ||c.Trip((c.StartMinute+.1f)/60,out _,out _,out _)
                    ||!c.Trip((c.EndMinute+.6f*c.ReturnTime)/60,out int onReturn,out int home,out _)
                    ||onReturn!=to||home!=from||c.Destination((c.EndMinute+c.ReturnTime+1)/60f)!=c.Home)
                    Debug.LogError("Scheduled transition failed "+c.Id);
                if(!BuildDailyRoute(c,true,path,out board,out alight))continue;
                seenBack|=mode;
                bool Good(bool back){
                    bool Issue(string reason){
                        Debug.Log($"Route sample {city} id={c.Id} return={back} start={c.StartMinute} end={c.EndMinute} outbound={c.Outbound} homeward={c.ReturnTime} issue={reason}");
                        return false;
                    }
                    float duration=back?c.ReturnTime:c.Outbound;
                    float at=(back?c.RoadDeparture:departure)+.36f*duration;
                    float later=at+duration*.2f;
                    if(passengers.Find(c,back,out var t)){
                        at=(t.aboard+t.exit)*.5f;
                        later=(t.exit+t.clear)*.5f;
                    }
                    if(!transit){
                        // The old fixed 36% and 56% samples can both fall
                        // inside the same entrance wait. Verify identity over
                        // the entire trip and sample a moving interval too.
                        float first=back?c.RoadDeparture:departure;
                        bool movingPair=false;
                        StreetActor previous=default;
                        for(int step=0;step<96;step++){
                            float probe=first+duration*((step+.5f)/96f);
                            if(!traffic.AtTime(c,probe/60,FastRouteRevision,out var test)||
                               test.Id!=c.Id||test.Slot!=member)return Issue("actor identity");
                            if(test.AtEntrance && (test.Speed!=0||test.ResumeMinute<probe-.002f||
                                test.ResumeMinute>first+duration+.002f))return Issue("entrance timing");
                            if(!movingPair&&step>0&&previous.Speed>.01f&&test.Speed>.01f&&
                               (test.Position-previous.Position).sqrMagnitude>=.0025f){
                                at=probe-duration/96f;later=probe;movingPair=true;
                            }
                            previous=test;
                        }
                        if(!movingPair)return Issue("no moving pair");
                    }
                    if(!traffic.AtTime(c,at/60,FastRouteRevision,out var a)||a.Id!=c.Id||a.Slot!=member)return Issue("departure identity");
                    if(transit&&(a.Phase!=RidePhase.Riding||a.SeatNumber!=t.seat+1||a.VehicleIndex!=t.vehicle))return Issue("seat identity");
                    if(!traffic.AtTime(c,later/60,FastRouteRevision,out var b)||b.Id!=a.Id||
                       (a.Position-b.Position).sqrMagnitude<.0025f)return Issue("no displacement");
                    float prev=localTime;
                    localTime=at/60;
                    Vector3 locator=PersonPosition(c,out var moving);
                    localTime=prev;
                    return moving&&(a.Position-locator).sqrMagnitude<.003f||Issue($"locator {a.Position} vs {locator}, moving {moving}");
                }
                if(!Good(false)||!Good(true))Debug.LogError($"Scheduled actor failed {city} {c.Id} {CommuteService(c)}");
                else Debug.Log($"QA routine {city} {CommuteService(c)} resident {c.Id} out and back with matching locator");
                seen|=mode;
                if(seen==62)break;
            }
            int required=6|(sim.Stats.BusRiders>0?8:0)|(sim.Stats.MetroRiders>0?16:0)|(sim.Stats.TrainRiders>0?32:0);
            if((seen&required)!=required||seenBack!=seen)Debug.LogError($"Scheduled modes failed in {city}, expected {required}, measured {seen}/{seenBack}");
        }

        IEnumerator ExerciseInspector(Func<string,IEnumerator> photo)
        {
            int lot=-1;
            for(int i=0;i<Count;i++){
                var t=tiles[i];
                if(t.kind!=Kind.Shops||t.build>0||t.people==0)continue;
                lot=i;if(t.education&&t.health&&t.park&&t.connected)break;
            }
            if(lot<0){Debug.LogError("Inspector sample failed");yield break;}
            InspectLot(lot);
            for(int j=0;j<6;j++){
                yield return Press(W-302+104*(j%3),442+34*(j/3));
                if(detail!=j||panel!=Panel.Inspect||layer!=Coverage[j]||selected!=lot||
                   sourceLot>=0&&tiles[sourceLot].kind!=ServiceKinds[j])
                    Debug.LogError($"Service button failed {j} with {detail} at {lot}, source {sourceLot}");
                if(j==4){
                    focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                    yield return photo("Services");
                }
                yield return Press(W-280,516);
                if(detail!=-1||panel!=Panel.Inspect||selected!=lot||layer!=Layer.Natural)Debug.LogError("Service return failed "+j);
            }
            yield return Press(W-302,442);
            int frontage=sourceLot;
            yield return Press(W-119,516);
            if(frontage<0||selected!=frontage||detail!=-1||tiles[selected].kind!=Kind.Road)
                Debug.LogError("Road provider visit failed");
            InspectLot(lot);
            yield return Press(W-198,442);
            yield return Press(W-200,564);
            if(tool!=(int)Kind.Power||panel!=Panel.None||detail!=-1)Debug.LogError("Service construction tool failed");
            PickTool(0);InspectLot(lot);
            yield return Press(W-214,333);
            if(detail!=8||layer!=Layer.Traffic)Debug.LogError("Traffic row failed");
            BackToLot();
            yield return Press(W-220,273);
            if(panel!=Panel.Occupants||!rosterJobs||occupants.Count<1)Debug.LogError("Jobs row failed");
            Close();
            Debug.Log("QA inspected six services, traffic and worker roster");
        }

        IEnumerator ExerciseRoutine(Func<string,IEnumerator> photo)
        {
            CheckRoutes();
            for(int i=0;sim.TryScheduled(i,out var c,out int member);i++){
                if(c.Employer==Kind.Clinic||c.ClinicAddress>0||c.Travel!=TravelMode.Walk||c.Work<0||c.Work==c.Home||c.Commute<6)continue;
                float depart=c.StartMinute-c.Commute;
                if(!traffic.AtTime(c,(depart+c.Commute*.45f)/60,FastRouteRevision,out _))continue;
                localTime=(depart-6)/60;
                ShowPerson(c.Home,member);
                focus=goal;angle=-26;tilt=49;distance=183;PlaceCamera();
                yield return photo("Routine");
                yield return Press(W-277,532);
                SetSpeed(0);
                if(tourPlan==null||!floorActive||tourVisit!=IndoorVisit.Departure||tourOwner!=c.Id)
                    Debug.LogError("Indoor departure failed for "+c.Id);
                CompleteIndoor();yield return null;
                SetSpeed(0);
                if(panel!=Panel.Street||!following||subject.Id!=c.Id||subject.Kind!=StreetKind.Walker){
                    Debug.LogError("Follow out button failed for "+c.Id);yield break;
                }
                localTime=(depart+.42f*c.Commute)/60;
                yield return null;yield return null;
                Vector3 mid=subject.Position;
                Save(true);FinishSave();
                LoadCity(true);SetSpeed(0);
                if(!sim.TryCitizen(c.Id,out c)||!traffic.AtTime(c,localTime,FastRouteRevision,out var restored)||
                    (mid-restored.Position).sqrMagnitude>.005f)Debug.LogError("Mid-journey save failed");
                else Debug.Log("QA same resident and position restored during commute");
                FollowRoutine(c,false);SetSpeed(0);
                UpdateStreetCamera(.016f);
                if(!following)Debug.LogError("Follow camera lost after time change");
                localTime=(c.StartMinute+.2f)/60;
                yield return null;yield return null;
                if(tourPlan==null||!floorActive||tourVisit!=IndoorVisit.Arrival||tourOwner!=c.Id)
                    Debug.LogError("Indoor arrival failed for "+c.Id);
                CompleteIndoor();yield return null;yield return null;
                if(panel!=Panel.Person||subjectVisible||personId!=c.Id||!roomActive||c.Activity(localTime)!="At work")Debug.LogError("Routine arrival failed");
                yield return Press(W-120,532);
                SetSpeed(0);
                if(tourPlan==null||!floorActive||tourVisit!=IndoorVisit.Departure||tourOwner!=c.Id)
                    Debug.LogError("Indoor departure failed for "+c.Id);
                CompleteIndoor();yield return null;
                SetSpeed(0);localTime=(c.EndMinute+c.Commute*.54f)/60;
                yield return null;yield return null;
                if(!following||panel!=Panel.Street||subject.Id!=c.Id||c.Activity(localTime)!="Heading home")Debug.LogError("Follow home button failed");
                FollowStreet();
                angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
                noticeEnd=0;yield return photo("Return");
                localTime=(c.EndMinute+c.Commute+.1f)/60;
                yield return null;yield return null;
                if(tourPlan==null||!floorActive||tourVisit!=IndoorVisit.Arrival||tourOwner!=c.Id)
                    Debug.LogError("Indoor arrival failed for "+c.Id);
                CompleteIndoor();yield return null;yield return null;
                if(panel!=Panel.Person||subjectVisible||!roomActive||c.Destination(localTime)!=c.Home)Debug.LogError("Routine home arrival failed");
                Debug.Log("QA followed resident "+c.Id+" from departure to work and home");
                Close();noticeEnd=0;localTime=7.92f;
                yield break;
            }
            Debug.LogError("Routine sample failed");
        }

        void TestImports()
        {
            foreach(string prior in new[]{"Atlas","Urban"}){
                if(!HasPrevious(prior))continue;
                var old=ReadSlot(false,prior,out bool backup,out bool autosave);
                int n=old.state.Citizens.Length;
                Begin(false,old);rate=0;
                if(n==0||sim.Stats.Population!=n||sim.Market.Households==0||
                   !sim.TryCitizen(old.state.Citizens[n/2].Id,out var c)||c.Home!=old.state.Citizens[n/2].Home)
                    Debug.LogError("Import failed "+prior);
                else Debug.Log($"QA imported {prior} v{old.version} with {n} residents and {sim.Market.Households} households, backup {backup}, autosave {autosave}");
            }
        }
    }
}
