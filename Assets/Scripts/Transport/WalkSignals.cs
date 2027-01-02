using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed class WalkSignals
    {
        internal struct Crossing {
            internal SignalArm arm;
            internal float start,end;
            internal Vector3 from,to;
            internal int point,segments;
            // Traffic crossing the stripes has the opposite phase. Leave
            // enough time to reach the far pavement before its next green.
            internal bool Walk(float seconds,float speed){
                if(arm.sign!=RoadSign.Lights)return true;
                if(arm.program!=null)return arm.program.Walk(seconds,arm.direction,(end-start)/speed);
                float phase=arm.Phase(seconds);
                return phase>=16.15f && phase<27.5f && phase+(end-start)/speed<31.6f;
            }
        }
        readonly List<Crossing> marks=new List<Crossing>();
        readonly List<int> nearby=new List<int>();
        int stamp=-1,next;
        float progress,lastGoal,detour;
        bool crossing,initial;
        Vector3 aside;
        internal float Gait=>(pose.RouteMeter+detour)*6.4f;
        internal bool Active=>marks.Count!=0||pose.Hold==TrafficHold.Crossing;
        internal StreetActor pose;
        internal int Count=>marks.Count;

        WalkField clearance;
        internal void Clear(){marks.Clear();stamp=-1;pose=default;clearance=null;}

        // Work backwards so inserting a pair of curb points never invalidates
        // an earlier walking leg. Ride segments and station interiors stay put.
        internal void Route(JunctionNetwork net,WalkField field,List<Vector3> path,RideSpan[] rides,int legs,bool reroute=false){
            if(reroute)marks.Clear();else Clear();
            clearance=field;
            for(int leg=legs;leg>=0;leg--){
                int first=leg==0?0:rides[leg-1].alight;
                int last=leg==legs?path.Count-1:rides[leg].board;
                for(int j=last;j>first;j--){
                    var a=path[j-1];var b=path[j];var d=b-a;
                    if(d.sqrMagnitude<.001f||Abs(d.y)>.8f)continue;
                    net.Nearby((a+b)*.5f,d.magnitude*.5f+12,nearby);
                    int pick=-1;float best=float.MaxValue,sign=0;
                    foreach(int k in nearby){
                        var arm=net.Arms[k];
                        var right=MappedStreets.Right(arm.approach);
                        float da=Vector3.Dot(a-arm.center,right),db=Vector3.Dot(b-arm.center,right);
                        if((da<0)==(db<0)||Abs(db-da)<.62f*d.magnitude)continue;
                        var at=a+d*(da/(da-db))-arm.center;
                        float along=-Vector3.Dot(at,arm.approach);
                        if(Abs(at.y)>.65f||along<1.2f||along>arm.stop+4)continue;
                        float score=Abs(along-(arm.stop-Junction.CrossingInset));
                        if(score<best){pick=k;best=score;sign=Sign(db-da);}
                    }
                    if(pick<0)continue;
                    var signal=net.Arms[pick];
                    var side=MappedStreets.Right(signal.approach)*sign;
                    float width=signal.halfWidth+.55f;
                    int left=j-1,rightIndex=j;
                    float Offset(int i)=>Vector3.Dot(path[i]-signal.center,side);
                    while(left>first&&Offset(left)>-width)left--;
                    while(rightIndex<last&&Offset(rightIndex)<width)rightIndex++;
                    if(Offset(left)>-signal.halfWidth||Offset(rightIndex)<signal.halfWidth)continue;
                    var middle=signal.center-signal.approach*(signal.stop-Junction.CrossingInset);
                    var from=middle-side*width;var to=middle+side*width;
                    from.y=path[left].y;to.y=path[rightIndex].y;
                    if(reroute||signal.mapped||!field.Check(path[left],from)||!field.Check(from,to)||!field.Check(to,path[rightIndex])){
                        // Retain the original verified path around street furniture.
                        from=path[left];to=path[rightIndex];
                        if((to-from).sqrMagnitude>15*15)continue;
                    }else{
                        int remove=rightIndex-left-1;
                        path.RemoveRange(left+1,remove);
                        path.Insert(left+1,from);path.Insert(left+2,to);
                        for(int k=leg;k<legs;k++){rides[k].board+=2-remove;rides[k].alight+=2-remove;}
                        for(int k=0;k<marks.Count;k++){
                            var m=marks[k];m.point+=2-remove;marks[k]=m;
                        }
                        left++;rightIndex=left+1;
                    }
                    marks.Add(new Crossing{arm=signal,from=from,to=to,point=left,segments=rightIndex-left});
                    last=left;j=left+1;
                }
            }
            marks.Reverse();
        }

        internal void Distances(List<float> meters){
            for(int i=0;i<marks.Count;i++){
                var m=marks[i];
                m.start=meters[m.point];m.end=meters[m.point+m.segments];marks[i]=m;
            }
        }

        internal void Rejoin(List<float> meters){
            Distances(meters);next=0;
            while(next<marks.Count&&marks[next].end<=progress)next++;
            crossing=next<marks.Count&&progress>marks[next].start;
            lastGoal=progress;
        }

        internal void Stage(StreetActor goal,int frame){
            if(stamp!=frame-1||goal.RouteMeter<lastGoal-.1f){
                progress=goal.RouteMeter;next=0;crossing=false;initial=true;aside=default;detour=0;
                while(next<marks.Count&&marks[next].end<=progress)next++;
                if(next<marks.Count&&progress>marks[next].start)crossing=true;
                pose=goal;
            }
            stamp=frame;lastGoal=goal.RouteMeter;
        }

        // Only a new crossing can write to a shared signal program. The
        // target never exceeds RouteMeter until the crossing has started.
        internal bool IndependentStep(in StreetActor goal)=>!initial&&goal.Activity!=StreetActivity.FamilyWalk&&
            (crossing||next>=marks.Count||goal.RouteMeter<marks[next].start);

        internal void Advance(in StreetActor goal,List<Vector3> path,List<float> meters,TrafficProximity index,float seconds,float dt,bool sameFrame=false,RainStreets rain=null){
            // A new local journey can first be sampled halfway into a
            // blocked crossing. Join the queue on the near side instead.
            if(initial){
                initial=false;
                for(int k=0;k<26&&progress>.01f;k++){
                    RoadMotion.Sample(path,meters,progress,out var here,out _);
                    if(index.FootClearance(here,here,0))break;
                    progress=Max(0,progress-.4f);
                }
                next=0;
                while(next<marks.Count&&marks[next].end<=progress)next++;
                crossing=next<marks.Count&&progress>marks[next].start;
            }
            float pace=goal.Style==7?1.06f:1.24f;
            float before=progress;
            float incline=CityGrade.Slope(pose.Position,pose.Forward);
            float ease=Clamp(1-Max(0,incline)*2.2f-Max(0,-incline-.07f)*1.4f,.44f,1);
            float target=Min(goal.RouteMeter,progress+Max(pace,goal.Speed*1.2f)*dt*ease);
            var reason=TrafficHold.None;
            if(next<marks.Count){
                var m=marks[next];
                if(!crossing&&target>=m.start){
                    float speed=Max(1.05f,pace);
                    if(!m.Walk(seconds,speed))reason=TrafficHold.Signal;
                    else if(!index.SafeToWalk(m.from,m.to,speed))reason=TrafficHold.Crossing;
                    else{
                        crossing=true;
                        m.arm.program?.Crossing(seconds,(m.end-m.start)/speed);
                    }
                    if(!crossing)target=m.start;
                }
                if(crossing){
                    target=Min(m.end,progress+Max(1.05f,Max(pace,goal.Speed))*dt);
                }
            }
            // Use the exact pose checked for clearance, including its heading.
            // The route is immutable during this frame's substeps. The last
            // accepted pose is exactly the start of the next clearance test.
            var position=pose.Position;var heading=pose.Forward;
            if(!sameFrame||aside!=default||RoadMotion.ReferenceSampling||RoadMotion.VerifySampling){
                RoadMotion.Sample(path,meters,before,out var p,out var f);
                if(sameFrame&&aside==default&&RoadMotion.VerifySampling){
                    RoadMotion.WalkChecks++;
                    if(!p.Equals(position)||!f.Equals(heading))
                        throw new System.InvalidOperationException("Pedestrian pose mismatch");
                }
                position=p;heading=f;
            }
            if(rain!=null&&target>before){
                float here=rain.Depth(position);
                RoadMotion.Sample(path,meters,Min(meters[^1],target+.6f),out var ahead,out _);
                if(here<StreetFlood.Crossing&&rain.Depth(ahead)>=StreetFlood.Crossing){
                    reason=TrafficHold.Crossing;target=before;
                }else if(here>.01f)target=Lerp(before,target,Lerp(.86f,.35f,InverseLerp(.01f,.12f,here)));
            }
            if(target>before||aside!=default){
                RoadMotion.Sample(path,meters,target,out var there,out var forward);
                var here=position+aside;
                // A driver waiting for this walker can't clear the way.
                // Go round a stopped vehicle, or both stay put for good.
                var want=index.Sidestep(here,there,forward,aside!=default);
                var shift=Vector3.MoveTowards(aside,want,Max(pace,goal.Speed)*dt);
                bool round=want!=default&&(want-shift).sqrMagnitude>.06f;
                var at=(round?position:there)+shift;
                if(index.FootClearance(here,at,dt)){
                    if(!round){progress=target;position=there;heading=forward;}
                    else if((at-here).sqrMagnitude>.000001f){
                        heading=(at-here).normalized;detour+=(at-here).magnitude;
                    }
                    aside=shift;
                }else reason=TrafficHold.Crossing;
            }
            if(crossing&&progress>=marks[next].end){next++;crossing=false;}
            pose=goal;pose.Hold=reason;pose.RouteMeter=progress;
            if(progress>.01f&&progress<meters[meters.Count-1]-.02f)pose.ResumeMinute=0;
            pose.Speed=dt>0?(progress-before)/dt:0;
            pose.Position=position+aside;pose.Forward=heading;
            if(pose.Activity==StreetActivity.FamilyWalk)
                pose.FamilyOffset(clearance);
            if(pose.Bicycle&&pose.Speed>.5f){
                float reach=Clamp(pose.Speed*.38f,.65f,2.5f);
                RoadMotion.Sample(path,meters,Max(0,progress-reach),out _,out var behind);
                RoadMotion.Sample(path,meters,Min(meters[meters.Count-1],progress+reach),out _,out var ahead);
                float curvature=Vector3.Cross(behind,ahead).y/(2*reach);
                pose.Lean=Clamp(Atan(curvature*pose.Speed*pose.Speed/9.81f),-.29f,.29f);
            }
            pose.Tile=MappedStreets.TileAt(pose.Position);
        }
    }

    internal sealed partial class TrafficProximity
    {
        // Mid-block crossings, parking manoeuvres and a stationary queue
        // still matter when no signal is present. Allow stepping away from
        // a vehicle which has already encroached on the pedestrian.
        // ponytail: one pass, so two touching bodies can still clip a shoulder.
        internal Vector3 Sidestep(Vector3 from,Vector3 to,Vector3 heading,bool rounding){
            var start=to;
            int cx=FloorToInt(to.x/Cell),cz=FloorToInt(to.z/Cell);
            for(int z=cz-1;z<=cz+1;z++)
            for(int x=cx-1;x<=cx+1;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||!Parked(e)||Abs(e.p.y-to.y)>1.6f)continue;
                // Just outside the gap at which a driver holds for a walker.
                var right=MappedStreets.Right(e.f);
                float along=Vector3.Dot(to-e.p,e.f),side=Vector3.Dot(to-e.p,right);
                float length=e.half+.52f,width=e.width+.52f;
                if(Abs(along)>=length||Abs(side)>=width)continue;
                // Passengers stepping off a coach walk straight out.
                var back=from-e.p;
                float fore=Vector3.Dot(back,e.f),flank=Vector3.Dot(back,right);
                if(!rounding&&Max(Abs(along)-e.half,Abs(side)-e.width)>Max(Abs(fore)-e.half,Abs(flank)-e.width))continue;
                // Stay on the side already taken, so nobody cuts through.
                if(Abs(Vector3.Dot(heading,e.f))>.7f)to+=right*((flank<0?-width:width)-side);
                else to+=e.f*((fore<0?-length:length)-along);
            }
            return to-start;
        }
        static bool Parked(in Entry e)=>!e.walker&&e.speed<.05f;

        internal bool FootClearance(Vector3 from,Vector3 to,float dt){
            int cx=FloorToInt(to.x/Cell),cz=FloorToInt(to.z/Cell);
            for(int z=cz-1;z<=cz+1;z++)
            for(int x=cx-1;x<=cx+1;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||e.walker||dt>0&&Parked(e)||Abs(e.p.y-to.y)>1.6f)continue;
                var d=to-e.p;
                if(d.sqrMagnitude>81)continue;
                // Both endpoints use the same spatial candidates and lateral gap.
                float side=Abs(d.x*e.f.z-d.z*e.f.x)-e.width;
                if(side>.44f)continue;
                float along=Vector3.Dot(d,e.f),shift=dt*e.speed;
                float now=Max(Abs(along)-e.half,side);
                float projected=Max(Abs(along-shift)-e.half,side);
                if(now>.44f&&projected>.44f)continue;
                var prev=from-e.p;
                float prior=Vector3.Dot(prev,e.f);
                float lateral=Abs(prev.x*e.f.z-prev.z*e.f.x)-e.width;
                if(now<=.44f&&now<=Max(Abs(prior)-e.half,lateral))return false;
                if(projected<=.44f&&projected<=Max(Abs(prior-shift)-e.half,lateral))return false;
            }
            return true;
        }

        internal bool SafeToWalk(Vector3 start,Vector3 finish,float pace){
            var delta=finish-start;float length=delta.magnitude;
            var across=delta/Max(.01f,length);var normal=MappedStreets.Right(across);
            int cx=FloorToInt(start.x/Cell),cz=FloorToInt(start.z/Cell);
            for(int z=cz-2;z<=cz+2;z++)
            for(int x=cx-2;x<=cx+2;x++)
            for(int k=heads[Bucket(x,z)];k!=0;k=entries[k].next){
                ref readonly var e=ref entries[k];
                if(e.x!=x||e.z!=z||e.walker||Abs(e.p.y-start.y)>1.55f)continue;
                var d=e.p-start;
                float along=Vector3.Dot(d,normal),cross=Vector3.Dot(d,across);
                float velocity=Vector3.Dot(e.f,normal)*e.speed;
                if(cross>=-e.width&&cross<=length+e.width&&Abs(along)<e.half+.55f)return false;
                if(Abs(velocity)<.15f||velocity*along>=0)continue;
                float t=-along/velocity;
                float lane=cross+t*Vector3.Dot(e.f,across)*e.speed;
                if(lane<-.5f||lane>length+.5f)continue;
                float enter=t-(e.half+.5f)/Abs(velocity);
                if(enter<1.45f||e.urgent&&t<6||
                   e.bus&&enter<(lane+e.width+.6f)/pace&&t+e.half/Abs(velocity)>(lane-e.width-.6f)/pace)return false;
            }
            return true;
        }
    }
}
