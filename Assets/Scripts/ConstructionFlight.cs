using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Exercise the real district cache, including the transition back to
        // an occupied block. No city save or fast-forward is required.
        IEnumerator ConstructionFlight(Func<string,IEnumerator> photo){
            Begin(false);Close();SetSpeed(0);cycle=false;skyMode=1;hideUI=true;
            clock=localTime=10;
            for(int x=42;x<=65;x++)tiles[Index(x,58)]=new Tile{kind=Kind.Road,level=1};
            int id=Index(52,59);
            var plan=new WingPlan();
            plan[0]=new BuildingWing(1,7,14,8,7);
            plan[1]=new BuildingWing(1,1,5,6,3);
            plan[2]=new BuildingWing(10,1,5,6,2);
            var block=new Footprint(52,59,2,2);
            block.Place(tiles,id,new Tile{kind=Kind.Homes,level=1,design=3,wings=plan});
            int office=Index(56,59),house=Index(49,59);
            tiles[office]=new Tile{kind=Kind.Offices,design=2,level=1,build=4};
            tiles[house]=new Tile{kind=Kind.Homes,design=1,level=1,build=3};
            CheckSiteProgress(tiles[id]);
            CheckSiteProgress(tiles[office]);
            CheckSiteProgress(tiles[house]);
            sim.Refresh();view.Changed(true);
            IEnumerator Shot(string name,Vector3 at,float elevation,float range,float bearing,float pitch){
                focus=goal=at+Vector3.up*elevation;
                angle=goalAngle=bearing;tilt=goalTilt=pitch;distance=goalDistance=range;
                hideUI=true;PlaceCamera();view.Changed();view.Rebuild(true);
                yield return photo(name);
                Debug.Log($"Construction {name} height {view.heights[id]}");
            }
            bool motion=Array.IndexOf(Environment.GetCommandLineArgs(),"-constructionMotion")>=0;
            float start=54-SiteMachine.Offset(StyleSeed(52,59));
            int frame=0;
            IEnumerator Clip(int count,float time,float speed,float pan=0){
                if(!motion)yield break;
                var folder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Frames");
                Directory.CreateDirectory(folder);
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                var end=new WaitForEndOfFrame();
                float begin=angle;
                try{
                    for(int i=0;i<count;i++){
                        if(pan!=0){
                            angle=goalAngle=begin+pan*i/count;
                            PlaceCamera();
                        }
                        view.siteSeconds=start+time+i*speed/24;
                        yield return null;
                        yield return end;
                        CaptureFrame(image);
                        File.WriteAllBytes(Path.Combine(folder,(frame++).ToString("0000")+".jpg"),image.EncodeToJPG(94));
                    }
                }finally{Destroy(image);}
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-haulQA")>=0){
                tiles[house].build=tiles[office].build=0;
                yield return HaulFlight(photo,motion);
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-worksQA")>=0){
                start=-SiteMachine.Offset(StyleSeed(52,59));
                var center=block.Center;
                // Count the terrain faces themselves, independently of the
                // excavation registry. This checks closure at handover too.
                int before=view.GroundTriangles(block);
                Vector3 Aim(float x,float z)=>center+new Vector3(x,0,z);
                tiles[house].build=0;tiles[office].build=0;
                IEnumerator Scene(string name,int left,float time,Vector3 point,float y,float range,float yaw,float pitch,
                    int frames=0,float pan=0,float speed=1){
                    tiles[id].build=left;
                    view.siteSeconds=start+time;
                    yield return Shot(name,point,y,range,yaw,pitch);
                    int stage=Catalog.Stage(tiles[id]);
                    for(int k=0;k<block.Area;k++)
                        if(view.Excavated(block.Cell(k))!=(stage==0))
                            throw new InvalidOperationException("Construction excavation lifetime "+name);
                    int faces=view.GroundTriangles(block);
                    if(before-faces!=(stage==0?8*block.Area:0))
                        throw new InvalidOperationException($"Construction terrain {name} {before}->{faces}");
                    if(stage==0||stage==1||stage==2){
                        var work=view.ShiftAt(id);
                        if(!work.HasValue)throw new InvalidOperationException("Missing shift "+name);
                        var load=work.Value.Route(2);
                        var trip=work.Value.trip;
                        if(trip?.Road==null)throw new InvalidOperationException("No haul route "+name);
                        var street=work.Value.Route(trip.Pickup);
                        var back=work.Value.Route(trip.Dock);
                        if(street.travel<12||(back.bed-load.bed).sqrMagnitude>.005f||
                            stage==0&&load.bed.y>-.8f||street.bed.y<0)
                            throw new InvalidOperationException("Construction gate route "+name);
                    }else if(view.ShiftAt(id).HasValue)throw new InvalidOperationException("Site not cleared "+name);
                    yield return Clip(frames,time,speed,pan);
                }
                yield return Scene("Excavation",14,2.1f,center,.5f,53,31,38,56,7);
                yield return Scene("Bucket",14,3.6f,Aim(-1.68f,1.4f),1.1f,15,32,23,83,-12);
                yield return Scene("Departure",14,7.1f,Aim(-1,-11),1,41,47,32,110,-13,1.13f);
                yield return Scene("Ramp",14,15.36f,Aim(0,-14),.66f,29,66,26);
                yield return Scene("Delivery",13,12.3f,Aim(-2,-12),.72f,44,-22,30,108,10,1.29f);
                yield return Scene("Tipping",13,3.63f,Aim(0,1.2f),1.38f,14.5f,69,20);
                yield return Scene("Discharge",13,.71f,Aim(0,1.8f),1.25f,16,116,24,115,-23,1.21f);
                yield return Scene("Grading",12,6.93f,Aim(8,2),.63f,13,-149,21,57,16);
                yield return Scene("Loader",12,6.2f,Aim(-9.9f,3),.68f,13,139,23,73,19,1.32f);
                yield return Scene("Footings",11,1.8f,center,1.2f,56,26,38,34,4);
                yield return Scene("Mixer",10,2.3f,Aim(0,-5.8f),1.47f,18,49,22,64,15);
                yield return Scene("Pour",10,3.6f,Aim(-1.5f,-2.7f),1.03f,10,95,24,40,11);
                yield return Scene("Hammer",9,2.7f,Aim(.8f,2.48f),1.14f,9,-31,23,42,6);
                yield return Scene("Hoist",8,.2f,Aim(-1,-2),6.5f,44,11,24,156,-23,1.89f);
                yield return Scene("Forklift",8,9.6f,Aim(-2.54f,-11.95f),1.34f,10,-24,23,74,-12);
                yield return Scene("Welding",8,6.8f,Aim(-.19f,.31f),7.31f,8,-14,20,46,12);
                clock=localTime=22;
                yield return Scene("NightCrew",8,4.22f,Aim(-.3f,.28f),7.37f,9,-22,21,48,-6);
                clock=localTime=10;
                foreach(int left in new[]{8,7,6,5,4,3,2,1,0})
                    yield return Scene("Assembly"+left,left,14-left,center,12,76,28,29,left==0?48:19);
                yield return Scene("Facade",6,8.8f,Aim(-1,0),10,48,22,14);
                yield return Scene("Roof",4,10.7f,Aim(0,3),21,51,22,28);
                tiles[id].build=0;tiles[house].build=2;
                yield return Shot("CottageRoof",Pos(49,59),3,27,34,26);
                tiles[house].build=0;
                yield return Shot("FinishedCottage",Pos(49,59),3,27,34,26);
                Debug.Log($"Construction works review finished {frame} frames");
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-machineryQA")>=0){
                // Use a real street lot and fixed phases to compare both ends
                // of the boom stroke and verify clearance from the hoarding.
                var joint=new Vector3(.37f,1.4f,.32f);
                foreach(float deck in new[]{3.04f,4.16f,6.08f,7.25f}){
                    for(int tick=0;tick<180;tick++){
                        var tip=SiteMachine.MobileTip(joint,deck,tick*.05f);
                        var cross=Vector3.Lerp(joint,tip,(deck+1.12f-joint.y)/(tip.y-joint.y));
                        if(new Vector2(cross.x,cross.z).magnitude+.34f>2.03f)
                            throw new InvalidOperationException("Crane crosses railing at "+deck);
                    }
                }
                var at=Pos(49,59);
                start=54-SiteMachine.Offset(StyleSeed(49,59));
                tiles[id].build=0;tiles[office].build=0;tiles[house].build=7;
                view.siteSeconds=start+2.3f;
                yield return Shot("Dig",at,1,21,62,26);
                yield return Shot("Excavator",at+Vector3.forward*.38f,1.5f,13.2f,56,22);
                yield return Clip(93,.12f,1.02f);
                view.siteSeconds=start+5.2f;
                yield return Shot("Tipper",at,1.67f,15,24,22);
                yield return Clip(117,4.07f,1.02f);
                view.siteSeconds=start+2.8f;
                yield return Shot("Overhead",at,1.4f,15,147,29);
                tiles[house].build=3;
                view.siteSeconds=start+1.4f;
                yield return Shot("Cottage",at,3,29,41,27);
                var crane=at+new Vector3(3.86f,0,-3.03f);
                yield return Shot("Mobile",crane,4.9f,22,-28,20);
                yield return Clip(108,1.4f,1);
                yield return Shot("Crawler",crane+Vector3.right*1.42f,1.79f,11,-20,22);
                yield return Clip(54,5.9f,1);
                yield return Shot("Apron",at,3,27,-55,32);
                tiles[house].build=0;
                int villa=Index(46,59);
                tiles[villa]=new Tile{kind=Kind.Homes,level=1,income=3,design=1,build=3};
                CheckSiteProgress(tiles[villa]);
                view.siteSeconds=54-SiteMachine.Offset(StyleSeed(46,59))+1.8f;
                yield return Shot("TwoStoreys",Pos(46,59),8,36,-32,19);
                Debug.Log("Construction machinery review finished");
                yield break;
            }
            foreach(int left in new[]{14,11,10,8,7,6,5,4,3,2,1,0}){
                tiles[id].build=left;
                view.siteSeconds=start+(left==14?4.8f:left==5?6.7f:14-left);
                yield return Shot("Day"+(14-left).ToString("00"),block.Center,left>=10?3:13,left>=10?61:80,28,29);
                if(left==14){
                    yield return Clip(20,0,1);
                    view.siteSeconds=start+5.23f;
                    yield return Shot("Loading",block.Center,1.7f,18,21,25);
                    yield return Clip(118,0,1.8f);
                }else if(left==5){
                    view.siteSeconds=start;
                    yield return photo("Hook");
                    view.siteSeconds=start+10.7f;
                    yield return photo("Delivery");
                    view.siteSeconds=start+13.9f;
                    yield return photo("Return");
                    yield return Clip(168,0,2.35f);
                }else yield return Clip(left==0?42:16,14-left,1.4f);
            }
            yield return Shot("Office",Pos(56,59),20,68,25,23);
            yield return Shot("Cottage",Pos(49,59),3,29,41,27);
            tiles[house].build=2;
            yield return Shot("Cladding",Pos(49,59),3,29,41,27);
            tiles[house].build=0;
            yield return Shot("Home",Pos(49,59),3,29,41,27);
            tiles[house].build=7;
            view.siteSeconds=54-SiteMachine.Offset(StyleSeed(49,59))+2.3f;
            yield return Shot("Dig",Pos(49,59),1,21,62,26);
            tiles[office].build=0;tiles[house].build=0;
            yield return Shot("Street",block.Center,9,125,-24,31);
            wallet.Money=500000;PickTool(CurveTool);
            foreach(int cell in new[]{Index(99,58),Index(107,62),Index(116,58)}){hover=cell;ClickCurve();}
            PickTool(0);
            int middle=Index(107,60);
            for(int z=57;z<=63;z++)if(Curves.Curved(tiles[Index(107,z)]))middle=Index(107,z);
            var front=new Curves.Front(default,Vector3.forward,middle,.5f);
            var run=new Curves.FrontRun(tiles,front,front,1);
            var plot=run.Slice(tiles,run.Length*.5f-19,run.Length*.5f+19,2400);
            var book=ParcelBook.For(tiles);
            if(plot==null||AllocateParcel(plot,book)!=null)Debug.LogError("Construction failed to allocate bend");
            else{
                var t=plot.Plan(new Tile{kind=Kind.Homes,design=3,level=1,build=5,rules=LotRules.Preset(3)});
                if(plot.Envelope(t)==null)Debug.LogError("Construction missing bend outline");
                tiles[plot.address]=t;book.Add(tiles,plot);sim.Refresh();view.Changed(true);
                yield return Shot("Bend",plot.fit.Center,14,88,plot.fit.yaw-21,28);
                tiles[plot.address].build=0;
                yield return Shot("BendComplete",plot.fit.Center,14,88,plot.fit.yaw-21,28);
            }
            Debug.Log("Construction flight finished");
        }

        // Compare the two district meshes independently of the camera. The
        // crane must stay on its footing, climb and disappear at inspection.
        static void CheckSiteProgress(Tile t){
            var geo=new Geo{animateSite=true};
            var mesh=new Mesh();
            try{
                for(int lod=0;lod<2;lod++){
                    float last=0;
                    int peak=0;
                    var animated=new Geo{low=lod!=0};
                    for(t.build=Catalog.Duration(t);t.build>=0;t.build--){
                        geo.Clear();geo.machine=null;geo.shift=null;geo.low=lod!=0;
                        geo.openPit=Catalog.Stage(t)==0;
                        geo.origin=Pos(52,59);geo.yaw=90;
                        Architecture.Draw(geo,t,724);
                        int stage=Catalog.Stage(t);
                        if(geo.Count==0||geo.origin!=Pos(52,59)||geo.yaw!=90||
                            stage>=3&&(geo.machine.HasValue||geo.shift.HasValue)||
                            stage==0&&!geo.machine.HasValue&&!geo.shift.HasValue)
                            throw new InvalidOperationException("Construction transform or equipment "+t.kind+" day "+t.build);
                        if(stage==2&&t.wings.Custom){
                            if(!geo.machine.HasValue||geo.machine.Value.pivot.y<last)
                                throw new InvalidOperationException("Construction crane height");
                            var crane=geo.machine.Value;
                            last=crane.pivot.y;
                            var down=crane.LiftAt(0);
                            var high=crane.LiftAt(6);
                            var unload=crane.LiftAt(10.5f);
                            var empty=crane.LiftAt(13);
                            if(down.drop<=unload.drop||high.drop>=unload.drop||!unload.loaded||
                                empty.loaded||!empty.parked.HasValue||empty.parked.Value.y<last-8)
                                throw new InvalidOperationException("Construction crane route");
                        }
                        if(geo.machine.HasValue||geo.shift.HasValue){
                            for(int sample=0;sample<18;sample++){
                                animated.Clear();
                                float seconds=54+sample-SiteMachine.Offset(724);
                                geo.machine?.Draw(animated,seconds);
                                geo.shift?.Draw(animated,seconds,sample%2);
                                animated.Write(mesh);
                                peak=Math.Max(peak,mesh.vertexCount);
                                if(mesh.vertexCount==0&&geo.machine.HasValue||!float.IsFinite(mesh.bounds.size.sqrMagnitude))
                                    throw new InvalidOperationException("Construction machinery "+t.kind);
                            }
                        }
                        geo.Write(mesh);
                        if(mesh.vertexCount!=geo.Count||!float.IsFinite(mesh.bounds.size.sqrMagnitude))
                            throw new InvalidOperationException("Construction mesh "+t.kind);
                    }
                    Debug.Log($"Construction {t.kind} detail {lod} peak moving mesh {peak} vertices");
                }
            }finally{Destroy(mesh);}
            Debug.Log("Construction checked all days at both detail levels for "+t.kind+" design "+t.design);
        }
    }

    public sealed partial class HarborView
    {
        internal int GroundTriangles(Footprint area){
            int total=0;
            for(int j=(area.Z-1)/32;j<=area.North/32;j++)
                for(int i=(area.X-1)/32;i<=area.Right/32;i++)
                    if(landPatches.TryGetValue(new Vector2Int(i,j),out var patch))
                        total+=(int)patch.GetIndexCount(0)/3;
            return total;
        }
    }
}
