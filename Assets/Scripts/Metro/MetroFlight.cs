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
            rate=0;localTime=8;
            var m=metro.Lines[0];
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

            Begin(true,null,false,5);rate=0;
            var s=rail.Lines[0];
            Check(!s.Elevated(0)&&s.Elevated(1)&&!s.Elevated(2),"Paris S1 levels");
            Frame(s.stops[1],28,41,168,7);
            yield return photo("ParisElevated");
            // Regression view for the diagonal crossing through two apartment blocks.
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
