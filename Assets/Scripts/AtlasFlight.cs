using System;
using System.IO;
using System.Collections;
using UnityEngine;
using static Haven.Grid;
namespace Haven
{
    public sealed partial class Mayor
    {
        MapFeature CheckMappedHomes(RealRegion map)
        {
            int mixed=0,residents=0,jobs=0,workerLot=-1;
            for(int i=0;i<Count;i++){
                var t=tiles[i];
                if(!t.mapped||!Catalog.Mixed(t))continue;
                mixed++;residents+=t.people;jobs+=t.jobs;
                if(t.jobs>0)workerLot=i;
            }
            if(!map.mixedUse||mixed==0||residents==0||jobs==0||
                !sim.TryResident(workerLot,0,out var family)||family.Home!=workerLot||
                !sim.TryWorker(workerLot,0,out var clerk)||clerk.Work!=workerLot||clerk.Employer!=Kind.Shops)
                Debug.LogError("Atlas mixed-use occupancy failed in "+city);
            if(workerLot>=0&&(CanStyle(tiles[workerLot])||Architecture.CanFinish(tiles[workerLot])))
                Debug.LogError("Atlas regional architecture guard failed in "+city);
            Debug.Log($"Atlas mixed use in {city}, {mixed} addresses, {residents} residents and {jobs} retail workers");

            MapFeature chosen=null;
            int groups=0;
            float best=float.PositiveInfinity;
            foreach(var district in map.regions){
                if(district==null)continue;
                foreach(var f in district){
                    if(f.parts!=null&&f.parts.Length>1&&f.parts[0]==f)groups++;
                    if(!f.apartments||f.triangles.Length<3||!Catalog.Mixed(tiles[f.tile]))continue;
                    var offset=f.pickBounds.center-map.focal;
                    float rank=offset.x*offset.x+offset.z*offset.z;
                    if(tiles[f.tile].jobs==0)rank+=160000;
                    if(f.height>55||map.heights[f.tile]>55||f.parts!=null)rank+=1900000;
                    if(rank>=best)continue;
                    best=rank;chosen=f;
                }
            }
            if(groups==0)Debug.LogError("Atlas building groups missing in "+city);
            else Debug.Log($"Atlas {city} loaded {groups} multi-part building groups");
            return chosen;
        }

        bool CheckMappedPick(MapFeature f)
        {
            if(f==null)return false;
            // A triangle centroid stays inside the roof even for concave lots.
            // Overlapping survey footprints can obscure an individual facet.
            for(int i=0;i+2<f.triangles.Length&&i<90;i+=3){
                var a=f.points[f.triangles[i]];
                var b=f.points[f.triangles[i+1]];
                var c=f.points[f.triangles[i+2]];
                if(Vector3.Cross(b-a,c-a).sqrMagnitude<.1f)continue;
                var ray=new Ray((a+b+c)/3+Vector3.up*1000,Vector3.down);
                var actor=new StreetActor{Kind=StreetKind.Walker};
                if(view.PickSurface(ray,-1,ref actor,1)!=-1||actor.Kind!=StreetKind.Walker||view.lastSurfaceHit.IsBuilding)return false;
                if(view.PickSurface(ray,-1,ref actor,1100)!=f.tile||actor.Kind!=StreetKind.None)continue;
                if(!view.lastSurfaceHit.IsBuilding||view.lastSurfaceHit.lot!=f.tile)return false;
                Debug.Log($"Atlas exact pick and actor depth passed on {city} owner {f.tile}");
                return true;
            }
            return false;
        }

        void FrameMappedFront(MapFeature f)
        {
            int n=f.rings.Length>1?f.rings[1]:f.points.Length;
            var a=f.points[f.frontage];
            var b=f.points[(f.frontage+1)%n];
            Vector3 center=(a+b)*.5f;
            var side=(b-a).normalized;
            var outward=new Vector3(side.z,0,-side.x);
            float signed=0;
            for(int i=0;i<n;i++){
                var p=f.points[i]-a;
                var q=f.points[(i+1)%n]-a;
                signed+=p.x*q.z-p.z*q.x;
            }
            if(signed<0)outward=-outward;
            InspectLot(f.tile);
            focus=goal=center+Vector3.up*3.75f;
            distance=goalDistance=21.8f;
            tilt=goalTilt=11;
            angle=goalAngle=Mathf.Atan2(-outward.x,-outward.z)*Mathf.Rad2Deg+9;
            PlaceCamera();
        }

