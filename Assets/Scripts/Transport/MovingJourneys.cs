using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool BuildRemovalRoute(int source,int destination,List<Vector3> points){
            if(source==destination)return true; // Turn within the shared frontage.
            if(RealRegion.Active&&buses.measured!=null&&
               (tiles[source].mapped||tiles[destination].mapped||tiles[source].kind!=Kind.Road||tiles[destination].kind!=Kind.Road))
                return buses.MeasuredJourney(source,destination,false,points,traffic.Conditions);
            return RoadLeg(points,source,destination,true)&&points.Count>=2;
        }
    }

    public sealed partial class Transit
    {
        internal System.Func<int,int,List<Vector3>,bool> RemovalRoute;
        sealed class RemovalDrive {
            internal MovingDay contract;
            internal LoadingPlace pickup,delivery;
            internal int network,seen;
            internal float docked,last;
            internal bool valid,physical;
            internal readonly ThroughTraffic.Trip trip=new();
        }
        const int RemovalSlots=24;
        readonly RemovalDrive[] removals=new RemovalDrive[RemovalSlots];
        readonly RemovalDrive[] travelling=new RemovalDrive[RemovalSlots];
        readonly List<Vector3> vanRoad=new(96);
        int removalFrame,removalCount;
        MovingDay[] lastSchedule;
        int indexedDay,indexedMinute=-1,scheduledCount;
        readonly int[] activeContracts=new int[CityState.RemovalLimit];

        // The immutable ledger can only change on settlement. Rebuild this
        // small index on a minute boundary, a seek or a new ledger.
        void IndexRemovals(MovingDay[] list,int day,int minute){
            if(lastSchedule==list&&indexedDay==day&&indexedMinute==minute)return;
            lastSchedule=list;indexedDay=day;indexedMinute=minute;scheduledCount=0;
            for(int i=0;i<list.Length&&scheduledCount<activeContracts.Length;i++){
                ref readonly var entry=ref list[i];
                if(entry.day!=day||minute<entry.Start||minute>=entry.Arrival+MovingDay.Duration+30)continue;
                activeContracts[scheduledCount++]=i;
            }
        }
        internal int VansInTransit=>removalCount;

        // Curb-to-lane joins use the two measured tangents. Sampling by
        // metres below keeps speed independent of the number of curve points.
        static void PullThrough(ThroughTraffic.Trip trip,Vector3 from,Vector3 forward,Vector3 to,Vector3 heading){
            float chord=Vector3.Distance(from,to);
            float reach=Min(5.2f,chord*(Vector3.Dot(forward,heading)<-.6f?.67f:.38f));
            Vector3 p=from+forward*reach,q=to-heading*reach;
            for(int i=1;i<=8;i++){
                float t=i*.125f,u=1-t;
                trip.Point(from*(u*u*u)+p*(3*t*u*u)+q*(3*t*t*u)+to*(t*t*t));
            }
        }

        static bool JoinStreet(ThroughTraffic.Trip trip,List<Vector3> road,in LoadingPlace a,in LoadingPlace b){
            trip.points.Clear();trip.meters.Clear();trip.length=0;
            trip.Point(a.pos);
            if(a.road==b.road){
                // Opposite doors on one street need a local turning arc.
                if((a.pos-b.pos).sqrMagnitude>16*16)return false;
                PullThrough(trip,a.pos,a.heading,b.pos,b.heading);
            }else{
                if(road.Count<2||(road[0]-a.pos).sqrMagnitude>18*18||(road[^1]-b.pos).sqrMagnitude>18*18)return false;
                var first=(road[1]-road[0]).normalized;
                var last=(road[^1]-road[^2]).normalized;
                float leave=Min(6f,Vector3.Distance(road[1],road[0])*.34f);
                float arrive=Min(6f,Vector3.Distance(road[^1],road[^2])*.34f);
                var start=road[0]+first*leave;
                var finish=road[^1]-last*arrive;
                PullThrough(trip,a.pos,a.heading,start,first);
                for(int i=1;i<road.Count-1;i++)trip.Point(road[i]);
                trip.Point(finish);
                PullThrough(trip,finish,last,b.pos,b.heading);
            }
            return trip.length>.1f;
        }

        bool PlanMove(RemovalDrive drive,in MovingDay move){
            vanRoad.Clear();
            return MovingPlace(move,false,out drive.pickup)&&MovingPlace(move,true,out drive.delivery)&&
                RemovalRoute!=null&&RemovalRoute(drive.pickup.road,drive.delivery.road,vanRoad)&&
                JoinStreet(drive.trip,vanRoad,drive.pickup,drive.delivery);
        }

        // One route request at most per frame. A cached miss also consumes a
        // slot, so a disconnected home cannot starve all the other journeys.
        RemovalDrive DriveFor(in MovingDay move,int network,ref bool planned){
            int free=-1;
            for(int j=0;j<removals.Length;j++){
                var slot=removals[j];
                if(slot==null){if(free<0)free=j;continue;}
                var old=slot.contract;
                if(slot.network==network&&old.day==move.day&&old.resident==move.resident&&
                   old.from==move.from&&old.to==move.to&&old.origin==move.origin&&old.destination==move.destination){
                    slot.seen=removalFrame;return slot;
                }
                if(free<0&&(slot.network!=network||slot.seen<removalFrame-1))free=j;
            }
            if(planned||free<0)return null;
            planned=true;
            var drive=removals[free]??=new RemovalDrive();
            drive.contract=move;drive.network=network;drive.seen=removalFrame;
            drive.docked=drive.last=-1;drive.physical=false;
            drive.valid=PlanMove(drive,move);
            return drive;
        }

        static StreetActor Van(in MovingDay move)=>new StreetActor{
            Id=move.Key,Key=move.Key,Home=-1,Slot=-1,Network=-1,Kind=StreetKind.Driver,Model=6,
            Activity=StreetActivity.MovingVan,FreightFrom=move.from,FreightTo=move.to,
            FreightArrival=move.Arrival,Load=move.members};

        void FurnitureStops(float minute,Vector3 target,int network,int selected){
            removalFrame++;removalCount=0;
            var list=sim.State.Removals;
            if(list==null||list.Length==0||list[0].day<sim.State.Day)return;
            bool planned=false;
            IndexRemovals(list,sim.State.Day,FloorToInt(minute));
            // The followed van gets first access to the one route search,
            // even when a new minute activates a batch of other moves.
            if(selected<=-41000000){
                for(int i=1;i<scheduledCount;i++)if(list[activeContracts[i]].Key==selected){
                    (activeContracts[0],activeContracts[i])=(activeContracts[i],activeContracts[0]);
                    break;
                }
            }
            for(int j=0;j<scheduledCount;j++){
                ref readonly var move=ref list[activeContracts[j]];
                if(minute<move.Departure){
                    if((move.origin-eye).sqrMagnitude<180*180&&MovingPlace(move,false,out var stop))
                        ParkService(stop,minute-move.Start,MovingDay.Duration,-1,move.Key,move);
                    continue;
                }
                // A completed appointment may stay active only to finish
                // a driver who was actually delayed in local traffic.
                if(minute>=move.Arrival+MovingDay.Duration){
                    bool delayed=false;
                    foreach(var slot in removals)
                        if(slot!=null&&slot.contract.Key==move.Key&&slot.contract.day==move.day&&
                           slot.seen==removalFrame-1&&slot.physical&&
                           (slot.docked<0||minute<slot.docked+MovingDay.Duration)){delayed=true;break;}
                    if(!delayed)continue;
                }
                if(move.Key!=selected){
                    float radius=Clamp(eye.y*1.6f,410,1050);
                    if(target.x<Min(move.origin.x,move.destination.x)-radius||target.x>Max(move.origin.x,move.destination.x)+radius||
                       target.z<Min(move.origin.z,move.destination.z)-radius||target.z>Max(move.origin.z,move.destination.z)+radius)continue;
                }
                var drive=DriveFor(move,network,ref planned);
                if(drive==null||!drive.valid)continue;
                var trip=drive.trip;
                var driver=trip.motion;
                bool jump=minute<drive.last-.0001f||minute-drive.last>.05f;
                if(jump){drive.docked=-1;drive.physical=false;}
                drive.last=minute;
                if(minute>=move.Arrival&&drive.docked<0&&(!drive.physical||!LocalTraffic||
                   (!driver.entering&&driver.progress>=trip.length-.12f))){
                    drive.docked=drive.physical&&LocalTraffic?minute:move.Arrival;
                }
                if(drive.docked>=0){
                    float elapsed=minute-drive.docked;
                    if(elapsed<MovingDay.Duration&&(drive.delivery.pos-eye).sqrMagnitude<180*180)
                        ParkService(drive.delivery,elapsed,MovingDay.Duration,1,move.Key,move);
                    continue;
                }
                if(removalCount>=travelling.Length)continue;
                if(!LocalTraffic||!drive.physical||lastSecond<0||CitySecond<lastSecond||CitySecond-lastSecond>2){
                    var actor=Van(move);
                    float progress=move.Progress(minute,out float rate)*trip.length;
                    if(LocalTraffic){
                        driver.Start(Signals(network),trip.points,trip.meters,actor,progress);
                        driver.Position(trip.points,trip.meters);
                    }else{
                        RoadMotion.Sample(trip.points,trip.meters,progress,out actor.Position,out actor.Forward);
                        actor.Tile=MappedStreets.TileAt(actor.Position);
                        actor.RouteMeter=progress;actor.Speed=trip.length*rate;
                        actor.Braking=minute>move.Arrival-4f/60;
                        driver.pose=actor;driver.progress=progress;
                    }
                    drive.physical=LocalTraffic;
                }
                driver.pose.PickupProgress=Clamp01(driver.progress/trip.length);
                travelling[removalCount++]=drive;
            }
        }

        void StageRemovals(int selected){
            for(int i=0;i<removalCount&&bodyCount<moving.Length;i++){
                var drive=travelling[i];var trip=drive.trip;
                var move=drive.contract;
                if(Divert(trip.motion,trip.points,trip.meters,trip.points.Count-1))trip.length=trip.meters[^1];
                float goal=trip.length*move.Progress(hour*60,out float rate);
                float remaining=Max(0,trip.length-trip.motion.progress);
                float pace=trip.length*rate;
                // Delayed drivers catch up in traffic, then brake for the
                // loading bay even if their appointment has already passed.
                float desired=Clamp(pace+Max(0,goal-trip.motion.progress)*.5f,.42f,8f);
                desired=Min(desired,Sqrt(3.2f*remaining));
                moving[bodyCount++]=new Body{driver=trip.motion,path=trip.points,meters=trip.meters,
                    cruise=desired,goal=goal,selected=move.Key==selected,tunnelRoute=RealRegion.Active};
            }
        }

        void DrawScheduledRemovals(int selected){
            for(int i=0;i<removalCount;i++){
                var a=travelling[i].trip.motion.pose;
                if(!RealRegion.Active||!MappedStreets.BehindPortal(a.Position))Draw(a,0,a.Id==selected);
            }
        }

        bool FindRemoval(ref StreetActor actor){
            for(int i=0;i<curbCount;i++)if(curbStops[i].van.Id==actor.Id){
                actor=curbStops[i].van;return true;
            }
            for(int i=0;i<removalCount;i++)if(travelling[i].contract.Key==actor.Id){
                actor=travelling[i].trip.motion.pose;return true;
            }
            return false;
        }
    }
}
