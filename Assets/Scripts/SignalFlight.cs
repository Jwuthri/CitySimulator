using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A controlled road test exercises the very same signal, spatial
        // index and continuous lane integration as normal city drivers.
        static void TestRightOfWay(JunctionNetwork network,SignalArm arm){
            void Check(bool ok,string why){if(!ok)Debug.LogError("Traffic failed "+why);}
            var p=arm.center+MappedStreets.Right(arm.approach)*1.74f;
            var path=new List<Vector3>{p-arm.approach*48,p+arm.approach*36};
            var meters=new List<float>{0,84};
            var lane=new TrafficProximity();
            RoadMotion Car(int i,float at){
                var d=new RoadMotion();
                var a=new StreetActor{Kind=StreetKind.Driver,Id=i,Model=2,Speed=3.6f,Position=path[0]+arm.approach*at,Forward=arm.approach};
                d.Start(network,path,meters,a,at);
                return d;
            }
            var front=Car(31,28);var rear=Car(32,17);
            float red=0;
            while(red<33&&!(arm.Light(red)==Lamp.Red&&arm.Light(red+14)==Lamp.Red))red+=.1f;
            Check(red<33,"signal cycle");
            float line=48-arm.stop-RoadMotion.Nose(front.pose);
            const float dt=1f/30;
            void Pair(float seconds){
                lane.Clear();lane.Add(front.pose,front.speed);lane.Add(rear.pose,rear.speed);
                front.Advance(network,lane,path,meters,dt,seconds,3.6f,84);
                rear.Advance(network,lane,path,meters,dt,seconds,3.6f,84);
            }
            float minimum=100;
            for(int k=0;k<420;k++){
                Pair(red+k*dt);
                minimum=Mathf.Min(minimum,front.progress-rear.progress);
            }
            Check(front.pose.Hold==TrafficHold.Signal && front.speed<.1f && Mathf.Abs(front.progress-line)<.16f,"red bar "+front.progress+" expected "+line);
            Check(rear.pose.Hold==TrafficHold.Queue && rear.speed<.1f && minimum>=5.9f,"queue clearance "+minimum);
            float green=red+14;
            while(green<red+33&&arm.Light(green)!=Lamp.Green)green+=.01f;
            float prior=front.progress;
            for(int i=0;i<320;i++)Pair(green+i*dt);
            Check(front.progress>prior+15 && rear.progress>prior+4,"restart");
            var car=Car(201,28);
            var walker=new StreetActor{Kind=StreetKind.Walker,Id=99,Forward=MappedStreets.Right(arm.approach)};
            var cross=p-arm.approach*6.3f;
            float closest=100;
            bool stopped=false;
            for(int i=0;i<345;i++){
                walker.Position=cross+walker.Forward*(i*dt*.86f-3.7f);
                lane.Clear();lane.Add(walker,.86f);
                car.Advance(network,lane,path,meters,dt,green+i*dt,3.6f,84);
                closest=Mathf.Min(closest,(car.pose.Position-walker.Position).magnitude);
                stopped|=car.pose.Hold==TrafficHold.Crossing&&car.speed<.1f;
            }
            Check(stopped&&closest>3.5f&&car.progress>45,"yield and resume "+closest+" "+car.progress);
            car=Car(301,28);
            walker.Forward=arm.approach;
            walker.Position=cross+MappedStreets.Right(arm.approach)*3.5f;
            lane.Clear();lane.Add(walker,.8f);
            var free=lane.Ahead(car.pose,3.6f,path,meters,28,20);
            Check(float.IsPositiveInfinity(free.gap),"parallel sidewalk");
            Debug.Log($"Traffic red stop, restart, minimum queue spacing {minimum:F2}m, pedestrian clearance {closest:F2}m");
        }

        // The starter bend passes two sides of a single street corner.
        // Keep the same views across builds for visual regression checks.
        IEnumerator BendSignals(){
            var end=new WaitForEndOfFrame();
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            string dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../SignalChecks"));
            Directory.CreateDirectory(dir);
            var net=traffic.Signals(FastRouteRevision);
            var corner=Grid.Pos(37,54);
            var target=corner+new Vector3(-6,0,-7);
            int count=0;
            for(int i=0;i<net.Arms.Count;i++){
                var a=net.Arms[i];
                if((a.center-target).sqrMagnitude>24*24)continue;
                var foot=SignalArt.Post(net,i,out _);
                Debug.Log($"Traffic bend {a.id%Grid.N},{a.id/Grid.N} arm {a.direction}   bar {a.center-a.approach*a.stop-corner}   post {foot-corner}");
                count++;
            }
            Debug.Log($"Traffic bend approaches {count}");
            if(count!=3)Debug.LogError("Traffic failed Port Azure bend approach count");
            IEnumerator Shot(string name,float yaw,float pitch,float range){
                angle=goalAngle=yaw;tilt=goalTilt=pitch;distance=goalDistance=range;
                focus=goal=target;noticeEnd=0;PlaceCamera();
                for(int f=0;f<64;f++)yield return end;
                CaptureFrame(image);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),image.EncodeToPNG());
            }
            yield return Shot("Bend",168,49,42);
            yield return Shot("Layout",180,78,64);
            hideUI=true;
            yield return Shot("Overview",153,62,75);
            hideUI=false;
            Destroy(image);
            Debug.Log("Traffic finished");
            Application.Quit();
        }

        IEnumerator SignalFlight(){
            rate=0;
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-bendSignals")>=0){
                yield return BendSignals();yield break;
            }
            WatchJunction();
            angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;
            PlaceCamera();noticeEnd=0;
            var net=traffic.junctions;
            var arm=net.Arms[net.Representative(focus)];
            TestRightOfWay(net,arm);
            var end=new WaitForEndOfFrame();
            for(int j=0;j<80;j++)yield return end;
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            bool movie=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-recordStreet")>=0;
            if(movie)Directory.CreateDirectory(dir+"Junction");
            var image=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
            SetSpeed(1);
            int red=0,walker=0,queue=0,most=0,best=0;
            StreetActor inspect=default;
            Debug.Log($"Traffic watching {focus} tilt {tilt} angle {angle}, {net.Arms.Count} signals");
            // The head of the queue may be a scheduled bus for a whole
            // cycle. Observe three cycles before judging driver behaviour.
            int frames=movie?900:Mathf.CeilToInt(3*(arm.program?.period??32)/(StreetClock*TestStep));
            for(int frame=0;frame<frames;frame++){
                yield return end;
                int r=0,q=0,w=0,cars=0;
                var index=traffic.Street;
                for(int i=0;i<index.Count;i++){
                    var a=index.Items[i];
                    if(a.Kind!=StreetKind.Driver || (a.Position-focus).sqrMagnitude>53*53)continue;
                    cars++;
                    if(a.Speed>.17f)continue;
                    if(a.Hold==TrafficHold.Signal){r++;if(a.Through)inspect=a;}
                    if(a.Hold==TrafficHold.Queue||a.Hold==TrafficHold.Junction)q++;
                    if(a.Hold==TrafficHold.Crossing)w++;
                }
                red+=r;queue+=q;walker+=w;most=Mathf.Max(most,cars);
                int score=r*3+q*6+w*4+cars;
                bool photo=(score>best && frame%10==0)||frame==100;
                if(movie||photo){
                    CaptureFrame(image);
                    if(movie)File.WriteAllBytes(dir+"Junction/"+frame.ToString("D4")+".jpg",image.EncodeToJPG(91));
                    if(photo&&score>=best){best=score;File.WriteAllBytes(dir+"Signals.png",image.EncodeToPNG());}
                }
                if(frame%150==0)Debug.Log($"Traffic frame {frame} cars {cars}, red {r}, yielding {w}, queue {q}");
            }
            Debug.Log($"Traffic observed {most} cars peak, {red} red, {queue} queued, {walker} pedestrian stop frames");
            if(red==0 || queue==0)Debug.LogError("Traffic failed live queue");
            SetSpeed(0);
            var now=cityHours;
            if(inspect.Through){
                Meet(inspect);
                for(int f=0;f<6;f++)yield return end;
                if(subjectVisible){
                    CaptureFrame(image);
                    File.WriteAllBytes(dir+"Through.png",image.EncodeToPNG());
                }
            }
            if(cityHours!=now)Debug.LogError("Traffic failed pause");
            Close();Begin(true,null,false,5);rate=0;
            WatchJunction();focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;
            PlaceCamera();noticeEnd=0;
            for(int i=0;i<40;i++)yield return end;
            SetSpeed(1);
            int mapped=0;
            foreach(var approach in traffic.junctions.Arms)if(approach.mapped)mapped++;
            if(mapped<1)Debug.LogError("Traffic failed imported junctions");
            for(int f=0;f<150;f++)yield return end;
            Debug.Log($"Traffic Paris {mapped} mapped approaches at {focus}");
            CaptureFrame(image);
            File.WriteAllBytes(dir+"ParisSignals.png",image.EncodeToPNG());
            Destroy(image);
            Debug.Log("Traffic finished");
            Application.Quit();
        }
    }
}
