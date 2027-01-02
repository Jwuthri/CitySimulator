using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven {
    public sealed partial class HarborView {
        // Two packed fallback slices, two photographic sign sheets and four
        // pairs for the nearest walls. Only the latter are replaced on travel.
        const int NearCount=4;
        readonly int[] loadedWalls={-1,-1,-1,-1};
        readonly Vector4[] streetPages=new Vector4[16];
        void StreetPage(string dir,int file,int slot){
            var stage=new Texture2D(1024,1024,TextureFormat.DXT1,true);
            try{
                stage.LoadRawTextureData(File.ReadAllBytes(Path.Combine(dir,$"{file}.bc1")));
                stage.Apply(false,true);
                Graphics.CopyTexture(stage,0,facades,slot);
            }finally{Object.Destroy(stage);}
        }
        internal void StartStreetPages(string dir){
            if(facades||!SystemInfo.SupportsTextureFormat(TextureFormat.DXT1))
                throw new InvalidDataException("Street page pool unavailable");
            facades=new Texture2DArray(1024,1024,4+2*NearCount,TextureFormat.DXT1,true){
                name="Street pages",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear,anisoLevel=4};
            facades.Apply(false,true);
            for(int i=0;i<4;i++)StreetPage(dir,i,i);
            material.SetTexture("_Facades",facades);
            if(urbanSurfaces)urbanSurfaces.SetTexture("_Facades",facades);
            region?.BindPhotos(facades);
            Shader.SetGlobalFloat("_StreetPaging",1);
        }
        internal int StreamStreetPages(string dir,StreetVision.Tile[] tiles,Vector3 eye){
            // Plan against the nearest point on each frontage, independent of
            // the target ID. Retain slices for walls shared by successive views.
            var order=new int[tiles.Length];
            var dist=new float[tiles.Length];
            var pos=new Vector2(eye.x,eye.z);
            for(int i=0;i<tiles.Length;i++){
                var tile=tiles[i];var delta=tile.b-tile.a;
                var point=tile.a+delta*Mathf.Clamp01(Vector2.Dot(pos-tile.a,delta)/delta.sqrMagnitude);
                order[i]=i;dist[i]=(point-pos).sqrMagnitude;
                streetPages[i]=new Vector4((i%4*256+4)/1024f,(i/4*256+4)/1024f,248/1024f,0);
            }
            System.Array.Sort(dist,order);
            int count=0;
            for(int j=0;j<NearCount;j++){
                int id=order[j];
                if(dist[j]>28*28)break;
                int slot=System.Array.IndexOf(loadedWalls,id);
                if(slot<0){
                    slot=0;
                    while(System.Array.IndexOf(order,loadedWalls[slot],0,NearCount)>=0)slot++;
                    for(int k=0;k<2;k++)StreetPage(dir,4+2*id+k,4+2*slot+k);
                    loadedWalls[slot]=id;count++;
                }
                streetPages[id]=new Vector4(0,0,1,4+2*slot);
            }
            Shader.SetGlobalVectorArray("_StreetPages",streetPages);
            return count;
        }
        internal long StreetPhotoBytes()=>facades?UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(facades):0;
        // Photo slots are empty in a fresh survey. Never allocate over a saved edit.
        internal void StreetSurfaces(string dir,int pairs){
            if(facades||pairs*2>PhotoFacade.Capacity)throw new InvalidDataException("Material slots unavailable");
            for(int i=0;i<pairs*2;i++){
                var map=new Texture2D(2,2,TextureFormat.RGB24,false);
                try{
                    if(!map.LoadImage(File.ReadAllBytes(Path.Combine(dir,$"surface-{i}.png")))||
                       map.width!=PhotoFacade.Size||map.height!=PhotoFacade.Size)
                        throw new InvalidDataException("Invalid material "+i);
                    UploadPhoto(i,map.GetPixels32());
                }finally{Object.Destroy(map);}
            }
            Debug.Log("Street surface pairs "+pairs);
        }
    }

    internal static partial class StreetVision {
        // Published once before city workers start in a fresh QA player.
        internal static volatile System.Collections.Generic.Dictionary<string,int> TrialSlots;
        [System.Serializable]
        internal sealed class Tile {
            public string key;
            public Vector2 a,b;
            public int[] signs;
            public int[] paints;
        }
        internal static Tile[] TrialTiles;
        internal static bool FlatTrial;
        internal static volatile System.Action<string> RecordWall;
    }
    public sealed partial class Mayor {
        [System.Serializable]
        sealed class ParisStreetShot {
            public string key,site;
            public Vector3 eye,aim;
            public float fov;
        }
        [System.Serializable]
        sealed class ParisStreetRoute {
            public ParisStreetShot[] shots;
            public string[] walls;
            public string materials;
            public bool flat;
            public bool timingOnly,stream;
            public StreetVision.Tile[] tiles;
            public StreetVision.WallFit[] fits;
            public bool auditFaces;
        }

        // Replay the projection used to generate the reference photo. A label in
        // the index alone is insufficient -- confirm the mesh worker built it.
        IEnumerator CaptureParisStreets(string dir,RealRegion map){
            var route=JsonUtility.FromJson<ParisStreetRoute>(File.ReadAllText(Path.Combine(dir,"route.json")));
            var shots=route.shots;
            if(StreetVision.TrialSlots!=null){
                double start=Time.realtimeSinceStartupAsDouble;
                if(route.stream)view.StartStreetPages(route.materials);
                else view.StreetSurfaces(route.materials,route.flat?route.walls.Length/2:route.walls.Length);
                Debug.Log($"Trial upload ms={(Time.realtimeSinceStartupAsDouble-start)*1000:F2}");
            }
            bool before=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-noParisStreetVision")>=0;
            var built=new System.Collections.Concurrent.ConcurrentDictionary<string,byte>();
            if(!before&&map.surveyedStreets==null){
                Debug.LogError("Paris street package missing");Application.Quit(1);yield break;
            }
            StreetVision.RecordWall=k=>built.TryAdd(k,1);
            paceFrames=false;
            Application.targetFrameRate=-1;
            QualitySettings.vSyncCount=0;
            var end=new WaitForEndOfFrame();
            int hits=0;
            const int frames=120;
            var times=new double[frames+1];
            var csv=new System.Text.StringBuilder("view,frame,ms\n");
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log($"Paris street FPS {Screen.width}x{Screen.height} GPU={SystemInfo.graphicsDeviceName} MSAA={QualitySettings.antiAliasing} sync={QualitySettings.vSyncCount} cap={Application.targetFrameRate} paced={paceFrames} rate={rate}");
            foreach(var pose in shots){
                if(route.stream){
                    double start=Time.realtimeSinceStartupAsDouble;
                    int loads=view.StreamStreetPages(route.materials,route.tiles,pose.eye);
                    Debug.Log($"Street pages {pose.key} loads={loads} ms={(Time.realtimeSinceStartupAsDouble-start)*1000:F3}");
                }
                clock=pose.key.EndsWith("-night",System.StringComparison.Ordinal)?22.5f:12.4f;
                var q=Quaternion.LookRotation(pose.aim-pose.eye,Vector3.up);
                int ready=0;
                for(int j=0;j<650;j++){
                    focus=goal=pose.aim;distance=goalDistance=(pose.eye-pose.aim).magnitude;
                    tilt=goalTilt=q.eulerAngles.x;angle=goalAngle=q.eulerAngles.y;
                    cam.transform.SetPositionAndRotation(pose.eye,q);
                    cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                    yield return null;
                    if((before||built.ContainsKey(pose.site))&&
                       (!ParisWorld.Outside(pose.eye)||outskirts!=null&&outskirts.Ready(pose.eye)))ready++;
                    if(ready>=96)break;
                }
                if(ready>=96)hits++;
                if(ready>=96&&pose.key.EndsWith("-street",System.StringComparison.Ordinal)){
                    int first=0;
                    for(int i=0;i<=frames;i++){
                        yield return null;
                        cam.transform.SetPositionAndRotation(pose.eye,q);
                        cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                        yield return end;
                        times[i]=Time.realtimeSinceStartupAsDouble;
                        if(i==0)first=Time.frameCount;
                        if(Time.frameCount!=first+i||(cam.transform.position-pose.eye).sqrMagnitude>.0001f||
                           Quaternion.Angle(cam.transform.rotation,q)>.08f||Mathf.Abs(cam.fieldOfView-pose.fov)>.001f||
                           paceFrames||QualitySettings.vSyncCount!=0||Application.targetFrameRate!=-1||rate!=0){
                            Debug.LogError("Paris street frame mismatch "+pose.key);Application.Quit(1);yield break;
                        }
                    }
                    Debug.Log($"Street memory {pose.key} allocated={UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong()} reserved={UnityEngine.Profiling.Profiler.GetTotalReservedMemoryLong()} textures={Texture.currentTextureMemory} array={view.StreetPhotoBytes()}");
                    for(int i=1;i<=frames;i++)
                        csv.Append(pose.key).Append(',').Append(i).Append(',')
                           .Append(((times[i]-times[i-1])*1000).ToString("F6",culture)).Append('\n');
                    yield return null;
                }
                cam.transform.SetPositionAndRotation(pose.eye,q);
                cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                yield return end;
                if(!route.timingOnly){
                    var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    CaptureFrame(frame);frame.Apply();
                    File.WriteAllBytes(Path.Combine(dir,"game-"+pose.key+".png"),frame.EncodeToPNG());
                    Destroy(frame);
                }
                Debug.Log($"Paris street capture {pose.key} {pose.site} {cam.transform.position} {cam.transform.eulerAngles} {cam.fieldOfView} ready={ready} built={built.Count}");
            }
            StreetVision.RecordWall=null;
            if(StreetVision.TrialFaces!=null)
                foreach(var pair in StreetVision.TrialFaces)
                    Debug.Log($"Street geometry {pair.Key} faces={pair.Value} fitted={StreetVision.TrialFits!=null}");
            File.WriteAllText(Path.Combine(dir,"times.csv"),csv.ToString());
            Debug.Log($"Paris street survey finished {hits}/{shots.Length} built={built.Count}");
            Application.Quit();
        }

        [System.Serializable]
        sealed class StreetVisionTrial {
            public string model = null;
            public StreetVision.Site[] sites = null;
        }
        // The comparison runs in a fresh QA process before any region worker starts.
        // Footprints, names, shop signs and cameras always come from the baked survey.
        static void LoadStreetVisionTrialData(string dir){
            var trial=JsonUtility.FromJson<StreetVisionTrial>(File.ReadAllText(Path.Combine(dir,"trial.json")));
            var expected=StreetVision.sites;
            if(trial.sites.Length!=expected.Count)throw new InvalidDataException("Incomplete street trial");
            var seen=new System.Collections.Generic.HashSet<string>();
            foreach(var item in trial.sites){
                if(!seen.Add(item.key)||item.centres.Length!=item.bays||item.bays<1||item.bays>14||
                   item.upper_floors<1||item.upper_floors>8||!(item.eave>item.ground&&item.eave<40))
                    throw new InvalidDataException("Invalid street trial "+item.key);
                StreetVision.Site found=null;
                foreach(var site in expected.Values)if(site.key==item.key){found=site;break;}
                if(found==null)throw new InvalidDataException("Unknown site "+item.key);
                item.startX=found.startX;item.startZ=found.startZ;item.vertices=found.vertices;
                item.edge=found.edge;item.address=found.address;item.places=found.places;
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(item),found);
            }
            trial.sites=new System.Collections.Generic.List<StreetVision.Site>(expected.Values).ToArray();
            File.WriteAllText(Path.Combine(dir,"loaded.json"),JsonUtility.ToJson(trial));
            Debug.Log("StreetVision trial "+trial.model);
        }

        // Sample real frame intervals after streaming has settled. No readbacks,
        // encoding, allocations or file writes inside the measured interval.
        IEnumerator StreetFrameSurvey(string dir,bool capture){
            paceFrames=false;
            Application.targetFrameRate=-1;
            QualitySettings.vSyncCount=0;
            var end=new WaitForEndOfFrame();
            const int frames=120;
            var times=new double[frames+1];
            var csv=new System.Text.StringBuilder("view,frame,ms\n");
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            Debug.Log($"Street FPS {Screen.width}x{Screen.height} GPU={SystemInfo.graphicsDeviceName} MSAA={QualitySettings.antiAliasing} sync={QualitySettings.vSyncCount} cap={Application.targetFrameRate} paced={paceFrames} rate={rate}");
            int measured=0;
            foreach(var pose in StreetVision.views){
                if(!pose.key.EndsWith("-street",System.StringComparison.Ordinal))continue;
                var eye=pose.eye;var aim=pose.aim;
                var q=Quaternion.LookRotation(aim-eye,Vector3.up);
                focus=goal=aim;distance=goalDistance=(eye-aim).magnitude;
                tilt=goalTilt=q.eulerAngles.x;angle=goalAngle=q.eulerAngles.y;
                int warmup=measured==0?240:60;
                int first=0;
                for(int j=-warmup;j<=frames;j++){
                    yield return null;
                    cam.transform.SetPositionAndRotation(eye,q);
                    cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                    yield return end;
                    if(j<0)continue;
                    times[j]=Time.realtimeSinceStartupAsDouble;
                    if(j==0)first=Time.frameCount;
                    if(Time.frameCount!=first+j||(cam.transform.position-eye).sqrMagnitude>.0001f||
                       Quaternion.Angle(cam.transform.rotation,q)>.08f||Mathf.Abs(cam.fieldOfView-pose.fov)>.001f||
                       paceFrames||QualitySettings.vSyncCount!=0||Application.targetFrameRate!=-1||rate!=0){
                        Debug.LogError("Street frame mismatch "+pose.key);Application.Quit(1);yield break;
                    }
                }
                for(int i=1;i<=frames;i++){
                    csv.Append(pose.key).Append(',').Append(i).Append(',')
                       .Append(((times[i]-times[i-1])*1000).ToString("F6",culture)).Append('\n');
                }
                Debug.Log($"Street sample {pose.key} {cam.transform.position} {cam.transform.eulerAngles} {cam.fieldOfView} {frames}");
                measured++;
            }
            File.WriteAllText(Path.Combine(dir,"times.csv"),csv.ToString());
            Debug.Log("Street frame survey finished "+measured);
            if(!capture)Application.Quit();
        }
        IEnumerator StreetVisionFlight(){
            string dir=Path.GetDirectoryName(Application.consoleLogPath);
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-streetVisionTrial")>=0){
                try {LoadStreetVisionTrialData(dir);}
                catch(System.Exception ex){
                    Debug.LogError("StreetVision trial failed "+ex);Application.Quit(1);yield break;
                }
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-streetMaterialPilot")>=0){
                var route=JsonUtility.FromJson<ParisStreetRoute>(File.ReadAllText(Path.Combine(dir,"route.json")));
                if(route.walls==null||route.walls.Length!=16||string.IsNullOrEmpty(route.materials))
                    throw new InvalidDataException("Invalid pilot route");
                var slots=new System.Collections.Generic.Dictionary<string,int>();
                for(int i=0;i<route.walls.Length;i++)slots.Add(route.walls[i],i+1);
                if(route.stream){
                    if(route.tiles.Length!=route.walls.Length)throw new InvalidDataException("Missing wall pages");
                    for(int i=0;i<route.tiles.Length;i++)
                        if(route.tiles[i].key!=route.walls[i])throw new InvalidDataException("Wrong wall order");
                    StreetVision.TrialTiles=route.tiles;
                }
                if(route.auditFaces){
                    StreetVision.TrialFaces=new System.Collections.Concurrent.ConcurrentDictionary<string,int>();
                    if(route.fits!=null&&route.fits.Length>0){
                        if(route.fits.Length!=route.walls.Length)throw new InvalidDataException("Incomplete fits");
                        for(int i=0;i<route.fits.Length;i++)
                            if(route.fits[i].key!=route.walls[i])throw new InvalidDataException("Unmatched fit");
                        StreetVision.TrialFits=route.fits;
                    }
                }
                StreetVision.FlatTrial=route.flat;
                StreetVision.TrialSlots=slots;
            }
            yield return LaunchRegion(5);
            rate=0;cycle=false;clock=12.4f;noticeEnd=0;Close();hideUI=true;
            var map=RealRegion.Current;
            if(map==null||map.world!=5){Debug.LogError("StreetVision load failed");Application.Quit(1);yield break;}
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-parisStreetCapture")>=0){
                yield return CaptureParisStreets(dir,map);
                yield break;
            }
            int pairs=0;
            foreach(var site in StreetVision.sites.Values)pairs=Mathf.Max(pairs,site.surface);
            if(pairs>0){
                try{view.StreetSurfaces(dir,pairs);}
                catch(System.Exception ex){
                    Debug.LogError("StreetVision materials failed "+ex);Application.Quit(1);yield break;
                }
            }
            int count=0,near=0,mid=0,far=0;
            var geo=new Geo();
            foreach(var chunk in map.regions){
                if(chunk==null)continue;
                foreach(var f in chunk){
                    if(f.type!=1||StreetVision.Lookup(f) is not StreetVision.Site site)continue;
                    count++;geo.Clear();geo.low=false;MappedArt.Draw(geo,f,5);near+=geo.ReviewTriangles;
                    if(geo.TopSince(0)<site.eave||geo.TopSince(0)>f.pickBounds.max.y||f.photo!=null){
                        Debug.LogError("StreetVision geometry failed "+site.key);Application.Quit(1);yield break;
                    }
                    geo.Clear();geo.low=true;MappedArt.Draw(geo,f,5);mid+=geo.ReviewTriangles;
                    geo.Clear();MappedArt.Distant(geo,f,5);far+=geo.ReviewTriangles;
                    Debug.Log($"StreetVision site {site.key} {site.address}");
                }
            }
            Debug.Log($"StreetVision sites {count} triangles {near}/{mid}/{far}");
            if(count!=StreetVision.sites.Count||near<=mid||mid<=far){
                Debug.LogError("StreetVision coverage failed");Application.Quit(1);yield break;
            }
            var options=System.Environment.GetCommandLineArgs();
            if(System.Array.IndexOf(options,"-streetFrames")>=0){
                bool capture=System.Array.IndexOf(options,"-streetShots")>=0;
                yield return StreetFrameSurvey(dir,capture);
                if(!capture)yield break;
                yield return null;
            }
            foreach(var pose in StreetVision.views){
                var eye=pose.eye;var aim=pose.aim;
                var q=Quaternion.LookRotation(aim-eye,Vector3.up);
                focus=goal=aim;distance=goalDistance=(eye-aim).magnitude;
                tilt=goalTilt=q.eulerAngles.x;angle=goalAngle=q.eulerAngles.y;
                for(int j=0;j<48;j++){
                    cam.transform.SetPositionAndRotation(eye,q);cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                    yield return null;
                }
                cam.transform.SetPositionAndRotation(eye,q);
                yield return new WaitForEndOfFrame();
                var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(shot);shot.Apply();
                File.WriteAllBytes(Path.Combine(dir,"game-"+pose.key+".png"),shot.EncodeToPNG());
                Destroy(shot);
                Debug.Log($"StreetVision shot {pose.key} {cam.transform.position} {cam.transform.eulerAngles} {cam.fieldOfView}");
            }
            Debug.Log("StreetVision survey finished");Application.Quit();
        }
    }
}
