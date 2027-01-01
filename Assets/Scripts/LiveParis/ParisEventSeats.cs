using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal static class ParisEventSeats
    {
        // Supplies and passengers are different. A lost service cannot have a
        // crowd on board. Positive values reserve the last seats for visitors.
        internal static int Seats(ParisMobility.Window w,string code,Vector3 stop,float minute,int run,int capacity){
            float wave=w.Wave(minute);
            if(wave<=0)return 0;
            bool serves=w.Serves(code);
            if(w.section>0)return serves&&w.During(minute)&&(stop-w.row.point).sqrMagnitude<=w.section*w.section?-capacity:0;
            if(w.Loss){
                if(!string.IsNullOrEmpty(w.row.line)&&!serves)return 0;
                if(w.During(minute)&&w.row.kind=="strike"&&(run&1)==0)return -capacity;
                return -CeilToInt(capacity*.32f*wave);
            }
            float strength=w.Strength(stop,minute);
            if(serves){
                float distance=(stop-w.Point(minute)).magnitude;
                strength=Max(strength,wave*1.65f*Clamp01(1-distance/8800));
            }
            if(strength<=0)return 0;
            if(!w.row.area&&w.During(minute)&&(w.row.kind=="riot"||w.row.kind=="march"&&w.row.path!=null)
                &&(stop-w.Point(minute)).sqrMagnitude<230*230)return -capacity;
            if(w.nine+w.ten>0&&serves){
                // Through riders in the clipped city reflect differences in the
                // two observed catchments. Some passengers transfer between lines.
                int lift=code=="M9"?w.nine:w.ten;
                strength*=Clamp(.4f+lift/10000f,.4f,1.5f);
            }
            return CeilToInt(capacity*Min(.85f,strength*.27f));
        }
    }

    internal sealed partial class Passengers
    {
        // Keyed by the first inventory word of a particular departure and segment.
        readonly Dictionary<int,int> eventSeats=new();
        readonly HashSet<int> eventLines=new();
        internal int VisitorLoad{get;private set;}
        internal int EventLines=>eventLines.Count;
        void ReserveEvents(){
            eventSeats.Clear();eventLines.Clear();VisitorLoad=0;
            var plan=sim.mobility;
            if(plan==null)return;
            plan.blocked=plan.visitors=0;
            if(plan.today.Count==0)return;
            for(int i=0;i<Services;i++){
                var table=lines[i];
                if(table==null)continue;
                var line=services[i];
                string code=i<M?"Bus":i<S?MetroNetwork.Name(i-M):"Rail";
                int runs=line.runCount>0?line.runCount:2*line.fleet+CeilToInt(1440/line.interval)+2;
                for(int j=0;j<line.visits;j++){
                    int tile=table.stops[j<line.stops?j:line.visits-j];
                    var p=Grid.Pos(tile%Grid.N,tile/Grid.N);
                    foreach(var w in plan.today){
                        if(!w.row.area&&!w.Serves(code)&&w.row.path==null&&(w.Gateway(w.start)-p).sqrMagnitude>w.Reach*w.Reach)continue;
                        int first=Max(line.First,table.RunAt(j,w.start-w.Lead));
                        int last=Min(line.First+runs-1,table.RunAt(j,w.end+w.Tail));
                        for(int run=first;run<=last;run++){
                            float m=table.Arrival(run,j);
                            int n=ParisEventSeats.Seats(w,code,p,m,run,line.seats);
                            if(n==0)continue;
                            int key=line.offset+((run-line.First)*line.visits+j)*line.words;
                            eventSeats.TryGetValue(key,out int prior);
                            eventSeats[key]=prior<0||n<0?Min(n,prior):Min(line.seats,prior+n);
                            eventLines.Add(i);
                        }
                    }
                }
            }
            foreach(int i in eventLines){
                var line=services[i];
                int end=seats.Length;
                for(int k=i+1;k<Services;k++)if(lines[k]!=null){end=services[k].offset;break;}
                for(int key=line.offset;key<end;key+=line.words){
                    if(!eventSeats.TryGetValue(key,out int n))continue;
                    if(n<0)plan.blocked-=n;else plan.visitors+=n;
                    int start=line.seats-Abs(n);
                    for(int word=start/64;word<line.words;word++)
                        seats[key+word]|=ulong.MaxValue<<Max(0,start-64*word);
                }
            }
        }

        void EventManifest(int i,float minute){
            if(!eventLines.Contains(i))return;
            var table=lines[i];
            var line=services[i];
            // Additional platform queues build between calls. Only count a
            // positive increase in visitors on the next segment as boardings.
            for(int j=0;j<line.visits;j++){
                int next=table.RunAt(j,minute)+1;
                if(next<line.First||line.runCount>0&&next>=line.First+line.runCount)continue;
                int key=line.offset+((next-line.First)*line.visits+j)*line.words;
                if(!eventSeats.TryGetValue(key,out int n)||n<=0)continue;
                int before=0;
                if(j>0)eventSeats.TryGetValue(key-line.words,out before);
                float span=table.Arrival(next,j)-table.Arrival(next-1,j);
                int stop=j<line.stops?j:line.visits-j;
                if(span>.01f)table.waiting[stop]+=FloorToInt(Max(0,n-Max(0,before))*Clamp01(1-(table.Arrival(next,j)-minute)/span));
            }
            for(int vehicle=0;vehicle<line.fleet;vehicle++){
                float m=i<M?busMinutes[i*BusNetwork.MaxFleet+vehicle]:minute;
                int run=table.RunAt(0,m);
                run-=(run+vehicle+line.fleet)%line.fleet;
                if(run<line.First||line.runCount>0&&run>=line.First+line.runCount)continue;
                int j=0;
                while(j+1<line.visits&&table.Arrival(run,j+1)<=m)j++;
                int key=line.offset+((run-line.First)*line.visits+j)*line.words;
                if(!eventSeats.TryGetValue(key,out int n)||n<=0)continue;
                int aboard=Clamp(n,0,line.seats-table.load[vehicle]);
                VisitorLoad+=aboard;table.load[vehicle]+=aboard;
                if(aboard>0&&line.seats<=64)table.occupied[vehicle]|=(ulong.MaxValue>>(64-aboard))<<(line.seats-aboard);
            }
        }
    }

    internal sealed partial class ParisRegion
    {
        // Keep contracted journeys intact. The remaining inventory is shared
        // between regional commuters and visitors, including off-grid venues.
        void RegionalEvents(){
            var plan=sim.mobility;
            if(plan==null)return;
            plan.regional=0;
            foreach(var w in plan.today){
                if(!w.Major)continue;
                for(int id=0;id<lines.Length;id++){
                    string code=id<eventCodes.Length?eventCodes[id]:"Rail";
                    if(!string.IsNullOrEmpty(w.row.line)&&!w.Serves(code))continue;
                    foreach(int index in lines[id].trains){
                        var t=trains[index];
                        for(int j=0;j<t.calls.Length-1;j++){
                            ref var c=ref t.calls[j];
                            float m=c.dep%86400/60f;
                            if(m<w.start-w.Lead||m>=w.end+w.Tail)continue;
                            if(ParisMobility.Parc(w)&&w.Serves(code)&&m>=w.end)continue;
                            var p=hubs[c.hub].point;
                            int n=ParisEventSeats.Seats(w,code,new Vector3(p.x,0,p.y),m,index,t.Capacity);
                            if(n==0)continue;
                            if(n<0)c.unavailable=Max(c.unavailable,Min(-n,t.Capacity-c.load));
                            else{
                                int aboard=Min(n,t.Capacity-c.load-c.unavailable);
                                c.load+=aboard;c.visitors+=aboard;plan.regional+=aboard;
                            }
                        }
                    }
                }
            }
            PlanGates(plan);
        }
        readonly string[] eventCodes;
    }
}
