using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Find a routable road near the district centre, including partial
        // districts at the edge of the playable grid. Prefer the nearest one.
        internal int BeatRoad(ParisCrime.District district){
            float best=1200*1200;
            int road=-1;
            for(int i=0;i<counts[1];i++){
                int id=roads[i];
                var pos=Grid.Pos(id%Grid.N,id/Grid.N);
                float d=(pos-district.Center).sqrMagnitude;
                if(d>=best||VehicleGroup(id)==0||!district.Contains(pos))continue;
                best=d;road=id;
            }
            return road;
        }
        internal int PatrolDestination(int hour){
            if(mobility!=null&&hour>=8&&hour<20){
                int beat=mobility.Patrol(hour);
                if(beat>=0)return beat;
            }
            int n=counts[1];
            return n==0?-1:roads[(int)(((long)State.Day*137+hour*47)%n)];
        }
        internal void CrashSites(List<int> list){
            list.Clear();
            for(int i=0;i<counts[1];i++)if(CrashStart(roads[i])>0)list.Add(roads[i]);
        }
        // Clinic shifts have dedicated counters. For all other employers use
        // the same people, contracts and absences as the staff roster.
        // Only civic sites are asked about, so index those once per revision.
        int onShiftRevision=-1;
        readonly Dictionary<int,List<Vector2Int>> civicShifts=new();
        internal int PresentAt(int id,int minute){
            if(Tiles[id].kind==Kind.Clinic)return Report(id).Crew.OnDuty(minute);
            if(onShiftRevision!=Revision){
                onShiftRevision=Revision;civicShifts.Clear();
                using var civic=new NativeArray<bool>(Grid.Count,Allocator.TempJob);
                var lots=civic;
                for(int j=0;j<BuildingCount;j++)lots[BuildingId(j)]=Catalog.StaffLimited(Tiles[BuildingId(j)].kind);
                using var found=new NativeStream(math.max(1,(living+CivicShiftsJob.Batch-1)/CivicShiftsJob.Batch),Allocator.TempJob);
                new CivicShiftsJob{people=residents,civic=civic,living=living,found=found.AsWriter()}.Schedule(found.ForEachCount,1).Complete();
                using var shifts=found.ToNativeArray<int3>(Allocator.Temp);
                foreach(var s in shifts){
                    if(!civicShifts.TryGetValue(s.x,out var crew))civicShifts[s.x]=crew=new();
                    crew.Add(new Vector2Int(s.y,s.z));
                }
            }
            int present=0;
            if(civicShifts.TryGetValue(id,out var hours))
                foreach(var s in hours)if(s.x<=minute&&minute<s.y)present++;
            return present;
        }
        internal bool StaffedStation(int id,int minute){
            var t=Tiles[id];
            return (t.kind==Kind.Fire||t.kind==Kind.Police||t.kind==Kind.Clinic)&&!t.mapped&&
                t.build==0&&t.connected&&t.power&&t.water&&Catalog.Funding(t)>0&&
                PresentAt(id,minute)>0&&VehicleGroup(Frontage(id))!=0;
        }
    }
    // Lists the workplace, start and end of every civic shift worked today.
    [BurstCompile]
    struct CivicShiftsJob : IJobParallelFor
    {
        internal const int Batch=16384;
        [ReadOnly] public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<bool> civic;
        [WriteOnly] public NativeStream.Writer found;
        public int living;
        public void Execute(int batch){
            found.BeginForEachIndex(batch);
            for(int i=batch*Batch,end=math.min(living,i+Batch);i<end;i++){
                var c=people[i];
                if((uint)c.Work<(uint)civic.Length&&civic[c.Work]&&!c.Absent)
                    found.Write(new int3(c.Work,c.StartMinute,c.EndMinute));
            }
            found.EndForEachIndex();
        }
    }
    public sealed partial class Transit
    {
        StreetActor curbEngine;
        // Bend the visible path of walkers around the pump and open door.
        // Preserve their journey clock, including for people leaving the fire.
        Vector3 BypassEngine(StreetActor walker){
            var p=walker.Position;
            var offset=p-curbEngine.Position;
            if(offset.sqrMagnitude>64||Abs(offset.y)>1.4f)return p;
            var forward=curbEngine.Forward;
            var right=Vector3.Cross(Vector3.up,forward);
            float along=Vector3.Dot(offset,forward),side=Vector3.Dot(offset,right);
            if(Abs(Vector3.Dot(walker.Forward,right))>.7f){
                float margin=SmoothStep(1,0,(Abs(side-.4f)-2.35f)/1.72f);
                return p+forward*(Sign(along)*Max(0,3.42f-Abs(along))*margin);
            }
            float blend=SmoothStep(1,0,(Abs(along)-3.15f)/2.74f);
            if(side< -1.5f||side>3.1f)return p;
            return p+right*((3.1f-side)*blend);
        }

        // Share one pose between traffic, the pump connections and the crew.
        internal bool EngineOnSite(out StreetActor engine){
            engine=default;
            var fire=sim.State.civic;
            var o=fire.order;
            int road=fire.fireStreet;
            if(!o.OnScene||o.id!=sim.State.Day||(uint)road>=sim.Tiles.Length||
                (uint)o.destination>=sim.Tiles.Length)return false;
            var curb=Curves.Center(sim.Tiles,road);
            var toward=Footprint.At(o.destination,sim.Tiles[o.destination]).Center-curb;
            toward.y=0;toward.Normalize();
            if(toward.sqrMagnitude<.5f)return false;
            var forward=Vector3.Cross(toward,Vector3.up);
            curb.y=Streets.Surface;
            int key=-910000000-o.id;
            engine=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Network=-1,Kind=StreetKind.Driver,
                FireRun=true,Incident=road,Tile=road,orderId=o.id,routeVersion=o.revision,callDestination=o.destination,
                ResponseBase=o.station+1,Model=6,Response=ResponseKind.Fire,
                Position=curb+toward*2.15f-forward*3.6f,Forward=forward};
            return true;
        }

        // A handful of visible responders share the physical traffic solver.
        // The incident ledger owns clearance. Camera and vehicle motion cannot change it.
        internal Func<int,int,List<Vector3>,bool> CallRoute;
        internal Func<int[],List<Vector3>,bool> EnginePath;
        readonly List<int> crashSites=new(),stations=new();
        readonly List<ThroughTraffic.Trip> calls=new();
        int callMinute=-1,callVersion=-1,callNetwork=-1;
        internal int CallCount=>calls.Count;
        internal StreetActor CallAt(int index)=>calls[index].motion.pose;
        internal void PlanCalls(int routes,float minute){
            if(CallRoute==null)return;
            if(callVersion!=sim.Revision||callNetwork!=routes){
                callVersion=sim.Revision;callNetwork=routes;callMinute=-1;
                calls.Clear();sim.CrashSites(crashSites);stations.Clear();
                
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);var t=sim.Tiles[id];
                    if(!t.mapped&&(t.kind==Kind.Fire||t.kind==Kind.Police||t.kind==Kind.Clinic))stations.Add(id);
                }
            }
            if(stations.Count==0||callMinute==(int)minute)return;
            callMinute=(int)minute;
            for(int i=calls.Count-1;i>=0;i--){
                var a=calls[i].motion.pose;
                if(!ActiveCall(a,minute)||!a.FireRun&&!sim.StaffedStation(a.ResponseBase-1,callMinute))calls.RemoveAt(i);
            }
            var fire=sim.State.civic;
            var order=fire.order;
            bool reserved=order.Active&&order.id==sim.State.Day;
            var route=order.Returning?order.inbound:order.outbound;
            int fireRoad=reserved&&route?.Length>1&&(order.arrival==0||order.Returning)?route[^1]:-1;
            if(reserved)for(int i=calls.Count-1;i>=0;i--){
                var crew=calls[i].motion.pose;
                if(!crew.FireRun&&crew.ResponseBase==order.station+1)calls.RemoveAt(i);
            }
            int beat=callMinute>=480&&callMinute<1200?sim.PatrolDestination(callMinute/60):-1;
            for(int k=-1;k<=crashSites.Count;k++){
                bool engine=k<0,patrol=k==crashSites.Count;
                int at=engine?fireRoad:patrol?beat:crashSites[k];
                if(at<0)continue;
                if(calls.Count>=3&&!engine)break;
                if(!engine&&!patrol&&sim.CrashMinutes(at,minute)<=0)continue;
                bool covered=false;
                foreach(var c in calls)if(c.motion.pose.Incident==at&&c.motion.pose.FireRun==engine)covered=true;
                if(covered)continue;
                int nearest=-1,best=int.MaxValue,group=sim.VehicleGroup(at);
                foreach(int id in stations){
                    if(engine){if(id==order.station){nearest=id;break;}continue;}
                    if(reserved&&id==order.station||patrol&&sim.Tiles[id].kind!=Kind.Police)continue;
                    int d=Abs(id%Grid.N-at%Grid.N)+Abs(id/Grid.N-at/Grid.N);
                    if(d>=best||group==0||sim.VehicleGroup(sim.Frontage(id))!=group||!sim.StaffedStation(id,callMinute))continue;
                    bool busy=false;
                    foreach(var c in calls)if(c.motion.pose.ResponseBase==id+1)busy=true;
                    if(!busy){nearest=id;best=d;}
                }
                if(nearest<0)continue;
                var trip=new ThroughTraffic.Trip();
                if(!(engine&&EnginePath!=null?EnginePath(route,trip.points):CallRoute(nearest,at,trip.points))||trip.points.Count<2)continue;
                trip.meters.Add(0);
                for(int i=1;i<trip.points.Count;i++){
                    trip.length+=Vector3.Distance(trip.points[i-1],trip.points[i]);trip.meters.Add(trip.length);
                }
                if(trip.length<4)continue;
                int key=engine?-910000000-order.id:-900000000-at;
                var kind=sim.Tiles[nearest].kind;
                var a=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Network=-1,Kind=StreetKind.Driver,
                    Patrol=patrol,FireRun=engine,Incident=at,Returning=engine&&order.Returning,
                    orderId=engine?order.id:0,routeVersion=engine?order.revision:0,callDestination=engine?order.destination:0,ResponseBase=nearest+1,Ambulance=kind==Kind.Clinic,Model=kind==Kind.Police?1:6,
                    Response=kind==Kind.Clinic?ResponseKind.Medical:kind==Kind.Fire?ResponseKind.Fire:ResponseKind.Police};
                trip.cruise=patrol?3.8f:a.Heavy?5.35f:6.1f;
                trip.motion.Start(junctions,trip.points,trip.meters,a,0);
                trip.motion.Position(trip.points,trip.meters);calls.Add(trip);
            }
        }
        internal bool ActiveCall(StreetActor a,float minute){
            if(a.FireRun){
                var order=sim.State.civic.order;
                return order.Active&&order.id==sim.State.Day&&a.orderId==order.id&&a.routeVersion==order.revision&&
                    a.Returning==order.Returning&&(order.Returning||order.arrival==0);
            }
            if(a.Patrol)return minute>=480&&minute<1200&&a.Incident==sim.PatrolDestination((int)minute/60);
            return sim.CrashMinutes(a.Incident,minute)>0;
        }
        void StageCalls(int routes,int selected){
            PlanCalls(routes,hour*60);
            foreach(var trip in calls){
                if(bodyCount>=moving.Length)break;
                if(!trip.motion.live)continue;
                moving[bodyCount++]=new Body{driver=trip.motion,path=trip.points,meters=trip.meters,
                    cruise=trip.cruise,goal=trip.length,selected=trip.motion.pose.Id==selected};
            }
        }
    }
}
