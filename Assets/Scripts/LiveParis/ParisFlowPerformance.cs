using System;
using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool testingUtilityFrames;
        // -liveParisQA -parisGameQA -parisFlowPerf. Use the actual player,
        // overlay, animation and hover readout, with a repeatable camera path.
        IEnumerator ParisFlowPerformance(ParisUtilities model){
            testingUtilityFrames=true;
            paceFrames=false;Application.targetFrameRate=-1;QualitySettings.vSyncCount=0;
            SetSpeed(0);motion=true;
            Debug.Log($"Paris perf {Screen.width}x{Screen.height} · {SystemInfo.graphicsDeviceName} · uncapped · paused");
            var directory=Path.GetDirectoryName(Application.consoleLogPath);
            bool failed=false;
            const int frames=180;
            var ms=new double[frames];
            var csv=new System.Text.StringBuilder("mode,shot,frame,ms,segments\n");
            var center=ParisGeo.Centre;
            foreach(string mode in new[]{"Power","Water","Both"}){
                if(mode=="Both")ParisConduits();
                else ParisGameLayer(mode=="Power"?Layer.Power:Layer.Water);
                foreach(string shot in new[]{"max","overview","zoom","street"}){
                    float range=shot=="max"?14000:shot=="street"?225:7520;
                    LiveLook(center,range,0,80);
                    for(int i=0;i<60;i++)yield return null;
                    if(!ParisNetworks||model.Count==0)failed=true;
                    double last=Time.realtimeSinceStartupAsDouble,total=0;
                    int slow=0;
                    var counts=new int[frames];
                    for(int i=0;i<frames;i++){
                        if(shot=="zoom"){
                            float t=2*PI*i/frames;
                            LiveLook(center+new Vector3(950*Sin(t),0,600*Sin(2*t)),
                                225*Pow(14000/225f,.5f+.5f*Cos(t)),24*Sin(t),76);
                        }
                        yield return null;
                        double now=Time.realtimeSinceStartupAsDouble;
                        ms[i]=1000*(now-last);last=now;
                        counts[i]=model.Count;
                        total+=ms[i];if(ms[i]>1000.0/60)slow++;
                    }
                    for(int i=0;i<frames;i++)csv.AppendLine(FormattableString.Invariant($"{mode},{shot},{i},{ms[i]:F4},{counts[i]}"));
                    Array.Sort(ms);
                    Debug.Log(FormattableString.Invariant($"Paris perf {mode} {shot} n={model.Count} fps={1000*frames/total:F1} p50={ms[frames/2]:F2} p95={ms[frames*95/100-1]:F2} max={ms[frames-1]:F2} over16={slow}"));
                    if(shot!="zoom")yield return LiveShot(mode+"-"+shot);
                }
            }
            File.WriteAllText(Path.Combine(directory,"frames.csv"),csv.ToString());
            Debug.Log("Paris perf finished "+(failed?"failed":"passed"));
            Application.Quit(failed?1:0);
        }
    }
}
