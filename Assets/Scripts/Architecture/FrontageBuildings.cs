using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static Vector3 AtHeight(Vector2 p,float y)=>new Vector3(p.x,y,p.y);

        internal void BlockBuilding(BlockEnvelope shape,Tile t,bool preview){
            float pitch=WingPlan.Pitch(t.kind);
            int floors=Max(1,t.wings.Tallest);
            bool industrial=t.kind==Kind.Industry;
            bool retail=t.kind==Kind.Shops||Catalog.Mixed(t);
            bool office=t.kind==Kind.Offices||Catalog.Office(t);
            bool building=t.build>0&&Catalog.Stage(t)<3;
            if(building)floors=Min(floors,Catalog.Stage(t)==0?0:Catalog.Stage(t)==1?1:3);
            float height=preview?.16f:.22f+pitch*floors;
            var wall=industrial?Steel:Bay.World==4?C(0xa86349):Bay.World==3?C(0x9d674d):Skin(t);
            int style=industrial?0:Character(t,seed);
            wall=RenderWall(style,wall,Pick(51,2));
            var trim=industrial?Gold:style==3?C(0x35716b):style==1?Ivory:Frame(t);
            t.style.Colours(ref wall,ref trim);
            float wear=Min(5,t.distress/15)*.078f;
            if(t.style.wall==0)wall=Color32.Lerp(wall,C(0x837867),wear);
            if(t.style.trim==0)trim=Color32.Lerp(trim,C(0x665040),wear);
            var cap=preview?C(0xfffcf1):building?Concrete:t.style.roof==RoofStyle.Garden?Hedge:
                t.style.roof==RoofStyle.Gravel?C(0xb8ada0):t.style.roof==RoofStyle.Solar?C(0x485563):industrial?C(0x98a3a8):shape.detached||Bay.World==0&&floors<5&&Pick(681,3)==1?C(0xb86348):C(0x676e70);
            var paving=shape.forecourt;
            if(!preview)for(int i=0;i<paving.Count;i+=3)
                g.Tri(AtHeight(paving[i],.063f),AtHeight(paving[i+1],.063f),AtHeight(paving[i+2],.063f),Paving);
            var roof=shape.roof;
            for(int i=0;i<roof.Count;i+=3){
                g.Tri(AtHeight(roof[i],height),AtHeight(roof[i+1],height),AtHeight(roof[i+2],height),cap);
                if(!preview&&!building&&shape.garageRight>shape.garageLeft)
                    g.Tri(AtHeight(roof[i],pitch),AtHeight(roof[i+2],pitch),AtHeight(roof[i+1],pitch),Concrete);
            }
            foreach(var e in shape.walls){
                var v=e.b-e.a;
                float length=v.magnitude;
                if(length<.003f)continue;
                var direction=v/length;
                var normal=new Vector2(direction.y,-direction.x);
                var a=e.a;
                var mesh=g;
                // Use planes for repetitive trim. All distances are measured
                // along this actual wall segment, including the courtyard side.
                void Strip(float l,float r,float bottom,float top,float offset,Color32 color){
                    if(r<=l||top<=bottom)return;
                    var p=a+direction*l+normal*offset;var q=a+direction*r+normal*offset;
                    mesh.Quad(AtHeight(p,bottom),AtHeight(p,top),AtHeight(q,top),AtHeight(q,bottom),color);
                }
                if(preview){
                    Strip(0,length,.02f,height,0,C(0x344854));
                    continue;
                }
                if(building){
                    for(int f=0;f<=floors;f++)Strip(0,length,pitch*f+.05f,pitch*f+.24f,0,Concrete);
                    for(float x=.1f;x<length;x+=3)Strip(x,Min(length,x+.21f),0,height,0,Steel);
                    Strip(0,length,height-.32f,height,0,Gold);continue;
                }
                // The parking court passes under the first upper storey.
                // Cut only the ground floor and retain the full cornice above.
                float l0=length,r0=length;
                if(shape.garageRight>shape.garageLeft){
                    if(Abs(direction.x)<.0001f){
                        if(a.x>=shape.garageLeft&&a.x<=shape.garageRight)l0=0;
                    }else{
                        float x=(shape.garageLeft-a.x)/direction.x,y=(shape.garageRight-a.x)/direction.x;
                        l0=Clamp(Min(x,y),0,length);r0=Clamp(Max(x,y),0,length);
                    }
                }
                Strip(0,l0,.03f,pitch,0,retail?trim:wall);
                Strip(r0,length,.03f,pitch,0,retail?trim:wall);
                Strip(0,length,pitch,height,0,wall);
                Strip(0,length,height-.23f,height+.17f,.006f,Stone);
                Strip(0,length,height-.32f,height-.23f,.013f,trim);
                if(e.front&&r0-l0>1.2f){
                    Strip(l0,r0,pitch-.33f,pitch,.03f,Lead);
                    Strip(l0,r0,pitch-.34f,pitch-.25f,.05f,Gold);
                }
                if(Fine&&length>.85f){
                    var inward=normal*-.16f;
                    mesh.Quad(AtHeight(a,height+.05f),AtHeight(a+inward,height+.05f),
                              AtHeight(e.b+inward,height+.05f),AtHeight(e.b,height+.05f),Ivory);
                    Strip(0,length,height-.09f,height+.05f,0,Stone);
                }
                if(length<.85f)continue;
                bool street=e.front;
                int bays=Max(1,RoundToInt(length/(industrial?5.5f:office?2.35f:3.12f)));
                float step=length/bays;
                int stride=Fine?1:Max(1,floors/6);
                for(int f=0;f<floors;f+=stride){
                    float y=f*pitch;
                    bool shop=retail&&(f==0||f<DistrictPlan.BusinessFloors(t));
                    var treatment=t.style.Floor(f,floors);
                    bool glass=office||shop||treatment==Facade.Ribbon;
                    bool gate=f==0&&street;
                    float doorAt=Abs(direction.x)>.001f?(shape.doorX-a.x)/direction.x:-1;
                    if(Fine&&street&&f==1&&style==1)Strip(0,length,y-.23f,y+.12f,.089f,Ivory);
                    if(Fine&&f>0)Strip(0,length,y-.09f,y+.06f,.012f,f==1?trim:Stone);
                    for(int i=0;i<bays;i++){
                        float x=(i+.5f)*step;
                        float half=step*(glass?.45f:industrial?.4f:.294f);
                        bool door=gate&&doorAt>=i*step&&doorAt<(i+1)*step;
                        if(f==0&&x+half>l0&&x-half<r0)continue;
                        float bottom=y+(door?.08f:glass?.32f:industrial?1.7f:.81f);
                        float top=y+pitch*Min(stride,floors-f)-.48f;
                        float l=x-half,r=x+half;
                        if(Fine&&gate){
                            // The actual threshold and the bay midpoint often
                            // differ on a bend. Reserve the moving leaves and
                            // both jambs, then glaze the remaining reveal.
                            if(x<doorAt)r=Min(r,doorAt-1.12f);
                            else l=Max(l,doorAt+1.12f);
                            if(r-l<.53f)continue;
                            x=(l+r)*.5f;half=(r-l)*.5f;
                            if(door){bottom=glass?.32f:.81f;door=false;}
                        }
                        var pane=door?C(0x213441):Pane(591+i*13+f*29);
                        if(treatment==Facade.Piers)Strip(l-.16f,l-.04f,y+.04f,top+.35f,.04f,trim);
                        if(treatment==Facade.Frames)Strip(l-.15f,r+.15f,bottom-.16f,top+.16f,.018f,trim);
                        else if(Fine)Strip(l-.07f,r+.07f,bottom-.09f,top+.09f,.018f,trim);
                        Strip(l,r,bottom,top,.029f,pane);
                        if(Fine&&mesh.urbanSurfaces&&top>bottom&&r>l&&r-l<5&&top-bottom<3.5f)
                            mesh.Glazing(door?8:7+Pick(3561+i*37+f*137+RoundToInt(a.x*9),16)/32f);
                        if(!Fine)continue;
                        Strip(x-.035f,x+.035f,bottom,top,.04f,Stone);
                        Strip(l,r,top-.48f,top-.42f,.043f,trim);
                        if(!street)continue;
                        if(f<4&&l>.1f&&r<length-.1f&&r-l>.4f){
                            var q0=a+direction*(l-.058f);
                            var q1=a+direction*(r+.058f);
                            var lip=normal*(style==1?.184f:.119f);
                            // Shaded return and projecting stone sill on the street face.
                            mesh.Quad(AtHeight(q0,bottom),AtHeight(q0,top),AtHeight(q0+lip,top),AtHeight(q0+lip,bottom),Shade(trim,.7f));
                            mesh.Quad(AtHeight(q1+lip,bottom),AtHeight(q1+lip,top),AtHeight(q1,top),AtHeight(q1,bottom),Shade(trim,.82f));
                            mesh.Quad(AtHeight(q0+lip,bottom),AtHeight(q0,bottom),AtHeight(q1,bottom),AtHeight(q1+lip,bottom),Stone);
                            Strip(l-.058f,r+.058f,bottom-.09f,bottom,lip.magnitude,trim);
                        }
                        if(style==3&&f>0){
                            Strip(Max(0,l-.21f),l-.08f,bottom,top,.055f,trim);
                            Strip(r+.08f,Min(length,r+.21f),bottom,top,.055f,trim);
                        }
                        float angle=Atan2(-direction.y,direction.x)*Rad2Deg;
                        if(shop||door){
                            var c=AtHeight(a+direction*x+normal*.29f,top+.08f);
                            float shade=Min(step*.91f,r-l+.04f);
                            mesh.Box(c,new Vector3(shade,.18f,.55f),shop?ShopPaint:door?Lead:trim,angle);
                            mesh.Box(c+AtHeight(normal*.24f,.04f),new Vector3(shade*.91f,.09f,.08f),Gold,angle);
                        }else if(!office&&!industrial&&f>0&&(i+seed)%3!=0){
                            var c=AtHeight(a+direction*x+normal*.27f,bottom-.17f);
                            mesh.Box(c,new Vector3(half*2+.18f,.11f,.54f),Ivory,angle);
                            Strip(l,r,bottom-.11f,bottom+.39f,.5f,trim);
                            Strip(l,r,bottom+.4f,bottom+.45f,.52f,Stone);
                        }
                    }
                }
            }
            // Close the two reveals of the drive-through. Intersections
            // come in pairs, even where the aisle crosses an open court.
            if(!preview&&!building&&shape.garageRight>shape.garageLeft){
                var cuts=new System.Collections.Generic.List<float>();
                for(int side=0;side<2;side++){
                    float x=side==0?shape.garageLeft:shape.garageRight;
                    cuts.Clear();
                    foreach(var edge in shape.walls){
                        var a=edge.a;var b=edge.b;
                        if((a.x>x)==(b.x>x))continue;
                        cuts.Add(Lerp(a.y,b.y,(x-a.x)/(b.x-a.x)));
                    }
                    cuts.Sort();
                    for(int i=1;i<cuts.Count;i+=2){
                        float z0=cuts[i-1+side],z1=cuts[i-side];
                        g.Quad(V(x,.03f,z0),V(x,pitch,z0),V(x,pitch,z1),V(x,.03f,z1),Concrete);
                    }
                }
            }
            if(!t.district.basement||preview)SurveyParking(t.wings.site,t.parcel.Width,t.parcel.Depth);
            else if(shape.garageRight>shape.garageLeft){
                float span=shape.garageRight-shape.garageLeft;
                float x=(shape.garageLeft+shape.garageRight)*.5f;
                float z=Max(-t.parcel.Depth*.5f+3,shape.doorZ+3);
                B(x,.073f,z,Min(3.4f,span),.095f,5.6f,Lead);
                for(int i=-1;i<=1;i+=2)B(x+i*Min(1.53f,span*.42f),.133f,z,.106f,.04f,5.5f,Gold);
                B(x,pitch-.41f,z-2.79f,2.03f,.56f,.15f,Blue);
                if(Fine)StoreSign(x,pitch-.41f,z-2.88f,"P",.086f);
            }
            if(preview){
                Top(shape.doorX,.19f,shape.doorZ,1.55f,.52f,Gold);return;
            }
            if(building)return;
            if(!t.style.plain)ArcadeDetails(shape,t,style,pitch,height,retail||office,trim);
            if(Fine)SharedSpaces(shape,t);
            if(t.style.roof==RoofStyle.Solar){
                // A clearance disc encloses every corner of the panel, including on concave roofs.
                for(float z=-t.parcel.Depth*.5f+1;z<t.parcel.Depth*.5f;z+=2.1f)
                for(float x=-t.parcel.Width*.5f+1;x<t.parcel.Width*.5f;x+=3.4f){
                    var center=new Vector2(x,z);
                    if(!shape.Inside(center)||shape.Clearance(center)<1.8f)continue;
                    B(x,height+.06f,z,3,.10f,1.48f,Steel);
                    for(int j=-1;j<=1;j++)B(x+j*.98f,height+.135f,z,.93f,.06f,1.38f,C(0x203d60));
                }
            }else if(!industrial&&!t.style.plain)RoofLife(shape,height,style);
            if(!shape.detached&&!t.style.plain&&t.style.roof!=RoofStyle.Solar){
                var roofPoint=new Vector2(shape.doorX,shape.doorZ+2.45f);
                if(shape.Inside(roofPoint)&&shape.Clearance(roofPoint)>1.25f)
                    Plant(roofPoint.x,height+.02f,roofPoint.y);
            }
            SurveyGarden(shape,industrial);
            float dx=(t.parcel.Width-2)/16,dz=(t.parcel.Depth-2)/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(t.retainShell&&t.wings.site[x,z]==SiteUse.Paving)
                    Top((x-7.5f)*dx,.077f,(z-7.5f)*dz,dx,dz,Paving);
                var plant=t.wings.site.At(x,z);
                if(plant!=PlantChoice.Tree&&plant!=PlantChoice.Shrub)continue;
                float px=(x-7.5f)*dx,pz=(z-7.5f)*dz;
                if(!shape.Plantable(new Vector2(px,pz)))continue;
                if(Cultivar(t.wings.site,x,z,px,pz,Min(dx,dz),x+z*241))continue;
                if(plant==PlantChoice.Tree)Tree(px,pz,Clamp(Min(dx,dz)*1.85f,2.4f,7),x+z*241,.07f);
                else Planter(px,.09f,pz,Min(dx,1.3f),Min(dz,1.3f));
            }
        }
        internal void SurveyParking(SiteGrid site,float width,float depth){
            var patches=new SitePatches(site,width,depth);
            while(patches.Next(SiteUse.Parking,out var pad))MotorCourt(pad,site.parkingAngle);
        }
        internal void SurveyGarden(BlockEnvelope shape,bool industrial){
            if(shape.gardenRadius>1.8f){
                float x=shape.garden.x,z=shape.garden.y,r=Min(shape.gardenRadius,6);
                Top(x,.067f,z,r*1.45f,r*1.35f,Paving);
                if(industrial){
                    for(int j=-1;j<=1;j++)B(x+j*r*.42f,.62f,z,r*.38f,1.15f,r*.85f,j==0?Steel:Gold);
                    return;
                }
                Top(x,.085f,z,r*1.13f,r*.99f,Lawn);
                if(!shape.court)B(x,.46f,z+r*.69f,r*1.39f,.81f,.18f,Hedge);
                if(r>3.6f)Tree(x,z,Min(5,r),851,.1f);
                else Planter(x,.09f,z,1.4f,1.2f);
                if(Fine&&r>2.6f)Bench(V(x,.09f,z+r*.56f),0);
            }
        }
    }
}
