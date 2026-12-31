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
        // Orient thin panels towards their intended exterior. The same helper
        // handles both sides of the truck and the curved wheel sections.
        void TruckFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 outward,Color32 color){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward)<0)g.Quad(d,c,b,a,color);
            else g.Quad(a,b,c,d,color);
        }

        static Vector3 CabCorner(int i,float x,float front,float rear,float bevel,float y){
            return (i&7) switch {
                0=>V(-x,y,front+bevel),1=>V(-x,y,rear-bevel),
                2=>V(-x+bevel,y,rear),3=>V(x-bevel,y,rear),
                4=>V(x,y,rear-bevel),5=>V(x,y,front+bevel),
                6=>V(x-bevel,y,front),_=>V(-x+bevel,y,front)
            };
        }

        void CabSkin(float y,float x,float front,float rear,float bevel,
                     float yy,float xx,float ff,float rr,float bb,Color32 color,bool cap){
            for(int i=0;i<8;i++){
                int j=(i+1)&7;
                var a=CabCorner(i,x,front,rear,bevel,y);
                var b=CabCorner(j,x,front,rear,bevel,y);
                var c=CabCorner(j,xx,ff,rr,bb,yy);
                var d=CabCorner(i,xx,ff,rr,bb,yy);
                g.Quad(a,b,c,d,color);
                if(cap)g.Tri(V(0,yy,(ff+rr)*.5f),d,c,color);
            }
        }

        void SiteTruck(Vector3 bed,bool tipper){
            var old=g.origin;g.origin=g.WorldPoint(bed);
            var paint=tipper?C(0xf5ad22):C(0xe88a36);
            var trim=tipper?C(0xa96313):C(0xa74e1c);
            var shine=tipper?C(0xffce54):C(0xffb35c);
            var rubber=C(0x252c30);var seal=C(0x344047);
            var glass=C(0x31566a);var reflection=C(0x688b97);
            var roof=C(0xf7e7be);
            // Ladder chassis and cross members remain visible below the body.
            for(int s=-1;s<=1;s+=2)
                B(s*.72f,.81f,-.89f,.19f,.32f,6.06f,Ink);
            for(int j=0;j<5;j++)B(0,.82f,-3.56f+j*1.29f,1.65f,.16f,.17f,Lead);
            B(0,1.15f,0,2.36f,.26f,4.18f,tipper?trim:Lead);

            // Pressed cab panels have clipped corners and a raked windscreen.
            CabSkin(1.13f,1.12f,-4.04f,-2.10f,.18f,
                    1.78f,1.12f,-4.00f,-2.10f,.18f,paint,false);
            CabSkin(1.77f,1.125f,-4.005f,-2.095f,.18f,
                    1.85f,1.11f,-3.985f,-2.10f,.17f,seal,false);
            CabSkin(1.85f,1.105f,-3.974f,-2.105f,.17f,
                    2.72f,1.045f,-3.69f,-2.13f,.17f,glass,false);
            CabSkin(2.71f,1.07f,-3.73f,-2.10f,.17f,
                    2.85f,1.16f,-3.87f,-2.05f,.21f,paint,false);
            CabSkin(2.85f,1.16f,-3.87f,-2.05f,.21f,
                    2.99f,1.07f,-3.78f,-2.14f,.18f,roof,true);
            B(0,1.01f,-4.045f,2.30f,.26f,.25f,rubber);
            B(0,1.48f,-4.054f,1.23f,.42f,.095f,seal);
            if(Fine){
                for(int j=0;j<4;j++)B(0,1.32f+j*.103f,-4.11f,1.12f,.032f,.045f,Lead);
                B(0,1.49f,-4.139f,.17f,.105f,.032f,Steel);
                g.Beam(V(-.69f,1.91f,-3.994f),V(-.21f,2.12f,-3.929f),.035f,rubber);
                g.Beam(V(.24f,1.91f,-3.994f),V(.69f,2.12f,-3.929f),.035f,rubber);
                B(0,3.02f,-2.86f,.84f,.065f,.48f,Lead);
                g.Cylinder(V(.75f,2.97f,-2.47f),.095f,.22f,C(0xff941e,120));
                // Slim reflection on the upper edge follows the windshield.
                TruckFace(V(-.82f,2.60f,-3.735f),V(-.82f,2.66f,-3.716f),
                          V(.75f,2.66f,-3.716f),V(.75f,2.60f,-3.735f),
                          Vector3.back,reflection);
            }
            for(int s=-1;s<=1;s+=2){
                // Window pillars, door seam, handle and mirror stalks.
                g.Beam(V(s*.96f,1.82f,-3.99f),V(s*.90f,2.76f,-3.70f),.089f,paint);
                g.Beam(V(s*1.08f,1.82f,-2.29f),V(s*1.03f,2.75f,-2.30f),.12f,paint);
                B(s*1.11f,1.41f,-2.34f,.036f,.59f,.049f,trim);
                B(s*1.13f,1.69f,-2.57f,.064f,.075f,.29f,seal);
                B(s*1.108f,1.77f,-3.08f,.06f,.058f,1.57f,shine);
                B(s*.87f,1.42f,-4.062f,.41f,.27f,.104f,seal);
                B(s*.87f,1.43f,-4.121f,.34f,.19f,.047f,C(0xffe9ab,95));
                B(s*1.08f,1.40f,-4.09f,.083f,.22f,.073f,C(0xf79c29,45));
                B(s*.89f,.99f,-4.18f,.29f,.094f,.042f,Steel);
                B(s*.94f,1.10f,2.13f,.36f,.17f,.10f,Red);
                if(Fine){
                    g.Beam(V(s*1.06f,2.48f,-3.76f),V(s*1.37f,2.45f,-3.84f),.064f,seal);
                    B(s*1.37f,2.30f,-3.84f,.16f,.45f,.24f,seal);
                    B(s*1.456f,2.31f,-3.84f,.025f,.33f,.17f,reflection);
                    // Fuel tank, step and checker plate between axle groups.
                    B(s*.94f,.81f,-1.77f,.43f,.55f,.91f,Lead);
                    for(int j=0;j<2;j++)B(s*1.17f,.81f,-2.09f+j*.63f,.047f,.53f,.087f,Steel);
                    B(s*1.13f,1.02f,-2.57f,.40f,.12f,.59f,Steel);
                    B(s*1.14f,.82f,-2.57f,.38f,.10f,.52f,Lead);
                }
                if(tipper){
                    // The open body widens towards the rim. External ribs
                    // and rolled rails catch light along the sloping sheets.
                    var lo=V(s*.91f,1.35f,-1.98f);var lr=V(s*.91f,1.35f,1.98f);
                    var hr=V(s*1.19f,2.42f,2.13f);var hf=V(s*1.19f,2.42f,-2.14f);
                    TruckFace(lo,lr,hr,hf,Vector3.right*s,paint);
                    TruckFace(lo-V(s*.09f,0,0),lr-V(s*.09f,0,0),
                              hr-V(s*.09f,0,0),hf-V(s*.09f,0,0),Vector3.left*s,trim);
                    B(s*1.17f,2.43f,0,.19f,.16f,4.39f,shine);
                    B(s*.94f,1.39f,0,.15f,.14f,4.01f,trim);
                    if(Fine)for(int j=0;j<7;j++){
                        float z=-1.73f+j*.57f;
                        g.Beam(V(s*.99f,1.43f,z-.10f),V(s*1.24f,2.36f,z+.07f),.113f,trim);
                        g.Beam(V(s*1.01f,1.48f,z-.10f),V(s*1.25f,2.33f,z+.06f),.048f,shine);
                    }
                }else{
                    B(s*1.15f,1.27f,0,.12f,.15f,4.18f,Lead);
                    if(Fine)for(int j=0;j<6;j++){
                        float z=-1.7f+j*.68f;
                        B(s*1.22f,1.21f,z,.035f,.11f,.34f,(j&1)==0?White:Red);
                    }
                }
                TruckWheel(s,-3.06f,rubber);
                TruckWheel(s,-.10f,rubber);
                TruckWheel(s,1.14f,rubber);
                TruckGuard(s,-3.06f,paint,rubber);
                TruckGuard(s,-.10f,seal,rubber);
                TruckGuard(s,1.14f,seal,rubber);
            }
            if(tipper){
                B(0,1.33f,0,1.94f,.11f,4.01f,C(0x805729));
                // Headboard and hinged tailgate.
                TruckFace(V(-.91f,1.35f,-1.98f),V(.91f,1.35f,-1.98f),
                    V(1.19f,2.42f,-2.14f),V(-1.19f,2.42f,-2.14f),Vector3.back,paint);
                B(0,2.45f,-2.16f,2.43f,.13f,.23f,shine);
                TruckFace(V(-.91f,1.35f,1.98f),V(.91f,1.35f,1.98f),
                    V(1.19f,2.42f,2.13f),V(-1.19f,2.42f,2.13f),Vector3.forward,paint);
                // A visible inner skin closes both ends of the open bed.
                for(int end=-1;end<=1;end+=2)
                    TruckFace(V(-.87f,1.35f,end*1.94f),V(.87f,1.35f,end*1.94f),
                        V(1.14f,2.42f,end*2.07f),V(-1.14f,2.42f,end*2.07f),Vector3.back*end,trim);
                B(0,2.44f,2.13f,2.43f,.14f,.19f,shine);
                if(Fine)for(int j=-2;j<=2;j++)
                    g.Beam(V(j*.36f,1.44f,2.03f),V(j*.46f,2.34f,2.18f),.09f,trim);
                g.Blob(V(-.15f,1.56f,.58f),V(.88f,.59f,1.18f),C(0x795039),(uint)seed);
                g.Blob(V(.14f,1.52f,-.88f),V(.84f,.52f,.95f),C(0x91633a),(uint)seed+1);
            }else{
                B(0,BedHeight+.015f,0,2.24f,.03f,4.05f,Deck);
                if(Fine)for(int j=-4;j<=4;j++)
                    B(j*.244f,BedHeight+.034f,0,.014f,.009f,4.01f,trim);
            }
            g.origin=old;
        }

        void TruckWheel(int side,float z,Color32 rubber){
            int n=Fine?16:8;
            Vector3 P(float x,float r,float a)=>V(x*side,.527f+r*Cos(a),z+r*Sin(a));
            for(int j=0;j<n;j++){
                float a=2*PI*j/n,b=2*PI*(j+1)/n;
                var radial=V(0,Cos((a+b)*.5f),Sin((a+b)*.5f));
                TruckFace(P(.87f,.50f,a),P(.87f,.50f,b),P(1.18f,.50f,b),P(1.18f,.50f,a),radial,rubber);
                TruckFace(P(1.18f,.50f,a),P(1.18f,.50f,b),P(1.24f,.39f,b),P(1.24f,.39f,a),Vector3.right*side,rubber);
                TruckFace(P(1.24f,.39f,a),P(1.24f,.39f,b),P(1.24f,.265f,b),P(1.24f,.265f,a),Vector3.right*side,C(0x343b3f));
                TruckFace(P(1.25f,.265f,a),P(1.25f,.265f,b),P(1.27f,.12f,b),P(1.27f,.12f,a),Vector3.right*side,Steel);
                if(Vector3.Cross(P(1.27f,.12f,a)-V(1.27f*side,.527f,z),
                                 P(1.27f,.12f,b)-V(1.27f*side,.527f,z)).x*side>0)
                    g.Tri(V(1.27f*side,.527f,z),P(1.27f,.12f,a),P(1.27f,.12f,b),Lead);
                else g.Tri(V(1.27f*side,.527f,z),P(1.27f,.12f,b),P(1.27f,.12f,a),Lead);
                if(!Fine)continue;
                if((j&1)==0){
                    B(side*1.278f,.527f+.198f*Cos(a),z+.198f*Sin(a),.045f,.052f,.052f,Ink);
                    TruckFace(P(.91f,.51f,a),P(.91f,.51f,a+.13f),
                              P(1.15f,.51f,a+.19f),P(1.15f,.51f,a+.06f),radial,C(0x454b4c));
                }
            }
        }

        void TruckGuard(int side,float z,Color32 paint,Color32 rubber){
            int n=Fine?8:4;
            Vector3 P(float x,float r,float a)=>V(side*x,.527f+r*Cos(a),z+r*Sin(a));
            for(int j=0;j<n;j++){
                float a=Lerp(-1.30f,1.30f,j/(float)n),b=Lerp(-1.30f,1.30f,(j+1)/(float)n);
                var nrm=V(0,Cos((a+b)*.5f),Sin((a+b)*.5f));
                TruckFace(P(.89f,.65f,a),P(.89f,.65f,b),P(1.30f,.65f,b),P(1.30f,.65f,a),nrm,paint);
                TruckFace(P(1.30f,.65f,a),P(1.30f,.65f,b),P(1.30f,.59f,b),P(1.30f,.59f,a),Vector3.right*side,paint);
            }
            if(Fine&&z>0)B(side*1.10f,.39f,z+.62f,.37f,.44f,.062f,rubber);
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

        void Earthworks(float width,float depth,Rect main,int progress,bool hauler){
            // Allow the nose of the tipper to clear the nearest form board
            // while leaving the bucket a full sweep towards the back.
            float z=Clamp(main.yMin+4.23f,-.42f,Min(depth*.5f-4.38f,2.48f));
            var dig=hauler?V(-1.8f,.15f,z):V(0,.15f,-1);
            if(Min(width,depth)>5)g.PlaceMachine(new SiteMachine(g,dig,0,0,seed,hauler:hauler));
            if(hauler)SiteTruck(dig+V(3.59f,0,.32f),true);
            if(Min(width,depth)<10)return;
            if(Fine){
                WheelRuts(-depth*.5f+.23f,dig.z+1.58f,hauler?dig.x+3.59f:dig.x);
                for(int i=0;i<19;i++){
                    float x=dig.x+Pick(782+i,22)*.105f-1.1f;
                    float pz=dig.z+2.2f+Pick(812+i,19)*.087f;
                    float size=.06f+Pick(236+i,9)*.023f;
                    g.Blob(V(x,.145f,pz),V(size,size*.74f,size),i%2==0?C(0xa47649):C(0x86552e),(uint)(seed+i));
                }
            }
            int piles=progress<7?2:progress<14?3:4;
            for(int i=0;i<piles;i++){
                float x=-width*.5f+1.76f+.13f*Sin(i*3);
                float h=.79f+Pick(192+i,5)*.17f;
                SpoilHeap(V(x,.093f,1.82f*i-2.36f),h,i);
            }
        }

        void WheelRuts(float gate,float stop,float lane){
            var earth=C(0x78523a);var press=C(0x51382b);
            // Connected edges prevent a staircase of overlapping rectangles
            // on the bend. Tread imprints run across each tyre's own tangent.
            Vector3 Point(float t,float offset){
                float u=Clamp01(t*1.41f);
                float slope=lane*6*u*(1-u)*1.41f/(stop-gate);
                return V(SmoothStep(0,lane,u),.139f,Lerp(gate,stop,t))
                    +V(1,0,-slope).normalized*offset;
            }
            int steps=Clamp(CeilToInt((stop-gate)/.315f),12,56);
            for(int side=-1;side<=1;side+=2){
                float cx=.988f*side;
                var a=Point(0,cx-.194f);var b=Point(0,cx+.194f);
                for(int i=1;i<=steps;i++){
                    float t=i/(float)steps;
                    var c=Point(t,cx-.194f);var d=Point(t,cx+.194f);
                    g.Quad(a,c,d,b,earth);
                    var across=(d-c).normalized;
                    var mid=(a+b+c+d)*.25f+Vector3.up*.005f;
                    var along=(c-a).normalized;
                    var heel=mid-along*.052f;
                    for(int j=-1;j<=1;j+=2){
                        var v=mid+across*(j*.168f)+along*.028f;
                        var h=along*.048f;
                        if(j>0)g.Quad(heel,heel+h,v+h,v,press);
                        else g.Quad(v,v+h,heel+h,heel,press);
                    }
                    a=c;b=d;
                }
            }
        }

        void SpoilHeap(Vector3 foot,float height,int pile){
            // Broken toe, loose shoulder and a rounded, offset crown.
            int n=Fine?15:8;
            int salt=seed+pile*173;
            var earth=pile%2==0?C(0x976340):C(0xac754b);
            var toe=Shade(earth,.62f);
            var crown=Shade(earth,1.13f);
            Vector3 Ring(int j,int layer){
                int k=j%n;
                float theta=k*(2*PI/n);
                float noise=.046f+.034f*Sin(theta*3+pile)+(Hash(salt,k+layer*17)%101)*.00075f;
                float radius=(layer==0?.922f:layer==1?.602f:.22f)+noise;
                float y=layer==0?0:height*((layer==1?.368f:.756f)+noise);
                return foot+V(1.23f*radius*Sin(theta)+.074f*layer,y,1.38f*radius*Cos(theta)-.086f*layer);
            }
            var peak=foot+V(.18f,height,-.23f);
            for(int i=0;i<n;i++){
                var a=Ring(i,0);var b=Ring(i+1,0);
                var u=Ring(i,1);var v=Ring(i+1,1);
                g.Tri(a,b,u,toe,toe,earth);g.Tri(u,b,v,earth,toe,earth);
                if(!Fine){g.Tri(u,v,peak,earth,earth,crown);continue;}
                var r=Ring(i,2);var s=Ring(i+1,2);
                g.Tri(u,v,s,earth,earth,crown);g.Tri(u,s,r,earth,crown,crown);
                g.Tri(r,s,peak,crown);
                if(i%2==0){
                    float size=.044f+(Hash(salt,126+i)%10)*.016f;
                    g.Blob(Vector3.Lerp(a,u,.19f),V(size,.82f*size,1.2f*size),i%4==0?earth:toe,(uint)(salt+i));
                }
            }
        }
    }
}
