using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Non-resident journeys use the road graph, not fabricated household
    // members or a second source of demand in the economy. Populate the
    // neighborhood once, then introduce new trips on its outer streets.
    internal sealed class ThroughTraffic
    {
        internal const int Limit=160;
        internal sealed class Trip
        {
            internal readonly RoadMotion motion=new RoadMotion();
            internal readonly List<Vector3> points=new List<Vector3>(196);
            internal readonly List<float> meters=new List<float>(196);
            internal float cruise,length;
            internal void Point(Vector3 p){
                if(points.Count!=0){
                    float d=Vector3.Distance(p,points[points.Count-1]);
                    if(d<.025f)return;
                    length+=d;
                }
                points.Add(p);meters.Add(length);
            }
        }
        internal readonly Trip[] trips=new Trip[Limit];
        readonly Tile[] tiles;
        readonly MappedStreets mapped;
        Vector3 seedCenter;
        int sequence,cursor,seeding,dispatch;
        uint hash;
        static readonly int[] Delta={N,1,-N,-1};
        internal ThroughTraffic(Tile[] map){
            tiles=map;
            if(RealRegion.Active)mapped=MappedStreets.For(RealRegion.Current);
            for(int i=0;i<trips.Length;i++)trips[i]=new Trip();
        }
        internal void Reset(){
            foreach(var t in trips)t.motion.live=false;
            sequence=cursor=seeding=dispatch=0;
        }

        int RandomInt(int n){
            hash=unchecked(hash*1664525u+1013904223u);
            return (int)((hash>>8)%(uint)n);
        }

        internal static int Demand(float hour,float density){
            float peak=Clamp01(1-Min(Abs(hour-8),Abs(hour-17.4f))*.56f);
            float day=Clamp01(Min(hour-4.5f,23-hour)*.6f);
            return Min(Limit,CeilToInt((23+day*67+peak*65)*density));
        }

        readonly int[] routeCells=new int[54],routeTurns=new int[54];
        void GridRoute(Trip trip,int cell,int heading)
        {
            int incoming=heading,count=0;
            for(int i=0;i<54;i++){
                int mask=Streets.Links(tiles,cell%N,cell/N);
                int exits=mask&~(1<<(incoming^2));
                for(int d=0;d<4;d++)
                    if((exits&(1<<d))!=0&&(!Catalog.CanDrive(tiles[cell],tiles[cell+Delta[d]],d)||!TurnRules.Allowed(tiles[cell],incoming,d)))exits&=~(1<<d);
                if(exits==0)break;
                int turn=incoming;
                if((exits&(1<<incoming))==0 || RandomInt(100)<25){
                    turn=RandomInt(4);
                    while((exits&(1<<turn))==0)turn=(turn+1)&3;
                }
                routeCells[count]=cell;routeTurns[count++]=turn;
                cell+=Delta[turn];incoming=turn;
                if(tiles[cell].mapped)break;
            }
            for(int i=0;i<count;i++){
                cell=routeCells[i];int turn=routeTurns[i];incoming=i==0?heading:routeTurns[i-1];
                int steps=tiles[cell].roundabout?28:tiles[cell].connections!=0?12:turn==incoming&&!Curves.Curved(tiles[cell])&&tiles[cell].Median==0&&tiles[cell].lanes==0?1:8;
                for(int j=i==0?0:1;j<=steps;j++){
                    Curves.RouteSample(tiles,cell,incoming,turn,(float)j/steps,1.74f,out var point,out _,sequence,
                        i>=2?routeTurns[i-2]:heading,i+1<count?routeTurns[i+1]:turn);
                    trip.Point(point);
                }
            }
        }

        void RegionalRoute(Trip trip,int edge)
        {
            int back=-1;
            for(int i=0;i<110 && trip.length<900;i++){
                ref var s=ref mapped.spans[edge>>1];
                Vector3 dir=mapped.Dir(edge);
                int chosen=-1;
                float best=-10;
                for(int e=mapped.first[edge];e>=0;e=mapped.next[e]){
                    if((e>>1)==(edge>>1)||!mapped.CanDrive(e))continue;
                    ref var next=ref mapped.spans[e>>1];
                    if(Abs(s.y-next.y)>.25f)continue;
                    float dot=Vector3.Dot(dir,mapped.Dir(e));
                    if(dot<-.8f)continue;
                    float score=dot+RandomInt(190)*.01f;
                    if(score>best){best=score;chosen=e;}
                }
                int steps=CeilToInt(s.length/3);
                for(int j=i==0?0:1;j<=steps;j++){
                    mapped.Sample(back,edge,chosen,s.length*j/steps,false,0,out var p,out _);
                    trip.Point(p);
                }
                if(chosen<0)break;
                back=edge;edge=chosen;
            }
        }

        internal void Populate(JunctionNetwork network,Vector3 target,float hour,CitySim sim,int selected,bool running,StreetIndex street)
        {
            int population=sim.Stats.Population;
            if(population<30&&sequence==0)return;
            int active=0,responders=0;
            foreach(var t in trips){
                if(!t.motion.live)continue;
                if(t.motion.progress>=t.length-.01f ||
                   (t.motion.pose.Id!=selected&&(t.motion.pose.Position-target).sqrMagnitude>254*254)){
                    t.motion.live=false;continue;
                }
                active++;
                if(t.motion.pose.Urgent)responders++;
            }
            if(sequence==0||(seedCenter-target).sqrMagnitude>115*115){
                seedCenter=target;seeding=820;
            }
            bool initial=seeding>0;
            if(!initial&&!running)return;
            int demand=Demand(hour,Clamp01(population/1350f));
            if(active>=demand)seeding=0;
            int tries=initial?75:10;
            int built=0;
            while(active<demand && tries-->0 && built<(initial?7:2)){
                int id=++sequence;
                if(seeding>0)seeding--;
                int n=(int)((uint)id*173u%529);
                int x=RoundToInt(target.x/Size)+n%23-11,z=RoundToInt(target.z/Size)+n/23-11;
                if(!Inside(x,z))continue;
                int cell=Index(x,z);
                hash=Geo.Hash((uint)(cell+id*13));
                Vector3 p=Pos(x,z);
                float sq=(p-target).sqrMagnitude;
                if(sq>183*183||!initial && sq<128*128)continue;
                int dir=RandomInt(4),edge=-1;
                if(mapped!=null && (tiles[cell].mapped||tiles[cell].kind!=Kind.Road)){
                    edge=mapped.Closest(p,dir==0?Vector3.forward:dir==1?Vector3.right:dir==2?Vector3.back:Vector3.left,out _);
                    if(edge<0||!mapped.CanDrive(edge)||mapped.spans[edge>>1].length<5)continue;
                }else{
                    if(tiles[cell].kind!=Kind.Road||tiles[cell].mapped)continue;
                    int mask=Streets.Links(tiles,x,z);
                    if(mask!=5&&mask!=10)continue;
                    if(tiles[cell].design==Catalog.Pedestrian)continue;
                    dir=tiles[cell].design==Catalog.OneWay?tiles[cell].turns&3:(mask==5?0:1)+RandomInt(2)*2;
                }
                while(trips[cursor].motion.live)cursor=(cursor+1)%Limit;
                var trip=trips[cursor];
                trip.points.Clear();trip.meters.Clear();trip.length=0;
                if(edge<0)GridRoute(trip,cell,dir);
                else RegionalRoute(trip,edge);
                built++;
                if(trip.length<90)continue;
                float start=Min(trip.length*.4f,2.5f+RandomInt(90)*.1f);
                var m=trip.motion;
                m.ResetLane();m.progress=start;m.Position(trip.points,trip.meters);
                bool clear=true;
                for(int b=0;b<street.Count;b++){
                    ref var bus=ref street.Items[b];
                    if(bus.Kind==StreetKind.Bus && (bus.Position-m.pose.Position).sqrMagnitude<15*15){clear=false;break;}
                }
                foreach(var other in trips){
                    if(!other.motion.live)continue;
                    var diff=other.motion.pose.Position-m.pose.Position;
                    if(other.motion.pose.Passing && diff.sqrMagnitude<90*90){clear=false;break;}
                    if(diff.sqrMagnitude<49 && Abs(Vector3.Dot(diff,MappedStreets.Right(m.pose.Forward)))<2.6f){clear=false;break;}
                }
                if(!clear)continue;
                int key=-10000-id;
                trip.cruise=4.35f*(.85f+RandomInt(33)*.01f);
                var a=new StreetActor{Id=key,Key=key,Home=-1,Slot=-1,Kind=StreetKind.Driver,Model=RandomInt(8),
                    Position=m.pose.Position,Forward=m.pose.Forward,Tile=m.pose.Tile,Speed=trip.cruise*.7f,Network=-1};
                if(a.Model>=6){trip.cruise*=.61f;a.Speed=trip.cruise*.7f;}
                // Give local crash responses first choice of a route passing
                // the incident. Other calls use regional through journeys.
                if(responders<3){
                    int incident=0;
                    for(int j=1;j<trip.points.Count;j++){
                        int tile=MappedStreets.TileAt(trip.points[j]);
                        if(sim.CrashMinutes(tile,hour*60)>0){incident=tile;break;}
                    }
                    if(incident>0||active>=12+responders*42&&trip.length>160){
                        a.Response=(ResponseKind)(1+dispatch++%3);
                        a.Incident=incident;
                        a.Ambulance=a.Response==ResponseKind.Medical;
                        a.Model=a.Heavy?6:1;
                        trip.cruise=a.Heavy?5.35f:6.1f;
                        a.Speed=trip.cruise*.7f;
                    }
                }
                m.Start(network,trip.points,trip.meters,a,start);
                // Do not materialize on the wrong side of a stop line.
                if(m.next>0 && m.stops[m.next-1].distance>start-6){m.live=false;continue;}
                if(a.Urgent)responders++;
                active++;
            }
        }
    }
}
