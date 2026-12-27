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
            MetroTrack local,Color32 tint,bool surface,Tile[] tiles)
        {
            if(surface&&profile.Mask==0)return;
            if(surface){
                tint.a=0;
                profile.overhead.Clear();
                profile.supports.Clear();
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
                    if(Min(a.y,b.y)<MetroProfile.Portal){
                        float u=InverseLerp(a.y,b.y,MetroProfile.Portal);
                        var p=Vector3.Lerp(a,b,u);
                        var side=Vector3.Lerp(r,s,u).normalized;
                        bool rising=a.y<b.y;
                        Portal(g,p,Forward(side)*(rising?1:-1),tint);
                        if(rising){a=p;r=side;start=Lerp(start,end,u);}
                        else {b=p;s=side;end=Lerp(start,end,u);}
                    }
                    var mid=(a+b)*.5f;
                    int x=RoundToInt(mid.x/Grid.Size),z=RoundToInt(mid.z/Grid.Size);
                    if(Grid.Inside(x,z)&&tiles.Length==Grid.Count){
                        int tile=Grid.Index(x,z);
                        profile.overhead.Add(tile);
                        if(start>=nextPier && !Streets.Intersection(Streets.Links(tiles,x,z))){
                            var dir=Forward((r+s).normalized);
                            Pier(g,mid,dir,tint);
                            mid.y=0;
                            profile.supports.Add((mid,dir,false));
                            nextPier=start+27;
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

        static void Pier(Geo g,Vector3 p,Vector3 forward,Color32 paint)
        {
            float h=p.y-1.48f;
            p.y=0;g.origin=p;g.yaw=Facing(forward);
            g.Box(0,h,0,10.02f,.52f,1.37f,Iron);
            for(int side=-1;side<=1;side+=2){
                float x=side*4.64f;
                g.Box(x,h*.5f,0,.65f,h,1.08f,Concrete);
                g.Box(x,.53f,0,.96f,1.12f,1.36f,Iron);
                g.Box(x,h-.57f,0,.85f,.74f,1.26f,Iron);
                g.Box(x,h-.9f,0,.88f,.13f,1.29f,paint);
                g.Beam(new Vector3(x,h-2.43f,0),new Vector3(side*2.12f,h,0),.44f,Iron);
            }
            g.origin=default;g.yaw=0;
        }

        // The covered approach conceals the part of the descent that occupies
        // the street clearance envelope. A full carriage fits inside the hood.
        static void Portal(Geo g,Vector3 p,Vector3 forward,Color32 paint)
        {
            g.origin=p;g.yaw=Facing(forward);
            g.Box(0,2.73f,-6,9,9.12f,.52f,Dark);
            for(int i=-3;i<=3;i++)g.Box(i*1.12f,2.68f,-6.36f,.16f,8.77f,.23f,Iron);
            g.Box(0,7.35f,1,9.58f,.46f,15,Iron);
            g.Box(0,7.58f,1,8.96f,.12f,14.68f,Concrete);
            g.Box(0,6.99f,8.41f,9.17f,.39f,.36f,paint);
            g.Box(0,6.63f,8.35f,7.52f,.18f,.22f,Light);
            g.Box(0,-1.64f,1,9.2f,.51f,15,Iron);
            for(int side=-1;side<=1;side+=2){
                float x=4.44f*side;
                g.Box(x,2.83f,1,.31f,8.74f,15,Iron);
                for(int j=-2;j<=2;j++){
                    float z=1+j*3.6f;
                    g.Box(x,2.83f,z,.64f,8.81f,.46f,Concrete);
                    if(j<2){
                        g.Box(x+side*.18f,3.74f,z+1.8f,.18f,3.76f,2.96f,Dark);
                        for(int n=-3;n<=3;n++)
                            g.Box(x+side*.32f,3.74f+n*.47f,z+1.8f,.21f,.14f,2.86f,Iron);
                    }
                }
                g.Box(x+side*.28f,1.36f,1,.22f,.23f,14.7f,paint);
                g.Box(x+side*.28f,-.98f,1,.22f,.41f,14.7f,Concrete);
            }
            g.origin=default;g.yaw=0;
        }

        internal static void Station(Geo g,Color32 paint,bool terminal,MetroProfile profile)
        {
            paint.a=0;
            float offset=terminal?4:5.69f;
            for(int side=-1;side<=1;side+=2){
                float x=offset*side;
                g.Box(x,-.72f,0,3.18f,.48f,36,Iron);
                g.Box(x,.01f,0,3.08f,1.35f,36,Concrete);
                g.Box(x,3.82f,0,3.21f,.18f,24.7f,Iron);
                g.Box(x,3.94f,0,2.98f,.08f,24.47f,Concrete);
                g.Box(x,4.02f,0,1.78f,.09f,23.99f,C(0x57818a));
                g.Box(x-1.57f*side,3.77f,0,.14f,.28f,24.72f,paint);
                g.Box(x,3.69f,0,.23f,.06f,23.8f,Light);
                for(int j=-1;j<=1;j++)
                    g.Beam(new Vector3(x+side*1.22f,2.78f,j*7.74f),new Vector3(x-.98f*side,3.79f,j*7.74f),.13f,Iron);
                // Glass-sided lifts link the platforms to the sidewalks.
                float lift=5.65f*side;
                float h=MetroProfile.Deck;
                var center=g.WorldPoint(new Vector3(lift,-h,side*9.5f));
                profile.supports.Add((center,Quaternion.Euler(0,g.yaw,0)*Vector3.forward,true));
                g.Box(lift,-h*.5f,side*9.5f,1.98f,h,2.53f,C(0x426373));
                for(int j=0;j<=4;j++)g.Box(lift,-j*h*.24f,side*9.5f,2.12f,.19f,2.65f,Iron);
                g.Box(lift,1.37f-h,side*9.5f,2.05f,2.74f,2.57f,Concrete);
                g.Box(lift,2.91f-h,side*9.5f,2.22f,.38f,2.71f,paint);
                for(int face=-1;face<=1;face+=2){
                    float z=side*9.5f+face*1.3f;
                    g.Box(lift,1.22f-h,z,1.59f,2.44f,.07f,Iron);
                    g.Box(lift,1.22f-h,z+face*.045f,1.39f,2.27f,.05f,Steel);
                    g.Box(lift,1.22f-h,z+face*.08f,.026f,2.27f,.03f,Dark);
                    g.Box(lift,3.94f-h,z,1.62f,1.62f,.14f,paint);
                    MetroArt.Letter(g,new Vector3(lift,3.94f-h,z+face*.15f),.47f,C(0xedffff,196));
                }
            }
        }
    }
}
