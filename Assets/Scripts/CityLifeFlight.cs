using System;
using System.Collections;
using System.IO;
using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        // -havenQA -phase2QA uses a fresh Port Azure and a temporary save.
        IEnumerator CityLifeFlight(Func<string,IEnumerator> photo)
        {
            void Check(bool ok,string detail){
                if(ok)return;
                // An exception stops the coroutine before Capture can quit.
                Debug.LogError("City life check failed: "+detail);
                Application.Quit(1);
                throw new InvalidOperationException(detail);
            }
            rate=0;localTime=8.5f;
            Open(Panel.People);
            yield return photo("Population");
            foreach(TravelMode mode in new[]{TravelMode.Bicycle,TravelMode.Taxi}){
                bool found=false;
                for(int i=0;i<sim.Stats.Population;i++){
                    if(!sim.TryScheduled(i,out var c,out var slot)||c.Travel!=mode||c.Work<0||c.ClinicAddress>0)continue;
                    // The lease test needs a household that qualifies for an available unit.
                    if(mode==TravelMode.Bicycle&&sim.FindVacancies(c.Id,moveOptions)==0)continue;
                    float time=(c.RoadArrival-c.Outbound*.5f)/60;
                    if(!traffic.AtTime(c,time,FastRouteRevision,out var a)||a.Id!=c.Id)continue;
                    Check(mode==TravelMode.Taxi?a.Taxi&&a.Vehicle&&a.Model==4:a.Bicycle&&a.Person,"wrong vehicle");
                    if(mode==TravelMode.Taxi){
                        if(a.TaxiNumber==0||a.TaxiEmpty)continue;
                        Check(a.Load==1,"taxi passenger");
                        localTime=(a.TaxiDispatch+a.TaxiPickup)/120;
                        Check(traffic.AtTime(c,localTime,FastRouteRevision,out var empty)&&empty.TaxiEmpty&&
                            empty.TaxiNumber==a.TaxiNumber&&empty.Load==0,"taxi pickup");
                        Meet(empty);FollowStreet();rate=0;
                        focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                        yield return photo("Pickup");
                        following=false;Close();
                    }
                    Check(c.LegCount==0,"ticket assigned to street trip");
                    localTime=time;Meet(a);FollowStreet();rate=0;
                    focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                    yield return photo(mode.ToString());
                    Debug.Log($"City life {mode} resident {c.Id}, {c.Outbound} min, {a.Caption}");
                    following=false;Close();
                    if(mode==TravelMode.Bicycle){
                        ShowPerson(c.Home,slot);lifeProfile=familyProfile=c.Id;
                        focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
                        yield return photo("Family");
                        Close();OpenAccount(c.Home,slot);householdDetails=viewTerms=true;
                        yield return photo("HousingTerms");
                        SearchHomes(c.Id,false);
                        focus=goal;distance=goalDistance;PlaceCamera();
                        yield return photo("Moving");
                        Debug.Log($"City life household {c.Id} offers {moveCount}");
                        Check(moveCount>0,"no starter vacancies");
                        var offer=moveOptions[0];
                        yield return Press(W-190,590);
                        Check(sim.TryCitizen(c.Id,out var moved)&&moved.Home==offer.Destination&&moved.Work==c.Work,"sign lease");
                        movingResident=0;viewTerms=householdDetails=false;Close();
                    }
                    found=true;break;
                }
                Check(found,"no reachable "+mode);
            }
            localTime=8.5f;
            int shop=-1;
            for(int i=0;i<tiles.Length;i++)if(tiles[i].kind==Kind.Shops&&sim.Report(i).Kind==Kind.Shops&&sim.Report(i).Requested>0){shop=i;break;}
            Check(shop>=0,"no wholesale buyer");
            selected=shop;OpenReports();reportPeriod=4;
            focus=goal=Curves.Center(tiles,shop);tilt=goalTilt=46;angle=goalAngle=-19;distance=goalDistance=133;PlaceCamera();
            yield return photo("Supply");
            Close();localTime=5;bool watching=false;
            for(int i=0;i<sim.DeliveryCount&&!watching;i++)watching=WatchFreight(sim.DeliveryAt(i).Shop);
            Check(watching&&subject.Freight&&subject.FreightCases>0,"could not board a delivery");
            rate=0;
            yield return photo("Freight");
            Debug.Log($"City life freight {subject.FreightCases} cases, {sim.DeliveryCount} loads");
            following=false;Close();localTime=9;
            focus=goal=Grid.Pos(51,58);distance=goalDistance=57;tilt=goalTilt=55;angle=goalAngle=-20;
            PlaceCamera();view.Rebuild(true);PickTool(1);
            yield return Press(105,492);
            Check(design[1]==5,"bike road picker");
            yield return photo("CycleTracks");
            PickTool(0);busIndex=0;Open(Panel.Buses);
            focus=goal=Grid.Pos(55,55);distance=goalDistance=174;PlaceCamera();
            var line=buses.Lines[0];int n=line.stops.Length;
            yield return photo("Local");
            yield return Press(W-210,297);
            Check(busSettings,"service tab");
            yield return Press(W-150,344);
            Check(line.Express && line.stops.Length<n,"express button");
            yield return Press(W-150,384);
            Check(line.frequency==1,"frequency button");
            yield return photo("Express");
            yield return Press(W-301,297);
            Check(!busSettings,"live tab");
            yield return Press(W-96,297);
            Check(timetableLine==busIndex && line.pattern.ScheduledRuns>0,"departure board");
            yield return photo("Timetable");
            timetableLine=-1;
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
                WriteSave(path,SnapshotNow());
                var saved=ReadSave(path);
                Check(saved.lines[0].Express&&saved.lines[0].frequency==1&&saved.lines[0].localStops.Length==n,"bus save");
                Check(saved.state.Citizens.Length>0&&saved.state.Accounts.Length>0,"families and housing save");
            }finally{File.Delete(path);}
            UndoEdit();UndoEdit();
            Check(!buses.Lines[0].Express && buses.Lines[0].frequency==0 && buses.Lines[0].stops.Length==n,"undo service");
            // Run until someone gives up on a trip after several bad days.
            bool explained=false;
            for(int day=0;day<90&&!explained;day++){
                sim.Step();passengers.Plan(FastRouteRevision);
                for(int i=0;i<sim.Stats.Population&&!explained;i++){
                    if(!sim.TryScheduled(i,out var c,out var slot)||c.Memory.Notice==0||c.Memory.Count<2||c.Work<0||c.Commute==0)continue;
                    ShowPerson(c.Home,slot);
                    explained=panel==Panel.Person&&personId==c.Id;
                    Debug.Log("Commute note for "+c.Name+": "+CommuteNote(c));
                }
            }
            Check(explained,"commute reason");
            yield return photo("CommuteReason");
            // The same weeks bring company decisions and moves to better jobs.
            var decided=new Vector2Int(-1,0);var mover=new Vector2Int(-1,0);
            for(int day=0;day<120&&(decided.x<0||mover.x<0);day++){
                if(day>0){sim.Step();passengers.Plan(FastRouteRevision);}
                decided.x=mover.x=-1;
                for(int i=0;i<sim.BuildingCount&&decided.x<0;i++){
                    var r=sim.Report(sim.BuildingId(i));
                    if(r.Move==FirmMove.Raised&&sim.State.Day-r.MoveDay<30)decided=new Vector2Int(r.Lot,0);
                }
                for(int i=0;i<sim.Stats.Population&&mover.x<0;i++)
                    if(sim.TryScheduled(i,out var c,out _)&&c.LastMove!="")mover=new Vector2Int(c.Work,c.Id);
            }
            Check(decided.x>=0,"company decision");
            Check(mover.x>=0,"move to a better job");
            Debug.Log("Company decision: "+sim.Report(decided.x).Decision);
            InspectLot(decided.x);OpenReports();reportPeriod=4;
            yield return photo("CompanyDecision");
            InspectLot(mover.x);ListOccupants(true);employeeId=mover.y;workTab=0;
            yield return photo("JobMove");
            // Sample notes. No model runs and nothing reaches a provider.
            mayorMemory=new MayorMemory();
            mayorMemory.Begin("Reduce traffic",wallet.Day-8);
            var figures=FiguresNow();figures.day-=8;figures.traffic+=9;figures.net+=400;
            mayorMemory.Record("Line 2 · 4 min (was 8 min)",figures,MayorMemory.Settle);
            mayorMemory.Finish("Complete","Watch line 2 for a week, then lower fares if riders keep rising.","Line 2 was crowded.",wallet.Day-8);
            path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
                WriteSave(path,SnapshotNow());
                RestoreMayorMemory(ReadSave(path).mayor);
            }finally{File.Delete(path);}
            Check(mayorNotes&&mayorMemory.LastMove.day==wallet.Day-8,"mayor memory save");
            // The desk needs the player's own launcher, except on its audit page.
            Close();mayorOpen=true;auditPage="MayorDesk";
            yield return photo("MayorDesk");
            mayorOpen=false;
            Debug.Log("City life flight finished");
        }
    }
}
