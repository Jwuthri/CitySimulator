using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Both operators bake their outdoor structures with the ordinary city
    // material. Only the planner mesh is drawn through the ground.
    static class MetroGuideway
    {
        static readonly Color32 Iron=C(0x364e5b),Steel=C(0xb9cbd0),Concrete=C(0xc5c3b7),
            Ballast=C(0x465058),Dark=C(0x192f3c),Light=C(0xffefbf,225);
        static Vector3 Right(Vector3 d)=>new Vector3(d.z,0,-d.x).normalized;
        static Vector3 Forward(Vector3 r)=>new Vector3(-r.z,0,r.x);
        static float Facing(Vector3 f)=>Atan2(f.x,f.z)*Rad2Deg;

        internal static void Build(Geo g,MetroProfile profile,IList<Vector3> points,IList<float> distance,
            MetroTrack local,Color32 tint,bool surface,Tile[] tiles,Geo opening=null)
        {
            if(surface&&profile.Mask==0)return;
            if(surface){
                tint.a=0;
                profile.supports.Clear();
                profile.cuts.Clear();
            }
            int last=points.Count-1;
            Vector3 r=Right(points[1]-points[0]);
            float nextPier=0;
            for(int k=0;k<last;k++){
                Vector3 a=points[k],b=points[k+1];
                var s=Right(points[Min(k+2,last)]-a);
                if(local!=null){r=local.Right[k];s=local.Right[k+1];}
                float start=distance[k],end=distance[k+1];
                a.y=profile.Height(start);b.y=profile.Height(end);
                if(local!=null){
                    if(k==0)a-=Forward(r)*18;
                    if(k==last-1)b+=Forward(s)*18;
                }
                if(surface){
                    if(Max(a.y,b.y)<MetroProfile.Portal){r=s;continue;}
                    if(Min(a.y,b.y)<MetroProfile.Mouth&&Max(a.y,b.y)>=MetroProfile.Mouth){
                        float u=InverseLerp(a.y,b.y,MetroProfile.Mouth);
                        var mouth=Vector3.Lerp(a,b,u);
                        var side=Vector3.Lerp(r,s,u).normalized;
                        bool rising=a.y<b.y;
                        float m=Lerp(start,end,u);
                        Portal(g,opening,mouth,Forward(side)*(rising?1:-1),tint,profile,m,rising?1:-1);
                        if(rising)RetainingWall(g,opening,mouth,b,side,s);
                        else RetainingWall(g,opening,a,mouth,r,side);
                    }else if(Min(a.y,b.y)>=MetroProfile.Mouth&&Min(a.y,b.y)<5.8f)
                        RetainingWall(g,opening,a,b,r,s);
                    if(Min(a.y,b.y)<5.8f&&Max(a.y,b.y)>MetroProfile.Mouth){
                        var groundA=a;var groundB=b;groundA.y=groundB.y=0;
                        profile.cuts.Add((groundA,groundB));
                    }
                    var mid=(a+b)*.5f;
                    int x=RoundToInt(mid.x/Grid.Size),z=RoundToInt(mid.z/Grid.Size);
                    if(Grid.Inside(x,z)&&tiles.Length==Grid.Count){
                        if(mid.y>=5.85f && start>=nextPier && !profile.Split(Grid.Index(x,z)) && !Streets.Intersection(Streets.Links(tiles,x,z))){
                            var dir=Forward((r+s).normalized);
                            bool cycle=CycleTracks.Active(tiles[Grid.Index(x,z)]);
                            float half=cycle?6.51f:4.64f;
                            bool station=profile.NearPlatform((start+end)*.5f);
                            if((!cycle||!station)&&ClearPier(mid,dir,half)){
                                bool seating=!station&&!cycle&&!RealRegion.Active&&
                                    tiles[Grid.Index(x,z)].kind==Kind.Road&&mid.y>6.84f;
                                Pier(g,mid,dir,half,seating,tint);
                                mid.y=0;
                                profile.supports.Add((mid,dir,half,seating));
                                nextPier=start+27;
                            }
                        }
                    }
                }
                float w0=local?.Lane(start)??1.72f,w1=local?.Lane(end)??1.72f;
                Segment(g,a,b,r,s,w0,w1,tint,surface,k);
                r=s;
            }
        }

        static void Segment(Geo g,Vector3 a,Vector3 b,Vector3 r,Vector3 s,
            float w0,float w1,Color32 tint,bool surface,int index)
        {
            var up=Vector3.up;
            const float edge=4.28f;
            void Band(float left,float right,float height,Color32 color){
                var u=a+up*height;var v=b+up*height;
                g.Quad(u+left*r,v+left*s,v+right*s,u+right*r,color);
            }
            float width=!surface&&Max(a.y,b.y)<0?7.72f:edge;
            Band(-width,width,-.29f,surface?Ballast:Dark);
            if(surface)Band(edge,-edge,-1.28f,Iron);
            int n=Clamp(RoundToInt((b-a).magnitude/1.25f),1,24);
            for(int sign=-1;sign<=1;sign+=2){
                var x=a+r*(sign*edge);var y=b+s*(sign*edge);
                if(surface){
                    var u=sign>0?x:y;var v=sign>0?y:x;
                    g.Quad(v-up*1.28f,u-up*1.28f,u-.29f*up,v-.29f*up,Iron);
                    g.Beam(x-.38f*up,y-.38f*up,.21f,Concrete);
                    g.Beam(x-1.12f*up,y-1.12f*up,.13f,tint);
                    if(Min(a.y,b.y)>5.8f){
                        // Pressed steel web with diagonal ribs between chords.
                        var l=x+sign*r*.083f;
                        var h=y+sign*s*.083f;
                        int bays=Clamp(RoundToInt((h-l).magnitude/2.1f),1,8);
                        for(int j=0;j<bays;j++){
                            var c=Vector3.Lerp(l,h,j/(float)bays);
                            var d=Vector3.Lerp(l,h,(j+1f)/bays);
                            var web=C(0x668780);
                            g.Beam(c-up*.44f,d-up*1.09f,.102f,web);
                            g.Beam(c-up*1.09f,d-up*.44f,.102f,web);
                            g.Beam(c-up*.4f,c-up*1.13f,.114f,web);
                        }
                        g.Beam(x-up*1.27f,y-up*1.27f,.21f,C(0x294e4c));
                        if(index%3==0){
                            var start=x-r*sign*1.31f-up*1.328f;
                            var end=y-s*sign*1.31f-up*1.328f;
                            g.Beam(start,Vector3.Lerp(start,end,.73f),.092f,Light);
                        }
                    }
                    g.Beam(x-.06f*up,y-.06f*up,.52f,Concrete);
                    g.Beam(x+.27f*up,y+.27f*up,.14f,Iron);
                }else{
                    Band(sign*4-.21f,sign*4+.21f,-.17f,tint);
                    if(Max(a.y,b.y)<0){
                        // Inside faces only. The near wall is cut away for the viewer.
                        var u=a+sign*r*7.72f;var v=b+sign*s*7.72f;
                        if(sign<0)(u,v)=(v,u);
                        float wall=Min(-u.y,-v.y);
                        var top=u;var next=v;top.y=next.y=0;
                        var rim=up*Min(.42f,wall*.1f);
                        if(wall>5){
                            g.Quad(u-.3f*up,v-.3f*up,v+3.84f*up,u+3.84f*up,Dark,Dark,Iron,Iron);
                            g.Quad(u+3.84f*up,v+3.84f*up,v+4*up,u+4*up,index%3==0?Light:Iron);
                            u+=4.3f*up;v+=4.3f*up;
                        }
                        g.Quad(u-.3f*up,v-.3f*up,next-rim,top-rim,Iron,Iron,Dark,Dark);
                        g.Quad(top-rim,next-rim,next,top,Concrete);
                    }
                }
                if(sign>0 && w0==0 && w1==0)continue;
                var p=a+sign*w0*r;var q=b+sign*w1*s;
                for(int j=0;j<n;j++){
                    float t=(j+.5f)/n;
                    var normal=Vector3.Lerp(r,s,t);
                    var mid=Vector3.Lerp(p,q,t)-up*.21f;
                    var step=(b-a)*(.135f/Max(.1f,(b-a).magnitude));
                    g.Quad(mid-step-1.32f*normal,mid+step-1.32f*normal,
                        mid+step+1.32f*normal,mid-step+1.32f*normal,surface?Dark:Iron);
                }
                for(int i=-1;i<=1;i+=2){
                    var u=p+r*(.83f*i)-up*.1f;
                    var v=q+s*(.83f*i)-up*.1f;
                    g.Quad(u-.088f*r,v-.088f*s,v+.088f*s,u+.088f*r,Steel);
                }
            }
        }

        static bool ClearPier(Vector3 p,Vector3 forward,float half)
        {
            if(!RealRegion.Active)return true;
            var roads=MappedStreets.For(RealRegion.Current);
            p.y=0;
            for(int i=-1;i<=1;i+=2){
                var q=p+i*half*Right(forward);
                int edge=roads.Closest(q,Vector3.zero,out _);
                if(edge<0)continue;
                var span=roads.spans[edge>>1];
                var a=q-span.origin;
                float r=span.half+.78f;
                if((a-span.dir*Clamp(Vector3.Dot(a,span.dir),0,span.length)).sqrMagnitude<r*r)return false;
            }
            return true;
        }

        static void Pier(Geo g,Vector3 p,Vector3 forward,float half,bool seating,Color32 paint)
        {
            float h=p.y-1.48f;
            p.y=0;g.origin=p;g.yaw=Facing(forward);
            var enamel=C(0x254847);var patina=C(0x548077);
            var sand=C(0xb8aa91);
            g.Box(0,h,0,2*half+.94f,.49f,1.41f,enamel);
            g.Box(0,h-.225f,0,2*half+1.08f,.083f,1.54f,patina);
            // Segmental masonry arch. The spandrels sit above the traffic
            // envelope, with a recessed soffit behind the two dressed faces.
            Vector3 Arch(int i,float radius,float z){
                float angle=PI*i/16;
                return new Vector3((half-.27f+radius)*Cos(angle),h-1.75f+(1.21f+radius)*Sin(angle),z);
            }
            for(int i=0;i<16;i++){
                g.Quad(Arch(i,0,-.55f),Arch(i,0,.55f),Arch(i+1,0,.55f),Arch(i+1,0,-.55f),sand);
                for(int face=-1;face<=1;face+=2){
                    int l=face>0?i:i+1,r=face>0?i+1:i;
                    float z=face*.56f;
                    var a=Arch(l,0,z);var b=Arch(r,0,z);
                    var c=Arch(r,.311f,z);var d=Arch(l,.311f,z);
                    g.Quad(a,d,c,b,i%2==0?Concrete:sand);
                    var top=c;var next=d;top.y=next.y=h-.19f;
                    g.Quad(d,next,top,c,patina);
                    g.Beam(a,b,.067f,enamel);
                }
            }
            for(int side=-1;side<=1;side+=2){
                float x=side*half;
                g.Box(x,h*.5f,0,.61f,h,1.02f,enamel);
                for(int face=-1;face<=1;face+=2){
                    g.Box(x,h*.48f,face*.54f,.8f,h*.92f,.105f,patina);
                    g.Box(x,h*.46f,face*.606f,.49f,h*.68f,.044f,enamel);
                    for(int k=0;k<4;k++)g.Box(x,h-1.51f+.299f*k,face*.633f,.086f,.086f,.05f,Steel);
                }
                for(int k=0;k<3;k++)g.Box(x,.22f+k*.35f,0,1.03f-.04f*k,.333f,1.49f-.04f*k,k%2==0?sand:Concrete);
                g.Box(x,h-1.64f,0,1.01f,.23f,1.49f,Concrete);
                g.Box(x,h-.49f,0,.9f,.13f,1.32f,paint);
                g.Box(x,h-1.82f,0,.84f,.095f,1.29f,Light);
                if(seating){
                    // Bench backs face the kerb. Leave the outer footway free.
                    for(int j=-1;j<=1;j++){
                        g.Box(x+.174f*j,.55f,2.01f,.143f,.089f,2.33f,C(0xa86439));
                        g.Box(x-side*.24f,.894f+j*.146f,2.01f,.077f,.116f,2.33f,C(0xa86439));
                    }
                    for(int j=-1;j<=1;j+=2)g.Box(x,.307f,2.01f+j*.91f,.44f,.47f,.094f,Iron);
                }
            }
            g.origin=default;g.yaw=0;
        }

        // On the approach the bridge beams give way to a solid abutment,
        // then to the inside faces of a cutting with a continuous guardrail.
        static void RetainingWall(Geo g,Geo opening,Vector3 a,Vector3 b,Vector3 r,Vector3 s)
        {
            if(Min(a.y,b.y)<.7f){
                var u=a;var v=b;u.y=v.y=.15f;
                opening.Quad(u-r*4.19f,v-s*4.19f,v+s*4.19f,u+r*4.19f,Dark);
            }
            for(int sign=-1;sign<=1;sign+=2){
                Vector3 footA=a+r*(sign*4.18f),footB=b+s*(sign*4.18f);
                Vector3 highA=footA,highB=footB;
                highA.y=Max(.42f,a.y+.12f);highB.y=Max(.42f,b.y+.12f);
                footA.y=Min(-.16f,a.y-.45f);footB.y=Min(-.16f,b.y-.45f);
                Vector3 up=Vector3.up;
                // Darker concrete near the ballast, precast coping above.
                if(sign<0){
                    (footA,footB)=(footB,footA);
                    (highA,highB)=(highB,highA);
                }
                g.Quad(footA,footB,highB,highA,Ballast,Ballast,Concrete,Concrete);
                g.Quad(footB,footA,highA,highB,Iron,Iron,Concrete,Concrete);
                g.Beam(highA,highB,.34f,Concrete);
                for(int rail=1;rail<=2;rail++)
                    g.Beam(highA+up*(.46f*rail),highB+up*(.46f*rail),.075f,Iron);
                int posts=Max(1,CeilToInt((highA-highB).magnitude/2.45f));
                for(int j=0;j<posts;j++){
                    var p=Vector3.Lerp(highA,highB,j/(float)posts);
                    g.Beam(p,p+up*.94f,.083f,Iron);
                }
                g.Beam(footA,highA,.15f,Steel);
            }
        }

        // Local +Z faces daylight. The arch springs from the retaining
        // walls. Its lining follows the same vertical curve as the wheels.
        static void Portal(Geo g,Geo opening,Vector3 p,Vector3 forward,Color32 paint,MetroProfile profile,float m,int sign)
        {
            g.origin=p;g.yaw=Facing(forward);
            const float half=4.11f;
            var shadow=C(0x111a20);var stone=C(0xacaeaa);
            float Roof(float x)=>3.66f+1.32f*Sqrt(Max(0,1-x*x/(half*half)));
            float Drop(float z)=>profile.Height(m+z*sign)-p.y;
            Vector3 At(float x,float z)=>new Vector3(x,Roof(x)+Drop(z),z);
            // Cut only the ground inside the barrel vault. The corners
            // rejoin the street sooner than the centre of the arch.
            float Cover(float x){
                float low=0,high=64;
                for(int i=0;i<10;i++){
                    float t=(low+high)*.5f;
                    if(p.y+Drop(-t)+Roof(x)+.22f>0)low=t;else high=t;
                }
                return low;
            }
            float depth=Max(14,Cover(0)+5);
            var edge=Right(forward);
            var lip=new Vector3(p.x,.15f,p.z);
            float cover=Cover(half);
            // Deep reveals, cast voussoirs and concrete cap. Grade drops
            // away behind the face, leaving a low, planted earth cover.
            for(int j=0;j<18;j++){
                float a=half*Cos(j*PI/18),b=half*Cos((j+1)*PI/18);
                float next=Cover(b);
                var left=lip+edge*b;var right=lip+edge*a;
                opening.Quad(left-forward*next,left+forward*.1f,right+forward*.1f,right-forward*cover,Dark);
                cover=next;
                var u=At(a,0);var v=At(b,0);
                var o=u+new Vector3(a*.09f,.53f,0);
                var q=v+new Vector3(b*.09f,.53f,0);
                g.Quad(u,o,q,v,j%2==0?Concrete:stone);
                g.Beam(u,v,.14f,Iron);
                g.Beam(o,q,.13f,Concrete);
                for(int k=0;k<4;k++){
                    float z=-depth*k/4,w=-depth*(k+1)/4;
                    g.Quad(At(a,z),At(b,z),At(b,w),At(a,w),k==0?Iron:shadow);
                    var l=At(a,z)+new Vector3(a*.09f,.53f,0);
                    var h=At(b,z)+new Vector3(b*.09f,.53f,0);
                    var x=At(a,w)+new Vector3(a*.09f,.53f,0);
                    var y=At(b,w)+new Vector3(b*.09f,.53f,0);
                    g.Quad(l,x,y,h,k==0?stone:C(0x718367));
                }
            }
            // Recess the dark end behind the crest. A full car fits past
            // the opening before the city renderer stops submitting it.
            g.Box(0,Drop(-depth)+2,-depth,8.56f,6,.25f,shadow);
            for(int side=-1;side<=1;side+=2){
                float x=side*4.28f;
                g.Box(x,1.86f,0,.43f,4.44f,.74f,Concrete);
                g.Box(x,3.66f,0,.62f,.29f,.98f,stone);
                g.Box(x,3.39f,.44f,.53f,.19f,.2f,paint);
                g.Box(x,1.21f,.42f,.49f,1.61f,.22f,Iron);
                for(int k=0;k<4;k++)
                    g.Box(x,1.78f-k*.36f,.55f,.44f,.14f,.04f,C(0xfad071));
                for(int k=0;k<4;k++){
                    float z=-depth*k/4,w=-depth*(k+1)/4;
                    var l=new Vector3(x,Drop(z)+1.65f,z);
                    var h=new Vector3(x,Drop(w)+1.65f,w);
                    var wall=Vector3.up*2.37f;
                    g.Quad(l-wall,l+wall,h+wall,h-wall,shadow);
                    g.Quad(l-wall,h-wall,h+wall,l+wall,Iron);
                    var lamp=new Vector3(-.29f*side,1.66f,0);
                    g.Beam(l+lamp,Vector3.Lerp(l,h,.54f)+lamp,.129f,Light);
                    // Fade the amber spill down the tunnel lining.
                    var lit=C(0x594839,71);
                    var a=l+lamp-new Vector3(0,.08f,0);
                    var b=Vector3.Lerp(l,h,.54f)+lamp-new Vector3(0,.08f,0);
                    var fall=new Vector3(.05f*side,2.59f,0);
                    if(side>0)(a,b)=(b,a);
                    g.Quad(a,b,b-fall,a-fall,lit,lit,shadow,shadow);
                }
            }
            g.origin=default;g.yaw=0;
        }

    }
}
