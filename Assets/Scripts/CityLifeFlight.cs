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
                if(!ok)throw new InvalidOperationException("City life check failed: "+detail);
            }
            rate=0;localTime=8.5f;
            Open(Panel.People);
            yield return photo("Population");
            foreach(TravelMode mode in new[]{TravelMode.Bicycle,TravelMode.Taxi}){
                bool found=false;
                for(int i=0;i<sim.Stats.Population;i++){
                    if(!sim.TryScheduled(i,out var c,out var slot)||c.Travel!=mode||c.Work<0||c.ClinicAddress>0)continue;
                    float time=(c.RoadArrival-c.Outbound*.5f)/60;
                    if(!traffic.AtTime(c,time,FastRouteRevision,out var a)||a.Id!=c.Id)continue;
                    Check(mode==TravelMode.Taxi?a.Taxi&&a.Vehicle&&a.Model==4:a.Bicycle&&a.Person,"wrong vehicle");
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
                        viewTerms=householdDetails=false;Close();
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
            Close();busIndex=0;Open(Panel.Buses);
            focus=goal=Grid.Pos(55,55);distance=goalDistance=174;PlaceCamera();
            var line=buses.Lines[0];int n=line.stops.Length;
            yield return photo("Local");
            yield return Press(W-299,505);
            Check(line.Express && line.stops.Length<n,"express button");
            yield return Press(W-150,505);
            Check(line.frequency==1,"frequency button");
            yield return photo("Express");
            yield return Press(W-126,322);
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
            Debug.Log("City life flight finished");
        }
    }
}
