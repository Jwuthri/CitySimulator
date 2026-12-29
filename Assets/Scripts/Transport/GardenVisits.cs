using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using P=Haven.GardenPlan;

namespace Haven
{
    public sealed partial class Transit
    {
        // Resolve the same gate used by the external pedestrian network. A
        // path tree and seat reservations are shared by all visits to one lot.
        sealed class GardenRoutes
        {
            readonly P plan;
            readonly int[] parent,freeAt;
            readonly int gate;
            readonly List<int> stops=new();
            readonly Dictionary<int,Vector3[]> paths=new();
            public GardenRoutes(P p,Tile[] map,int access){
                plan=p;gate=p.Entry(map,access);
                freeAt=new int[p.rest.Count];
                parent=new int[p.cells.Length];System.Array.Fill(parent,-2);
                parent[gate]=-1;
                var queue=new Queue<int>();queue.Enqueue(gate);
                while(queue.Count!=0){
                    int i=queue.Dequeue();
                    if(i!=gate&&p.Item(i)!=P.Gate)stops.Add(i);
                    for(int d=0;d<4;d++){
                        int j=p.Next(i,d);
                        if(j<0||parent[j]!=-2||p.Closed(j))continue;
                        int key=p.Item(j);
                        if(P.Paved(key))queue.Enqueue(j);
                        else if(!P.Seating(key))continue;
                        parent[j]=i;
                    }
                }
                if(stops.Count==0)stops.Add(gate);
            }
            public void Book(GardenVisit visit){
                int id=visit.actor.Id&int.MaxValue;
                int cell=stops[id%stops.Count];
                for(int n=0;n<freeAt.Length;n++){
                    int j=(int)(((uint)n+(uint)id)%freeAt.Length);
                    if(freeAt[j]>visit.start||parent[plan.rest[j]]==-2)continue;
                    freeAt[j]=visit.end;cell=plan.rest[j];break;
                }
                if(!paths.TryGetValue(cell,out var path)){
                    var points=new List<Vector3>();
                    for(int i=cell;i>=0;i=parent[i])points.Add(plan.Center+plan.Local(i));
                    points.Add(plan.Door(gate));points.Reverse();
                    path=points.ToArray();
                    if(plan.Item(cell)==P.First+2)
                        path[^1]+=Quaternion.Euler(0,plan.Rotation(cell),0)*Vector3.forward*.697f;
                    paths[cell]=path;
                }
                visit.path=path;
                visit.seat=P.Seating(plan.Item(cell));
                if(visit.seat){
                    visit.direction=Quaternion.Euler(0,plan.Rotation(cell),0)*(plan.Item(cell)==P.First+2?Vector3.back:Vector3.right);
                }else visit.direction=(path[^2]-path[^1]).normalized;
            }
        }

        sealed class GardenVisit
        {
            public int start,end;
            public bool seat;
            public StreetActor actor;
            public Vector3[] path;
            public Vector3 direction;
            public bool Pose(float minute,out StreetActor person,out float gait){
                person=actor;gait=0;
                if(minute<start||minute>=end)return false;
                float steps=path.Length-1;
                float walk=Min((end-start)*.34f,steps*.072f);
                float dt=Min(minute-start,end-minute);
                float along=steps*Clamp01(dt/walk);
                bool back=minute>(end+start)*.5f;
                int a=Min(FloorToInt(along),path.Length-2);
                var forward=(path[a+1]-path[a]).normalized;
                person.Position=Vector3.Lerp(path[a],path[a+1],along-a);
                person.Returning=back;
                if(dt>=walk){
                    person.GardenSeat=seat;person.GardenStop=true;
                    person.Forward=direction;
                }else{
                    person.Forward=back?-forward:forward;
                    person.RouteMeter=(back?steps-along:along)*4;
                    gait=person.RouteMeter*6.4f;
                }
                return true;
            }
        }

        readonly List<GardenVisit> parkVisits=new();
        readonly Dictionary<int,GardenVisit> parkItinerary=new();
        void ScheduleGardens(){
            parkVisits.Clear();parkItinerary.Clear();
            var book=Gardens.For(sim.Tiles);
            if(!book.ActiveOn(sim.Tiles))return;
            var routes=new Dictionary<int,GardenRoutes>();
            foreach(int i in gardenCandidates){
                if(!sim.TravelPlan(i,out var c,out int slot))continue;
                var outing=c.LeisureTrip;
                bool daytime=c.Park>=0&&c.Daytime==c.Park;
                if(!daytime&&!outing.Valid)continue;
                int lot=daytime?c.Park:outing.Lot;
                ref var tile=ref sim.Tiles[lot];
                if(tile.garden==0||tile.build>0||Catalog.Funding(tile)==0)continue;
                if(tile.gardenShut)continue;
                if(!routes.ContainsKey(lot)){
                    var p=book.Get(tile.garden);
                    if(p==null||p.Error!=null||p.Entry(sim.Tiles,sim.Frontage(lot))<0)continue;
                    routes.Add(lot,new GardenRoutes(p,sim.Tiles,sim.Frontage(lot)));
                }
                var visit=new GardenVisit{
                    start=daytime?c.StartMinute:outing.Start,end=daytime?c.EndMinute:outing.End,
                    actor=new StreetActor{Kind=StreetKind.Walker,Id=c.Id,Key=c.Id,Style=StreetActor.Look(c),
                        Slot=slot,Home=c.Home,Tile=lot,VisitLot=lot,Line=-1,Outing=true}
                };
                parkVisits.Add(visit);parkItinerary[c.Id]=visit;
            }
            parkVisits.Sort((a,b)=>a.start!=b.start?a.start.CompareTo(b.start):a.actor.Id.CompareTo(b.actor.Id));
            foreach(var visit in parkVisits)routes[visit.actor.VisitLot].Book(visit);
        }
        internal void GardenCount(int lot,float minute,out int total,out int present){
            total=present=0;
            foreach(var v in parkVisits)if(v.actor.VisitLot==lot){
                total++;
                if(v.start<=minute&&v.end>minute)present++;
            }
        }
        void DrawGardens(int selected){
            float minute=hour*60;
            foreach(var v in parkVisits){
                if(v.start>minute||occupancy>=DrawCapacity||Street.Count>=DrawCapacity)break;
                if(v.actor.VisitLot==Draft||!v.Pose(minute,out var a,out float gait))continue;
                Submit(a,gait,a.Id==selected,a.Id!=selected);
            }
        }
    }
}
