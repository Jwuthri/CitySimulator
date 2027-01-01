using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven {
    public sealed partial class HarborView {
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
        }

        // Replay the projection used to generate the reference photo. A label in
        // the index alone is insufficient -- confirm the mesh worker built it.
        IEnumerator CaptureParisStreets(string dir,RealRegion map){
            var shots=JsonUtility.FromJson<ParisStreetRoute>(File.ReadAllText(Path.Combine(dir,"route.json"))).shots;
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
                    for(int i=1;i<=frames;i++)
                        csv.Append(pose.key).Append(',').Append(i).Append(',')
                           .Append(((times[i]-times[i-1])*1000).ToString("F6",culture)).Append('\n');
                    yield return null;
                }
                cam.transform.SetPositionAndRotation(pose.eye,q);
                cam.nearClipPlane=.11f;cam.fieldOfView=pose.fov;
                yield return end;
                var frame=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(frame);frame.Apply();
                File.WriteAllBytes(Path.Combine(dir,"game-"+pose.key+".png"),frame.EncodeToPNG());
                Destroy(frame);
                Debug.Log($"Paris street capture {pose.key} {pose.site} {cam.transform.position} {cam.transform.eulerAngles} {cam.fieldOfView} ready={ready} built={built.Count}");
            }
            StreetVision.RecordWall=null;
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
