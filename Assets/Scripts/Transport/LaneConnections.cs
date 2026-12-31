using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // The value on the tile is a handle into an immutable, per-city table.
    // Old handles stay valid for the undo stack. A zero row means automatic.
    [Serializable]
    internal sealed class LanePlan
    {
        public int id;
        public ushort[] pairs;
    }

    internal sealed class LaneConnections
    {
        static readonly ConditionalWeakTable<Tile[],LaneConnections> cities=new();
        internal static LaneConnections For(Tile[] map)=>cities.GetValue(map,_=>new LaneConnections());
        internal static void Share(Tile[] map,Tile[] past)=>cities.Add(past,For(map));
        readonly List<LanePlan> plans=new(){null};
        internal static bool JunctionPath(in Tile t)=>t.connections!=0||t.roundabout||t.slip!=0;
        internal static int Ports(in Tile arm,int heading){
            if(arm.kind!=Kind.Road||arm.design==Catalog.Pedestrian)return 0;
            if(arm.lanes==0||arm.Median!=0)return 1;
            return LaneLayout.Count(arm.lanes,LaneLayout.SideIndex(arm,heading)==3?LaneLayout.Up:LaneLayout.Down);
        }
        internal static int Available(Tile[] map,int id,int q,int d){
            if(q==d||(Junction.Approaches(map,id)&(1<<q))==0||!TurnRules.Exit(map,id,d))return 0;
            int a=Ports(map[Junction.Neighbour(id,q)],q^2),b=Ports(map[Junction.Neighbour(id,d)],d);
            int result=0;
            for(int i=0;i<a;i++)result|=((1<<b)-1)<<(4*i);
            return result;
        }
        internal static bool Supported(Tile[] map,int id){
            ref var t=ref map[id];
            return t.kind==Kind.Road&&!t.mapped&&t.land==Land.Plain&&t.Median==0&&!Curves.Curved(t)&&
                !Bay.Protected(id)&&Junction.Approaches(map,id)!=0;
        }
        internal int Read(in Tile road,int q,int d)=>road.connections==0?0:plans[road.connections].pairs[4*q+d];
        int Put(int id,ushort[] pairs){
            if(Array.TrueForAll(pairs,k=>k==0))return 0;
            plans.Add(new LanePlan{id=id,pairs=pairs});
            return plans.Count-1;
        }
        internal int Set(int id,in Tile road,int q,int d,int mask){
            var next=road.connections==0?new ushort[16]:(ushort[])plans[road.connections].pairs.Clone();
            next[q*4+d]=(ushort)mask;
            return Put(id,next);
        }
        internal void Reconcile(Tile[] map,int id,ref Tile t){
            if(t.slip!=0&&SlipRoad.Shape(map,id)!=t.slip)SlipRoad.Restore(ref t);
            if(!Supported(map,id)){
                if(t.roundabout)t.junction=t.priorControl;
                t.roundabout=false;t.priorControl=0;t.connections=0;t.ringSize=t.protectedLeft=0;t.adaptiveSignal=false;
                return;
            }
            if(t.connections==0)return;
            var old=plans[t.connections].pairs;
            ushort[] changed=null;
            for(int k=0;k<16;k++){
                if(old[k]==0)continue;
                int valid=old[k]&Available(map,id,k/4,k%4);
                if(valid==old[k])continue;
                changed??=(ushort[])old.Clone();changed[k]=(ushort)valid;
            }
            if(changed!=null)t.connections=Put(id,changed);
        }
        internal LanePlan[] Capture(Tile[] map){
            var list=new List<LanePlan>();
            for(int i=0;i<map.Length;i++)if(map[i].connections!=0)list.Add(plans[map[i].connections]);
            return list.ToArray();
        }
        internal static void Restore(Tile[] map,LanePlan[] data){
            var links=For(map);
            if(data!=null)foreach(var p in data){
                if(p==null||(uint)p.id>=map.Length||p.pairs?.Length!=16||map[p.id].connections!=0||!Supported(map,p.id))
                    throw new System.IO.InvalidDataException("Invalid lane junction");
                for(int i=0;i<16;i++)if(p.pairs[i]!=0&&(p.pairs[i]&~Available(map,p.id,i/4,i%4))!=0)
                    throw new System.IO.InvalidDataException("Lane connection outside road");
                map[p.id].connections=links.Put(p.id,p.pairs);
            }
            for(int i=0;i<map.Length;i++)if(map[i].slip!=0&&
                (SlipRoad.Shape(map,i)!=map[i].slip||map[i].junction!=SlipRoad.Signs(map[i].slip)||map[i].noTurns!=SlipRoad.Bans(map[i].slip)))
                throw new System.IO.InvalidDataException("Invalid slip road");
            for(int i=0;i<map.Length;i++)if(map[i].roundabout&&(map[i].junction!=0xaa||!Supported(map,i)))
                throw new System.IO.InvalidDataException("Invalid roundabout");
        }

        // Slots are numbered from the curb. Pick the turn lane before the
        // junction, leaving any explicit lane connectors authoritative.
        internal static int SelectStream(Tile[] map,IReadOnlyList<int> cells,int i,int stream){
            if(i<0||i+1>=cells.Count||map[cells[i]].lanes==0||JunctionPath(map[cells[i]]))return stream;
            int dir=TurnRules.Heading(cells[i+1]-cells[i]);
            int ports=Ports(map[cells[i]],dir);
            if(ports<2)return stream;
            for(int j=i+1;j<=i+2&&j+1<cells.Count;j++){
                int turn=TurnRules.Heading(cells[j+1]-cells[j]);
                if(JunctionPath(map[cells[j]])){
                    Pair(map,cells[j],dir,turn,stream,out int slot,out _);
                    return slot;
                }
                if(turn!=dir)return ((turn-dir)&3)==1?0:ports-1;
            }
            return stream;
        }

        internal static void Pair(Tile[] map,int id,int heading,int exit,int stream,out int from,out int to){
            int mask=map[id].connections==0?0:For(map).Read(map[id],heading^2,exit);
            from=to=stream;
            if(mask==0)return;
            int count=0;
            for(int bits=mask;bits!=0;bits&=bits-1)count++;
            int n=(stream&int.MaxValue)%count;
            for(int bit=0;bit<16;bit++)if((mask&(1<<bit))!=0&&n--==0){
                from=bit/4;to=bit%4;return;
            }
        }
    }

    public static partial class Curves
    {
        static float LaneAt(Tile[] map,int id,int dir,float lane,int slot){
            if((uint)id>=map.Length||map[id].kind!=Kind.Road||LaneConnections.JunctionPath(map[id]))return lane;
            return LaneLayout.Lateral(map[id],dir,lane,false,slot);
        }
        static void CubicPort(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float t,out Vector3 p,out Vector3 f){
            float s=1-t;
            p=a*(s*s*s)+b*(3*s*s*t)+c*(3*s*t*t)+d*(t*t*t);
            f=((b-a)*(s*s)+(c-b)*(2*s*t)+(d-c)*(t*t)).normalized;
        }
        internal static void Connector(Tile[] map,int id,int enter,int exit,float t,float lane,int a,int b,out Vector3 p,out Vector3 f,int previewSize=-1){
            Vector3 u=Axes[enter],v=Axes[exit];
            var start=-Half*u+Side(u)*LaneAt(map,id-Offsets[enter],enter,lane,a);
            var end=Half*v+Side(v)*LaneAt(map,id+Offsets[exit],exit,lane,b);
            // On a wide approach a right turn from the outermost lane
            // already clears the island. Use its outside arc directly.
            float inOffset=Vector3.Dot(start,Side(u)),outOffset=Vector3.Dot(end,Side(v));
            bool right=((exit-enter)&3)==1;
            bool outerTurn=right&&Max(inOffset,outOffset)>3.5f;
            if((previewSize<0&&!map[id].roundabout)||outerTurn){
                float reach=enter==exit?5.5f:(enter^2)==exit?10:Clamp((start-end).magnitude*.39f,1.6f,6.8f);
                CubicPort(start,start+u*reach,end-v*reach,end,t,out p,out f);
            }else{
                // Right-hand traffic circulates counterclockwise. Two tangent
                // transitions meet a constant-radius arc, including U-turns.
                float r=Ring.Track(previewSize>=0?previewSize:map[id].ringSize);
                // Deflect before the nose of a long vehicle reaches the
                // kerb. Wide approaches join further around the circle.
                float Join(float offset)=>right?.75f:offset>3.5f?1.28f:.94f;
                float first=Atan2(-u.z,-u.x)+Join(inOffset);
                float sweep=Repeat(Atan2(v.z,v.x)-Join(outOffset)-first,PI*2);
                Vector3 Ray(float angle)=>new Vector3(Cos(angle),0,Sin(angle));
                var s=Ray(first);var e=Ray(first+sweep);
                float approach=(start-r*s).magnitude,departure=(end-r*e).magnitude;
                float d=t*(approach+departure+r*sweep);
                if(d<approach)CubicPort(start,start+u*approach*.24f,s*r+Side(s)*1.25f,s*r,d/approach,out p,out f);
                else if(d>approach+r*sweep)CubicPort(e*r,e*r-Side(e)*1.25f,end-v*departure*.24f,end,Clamp01((d-approach-r*sweep)/departure),out p,out f);
                else {p=r*Ray(first+(d-approach)/r);f=-Side(p)/r;}
            }
            p+=GridPoint(id);p.y=Streets.Surface;
        }
        // The surrounding half-blocks taper to the exact selected ports. This
        // keeps lane changes out of the intersection and closes both seams.
        internal static void RouteSample(Tile[] map,int id,int enter,int exit,float t,float lane,out Vector3 p,out Vector3 f,int stream,int previousEnter,int nextExit,bool bike=false,int? priorLane=null,int? nextLane=null){
            Sample(map,id,enter,exit,t,lane,out p,out f,bike,stream);
            if(lane<=0||lane>4||LaneConnections.JunctionPath(map[id])||map[id].lanes==0||map[id].Median!=0)return;
            bool first=t<.5f;
            int dir=first?enter:exit;
            int neighbour=id+(first?-1:1)*Offsets[dir];
            if((uint)neighbour>=map.Length)return;
            int adjacent=(first?priorLane:nextLane)??stream;
            if(!LaneConnections.JunctionPath(map[neighbour])){
                // Share the midpoint of the two chosen lanes at the seam,
                // spreading a merge across both halves of the block.
                if(adjacent!=stream&&map[neighbour].lanes!=0&&map[neighbour].Median==0){
                    float delta=LaneLayout.Lateral(map[neighbour],dir,lane,false,adjacent)-
                                LaneLayout.Lateral(map[neighbour],dir,lane,false,stream);
                    p+=Side(f)*(.5f*delta*SmoothStep(1,0,Min(t,1-t)*2));
                }
                return;
            }
            PairForEdge(map,neighbour,first?previousEnter:exit,first?enter:nextExit,adjacent,first,out int slot);
            float target=LaneLayout.Lateral(map[id],dir,lane,false,slot);
            float original=lane;
            if(map[neighbour].lanes!=0)original=(LaneLayout.Lateral(map[id],dir,lane,false,stream)+LaneLayout.Lateral(map[neighbour],dir,lane,false,stream))*.5f;
            p+=Side(f)*((target-original)*SmoothStep(1,0,Min(t,1-t)*2));
        }
        static void PairForEdge(Tile[] map,int id,int enter,int exit,int stream,bool first,out int slot){
            slot=stream;if(enter<0||exit<0)return;
            LaneConnections.Pair(map,id,enter,exit,stream,out int a,out int b);slot=first?b:a;
        }
    }
}