        // Real names and street fronts in each surveyed city.
        IEnumerator FacadeFlight(Func<string,IEnumerator> shot){
            Begin(true);rate=0;cycle=false;clock=12;
            for(int i=0;i<30;i++)yield return null;
            foreach(var (key,fits) in new (string,Func<Tile,bool>)[]{("Store",t=>t.kind==Kind.Shops&&BuildingNames.Retail(t)),
                ("Flats",t=>t.kind==Kind.Homes&&t.level>2&&!Catalog.Mixed(t)),("Mixed",Catalog.Mixed)}){
                int lot=Array.FindIndex(tiles,t=>!t.mapped&&t.people>0&&t.build==0&&fits(t));
                if(lot<0){Debug.Log("Atlas has no "+key+" lot");continue;}
                InspectLot(lot);
                Debug.Log($"Atlas {key}: {SearchTitle(lot,tiles[lot])}");
                var center=Footprint.At(lot,tiles[lot]).Center;int road=sim.Frontage(lot);
                var toward=road<0?Vector3.forward:center-Footprint.At(road,tiles[road]).Center;
                focus=goal=center+Vector3.up*4;
                angle=goalAngle=Mathf.Atan2(toward.x,toward.z)*Mathf.Rad2Deg+12;distance=goalDistance=34;tilt=goalTilt=14;PlaceCamera();noticeEnd=0;
                for(int i=0;i<60;i++)yield return null;
                yield return shot("City"+key);
                Close();
            }
            foreach(int id in new[]{5,6,7,8,9,10,11}){
                yield return LaunchRegion(id);
                rate=0;noticeEnd=0;
                var map=RealRegion.Current;
                Debug.Log($"Atlas names in {city}: {map.named.Count} addresses, {map.shopfronts} shopfronts");
                if(map.named.Count==0||map.shopfronts==0)Debug.LogError("Atlas building names missing in "+city);
                // Three streets for each city, in case a tree hides one.
                var fronts=new System.Collections.Generic.List<MapFeature>();
                bool tower=false;
                foreach(var district in map.regions){
                    if(district==null)continue;
                    foreach(var f in district){
                        if(f.type!=1)continue;
                        tower|=f.name=="Salesforce Tower";
                        if(f.frontage>=0&&f.minHeight<.3f&&f.height>11&&f.height<32&&f.parts==null&&
                            f.shops?.Length>1&&BuildingNames.Sign(f.shops[0])!=null)fronts.Add(f);
                    }
                }
                if(id==6&&!tower)Debug.LogError("Atlas lost the name of Salesforce Tower");
                if(fronts.Count==0){Debug.LogError("Atlas found no named shop in "+city);continue;}
                float Rank(MapFeature f)=>(f.pickBounds.center-map.focal).sqrMagnitude;
                fronts.Sort((a,b)=>Rank(a).CompareTo(Rank(b)));
                cycle=false;clock=12;
                for(int k=0;k<3;k++){
                    var f=fronts[Mathf.Min(k*9,fronts.Count-1)];
                    Debug.Log($"Atlas front {id}.{k}: {SearchTitle(f.tile,tiles[f.tile])}, signs {string.Join(" / ",f.shops)}");
                    FrameMappedFront(f);
                    if(k==0){for(int i=0;i<30;i++)yield return null;yield return shot("Panel"+id);}
                    Close();hideUI=true;noticeEnd=0;
                    distance=goalDistance=17;tilt=goalTilt=6;PlaceCamera();
                    for(int i=0;i<60;i++)yield return null;
                    yield return shot($"Front{id}-{k}");
                    if(k==2){clock=21;yield return shot("Evening"+id);clock=12;}
                    distance=goalDistance=70;tilt=goalTilt=36;PlaceCamera();
                    for(int i=0;i<60;i++)yield return null;
                    yield return shot($"Block{id}-{k}");
                    hideUI=false;
                }
            }
        }

