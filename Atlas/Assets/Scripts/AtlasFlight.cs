using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator AtlasFlight(){
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            IEnumerator Shot(string key){
                for(int i=0;i<6;i++)yield return null;
                yield return new WaitForEndOfFrame();
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                img.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);img.Apply();
                File.WriteAllBytes(dir+key+".png",img.EncodeToPNG());Destroy(img);
            }
            Debug.Log("Atlas QA starts");
            rate=0;yield return null;yield return null;
            yield return Press((W-129-484)*.5f+434,52);
            if(panel!=Panel.New)Open(Panel.New);
            yield return Shot("Cities");
            int[] sequence={9,10,11,5,6,7,8};
            foreach(int id in sequence){
                float start=Time.realtimeSinceStartup;
                if(id==9){
                    yield return Press(W/2+250,H/2+245);
                    for(int t=0;t<12&&Bay.World!=id;t++)yield return null;
                    if(Bay.World!=id){Debug.LogError("Atlas failed to choose Tokyo");Begin(true,null,false,id);}
                }else Begin(true,null,false,id);
                noticeEnd=0;
                yield return null;
                float load=Time.realtimeSinceStartup-start;
                rate=1;
                var r=RealRegion.Current;
                Debug.Log($"Atlas loaded {city} in {load:F2}s, {r.buildingCount} polygons, {sim.Stats.Population} residents, {sim.Stats.Employed} workers, {sim.Stats.BusRiders} bus, {sim.Stats.MetroRiders} metro, {sim.Stats.TrainRiders} train, routes {rail.Lines[0].stops.Length}/{rail.Lines[4].stops.Length}, active {rail.Lines[0].Active}/{rail.Lines[4].Active}");
                int typed=0,estimates=0,schools=0,clinics=0;
                foreach(var chunk in r.regions)if(chunk!=null)foreach(var f in chunk){
                    if(f.type!=1)continue;
                    typed++;
                    if(f.useSource==1)estimates++;
                    if(f.useKind==Kind.School)schools++;
                    if(f.useKind==Kind.Clinic)clinics++;
                    if(f.useSource==0 || f.parts!=null && (f.useKind!=f.parts[0].useKind || f.useDesign!=f.parts[0].useDesign))
                        Debug.LogError("Atlas inconsistent use failed at "+f.tile);
                }
                Debug.Log($"Atlas {city} typed {typed}, estimated {estimates}, school {schools}, medical {clinics}");
                if(schools==0 || clinics==0 || sim.Stats.Unserved>0)Debug.LogError("Atlas failed service check "+city);
                if(r.buildingCount<20000||sim.Stats.Population<20000||!buses.Lines[0].Active||!rail.Lines[0].Active||!rail.Lines[4].Active)Debug.LogError("Atlas failed region validation "+city);
                if((id==5 || id==8) && traffic.VesselCount==0)Debug.LogError("Atlas failed to route river traffic in "+city);
                Debug.Log($"Atlas water routes in {city}: {traffic.VesselCount}");
                yield return Shot("Map"+id);
                int frames=id==9?240:75;
                float[] times=new float[frames];
                if(id==9)rate=3;
                yield return null;yield return null;
                start=Time.realtimeSinceStartup;
                for(int i=0;i<frames;i++){
                    angle+=.28f;PlaceCamera();yield return null;times[i]=Time.unscaledDeltaTime*1000;
                }
                Array.Sort(times);
                Debug.Log($"Atlas flight {city} {Pace}x {frames/(Time.realtimeSinceStartup-start):F1} fps p95 {times[(int)(frames*.95f)]:F1} ms, max {times[frames-1]:F1} ms.");
                rate=0;
                if(id==9){
                    hideUI=true;
                    focus=new Vector3(5021,18,4109);distance=401;angle=71;tilt=48;PlaceCamera();
                    for(int i=0;i<22;i++)yield return null;
                    yield return Shot("Marunouchi");
                    hideUI=false;
                    noticeEnd=0;OpenRail();railIndex=0;FocusRail();focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;PlaceCamera();
                    yield return Shot("Metro");
                    railIndex=4;FocusRail();focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;PlaceCamera();
                    yield return Shot("Train");
                    Close();
                    focus=rail.Station(4,0)+Vector3.up*3;distance=202;angle=42;tilt=49;PlaceCamera();
                    yield return Shot("Station");
                    if(sim.Stats.MetroRiders>0){
                        Browse(true,TravelMode.Metro);
                        if(sim.TryCitizen(personId,out var commuter)){
                            localTime=(commuter.StartMinute-.62f*commuter.Commute)/60;
                            focus=PersonPosition();distance=810;tilt=53;angle=28;PlaceCamera();
                            yield return Shot("RailRider");
                        }else Debug.LogError("Atlas rider selection failed");
                        Close();
                    }
                    int count=rail.Lines[0].stops.Length;
                    railIndex=0;
                    if(count>2){
                        ChangeStation(rail.Lines[0].stops[count-1]);
                        if(rail.Lines[0].stops.Length!=count-1)Debug.LogError("Atlas station removal failed");
                        UndoEdit();
                        if(rail.Lines[0].stops.Length!=count)Debug.LogError("Atlas rail undo failed");
                    }
                    MapFeature subject=null;
                    foreach(var list in r.regions)if(list!=null)foreach(var f in list)
                        if(subject==null && f.type==1 && f.parts==null && f.minHeight<1 &&
                           tiles[f.tile].kind==Kind.Homes && !Bay.Protected(f.tile) &&
                           f.pickBounds.size.x>13 && f.pickBounds.size.z>13)subject=f;
                    PickTool(10);pointerBuilding=new BuildingHit{lot=subject.tile,feature=subject};
                    anchor=hover=subject.tile;Preview();Commit();
                    int mapped=selected;PickTool(0);
                    if(mapped<0 || r.Site(mapped)==null || tiles[mapped].kind!=Kind.Empty)
                        Debug.LogError("Atlas demolition failed");
                    int population=sim.Stats.Population;
                    Save(true);FinishSave();LoadCity(true);
                    if(Bay.World!=id||RealRegion.Current.Site(mapped)==null||tiles[mapped].kind!=Kind.Empty||sim.Stats.Population!=population||rail.Lines[0].stops.Length!=count)
                        Debug.LogError("Atlas region save failed");
                    else Debug.Log("Atlas demolition, passenger rail undo and save round trip passed");
                    rate=0;noticeEnd=0;
                    Region();focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;PlaceCamera();
                    for(int i=0;i<185;i++)yield return null;
                    yield return Shot("Overview");
                }
                noticeEnd=0;
                if(id==11||id==10||id==7){clock=17.45f;yield return Shot("Golden"+id);}
                if(id==11){clock=22;yield return Shot("NightDubai");}
                yield return null;
            }
            Debug.Log("Atlas finished");Application.Quit();
        }
    }
}
