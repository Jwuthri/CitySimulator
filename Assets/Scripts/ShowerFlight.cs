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
        // Exercise the same weather selector, camera and draw call used in play.
        IEnumerator ShowerFlight(){
            int failures=0;
            Debug.Log($"Winter source checks {WinterChecks.Run()}");
            void Check(bool ok,string what){
                if(!ok){failures++;Debug.LogError("Weather check failed "+what);}
            }
            Check(ShowerMotion.Count(0,true,20,1)==0&&ShowerMotion.Count(1,true,340,1)==0,"dry and distant");
            Check(ShowerMotion.Count(1,true,15,1)==6800&&ShowerMotion.Count(.5f,true,15,1)==3400&&
                ShowerMotion.Count(1,false,15,1)==2652&&ShowerMotion.Count(1,true,15,.5f)<5000,"budgets");
            var motion=new ShowerMotion();
            motion.Advance(3599.95,true,new Vector2(5,-2));
            motion.Advance(3600.05,true,new Vector2(5,-2));
            Check(Abs(motion.Travel.x-.38f)<.001f&&Abs(motion.Travel.w-35.942f)<.001f,"hour wrap");
            var paused=motion.Travel;
            motion.Advance(3600.05,true,new Vector2(-6,3));
            Check(paused==motion.Travel,"stationary replay");
            var shader=Resources.Load<Shader>("Showers");
            Check(shader&&shader.isSupported,"shader support");
            var end=new WaitForEndOfFrame();
            foreach(bool paris in new[]{false,true}){
                if(paris)Begin(true,null,false,1);
                Close();SetSpeed(0);cycle=false;hideUI=true;quick=false;cinematic=true;
                yield return null;
                var center=paris?goal:Pos(55,55);
                int home=-1,road=-1;
                float best=float.MaxValue;
                for(int i=0;i<Count;i++){
                    if(tiles[i].kind!=Kind.Homes||tiles[i].people==0||tiles[i].lotParent!=0)continue;
                    int j=sim.Frontage(i);
                    if(j<0||tiles[j].kind!=Kind.Road)continue;
                    float d=(Pos(i%N,i/N)-center).sqrMagnitude;
                    if(d<best){home=i;road=j;best=d;}
                }
                if(home<0){Check(false,"street location "+city);continue;}
                Vector3 street=Curves.Center(tiles,road);
                var towards=Pos(home%N,home/N)-street;
                focus=goal=street+towards*.31f+Vector3.up*1.9f;
                angle=goalAngle=Atan2(towards.x,towards.z)*Rad2Deg+38;
                tilt=goalTilt=11;distance=goalDistance=16;
                foreach(int mode in new[]{1,5,3}){
                    skyMode=mode;localTime=clock=12.5f;PlaceCamera();
                    for(int i=0;i<60;i++)yield return end;
                    int visible=view.WeatherParticles;
                    Check(mode==1?visible==0:visible>0&&visible<=ShowerMotion.Limit,"draw budget "+city+" "+mode);
                    Check((Shader.GetGlobalVector("_Season").z>.99f)==(mode==5),"phase "+city);
                    var frames=new float[120];
                    double start=Time.realtimeSinceStartupAsDouble,last=start;
                    for(int i=0;i<frames.Length;i++){
                        yield return end;
                        double now=Time.realtimeSinceStartupAsDouble;
                        frames[i]=(float)((now-last)*1000);last=now;
                    }
                    Array.Sort(frames);
                    string name=(paris?"Paris":"Azure")+Skies[mode];
                    Debug.Log($"Weather {name} count {visible}, {frames.Length/(last-start):F1} FPS, p95 {frames[113]:F2} ms");
                    var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                    CaptureFrame(image);
                    var data=image.GetRawTextureData<byte>();
                    int invalid=0;
                    for(int k=0;k<data.Length;k+=3)if(data[k]>232&&data[k+1]<30&&data[k+2]>230)invalid++;
                    Check(invalid<100,"magenta pixels "+name);
                    File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(Application.consoleLogPath),name+".png"),image.EncodeToPNG());
                    Destroy(image);
                }
            }
            Debug.Log($"Weather finished {failures} failures");
            Application.Quit(failures==0?0:1);
        }
    }
}