        IEnumerator AtlasFlight(){
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            bool comparison=Array.IndexOf(Environment.GetCommandLineArgs(),"-parisComparison")>=0;
            if(comparison&&(Array.IndexOf(Environment.GetCommandLineArgs(),"-atlasQA")>=0||
                Array.IndexOf(Environment.GetCommandLineArgs(),"-parisReplay")>=0)){
                dir=Path.GetFullPath(Path.Combine(dir,"../Paris-Comparison"))+"/";
                Directory.CreateDirectory(dir);
            }
            IEnumerator Shot(string key){
                for(int i=0;i<6;i++)yield return null;
                AuditStart(key);yield return new WaitForEndOfFrame();auditPage=null;
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(img);img.Apply();
                File.WriteAllBytes(dir+key+".png",img.EncodeToPNG());Destroy(img);
            }
            const int subway=0,train=RailNetwork.Modes;
            Debug.Log("Atlas QA starts");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-hillsQA")>=0){yield return HillFlight();yield break;}
            rate=0;yield return null;yield return null;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streetVisionQA")>=0){
                yield return StreetVisionFlight();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-vendomeQA")>=0){
                yield return VendomeFlight();
                yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-searchQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return LaunchRegion(6);
                rate=0;noticeEnd=0;
                RefreshSearch();
                foreach(string name in new[]{"Union Square","Salesforce Tower"}){
                    typing=focusSearch=true;
                    yield return null;
                    foreach(char c in name.ToLowerInvariant()){
                        testDirectoryKey=new Event{type=EventType.KeyDown,character=c};
                        for(int i=0;i<5&&testDirectoryKey!=null;i++)yield return null;
                    }
                    float until=Time.realtimeSinceStartup+15;
                    while(waitingForPlaces&&Time.realtimeSinceStartup<until){RefreshSearch();yield return null;}
                    yield return Shot(name+" results");
                    if(results.Count==0||results[0].place?.name!=name||results[0].place.city.id!=6){
                        Debug.LogError("Atlas search failed for "+name+" query "+searchText);Application.Quit(1);yield break;
                    }
                    var target=results[0].place;
                    if(name=="Union Square")yield return Press(144,248);
                    else testDirectoryKey=Event.KeyboardEvent("return");
                    yield return Shot(name+" pin");
                    if(destination!=target||SearchExpanded||Vector3.Distance(goal,target.point)>1||liveParis!=null){
                        Debug.LogError("Atlas search navigation failed for "+name);Application.Quit(1);yield break;
                    }
                    Debug.Log("Atlas search found and pinned "+name);
                }
                Debug.Log("Atlas finished");Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-facadeQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return FacadeFlight(Shot);
                Debug.Log("Atlas finished");Application.Quit();yield break;
            }
            if(comparison){
                yield return ParisComparison(dir,Shot);
                Debug.Log("Atlas finished");Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-photoQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return PhotoFlight(Shot);
                Debug.Log("Atlas finished");Application.Quit();yield break;
            }
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-layersQA")>=0){
                Begin(true,null,false,5);rate=0;noticeEnd=0;
                for(int j=0;j<25;j++)yield return null;
                Open(Panel.Layers);
                yield return Press(275,251);
                if(layer!=Layer.Value || layerTarget<0)Debug.LogError("Layer value selection failed");
                yield return Shot("LayerValue");
                yield return Press(101,531);
                tilt=goalTilt;PlaceCamera();
                for(int j=0;j<40;j++)yield return null;
                yield return Press(101,251);
                if(layer!=Layer.Traffic || goalTilt<75)Debug.LogError("Layer traffic selection failed");
                yield return Shot("LayerTraffic");
                yield return Press(105,430);
                if(layer!=Layer.Health)Debug.LogError("Layer health selection failed");
                yield return Shot("LayerHealth");
                yield return Press(275,207);
                if(layer!=Layer.Zones)Debug.LogError("Layer zoning selection failed");
                yield return Shot("LayerZones");
                yield return Press(100,208);
                if(layer!=Layer.Natural)Debug.LogError("Layer reset failed");
                Debug.Log("Layer checks finished");Application.Quit();yield break;
            }
            yield return PressMenu(MoreMenu,47);
            if(panel!=Panel.New)Open(Panel.New);
            mappedPicker=true;citySelection=12;
            yield return Shot("RealCities");
            int[] sequence={9,10,11,5,6,7,8,12};
            foreach(int id in sequence){
                float start=Time.realtimeSinceStartup;
                if(id==9){
                    yield return Press(W/2+250,H/2+245);
                    for(int t=0;t<12&&Bay.World!=id;t++)yield return null;
                    while(preparing!=0)yield return null;
                    if(Bay.World!=id){Debug.LogError("Atlas failed to choose Tokyo");Begin(true,null,false,id);}
                }else yield return LaunchRegion(id);
                noticeEnd=0;
                yield return null;
                float load=Time.realtimeSinceStartup-start;
                rate=1;
                var r=RealRegion.Current;
                int streetSigns=0;
                foreach(var signs in r.signs)if(signs!=null)streetSigns+=signs.Count;
                if(streetSigns==0)Debug.LogError("Atlas street indexing failed in "+city);
                else Debug.Log($"Atlas {city} indexed {streetSigns} street name positions");
                Debug.Log($"Atlas loaded {city} in {load:F2}s, {r.buildingCount} polygons, {sim.Stats.Population} residents, {sim.Stats.Employed} workers, {sim.Stats.BusRiders} bus, {sim.Stats.MetroRiders} metro, {sim.Stats.TrainRiders} train, routes {rail.Lines[subway].stops.Length}/{rail.Lines[train].stops.Length}, active {rail.Lines[subway].Active}/{rail.Lines[train].Active}");
                if(r.buildingCount<20000||sim.Stats.Population<20000||!buses.Lines[0].Active||!rail.Lines[subway].Active||!rail.Lines[train].Active)Debug.LogError("Atlas failed region validation "+city);
                Debug.Log($"Atlas water routes in {city}: {traffic.VesselCount}");
                if((id==5 || id==8) && traffic.VesselCount==0)Debug.LogError("Atlas failed to route river traffic in "+city);
                yield return Shot("Map"+id);
                var mixed=CheckMappedHomes(r);
                if(id==9&&!CheckMappedPick(mixed))Debug.LogError("Atlas mapped owner pick failed in "+city);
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
                    CheckRoutes();
                    yield return RideFlight(Shot,true);
                    if(mixed!=null){
                        FrameMappedFront(mixed);
                        for(int frame=0;frame<12;frame++)yield return null;
                        yield return Shot("AtlasMixed");
                        int address=mixed.tile,money=wallet.Money;
                        BeginRenovation();StartDesigner();
                        if(!Designing)Debug.LogError("Atlas designer failed to open");
                        else{
                            StepWing(0,1);
                            focus=goal;angle=goalAngle;distance=goalDistance;tilt=goalTilt;PlaceCamera();
                            yield return Shot("MappedDraft");
                            if(!view.ShowingDesign(draftWings) || !tiles[address].mapped || wallet.Money!=money)
                                Debug.LogError("Atlas designer preview failed");
                        }
                        Close();
                        if(view.ShowingDraft || !tiles[address].mapped || money!=wallet.Money)Debug.LogError("Atlas draft cancel failed");
                        else Debug.Log("Atlas design preview and cancel passed");
                    }
                    noticeEnd=0;networkIndex=subway;OpenRail();focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;PlaceCamera();
                    yield return Shot("Subway");
                    if(panel!=Panel.Rail||RailNetwork.Name(networkIndex)!="S1")Debug.LogError("Atlas S1 focus failed");
                    networkIndex=train;FocusRail();focus=goal;distance=goalDistance;angle=goalAngle;tilt=goalTilt;PlaceCamera();
                    yield return Shot("Train");
                    Close();
                    if(RailNetwork.Name(networkIndex)!="R1")Debug.LogError("Atlas R1 focus failed");
                    focus=goal=rail.Station(train,0)+Vector3.up*3;distance=goalDistance=202;angle=goalAngle=42;tilt=goalTilt=49;PlaceCamera();
                    yield return Shot("RailStation");
                    foreach(int first in new[]{subway,train}){
                        int line=first;
                        while(line<first+RailNetwork.Modes&&sim.RailRiders[line]==0)line++;
                        if(line==first+RailNetwork.Modes)continue;
                        networkIndex=line;
                        FindRider(networkIndex,true);
                        if(panel==Panel.Person&&sim.TryCitizen(personId,out var commuter)&&
                           UsesService(commuter,Passengers.S+line)){
                            localTime=(commuter.StartMinute-.62f*commuter.Outbound)/60;
                            focus=goal=PersonPosition();distance=goalDistance=810;tilt=goalTilt=53;angle=goalAngle=28;PlaceCamera();
                            yield return Shot(first==subway?"RailRider":"RegionalRider");
                        }else Debug.LogError("Atlas rider selection failed on "+RailNetwork.Name(line));
                        Close();
                    }
                    int count=rail.Lines[subway].stops.Length;
                    networkIndex=subway;
                    if(count>2){
                        ChangeStation(rail.Lines[subway].stops[count-1]);
                        if(rail.Lines[subway].stops.Length!=count-1)Debug.LogError("Atlas station removal failed");
                        UndoEdit();
                        if(rail.Lines[subway].stops.Length!=count)Debug.LogError("Atlas rail undo failed");
                    }
                    int mapped=-1;
                    for(int k=0;k<Count;k++)if(tiles[k].kind==Kind.Homes&&tiles[k].mapped&&!Catalog.Mixed(tiles[k])&&!Bay.Protected(k)){mapped=k;break;}
                    PickTool(10);anchor=hover=mapped;Preview();Commit();PickTool(0);
                    if(tiles[mapped].kind!=Kind.Empty)Debug.LogError("Atlas demolition failed");
                    int population=sim.Stats.Population;
                    int mixedId=mixed?.tile??-1;
                    int familyCount=mixedId>=0?tiles[mixedId].people:0;
                    int railCount=rail.Lines[train].stops.Length;
                    Save(true);FinishSave();LoadCity(true);
                    if(Bay.World!=id||RealRegion.Current==r||!RealRegion.Current.mixedUse||mixedId<0||
                        !Catalog.Mixed(tiles[mixedId])||tiles[mixedId].people!=familyCount||
                        tiles[mapped].kind!=Kind.Empty||sim.Stats.Population!=population||
                        rail.Lines[subway].stops.Length!=count||rail.Lines[train].stops.Length!=railCount)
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
                // Exercise street detail after the aerial pass, including
                // streamed replacements and previously cached districts.
                clock=12;
                // Look along a nearby boulevard so the landmark at the
                // initial focus does not obscure the vegetation comparison.
                Vector3 avenue=RealRegion.Current.focal,forward=Vector3.forward;
                float best=float.PositiveInfinity;
                foreach(var district in RealRegion.Current.regions){
                    if(district==null)continue;
                    foreach(var road in district){
                        if(road.type!=2||road.height>.001f||road.width<7.4f)continue;
                        for(int k=1;k<road.points.Length;k++){
                            var delta=road.points[k]-road.points[k-1];
                            if(delta.sqrMagnitude<65*65)continue;
                            var center=road.points[k]-delta*.5f;
                            float score=(center-RealRegion.Current.focal).sqrMagnitude;
                            if(score>=best)continue;
                            best=score;avenue=center;forward=delta.normalized;
                        }
                    }
                }
                focus=goal=avenue+Vector3.up*4;
                distance=goalDistance=54;
                angle=goalAngle=Mathf.Atan2(forward.x,forward.z)*Mathf.Rad2Deg+7;
                tilt=goalTilt=34;
                PlaceCamera();
                for(int frame=0;frame<60;frame++)yield return null;
                yield return Shot("AtlasPlants"+id);
                if(!originalPlants){
                    int batches=0;
                    foreach(var filter in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                        if(filter.name.StartsWith("Map plants ",StringComparison.Ordinal)&&filter.sharedMesh)batches++;
                    if(batches==0)Debug.LogError("Atlas missing vegetation in "+city);
                    else Debug.Log($"Atlas {city} has {batches} textured plant batches");
                }
                yield return null;
            }
            Debug.Log("Atlas finished");Application.Quit();
        }
    }
}
