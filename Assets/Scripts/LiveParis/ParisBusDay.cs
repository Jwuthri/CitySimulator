using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable] internal sealed class ParisBusDay
    {
#pragma warning disable 0649
        [Serializable] internal sealed class Group {
            public string group,agency;
            public float ratio,saturday;
        }
        [Serializable] internal sealed class Pattern {
            public string group;
            public int direction;
            public int[] xy,lane,offset,departures;
            [NonSerialized] internal float[] homes,jobs;
            [NonSerialized] internal int[] signal,road;
            [NonSerialized] internal List<Run> trips=new();
            internal int Count=>offset.Length;
        }
        public Pattern[] patterns;
        public Group[] groups;
#pragma warning restore 0649
        internal sealed class Run {
            internal int start,hour;
            internal int[] reserved,enter,leave;
            internal int[] at,load;
            internal Run(int t,int n){
                start=t;hour=t/3600;
                reserved=new int[n];enter=new int[n];leave=new int[n];at=new int[n];load=new int[n];
            }
        }
        internal readonly Dictionary<string,List<Pattern>> routes=new();
        internal readonly Dictionary<string,Group> lookup=new();
        internal static ParisBusDay Load(){
            var b=new ParisBusDay();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Regions","ParisBusDay.json")),b);
            foreach(var g in b.groups)b.lookup.Add(g.group,g);
            foreach(var p in b.patterns){
                if(p.Count<2||p.xy.Length!=2*p.Count||p.lane.Length!=p.Count-1)throw new InvalidDataException("Bus pattern");
                if(!b.routes.TryGetValue(p.group,out var list))b.routes[p.group]=list=new();
                p.trips=new List<Run>();
                p.jobs=new float[p.Count];p.homes=new float[p.Count];
                p.signal=new int[p.Count];p.road=new int[p.Count];
                list.Add(p);
            }
            return b;
        }
    }

    internal sealed partial class ParisMobility
    {
        readonly ParisBusDay fleet=ParisBusDay.Load();
        internal bool ArchiveBus=>date.Year==2026&&date.Month==5&&date.Day==2;
        internal int busVehicles,busAboard,busLeft,busBunched,busDwell,busExit,busEntry,busSignals,busPriority,busSwitched;
        readonly Dictionary<(int,int,int),List<(ParisBusDay.Pattern p,int a,int b)>> pairs=new();
        internal readonly Dictionary<int,int> busQueues=new();
        internal int BusQueue(int tile)=>busQueues.TryGetValue(tile,out int n)?n:0;
        internal void Catchments(){
            var land=new Dictionary<int,(int home,int job)>();
            for(int i=0;i<city.BuildingCount;i++){
                int id=city.BuildingId(i);var t=city.Tiles[id];
                int key=Block((id%Grid.N)*16,(id/Grid.N)*16);
                land.TryGetValue(key,out var n);
                land[key]=(n.home+(t.kind==Kind.Homes?t.people:0),n.job+Catalog.FilledJobs(t));
            }
            var signals=city.Region.signals;
            var arms=new List<int>();
            foreach(var p in fleet.patterns){
                p.trips.Clear();
                for(int j=0;j<p.Count;j++){
                    int x=p.xy[2*j],z=p.xy[2*j+1];
                    int a=0,b=0;
                    for(int u=-1;u<=1;u++)for(int v=-1;v<=1;v++)
                        if(land.TryGetValue(Block(x+128*u,z+128*v),out var n)){a+=n.home;b+=n.job;}
                    p.homes[j]=1+Min(3,Sqrt(a/350f));p.jobs[j]=1+Min(3,Sqrt(b/350f));
                    p.signal[j]=p.road[j]=-1;
                    if(x<0||z<0||x>8176||z>8176)continue;
                    int col=RoundToInt(x/16f),row=RoundToInt(z/16f),best=30;
                    for(int dx=-2;dx<=2;dx++)for(int dz=-2;dz<=2;dz++){
                        if((uint)(col+dx)>=Grid.N||(uint)(row+dz)>=Grid.N)continue;
                        int tile=Grid.Index(col+dx,row+dz),d=dx*dx+dz*dz;
                        if(d<best&&city.Tiles[tile].kind==Kind.Road){best=d;p.road[j]=tile;}
                    }
                    if(signals==null||j==p.Count-1)continue;
                    arms.Clear();var pt=new Vector3(x,0,z);signals.Nearby(pt,85,arms);
                    float nearest=85*85;
                    foreach(int k in arms){
                        var arm=signals.Arms[k];float range=(arm.center-pt).sqrMagnitude;
                        if(arm.sign==RoadSign.Lights&&range<nearest){nearest=range;p.signal[j]=k;}
                    }
                }
            }
        }
        // Dated GTFS trips include the prior service day's after-midnight departures.
        // Other dates keep their own frequency and use the common pattern per direction.
        internal void ScheduleBuses(ParisDemand.Surface line,LineDay d){
            if(!fleet.routes.TryGetValue(line.group,out var paths))return;
            var quota=(int[])d.runs.Clone();
            Array.Clear(d.runs,0,24);
            if(ArchiveBus){
                var available=new int[24];
                foreach(var p in paths)foreach(int t in p.departures)available[t/3600]++;
                for(int h=0;h<24;h++){
                    int usual=line.runs[city.Region.entries.Category*24+h];
                    quota[h]=usual==0?available[h]:RoundToInt(available[h]*quota[h]/(float)usual);
                }
                foreach(var p in paths)foreach(int t in p.departures){
                    int h=t/3600;
                    if(d.runs[h]>=quota[h])continue;
                    p.trips.Add(new ParisBusDay.Run(t,p.Count));d.runs[h]++;
                }
            }else{
                ParisBusDay.Pattern a=null,b=null;
                foreach(var p in paths){
                    if(p.direction==0&&(a==null||p.departures.Length>a.departures.Length))a=p;
                    if(p.direction!=0&&(b==null||p.departures.Length>b.departures.Length))b=p;
                }
                for(int h=0;h<24;h++)for(int j=0;j<quota[h];j++){
                    var p=(j%2==0?a:b)??a??b;
                    p.trips.Add(new ParisBusDay.Run(3600*h+(int)((j+.5)*3600/quota[h]),p.Count));d.runs[h]++;
                }
            }
        }
        static int FirstRun(ParisBusDay.Pattern p,int start){
            int lo=0,hi=p.trips.Count;
            while(lo<hi){int m=(lo+hi)/2;if(p.trips[m].start<start)lo=m+1;else hi=m;}
            return lo;
        }
        int ReserveBus(int i,int from,int to,float minute,float ready,int wanted){
            var l=Data.lines[i];
            if(!pairs.TryGetValue((i,from,to),out var choices)){
                pairs[(i,from,to)]=choices=new();
                var start=city.Region.hubs[from].point;var end=city.Region.hubs[to].point;
                foreach(var p in fleet.routes[l.group]){
                    int a=-1,b=-1;float best=420*420,exit=420*420;
                    for(int j=0;j<p.Count;j++){
                        var stop=new Vector2(p.xy[2*j],p.xy[2*j+1]);
                        float dist=(stop-start).sqrMagnitude;
                        if(dist<best&&j<p.Count-1){a=j;best=dist;}
                    }
                    if(a<0)continue;
                    for(int j=a+1;j<p.Count;j++){
                        float dist=(new Vector2(p.xy[2*j],p.xy[2*j+1])-end).sqrMagnitude;
                        if(dist<exit){exit=dist;b=j;}
                    }
                    if(b>a)choices.Add((p,a,b));
                }
            }
            int left=wanted;
            foreach(var (p,a,b) in choices){
                int index=FirstRun(p,CeilToInt(ready*60)-p.offset[a]);
                if(index==p.trips.Count)continue;
                var trip=p.trips[index];
                if(trip.start+p.offset[a]>(minute+15)*60||trip.start+p.offset[b]>=86400)continue;
                int free=l.Seats;
                for(int j=a;j<b;j++)free=Min(free,l.Seats-trip.reserved[j]);
                int take=Min(free,left);
                if(take<=0)continue;
                for(int j=a;j<b;j++)trip.reserved[j]+=take;
                trip.enter[a]+=take;trip.leave[b]+=take;
                surface[i].transfers[trip.hour]+=take;
                left-=take;busTransfers+=take;timedWalks+=take;
                if(left==0)break;
            }
            return wanted-left;
        }
        internal void DispatchSurface(){
            if(surface==null)return;
            busLeft=busBunched=busDwell=busExit=busEntry=busSignals=busPriority=busSwitched=0;
            surfaceHour=-1;
            for(int i=0;i<surface.Length;i++){
                var line=Data.lines[i];var d=surface[i];
                if(!fleet.routes.TryGetValue(line.group,out var paths))continue;
                d.actual=new int[24];
                var available=new int[24];var seen=new int[24];
                foreach(var p in paths)foreach(var t in p.trips)available[t.hour]+=p.Count-1;
                foreach(var p in paths){
                    var backlog=new int[p.Count];ParisBusDay.Run prior=null;
                    for(int index=0;index<p.trips.Count;index++){
                        var t=p.trips[index];
                        int h=t.hour,now=t.start,aboard=0,reg=Max(0,d.board[h]-d.transfers[h]);
                        int Allocate(int n)=>RoundToInt((float)reg*n/available[h]);
                        int demand=Allocate(seen[h]+p.Count-1)-Allocate(seen[h]);seen[h]+=p.Count-1;
                        float weight=0;
                        float Weight(int j)=>h<13?p.homes[j]:p.jobs[j];
                        for(int j=0;j<p.Count-1;j++)weight+=Weight(j);
                        int assigned=0;float cumulative=0;bool bunch=false;
                        var exits=new int[p.Count];
                        for(int j=0;j<p.Count;j++){
                            int off=exits[j]+t.leave[j];
                            aboard-=off;busExit+=off;
                            int on=t.enter[j];
                            if(j<p.Count-1){
                                cumulative+=Weight(j);
                                int target=RoundToInt(demand*cumulative/weight);
                                int queue=target-assigned+backlog[j];assigned=target;
                                int dest=Min(p.Count-1,j+3+(t.start/60+j*7)%7);
                                int room=line.Seats-aboard-on;
                                // Protect known transfers on later segments until this cohort leaves.
                                int local=aboard+on-t.reserved[j];
                                for(int k=j+1;k<dest;k++)room=Min(room,line.Seats-local-t.reserved[k]);
                                int accepted=Clamp(room,0,queue);
                                exits[dest]+=accepted;on+=accepted;
                                int missed=queue-accepted;busLeft+=missed;
                                bool wait=index+1<p.trips.Count&&p.trips[index+1].start-t.start<900;
                                backlog[j]=wait?missed*2/3:0;
                                int switchers=missed-backlog[j];
                                busSwitched+=switchers;
                                if(switchers>0&&p.road[j]>=0&&now<86400)
                                    Divert(new Vector3(p.xy[2*j],0,p.xy[2*j+1]),now/60,switchers/3,switchers-switchers/3,true);
                            }
                            aboard+=on;busEntry+=on;d.actual[h]+=on;
                            if(aboard<0||aboard>line.Seats)throw new InvalidOperationException("Bus capacity "+line.name);
                            int dwell=on+off==0?0:Min(90,5+Max(on*2,off));
                            busDwell+=dwell;now+=dwell;
                            if(prior!=null){
                                now=Max(now,prior.at[j]+5);
                                if(t.start-prior.start>=120&&now-prior.at[j]<(t.start-prior.start)/2)bunch=true;
                            }
                            t.at[j]=now;t.load[j]=aboard;
                            if(j==p.Count-1)break;
                            int road=p.road[j],seconds=Max(12,p.offset[j+1]-p.offset[j]-12);
                            int traffic=road<0?0:city.BusRoadLoad(road,now/60f);
                            float lane=p.lane[j]/3f;
                            if(lane>0)busPriority++;
                            int signal=p.signal[j];
                            if(signal>=0&&city.Region.signals.Arms[signal].Light(now)==Lamp.Red){now+=8;busSignals++;}
                            now+=RoundToInt(seconds*(1+.004f*traffic*(1-.7f*lane)+.12f*stress[h]));
                            now=Max(now,t.start+p.offset[j+1]);
                        }
                        if(aboard!=0)throw new InvalidOperationException("Bus terminal");
                        if(bunch)busBunched++;
                        prior=t;
                    }
                }
            }
            if(busEntry!=busExit)throw new InvalidOperationException("Bus balance");
        }
        internal float LabelShare(string group)=>ArchiveBus&&fleet.lookup.TryGetValue(group,out var b)?b.ratio:1;
        int busSnapshot=-1;
        internal void BusSnapshot(int now){
            if(busSnapshot==now)return;
            busSnapshot=now;busVehicles=busAboard=0;busQueues.Clear();
            int t=now*60;
            foreach(var p in fleet.patterns){
                if(p.trips.Count==0)continue;
                for(int r=FirstRun(p,t-p.offset[^1]-7200);r<p.trips.Count;r++){
                    var trip=p.trips[r];
                    if(trip.start>t)break;
                    if(trip.at[^1]<=t)continue;
                    int j=Array.BinarySearch(trip.at,t);
                    if(j<0)j=~j-1;
                    if(j<0)continue;
                    busVehicles++;busAboard+=trip.load[j];
                    int road=p.road[j];
                    if(road>=0&&t-trip.at[j]<60){
                        busQueues.TryGetValue(road,out int q);
                        busQueues[road]=Min(12,q+3);
                    }
                }
            }
        }
    }
}
