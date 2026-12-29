using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator WorksFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string name){
                if(ok)Debug.Log("Works passed "+name);
                else Debug.LogError("Works failed "+name);
            }
            void Look(int id,float zoom,float pitch=61,float yaw=0){
                noticeEnd=0;focus=goal=Pos(id%N,id/N);
                angle=goalAngle=yaw;tilt=goalTilt=pitch;distance=goalDistance=zoom;
                PlaceCamera();view.Rebuild(true);
            }
            void Stroke(int id,EarthTool mode,int radius,int depth){
                earthTool=mode;radiusIndex=radius;depthIndex=depth;earthStroke.Clear();
                StampEarth(new Vector2Int(id%N,id/N));ApplyEarth();earthStroke.Clear();
            }
            PickTool(0);SetSpeed(0);cycle=false;clock=12;noticeEnd=0;demandPinned=false;
            PickTool(5);yield return photo("WorksMenu");
            int start=-1,score=int.MaxValue;
            for(int x=22;x<110;x++)for(int z=22;z<110;z++){
                int i=Index(x,z);
                int rank=Abs(x-55)+Abs(z-55)+(tiles[i+N+1].kind==Kind.Empty?150:0);
                if(rank>=score||!earth.Open(i)||!earth.Open(i+1)||!earth.Open(i+2)||!earth.Open(i+N)||!earth.Open(i+2*N))continue;
                if(tiles[i].land!=Land.Plain||tiles[i+1].land!=Land.Plain||tiles[i+2].land!=Land.Plain||
                    tiles[i+N].land!=Land.Plain||tiles[i+2*N].land!=Land.Plain)continue;
                score=rank;start=i;
            }
            Check(start>=0,"park site");if(start<0)yield break;
            int hole=start+N+1;
            Kind neighbor=tiles[hole].kind;
            TracePark();Look(hole,114);
            var corner=new Vector2(start%N*16-8,start/N*16-8);
            void Add(int u,int v)=>outlinePoints.Add(corner+new Vector2(u,v));
            Add(0,0);Add(48,0);Add(48,9);Add(42,16);Add(16,16);Add(16,40);Add(9,48);Add(0,48);
            yield return photo("ParkBoundary");
            yield return Press(249,294);
            Check(garden!=null&&garden.traced&&garden.Error==null,"close and seed outline "+(outlineIssue??garden?.Error));
            if(garden==null)yield break;
            int park=garden.address;
            Check(!garden.Includes(hole)&&garden.UsedLots==5&&park!=hole&&garden.active<80,"sparse ownership");
            var gap=CopyGarden(garden);
            for(int i=0;i<gap.cells.Length;i++)if(i%gap.width==5)gap.cells[i]=GardenPlan.Outside;
            gap.Analyse();Check(gap.ShapeIssue()!=null,"disconnected boundary rejected");
            int area=garden.active;
            yield return Press(199,125);
            Check(garden.active==area&&!garden.Includes(hole)&&garden.Error==null,"preserve shape on plaza preset");
            GardenBack();view.Rebuild(true);yield return photo("TracedGarden");
            int quoted=GardenPrice,cash=wallet.Money;
            FinishGarden(true);
            Check(tiles[park].garden!=0&&tiles[hole].kind==neighbor&&wallet.Money==cash-quoted&&Footprint.ValidMap(tiles),"commission and bill included lots");
            if(tiles[park].garden==0)yield break;
            tiles[park].build=0;sim.Refresh();view.Changed();
            StartGarden(Footprint.At(park,tiles[park]),park);
            Check(garden?.traced==true&&!garden.Includes(hole),"reopen off-centre address");
            if(garden!=null)FinishGarden(false);
            PickTool(10);hover=start;Preview();
            Check(brush.Count==5&&!brush.Contains(hole),"demolition preserves excluded lot");
            Commit();Check(tiles[park].kind==Kind.Empty&&tiles[hole].kind==neighbor,"remove sparse park");
            UndoEdit();Check(tiles[park].garden!=0&&Footprint.ValidMap(tiles),"undo sparse demolition");
            PickTool(0);
            int node=-1;
            for(int i=0;i<tiles.Length;i++){
                if(tiles[i].kind!=Kind.Road||tiles[i].busMask!=0||tiles[i].metroStop||EarthReserved(i)||
                    !LaneConnections.Supported(tiles,i)||Junction.Approaches(tiles,i)!=15)continue;
                node=i;break;
            }
            Check(node>=0,"street fixture");if(node<0)yield break;
            int north=node+N,south=node-N;
            for(int arm=0;arm<4;arm++){
                int id=Junction.Neighbour(node,arm);
                tiles[id].turns=(byte)((arm&1)*5);tiles[id].lanes=0x3322;
                tiles[id].design=0;tiles[id].layout=0;
            }
            sim.Refresh();view.Changed();buses.Refresh();traffic.Refresh();
            InspectLot(node);Look(node,47);
            float x0=W-357;
            yield return Press(x0+242,130);
            yield return Press(x0+150,177);
            Check(editingLinks&&linkArm==0&&linkExit==2,"open lane panel");
            yield return Press(x0+103,403);
            var book=LaneConnections.For(tiles);
            Check(book.Read(tiles[node],0,2)==16,"select second incoming to first outgoing");
            Curves.RouteSample(tiles,north,2,2,1,1.74f,out var a,out _,8,2,2);
            Curves.Sample(tiles,node,2,2,0,1.74f,out var b,out _,false,8);
            Curves.Sample(tiles,node,2,2,1,1.74f,out var c,out _,false,8);
            Curves.RouteSample(tiles,south,2,2,0,1.74f,out var d,out _,8,2,2);
            Check((a-b).magnitude<.01f&&(c-d).magnitude<.01f&&Abs(b.x-c.x)>2.9f,"lane path endpoint continuity");
            yield return photo("LaneConnectors");
            yield return Press(x0+166,365);
            Check(book.Read(tiles[node],0,2)==18,"add a second pair");
            UndoEdit();Check(book.Read(tiles[node],0,2)==16,"undo lane change");
            InspectLot(node);SetJunction(Junction.AllStop);
            yield return Press(x0+134,581);
            Check(tiles[node].roundabout&&tiles[node].junction==0xaa,"roundabout yield rules");
            var network=new JunctionNetwork(tiles);
            var course=new System.Collections.Generic.List<Vector3>();
            var metres=new System.Collections.Generic.List<float>();
            var marks=new System.Collections.Generic.List<StopMark>();
            for(int k=0;k<=32;k++){
                Curves.Sample(tiles,node,1,1,k/32f,1.74f,out var p,out _);
                metres.Add(k>0?metres[k-1]+Vector3.Distance(p,course[k-1]):0);course.Add(p);
            }
            network.Collect(course,metres,marks);
            Check(marks.Count==1&&network.Arms[marks[0].arm].circle&&network.Arms[marks[0].arm].sign==RoadSign.Yield,
                "outer lane obeys the yield line");
            bool clear=true;
            for(int enter=0;enter<4;enter++)for(int exit=0;exit<4;exit++){
                Vector3 last=default;
                for(int k=0;k<=80;k++){
                    Curves.Sample(tiles,node,enter,exit,k/80f,1.74f,out var p,out var f);
                    float radius=(p-Pos(node%N,node/N)).magnitude;
                    if(radius<3.5f||f.sqrMagnitude<.98f||k>0&&(last-p).magnitude>.94f)clear=false;
                    last=p;
                }
            }
            Check(clear,"all 16 movements clear island without jumps");
            Look(node,37,51,-23);yield return photo("Roundabout");
            ToggleCircle();Check(!tiles[node].roundabout&&tiles[node].junction==Junction.AllStop,"restore previous controls");
            UndoEdit();Check(tiles[node].roundabout,"undo restores roundabout");
            int basin=-1;
            for(int x=32;x<N-32&&basin<0;x+=32)for(int z=32;z<N-32;z++){
                bool open=true;
                for(int j=-7;j<=7&&open;j++)for(int k=-7;k<=7;k++){
                    int id=Index(x+k,z+j);
                    if(!earth.Open(id)||tiles[id].land!=Land.Plain){open=false;break;}
                }
                if(open){basin=Index(x,z);break;}
            }
            Check(basin>=0,"terrain site across patch seam");if(basin<0)yield break;
            StartEarth();
            int fountain=basin+6;
            Stroke(fountain,EarthTool.Spring,0,0);
            ChargeSite(new Footprint(fountain%N,fountain/N,1,1),fountain,new Tile{kind=Kind.Park,level=1},0);
            Check(!earth.pools.ContainsKey(fountain),"building displaces spring");
            UndoEdit();Check(earth.PoolAt(fountain).flow==1,"undo restores displaced spring");
            UndoEdit();
            Stroke(basin,EarthTool.Lower,3,3);
            Check(earth.Bed(basin)==-8&&Abs(view.RenderedGrade(basin)+8)<.001f&&tiles[basin].land==Land.Ridge,"excavate visible ground");
            Check(!earth.Open(node)&&!earth.Open(park),"streets and parks protected");
            Stroke(basin,EarthTool.Smooth,1,1);
            Check(earth.Bed(basin)>-8,"smooth");UndoEdit();
            levelTarget=0;Stroke(basin,EarthTool.Level,2,1);
            Check(earth.Bed(basin)==0,"level");UndoEdit();
            Stroke(basin,EarthTool.Restore,3,1);
            Check(tiles[basin].land==Land.Plain&&earth.grades.Count==0&&Abs(view.RenderedGrade(basin))<.001f,"restore grade and building rights");UndoEdit();
            Stroke(basin+4*N,EarthTool.Raise,2,3);
            Check(earth.Bed(basin+4*N)>0,"raise embankment");
            Stroke(basin+1,EarthTool.Pour,1,2);
            float volume=earth.volume;
            for(int i=0;i<12;i++)earth.Step();
            Check(earth.Water(basin)>0&&Abs(earth.volume-volume)<.03f,"downhill transfer conserves "+volume+" cubic metres");
            Stroke(basin-1,EarthTool.Spring,0,0);
            for(int i=0;i<35;i++)earth.Step();
            Check(earth.volume>volume&&earth.added>0,"spring inflow");
            view.DrawRunoff();Check(view.SurfaceFaces>8,"connected surface mesh");
            float full=earth.volume;
            Stroke(basin,EarthTool.Drain,0,0);
            for(int i=0;i<18;i++)earth.Step();
            Check(earth.volume<full&&earth.Water(basin)==0,"active drain");
            UndoEdit();Check(Abs(earth.volume-full)<.03f&&earth.PoolAt(basin).flow==0,"undo restores prior water state");
            Stroke(basin-1,EarthTool.Dry,0,0);Check(earth.PoolAt(basin-1).flow==0,"remove source");UndoEdit();
            earthTool=EarthTool.Pour;radiusIndex=2;depthIndex=1;
            Look(basin,163,45,-24);
            Check(EarthUnder(cam.WorldToScreenPoint(Pos(basin%N,basin/N)+Vector3.up*earth.Bed(basin)))==basin,"pick sculpted bed");
            yield return photo("WaterBasin");
            SetSpeed(1);
            float initialDepth=earth.Water(basin-1);
            for(int n=0;n<36&&earth.Water(basin-1)==initialDepth;n++)yield return null;
            SetSpeed(0);Check(earth.Water(basin-1)!=initialDepth,"clock advances flow");
            full=earth.volume;
            for(int n=0;n<8;n++)yield return null;
            Check(earth.volume==full,"pause stops flow");
            string path=System.IO.Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            WriteSave(path,SnapshotNow());var data=ReadSave(path);System.IO.File.Delete(path);
            var loaded=EarthField.For(data.tiles);
            Check(Gardens.For(data.tiles).Get(data.tiles[park].garden)?.active==area&&data.tiles[hole].kind==neighbor,"park save");
            Check(data.tiles[node].roundabout&&LaneConnections.For(data.tiles).Read(data.tiles[node],0,2)==16,"lane and circle save");
            Check(Abs(loaded.volume-full)<.03f&&loaded.PoolAt(basin-1).flow==1&&loaded.Bed(basin)==-8,"terrain and water save");
            Begin(false,data);SetSpeed(0);Look(basin,156);
            Check(earth.Bed(basin)==-8&&Abs(view.RenderedGrade(basin)+8)<.001f&&view.SurfaceFaces>0&&
                tiles[node].roundabout&&tiles[park].garden!=0,"rebuild complete city from save");
            Debug.Log("Works finished");
        }
    }
}
