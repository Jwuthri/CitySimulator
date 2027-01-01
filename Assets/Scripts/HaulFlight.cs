using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Exercise the playable street tool, survey, district terrain and
        // delivery animation together. The fixture lives only in QA mode.
        IEnumerator HaulFlight(Func<string,IEnumerator> photo,bool motion){
            wallet.Money=500000;PickTool(CurveTool);
            foreach(int cell in new[]{Index(99,58),Index(107,62),Index(116,58)}){hover=cell;ClickCurve();}
            PickTool(0);
            int middle=Index(107,60);
            var front=new Curves.Front(default,Vector3.forward,middle,.5f);
            var run=new Curves.FrontRun(tiles,front,front,1);
            var plot=run.Slice(tiles,run.Length*.5f-19,run.Length*.5f+19,2400);
            var book=ParcelBook.For(tiles);
            if(plot==null||AllocateParcel(plot,book)!=null)throw new InvalidOperationException("Haul survey unavailable");
            int lot=plot.address;
            var model=plot.Plan(new Tile{kind=Kind.Homes,design=3,level=1,build=14,rules=LotRules.Preset(3)});
            tiles[lot]=model;book.Add(tiles,plot);
            var cut=ParcelExcavation.Create(plot);
            double before=view.SurveyArea(cut),expected=0;
            foreach(var t in cut.Triangles){
                var a=cut.Ring[t.x];var b=cut.Ring[t.y];var c=cut.Ring[t.z];
                expected+=Vector3.Cross(b-a,c-a).y*.5;
            }
            Debug.Log($"Haul survey area {expected:F2}, gate {cut.Gate}, pad {cut.Width:F2} x {cut.Depth:F2}");
            void CameraAt(Vector3 target,float range,float bearing,float pitch){
                focus=goal=target;
                angle=goalAngle=bearing;tilt=goalTilt=pitch;distance=goalDistance=range;
                PlaceCamera();
            }
            int frame=0;
            string folder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Frames");
            if(motion)Directory.CreateDirectory(folder);
            SiteShift work=default;
            SiteTrip trip=null;
            void Stage(int left){
                tiles[lot].build=left;
                sim.Refresh();view.Changed(true);
                CameraAt(cut.Center+Vector3.up,56,cut.Yaw+23,37);
                view.Rebuild(true);
                var shift=view.ShiftAt(lot);
                if(Catalog.Stage(tiles[lot])<2){
                    if(shift==null)throw new InvalidOperationException("Missing haul shift "+left);
                    work=shift.Value;trip=work.trip;
                    if(trip?.Road==null)throw new InvalidOperationException("No usable road to curved gate "+left);
                }
                double delta=before-view.SurveyArea(cut);
                bool open=Catalog.Stage(tiles[lot])==0;
                Debug.Log($"Haul day {left} removed {delta:F3} square metres, route {trip?.Road?.Length:F1} m");
                if(Math.Abs(delta-(open?expected:0))>.15||view.Excavated(lot)!=open)
                    throw new InvalidOperationException("Haul excavation mismatch "+left);
            }
            IEnumerator Take(string name,float a,float b,int count,Vector3 target,float range,float bearing,float pitch,bool follow=false){
                void Set(float t){
                    view.siteSeconds=work.Epoch+t;
                    var point=follow?work.Route(t).bed+Vector3.up*1.25f:target;
                    CameraAt(point,range,cut.Yaw+bearing,pitch);
                }
                Set((a+b)*.5f);view.Rebuild(true);
                yield return photo(name);
                Debug.Log("Haul shot "+name);
                if(!motion)yield break;
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                var end=new WaitForEndOfFrame();
                try{
                    for(int j=0;j<count;j++){
                        Set(Lerp(a,b,j/(float)Max(1,count-1)));
                        yield return null;yield return end;
                        CaptureFrame(image);
                        File.WriteAllBytes(Path.Combine(folder,(frame++).ToString("0000")+".jpg"),image.EncodeToJPG(93));
                    }
                }finally{Destroy(image);}
            }
            Stage(14);
            var road=trip.Road;
            var parked=work.Route(0);
            var back=work.Route(trip.Dock);
            if(road.Length<60||parked.bed.y>-.75f||Vector3.Distance(parked.bed,back.bed)>.02f)
                throw new InvalidOperationException("Haul docking");
            float far=0,step=0,angleStep=0;
            var prev=parked;
            for(int j=1;j<=CeilToInt(trip.Period*60);j++){
                var pose=work.Route(j/60f);
                far=Max(far,(pose.bed-cut.Gate).magnitude);
                step=Max(step,(pose.bed-prev.bed).magnitude);
                angleStep=Max(angleStep,Abs(DeltaAngle(pose.heading,prev.heading)));
                prev=pose;
            }
            Debug.Log($"Haul trip {trip.Period:F2} s, max range {far:F1} m, step {step:F3} m, heading step {angleStep:F2} degrees");
            if(!float.IsFinite(step+angleStep)||far<40||step>.32f||angleStep>8)
                throw new InvalidOperationException("Haul lane continuity");
            yield return Take("CurvedExcavation",1.8f,6.2f,84,cut.Center,56,29,39);
            yield return Take("Exit",trip.Leave,trip.Outbound+.5f,96,cut.Gate,41,51,29);
            yield return Take("Outbound",trip.Outbound+.5f,trip.Pickup-1,117,default,40,28,34,true);
            Stage(13);
            yield return Take("Incoming",trip.Pickup+1.5f,trip.Incoming-.2f,168,default,32,-34,26,true);
            yield return Take("Gate",trip.Incoming-.2f,trip.Dock,125,cut.Gate+cut.Inward*2,39,-39,27);
            yield return Take("Tip",.8f,6.6f,103,parked.bed+Vector3.up*1.55f,19,115,24);
            Stage(10);
            yield return Take("Pour",1.8f,5.4f,50,cut.Center,55,29,40);
            Stage(6);
            yield return Take("Frame",1.8f,5.4f,45,cut.Center+Vector3.up*9,69,29,32);
            Stage(0);
            if(view.ShiftAt(lot).HasValue)throw new InvalidOperationException("Haul equipment after handover");
            yield return Take("Complete",0,1,45,cut.Center+Vector3.up*9,69,29,32);
            Debug.Log($"Haul flight finished {frame} frames");
        }
    }

    public sealed partial class HarborView
    {
        internal double SurveyArea(ParcelExcavation pit){
            double total=0;
            var low=pit.Ring[0];var high=low;
            foreach(var p in pit.Ring){low=Vector3.Min(low,p);high=Vector3.Max(high,p);}
            for(int z=FloorToInt(low.z/(32*Size));z<=FloorToInt(high.z/(32*Size));z++)
                for(int x=FloorToInt(low.x/(32*Size));x<=FloorToInt(high.x/(32*Size));x++){
                    var patch=landPatches[new Vector2Int(x,z)];
                    var v=patch.vertices;var indices=patch.triangles;
                    for(int j=0;j<indices.Length;j+=3){
                        var a=v[indices[j]];var b=v[indices[j+1]];var c=v[indices[j+2]];
                        total+=Math.Abs(Vector3.Cross(b-a,c-a).y)*.5;
                    }
                }
            return total;
        }
    }
}
