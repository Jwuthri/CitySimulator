using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public static partial class Curves
    {
        const float Half=Grid.Size*.5f;

        /// <summary>
        /// Travel directions are +Z, +X, -Z, -X. Progress is normalized
        /// through one tile. Lane offset is measured to the right in metres.
        /// </summary>
        public static void Sample(Tile[] map,int tile,int incoming,int outgoing,float t,float lane,
            out Vector3 world,out Vector3 heading,bool ridingBike=false,int stream=0)
        {
            incoming&=3;outgoing&=3;
            ref Tile road=ref map[tile];
            float u=Clamp01(t);
            if(road.mapped && RealRegion.Active){
                int prev=tile-Offsets[incoming],next=tile+Offsets[outgoing];
                var q=Center(map,tile);
                var a=(q+((uint)prev<Grid.Count?Center(map,prev):q))*.5f;
                var b=(q+((uint)next<Grid.Count?Center(map,next):q))*.5f;
                var p0=Vector3.Lerp(a,q,u);var p1=Vector3.Lerp(q,b,u);
                heading=(p1-p0).normalized;
                if(heading.sqrMagnitude<.1f)heading=Axes[outgoing];
                world=Vector3.Lerp(p0,p1,u)+Vector3.Cross(Vector3.up,heading)*(lane>4?3.85f:lane*.77f)+Vector3.up*.19f;
                return;
            }
            if(lane>0&&lane<=4&&LaneConnections.JunctionPath(road)){
                LaneConnections.Pair(map,tile,incoming,outgoing,stream,out int from,out int to);
                Connector(map,tile,incoming,outgoing,u,lane,from,to,out world,out heading);
                return;
            }
            bool custom=road.lanes!=0&&road.Median==0&&lane>0;
            float requested=lane;
            if(Curved(road))
            {
                var arc=new Arc(road);
                int a=Port(map,tile,incoming^2,arc,out var p0,out var d0);
                int b=Port(map,tile,outgoing,arc,out var p1,out var d1);
                if(lane>4)
                {
                    float sidewalk=CycleTracks.Active(road)?(ridingBike?CycleTracks.Offset:6.35f):lane+1.12f;
                    bool inner=a!=0 || Connected(map,tile,incoming^2) && Curved(map[tile+Offsets[incoming^2]]);
                    bool outer=b!=0 || Connected(map,tile,outgoing) && Curved(map[tile+Offsets[outgoing]]);
                    lane=LerpUnclamped(inner?sidewalk:lane,outer?sidewalk:lane,u);
                }
                if(a*b==-1)
                {
                    // Same continuous curve as the road mesh.
                    float f=LerpUnclamped(road.curveFrom,road.curveTo,b>0?u:1-u);
                    heading=arc.Tangent(f)*b;
                    world=arc.Point(f)+Side(heading)*lane;
                }
                else
                {
                    // A short cubic blends the road tangent into the angle of
                    // a side street. Both adjoining tiles share each end pose.
                    Vector3 center=arc.Point(Mid(tile,road));
                    Vector3 start=p0-Side(d0)*lane, end=p1+Side(d1)*lane;
                    bool reverse=(incoming^2)==outgoing;
                    float factor=reverse?1.32f:.57f;
                    float h0=Max(1.2f,(p0-center).magnitude*factor);
                    float h1=Max(1.2f,(p1-center).magnitude*factor);
                    if(reverse){ h0+=lane*.95f; h1=h0; }
                    Vector3 c=start-d0*h0, d=end-d1*h1;
                    float v=1-u;
                    world=start*(v*v*v)+c*(3*v*v*u)+d*(3*v*u*u)+end*(u*u*u);
                    Vector3 derivative=(c-start)*(v*v)+(d-c)*(2*v*u)+(end-d)*(u*u);
                    heading=derivative.sqrMagnitude>.00001f?derivative.normalized:d1;
                }
            }
            else
            {
                float lateral=0;
                if(road.Median!=0&&incoming==outgoing&&lane>0){
                    int mask=road.Median;
                    float target=lane>4?7.64f:5.85f;
                    float change=(mask>>1)-(mask&1);
                    lateral=(target-lane)*change*(incoming<2?1:-1)*6*u*(1-u)/Grid.Size;
                    lane=Lerp(lane,target,Streets.Split(mask,incoming<2?u:1-u));
                }
                if(!custom && lane>4 && CycleTracks.Active(road)){
                    // At each end, blend pedestrians back to an ordinary sidewalk
                    // unless the adjacent tile also has a separate cycle track.
                    if(!ridingBike){
                        int a=tile-Offsets[incoming],b=tile+Offsets[outgoing];
                        bool before=(uint)a<map.Length&&CycleTracks.Active(map[a]);
                        bool after=(uint)b<map.Length&&CycleTracks.Active(map[b]);
                        lane=Lerp(lane,6.35f,(before?1:SmoothStep(0,1,u*4))*(after?1:SmoothStep(0,1,(1-u)*4)));
                    }
                }
                else if(!custom && lane>4 && incoming==outgoing && Streets.CurbDirection(map,tile)==incoming)
                    lane+=1.89f*SmoothStep(0,1,InverseLerp(0,.27f,Min(u,1-u)));
                if(!custom && lane>4 && !CycleTracks.Active(road) && Streets.Intersection(Streets.Links(map,tile%Grid.N,tile/Grid.N)))
                    lane+=1.05f*Sin(u*PI);
                Regular(incoming,outgoing,u,lane,out world,out heading);
                if(lateral!=0)heading=(heading+Side(heading)*lateral).normalized;
                world+=GridPoint(tile);
            }
            if(custom){
                // Give both ends of an edge the same centre. A lane that
                // disappears merges over half of each adjacent section.
                bool first=u<.5f;
                int dir=first?incoming:outgoing,other=tile+(first?-1:1)*Offsets[dir];
                float center=LaneLayout.Lateral(road,dir,requested,ridingBike,stream);
                float edge=lane;
                if((uint)other<map.Length&&map[other].lanes!=0&&map[other].Median==0)
                    edge=(center+LaneLayout.Lateral(map[other],dir,requested,ridingBike,stream))*.5f;
                if(incoming!=outgoing&&(!Curved(road)||Streets.Intersection(Streets.Links(map,tile%Grid.N,tile/Grid.N))))center=lane;
                world+=Side(heading)*(SmoothStep(edge,center,2*Min(u,1-u))-lane);
            }
            world.y=Streets.Surface;
        }

        // Quarter circles connect the lane offsets exactly at tile boundaries.
        // Pedestrians take square left turns on the two marked crossings.
        static void Regular(int incoming,int outgoing,float u,float r,out Vector3 pos,out Vector3 direction)
        {
            Vector3 a=Axes[incoming], b=Axes[outgoing];
            Vector3 side=Side(a);
            Vector3 start=side*r-a*Half, end=Side(b)*r+b*Half;
            if(incoming==outgoing)
            {
                pos=LerpPoint(start,end,u);
                direction=a;
            }
            else if((incoming^2)==outgoing)
            {
                float d=u*(Grid.Size+PI*r)-Half;
                float theta=Clamp(d/Max(.001f,r),0,PI);
                float sine=Sin(theta), cosine=Cos(theta);
                direction=a*cosine-side*sine;
                pos=(side*cosine+a*sine)*r+a*Min(0,Min(d,PI*r-d));
            }
            else if(r>4 && ((outgoing-incoming)&3)==3)
            {
                Vector3 corner=(side+Side(b))*r;
                direction=u<.5f?a:b;
                pos=u<.5f?LerpPoint(start,corner,2*u):LerpPoint(corner,end,2*u-1);
            }
            else
            {
                float angle=u*PI*.5f;
                float sine=Sin(angle), cosine=Cos(angle);
                direction=a*cosine+b*sine;
                Vector3 pivot=(b-a)*Half;
                pos=pivot+(start-pivot)*cosine+(end-pivot)*sine;
            }
        }

        static Vector3 LerpPoint(Vector3 a,Vector3 b,float t) => a+(b-a)*t;

        internal static float Travel(Tile[] map,int i,int incoming,int outgoing,float lane)
        {
            if(!Curved(map[i]))
            {
                int turn=(outgoing-incoming)&3;
                float radius=turn==1?Half-lane:Half+lane;
                return turn==0?Grid.Size:turn==2?Grid.Size+PI*lane:
                             (lane>4 && turn==3?radius*2:radius*PI*.5f);
            }
            Sample(map,i,incoming,outgoing,0,lane,out var a,out _);
            Sample(map,i,incoming,outgoing,.5f,lane,out var b,out _);
            Sample(map,i,incoming,outgoing,1,lane,out var c,out _);
            return Max(3.6f,(b-a).magnitude+(c-b).magnitude);
        }
    }
}
