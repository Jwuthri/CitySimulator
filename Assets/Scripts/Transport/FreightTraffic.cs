using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim {
        internal int ReceivingPoint(int lot,out int steps)=>ShopAccess.Receive(lot,Frontage(lot),sites,map,size,out steps);
        internal int LoadingPoint(int front,out int steps)=>Journey.Loading(front,sites,map,size,out steps);
    }
    public sealed partial class Mayor
    {
        bool BuildFreightRoute(int factory,int shop,List<Vector3> path)
        {
            int a=AccessStreet(factory),b=sim.LoadingPoint(AccessStreet(shop),out _);
            return a>=0 && b>=0 && a!=b && RoadLeg(path,a,b,true) && path.Count>1;
        }

        // Prefer a truck already moving. Advancing to a future loading time
        // is a deliberate player action, just like following a commuter.
        int NextFreight(Operations report,float minute)
        {
            int best=-1,first=1441;
            for(int k=report.FreightHead;k>0;){
                int i=k-1;
                var d=sim.DeliveryAt(i);
                k=report.Kind==Kind.Industry?d.NextFactory:d.NextShop;
                if(d.Unload<=minute || d.Departure>=first)continue;
                first=d.Departure;best=i;
            }
            return best;
        }

        bool WatchFreight(int lot,int shipment=-1)
        {
            int i=shipment>=0?shipment:NextFreight(sim.Report(lot),localTime*60);
            if(i<0){Notify("No further shipments today");return false;}
            var d=sim.DeliveryAt(i);
            float minute=Max(localTime*60,d.Departure+.02f);
            if(!traffic.PreviewFreight(i,minute,FastRouteRevision,out var truck)){
                Notify("No separate truck route to this address");return false;
            }
            localTime=minute/60;fastDays=false;
            Meet(truck);FollowStreet();SetSpeed(1);
            focus=goal;angle=goalAngle;tilt=goalTilt;distance=goalDistance;PlaceCamera();
            return true;
        }
    }

    public sealed partial class Transit
    {
        internal Func<int,int,List<Vector3>,bool> FreightRoute,ReservedFreightRoute;
        // Share the existing local traffic budget. Only these paths and
        // motions are materialized. The simulation owns all cargo and ETAs.
        const int TruckCount=5;
        sealed class Truck
        {
            internal int shipment=-1;
            internal Delivery manifest;
            internal readonly ThroughTraffic.Trip trip=new ThroughTraffic.Trip();
        }
        readonly Truck[] trucks=new Truck[TruckCount];
        int freightVersion=-1,freightCursor;
        float freightMinute=-1;
        // Share the last live pose with the curb renderer. A route ends on
        // the carriageway, several metres from the centre of a loading bay.
        readonly Dictionary<int,(StreetActor pose,int until)> approaches=new();
        readonly List<int> clearApproaches=new();
        float DockVan(in Delivery d,float elapsed,ref Vector3 position,ref Vector3 forward){
            if(!approaches.TryGetValue(d.TruckId,out var join)||join.until!=d.Unload+4)return elapsed;
            var from=join.pose;
            Vector3 delta=position-from.Position;
            float length=delta.magnitude;
            if(length<.15f)return elapsed;
            float duration=Clamp(length/2.35f,1.5f,30);
            float time=elapsed*60/duration;
            if(Vector3.Dot(from.Forward,forward)<-.4f)forward=-forward;
            if(time<1){
                float t=SmoothStep(0,1,time),u=1-t;
                var first=from.Position+from.Forward*Min(3,length*.33f);
                var last=position-forward*Min(3,length*.33f);
                var tangent=u*u*(first-from.Position)+2*t*u*(last-first)+t*t*(position-last);
                position=u*u*u*from.Position+3*t*u*u*first+3*t*t*u*last+t*t*t*position;
                if(tangent.sqrMagnitude>.001f)forward=tangent.normalized;
            }
            return elapsed-duration/60;
        }


        void ResetFreight(float minute)
        {
            bool jump=minute<freightMinute-.001f||minute>freightMinute+.05f;
            if(freightVersion!=sim.Revision||jump){
                freightVersion=sim.Revision;
                approaches.Clear();
                foreach(var truck in trucks){
                    if(truck==null||truck.shipment<0)continue;
                    if(!jump&&truck.shipment<sim.DeliveryCount){
                        var d=sim.DeliveryAt(truck.shipment);var prior=truck.manifest;
                        // Keep the live driver and let Divert replace only the
                        // path ahead after a closure on this same consignment.
                        if(d.Factory==prior.Factory&&d.Shop==prior.Shop&&d.Departure==prior.Departure&&
                           d.Cases==prior.Cases&&d.Bay==prior.Bay&&d.Arrival==prior.Arrival)continue;
                    }
                    truck.shipment=-1;
                }
            }
            freightMinute=minute;
        }

        Truck LoadTruck(int index,int slot,float minute)
        {
            var truck=trucks[slot]??=new Truck();
            var trip=truck.trip;
            truck.shipment=-1;
            var d=sim.DeliveryAt(index);
            trip.points.Clear();trip.meters.Clear();
            if(d.Bay>0&&ReservedFreightRoute!=null){
                if(sim.ReceivingPoint(d.Shop,out _)!=d.Bay-1||!ReservedFreightRoute(d.Factory,d.Bay-1,trip.points))return null;
            }else if(!FreightRoute(d.Factory,d.Shop,trip.points))return null;
            trip.length=0;trip.meters.Add(0);
            for(int j=1;j<trip.points.Count;j++){
                trip.length+=Vector3.Distance(trip.points[j-1],trip.points[j]);
                trip.meters.Add(trip.length);
            }
            if(trip.length<3)return null;
            int key=d.TruckId;
            var a=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=6,Network=-1,
                FreightFrom=d.Factory,FreightTo=d.Shop,FreightCases=d.Cases,FreightArrival=d.Arrival};
            float position=trip.length*InverseLerp(d.Departure,d.Unload,minute);
            trip.motion.Start(junctions,trip.points,trip.meters,a,position);
            trip.motion.Position(trip.points,trip.meters);
            truck.manifest=d;truck.shipment=index;
            return truck;
        }

        internal bool PreviewFreight(int index,float minute,int routes,out StreetActor actor)
        {
            actor=default;
            if(FreightRoute==null || (uint)index>=sim.DeliveryCount)return false;
            Signals(routes);
            ResetFreight(minute);
            for(int j=0;j<trucks.Length;j++){
                if(trucks[j]?.shipment!=index)continue;
                actor=trucks[j].trip.motion.pose;return true;
            }
            var chosen=LoadTruck(index,0,minute);
            if(chosen==null)return false;
            actor=chosen.trip.motion.pose;return true;
        }

        void StageFreight(int selected,Vector3 target)
        {
            if(FreightRoute==null)return;
            float minute=hour*60;
            ResetFreight(minute);
            if(approaches.Count>0){
                clearApproaches.Clear();
                foreach(var pair in approaches)if(pair.Value.until<=minute)clearApproaches.Add(pair.Key);
                foreach(int key in clearApproaches)approaches.Remove(key);
            }
            int count=sim.DeliveryCount;
            if(count==0)return;
            int free=-1;
            for(int j=0;j<trucks.Length;j++){
                var truck=trucks[j];
                if(truck!=null && truck.shipment>=0){
                    var a=truck.trip.motion.pose;
                    var load=truck.manifest;
                    if(load.Bay>0&&minute>=load.Unload&&minute-load.Unload<=.05f)
                        approaches[load.TruckId]=(a,load.Unload+4);
                    if(!load.OnRoad(minute) ||
                        a.Id!=selected && (a.Position-target).sqrMagnitude>550*550)truck.shipment=-1;
                }
                if(truck==null||truck.shipment<0)free=j;
            }
            // Never scan every order in a large city or build more than
            // one new route in a frame. Skip loads far from both terminals.
            if(free>=0)for(int n=0;n<Min(48,count);n++){
                if(freightCursor>=count)freightCursor=0;
                int index=freightCursor++;
                var d=sim.DeliveryAt(index);
                if(!d.OnRoad(minute))continue;
                bool duplicate=false;
                for(int k=0;k<trucks.Length;k++)if(trucks[k]?.shipment==index){duplicate=true;break;}
                if(duplicate)continue;
                var start=Curves.Center(sim.Tiles,d.Factory);var end=Curves.Center(sim.Tiles,d.Shop);
                if((start-target).sqrMagnitude>440*440 && (end-target).sqrMagnitude>440*440)continue;
                var fresh=LoadTruck(index,free,minute);
                if(fresh!=null){
                    var position=fresh.trip.motion.pose.Position;
                    for(int b=0;b<bodyCount;b++)if((position-moving[b].driver.pose.Position).sqrMagnitude<36)fresh.shipment=-1;
                    if(!CityRendering.PriorClock){
                        if(CoachNear(position,81))fresh.shipment=-1;
                    }else for(int b=0;b<Street.Count;b++)if(Street.Items[b].Kind==StreetKind.Bus &&
                       (position-Street.Items[b].Position).sqrMagnitude<81)fresh.shipment=-1;
                }
                break;
            }
            for(int j=0;j<trucks.Length&&bodyCount<moving.Length;j++){
                var truck=trucks[j];
                if(truck==null||truck.shipment<0)continue;
                var d=sim.DeliveryAt(truck.shipment);
                var trip=truck.trip;
                if(Divert(trip.motion,trip.points,trip.meters,trip.points.Count-1))trip.length=trip.meters[^1];
                float targetDistance=trip.length*InverseLerp(d.Departure,d.Unload,minute);
                float scheduled=trip.length/(60*(d.Unload-d.Departure));
                float catchup=Max(0,targetDistance-trip.motion.progress)*.48f;
                moving[bodyCount++]=new Body{driver=trip.motion,path=trip.points,meters=trip.meters,
                    cruise=Clamp(scheduled+catchup,.35f,5.2f),goal=targetDistance,selected=trip.motion.pose.Id==selected};
            }
        }
    }
}
