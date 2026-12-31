using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<int> diversionCells=new(96);
        // Retain the incoming edge for the first turn. A blocked cul-de-sac
        // still has timed access under marshal control.
        bool DiversionLane(int source,int end,int heading,List<Vector3> output){
            if(source==end||tiles[source].kind!=Kind.Road||tiles[end].kind!=Kind.Road)return false;
            if(tiles[source].mapped&&tiles[end].mapped&&buses.measured!=null)
                return buses.MeasuredJourney(source,end,false,output,traffic.Conditions);
            int prev=Junction.Neighbour(source,heading^2);
            if((uint)prev>=Count||!Curves.Connected(tiles,source,heading^2))return false;
            var cells=diversionCells;cells.Clear();cells.Add(prev);cells.Add(source);
            if(!rail.RoadPath(source,end,cells,conditions:traffic.Conditions)||cells.Count<3)return false;
            // Generate the same lane, median and curve samples as new trips.
            // Start on a straight section. The next turn has room for a signal.
            if(CommuteDirection(source,cells[2])!=heading)return false;
            for(int j=2;j<cells.Count-1;j++)
                if(traffic.Conditions.Avoid(cells[j]))return false;
            cells.RemoveAt(0);
            return RoadLeg(output,source,end,true,false,cells);
        }
    }

    public sealed partial class Transit
    {
        internal System.Func<int,int,int,List<Vector3>,bool> Bypass;
        readonly List<Vector3> detour=new(160);
        int inspectBudget,routeBudget;
        internal int Diversions{get;private set;}
        internal bool DiversionPath(Citizen person,bool back,Outing outing,List<Vector3> output){
            if(!active.TryGetValue(person.Id,out var j))j=pin;
            if(j.id!=person.Id||!j.drive.live||!j.drive.pose.Diverted||!j.Matches(person.Daytime,back,outing))return false;
            output.Clear();output.AddRange(j.path);
            return true;
        }
        static Vector3 Along(List<Vector3> path,List<float> meters,float at,out int next){
            int i=meters.BinarySearch(at);
            next=Clamp(i<0?~i:i,1,path.Count-1);
            return Vector3.Lerp(path[next-1],path[next],InverseLerp(meters[next-1],meters[next],at));
        }
        // One new search per frame. Resample long, compressed straight sections
        // as well as bends. Never change the current position, charge, ticket,
        // pickup, parking reservation or destination in order to dodge a queue.
        internal bool Divert(RoadMotion car,List<Vector3> path,List<float> meters,int last,
            List<float> costs=null,bool test=false){
            if(Bypass==null||!Conditions.Restricted||last<1||car.entering||car.pose.Passing||car.pose.Urgent||
               car.AtJunction(junctions)||!test&&(inspectBudget<=0||routeBudget<=0))return false;
            if(!test&&car.checkedVersion==Conditions.Restrictions&&car.inspectAfter>car.progress)return false;
            if(meters[last]-car.progress<45)return false;
            inspectBudget--;car.checkedVersion=Conditions.Restrictions;car.inspectAfter=car.progress+54;
            int end=MappedStreets.TileAt(path[last]);
            float limit=Min(car.progress+185,meters[last]-7);
            float obstruction=-1;
            for(float at=car.progress+12;at<limit;at+=5){
                int tile=MappedStreets.TileAt(Along(path,meters,at,out _));
                if(tile!=end&&Conditions.Avoid(tile)){obstruction=at;break;}
            }
            if(obstruction<0)return false;
            Vector3 join=default,forward=default;
            int first=-1,source=-1,heading=-1;
            for(float at=car.progress+9;at<obstruction-19;at+=2){
                var p=Along(path,meters,at,out int j);
                int id=MappedStreets.TileAt(p);
                ref var road=ref sim.Tiles[id];
                if(road.kind!=Kind.Road||Conditions.Avoid(id)||road.slip!=0||road.roundabout)continue;
                var dir=(path[j]-path[j-1]).normalized;
                if(!road.mapped&&(Curves.Curved(road)||LaneConnections.JunctionPath(road)||
                   Abs(Vector3.Dot(p-Pos(id%N,id/N),dir))>1.25f))continue;
                first=j;source=id;join=p;forward=dir;
                heading=Abs(dir.z)>Abs(dir.x)?dir.z>0?0:2:dir.x>0?1:3;
                break;
            }
            if(first<0)return false;
            routeBudget--;detour.Clear();
            if(!Bypass(source,end,heading,detour)||detour.Count<2)return false;
            int cut=0;
            while(cut<detour.Count&&Vector3.Dot(detour[cut]-join,forward)<3){
                if((detour[cut]-join).sqrMagnitude>10*10)return false;
                cut++;
            }
            if(cut>=detour.Count||Vector3.Dot((detour[cut]-join).normalized,forward)<.94f||
               (detour[^1]-path[last]).sqrMagnitude>7*7)return false;
            if((detour[^1]-path[last]).sqrMagnitude<.01f)detour.RemoveAt(detour.Count-1);
            detour.Add(path[last]);
            float length=0;
            var prev=join;
            for(int i=cut;i<detour.Count;i++){
                float span=Vector3.Distance(prev,detour[i]);
                int steps=Max(1,CeilToInt(span/4));
                for(int j=1;j<=steps;j++){
                    int cell=MappedStreets.TileAt(Vector3.Lerp(prev,detour[i],(float)j/steps));
                    if(cell!=end&&Conditions.Avoid(cell))return false;
                }
                length+=span;prev=detour[i];
            }
            if(length<1||length>2.6f*(meters[last]-meters[first-1])+64)return false;
            float kept=meters[first-1]+Vector3.Distance(join,path[first-1]);
            float start=0,finish=0;
            if(costs!=null){
                start=Lerp(costs[first-1],costs[first],InverseLerp(meters[first-1],meters[first],kept));
                finish=costs[last];
            }
            // Commit only after the entire replacement has passed validation.
            int remove=last-first+1;
            path.RemoveRange(first,remove);meters.RemoveRange(first,remove);costs?.RemoveRange(first,remove);
            if(kept-meters[first-1]>.015f){
                path.Insert(first,join);meters.Insert(first,kept);costs?.Insert(first,start);first++;
            }
            detour.RemoveRange(0,cut);
            path.InsertRange(first,detour);
            for(int j=first;j<first+detour.Count;j++){
                float dist=meters[j-1]+Vector3.Distance(path[j-1],path[j]);
                meters.Insert(j,dist);
                costs?.Insert(j,j==first+detour.Count-1?finish:Lerp(start,finish,(dist-kept)/length));
            }
            for(int j=first+detour.Count;j<path.Count;j++)
                meters[j]=meters[j-1]+Vector3.Distance(path[j-1],path[j]);
            junctions.Collect(path,meters,car.stops);
            car.next=0;
            while(car.next<car.stops.Count&&car.stops[car.next].distance<car.progress+RoadMotion.Nose(car.pose)-.04f)car.next++;
            car.committed=car.request=-1;car.ResetLane();
            car.pose.Diverted=true;
            Diversions++;
            return true;
        }
    }
}
