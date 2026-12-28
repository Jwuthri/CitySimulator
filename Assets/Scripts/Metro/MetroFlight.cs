using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // -havenQA -metroQA exercises the submitted coaches, including when the
        // construction overlay is closed. Hold the clock still between views.
        IEnumerator MetroFlight(Func<string,IEnumerator> photo)
        {
            void Check(bool ok,string note){
                if(!ok)Debug.LogError("Metro check failed: "+note);
            }
            void Frame(int tile,float yaw,float pitch,float zoom,float height)
            {
                focus=goal=Curves.Center(tiles,tile)+Vector3.up*height;
                angle=goalAngle=yaw;tilt=goalTilt=pitch;distance=goalDistance=zoom;
                PlaceCamera();view.Rebuild(true);
            }
            int Visible(bool outside){
                int n=0;
                for(int i=0;i<metro.RollingStock.Count;i++)
                    if((metro.RollingStock.Items[i].Position.y>=MetroProfile.Portal)==outside)n++;
                return n;
            }
            // Position a real scheduled train on its outbound approach.
            void Outbound(int network,float fraction){
                var service=passengers.lines[network];
                float departure=service.arrival[1]+service.dwell[1];
                float minute=Mathf.Lerp(departure,service.arrival[2],fraction);
                localTime=(minute+Mathf.Floor((480-minute)/service.period)*service.period)/60;
            }
            rate=0;localTime=8;
            var m=metro.Lines[0];
            var track=m.track;
            float prev=MetroProfile.Deck;
            bool crossed=false;
            for(float d=track.Station[1];d<=track.Station[2];d++){
                float y=track.Rail(d,1).y;
                Check(y<=prev+.001f&&prev-y<.3f,"discontinuous grade");
                crossed|=y<0&&y>MetroProfile.Mouth;
                prev=y;
            }
            Check(crossed&&prev==MetroProfile.Tunnel,"missing open cut");
            int median=m.stops[1]+2;
            Curves.Sample(tiles,median,1,1,.5f,1.74f,out var car,out _);
            Check(Mathf.Abs(car.z-Curves.Center(tiles,median).z)>5.5f,"traffic in cutting");
            Frame(m.stops[1],106,20,66,7);
            yield return photo("Elevated");
            Check(Visible(true)>0 && Visible(false)==0,"street view must show only exposed coaches");
            Frame(m.stops[1],89,9,22,.5f);
            yield return photo("UnderViaduct");
            Frame(m.stops[3],88,22,60,7);
            yield return photo("UndergroundEntrance");
            Check(Visible(false)==0,"tunnel visible from the street");
            Open(Panel.Metro);railExpanded=true;metroStation=3;
            yield return photo("UndergroundPlatform");
            Check(Visible(false)>0,"underground coaches missing from the cutaway");
            int funds=wallet.Money;
            metroStation=1;
            yield return null;
            if(Application.isBatchMode)ChangeLevel(false);
            else yield return Press(W-220,557);
            Check(!m.Elevated(1),"lower Streets stop");
            UndoEdit();Check(m.Elevated(1)&&wallet.Money==funds,"undo Streets level");
            Close();noticeEnd=0;
            Frame(m.stops[1],106,20,66,7);
            yield return photo("MetroRestored");
            Check(Visible(true)>0&&Visible(false)==0,"closing planner changed exposed service");
            hideUI=true;
            Outbound(Passengers.M,.365f);
            Frame(m.stops[1]+2,56,33,75,2);
            yield return photo("StreetRamp");
            Check(Visible(true)>0&&Visible(false)==0,"coach visibility on ramp");
            Frame(m.stops[1]+3,82,24,40,1);
            yield return photo("StreetPortal");
            hideUI=false;

            Begin(true,null,false,5);rate=0;
            var s=rail.Lines[0];
            Check(!s.Elevated(0)&&s.Elevated(1)&&!s.Elevated(2),"Paris S1 levels");
            Frame(s.stops[1],28,41,168,7);
            yield return photo("ParisElevated");
            hideUI=true;
            Outbound(Passengers.S,.205f);
            Frame(s.stops[1],28,31,84,3);
            focus=goal=focus+new Vector3(41,0,16);PlaceCamera();
            yield return photo("ParisRamp");
            angle=goalAngle=63;tilt=goalTilt=23;distance=goalDistance=48;PlaceCamera();
            yield return photo("ParisPortal");
            hideUI=false;localTime=7.92f;
            // Regression view for the diagonal crossing through two apartment blocks.
            angle=goalAngle=28;tilt=goalTilt=41;distance=goalDistance=168;
            int stop=s.stops[2];
            focus=goal=Grid.Pos(stop%Grid.N,stop/Grid.N)+Vector3.up*7;
            PlaceCamera();view.Rebuild(true);
            yield return photo("ParisUnderground");
            Check(sim.Geometry.MappedEntrance(stop,out _,out _),"Paris station needs a clear sidewalk");
            Frame(stop,28,37,58,2);
            yield return photo("ParisEntrance");
            int edits=history.Count;
            railStation=2;ChangeLevel(true);
            Check(!s.Elevated(2)&&s.Elevated(1)&&history.Count==edits,"blocked station changed the route");
            noticeEnd=0;
            Frame(s.stops[1],28,41,168,7);
            Open(Panel.Rail);railExpanded=true;railStation=1;
            yield return photo("ParisStationControls");
            if(Application.isBatchMode)ChangeLevel(true);
            else yield return Press(W-220,662);
            Check(!s.Elevated(1),"lower Atlas stop");
            UndoEdit();Check(rail.Lines[0].Elevated(1),"undo Atlas level");
            string path=Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
                WriteSave(path,SnapshotNow());
                var saved=ReadSave(path);
                Check(saved.railLines[0].elevated==2,"saved Paris station levels");
                saved.railLines[0].elevated=6;
                rail.Restore(saved.railLines);
                Check(rail.Lines[0].elevated==2&&rail.Lines[0].Active,"legacy Paris roof crossing");
            }finally{File.Delete(path);}
            Debug.Log("Metro QA finished");
        }
    }
}
