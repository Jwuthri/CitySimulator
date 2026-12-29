using System.Collections;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class BusNetwork
    {
#if UNITY_EDITOR
        public static void VerifyStopTurns(){
            void Check(bool ok,string reason){
                if(!ok)throw new System.InvalidOperationException("Bus stop turn check failed. "+reason);
            }
            var map=new Tile[Grid.Count];
            int b=Grid.Index(22,22),a=b-2,c=b+2;
            for(int p=a;p<=c;p++)map[p].kind=Kind.Road;
            var restricted=map[b];
            restricted.noTurns=(ushort)TurnRules.Bit(3,1);
            var edit=new System.Collections.Generic.Dictionary<int,Tile>{{b,restricted}};
            using var sim=new CitySim(map,Grid.N);
            using var bus=new BusNetwork(sim,null,false,new[]{
                new BusLine{stops=new[]{a,b,c}},new BusLine{stops=new[]{b,c,a}}});
            Check(bus.Lines[0].Active&&bus.Lines[1].Active,"unrestricted loop");
            bool accepted=bus.PreservesLines(edit);
            map[b]=restricted;bus.Refresh();
            Debug.Log($"Blocked stop   preview accepted {accepted}, running {bus.Lines[0].Active}, wraparound {bus.Lines[1].Active}");
            Check(!accepted&&bus.Lines[0].Broken&&bus.Lines[1].Broken,"straight through a blocked stop");
            int cash=sim.State.Money;
            Check(bus.Add(2,a)==null&&bus.Add(2,b)==null&&bus.Add(2,c)!=null&&
                sim.State.Money==cash-2*StopPrice,"charged for an impossible loop");
            for(int side=-1;side<=1;side+=2){
                for(int p=a;p<=c;p++)map[p+Grid.N]=default;
                for(int k=0;k<=2;k++)map[b+Grid.N+k*side].kind=Kind.Road;
                bus.Refresh();
                for(int i=0;i<2;i++){
                    var line=bus.Lines[i];
                    Check(line.Active,"missed legal detour");
                    var stop=line.route[line.stopLeg[1-i]];
                    Check(side<0?stop.enter==2&&stop.exit==1:stop.enter==1&&stop.exit==0,"wrong approach or exit");
                    foreach(var leg in line.route)Check(TurnRules.Allowed(map[leg.tile],leg.enter,leg.exit),"illegal movement");
                }
                var cut=map[b+Grid.N];cut.design=Catalog.Pedestrian;
                edit.Clear();edit[b+Grid.N]=cut;
                Check(!bus.PreservesLines(edit),"preview removed the only detour");
            }
            using var restored=new BusNetwork(sim,null,false,bus.Capture());
            Check(restored.Lines[1].Active&&restored.Lines[1].route[0].exit==0,"reload lost detour");
        }

        // Check the actual poses, independently of the scheduler's samples.
        // Port Azure shares a stop at (58,54) before line 1 turns off line 2.
        public void VerifyBusClearance(){
            using var buffers=new FlowBuffers();
            var tables=new ServicePattern[LineCount];
            Timetables(tables,buffers);
            int visits=0;
            for(int i=0;i<LineCount;i++){
                var l=Lines[i];if(!l.Active)continue;
                foreach(int k in l.stopLeg){
                    var leg=l.route[k];
                    SampleLeg(leg,leg.arrival,Lane,out var center,out var dir);
                    SampleCoach(leg,leg.arrival,out var curb,out var heading);
                    float shift=Vector3.Dot(curb-center,Side(dir));
                    if(shift<.2f)continue;
                    if(shift>.51f||Vector3.Dot(heading,dir)<.999f)
                        throw new System.InvalidOperationException("Bus not parallel with the curb");
                    SampleCoach(leg,1,out var merged,out _);SampleLeg(leg,1,Lane,out var lane,out _);
                    if((merged-lane).sqrMagnitude>.0001f)throw new System.InvalidOperationException("Bus did not merge");
                    visits++;
                }
            }
            if(visits==0)throw new System.InvalidOperationException("No usable bus bays");
            CheckCoachBraking(tables);
            CheckCoachTurn(tables[1]);
            var poses=new BusLine.CoachPose[LineCount*MaxFleet];
            for(int tick=0;tick<7200;tick++){
                float minute=tick/120f;
                int count=0;
                for(int line=0;line<LineCount;line++)
                for(int v=0;v<Lines[line].Fleet;v++){
                    var a=PoseAt(Lines[line],tables[line],v,minute);
                    for(int j=0;j<count;j++){
                        var b=poses[j];
                        var d=a.position-b.position;
                        if(d.sqrMagnitude>100)continue;
                        float c=Abs(Vector3.Dot(a.forward,b.forward));
                        float s=Abs(a.forward.x*b.forward.z-a.forward.z*b.forward.x);
                        bool Clear(Vector3 f)=>Abs(Vector3.Dot(d,f))>=4.34f*(1+c)+1.31f*s||
                            Abs(d.x*f.z-d.z*f.x)>=1.31f*(1+c)+4.34f*s;
                        if(!Clear(a.forward)&&!Clear(b.forward))
                            throw new System.InvalidOperationException($"Bus overlap at {minute:F3} min, {a.position} and {b.position}");
                    }
                    poses[count++]=a;
                }
            }
        }
        void CheckCoachTurn(ServicePattern table){
            var line=Lines[1];
            int turn=System.Array.FindIndex(line.route,leg=>AcrossTraffic(leg)&&
                Signals.Arms.Exists(a=>a.id==leg.tile&&a.approach==Axis(leg.enter)));
            if(turn<0)throw new System.InvalidOperationException("Missing Bus 2 crossing turn");
            var leg=line.route[turn];
            var traffic=new TrafficProximity();
            var pose=new BusLine.CoachPose{leg=turn,t=.45f};
            ReserveTurn(traffic,line,pose);
            if(!traffic.CoachTurning(leg.tile))throw new System.InvalidOperationException("Missing turn reservation");
            traffic.Clear();
            if(traffic.CoachTurning(leg.tile))throw new System.InvalidOperationException("Stale turn reservation");
            SampleCoach(leg,.45f,out var point,out var direction);
            var car=new StreetActor{Kind=StreetKind.Driver,Id=19,Position=point,Forward=-Axis(leg.enter)};
            var bus=new StreetActor{Kind=StreetKind.Bus,Key=MaxFleet};
            traffic.Add(car,0);
            if(!TurnOccupied(traffic,line,pose,leg.tile,bus))
                throw new System.InvalidOperationException("Bus failed to yield to occupied junction");
            traffic.Clear();
            var old=Street;var saved=line.poses[0];bool scheduled=line.scheduled;
            try{
                Street=new StreetIndex{Traffic=traffic};
                line.scheduled=true;
                const float dt=.1f/60;
                for(int tick=1;tick<36000;tick++){
                    float clock=tick*dt;
                    var at=PoseAt(line,table,0,clock);
                    if(at.leg!=turn||at.t>.09f)continue;
                    line.poses[0]=at;
                    float minute=clock;
                    for(int step=0;step<600;step++){
                        minute+=dt;traffic.Clear();
                        clock=AdvanceCoach(1,table,0,clock,dt,minute);
                        if(line.poses[0].leg!=turn){
                            Debug.Log("Bus 2 cleared crossing turn at "+leg.tile);
                            return;
                        }
                    }
                    throw new System.InvalidOperationException("Bus 2 failed to clear turn");
                }
                throw new System.InvalidOperationException("Bus 2 turn not sampled");
            }finally{Street=old;line.poses[0]=saved;line.scheduled=scheduled;}
        }
        // Give a scheduled bus a new obstruction in its lane between two
        // stops. It must wait without losing the run, then move off smoothly.
        void CheckCoachBraking(ServicePattern[] tables){
            for(int i=0;i<LineCount;i++){
                var l=Lines[i];if(!l.Active)continue;
                for(int k=1;k<300;k++){
                    float minute=k/12f,dt=.2f/60;
                    var a=PoseAt(l,tables[i],0,minute);
                    var b=PoseAt(l,tables[i],0,minute+dt);
                    if(a.speed<1||b.speed<1||Vector3.Dot(a.forward,b.forward)<.9999f)continue;
                    var old=Street;var saved=l.poses[0];bool scheduled=l.scheduled;
                    try{
                        Street=new StreetIndex{Traffic=new TrafficProximity()};
                        var car=new StreetActor{Kind=StreetKind.Driver,Id=18,Forward=a.forward,
                            Position=a.position+a.forward*7.4f};
                        l.scheduled=true;l.poses[0]=a;
                        Street.Traffic.Add(car,0);
                        float held=AdvanceCoach(i,tables[i],0,minute,dt,minute+dt);
                        var p=l.poses[0];
                        if(held!=minute||p.position!=a.position||p.speed!=0||p.hold!=TrafficHold.Queue)
                            throw new System.InvalidOperationException("Bus entered a standing queue");
                        Street.Traffic.Clear();
                        float released=AdvanceCoach(i,tables[i],0,held,dt,minute+2*dt);
                        if(released<=held||released>=minute+2*dt||l.poses[0].speed<=0)
                            throw new System.InvalidOperationException("Bus did not resume with bounded catch-up");
                    }finally{
                        Street=old;l.poses[0]=saved;l.scheduled=scheduled;
                    }
                    return;
                }
            }
            throw new System.InvalidOperationException("No scheduled bus moving on a straight segment");
        }
#endif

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
                CaptureFrame(image);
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
