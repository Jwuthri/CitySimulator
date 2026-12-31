using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Park with the cab pointing out of the gate. The truck's origin is
        // the load centre, not the wheelbase centre. Both machines use it.
        const float BedHeight=1.28f;
        void SiteTruck(Vector3 bed,bool tipper){
            var old=g.origin;g.origin=g.WorldPoint(bed);
            var paint=tipper?C(0xf5aa18):C(0xe87432);
            var trim=tipper?C(0xab5f0f):C(0x9e4722);
            var tyre=C(0x252b31);var cab=C(0xffedc7);
            B(0,.79f,-.88f,1.75f,.41f,6,Ink);
            B(0,1.15f,0,2.36f,.26f,4.18f,tipper?paint:Lead);
            B(0,1.52f,-3.05f,2.24f,1.02f,1.87f,paint);
            B(0,2.31f,-3.03f,2.12f,1.02f,1.79f,C(0x243e4d));
            B(0,2.88f,-3.03f,2.29f,.17f,1.94f,cab);
            B(0,.92f,-4,2.36f,.32f,.21f,Ink);
            B(0,1.43f,-4,1.25f,.53f,.086f,tyre);
            if(tipper){
                B(0,1.32f,0,2.18f,.095f,4.02f,C(0x644433));
                for(int side=-1;side<=1;side+=2)B(0,1.82f,side*2,2.35f,1.14f,.14f,paint);
                B(0,2.44f,-2.11f,2.43f,.12f,.45f,paint);
                g.Blob(V(0,1.55f,.55f),V(.98f,.64f,1.2f),C(0x795039),(uint)seed);
                g.Blob(V(0,1.56f,-.9f),V(.94f,.57f,.89f),C(0x91633a),(uint)seed+1);
            }else B(0,BedHeight+.015f,0,2.24f,.03f,4.05f,Deck);
            if(Fine){
                for(int i=0;i<4;i++)B(0,1.27f+i*.112f,-4.05f,1.17f,.037f,.032f,Steel);
                B(0,2.34f,-3.94f,.052f,1.02f,.058f,tyre);
                B(0,2.99f,-3.05f,1.02f,.09f,.37f,Lead);
                g.Cylinder(V(.73f,2.97f,-2.74f),.106f,.19f,C(0xff851e,125));
            }
            for(int s=-1;s<=1;s+=2){
                if(tipper){
                    B(1.11f*s,1.84f,0,.145f,1.16f,4.11f,paint);
                    if(Fine){
                        for(int i=-3;i<=3;i++)
                            g.Beam(V(1.20f*s,1.32f,i*.52f-.14f),V(1.20f*s,2.33f,i*.52f+.13f),.083f,trim);
                        B(s*1.17f,2.39f,0,.16f,.14f,4.19f,paint);
                    }
                }
                B(s*.89f,1.39f,-4.03f,.38f,.21f,.07f,C(0xfff1bc,95));
                B(s*.94f,1.14f,2.12f,.35f,.14f,.08f,Red);
                B(s*1.04f,2.34f,-3.89f,.13f,1.02f,.15f,cab);
                B(s*1.04f,2.29f,-2.28f,.15f,1.06f,.36f,paint);
                B(s*1.09f,1.03f,.52f,.35f,.18f,2.75f,tyre);
                B(s*.97f,.74f,-1.54f,.36f,.64f,1,Lead);
                for(int j=0;j<3;j++)TruckWheel(s,j==0?-3.06f:j==1?-.10f:1.14f,tyre);
                if(!Fine)continue;
                B(s*1.12f,1.79f,-3.05f,.048f,.085f,1.71f,cab);
                B(s*1.14f,1.67f,-2.45f,.053f,.081f,.26f,Ink);
                B(s*1.29f,2.19f,-3.82f,.17f,.42f,.13f,Ink);
                B(s*1.17f,2.36f,-3.82f,.28f,.072f,.064f,Lead);
                for(int j=-3;j<=3;j++)B(s*1.19f,1.16f,j*.54f,.04f,.103f,.34f,(j&1)==0?White:Red);
            }
            g.origin=old;
        }
        void TruckWheel(int side,float z,Color32 rubber){
            int count=Fine?14:7;
            Vector3 Point(float x,float r,float a)=>V(x*side,.527f+r*Cos(a),z+r*Sin(a));
            for(int j=0;j<count;j++){
                float a=j*side*2*PI/count,b=(j+1)*side*2*PI/count;
                var p=Point(1.196f,.515f,a);var q=Point(1.196f,.515f,b);
                g.Quad(Point(.87f,.515f,a),Point(.87f,.515f,b),q,p,rubber);
                var u=Point(1.21f,.305f,a);var v=Point(1.21f,.305f,b);
                g.Quad(p,q,v,u,rubber);
                g.Tri(u,v,V(1.219f*side,.527f,z),j%2==0?Lead:Steel);
            }
            if(Fine)B(1.23f*side,.527f,z,.084f,.206f,.206f,Ink);
        }

        // Keep the forecourt clear of every wing and painted annex. The
        // approach, wheels and suspended pallet must fit the same lane.
        static bool TruckLane(Tile t,float w,float d,Rect main,CourtPlan court){
            if(w<13||d<15||t.walkEdges!=0||t.parcel.Active)return false;
            var lane=new Rect(-1.72f,-d*.5f,3.44f,8.4f);
            if(main.Overlaps(lane))return false;
            if(!t.wings.Custom){
                if(Architecture.CustomModel(t)&&!Catalog.Response(t.kind))
                    for(int i=0;i<court.wings;i++)if(court.Return(i).Overlaps(lane))return false;
            }else{
                for(int i=0;i<t.wings.Count;i++)if(t.wings[i].Rect(w,d).Overlaps(lane))return false;
                var patches=new SitePatches(t.wings.site,w,d);
                while(patches.Next(SiteUse.Building,out var r))if(r.Overlaps(lane))return false;
            }
            return true;
        }

        void Earthworks(float width,float depth,int progress,bool hauler){
            var dig=hauler?V(-1.8f,.15f,depth>=24?1.44f:-.42f):V(0,.15f,-1);
            if(Min(width,depth)>5)g.PlaceMachine(new SiteMachine(g,dig,0,0,seed,hauler:hauler));
            if(hauler)SiteTruck(dig+V(3.59f,0,.32f),true);
            if(Min(width,depth)<10)return;
            if(Fine){
                // Two rut pairs lead from the gate. Tread marks follow the
                // bend made by reversing toward the excavator.
                for(int i=0;i<22;i++){
                    float t=i/21f;
                    float z=Lerp(-depth*.5f+.23f,1,t);
                    float x=SmoothStep(0,hauler?1.77f:-.51f,t);
                    for(int s=-1;s<=1;s+=2){
                        float px=x+s*.98f;
                        Top(px,.137f,z,.39f,(depth*.5f+.9f)/21,C(0x71523b));
                        Top(px,.141f,z,.32f,.066f,C(0x4c372c));
                    }
                }
                for(int i=0;i<19;i++){
                    float x=dig.x+Pick(782+i,22)*.105f-1.1f;
                    float z=dig.z+2.2f+Pick(812+i,19)*.087f;
                    float size=.06f+Pick(236+i,9)*.023f;
                    g.Blob(V(x,.145f,z),V(size,size*.74f,size),i%2==0?C(0xa47649):C(0x86552e),(uint)(seed+i));
                }
            }
            int piles=progress<7?2:progress<14?3:4;
            for(int i=0;i<piles;i++){
                float x=-width*.5f+1.71f+.31f*Sin(i*3);
                float h=.79f+Pick(192+i,5)*.17f;
                g.Blob(V(x,.13f,1.82f*i-2.36f),V(1.32f,h,1.49f),i==1?C(0xb9814b):C(0x98623e),(uint)(seed+i));
            }
        }
    }
}
