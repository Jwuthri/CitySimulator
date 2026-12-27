using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class BusNetwork
    {
        // Exercise actual passenger service, including runs which wrap stop 0.
        internal bool CheckTraffic(out int key,out float at,out float leave,out Vector3 center)
        {
            key=-1;at=leave=0;center=default;
            float best=-1;
            int red=0,queued=0,errors=0,calls=0;
            for(int i=0;i<LineCount;i++){
                var line=Lines[i];
                if(!line.Active)continue;
                var plan=trafficPlans[i];
                var table=line.pattern;
                int stride=plan.gates.Count;
                for(int row=0;row<table.runCount;row++){
                    int run=row+table.firstRun;
                    int v=(line.Fleet-run%line.Fleet)%line.Fleet;
                    for(int j=0;j<stride-1;j++){
                        var g=plan.gates[j];var p=plan.times[row*stride+j];
                        if(p.at<0 || p.at>=1440)continue;
                        if(g.stop>=0){
                            calls++;
                            var coach=PoseAt(line,table,v,table.Arrival(run,g.stop)+.001f);
                            if(coach.stop!=g.stop)errors++;
                        }
                        if(p.hold==TrafficHold.Queue){
                            queued++;
                            var q=PoseAt(line,table,v,(p.at+p.leave)*.5f);
                            if(q.speed!=0||q.hold!=TrafficHold.Queue)errors++;
                        }
                        if(g.arm<0)continue;
                        var arm=Signals.Arms[g.arm];
                        if(arm.Light(p.leave*60)!=Lamp.Green)errors++;
                        if(p.hold!=TrafficHold.Signal || p.leave-p.at<.10f)continue;
                        var bus=PoseAt(line,table,v,p.leave-.07f);
                        red++;
                        if(arm.Light(p.leave*60-4.2f)!=Lamp.Red || bus.hold!=TrafficHold.Signal || bus.speed!=0)errors++;
                        if(p.at<430||p.at>560)continue;
                        float score=Min(17,(p.leave-p.at)*60)+sim.Congestion(g.tile,p.at)*.16f+
                            Min(8,plan.gates[j+1].cost-g.cost)*.5f-Abs(490-p.at)*.06f;
                        if(score<=best)continue;
                        best=score;key=i*MaxFleet+v;at=p.at;leave=p.leave;center=arm.center;
                    }
                }
            }
            Debug.Log($"Flow calls {calls} red holds {red} queue holds {queued} errors {errors}");
            return key>=0 && calls>0 && errors==0 && queued>0;
        }
    }

    public sealed partial class Mayor
    {
        IEnumerator FlowFlight(){
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            bool movie=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordStreet")>=0;
            if(movie)Directory.CreateDirectory(dir+"FlowFrames");
            var end=new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            void SaveFrame(string name,bool frame=false){
                image.ReadPixels(new Rect(0,0,image.width,image.height),0,0,false);
                File.WriteAllBytes(dir+name+(frame?".jpg":".png"),frame?image.EncodeToJPG(93):image.EncodeToPNG());
            }
            void Check(bool ok,string what){if(!ok)Debug.LogError("Flow failed "+what);}
            rate=0;noticeEnd=0;localTime=8.5f;distance=1320;tilt=62;angle=-15;
            focus=Grid.Pos(55,55);PlaceCamera();
            layer=Layer.Traffic;RefreshMap();
            for(int j=0;j<65;j++)yield return end;
            int high=0,night=0,peak=0,evening=0;
            foreach(int tile in trafficRoads){
                int level=sim.Congestion(tile,510);
                high=Max(level,high);peak+=level;night+=sim.Congestion(tile,155);evening+=sim.Congestion(tile,1050);
            }
            Debug.Log($"Flow roads {trafficRoads.Count} heavy {slowRoads} peak {high} morning {peak} evening {evening} night {night}");
            Check(peak>night*2 && evening>night*2 && slowRoads>0,"rush hour");
            SaveFrame("RushHour");
            Check(buses.CheckTraffic(out int key,out float at,out float leave,out var center),"service");
            if(key<0){Application.Quit(1);yield break;}
            layer=Layer.Natural;RefreshMap();localTime=(leave-.07f)/60;
            yield return end;
            int line=key/BusNetwork.MaxFleet,vehicle=key%BusNetwork.MaxFleet;
            var route=buses.Lines[line];
            var stopped=route.poses[vehicle];
            Check(stopped.hold==TrafficHold.Signal && stopped.speed==0,"offscreen stop");
            focus=Vector3.Lerp(stopped.position,center,.44f);
            distance=71;tilt=46;angle=Atan2(stopped.forward.x,stopped.forward.z)*Rad2Deg-36;
            PlaceCamera();
            for(int j=0;j<35;j++)yield return end;
            Check(Vector3.Distance(route.poses[vehicle].position,stopped.position)<.01f,"zoom jump");
            Debug.Log($"Flow bus {key} stopped at {stopped.position} from {at:F3} to {leave:F3} delay {stopped.delay:F1}");
            var index=traffic.Street;
            void Inspect(){
                for(int i=0;i<index.Count;i++){
                    var a=index.Items[i];
                    if(a.Kind==StreetKind.Bus && a.Key==key){Meet(a);return;}
                }
                Check(false,"missing bus");
            }
            Inspect();yield return end;yield return end;
            SaveFrame("BusQueue");
            Close();localTime=(at-9f/60)/60;
            for(int j=0;j<10;j++)yield return end;
            SetSpeed(1);
            bool seen=false,released=false;
            for(int j=0;j<780;j++){
                yield return end;
                var pose=route.poses[vehicle];
                float now=localTime*60;
                if(now>at+.01f && now<leave-.01f){
                    seen=true;
                    Check(pose.speed==0 && Vector3.Distance(pose.position,stopped.position)<.02f,"crept past red");
                }
                if(now>leave && pose.speed>.1f)released=true;
                if(movie)SaveFrame("FlowFrames/"+j.ToString("D4"),true);
                else if(released)break;
            }
            Check(seen&&released,"approach and restart");
            Debug.Log("Flow finished");
            Destroy(image);Application.Quit();
        }
    }
}
