using UnityEngine;
using System.Collections;
using System.IO;
using System;
using System.Globalization;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool originalPlants;

        // Each invocation starts a fresh game. Only the renderer changes.
        IEnumerator PlantFlight(bool dense){
            rate=1;hideUI=true;clock=11.6f;cycle=false;
            Application.targetFrameRate=-1;
            string dir=Path.Combine(Application.temporaryCachePath,"PlantQA");
            Directory.CreateDirectory(dir);
            bool surfaces=dense && Array.IndexOf(Environment.GetCommandLineArgs(),"-surfaceQA")>=0;
            bool rollout=surfaces && Array.IndexOf(Environment.GetCommandLineArgs(),"-citySurfacesQA")>=0;
            bool baseline=surfaces ? Array.IndexOf(Environment.GetCommandLineArgs(),rollout?"-pilotSurfaces":"-originalSurfaces")>=0 : originalPlants;
            string version=baseline?"Before":"After";
            Debug.Log($"PlantQA {version} {Screen.width}x{Screen.height} vSync={QualitySettings.vSyncCount} {dir}");
            Debug.Log($"PlantQA {city} population={sim.Stats.Population} employed={sim.Stats.Employed} bus={sim.Stats.BusRiders} metro={sim.Stats.MetroRiders} households={sim.Market.Households}");
            if(dense && (city!=DenseName||sim.Stats.Population!=100000||sim.Stats.BusRiders<=0||sim.Stats.MetroRiders<=0)){
                Debug.LogError("Unexpected Eastbank scenario");Application.Quit(1);yield break;
            }
            var plots=rollout
                ? new[]{"Street","Garden","Block","District","City","Facade","Avenue","West","East","Lobby","FastDays"}
                : surfaces
                ? new[]{"Street","Garden","Block","District","City","Facade","Avenue","FastDays"}
                : new[]{"Street","Garden","Block","District","City","FastDays"};
            // Find an apartment front across the street from the camera,
            // well outside the original 96..111 by 72..87 pilot.
            Vector3 lobby=default;
            if(rollout){
                for(int x=86;x<=94;x++){
                    int id=Grid.Index(x,106);
                    var tile=tiles[id];
                    if(tile.kind!=Kind.Homes || tile.level<3 || tile.design==1 || tile.lotParent!=0 ||
                       tile.Area!=1 || Catalog.Mixed(tile) || view.LotFacing(id,tile)!=0)continue;
                    lobby=Grid.Pos(x,106);
                    break;
                }
                if(lobby==default)lobby=Grid.Pos(89,106);
                Debug.Log($"PlantQA Lobby target {lobby}");
            }
            void Shot(int k,float u){
                Vector3 target=dense?Grid.Pos(101,79):Grid.Pos(60,51);
                float orbit=Mathf.Sin(u*Mathf.PI*2);
                if(dense){
                    switch(k){
                        case 0:focus=target+new Vector3(6f,2.8f,1f);angle=33+orbit*13;tilt=6;distance=17;break;
                        case 1:focus=Grid.Pos(102,79)+Vector3.up*3;angle=40+orbit*14;tilt=34;distance=34;break;
                        case 2:focus=Grid.Pos(102,78)+Vector3.up*6;angle=-29+orbit*17;tilt=46;distance=112;break;
                        case 3:focus=Grid.Pos(101,80)+Vector3.up*14;angle=-25+orbit*18;tilt=39;distance=475;break;
                        case 4:focus=Grid.Pos(115,91);angle=16+orbit*16;tilt=56;distance=2350;break;
                        case 5 when surfaces:focus=Grid.Pos(100,81)+new Vector3(3,4,-4);angle=-38+orbit*11;tilt=3;distance=18;break;
                        case 6:focus=Grid.Pos(99,80)+new Vector3(0,1.3f,2);angle=-76+orbit*9;tilt=9;distance=18;break;
                        case 7 when rollout:focus=Grid.Pos(88,110)+new Vector3(0,1.5f,1);angle=-76+orbit*9;tilt=8;distance=18;break;
                        case 8 when rollout:focus=Grid.Pos(126,90)+new Vector3(0,1.6f,1);angle=76+orbit*9;tilt=8;distance=18;break;
                        case 9 when rollout:focus=lobby+new Vector3(0,3,-5);angle=21+orbit*13;tilt=2;distance=13;break;
                        default:focus=Grid.Pos(101,80)+Vector3.up*14;angle=-25+orbit*18;tilt=39;distance=475;break;
                    }
                }else switch(k){
                    case 0:focus=target+new Vector3(-3.8f,2.64f,-6.9f);angle=-28+orbit*16;tilt=8;distance=13;break;
                    case 1:focus=target+Vector3.up*3;angle=-16+orbit*26;tilt=32;distance=37;break;
                    case 2:focus=Grid.Pos(59,52)+Vector3.up*4;angle=22+orbit*23;tilt=42;distance=102;break;
                    case 3:focus=Grid.Pos(60,52)+Vector3.up*5;angle=12+orbit*18;tilt=44;distance=202;break;
                    case 4:focus=Grid.Pos(63,60);angle=16+orbit*16;tilt=52;distance=1260;break;
                    default:focus=Grid.Pos(60,52);angle=12+orbit*18;tilt=44;distance=310;break;
                }
                var r=Quaternion.Euler(tilt,angle,0);
                cam.transform.SetPositionAndRotation(focus-r*Vector3.forward*distance,r);
                cam.nearClipPlane=Mathf.Clamp(distance*.0055f,.17f,4);
            }
            const int frames=360;
            var ms=new double[frames];
            for(int k=0;k<plots.Length;k++){
                Shot(k,0);view.Rebuild(true);
                for(int i=0;i<90;i++)yield return null;
                yield return new WaitForEndOfFrame();
                var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,Screen.width,Screen.height),0,0);image.Apply();
                File.WriteAllBytes(Path.Combine(dir,plots[k]+version+".png"),image.EncodeToPNG());
                Destroy(image);
                for(int i=0;i<45;i++)yield return null;
                fastDays=plots[k]=="FastDays";
                int day=wallet.Day;
                double start=cityHours;
                int actors=0;
                double t=Time.realtimeSinceStartupAsDouble;
                for(int i=0;i<frames;i++){
                    Shot(k,i/(float)frames);yield return null;
                    actors=Math.Max(actors,traffic.Street.Count);
                    double now=Time.realtimeSinceStartupAsDouble;
                    ms[i]=(now-t)*1000;t=now;
                }
                double elapsed=(wallet.Day-day)*24+cityHours-start;
                File.WriteAllLines(Path.Combine(dir,plots[k]+version+".txt"),
                    Array.ConvertAll(ms,x=>x.ToString("F5",CultureInfo.InvariantCulture)));
                double total=0;foreach(double f in ms)total+=f;
                Debug.Log($"PlantQA {plots[k]} {version} fps={frames*1000/total:F2} simSeconds={elapsed*3600:F2} days={wallet.Day-day} population={sim.Stats.Population} peakActors={actors} {view.PlantStats()}");
                if(Pace!=1||(dense&&!fastDays&&sim.Stats.Population!=100000)||elapsed<=0||fastDays&&wallet.Day==day){
                    Debug.LogError("PlantQA simulation did not advance");Application.Quit(1);yield break;
                }
            }
            Debug.Log("PlantQA finished "+version);
            Application.Quit();
        }
    }
}
