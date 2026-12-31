using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Player diagnostics only. Check actual time intervals independently
        // of the per-segment bit masks used to book a physical seat.
        bool CheckRideSeats()
        {
            var booked=new List<Ticket>(passengers.Count);
            for(int k=0;k<passengers.Count;k++){
                Ticket t=passengers.Get(k);
                if(t.seat<0)continue;
                var line=(uint)t.network<Passengers.Services?passengers.lines[t.network]:null;
                if(line==null||(uint)t.vehicle>=line.fleet||t.seat>=line.seats||
                   (uint)t.from>=line.stops.Length||(uint)t.to>=line.stops.Length||t.from==t.to||
                   !(0<=t.start&&t.start<t.queue&&t.queue<t.doors&&t.doors<t.enter&&t.enter<t.aboard&&
                     t.aboard<t.arrive&&t.arrive<t.exit&&t.exit<t.clear&&(t.more?t.clear==t.finish:t.clear<t.finish)&&t.finish<=1440)){
                    Debug.LogError($"Invalid booking in {city}, ticket {k}, resident {t.id} line {t.network} run {t.run} back {t.back} seat {t.seat} times {t.start}/{t.queue}/{t.doors}/{t.enter}/{t.aboard}/{t.arrive}/{t.exit}/{t.clear}/{t.finish}");
                    return false;
                }
                if(t.second!=(t.leg>0)||t.leg>=RideSpan.Limit){
                    Debug.LogError($"Invalid leg number in {city} ticket {k}");return false;
                }
                if(t.more){
                    Ticket last=k+1<passengers.Count?passengers.Get(k+1):default;
                    if(last.seat<0||last.id!=t.id||last.back!=t.back||last.network==t.network||
                       last.leg!=t.leg+1||t.clear!=last.start||last.queue<=t.clear){
                        Debug.LogError($"Broken connection {city}, ticket {k}, resident {t.id}");return false;
                    }
                }
                if(t.second&&(k==0||!passengers.Get(k-1).more||passengers.Get(k-1).id!=t.id)){
                    Debug.LogError($"Orphan ticket {k} in {city}");return false;
                }
                booked.Add(t);
            }
            var queues=booked.FindAll(t=>t.network<Passengers.M);
            queues.Sort((a,b)=>{
                int n=a.network.CompareTo(b.network);
                if(n==0)n=a.run.CompareTo(b.run);
                if(n==0)n=a.from.CompareTo(b.from);
                if(n==0)n=a.queue.CompareTo(b.queue);
                return n==0?a.id.CompareTo(b.id):n;
            });
            for(int j=0;j<queues.Count;j++){
                var a=j==0?default:queues[j-1];var b=queues[j];
                bool same=j>0&&a.network==b.network&&a.run==b.run&&a.from==b.from;
                if(b.queuePlace!=(same?a.queuePlace+1:0)||same&&(a.aboard>=b.aboard||a.enter>=b.enter)){
                    Debug.LogError($"Bus boarding order in {city} for resident {b.id}");return false;
                }
            }
            booked.Sort((a,b)=>{
                int n=a.network.CompareTo(b.network);
                if(n==0)n=a.vehicle.CompareTo(b.vehicle);
                if(n==0)n=a.seat.CompareTo(b.seat);
                return n==0?a.aboard.CompareTo(b.aboard):n;
            });
            for(int j=1;j<booked.Count;j++){
                Ticket a=booked[j-1],b=booked[j];
                if(a.network!=b.network||a.vehicle!=b.vehicle||a.seat!=b.seat||a.exit<=b.aboard)continue;
                Debug.LogError($"Seat overlap in {city}, network {a.network}, vehicle {a.vehicle}, seat {a.seat+1}, residents {a.id} and {b.id}");
                return false;
            }
            if(booked.Count+passengers.Unassigned!=passengers.Count){
                Debug.LogError($"Mismatched ticket count in {city}");
                return false;
            }
            Debug.Log($"QA {city} checked {booked.Count} seat reservations without overlap, {passengers.Unassigned} unassigned");
            return true;
        }

        // Recount directly from tickets, without using the scheduler's time
        // buckets or daily prefix. A selected passenger must also be findable
        // on the right run, even when the camera jumps backwards in time.
        bool CheckManifest(Ticket sample,RidePhase phase,float minute)
        {
            int n=sample.network,v=sample.vehicle;
            var line=passengers.lines[n];
            var loads=new int[line.fleet];
            var occupied=new ulong[line.fleet];
            var queues=new int[line.stops.Length];
            int waiting=0,onboard=0,boarded=0;
            for(int k=0;k<passengers.Count;k++){
                var t=passengers.Get(k);
                if(t.network!=n||t.seat<0||minute<t.queue)continue;
                if(minute<t.aboard){queues[t.from]++;waiting++;}
                else{
                    boarded++;
                    if(minute<t.exit){
                        loads[t.vehicle]++;onboard++;
                        if(t.seat<64)occupied[t.vehicle]|=1UL<<t.seat;
                    }
                }
            }
            if(boarded!=line.boarded)return false;
            for(int i=0;i<loads.Length;i++)
                if(loads[i]!=line.load[i]||loads[i]>line.seats||occupied[i]!=line.occupied[i])return false;
            for(int i=0;i<queues.Length;i++)if(queues[i]!=line.waiting[i])return false;
            if(phase==RidePhase.Waiting&&line.waiting[sample.from]<1)return false;
            if(phase==RidePhase.Boarding&&line.entered[v]<1)return false;
            if(phase==RidePhase.Alighting&&line.exited[v]<1)return false;
            if(phase==RidePhase.Riding&&(!passengers.RiderOn(n,v,out var rider)||rider.network!=n||
               rider.vehicle!=v||rider.Phase(minute)!=RidePhase.Riding))return false;
            if(n<Passengers.M){
                var l=buses.Lines[n];
                return l.vehicles[v].load==loads[v]&&l.Onboard==onboard&&l.Waiting==waiting&&l.Boarded==boarded;
            }
            if(n<Passengers.S){
                var l=metro.Lines[n-Passengers.M];
                return l.Onboard==onboard&&l.Waiting==waiting&&l.Boarded==boarded;
            }
            var route=rail.Lines[n-Passengers.S];
            return route.Onboard==onboard&&route.Waiting==waiting&&route.Boarded==boarded;
        }

        static bool ValidRidePoint(Vector3 point)=>point.sqrMagnitude<1e10f;

        bool CheckRidePose(Ticket t,StreetActor actor,RidePhase phase,float minute)
        {
            if(actor.Id!=t.id||actor.Home!=t.home||actor.Slot!=t.member||actor.Phase!=phase||
               !ValidRidePoint(actor.Position))return false;
            if(actor.Network!=t.network||actor.VehicleIndex!=t.vehicle||actor.SeatNumber!=t.seat+1)return false;
            if(phase!=RidePhase.Riding&&actor.Kind!=StreetKind.Walker)return false;
            if(phase==RidePhase.ToStop||phase==RidePhase.LastWalk)return true;
            var pose=passengers.Pose(t,minute);
            var exact=t.network<Passengers.M?buses.SeatAt(t.network,t.vehicle,t.seat,minute):
                t.network<Passengers.S?metro.SeatAt(t.network-Passengers.M,t.vehicle,t.seat,minute):
                rail.SeatAt(t.network-Passengers.S,t.vehicle,t.seat,minute);
            if(!ValidRidePoint(pose.center)||!ValidRidePoint(pose.door)||!ValidRidePoint(pose.platform)||
               !(Vector3.Dot(pose.forward,exact.forward)>.99f)||
               (pose.center-exact.center).sqrMagnitude>.001f||(pose.door-exact.door).sqrMagnitude>.001f||
               (pose.platform-exact.platform).sqrMagnitude>.001f)return false;
            if(phase==RidePhase.Riding)
                return actor.Kind==StreetKind.Passenger&&actor.Load>0&&actor.Load==passengers.lines[t.network].load[t.vehicle]&&
                       (actor.Position-pose.center).sqrMagnitude<.001f;
            bool end=phase==RidePhase.Alighting;
            Vector3 platform=passengers.Platform(t,end);
            if(!end&&t.network<Passengers.M&&t.queuePlace%13>0){
                var coach=passengers.Pose(t,t.aboard);
                var advance=coach.forward*Mathf.Clamp(Vector3.Dot(coach.door-platform,coach.forward),-.66f,.66f);
                if(sim.Geometry.Dry(platform+advance)&&sim.Geometry.Check(platform,platform+advance))
                    platform+=advance*Mathf.SmoothStep(0,1,Mathf.InverseLerp(Mathf.Max(t.queue,t.doors),t.enter,minute));
            }
            if(phase==RidePhase.Waiting)return (actor.Position-platform).sqrMagnitude<.04f;
            var stopped=passengers.Pose(t,end?t.exit:t.aboard);
            var exit=t.network<Passengers.M?BusArt.Exit(pose):pose.door;
            var expected=end?Vector3.Lerp(exit,platform,(minute-t.exit)/(t.clear-t.exit)):
                Vector3.Lerp(platform,pose.door,(minute-t.enter)/(t.aboard-t.enter));
            if(!end&&t.network<Passengers.M){
                // A bus rider follows the kerb and then turns through the door.
                Vector3 turn=platform+stopped.forward*Vector3.Dot(stopped.door-platform,stopped.forward);
                float along=Vector3.Distance(turn,platform),across=Vector3.Distance(turn,stopped.door);
                float d=(along+across)*Mathf.InverseLerp(t.enter,t.aboard,minute);
                expected=d<along?Vector3.Lerp(platform,turn,d/along):
                    Vector3.Lerp(turn,stopped.door,(d-along)/Mathf.Max(.00001f,across));
            }
            return (pose.door-stopped.door).sqrMagnitude<.001f&&(actor.Position-expected).sqrMagnitude<.001f;
        }

        // Prefer an unobstructed stop for each end of a surface trip. Keep
        // the normal follow camera and its roof avoidance for the actual shot.
        float RideObstruction(Ticket t)
        {
            if(t.network>=Passengers.M&&t.network<Passengers.R)return 0;
            float score=0;
            for(int i=0;i<3;i++){
                bool seated=i==1;
                var p=passengers.Pose(t,i==0?t.aboard:i==2?t.exit:(t.aboard+t.arrive)/2);
                var side=p.door-p.center;
                side-=p.forward*Vector3.Dot(side,p.forward);
                float yaw=Mathf.Atan2(-side.x,-side.z)*Mathf.Rad2Deg+(seated?38:26);
                var doorway=t.network<Passengers.M&&i==2?BusArt.Exit(p):p.door;
                var target=seated?p.center:Vector3.Lerp(doorway,passengers.Platform(t,i==2),.5f);
                float radius=seated?(t.network<Passengers.M?21:35):10.5f;
                var eye=target+Vector3.up*.9f-Quaternion.Euler(seated?31:21,yaw,0)*Vector3.forward*radius;
                score+=Mathf.Max(0,RoofClearance(eye)-eye.y);
            }
            return score;
        }

        IEnumerator CheckRideButtons()
        {
            float prev=localTime;
            SetSpeed(0);
            localTime=6;
            busIndex=0;Open(Panel.Buses);
            yield return Press(W-119,623);
            SetSpeed(0);
            if(panel!=Panel.Street||!following||subject.Network!=busIndex||subject.Phase!=RidePhase.Waiting||
                !sim.TryCitizen(subject.Id,out var c)||!LiveRide(c,out var t)){
                Debug.LogError("Watch boarding line button failed");Close();localTime=prev;yield break;
            }
            int id=c.Id;
            ShowPerson(c.Home,t.member);localTime=t.start/60;
            yield return Press(W-277,624);
            SetSpeed(0);
            if(panel!=Panel.Street||!following||subject.Id!=id||subject.Phase!=RidePhase.Waiting)
                Debug.LogError("Resident boarding shortcut failed");
            localTime=(t.aboard+t.arrive)/120;
            yield return null;yield return null;
            var mid=subject;
            float savedTime=localTime;
            Save(true);FinishSave();
            LoadCity(true);SetSpeed(0);
            StreetActor restored=default;
            bool located=sim.TryCitizen(id,out var again)&&traffic.AtTime(again,localTime,FastRouteRevision,out restored);
            float drift=(mid.Position-restored.Position).magnitude;
            if(localTime!=savedTime||!located||mid.Id!=id||mid.Phase!=RidePhase.Riding||
                restored.Id!=id||restored.Phase!=RidePhase.Riding||
                restored.SeatNumber!=mid.SeatNumber||restored.VehicleIndex!=mid.VehicleIndex||
                restored.Network!=mid.Network||drift>.1f){
                string Describe(StreetActor a)=>$"rider {a.Id} {a.Phase}, line {a.Network}, vehicle {a.VehicleIndex}, seat {a.SeatNumber} at {a.Position}";
                Debug.LogError($"Mid-ride seat restore failed for {id} at {savedTime:R} to {localTime:R}. "+
                    $"{Describe(mid)} to {Describe(restored)}, moved {drift:F3} m");
                Close();localTime=prev;yield break;
            }
            Meet(restored);FollowStreet();
            yield return Press(W-277,643);
            SetSpeed(0);
            if(subject.Id!=id||!following||subject.Phase!=RidePhase.Riding||Mathf.Abs(localTime*60-t.arrive+.12f)>.04f)
                Debug.LogError("Watch exit button failed");
            else Debug.Log($"QA passenger {id} boarded via line and profile, kept vehicle and seat through reload and jumped to exit");
            Close();following=subjectVisible=false;localTime=prev;
            passengers.Dispatch(localTime*60,FastRouteRevision);
        }

        IEnumerator RideFlight(Func<string,IEnumerator> photo,bool mapped)
        {
            float previous=localTime,light=clock;
            int pace=rate;
            bool fast=fastDays;
            rate=0;fastDays=false;
            try{
                passengers.Dispatch(localTime*60,FastRouteRevision);
                if(!CheckRideSeats())yield break;
                CheckWalks(mapped);
                int[] limits=mapped?new[]{Passengers.S,Passengers.R,Passengers.Services}:new[]{0,Passengers.M,Passengers.S};
                for(int mode=0;mode<2;mode++){
                    string label=mapped?(mode==0?"Subway":"Train"):(mode==0?"Bus":"Metro");
                    Ticket t=default;
                    Citizen c=default;
                    bool available=false,found=false;
                    float best=float.PositiveInfinity;
                    int examined=0;
                    // Prefer a daytime outward trip with both walk segments
                    // routable. A map can have a line with no regular riders.
                    for(int pass=0;pass<2&&!found;pass++){
                        for(int k=0;k<passengers.Count;k++){
                            var candidate=passengers.Get(k);
                            if(candidate.second||candidate.more||candidate.seat<0||candidate.network<limits[mode]||candidate.network>=limits[mode+1])continue;
                            available=true;
                            if(pass==0&&(candidate.start<420||candidate.finish>750||candidate.seat>20))continue;
                            if(found&&examined>=48)break;
                            examined++;
                            float score=RideObstruction(candidate);
                            if(score>=best||!sim.TryResident(candidate.home,candidate.member,out var resident)||resident.Id!=candidate.id||
                               !traffic.AtTime(resident,(candidate.start+candidate.queue)/120,FastRouteRevision,out _))continue;
                            c=resident;t=candidate;found=true;best=score;
                            if(best<.05f)break;
                        }
                    }
                    if(!found){
                        if(available||!mapped)Debug.LogError($"Missing {label} ride sample in {city}");
                        else Debug.Log($"QA {city} has no booked {label} riders");
                        continue;
                    }
                    var phases=new[]{RidePhase.ToStop,RidePhase.Waiting,RidePhase.Boarding,RidePhase.Riding,RidePhase.Alighting,RidePhase.LastWalk};
                    float[] times={(t.start+t.queue)/2,(t.queue+t.doors)/2,(t.enter+t.aboard)/2,
                                   (t.aboard+t.arrive)/2,(t.exit+t.clear)/2,(t.clear+t.finish)/2};
                    bool ok=true;
                    for(int j=0;j<times.Length;j++){
                        RidePhase phase=phases[j];
                        localTime=times[j]/60;
                        float minute=localTime*60;
                        passengers.Dispatch(minute,FastRouteRevision);
                        if(t.Phase(minute)!=phase||!traffic.AtTime(c,localTime,FastRouteRevision,out var actor)||
                           !CheckRidePose(t,actor,phase,minute)){
                            Debug.LogError($"Ride pose failed in {city}, {label}, resident {t.id}, {phase} at {minute}");
                            ok=false;break;
                        }
                        if(!CheckManifest(t,phase,minute)){
                            Debug.LogError($"Manifest failed in {city}, {label}, resident {t.id}, {phase} at {minute}");
                            ok=false;
                        }
                        // Select once. Let the regular frame update carry this
                        // identity across the walker/passenger transitions.
                        if(j==0)Meet(actor);
                        else{
                            yield return null;
                            if(!following||!subjectVisible||subject.Id!=t.id||subject.Phase!=phase){
                                Debug.LogError($"Lost {label} passenger {t.id} entering {phase}");
                                ok=false;
                                Meet(actor);
                            }
                        }
                        FollowStreet();
                        angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
                        yield return null;yield return null;
                        if(panel!=Panel.Street||!subjectVisible||!following||personId!=c.Id||
                           !CheckRidePose(t,subject,phase,minute)||(subject.Position-actor.Position).sqrMagnitude>.01f){
                            Debug.LogError($"Pinned passenger failed in {city}, {label}, resident {t.id}, {phase}");
                            ok=false;
                        }
                        string shot=phase==RidePhase.Boarding?"Board":phase==RidePhase.Riding?"Ride":phase==RidePhase.Alighting?"Exit":null;
                        if(phase==RidePhase.Riding){
                            if(!cabinActive)Debug.LogError("Cabin failed "+label);
                            yield return photo("Cabin"+label);
                            preferCabin=false;
                            yield return null;
                        }
                        if(shot!=null)yield return photo(shot+label);
                        preferCabin=true;
                    }
                    if(ok)Debug.Log($"QA {city} {label} six phases, manifest and selected resident {t.id}, vehicle {t.vehicle+1}, seat {t.seat+1}");
                    Close();following=subjectVisible=false;
                }
                yield return TransferFlight(photo,mapped);
                if(!mapped)yield return RoomFlight(photo);
                yield return InteriorFlight(photo,mapped);
            }finally{
                preferCabin=true;
                Close();following=subjectVisible=false;
                localTime=previous;clock=light;fastDays=fast;rate=pace;
                passengers.Dispatch(localTime*60,FastRouteRevision);
            }
        }
    }
}
