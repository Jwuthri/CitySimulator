using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven {
    public sealed partial class Mayor {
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
