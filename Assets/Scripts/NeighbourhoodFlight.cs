using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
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
                }
                if(mapIndex!=-1)continue;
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