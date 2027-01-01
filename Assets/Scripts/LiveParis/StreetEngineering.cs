using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        // The original sign record owns the way number, so refreshes cannot
        // attach a width or a passing restriction to a different edition.
        internal const int Smooth=2048,Rough=4096,Bridge=8192,Circle=16384,Unlit=32768,
            Calmed=65536,Link=131072,Cycle=262144,Express=524288,NoWalk=1048576,
            NoPass=2097152,CurbLane=4194304;
        internal int Features(int k)=>roadTags.TryGetValue(rules[k].way,out var r)?r.b:0;
        internal float Carriageway(int k){
            float w=2*graph.spans[k].half;
            return roadTags.TryGetValue(rules[k].way,out var r)&&r.q.x>0?Min(w,r.q.x):w;
        }
        internal bool PierClear(Vector3 at){
            int x=RoundToInt(at.x/16),z=RoundToInt(at.z/16);
            for(int j=Max(0,z-3);j<=Min(Grid.N-1,z+3);j++)
            for(int i=Max(0,x-3);i<=Min(Grid.N-1,x+3);i++)
            for(int k=graph.streets[Grid.Index(i,j)];k>=0;k=graph.spans[k].link){
                ref var s=ref graph.spans[k];
                if(s.underpass||s.y>=.14f)continue;
                Vector3 d=at-s.origin;d.y=0;
                if((d-s.dir*Clamp(Vector3.Dot(d,s.dir),0,s.length)).magnitude<s.half+2.4f)return false;
            }
            return true;
        }
        internal bool PassingLane(int k){
            ref var s=ref graph.spans[k];
            int flags=Features(k);
            return !s.underpass&&s.oneWay!=0&&rules[k].lanes>=2&&Carriageway(k)>=6.5f&&
                   (flags&(NoPass|Cycle|Circle|Calmed|CurbLane|64))==0;
        }
        internal float SurfacePace(int k){
            if(!roadTags.TryGetValue(rules[k].way,out var r))return 1;
            float rough=(r.b&7)==5?.55f:(r.b&7)==3?.73f:(r.b&Rough)!=0?.86f:1;
            return rough*Clamp(1-Abs(r.q.z)*.012f,.68f,1);
        }
        static readonly Color32 Pavement=C(0x535459),Kerb=C(0xb9b5aa),Grate=C(0x36383a),Chalk=C(0xe3ddce);
        internal int JunctionArms(int e,List<int> arms){
            arms.Clear();
            for(int j=graph.first[e^1];j>=0;j=graph.next[j]){
                ref var s=ref graph.spans[j>>1];
                if(s.underpass||s.path||s.y>.18f)continue;
                var d=graph.Dir(j);bool duplicate=false;
                foreach(int old in arms)if(Vector3.Dot(graph.Dir(old),d)>.94f){duplicate=true;break;}
                if(!duplicate)arms.Add(j);
            }
            return arms.Count;
        }
        void Engineering(Geo g,int tile,int lod){
            if(lod>1)return;
            int x0=tile%32*16,z0=tile/32*16;
            var arms=new List<int>(8);
            for(int z=z0;z<z0+16;z++)for(int x=x0;x<x0+16;x++)
            for(int k=graph.streets[Grid.Index(x,z)];k>=0;k=graph.spans[k].link){
                ref var s=ref graph.spans[k];
                if(s.path||s.underpass||s.y>.18f)continue;
                for(int e=2*k;e<=2*k+1;e++){
                    if(graph.first[e^1]!=e||JunctionArms(e,arms)<3)continue;
                    JunctionApron(g,graph.Origin(e),arms,lod);
                }
                if(lod!=0||s.length<10)continue;
                var p=s.origin+s.dir*(s.length*.5f);
                if(graph.PortalClearance(p)||Crossing(p))continue;
                int flags=Features(k);
                uint seed=Hash((uint)(rules[k].way*317+Node(p)));
                var along=s.dir;
                var across=Right(along);
                float yaw=Atan2(s.dir.x,s.dir.z)*Rad2Deg;
                p.y=s.y+.009f;
                void Box(float a,float b,float w,float l,Color32 c,float up=0)=>
                    g.Box(p+across*a+along*b+Vector3.up*up,new Vector3(w,.008f,l),c,yaw);
                if(seed%6==0){
                    float side=(seed%2==0?1:-1)*(s.half-.47f);
                    if((seed&8)!=0)side=-side;
                    Box(side,0,.43f,.77f,Grate);
                    for(int j=-3;j<=3;j++)Box(side,j*.093f,.37f,.036f,C(0x77736b),.006f);
                }
                if(seed%11==1){
                    var at=p+across*.53f;
                    g.Cylinder(at,.344f,.012f,Grate,14);
                    g.Cylinder(at+Vector3.up*.012f,.286f,.004f,C(0x726e67),14);
                    for(int j=-2;j<=2;j++)Box(.53f,j*.09f,.44f,.019f,Grate,.021f);
                }
                if((flags&Smooth)==0&&seed%((flags&Rough)!=0?4:24)==0){
                    float side=(seed%7-3f)*.27f;
                    Box(side,1,1.38f,2.32f,C(0x49494b));
                    Box(side+.45f,2.3f,.51f,.56f,C(0x47474a),.003f);
                    if((flags&Rough)!=0){
                        var h=p+across*side+s.dir;
                        g.Cylinder(h,.28f,.009f,C(0x78716a),9);
                        g.Cylinder(h+Vector3.up*.01f,.218f,.006f,C(0x302f2e),8);
                    }
                }
                if((flags&Cycle)!=0&&s.half>4.5f&&PaintFree(s,s.length*.41f)){
                    Box(graph.side*(s.half-.85f),0,.092f,s.length*.82f,Chalk);
                }
                if((flags&Calmed)!=0&&s.length>=14&&PaintFree(s,.55f))
                    for(int j=-1;j<=1;j++)Box(0,j*.36f,s.half*1.6f,.115f,Chalk);
                if(PassingLane(k)&&s.length>14&&seed%4==0&&(flags&56)==0&&PaintFree(s,1.55f)){
                    var dir=graph.Dir(k*2+(s.oneWay<0?1:0));
                    float a=Min(s.half*.48f,1.92f);
                    for(int i=-1;i<=1;i+=2){
                        var basePt=p+across*(a*i);
                        g.Beam(basePt-dir*1.43f,basePt+dir*1.35f,.047f,Chalk);
                        for(int j=-1;j<=1;j+=2)g.Beam(basePt+dir*1.35f,
                            basePt+dir*.53f+across*(j*.32f),.06f,Chalk);
                    }
                }
            }
        }

        void JunctionApron(Geo g,Vector3 p,List<int> arms,int lod){
            if(graph.PortalClearance(p))return;
            // Order outward rays and connect the two inner gutter lines with
            // a quadratic curb return. Only fill the wedge outside the strips.
            float Angle(int e){var v=graph.Dir(e);return Atan2(v.x,v.z);}
            arms.Sort((a,b)=>Angle(a).CompareTo(Angle(b)));
            // The crossing strips already cover the centre and receive
            // the asphalt shader's lighting. Fill only uncovered corners.
            p.y=.106f;
            for(int i=0;i<arms.Count;i++){
                int e=arms[i],next=arms[(i+1)%arms.Count];
                ref var s=ref graph.spans[e>>1];
                ref var t=ref graph.spans[next>>1];
                var a=graph.Dir(e);var b=graph.Dir(next);
                float sine=Vector3.Dot(Right(a),b);
                if(sine<.61f)continue;
                float u=(t.half+s.half*Vector3.Dot(a,b))/sine;
                float v=(s.half+t.half*Vector3.Dot(a,b))/sine;
                if(Min(u,v)<.45f||Max(u,v)>8)continue;
                var corner=p+Right(a)*s.half+a*u;
                float r=Min(2.45f,Min(s.length-u,t.length-v)-.25f);
                if(r<.45f||InBuilding(corner))continue;
                Vector3 start=corner+a*r,end=corner+b*r,from=start;
                for(int j=1;j<=4;j++){
                    float f=j*.25f;
                    var to=Vector3.Lerp(Vector3.Lerp(start,corner,f),Vector3.Lerp(corner,end,f),f);
                    g.Tri(corner,from,to,Pavement);
                    if(lod==0)g.Beam(from+Vector3.up*.038f,to+Vector3.up*.038f,.116f,Kerb);
                    from=to;
                }
                if(lod!=0||s.length<9||s.half<3.25f||!graph.CanDrive(e^1))continue;
                if(Crossing(p)||signals.Contains(TileAt(p))){
                    var stop=p+a*(u+4.05f);
                    if(s.length<u+4.6f||NearCrossing(stop,1.7f))continue;
                    var right=Right(-a)*graph.side;
                    g.Beam(stop+right*.23f,stop+right*(s.half-.33f),.052f,Chalk);
                    if((Features(e>>1)&Express)==0){
                        var post=start+Right(a)*.51f+a*.3f;
                        g.Cylinder(post,.092f,.79f,Grate,8);
                        g.Cylinder(post+Vector3.up*.63f,.097f,.112f,city==5?C(0xd5cdb8):city==8?C(0xf4ce57):C(0xdb6334),8);
                    }
                }
            }
        }
    }
}
