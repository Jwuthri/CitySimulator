using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Transit
    {
        // Dispatch a representative pickup to an address that actually
        // received collection from this station. The daily ledger remains
        // authoritative regardless of where the player points the camera.
        sealed class CollectionRun
        {
            internal int depot,lot,shift=-1;
            internal ThroughTraffic.Trip trip;
        }
        readonly List<CollectionRun> collections=new();
        void IndexCollection(){
            collections.Clear();
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);
                ref var tile=ref sim.Tiles[id];
                if(tile.kind==Kind.Waste&&tile.collectionStop>0)
                    collections.Add(new CollectionRun{depot=id,lot=tile.collectionStop-1});
            }
        }
        void StageCollection(int selected,Vector3 target){
            if(FreightRoute==null||hour<6||hour>=18)return;
            int built=0,count=0;
            foreach(var run in collections){
                if(bodyCount>=moving.Length||count>=8)break;
                int key=-800000000-run.depot;
                if(selected!=key&&(Curves.Center(sim.Tiles,run.depot)-target).sqrMagnitude>500*500&&
                    (Curves.Center(sim.Tiles,run.lot)-target).sqrMagnitude>500*500)continue;
                float minute=hour*60-360;
                int shift=FloorToInt(minute/60);
                bool back=(shift&1)==1;
                float t=Repeat(minute,60)/48;
                if(t>=1)continue;
                var trip=run.trip??=new ThroughTraffic.Trip();
                if(shift!=run.shift){
                    if(built++>=1)continue;
                    run.shift=shift;trip.length=0;trip.points.Clear();trip.meters.Clear();
                    int from=back?run.lot:run.depot,to=back?run.depot:run.lot;
                    if(!FreightRoute(from,to,trip.points))continue;
                    trip.meters.Add(0);
                    for(int j=1;j<trip.points.Count;j++){
                        trip.length+=Vector3.Distance(trip.points[j-1],trip.points[j]);trip.meters.Add(trip.length);
                    }
                    if(trip.length<3)continue;
                    var truck=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=6,Network=-1,
                        Collecting=true,FreightFrom=from,FreightTo=to,Returning=back};
                    trip.motion.Start(junctions,trip.points,trip.meters,truck,trip.length*t);
                    trip.motion.Position(trip.points,trip.meters);
                }
                if(trip.length<3||!trip.motion.live)continue;
                float distance=trip.length*t;
                moving[bodyCount++]=new Body{driver=trip.motion,path=trip.points,meters=trip.meters,
                    cruise=Clamp(trip.length/2880+.48f*Max(0,distance-trip.motion.progress),.35f,4.7f),
                    goal=distance,selected=selected==key};
                count++;
            }
        }
    }
}
