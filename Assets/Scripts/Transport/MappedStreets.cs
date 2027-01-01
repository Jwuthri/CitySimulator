using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The simulation uses lots. Imported lanes use the rendered centerlines:
    // a single lot can contain both sides of a boulevard and two footpaths.
    internal sealed partial class MappedStreets
    {
        internal struct Span
        {
            // Preserve exact surveyed endpoints. Reconstructing them from
            // the unit tangent can round them into a different graph node.
            internal Vector3 origin,end,dir;
            internal float half,length,y,treeMarker,rise,fall;
            internal int link,segment;
            internal MapFeature road;
            internal sbyte oneWay;
            internal bool path,sidewalk,underpass;
            internal int layer;
            internal int tile;
        }

        // Low bit selects the direction through one piece of the polyline.
        internal readonly Span[] spans;
        internal readonly int[] streets=new int[Grid.Count];
        internal readonly int[] next, first;
        internal readonly int side;
        static readonly ConditionalWeakTable<RealRegion,MappedStreets> graphs=new ConditionalWeakTable<RealRegion,MappedStreets>();
        internal static MappedStreets For(RealRegion region)=>graphs.GetValue(region,Create);
        static MappedStreets Create(RealRegion region)=>new MappedStreets(region);
        internal static Vector3 Right(Vector3 d)=>new Vector3(d.z,0,-d.x);
        internal static int TileAt(Vector3 p)=>Grid.Index(Clamp(RoundToInt(p.x/16),0,Grid.N-1),Clamp(RoundToInt(p.z/16),0,Grid.N-1));

        // Vector tiles are clipped independently. Quantization joins the same
        // endpoint on both sides of a seam without connecting parallel lanes.
        internal static int Node(Vector3 p)=>RoundToInt(p.x*4)+(RoundToInt(p.z*4)<<16);
        MappedStreets(RealRegion r)
        {
            side=r.world==8 || r.world==9?-1:1;
            Array.Fill(streets,-1);
            int count=0;
            foreach(var f in r.RoadLines())
            {
                if(f.type!=5 && (f.type!=2 || f.width<4))continue;
                for(int j=1;j<f.points.Length;j++)
                {
                    float length=(f.points[j]-f.points[j-1]).magnitude;
                    if(length>=.13f)count+=CeilToInt(length/20);
                }
            }
            spans=new Span[count];

            int k=0;
            var heads=new Dictionary<long,int>(count);
            void Join(int edge,Vector3 p)
            {
                int location=Node(p);
                int layer=spans[edge>>1].layer;
                if(layer==0&&!spans[edge>>1].path&&joins.TryGetValue(location,out int to))location=to;
                long key=(uint)location;
                if(layer!=0&&!r.mouths.Contains(location))
                    key|=(long)(r.boreJunctions.Contains(location)?int.MinValue:layer)<<32;
                next[edge]=heads.TryGetValue(key,out int existing)?existing:-1;
                heads[key]=edge;
            }
            foreach(var f in r.RoadLines())
            {
                // The 3.9 m class is private/service access, omitted from the
                // drivable road graph by the importer.
                if(f.type!=5 && (f.type!=2 || f.width<4))continue;
                bool path=f.type==5;
                float marker=MappedArt.FirstTree(Geo.Hash((uint)f.seed+637u));
                for(int j=1;j<f.points.Length;j++)
                {
                    Vector3 start=f.points[j-1],delta=f.points[j]-start;
                    float length=delta.magnitude;
                    if(length<.13f){if(length>=.02f)marker-=length;continue;}
                    int pieces=CeilToInt(length/20);
                    Vector3 step=delta/pieces,dir=delta/length;
                    for(int q=0;q<pieces;q++,k++)
                    {
                        Vector3 a=start+step*q;
                        int tile=TileAt(a+step*.5f);
                        spans[k]=new Span{
                            road=f,segment=j,origin=a,end=q+1==pieces?f.points[j]:start+step*(q+1),dir=dir,length=length/pieces,half=f.width*.5f,tile=tile,underpass=f.height<0,
                            treeMarker=marker-q*(length/pieces),
                            rise=f.height>0&&(f.type==2||r.world==8&&RealRegion.Westminster(a))?r.Deck(a):0,
                            fall=f.height>0&&(f.type==2||r.world==8&&RealRegion.Westminster(a+step))?r.Deck(a+step):0,
                            layer=f.height<0&&r.bores.Count>0?(int)f.height:0,
                            oneWay=(sbyte)SignOf(f.minHeight),link=streets[tile],path=path,
                            sidewalk=!path && f.width>5 && f.width<9.4f && f.height<=.001f,
                            y=Max(0,f.height)+(path?.067f:.085f+f.width*.001f)
                        };
                        streets[tile]=k;

                    }
                    marker-=length;
                }
            }
            spans=SplitJunctions(r);
            next=new int[spans.Length*2];first=new int[spans.Length*2];
            Array.Fill(streets,-1);
            for(int i=0;i<spans.Length;i++)
            {
                ref var s=ref spans[i];
                s.link=streets[s.tile];streets[s.tile]=i;
                Join(2*i,s.origin);Join(2*i+1,s.end);
            }
            // Every edge belongs to one incidence list. Fill both references
            // from that list to avoid a floating-point round trip.
            foreach(int head in heads.Values)
                for(int e=head;e>=0;e=next[e])first[e^1]=head;
            TraceTunnels();
        }
        // Simplification sometimes removes the through road's vertex at a
        // T-junction. Recover intersections with a local segment test. Bridge
        // decks stay disconnected from streets that pass underneath.
        Span[] SplitJunctions(RealRegion region)
        {
            var cuts=new Dictionary<int,List<float>>();
            void Cut(int i,float distance)
            {
                if(distance<.13f || distance>spans[i].length-.13f)return;
                if(!cuts.TryGetValue(i,out var list))cuts[i]=list=new List<float>(2);
                list.Add(distance);
            }
            for(int i=0;i<spans.Length;i++)
            {
                ref var s=ref spans[i];
                if(s.path||s.underpass)continue;
                int x=s.tile%Grid.N,z=s.tile/Grid.N;
                for(int v=Max(0,z-2);v<=Min(Grid.N-1,z+2);v++)
                for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
                for(int j=streets[Grid.Index(u,v)];j>i;j=spans[j].link)
                {
                    ref var r=ref spans[j];
                    if(r.path || r.underpass!=s.underpass || Abs(s.y-r.y)>.1f)continue;
                    float det=s.dir.x*r.dir.z-s.dir.z*r.dir.x;
                    if(Abs(det)<.12f)continue;
                    float dx=r.origin.x-s.origin.x,dz=r.origin.z-s.origin.z;
                    float a=(dx*r.dir.z-dz*r.dir.x)/det;
                    if(a<-.10f || a>s.length+.10f)continue;
                    float b=(dx*s.dir.z-dz*s.dir.x)/det;
                    if(b<-.10f || b>r.length+.10f)continue;
                    if(Abs(Lerp(s.rise,s.fall,a/s.length)-Lerp(r.rise,r.fall,b/r.length))>.35f)continue;
                    Cut(i,a);Cut(j,b);
                }
            }
            RepairSeams(region,Cut);
            if(cuts.Count==0)return spans;
            int count=spans.Length;
            foreach(var list in cuts.Values)
            {
                list.Sort();float d=0;
                foreach(float t in list)if(t-d>=.13f){count++;d=t;}
            }
            int output=0;
            Span[] result=new Span[count];
            for(int i=0;i<spans.Length;i++)
            {
                var s=spans[i];
                if(cuts.TryGetValue(i,out var list))
                {
                    float d=0;
                    foreach(float t in list)if(t-d>=.13f)
                    {
                        Span piece=s;
                        piece.rise=Lerp(s.rise,s.fall,d/s.length);
                        piece.fall=Lerp(s.rise,s.fall,t/s.length);
                        piece.origin+=s.dir*d;piece.end=s.origin+s.dir*t;piece.length=t-d;piece.treeMarker-=d;
                        result[output++]=piece;d=t;
                    }
                    s.rise=Lerp(s.rise,s.fall,d/s.length);
                    s.origin+=s.dir*d;s.length-=d;s.treeMarker-=d;
                }
                result[output++]=s;
            }
            return result;
        }

        static int SignOf(float value)=>value>0?1:value<0?-1:0;
        internal Vector3 Dir(int e)=> (e&1)==0?spans[e>>1].dir:-spans[e>>1].dir;
        internal Vector3 Origin(int e)
        {
            ref Span s=ref spans[e>>1];
            return (e&1)==0?s.origin:s.end;
        }
        internal bool CanDrive(int e)
        {
            ref Span s=ref spans[e>>1];
            return !s.path && ((e&1)==0?s.oneWay>=0:s.oneWay<=0);
        }
        internal float Offset(int e,bool walk,float lane)
        {
            ref Span s=ref spans[e>>1];
            if(walk)return s.path?.32f+lane*.095f:s.half+.46f+lane*.13f;
            if(s.oneWay!=0 && s.half<3.0f)return 0;
            float lateral=Min(s.half*.5f,1.92f);
            return side*lateral*(s.oneWay!=0 && lane<-.63f?-1:1);
        }

        // The final metres of each incoming edge and first metres of the
        // outgoing edge share a quadratic bend, including the same tangent.
        // Straight sections remain exactly parallel to the source polyline.
        internal void Sample(int previous,int edge,int following,float metres,bool walk,float lane,
            out Vector3 p,out Vector3 direction)
        {
            ref Span s=ref spans[edge>>1];
            direction=Dir(edge);
            float offset=Offset(edge,walk,lane);
            p=Origin(edge)+direction*metres+Right(direction)*offset;
            float deck=Lerp(s.rise,s.fall,(edge&1)==0?metres/s.length:1-metres/s.length);
            p.y=s.y+deck+(walk&&!s.path?-.023f:.006f);
            // Routable height stays at street level. The visual path descends
            // continuously across short source edges and tile boundaries.
            if(s.underpass)p.y-=Cover(edge,metres);
            float inset=Min(s.length*.45f,walk?1.7f:4.75f);
            bool enter=metres<inset;
            int other=enter?previous:following;
            float remaining=enter?metres:s.length-metres;
            if(other<0 || remaining>=inset)return;
            ref Span adjacent=ref spans[other>>1];
            inset=Min(inset,adjacent.length*.45f);
            if(remaining>=inset)return;
            int from=enter?other:edge,to=enter?edge:other;
            Vector3 a=Dir(from),b=Dir(to);
            float left=Offset(from,walk,lane),right=Offset(to,walk,lane);
            Vector3 vertex=Origin(to),r0=Right(a),r1=Right(b);
            if(Dot(a,b)>.99999f && Abs(left-right)<.001f && Abs(s.y-adjacent.y)<.001f)return;
            Vector3 u=vertex-a*inset+r0*left,v=vertex+b*inset+r1*right;
            float t=.5f+(enter?1:-1)*.5f*remaining/inset;
            float dot=Dot(a,b);
            Vector3 pivot=vertex+(r0*left+r1*right)/Max(1.02f,1+dot);
            if(!walk && dot<.92f)
            {
                // Keep the inner lane from folding back at short junctions.
                float limit=Min(inset*.57f,Min(s.half,adjacent.half)-1.12f);
                pivot=vertex+Vector3.ClampMagnitude(pivot-vertex,Max(0,limit));
            }
            Vector3 m=u+(pivot-u)*t,n=pivot+(v-pivot)*t;
            p=m+(n-m)*t;
            p.y=deck+Lerp(spans[from>>1].y,spans[to>>1].y,t)+(walk&&!s.path?-.023f:.006f);
            if(s.underpass)p.y-=Cover(edge,metres);
            if((n-m).sqrMagnitude>.0001f)direction=(n-m).normalized;
        }
        static float Dot(Vector3 u,Vector3 v)=>u.x*v.x+u.z*v.z;

        // Find the closest actual street, not the nearest tile midpoint.
        internal int Closest(Vector3 point,Vector3 heading,out float distance,bool walk=false)
        {
            int x=RoundToInt(point.x/16),z=RoundToInt(point.z/16);
            int best=-1;float score=1e9f;
            distance=0;
            for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
            for(int i=streets[Grid.Index(u,v)];i>=0;i=spans[i].link)
            {
                ref Span s=ref spans[i];
                if(s.underpass||s.path&&!walk)continue;
                float d=Clamp(Dot(point-s.origin,s.dir),0,s.length);
                Vector3 delta=point-(s.origin+s.dir*d);
                int e=i*2+((walk||s.oneWay==0?Dot(s.dir,heading)<0:s.oneWay<0)?1:0);
                float value=Dot(delta,delta)+3*(1-Dot(Dir(e),heading));
                if(walk&&!s.path&&!s.sidewalk)value+=6;
                if(value>=score)continue;
                score=value;best=e;distance=(e&1)==0?d:s.length-d;
            }
            return best;
        }
    }
}
