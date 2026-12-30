using System;
using System.Collections.Generic;
using System.Threading;
using System.IO;
using UnityEngine;
using static System.Math;

namespace Haven
{
    [Serializable] public struct ParisWasteRecord
    {
        public long address;
        public int amount;
    }
    public sealed partial class CityState
    {
        public ParisWasteRecord[] ParisWaste;
    }
    internal sealed partial class ParisRegion
    {
        // Survey nodes and player streets share a compact, bidirectional graph.
        // The old station tree remains a fast distance estimate for the census.
        internal struct Shell {internal float width,depth,height;}
        internal Shell[] shells;
        int[] cross,head,edges,firstDoor,anotherDoor;
        int[] mark,via,slot;
        float[] cost,rank;
        int epoch;
        // An area's streets belong to it alone, so areas can search the shared
        // node arrays at the same time. Each thread needs its own queue.
        sealed class Search{internal int[] heap;internal int size,epoch;}
        ThreadLocal<Search> searches;
        internal int Degree(int node)=>head[node+1]-head[node];
        internal Tile Building(int id){
            ref var a=ref places[id];
            if(a.Central)return sim.Tiles[(int)(-a.key-1)];
            Tile t=a.built?previousSites[a.source].building:new Tile{kind=a.kind,level=1};
            t.connected=a.connected;t.power=a.powered;t.water=a.wet;
            if(a.kind==Kind.Waste)t.refuse=service[id].refuse;
            t.people=a.homes>0?a.residents:a.filled;t.jobs=a.filled;
            return t;
        }
        void ReadNetwork(){
            using var file=new BinaryReader(new MemoryStream(File.ReadAllBytes(
                System.IO.Path.Combine(RealRegion.SurveyFolder,"ParisLinks.bin"))));
            if(file.ReadInt32()!=0x50475231||file.ReadInt32()!=streetCount||file.ReadInt32()!=surveyCount)
                throw new InvalidDataException("Paris street graph does not match this survey");
            cross=new int[2*file.ReadInt32()];
            for(int i=0;i<cross.Length;i++)cross[i]=file.ReadInt32();
            shells=new Shell[surveyCount];
            for(int i=0;i<surveyCount;i++)shells[i]=new Shell{
                width=file.ReadUInt16()/16f,depth=file.ReadUInt16()/16f,height=file.ReadUInt16()/10f};
        }
        void Network(){
            int n=streets.Length;
            if(head==null||head.Length!=n+1){
                head=new int[n+1];firstDoor=new int[n];mark=new int[n];via=new int[n];
                slot=new int[n];searches=new ThreadLocal<Search>(()=>new Search{heap=new int[n+1]});cost=new float[n];rank=new float[n];
            }
            Array.Fill(firstDoor,-1);Array.Clear(head,0,head.Length);
            Array.Resize(ref anotherDoor,coreStart);
            var added=new List<int>();
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(!a.connected)continue;
                anotherDoor[j]=firstDoor[a.node];firstDoor[a.node]=j;
                if(!a.built||a.kind!=Kind.Road)continue;
                var cell=previousSites[a.source].Cell;
                void Link(Vector2Int neighbor,int from){
                    if(siteIndex.TryGetValue(neighbor,out int id)&&places[id].kind==Kind.Road&&places[id].connected){
                        int to=places[id].node;
                        if(streets[to].parent==from||streets[from].parent==to)return;
                        added.Add(from);added.Add(to);
                    }
                }
                Link(cell+Vector2Int.up,a.node);Link(cell+Vector2Int.right,a.node);
            }
            // Unused reserved slots for infill are not road vertices.
            for(int pass=0;pass<2;pass++){
                void Edge(int a,int b){
                    if(pass==0){head[a+1]++;head[b+1]++;}
                    else{edges[slot[a]++]=b;edges[slot[b]++]=a;}
                }
                for(int i=0;i<streetCount;i++)Edge(i,streets[i].parent);
                for(int i=0;i<cross.Length;i+=2)Edge(cross[i],cross[i+1]);
                foreach(int id in siteIndex.Values){
                    var a=places[id];
                    if(a.connected&&a.kind==Kind.Road)Edge(a.node,streets[a.node].parent);
                }
                for(int i=0;i<added.Count;i+=2)Edge(added[i],added[i+1]);
                if(pass==0){
                    for(int i=0;i<n;i++){slot[i]=head[i];head[i+1]+=head[i];}
                    Array.Resize(ref edges,head[n]);
                }
            }
        }

        internal JunctionNetwork signals;
        internal int StationNode(int hub)=>streetCount+hub;
        void Signals(){
            signals=new JunctionNetwork();
            for(int i=0;i<streets.Length;i++){
                if(Degree(i)<3||streets[i].parent<0)continue;
                var center=streets[i].point;
                if(signals.Overlap(center))continue;
                var axis=Vector3.zero;
                float half=Mathf.Clamp(streets[i].width*.05f,2.4f,6);
                for(int k=head[i];k<head[i+1];k++){
                    ref var span=ref streets[edges[k]];
                    var dir=(center-span.point).normalized;
                    if(dir.sqrMagnitude<.5f)continue;
                    if(axis==Vector3.zero)axis=dir;
                    signals.Add(new SignalArm{center=center,id=i+1,approach=dir,side=1,mapped=true,
                        stop=half+3.6f,halfWidth=Mathf.Clamp(span.width*.05f,2.4f,6),
                        axis=Abs(Vector3.Dot(axis,dir))>=.735f?0:1});
                }
            }
        }

