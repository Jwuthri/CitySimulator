using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    /// <summary>
    /// Each road tile stores an interval on a quadratic Bezier. The graph
    /// stays four-connected for the economy, bus routing and demolition.
    /// Paving and vehicles evaluate the continuous curve, not the grid path.
    /// </summary>
    public static partial class Curves
    {
        static readonly Vector3[] Axes={Vector3.forward,Vector3.right,Vector3.back,Vector3.left};
        static readonly int[] Offsets={N,1,-N,-1};
        // Only construction tools on the main thread use these reusable buffers.
        static readonly List<float> cuts=new List<float>(128);
        static readonly List<int> trace=new List<int>(128);
        static readonly HashSet<int> seen=new HashSet<int>();
        static readonly HashSet<int> clearLots=new HashSet<int>();

        static Vector3 GridPoint(int i) => Pos(i%N,i/N);
        static Vector3 Side(Vector3 direction) => new Vector3(direction.z,0,-direction.x);
        public static bool Connected(Tile[] map,int tile,int dir)
        {
            if((uint)tile>=Count || (uint)dir>=4 || map[tile].kind!=Kind.Road) return false;
            int x=tile%N+(int)Axes[dir].x,z=tile/N+(int)Axes[dir].z;
            return At(map,x,z)==Kind.Road;
        }
        internal static bool Curved(in Tile t) => t.kind==Kind.Road && t.curveTo>0;
        public static void Clear(ref Tile tile)
        {
            tile.curveA=tile.curveC=tile.curveB=0;
            tile.curveFrom=tile.curveTo=0;
        }

        readonly struct Arc
        {
            public readonly Vector3 a,c,b;
            public Arc(int start,int control,int end)
            {
                a=GridPoint(start); b=GridPoint(end); c=control==start?(a+b)*.5f:GridPoint(control); // repeated start encodes a straight chord
            }
            public Arc(in Tile tile):this(tile.curveA,tile.curveC,tile.curveB) { }
            public Vector3 Point(float t)
            {
                float s=1-t;
                return a*(s*s)+c*(2*s*t)+b*(t*t);
            }
            public Vector3 Derivative(float t) => 2*((1-t)*(c-a)+t*(b-c));
            public Vector3 Tangent(float t) => Derivative(t).normalized;
            public bool BendFits()
            {
                Vector3 first=2*(c-a), acceleration=2*(b-2*c+a);
                float min=Clamp01(-Vector3.Dot(first,acceleration)/Max(.001f,acceleration.sqrMagnitude));
                float speed=Derivative(min).magnitude;
                // Minimum curvature radius must accommodate both sidewalks.
                float cross=Abs(first.x*acceleration.z-first.z*acceleration.x);
                return speed>3 && speed*speed*speed>=14*cross;
            }
        }

        public static Vector3 Position(int start,int control,int end,float t) =>
            new Arc(start,control,end).Point(Clamp01(t));

        static float Mid(int i,in Tile tile) =>
            i==tile.curveA?0:i==tile.curveB?1:(tile.curveFrom+tile.curveTo)*.5f;

        public static Vector3 Center(Tile[] map,int tile)
        {
            ref Tile t=ref map[tile];
            if(RealRegion.Active && t.kind==Kind.Road && t.mapped){
                var a=RealRegion.Current.centers[tile];
                return new Vector3(a.x,0,a.y);
            }
            return Curved(t)?new Arc(t).Point(Mid(tile,t)):GridPoint(tile);
        }

        static bool Append(List<int> ids,int tile,float cut)
        {
            if(!seen.Add(tile)) return false;
            ids.Add(tile);
            cuts.Add(cut);
            return true;
        }

        static bool Trace(Arc arc,int start,List<int> ids)
        {
            ids.Clear(); cuts.Clear(); seen.Clear();
            Append(ids,start,0);
            int x=start%N,z=start/N;
            Vector3 last=arc.a/Size;
            int steps=Max(12,CeilToInt(16*Max((arc.c-arc.a).magnitude,(arc.b-arc.c).magnitude)/Size));
            for(int j=1;j<=steps;j++)
            {
                Vector3 p=arc.Point(j/(float)steps)/Size;
                int u=RoundToInt(p.x),v=RoundToInt(p.z);
                if(u!=x || v!=z)
                {
                    float tx=u==x?2:Clamp01(((x+u)*.5f-last.x)/(p.x-last.x));
                    float tz=v==z?2:Clamp01(((z+v)*.5f-last.z)/(p.z-last.z));
                    // Split a corner crossing into two cardinal edges.
                    if(u!=x && v!=z)
                    {
                        int k=tx<tz?Index(u,z):Index(x,v);
                        if(!Append(ids,k,(j-1+Min(tx,tz))/steps)) return false;
                    }
                    float when=u==x?tz:v==z?tx:Max(tx,tz);
                    if(!Append(ids,Index(u,v),(j-1+when)/steps)) return false;
                    x=u;z=v;
                }
                last=p;
            }
            cuts.Add(1);
            // Redistribute tiny slivers at diagonal corners so that every
            // logical graph edge has positive, useful length for vehicles.
            float prev=0;
            for(int i=1;i<ids.Count;i++)
            {
                float current=cuts[i];
                cuts[i]=.25f*prev+.5f*current+.25f*cuts[i+1];
                prev=current;
            }
            return true;
        }

        // Rasterizing the centreline alone would let a diagonally adjacent
        // building sit on a bend. Reserve only the extra swept sidewalk area.
        static bool Overlap(Arc arc,float begin,float end,int tile)
        {
            Vector3 center=GridPoint(tile);
            for(int s=0;s<=6;s++)
            {
                Vector3 d=arc.Point(LerpUnclamped(begin,end,s/6f))-center;
                float x=Max(0,Abs(d.x)-7.8f),z=Max(0,Abs(d.z)-7.8f);
                if(x*x+z*z < 7.34f*7.34f) return true;
            }
            return false;
        }

        public static bool Reserved(Tile[] map,int tile)
        {
            if(map[tile].publicPath||map[tile].spanRoot>0&&map[tile].kind==Kind.Empty)return true;
            int x=tile%N,z=tile/N;
            for(int v=Max(0,z-1);v<=Min(z+1,N-1);v++)
            for(int u=Max(0,x-1);u<=Min(x+1,N-1);u++)
            {
                ref Tile t=ref map[Index(u,v)];
                if(t.ringSize==2)return true;
                if(t.corridor==20&&t.kind==Kind.Road&&RoadOverlap(t,Index(u,v),tile))return true;
                if(Curved(t) && Overlap(new Arc(t),t.curveFrom,t.curveTo,tile)) return true;
            }
            return false;
        }

        internal static int Length(in Tile road){
            var arc=new Arc(road);
            return RoundToInt(Vector3.Distance(arc.Point(road.curveFrom),arc.Point(road.curveTo)));
        }

        // Follow just the surviving section of the picked curve.
        internal static bool Section(Tile[] map,int id,List<int> cells){
            ref Tile road=ref map[id];
            if(!Curved(road)||!Trace(new Arc(road),road.curveA,trace))return false;
            int a=trace.IndexOf(id),b=a;
            if(a<0)return false;
            bool Same(int i)=>Curved(map[i]) && map[i].curveA==map[id].curveA &&
                map[i].curveC==map[id].curveC && map[i].curveB==map[id].curveB;
            while(a>0&&Same(trace[a-1]))a--;
            while(b+1<trace.Count&&Same(trace[b+1]))b++;
            for(int j=a;j<=b;j++)cells.Add(trace[j]);
            return true;
        }

        public static bool Plan(Tile[] map,int start,int control,int end,List<int> ids,out string error)
            => Check(map,start,control,end,ids,false,out error);

        static bool Check(Tile[] map,int start,int control,int end,List<int> ids,bool starter,out string error)
        {
            ids.Clear();
            clearLots.Clear();
            error=null;
            if((uint)start>=Count || (uint)control>=Count || (uint)end>=Count ||
               start==end || control==end)
            { error="Choose three different lots"; return false; }
            var arc=new Arc(start,control,end);
            if(!arc.BendFits() || !Trace(arc,start,ids))
            { error="Give the bend more room"; return false; }
            if(ids.Count<3)
            { error="Choose an endpoint farther away"; return false; }
            int fresh=0;
            var parcels=ParcelBook.For(map);
            for(int j=0;j<ids.Count;j++)
            {
                int i=ids[j];
                ref Tile t=ref map[i];
                if(map[i].publicPath||parcels.BlocksRoad(i,start,control,end))
                { error="Clear curved parcels first"; return false; }
                if(!starter && Bay.Protected(i))
                { error="Protected landmark"; return false; }
                if(t.land==Land.Ridge)
                { error="Move the bend off the hillside"; return false; }
                if(t.kind==Kind.Empty) fresh++;
                else if(t.kind!=Kind.Road)
                {
                    if(starter && Zoned(t.kind)) { clearLots.Add(i); fresh++; }
                    else { error="Clear buildings along this route"; return false; }
                }
                else if(Curved(t) && i!=start && i!=end && (t.curveA!=start || t.curveC!=control || t.curveB!=end))
                { error="Join an existing bend at the start or end"; return false; }
                int x=i%N,z=i/N;
                for(int v=Max(0,z-1);v<=Min(z+1,N-1);v++)
                for(int u=Max(0,x-1);u<=Min(x+1,N-1);u++)
                {
                    int near=Index(u,v);
                    Kind kind=map[near].kind;
                    if(!starter && Bay.Protected(near) && Overlap(arc,cuts[j],cuts[j+1],near))
                    { error="Leave room beside the landmark"; return false; }
                    if(parcels.BlocksRoad(near,start,control,end)&&Overlap(arc,cuts[j],cuts[j+1],near))
                    { error="Sidewalk meets a curved parcel"; return false; }
                    if(kind==Kind.Empty || kind==Kind.Road || seen.Contains(near) ||
                       map[near].parcel.Active&&map[near].curveA==start&&map[near].curveC==control&&map[near].curveB==end) continue;
                    if(!Overlap(arc,cuts[j],cuts[j+1],near)) continue;
                    if(starter && Zoned(kind)) clearLots.Add(near);
                    else { error="Clear space for the sidewalk"; return false; }
                }
            }
            if(fresh==0)
            { error="Road already built"; return false; }
            return true;
        }

        public static void Apply(Tile[] map,List<int> ids,int start,int control,int end)
        {
            // Recompute the intervals so intervening previews or a save/load
            // cannot leave stale editor state attached to the committed curve.
            if(!Trace(new Arc(start,control,end),start,trace) || ids.Count!=trace.Count) return;
            for(int j=0;j<ids.Count;j++) if(ids[j]!=trace[j]) return;
            bool Joint(in Tile t)=>Curved(t)&&(t.curveA!=start||t.curveC!=control||t.curveB!=end);
            bool joinA=Joint(map[start]), joinB=Joint(map[end]);
            for(int j=0;j<ids.Count;j++)
            {
                int i=ids[j];
                if(i==start && joinA || i==end && joinB) continue;
                ref Tile t=ref map[i];
                t.kind=Kind.Road;
                t.level=1;
                t.curveA=start;
                t.curveC=control;
                t.curveB=end;
                t.curveFrom=j==1 && joinA?0:cuts[j];
                t.curveTo=j==ids.Count-2 && joinB?1:cuts[j+1];
            }
        }

        public static void Seed(Tile[] map)
        {
            var ids=new List<int>();
            void Route(int a,int c,int b)
            {
                if(!Check(map,a,c,b,ids,true,out _)) return;
                foreach(int i in clearLots) map[i]=new Tile{land=map[i].land};
                Apply(map,ids,a,c,b);
            }
            Route(Index(46,50),Index(41,44),Index(36,54));
            Route(Index(82,54),Index(101,59),Index(77,66));
        }

        static bool Same(in Tile t,in Tile n) =>
            Curved(n) && t.curveA==n.curveA && t.curveB==n.curveB && t.curveC==n.curveC;

        // Ports return the centre and outward tangent shared by two connected
        // intervals. A plain street always presents a cardinal edge midpoint.
        static int Port(Tile[] map,int i,int dir,Arc arc,out Vector3 p,out Vector3 d)
        {
            ref Tile t=ref map[i];
            if(!Connected(map,i,dir))
            {
                d=Axes[dir];p=GridPoint(i)+d*Half;return 0;
            }
            int k=i+Offsets[dir];
            ref Tile n=ref map[k];
            if(Same(t,n))
            {
                if(n.curveTo==t.curveFrom)
                {
                    p=arc.Point(t.curveFrom);d=-arc.Tangent(t.curveFrom);return -1;
                }
                if(n.curveFrom==t.curveTo)
                {
                    p=arc.Point(t.curveTo);d=arc.Tangent(t.curveTo);return 1;
                }
            }
            // Continued from or into a pre-existing curve. Share the actual
            // attachment point rather than a second intervening grid joint.
            if(Curved(n))
            {
                if(k==t.curveA && t.curveFrom==0)
                { p=arc.a;d=-arc.Tangent(0);return -1; }
                if(k==t.curveB && t.curveTo==1)
                { p=arc.b;d=arc.Tangent(1);return 1; }
                if(i==n.curveA && n.curveFrom==0)
                { p=GridPoint(i);d=new Arc(n).Tangent(0);return 0; }
                if(i==n.curveB && n.curveTo==1)
                { p=GridPoint(i);d=-new Arc(n).Tangent(1);return 0; }
            }
            d=Axes[dir];
            p=GridPoint(i)+d*(Size*.5f);
            return 0;
        }
    }
}
