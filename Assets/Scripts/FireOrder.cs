using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    // One municipal ignition can start per day. Its day is its stable incident ID.
    // Only the simulation writes milestones. Movement on screen never books a crew.
    [Serializable]
    public struct FireOrder
    {
        public int id,station,destination,revision,dispatch,eta,arrival,worked,returnDue,returned,blocked;
        public int lines;
        internal int Crew=>Clamp(lines,1,2);
        internal bool OnScene=>id>0&&arrival>0&&worked==0;
        public int[] outbound,inbound;
        internal bool Active=>id>0&&dispatch>0&&blocked==0&&returned==0;
        internal bool Returning=>Active&&worked>0;
        internal string Stage=>id==0?"No dispatch":blocked>0?worked>0?"Return blocked":"Route blocked":
            dispatch==0?"No available engine":returned>0?"Back at station":worked>0?"Returning":arrival>0?"On scene":"En route";
    }
    public sealed partial class CitySim
    {
        int dispatchCheck=-1;
        internal bool EngineRoute(int start,int end,out int[] result){
            result=null;
            if(VehicleGroup(start)==0||VehicleGroup(start)!=VehicleGroup(end))return false;
            if(start==end){result=new[]{start};return true;}
            var route=new List<int>();
            if(size==Grid.N){
                if(!TurnRules.Detour(Tiles,start,end,route))return false;
            }else{
                // Small simulation worlds use their own stride.
                var parent=new Dictionary<int,int>{{start,-1}};
                var queue=new Queue<int>();queue.Enqueue(start);
                while(queue.Count>0&&!parent.ContainsKey(end)){
                    int at=queue.Dequeue();
                    for(int d=0;d<4;d++){
                        int next=at+(d==0?size:d==1?1:d==2?-size:-1);
                        if((uint)next>=Tiles.Length||Journey.Blocks(at,next,size)!=1||parent.ContainsKey(next)||
                            Tiles[next].kind!=Kind.Road||!Catalog.CanDrive(Tiles[at],Tiles[next],d))continue;
                        parent[next]=at;queue.Enqueue(next);
                    }
                }
                if(!parent.ContainsKey(end))return false;
                for(int at=end;at!=-1;at=parent[at])route.Add(at);
                route.Reverse();
            }
            result=route.ToArray();return true;
        }
        internal static bool SameRoads(int[] a,int[] b)=>a!=null&&b!=null&&a.AsSpan().SequenceEqual(b);
        int EngineMinutes(int[] path)=>2+(((path?.Length??1)-1)*(100+operating.Traffic)+599)/600;
        void RunOrder(ref CivicLife v,int minute){
            ref var o=ref v.order;
            bool start=o.id!=v.fireDay||o.destination!=v.fireLot;
            if(start){
                o=new FireOrder{id=v.fireDay,station=v.engine,destination=v.fireLot,revision=1};
                if(v.engine<0)return;
                o.dispatch=600;
                o.lines=(uint)v.engine<Tiles.Length?Clamp(PresentAt(v.engine,600),1,2):1;
            }
            // Losing the route home cannot strand the crew on screen after containment.
            if(!o.Active){
                if(o.OnScene&&minute>=v.FireEnd)o.worked=v.FireEnd;
                return;
            }
            if(start||dispatchCheck!=Revision){
                dispatchCheck=Revision;
                int street=Frontage(o.destination),baseRoad=Frontage(o.station);
                if((uint)o.station>=Tiles.Length||Tiles[o.station].kind!=Kind.Fire||!Tiles[o.station].connected||
                   !EngineRoute(baseRoad,street,out var there)||!EngineRoute(street,baseRoad,out var back)){
                    o.blocked=start?600:minute;o.revision++;
                    if(o.arrival==0){v.engine=-1;v.minutes=0;}
                    else if(o.worked==0&&minute>=v.FireEnd)o.worked=v.FireEnd;
                    return;
                }
                v.fireStreet=street;
                if(start||!SameRoads(there,o.outbound)||!SameRoads(back,o.inbound)){
                    if(!start)o.revision++;
                    if(o.arrival==0){
                        int eta=EngineMinutes(there);
                        if(!start)eta=Max(minute-600+1,v.minutes+Max(1,eta-EngineMinutes(o.outbound)));
                        v.minutes=Min(800,eta);o.eta=600+v.minutes;
                    }
                    o.outbound=there;o.inbound=back;
                    if(o.worked>0)o.returnDue=Min(1439,o.worked+EngineMinutes(back));
                }
            }
            if(minute>=o.eta&&o.arrival==0)o.arrival=o.eta;
            if(minute>=v.FireEnd&&o.worked==0){
                o.worked=v.FireEnd;o.returnDue=Min(1439,o.worked+EngineMinutes(o.inbound));
            }
            if(o.worked>0&&minute>=o.returnDue)o.returned=o.returnDue;
        }
    }
}
