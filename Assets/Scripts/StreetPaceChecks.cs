using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Haven
{
    public sealed partial class Transit
    {
        // Exercise both sides of the adaptive detail thresholds without
        // changing simulation time or stalling the player.
        internal void PaceFrameCost(float seconds)=>frameCost=seconds;
    }

    public sealed partial class Mayor
    {
        bool paceTest;
        const float TestStep=1f/30;

        // Household moves can leave an individual rush-hour minute without a
        // resident behind the wheel. Sample the morning until both modes are
        // present. Keep through traffic out of the resident speed measurements.
        IEnumerator MixedCommute(){
            var end=new WaitForEndOfFrame();
            var index=traffic.Street;
            for(int sample=0;sample<31;sample++){
                if(sample>0){
                    localTime=7.92f+(sample%2==1?1:-1)*((sample+1)/2)*.05f;
                    for(int j=0;j<4;j++)yield return end;
                }
                for(int i=0;i<index.Count;i++){
                    var a=index.Items[i];
                    if(a.Id<=0||a.Kind!=StreetKind.Driver||a.Speed<=.1f)continue;
                    for(int k=0;k<index.Count;k++){
                        var b=index.Items[k];
                        if(b.Id>0&&b.Kind==StreetKind.Walker&&!b.Bicycle&&b.Speed>.1f&&
                           (a.Position-b.Position).sqrMagnitude<55*55){
                            Debug.Log($"Mixed commute {city} {localTime:F2} driver {a.Id} walker {b.Id}");
                            yield break;
                        }
                    }
                }
            }
            Debug.LogError($"Mixed commute failed in {city}");
        }

        // Measure displacement of the actual submitted meshes. The fixed
        // step also allows optional frames to play back at exactly 30 fps.
        IEnumerator StreetPaceFlight()
        {
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-flowQA")>=0){
                yield return FlowFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-junctionQA")>=0){
                yield return SignalFlight();yield break;
            }
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            bool movie=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordStreet")>=0;
            if(movie)Directory.CreateDirectory(dir+"Frames");
            var end=new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            void Check(bool ok,string message){if(!ok)Debug.LogError("Pace failed "+city+" "+message);}
            int parisWalks=0;
            for(int scenario=0;scenario<3;scenario++){
                if(scenario==1)Begin(true,null,false,5);
                localTime=7.92f;
                rate=0;noticeEnd=0;angle=-24;tilt=48;distance=300;
                if(scenario==0)focus=Grid.Pos(55,55);
                else {focus=scenario==1?new Vector3(1793,0,4207):new Vector3(1553,0,4309);distance=410;}
                PlaceCamera();
                for(int j=0;j<55;j++)yield return end;
                if(scenario==0)yield return MixedCommute();
                else{
                    // Select a real moving commuter in this morning's roster.
                    // A fixed Paris block need not have a driver or walker.
                    var needed=scenario==1?StreetKind.Walker:StreetKind.Driver;
                    for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                        if(c.UsesTransit||c.Commute<3||c.StartMinute<420||c.StartMinute>630||
                            c.MotorTrip!=(scenario==2))continue;
                        float time=(c.StartMinute-.55f*c.Outbound)/60f;
                        if(!traffic.AtTime(c,time,FastRouteRevision,out var a)||a.Kind!=needed||
                            a.Bicycle||a.AtEntrance||a.Parking!=ParkingPhase.None||a.Speed<=.1f)continue;
                        localTime=time;focus=a.Position;distance=118;PlaceCamera();
                        for(int j=0;j<5;j++)yield return end;
                        break;
                    }
                }
                var index=traffic.Street;
                var center=focus;
                int best=-1;
                bool Mobile(StreetActor a)=>a.Id>0&&a.Speed>.004f && (a.Kind==StreetKind.Walker||a.Kind==StreetKind.Driver);
                for(int i=0;i<index.Count;i++){
                    var a=index.Items[i];if(!Mobile(a))continue;
                    int drivers=0,walkers=0;
                    for(int k=0;k<index.Count;k++){
                        var b=index.Items[k];
                        if(!Mobile(b)||(b.Position-a.Position).sqrMagnitude>(scenario==0?55*55:33*33))continue;
                        if(b.Person)walkers++;else drivers++;
                    }
                    int score=3*Mathf.Min(walkers,drivers)+Mathf.Min(6,drivers)+Mathf.Min(8,walkers);
                    if(scenario==0&&drivers>0&&walkers>0)score+=100;
                    // Choose a pedestrian for the walking fixture. Bicycles
                    // use the same street kind and have a separate speed test.
                    if(scenario==1&&a.Kind==StreetKind.Walker&&!a.Bicycle&&a.Id>0)score+=100;
                    if(score>best){center=a.Position;best=score;}
                }
                focus=scenario==0||scenario==1&&best>=100?center:focus;distance=115;tilt=46;
                // Keep the mixed-traffic center selected above as households and routes change.
                if(scenario==0){distance=119;tilt=42;angle=-29;}
                PlaceCamera();
                for(int j=0;j<15;j++)yield return end;
                Debug.Log($"Pace {city} center {center} score {best} actors {index.Count} target {StreetClock}");
                streetSeconds=0;SetSpeed(1);
                var last=new Dictionary<int,StreetActor>();
                var walk=new List<float>();var cycleSpeeds=new List<float>();var drive=new List<float>();
                var seen=new Dictionary<int,(int frame,StreetActor actor)>();
                int gaps=0,passing=0,jumps=0,steps=0;
                float longest=0;
                var start=cityHours;
                for(int frame=0;frame<180;frame++){
                    if(!movie&&scenario==0&&frame%15==0)
                        traffic.PaceFrameCost(frame%30==0?.016f:.042f);
                    yield return end;
                    // Look for holes in the actual submitted instances. Ignore
                    // screen edges, mode changes and legitimate indoor handoffs.
                    for(int i=0;i<index.Count;i++){
                        var a=index.Items[i];
                        if(a.Kind!=StreetKind.Driver && a.Kind!=StreetKind.Walker)continue;
                        if(a.Id==0 || a.Parking!=ParkingPhase.None || a.AtEntrance)continue;
                        var uv=cam.WorldToViewportPoint(a.Center);
                        if(uv.z<=0 || uv.x<.1f || uv.x>.9f || uv.y<.1f || uv.y>.9f){seen.Remove(a.Id);continue;}
                        if(seen.TryGetValue(a.Id,out var prior) && prior.actor.Kind==a.Kind &&
                           prior.actor.Phase==a.Phase && prior.frame+1<frame &&
                           (prior.actor.Position-a.Position).sqrMagnitude<16*16)gaps++;
                        // Six-frame averages can hide a one-frame jump and return.
                        if(a.Kind==StreetKind.Walker&&!a.Bicycle&&prior.frame==frame-1&&
                           prior.actor.Kind==a.Kind&&!prior.actor.Bicycle&&prior.actor.Phase==a.Phase){
                            float step=Vector3.Distance(prior.actor.Position,a.Position);
                            longest=Mathf.Max(longest,step);steps++;
                            if(step>.5f&&++jumps<=5)
                                Debug.Log($"Pace jump {a.Id} {prior.actor.Activity} to {a.Activity} {step:F2}m frame {frame}");
                        }
                        seen[a.Id]=(frame,a);
                        for(int k=0;k<i;k++){
                            var b=index.Items[k];
                            if(a.Kind==b.Kind && (a.Position-b.Position).sqrMagnitude<(a.Person?.78f*.78f:5.35f*5.35f))passing++;
                        }
                    }
                    if(frame%6==0){
                        for(int i=0;i<index.Count;i++){
                            var a=index.Items[i];
                            if(!Mobile(a)||a.Id<=0)continue;
                            if(last.TryGetValue(a.Id,out var b)&&a.Kind==b.Kind&&a.Parking==b.Parking&&a.Phase==b.Phase){
                                float speed=Vector3.Distance(a.Position,b.Position)/(6*TestStep);
                                if(speed>.01f)(a.Bicycle?cycleSpeeds:a.Person?walk:drive).Add(speed);
                                if(a.Person&&!a.Bicycle&&speed>2.3f&&frame%36==0)
                                    Debug.Log($"Fast walker {a.Id}, phase {a.Phase}, network {a.Network}, speed {speed:F2}");
                            }
                        }
                        last.Clear();
                        for(int i=0;i<index.Count;i++)if(Mobile(index.Items[i]))last[index.Items[i].Id]=index.Items[i];
                    }
                    bool video=movie&&scenario==0;
                    if(frame==45||video){
                        CaptureFrame(image);
                        if(frame==45)File.WriteAllBytes(dir+(scenario==0?"StreetPace":scenario==1?"StreetParis":"ParisDrive")+".png",image.EncodeToPNG());
                        if(video)File.WriteAllBytes(dir+"Frames/"+frame.ToString("D4")+".jpg",image.EncodeToJPG(93));
                    }
                }
                Debug.Log($"Pace {city} tracked {seen.Count} actors, {passing} close passes by frame, {gaps} visibility gaps");
                Debug.Log($"Pace {city} pedestrian steps {steps}, longest {longest:F3}m, {jumps} jumps");
                Check(jumps==0,"pedestrian jumped more than half a metre in one frame");
                Check(gaps==0,"street actors disappeared and returned");
                Check(NearStreet&&System.Math.Abs((cityHours-start)*600-StreetClock)<.001,"street clock at 1x");
                void Stats(List<float> speeds,string mode,float limit){
                    speeds.Sort();int n=speeds.Count;
                    if(n==0){Debug.Log("Pace no samples for "+mode);return;}
                    Debug.Log($"Pace {city} {mode} m/s n={n} median={speeds[n/2]:F2} p90={speeds[n*9/10]:F2} max={speeds[n-1]:F2} scale={(cityHours-start)*600:F2}");
                    Check(speeds[n*9/10]<limit,mode+" speed");
                }
                if(cycleSpeeds.Count>0)Stats(cycleSpeeds,"cycle",10);
                Stats(walk,"walk",2.3f);Stats(drive,"drive",12);
                if(scenario>0)parisWalks+=walk.Count;
                if(scenario==2)Check(parisWalks>0,"missing pedestrian sample across both mapped scenes");
                Check(scenario==0?walk.Count>0&&drive.Count>0:scenario==1?walk.Count+cycleSpeeds.Count>0:drive.Count>0,"missing trips");
                SetSpeed(0);double paused=cityHours;
                for(int j=0;j<5;j++)yield return end;
                Check(cityHours==paused,"pause");
                for(int i=0;i<index.Count;i++){
                    var a=index.Items[i];if(!Mobile(a)||a.Id<=0)continue;
                    Meet(a);SetSpeed(1);
                    for(int j=0;j<20;j++)yield return end;
                    Check(StreetTime&&streetSeconds>0,"selected");
                    Close();break;
                }
                if(scenario==0){
                    bool checkedWait=false;
                    for(int i=0;i<800 && sim.TryScheduled(i,out var c,out _);i++){
                        if(!traffic.AtTime(c,localTime,FastRouteRevision,out var held)||!held.AtEntrance ||
                           held.ResumeMinute<=localTime*60+.05f)continue;
                        Meet(held);SetSpeed(0);
                        yield return end;
                        yield return Press(W-280,648);
                        Check(localTime*60>=held.ResumeMinute && rate==1,"skip wait");
                        checkedWait=true;Close();break;
                    }
                    Check(checkedWait,"entrance fixture");
                }
                SetSpeed(1);distance=395;
                Check(PlaybackSeconds(TestStep)==60,"city clock");
                distance=90;fastDays=true;
                Check(PlaybackSeconds(TestStep)==86400,"fast days");fastDays=false;
            }
            Destroy(image);Debug.Log("Pace finished");Application.Quit();
        }
    }
}
