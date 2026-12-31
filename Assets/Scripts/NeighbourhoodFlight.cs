using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Find a real connected street in the starter with a parallel
        // alternative. Check the same road before, during and after work.
        bool DiversionTrial(){
            var conditions=traffic.Conditions;
            traffic.Signals(FastRouteRevision);
            var route=new List<int>();
            var path=new List<Vector3>();
            var meters=new List<float>();
            var cost=new List<float>();
            var permits=new Dictionary<int,float>();
            int attempts=0;
            for(int id=0;id<Count&&attempts<90;id++){
                if(tiles[id].kind!=Kind.Road||tiles[id].mapped||tiles[id].age>1)continue;
                foreach(int step in new[]{1,N}){
                    int start=id-6*step,end=id+3*step;
                    if(start<0||end>=Count||step==1&&start/N!=end/N)continue;
                    route.Clear();
                    for(int i=start;i<=end;i+=step){
                        if(tiles[i].kind!=Kind.Road||i<end&&!Catalog.CanDrive(tiles[i],tiles[i+step],step==1?1:0))break;
                        route.Add(i);
                    }
                    if(route.Count!=10)continue;
                    path.Clear();meters.Clear();cost.Clear();
                    if(!RoadLeg(path,start,end,true,false,route))continue;
                    var normal=DailyRoads(start,end);
                    if(normal==null||!normal.Contains(id))continue;
                    attempts++;
                    meters.Add(0);cost.Add(0);
                    for(int i=1;i<path.Count;i++){
                        meters.Add(meters[^1]+Vector3.Distance(path[i-1],path[i]));cost.Add(meters[^1]);
                    }
                    var a=path[0];var b=path[^1];float total=cost[^1];
                    var driver=new RoadMotion{live=true,progress=2,pose=new StreetActor{Kind=StreetKind.Driver,Position=a,Id=293}};
                    permits[id]=11;conditions.Works(permits,tiles,10.5f);
                    var alternate=DailyRoads(start,end);
                    bool bypass=alternate!=null&&alternate.Count>0&&!alternate.Contains(id)&&
                        traffic.Divert(driver,path,meters,path.Count-1,cost,true);
                    permits.Clear();conditions.Works(permits,tiles,11.1f);
                    if(!bypass)continue;
                    bool ok=DailyRoads(start,end).Contains(id)&&driver.progress==2&&path[0]==a&&path[^1]==b&&
                        cost[^1]==total&&path.Count==cost.Count&&cost.Count==meters.Count;
                    for(int k=1;k<path.Count;k++)ok&=meters[k]>meters[k-1]&&cost[k]>cost[k-1];
                    Debug.Log($"Road diversion {start} to {end} avoids {id}, distance {total:F0} to {meters[^1]:F0}, reopened {ok}");
                    return ok;
                }
            }
            return false;
        }
        IEnumerator NeighbourhoodFlight(){
            string folder=Path.GetDirectoryName(Application.consoleLogPath);
            var end=new WaitForEndOfFrame();
            int failures=0;
            void Check(bool ok,string msg){
                if(ok)return;
                failures++;Debug.LogError("Neighbourhood failed "+city+" "+msg);
            }
            void Capture(string name){
                var pic=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(pic);
                var rgb=pic.GetRawTextureData<byte>();
                int broken=0;
                for(int i=0;i<rgb.Length;i+=9)
                    if(rgb[i]>229&&rgb[i+1]<40&&rgb[i+2]>228)broken++;
                Check(broken<125,"shader fallback pixels "+broken);
                File.WriteAllBytes(Path.Combine(folder,name+".png"),pic.EncodeToPNG());
                Destroy(pic);
            }
            void Window(string name){
                var frame=streetRoom?.WindowFrame;
                Check(frame&&streetAddress>=0,"missing window floor");
                if(!frame)return;
                var saved=RenderTexture.active;
                var pic=new Texture2D(frame.width,frame.height,TextureFormat.RGBA32,false);
                RenderTexture.active=frame;
                pic.ReadPixels(new Rect(0,0,frame.width,frame.height),0,0);pic.Apply();
                RenderTexture.active=saved;
                var data=pic.GetRawTextureData<Color32>();int pixels=0;
                for(int i=0;i<data.Length;i++)if(data[i].a>100)pixels++;
                File.WriteAllBytes(Path.Combine(folder,name+"Floor.png"),pic.EncodeToPNG());
                Destroy(pic);
                int fronts=0;
                for(int i=0;i<streetViews.Length;i++){
                    string suffix=i==0?"":i==1?"B":"C";
                    var windowInfo=Shader.GetGlobalVector("_InsideBuilding"+suffix);
                    if(windowInfo.x<.5f)continue;
                    fronts++;
                    Check(windowInfo.x==addresses[i]+1&&windowInfo.z>0&&streetViews[i].WindowFrame,"window owner mismatch");
                }
                Debug.Log($"Street room {name} buildings {fronts} lot {streetAddress} storey {streetRoom.WindowLevel} rooms {streetPlan.Rooms.Length} people {streetRoom.WindowGuests} pixels {pixels}");
                Check(pixels>120,"furnished floor is empty");
            }
            foreach(int mapIndex in new[]{-1,0,1,5}){
                if(mapIndex==0)Begin(true,Eastbank());
                else if(mapIndex>0)Begin(true,null,false,mapIndex);
                Close();SetSpeed(0);cycle=false;noticeEnd=0;
                yield return null;
                int home=-1,road=-1,best=int.MaxValue;
                var anchor=mapIndex<0?Pos(55,55):goal;
                for(int i=0;i<Count;i++){
                    if(tiles[i].kind!=Kind.Homes||tiles[i].people<=0||tiles[i].lotParent!=0)continue;
                    int front=sim.Frontage(i);
                    if(front<0||front>=Count||tiles[front].kind!=Kind.Road)continue;
                    int score=(int)(anchor-Pos(i%N,i/N)).sqrMagnitude;
                    if(score<best){home=i;road=front;best=score;}
                }
                Check(home>=0,"no occupied home with access");
                if(home<0)continue;
                Vector3 focusHome=Pos(home%N,home/N);
                Vector3 toward=focusHome-Curves.Center(tiles,road);
                focus=goal=focusHome+Vector3.up*3;
                angle=goalAngle=Atan2(toward.x,toward.z)*Rad2Deg+24;
                tilt=goalTilt=23;distance=goalDistance=42;
                if(mapIndex==5){
                    // Tight Paris blocks have another roof just across the road.
                    // Keep the lens on the street centreline and look along the facade.
                    var lane=Curves.Center(tiles,road);
                    angle=goalAngle=Atan2(toward.x,toward.z)*Rad2Deg+51;
                    tilt=goalTilt=8;distance=goalDistance=17;
                    focus=goal=lane+Vector3.up*7.4f+Quaternion.Euler(tilt,angle,0)*Vector3.forward*distance;
                }
                PlaceCamera();
                string name=mapIndex switch{-1=>"Azure",0=>"Eastbank",1=>"Paris",_=>"SurveyParis"};
                foreach(float h in new[]{8.25f,20.75f}){
                    localTime=clock=h;PlaceCamera();
                    for(int j=0;j<64;j++)yield return end;
                    Check(traffic.SampledHomes>0,"no schedules sampled");
                    Check(traffic.OccupiedHomes<=traffic.SampledHomes,"presence overflow");
                    Debug.Log($"Neighbourhood {name} {h} homes {traffic.OccupiedHomes}/{traffic.SampledHomes} quality {traffic.StreetQuality:F2} actors {traffic.Street.Count}");
                    Capture(name+(h<12?"Day":"Dusk"));
                    Window(name+(h<12?"Day":"Dusk"));
                }
                if(mapIndex!=-1)continue;
                localTime=clock=10.25f;
                Check(DiversionTrial(),"no verified live detour");
                angle=goalAngle=Atan2(toward.x,toward.z)*Rad2Deg+15;
                focus=goal=focusHome+Vector3.up*1.81f;
                distance=goalDistance=17;tilt=goalTilt=4;
                PlaceCamera();for(int k=0;k<20;k++)yield return end;
                Capture("AzureWindows");Window("AzureWindows");
                focus=goal=focusHome+Vector3.up*4.68f;
                distance=goalDistance=18;tilt=goalTilt=6;
                localTime=clock=20.75f;
                PlaceCamera();for(int k=0;k<20;k++)yield return end;
                Capture("AzureRooms");Window("AzureRooms");
                hideUI=true;
                for(int k=0;k<6;k++)yield return end;
                Capture("AzureBalcony");
                hideUI=false;
                var times=new double[120];
                double start=Time.realtimeSinceStartupAsDouble,last=start;
                for(int k=0;k<times.Length;k++){
                    angle=goalAngle=angle-.21f;PlaceCamera();yield return end;
                    double now=Time.realtimeSinceStartupAsDouble;
                    times[k]=(now-last)*1000;last=now;
                }
                System.Array.Sort(times);
                Debug.Log($"Azure street orbit {times.Length/(last-start):F1} fps, p95 {times[113]:F2} ms");
                int oldSky=skyMode;
                skyMode=3;hideUI=true;
                localTime=clock=17.75f;
                focus=goal=Pos(55,55);angle=goalAngle=17;
                tilt=goalTilt=46;distance=goalDistance=132;
                PlaceCamera();for(int k=0;k<40;k++)yield return end;
                // Aim down an occupied carriageway. Keep the lens above
                // the pavement instead of looking through the opposite roof.
                int driver=-1;
                float nearest=float.MaxValue;
                for(int j=0;j<traffic.Street.Count;j++){
                    var car=traffic.Street.Items[j];
                    if(car.Kind!=StreetKind.Driver||car.Bicycle||car.Bay!=0||car.Forward.sqrMagnitude<.5f)continue;
                    float d=(car.Position-focus).sqrMagnitude;
                    if(d>=nearest)continue;
                    nearest=d;driver=j;
                }
                if(driver>=0){
                    var car=traffic.Street.Items[driver];
                    var bearing=car.Forward.normalized;
                    focus=goal=car.Position+Vector3.up*1.18f;
                    angle=goalAngle=Atan2(-bearing.x,-bearing.z)*Rad2Deg+13;
                    tilt=goalTilt=9;distance=goalDistance=16;
                }else{
                    focus=goal=Curves.Center(tiles,road)+Vector3.up*1.7f;
                    tilt=goalTilt=24;distance=goalDistance=25;
                }
                PlaceCamera();
                for(int k=0;k<30;k++)yield return end;
                Capture("AzureShowers");
                bool oldCinema=cinematic,oldQuick=quick;
                int oldDetail=SceneDetail.value;
                cinematic=true;quick=false;
                SceneDetail.value=(oldDetail&1023)|(1<<10)|(2<<12);
                for(int k=0;k<10;k++)yield return end;
                var lens=Shader.GetGlobalVector("_Lens");
                Check(lens.y==1&&lens.z>0&&Shader.GetGlobalFloat("_Cinema")>.5f,"cinematic street focus "+lens);
                Capture("AzureCinematic");
                SceneDetail.value=oldDetail;cinematic=oldCinema;quick=oldQuick;
                yield return end;
                Check(Shader.GetGlobalVector("_Lens").z==SceneDetail.Exposure,"exposure reset");
                Debug.Log($"Street shower strength {Shader.GetGlobalVector("_CityWeather").x} cones {Shader.GetGlobalInt("_TrafficLightCount")}");
                skyMode=oldSky;hideUI=false;
                localTime=clock=10.25f;
                for(int i=0;i<Count;i++){
                    if(tiles[i].kind!=Kind.Road||tiles[i].age>1||Streets.CurbDirection(tiles,i)<0)continue;
                    traffic.MarkResurfaced(i,localTime);
                    focus=goal=Pos(i%N,i/N);distance=goalDistance=29;
                    angle=goalAngle=Streets.CurbDirection(tiles,i)*90+23;PlaceCamera();
                    for(int k=0;k<8;k++)yield return end;
                    Capture("AzureRepair");break;
                }
            }
            Debug.Log("Neighbourhood finished "+failures);
            Application.Quit(failures>0?1:0);
        }
    }
}