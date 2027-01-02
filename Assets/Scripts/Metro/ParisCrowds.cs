using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class Passengers
    {
        // Counts in a ten minute window, grouped by source service. A rider
        // belongs to exactly one of the three alternatives after switching.
        struct Changes { internal int retry,transit,road,walk; }
        struct Connection { internal int network,from,to; internal float access; }
        struct Transfer { internal int load,board,exit; internal ulong occupied; }
        readonly Changes[][] changes=new Changes[MetroNetwork.LineCount][];
        readonly Dictionary<int,Transfer> transfers=new();
        readonly HashSet<int> receiving=new();
        readonly int[][] transferTotals=new int[Services][];
        readonly Dictionary<int,List<(int network,int stop,int count)>> transferWait=new();

        static Vector3 At(ServicePattern t,int visit){
            int tile=t.stops[PlatformIndex(t.stops.Length,visit)];
            return Grid.Pos(tile%Grid.N,tile/Grid.N);
        }

        // Station entries have no individual destination. Use a short segment
        // along the original route as a proxy. Require a useful ride in the
        // right direction, with a walkable connection at both ends.
        Connection Alternative(int source,int visit){
            var t=lines[source];
            var origin=At(t,visit);
            int last=t.stops.Length-1;
            int end=Min(visit+3,visit<last?last:2*last);
            var goal=At(t,end);
            float best=(goal-origin).magnitude;
            var result=new Connection{network=-1};
            for(int i=0;i<S;i++){
                var other=lines[i];
                if(other==null||i==source||i>=M&&other.standing==null)continue;
                for(int j=0;j<other.arrival.Length-1;j++){
                    float walk=(origin-At(other,j)).magnitude;
                    if(walk>350)continue;
                    int max=Min(other.arrival.Length-1,j+6);
                    if(!other.loop&&j<other.stops.Length-1)max=Min(max,other.stops.Length-1);
                    for(int dest=j+1;dest<=max;dest++){
                        float finish=(goal-At(other,dest)).magnitude;
                        float cost=walk+finish+28*(dest-j);
                        if(finish>350||cost>=best)continue;
                        best=cost;
                        float access=.65f+walk/72;
                        if(i>=M){
                            var e=sim.Region.entries;
                            int seconds=sim.Region.demand.Walk(e.Hub(source-M,visit),e.Hub(i-M,j));
                            if(seconds>0)access=Max(access,seconds/60f);
                        }
                        result=new Connection{network=i,from=j,to=dest,access=access};
                    }
                }
            }
            return result;
        }

        // Claim only space left after ticketed and ordinary passengers. Check
        // every segment, including the same physical seats on a bus.
        int TransferGroup(Connection c,int requested,float time){
            int i=c.network;
            if(i<0||requested==0)return 0;
            var t=lines[i];var line=services[i];
            int run=t.RunAt(c.from,time+c.access)+1;
            int row=run-line.First;
            if(row<0||line.runCount>0&&row>=line.runCount||t.Arrival(run,c.from)>time+14||
                t.Arrival(run,c.to)>=1440)return 0;
            int first=row*line.visits;
            int count=requested;
            ulong free=i<M?ulong.MaxValue>>(64-line.seats):0;
            for(int j=c.from;j<c.to;j++){
                int k=first+j,key=line.offset+k*line.words;
                transfers.TryGetValue(key,out var taken);
                if(i<M){
                    free&=~(seats[key]|taken.occupied);
                    count=Min(count,Unity.Mathematics.math.countbits(free));
                }else{
                    var flow=regular[i-M][k];
                    int reserved=0;
                    for(int w=0;w<line.words;w++)
                        reserved+=Unity.Mathematics.math.countbits(seats[key+w]&(ulong.MaxValue>>Max(0,64*(w+1)-line.seats)));
                    count=Min(count,flow.limit-Max(flow.aboard,reserved)-taken.load);
                }
                if(count<=0)return 0;
            }
            ulong mask=0;
            if(i<M)for(int a=0;a<count;a++){mask|=free&unchecked(0UL-free);free&=free-1;}
            for(int j=c.from;j<=c.to;j++){
                int key=line.offset+(first+j)*line.words;
                transfers.TryGetValue(key,out var extra);
                if(j==c.from)extra.board+=count;
                if(j==c.to)extra.exit+=count;
                else {extra.load+=count;extra.occupied|=mask;}
                transfers[key]=extra;
            }
            receiving.Add(i);
            int call=CeilToInt(t.Arrival(run,c.from));
            (transferTotals[i]??=new int[1441])[call]+=count;
            int stop=PlatformIndex(t.stops.Length,c.from);
            for(int m=CeilToInt(time+c.access);m<call;m++){
                if(!transferWait.TryGetValue(m,out var group))transferWait[m]=group=new();
                group.Add((i,stop,count));
            }
            return count;
        }

        void PlanDetours(){
            transfers.Clear();receiving.Clear();transferWait.Clear();
            foreach(var counts in transferTotals)if(counts!=null)Array.Clear(counts,0,counts.Length);
            if(sim.mobility==null)return;
            sim.mobility.ResetDiversions();
            for(int a=MetroNetwork.Editable;a<MetroNetwork.LineCount;a++){
                int i=M+a;
                var t=lines[i];
                if(t?.standing==null)continue;
                var counts=changes[a]??=new Changes[1440];
                Array.Clear(counts,0,counts.Length);
                var flow=regular[a];
                int n=t.arrival.Length;
                for(int j=0;j<n;j++){
                    var alternative=new Connection{network=-2};
                    for(int k=j;k<flow.Length;k+=n){
                        float time=t.runArrivals[k];
                        if(time<0||time>=1440)continue;
                        int diverted=flow[k].divert,again=flow[k].retry;
                        if(diverted+again==0)continue;
                        if(diverted>0&&alternative.network==-2)alternative=Alternative(i,j);
                        int ride=TransferGroup(alternative,diverted,time);
                        int last=t.stops.Length-1;
                        int dest=Min(j+3,j<last?last:2*last)%n;
                        if(ride<diverted){
                            var e=sim.Region.entries;
                            ride+=sim.mobility.Connect(e.Hub(a,j),e.Hub(a,dest),time,diverted-ride);
                        }
                        int remaining=diverted-ride;
                        // A third of the remainder seeks a car or taxi. Rotate
                        // the rounding remainder to include small cohorts.
                        int cars=(remaining+k/n%3)/3;
                        int walk=remaining-cars;
                        int start=CeilToInt(time);
                        if(remaining>0)sim.mobility.Divert(At(t,j),start,cars,walk,goal:At(t,dest));
                        for(int m=start;m<Min(start+10,1440);m++){
                            counts[m].retry+=again;counts[m].transit+=ride;
                            counts[m].road+=cars;counts[m].walk+=walk;
                        }
                    }
                }
            }
            sim.mobility.DispatchSurface();
            foreach(int i in receiving){
                var totals=transferTotals[i];
                for(int k=1;k<totals.Length;k++)totals[k]+=totals[k-1];
            }
        }

        void DispatchDetours(int i,float minute){
            var t=lines[i];
            if(t.standing!=null){
                var c=changes[i-M][Clamp(FloorToInt(minute),0,1439)];
                t.reboarded=c.retry;t.byTransit=c.transit;t.byRoad=c.road;t.onFoot=c.walk;
                t.switched=c.transit+c.road+c.walk;
            }
            if(!receiving.Contains(i))return;
            int now=Clamp(FloorToInt(minute),0,1439);
            t.boarded+=transferTotals[i][now];
            if(transferWait.TryGetValue(now,out var group))
                foreach(var item in group)if(item.network==i)t.waiting[item.stop]+=item.count;
            var l=services[i];
            for(int v=0;v<t.fleet;v++){
                float m=i<M?busMinutes[i*BusNetwork.MaxFleet+v]:minute;
                int run=t.VehicleRun(v,m);
                if(run<l.First||l.runCount>0&&run>=l.First+l.runCount)continue;
                int j=t.Visit(run,m);
                int key=l.offset+((run-l.First)*l.visits+j)*l.words;
                if(!transfers.TryGetValue(key,out var extra))continue;
                t.load[v]+=extra.load;t.occupied[v]|=extra.occupied;
                if(t.standing!=null)t.standing[v]=Max(0,t.load[v]-t.seats);
                if(m<t.Arrival(run,j)+t.Dwell(run,j)){
                    t.entered[v]+=extra.board;t.exited[v]+=extra.exit;
                }
            }
        }
    }

    internal sealed partial class ParisMobility
    {
        readonly List<(Vector3 at,int road,int walk,Vector3? goal)>[] diversions=new List<(Vector3,int,int,Vector3?)>[1440];
        internal int DailyPickups,DailyWalks;
        internal void ResetDiversions(){
            DailyPickups=DailyWalks=0;ResetConnections();
            foreach(var row in diversions)row?.Clear();
            minute=-1;
        }
        internal void Divert(Vector3 at,int start,int road,int walk,bool fromBus=false,Vector3? goal=null){
            if(!fromBus){DailyPickups+=road;DailyWalks+=walk;}
            for(int m=start;m<Min(1440,start+10);m++)
                (diversions[m]??=new List<(Vector3,int,int,Vector3?)>()).Add((at,road,walk,goal));
        }
        internal int RoadSwitches,WalkSwitches;
        internal readonly Dictionary<int,int> pickupTraffic=new();
        void ApplyDiversions(int now){
            RoadSwitches=WalkSwitches=0;
            pickupTraffic.Clear();
            StationPressure(now);
            BikeSwitches=0;
            bikeChoices.Reset();
            if((uint)now>=1440||diversions[now]==null)return;
            foreach(var d in diversions[now]){
                int bikes=d.goal.HasValue?bikeChoices.Take(d.at,d.goal.Value,d.road):0;
                int cars=d.road-bikes;
                BikeSwitches+=bikes;RoadSwitches+=cars;WalkSwitches+=d.walk;
                if(cars>0){
                    int pressure=Min(18,CeilToInt(cars*.65f));
                    Add(d.at,260,pressure,0,pickupTraffic);
                    hotspots.Add((d.at,pressure,pressure));
                }
            }
        }
        // Displaced riders can still be walking after the event clears,
        // or after missing an ordinary rush-hour train. Only populate
        // streets within the 300 m catchment plus the 202 m camera radius.
        internal bool HasWalkers(Vector3 focus){
            if(active>0||NearSurface(focus))return true;
            if(AffectedTrains>0)foreach(var train in disruptions)
                if(minute>=train.start&&minute<train.end&&(train.station-focus).sqrMagnitude<602*602)return true;
            if(WalkSwitches==0||(uint)minute>=1440||diversions[minute]==null)return false;
            foreach(var d in diversions[minute])
                if(d.walk>0&&(d.at-focus).sqrMagnitude<502*502)return true;
            return false;
        }
        float WalkingDiversions(Vector3 p){
            if(WalkSwitches==0||(uint)minute>=1440)return 0;
            float extra=0;
            foreach(var d in diversions[minute])
                extra+=d.walk*.005f*Clamp01(1-(d.at-p).sqrMagnitude/90000);
            return Min(.8f,extra);
        }
    }
}