        // Shared scratch for bounded service searches and individual A* trips.
        // Each node enters the heap once, with decrease-key on a shorter path.
        void QueueNode(Search q,int v,int previous,float distance,int target){
            int at=mark[v]==q.epoch?slot[v]:++q.size;
            var heap=q.heap;
            mark[v]=q.epoch;cost[v]=distance;via[v]=previous;
            rank[v]=target<0?distance:distance+Vector3.Distance(streets[v].point,streets[target].point);
            while(at>1&&rank[heap[at/2]]>rank[v]){
                heap[at]=heap[at/2];slot[heap[at]]=at;at/=2;
            }
            heap[at]=v;slot[v]=at;
        }
        int PopNode(Search q){
            var heap=q.heap;
            int top=heap[1],last=heap[q.size--],at=1;
            while(at*2<=q.size){
                int child=at*2;
                if(child<q.size&&rank[heap[child+1]]<rank[heap[child]])child++;
                if(rank[last]<=rank[heap[child]])break;
                heap[at]=heap[child];slot[heap[at]]=at;at=child;
            }
            heap[at]=last;slot[last]=at;slot[top]=0;
            return top;
        }
        Search NewSearch(){
            var q=searches.Value;
            q.size=0;q.epoch=Interlocked.Increment(ref epoch);
            return q;
        }
        Search BeginSearch(int source,int target){
            var q=NewSearch();QueueNode(q,source,-1,0,target);
            return q;
        }
        void Expand(Search q,int v,int target,float radius,bool districtOnly){
            for(int k=head[v];k<head[v+1];k++){
                int w=edges[k];
                if(districtOnly&&streets[w].hub!=streets[v].hub)continue;
                float next=cost[v]+Max(.1f,Vector3.Distance(streets[v].point,streets[w].point));
                if(next>radius||mark[w]==q.epoch&&(slot[w]==0||cost[w]<=next))continue;
                QueueNode(q,w,v,next,target);
            }
        }
        internal bool RoadPath(int a,int b,List<int> path){
            path.Clear();var q=BeginSearch(a,b);
            while(q.size>0){
                int v=PopNode(q);
                if(v==b){
                    for(;v>=0;v=via[v])path.Add(v);
                    path.Reverse();return true;
                }
                Expand(q,v,b,float.MaxValue,true);
            }
            return false;
        }
        internal struct Connection
        {
            internal int power,water,school,clinic,park,police,fire,waste;
            internal int load,capacity,refuse;
        }
        internal Connection[] service;
        internal int Connected(int address,Kind kind){
            ref var c=ref service[address];
            return (kind switch{Kind.Power=>c.power,Kind.Water=>c.water,Kind.School=>c.school,
                Kind.Clinic=>c.clinic,Kind.Park=>c.park,Kind.Police=>c.police,Kind.Fire=>c.fire,_=>c.waste})-1;
        }
        void Assign(int j,Kind kind,int provider){
            ref var c=ref service[j];
            switch(kind){
                case Kind.Power:c.power=provider+1;break;
                case Kind.Water:c.water=provider+1;break;
                case Kind.School:c.school=provider+1;break;
                case Kind.Clinic:c.clinic=provider+1;break;
                case Kind.Park:c.park=provider+1;break;
                case Kind.Police:c.police=provider+1;break;
                case Kind.Fire:c.fire=provider+1;break;
                case Kind.Waste:c.waste=provider+1;break;
            }
        }
        // Distance-ordered distribution along connected rights of way.
        // Synthetic feeder IDs are negative, with -1 reserved for no supply.
        int Serve(int source,int start,Kind kind,int capacity,float range,bool utility,bool civicOnly=false){
            int left=capacity,covered=0;
            var q=BeginSearch(start,-1);
            while(q.size>0&&left>0){
                int node=PopNode(q);
                for(int j=firstDoor[node];j>=0&&left>0;j=anotherDoor[j]){
                    ref var a=ref places[j];
                    if(Connected(j,kind)!=-1||!utility&&!a.Open||civicOnly&&Grid.Zoned(a.kind))continue;
                    int demand=kind switch{
                        Kind.Power=>a.watts,Kind.Water=>a.water,Kind.School=>a.schoolSeats,
                        Kind.Clinic or Kind.Park=>a.residents,
                        _=>(a.residents+a.filled)*(a.kind==Kind.Industry&&kind!=Kind.Police?2:1)};
                    if(demand>left||!utility&&demand==0)continue;
                    if(cost[node]+Door(j)>range)continue;
                    left-=demand;Assign(j,kind,source);
                    covered+=kind==Kind.Clinic||kind==Kind.Park?a.residents:a.residents+a.filled;
                }
                Expand(q,node,-1,range,true);
            }
            if(source>=0){service[source].capacity=capacity;service[source].load+=capacity-left;}
            return utility?capacity-left:covered;
        }
        void Utilities(){
            Network();Signals();
            service=new Connection[coreStart];
            for(int i=0;i<hubs.Length;i++){
                var d=areas[i];d.posts.Clear();
                d.disconnected=d.unserved=d.watts=d.litres=0;
                d.power=d.water=180;
                if(d.first==d.end){d.vacant=0;continue;}
                for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    a.powered=a.wet=false;
                    if(!a.connected){d.disconnected++;continue;}
                    d.watts+=a.watts;d.litres+=a.water;
                    if(a.supply<=0)continue;
                    if(a.kind==Kind.Power)d.power+=a.supply;else d.water+=a.supply;
                }
                // Reserve capacity for public facilities before assigning
                // ordinary addresses. A feeder has a finite share in each pass.
                foreach(var kind in feeds){
                    int feeder=180;
                    for(int pass=0;pass<2;pass++){
                        for(int j=d.first;j<d.end;j++){
                            ref var a=ref places[j];
                            if(a.kind!=kind||a.supply<=0||!a.connected)continue;
                            int left=a.supply-service[j].load;
                            if(left>0)Serve(j,a.node,kind,left,12000,true,pass==0);
                            service[j].capacity=a.supply;
                        }
                        if(feeder>0)feeder-=Serve(-2-i,streetRoots[i],kind,feeder,12000,true,pass==0);
                    }
                }
                for(int pass=0;pass<2;pass++)for(int j=d.first;j<d.end;j++){
                    ref var a=ref places[j];
                    if(Grid.Zoned(a.kind)!=(pass==1)||!a.connected)continue;
                    a.powered=a.watts==0||service[j].power!=0;
                    a.wet=a.water==0||service[j].water!=0;
                    if(!a.Open){if(!a.rising)d.unserved++;continue;}
                    for(int k=0;k<a.posts;k++)d.posts.Add(j);
                }
                d.vacant=d.posts.Count;
            }
        }
        static readonly Kind[] feeds={Kind.Power,Kind.Water};
        readonly List<ParisWasteRecord> nextWaste=new();
        readonly Dictionary<long,int> retainedWaste=new();
        // Store balances by permanent address so that demolition cannot
        // move a backlog into a neighbouring building on the next refresh.
        void PrepareWaste(bool advance){
            if(advance)sim.State.ParisWaste=nextWaste.ToArray();
            nextWaste.Clear();retainedWaste.Clear();
            foreach(var record in sim.State.ParisWaste??Array.Empty<ParisWasteRecord>())
                retainedWaste[record.address]=record.amount;
        }
        void Collection(Borough d){
            for(int pass=0;pass<2;pass++)for(int j=d.first;j<d.end;j++){
                ref var a=ref places[j];
                ref var connection=ref service[j];
                if((a.kind==Kind.Waste)!=(pass==1))continue;
                int balance=connection.refuse;
                if(a.kind==Kind.Waste){
                    if(Catalog.Landfill(Building(j)))balance+=connection.load;
                }else if(Grid.Zoned(a.kind)){
                    int source=Connected(j,Kind.Waste);
                    if(source<0)balance=Min(100000000,balance+Catalog.ServiceDemand(Building(j),Kind.Waste));
                    else if(balance>0){
                        ref var depot=ref service[source];
                        int collected=Min(balance,depot.capacity-depot.load);
                        depot.load+=collected;balance-=collected;
                    }
                }
                if(balance>0)nextWaste.Add(new ParisWasteRecord{address=a.key,amount=balance});
            }
        }
        void LocalServices(Borough d){
            for(int j=d.first;j<d.end;j++){
                ref var c=ref service[j];
                c.school=c.park=c.clinic=c.fire=c.waste=c.police=0;
                retainedWaste.TryGetValue(places[j].key,out c.refuse);
                if(places[j].supply==0)c.capacity=c.load=0;
            }
            for(int j=d.first;j<d.end;j++){
                ref var a=ref places[j];
                if(a.filled==0||!a.Open)continue;
                int capacity=a.kind switch{
                    Kind.School=>a.filled*Catalog.PupilsPerTeacher,
                    Kind.Clinic=>a.filled*90,Kind.Park=>a.filled*360,
                    Kind.Fire or Kind.Waste or Kind.Police=>Catalog.ReadyCapacity(Building(j)),
                    _=>0};
                if(capacity==0)continue;
                var t=Building(j);
                int reach=Catalog.Reach(t,sim.State.Outreach);
                if(reach==0)continue;
                int radius=reach*Grid.Size*(a.kind==Kind.Park?2:a.kind==Kind.School?4:8);
                int used=Serve(j,a.node,a.kind,capacity,radius,false);
                switch(a.kind){
                    case Kind.Clinic:d.health+=used;break;
                    case Kind.Park:d.parks+=used;break;
                    case Kind.Waste:d.waste+=used;break;
                    case Kind.Fire:d.fire+=used;break;
                    case Kind.Police:d.police+=used;break;
                }
            }
        }
    }
}
