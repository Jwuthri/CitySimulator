using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    [System.Serializable] internal struct Pickup{
        public int depot,lot,units;
        public bool arrears;
    }
    [System.Serializable] internal sealed class WasteDay{
        public int day;
        public long opening,newWaste,backlog,overflow;
        public Pickup[] loads;
        internal long Collected{
            get{long total=0;foreach(var stop in loads)total+=stop.units;return total;}
        }
    }

    public sealed partial class Transit
    {
        // Dispatch is the allocation ledger. Animation never changes these
        // quantities, even if a route is off screen or the clock jumps.
        internal const int Payload=60;
        internal sealed class CollectionRun
        {
            internal int depot,units,shift=-1;
            internal readonly List<int> lots=new(),loads=new();
            internal ThroughTraffic.Trip trip;
        }
        readonly List<CollectionRun> collections=new();
        internal static void Manifest(Pickup[] pickups,List<CollectionRun> result){
            result.Clear();
            var final=new Dictionary<int,CollectionRun>();
            foreach(var stop in pickups){
                int quantity=stop.units;
                while(quantity>0){
                    if(!final.TryGetValue(stop.depot,out var run)||run.units==Payload){
                        final[stop.depot]=run=new CollectionRun{depot=stop.depot};
                        result.Add(run);
                    }
                    int take=Min(Payload-run.units,quantity);
                    run.units+=take;quantity-=take;
                    if(run.lots.Count==0||run.lots[^1]!=stop.lot){run.lots.Add(stop.lot);run.loads.Add(run.units);}
                    else run.loads[^1]=run.units;
                }
            }
        }
        void IndexCollection()=>Manifest(sim.Dispatch,collections);
        void StageCollection(int selected,Vector3 target){
            if(FreightRoute==null||hour<6||hour>=18)return;
            int built=0,count=0;
            for(int i=0;i<collections.Count;i++){
                var run=collections[i];
                if(sim.Tiles[run.depot].kind!=Kind.Waste||Catalog.ReadyCapacity(sim.Tiles[run.depot])<=0)continue;
                int key=-800000000-i;
                if(bodyCount>=moving.Length)break;
                if(count>=12&&selected!=key)continue;
                float hours=(hour-6-i%8*.12f)/10.8f;
                if(hours<0||hours>=1)continue;
                float leg=hours*(run.lots.Count+1);
                int shift=FloorToInt(leg);
                bool back=shift==run.lots.Count;
                int from=shift==0?run.depot:run.lots[shift-1],to=back?run.depot:run.lots[shift];
                if(selected!=key&&(Curves.Center(sim.Tiles,from)-target).sqrMagnitude>500*500&&
                    (Curves.Center(sim.Tiles,to)-target).sqrMagnitude>500*500)continue;
                float t=Clamp01((leg-shift)/.91f);
                var trip=run.trip??=new ThroughTraffic.Trip();
                if(shift!=run.shift){
                    if(built++>=1)continue;
                    run.shift=shift;trip.length=0;trip.points.Clear();trip.meters.Clear();

                    if(!FreightRoute(from,to,trip.points))continue;
                    trip.meters.Add(0);
                    for(int j=1;j<trip.points.Count;j++){
                        trip.length+=Vector3.Distance(trip.points[j-1],trip.points[j]);trip.meters.Add(trip.length);
                    }
                    if(trip.length<3)continue;
                    var truck=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=6,Network=-1,
                        Collecting=true,CollectionDepot=run.depot,FreightFrom=from,FreightTo=to,Returning=back,
                        FreightCases=shift==0?0:run.loads[shift-1],FreightArrival=back?0:run.loads[shift]-(shift==0?0:run.loads[shift-1])};
                    trip.motion.Start(junctions,trip.points,trip.meters,truck,trip.length*t);
                    trip.motion.Position(trip.points,trip.meters);
                }
                if(trip.length<3||!trip.motion.live)continue;
                // Only service the scheduled address, never a red light or queue.
                trip.motion.pose.PickupProgress=!back&&trip.motion.progress>=trip.length-.35f?
                    InverseLerp(.91f,1,leg-shift):0;
                float distance=trip.length*t;
                moving[bodyCount++]=new Body{driver=trip.motion,path=trip.points,meters=trip.meters,
                    cruise=Clamp(trip.length*(run.lots.Count+1)/35380+.48f*Max(0,distance-trip.motion.progress),.35f,4.7f),
                    goal=distance,selected=selected==key};
                count++;
            }
        }
    }
}
