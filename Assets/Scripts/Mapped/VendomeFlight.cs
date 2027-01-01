using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        IEnumerator VendomeFlight(){
            Vendome.Baseline=Array.IndexOf(Environment.GetCommandLineArgs(),"-vendomeBefore")>=0;
            bool survey=Array.IndexOf(Environment.GetCommandLineArgs(),"-vendomeSurvey")>=0;
            string label=survey?"game":Vendome.Baseline?"before":"after";
            string dir=Path.GetDirectoryName(Application.consoleLogPath);
            yield return LaunchRegion(5);
            rate=0;cycle=false;clock=14.8f;noticeEnd=0;Close();hideUI=true;
            var map=RealRegion.Current;
            if(map==null||map.world!=5){Debug.LogError("Vendome Paris load failed");Application.Quit(1);yield break;}
            int sites=0,faces=0,bays=0,triangles=0,medium=0,far=0;
            var geo=new Geo();
            foreach(var chunk in map.regions){
                if(chunk==null)continue;
                foreach(var f in chunk){
                    if(f.type!=1||Vendome.Lookup(f) is not Vendome.Site site)continue;
                    sites++;faces+=site.fronts.Length;
                    foreach(var face in site.fronts)bays+=face.bays;
                    geo.Clear();geo.low=false;MappedArt.Draw(geo,f,5);triangles+=geo.ReviewTriangles;
                    if(geo.TopSince(0)<site.eave+3.7f||geo.TopSince(0)>f.pickBounds.max.y){
                        Debug.LogError("Vendome surface or bounds failed "+f.seed);Application.Quit(1);yield break;
                    }
                    geo.Clear();geo.low=true;MappedArt.Draw(geo,f,5);medium+=geo.ReviewTriangles;
                    geo.Clear();MappedArt.Distant(geo,f,5);far+=geo.ReviewTriangles;
                }
            }
            Debug.Log($"Vendome {label} sites {sites} elevations {faces} bays {bays} triangles {triangles}/{medium}/{far}");
            if(!Vendome.Baseline&&(sites!=47+Vendome.SurveySites||faces!=63+Vendome.SurveyFaces||bays!=268+Vendome.SurveyBays||triangles<=medium||medium<=far)){
                Debug.LogError("Vendome coverage failed");Application.Quit(1);yield break;
            }
            IEnumerator CaptureStreet(string key,float x,float z,float tx,float tz,float y,float fov,float hour,float height=1.68f){
                clock=hour;
                var eye=new Vector3(4335+x,height,5030+z);
                var aim=new Vector3(4335+tx,y,5030+tz);
                var q=Quaternion.LookRotation(aim-eye,Vector3.up);
                focus=goal=aim;distance=goalDistance=(eye-aim).magnitude;
                tilt=goalTilt=q.eulerAngles.x;angle=goalAngle=q.eulerAngles.y;
                for(int j=0;j<55;j++){
                    cam.transform.SetPositionAndRotation(eye,q);cam.nearClipPlane=.13f;cam.fieldOfView=fov;
                    yield return null;
                }
                cam.transform.SetPositionAndRotation(eye,q);
                yield return new WaitForEndOfFrame();
                var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(shot);shot.Apply();
                File.WriteAllBytes(Path.Combine(dir,label+"-"+key+".png"),shot.EncodeToPNG());
                Destroy(shot);
                Debug.Log($"Vendome shot {key} {cam.transform.position} {cam.transform.eulerAngles} {cam.fieldOfView} {clock}");
            }
            if(survey){
                yield return Vendome.SurveyFlight(CaptureStreet);
                Debug.Log("Vendome survey finished");Application.Quit();yield break;
            }
            yield return CaptureStreet("square",23,-6,56,-32,8.3f,39,14.8f);
            yield return CaptureStreet("corner",29,19,78,31,8.4f,36,14.3f);
            yield return CaptureStreet("arcades",43,-35,66,-18,6.1f,60,14.7f);
            yield return CaptureStreet("boutiques",42,-23,56,-32,5.1f,53,14.8f);
            yield return CaptureStreet("entry",49.7f,-28.8f,55.8f,-32.75f,3.15f,61,14.8f);
            yield return CaptureStreet("south",4,-41,11,-82,8.4f,39,15.5f);
            yield return CaptureStreet("paix",59,78,65,58,6.1f,58,12.2f);
            yield return CaptureStreet("casanova",107,78,138,61,5.3f,59,14.7f);
            yield return CaptureStreet("market",150,-55,127,-63,6.5f,52,10.3f);
            yield return CaptureStreet("honore",10,-146,-10,-120,5.1f,61,10.2f);
            yield return CaptureStreet("return",35,-64,32,-78,5.25f,61,15.2f);
            yield return CaptureStreet("evening",29,-10,54,-35,7.2f,44,18.25f);
            Debug.Log("Vendome walk finished");Application.Quit();
        }
    }
}
