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
            IEnumerator Clip(int count,float time,float speed){
                if(!motion)yield break;
                var folder=Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),"Frames");
                Directory.CreateDirectory(folder);
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                var end=new WaitForEndOfFrame();
                try{
                    for(int i=0;i<count;i++){
                        view.siteSeconds=start+time+i*speed/24;
                        yield return null;
                        yield return end;
                        CaptureFrame(image);
                        File.WriteAllBytes(Path.Combine(folder,(frame++).ToString("0000")+".jpg"),image.EncodeToJPG(94));
                    }
                }finally{Destroy(image);}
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
                    var animated=new Geo{low=lod!=0};
                    for(t.build=Catalog.Duration(t);t.build>=0;t.build--){
                        geo.Clear();geo.machine=null;geo.low=lod!=0;
                        geo.origin=Pos(52,59);geo.yaw=90;
                        Architecture.Draw(geo,t,724);
                        int stage=Catalog.Stage(t);
                        if(geo.Count==0||geo.origin!=Pos(52,59)||geo.yaw!=90||
                            stage>=3&&geo.machine.HasValue||stage==0&&!geo.machine.HasValue)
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
                        if(geo.machine.HasValue){
                            for(int sample=0;sample<18;sample++){
                                animated.Clear();
                                geo.machine.Value.Draw(animated,54+sample-SiteMachine.Offset(724));
                                animated.Write(mesh);
                                if(mesh.vertexCount==0||!float.IsFinite(mesh.bounds.size.sqrMagnitude))
                                    throw new InvalidOperationException("Construction machinery "+t.kind);
                            }
                        }
                        geo.Write(mesh);
                        if(mesh.vertexCount!=geo.Count||!float.IsFinite(mesh.bounds.size.sqrMagnitude))
                            throw new InvalidOperationException("Construction mesh "+t.kind);
                    }
                }
            }finally{Destroy(mesh);}
            Debug.Log("Construction checked all days at both detail levels for "+t.kind+" design "+t.design);
        }
    }
}
