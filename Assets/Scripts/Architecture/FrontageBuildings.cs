using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static Vector3 AtHeight(Vector2 p,float y)=>new Vector3(p.x,y,p.y);

        internal void BlockBuilding(BlockEnvelope shape,Tile t,bool preview,CurveParcel title=null,Tile[] streets=null){
            float pitch=WingPlan.Pitch(t.kind);
            int floors=Max(1,t.wings.Tallest);
            bool industrial=t.kind==Kind.Industry;
            bool retail=t.kind==Kind.Shops||Catalog.Mixed(t);
            bool office=t.kind==Kind.Offices||Catalog.Office(t);
            float height=preview?.16f:.22f+pitch*floors;
            var wall=industrial?Steel:Bay.World==4?C(0xa86349):Bay.World==3?C(0x9d674d):Skin(t);
            int style=industrial?0:Character(t,seed);
            wall=RenderWall(style,wall,Pick(51,2));
            var trim=industrial?Gold:style==3?C(0x35716b):style==1?Ivory:Frame(t);
            // Select a coherent treatment per address. The district still
            // supplies the underlying material and painted finishes take priority.
            bool varied=title!=null&&t.NaturalFront&&t.style.fromPack==0&&!t.district.continuous&&
                t.district.style==0&&!t.district.historic&&!t.mapped&&t.blockForm!=4&&Bay.World==0;
            int frontage=varied?title.FrontSeed:0;
            int family=varied?frontage%5:Pick(7521,5);
            // Retain the city-specific and hand-painted palettes.
            int accentCourse=Bay.World==1||industrial||t.style.Key!=0||t.style.plain?0:Pick(8164,4);
            bool automatic=!industrial&&!t.style.plain&&(t.style.Automatic||t.keepFront&&(t.facade&63)==0);
            if(automatic){
                var masonry=family==0?C(0x996047):family==1?C(0xeadbc2):
                    family==2?C(0x9ba8a2):family==3?C(0x94847a):C(0xddd0ae);
                wall=Color32.Lerp(wall,masonry,t.district.style==0?.39f:.19f);
                trim=Color32.Lerp(trim,family==1||family==4?C(0xebe2cd):C(0x394644),.64f);
            }
            bool local=automatic&&!preview&&StreetCharacter.Local(t);
            if(local)StreetCharacter.Finish(t,t.parcel.Center,ref wall,ref trim);
            bool rowHouse=title?.streetLot==true&&title.FrontMetres<=12&&t.kind==Kind.Homes&&
                floors<=3&&!t.mapped&&!t.retainShell&&!t.district.historic&&t.style.Automatic&&
                !t.style.plain&&!Catalog.Mixed(t)&&t.blockForm==0&&!t.district.continuous;
            int profile=0;
            if(rowHouse){
                var curb=title.Portal;
                int rhythm=Abs(FloorToInt((curb.x+curb.z)/8))%3;
                profile=rhythm+3*((title.FrontSeed/97)%2);
            }
            if(rowHouse){
                wall=C((title.FrontSeed/7%8) switch{
                    0=>0xd9b28b,1=>0xc48365,2=>0x88a9a6,3=>0xebddbc,
                    4=>0xb9b18b,5=>0xa35944,6=>0xb4c4cc,_=>0xd39a82});
                trim=Pick(23451,3)==0?C(0x364952):Ivory;
            }
            t.style.Colours(ref wall,ref trim);
            float wear=Min(.68f,Min(5,t.distress/15)*.078f+Max(0,-t.blockWeeks)*.12f);
            if(t.style.wall==0)wall=Color32.Lerp(wall,C(0x837867),wear);
            if(t.style.trim==0)trim=Color32.Lerp(trim,C(0x665040),wear);
            // Reserve the actual wall finish for the masonry. Trim, lintels
            // and painted custom styles keep their own material channels.
            if(automatic&&g.urbanSurfaces&&!preview&&Bay.World!=1&&!t.mapped&&
               t.style.wall==0&&(t.finish==0||t.keepFront)&&!t.district.historic){
                if(rowHouse?(title.FrontSeed/31)%4==0:family==0||family==3){
                    wall=Color32.Lerp(wall,C(family==0?0x9d5641:0x69443a),.83f);
                    wall.a=25;
                }else if(!rowHouse)wall.a=22;
            }
            var cap=preview?PlanRoof(t.kind):t.style.roof==RoofStyle.Garden?Hedge:
                t.style.roof==RoofStyle.Gravel?C(0xb8ada0):t.style.roof==RoofStyle.Solar?C(0x485563):industrial?C(0x98a3a8):shape.detached||Bay.World==0&&floors<5&&Pick(681,3)==1?C(0xb86348):C(0x676e70);
            if(automatic&&t.style.roof==RoofStyle.Auto&&!preview){
                var metal=family==1?C(0x8d9189):family==2?C(0x526765):
                    family==3?C(0x655d59):family==4?C(0xb4a798):C(0x7c5140);
                cap=Color32.Lerp(cap,metal,.62f);
            }
            bool lowRise=!industrial&&!preview&&floors<=3&&AutomaticLowRise(t);
            if(lowRise)cap=Ballast(cap);
            var paving=shape.forecourt;
            for(int i=0;i<paving.Count;i+=3)
                g.Tri(AtHeight(paving[i],.063f),AtHeight(paving[i+1],.063f),AtHeight(paving[i+2],.063f),preview?C(0xd7b58b):Paving);
            // Tag only finished, opaque flat roof faces on detailed blocks.
            if(g.urbanSurfaces&&!preview&&t.style.roof!=RoofStyle.Garden)cap.a=19;
            // A garage can pass underneath an upper wing. Draw that
            // parking first so the plan still shows the unbroken roof.
            if(preview)SurveyParking(t.wings.site,t.parcel.Width,t.parcel.Depth);
            var roof=shape.roof;
            bool pitched=!preview&&!shape.court&&(t.style.roof==RoofStyle.Hip||
                t.style.roof==RoofStyle.Auto&&t.kind==Kind.Homes&&(t.blockForm==4||t.parcel.Width<=11||varied&&floors<=3&&(frontage/5)%5<2)&&floors<=4);
            float roofScale=varied&&t.style.roof==RoofStyle.Auto?
                (t.constructionEra==1?1.1f:t.constructionEra==3?.84f:1f)*(.94f+.04f*Pick(7489,4)):1;
            bool terrace=t.kind==Kind.Homes&&(t.blockForm==4||t.parcel.Width<=11);
            bool flatBlock=lowRise&&!pitched;
            bool hip=false;
            if(pitched&&roof.Count>0){
                Vector2 low=roof[0],high=low;
                foreach(var point in roof){low=Vector2.Min(low,point);high=Vector2.Max(high,point);}
                var span=high-low;
                hip=Abs(span.x*span.y-shape.area)<.05f;
                if(hip){
                    int homes=t.blockForm==4||varied&&span.x>13&&(frontage/7)%3==0?2:1;
                    float w=span.x/homes;
                    // Keep the wall plate level. Separate ridges step without
                    // adding floors or changing either household's allocation.
                    for(int j=0;j<homes;j++){
                        int rhythm=terrace?(Pick(742,5)+j*2)%5:varied?(family+j)%5:0;
                        var tile=C(rhythm==1?0x645956:rhythm==2?0x8c4938:rhythm==3?0x66514a:0xab5c43);
                        float rise=Min(3.4f,Min(w,span.y)*roofScale*(.21f+.035f*rhythm));
                        if(rowHouse&&homes==1&&t.style.roof==RoofStyle.Auto)
                            TerraceRoof(low.x+w*.5f,(low.y+high.y)*.5f,height+.18f,w,span.y,profile,wall,trim);
                        else Hip(low.x+(j+.5f)*w,height+.18f,(low.y+high.y)*.5f,w-.72f,span.y-.72f,rise,tile);
                    }
                    if(terrace&&Fine&&!t.style.plain){
                        float stop=high.y+.5f;
                        for(int j=0;j<homes;j++){
                            float door=j==0?shape.doorX:shape.secondDoor;
                            var accent=Pick(847+j,3)==0?C(0x2e665c):j==0?C(0x404b58):C(0x803e31);
                            if(rowHouse){
                                accent=C(profile switch{0=>0x254957,1=>0x953c35,2=>0xbd853c,3=>0x35695e,4=>0x343b47,_=>0x657849});
                                float z=shape.doorZ;
                                float porch=Min(1.76f,z+t.parcel.Depth*.5f-.12f);
                                if(shape.garageRight<=shape.garageLeft&&porch>1.12f){
                                    B(door,2.68f,z-porch*.5f,2.5f,.19f,porch,accent);
                                    B(door,.108f,z-porch*.5f,2.44f,.1f,porch,Stone);
                                    for(int side=-1;side<=1;side+=2){
                                        B(door+side*1.04f,1.38f,z-porch+.13f,.15f,2.53f,.15f,trim);
                                        B(door+side*1.04f,.45f,z-porch+.13f,.28f,.62f,.28f,Stone);
                                    }
                                }else B(door,2.64f,z-.37f,2.12f,.14f,.79f,accent);
                                for(int k=-1;k<=1;k+=2){
                                    B(door+k*.89f,1.33f,z-.105f,.125f,2.56f,.16f,trim);
                                    g.Beam(V(door+k*.89f,2.14f,z-.14f),V(door+k*.89f,2.58f,z-.66f),.08f,accent);
                                }
                                Top(door,.077f,z-.41f,1.07f,.58f,C(0x854f31));
                                B(door,2.76f,z-.11f,1.24f,.16f,.16f,trim);
                                float potX=door+(shape.garageLeft>door?-1:1)*1.29f;
                                if(Abs(potX)<span.x*.5f-.32f){
                                    g.Cylinder(V(potX,.065f,z-.4f),.196f,.46f,C(0xb0674c),9,.29f);
                                    g.Blob(V(potX,.75f,z-.4f),V(.3f,.36f,.3f),C(0x61773d),(uint)seed);
                                    for(int k=-1;k<=1;k++)g.Cylinder(V(potX+k*.13f,1.009f,z-.4f+.07f*k),.078f,.099f,Gold,6);
                                }
                                if(shape.garageLeft<shape.garageRight){
                                    float l=shape.garageLeft,r=shape.garageRight;
                                    B((l+r)*.5f,pitch-.19f,z-.055f,r-l,.32f,.16f,accent);
                                    if(profile%2==0)for(int k=0;k<5;k++)
                                        B((l+r)*.5f,pitch-.08f,z+.58f+k*1.23f,r-l,.14f,.14f,trim);
                                }
                            }else B(door,2.63f,shape.doorZ-.34f,2.23f,.18f,.82f,accent);
                            B(door+.97f,1.85f,shape.doorZ-.13f,.18f,.26f,.21f,Gold);
                            if(rowHouse)continue;
                            float edge=j==0?-t.parcel.Width*.5f+.38f:0;
                            for(float z=stop+.42f;z<t.parcel.Depth*.5f-.52f;z+=.85f){
                                int x=Clamp(FloorToInt(8+16*edge/(t.parcel.Width-2)),0,15);
                                int row=Clamp(FloorToInt(8+16*z/(t.parcel.Depth-2)),0,15);
                                if(t.wings.site[x,row]!=SiteUse.Grass||t.wings.site.At(x,row)!=PlantChoice.Auto||
                                    !shape.Plantable(new Vector2(edge,z))||shape.gardenRadius>1.8f&&
                                    Vector2.Distance(shape.garden,new Vector2(edge,z))<shape.gardenRadius+.4f)continue;
                                B(edge,.52f,z,.19f,.89f,.85f,Hedge);
                                B(edge,.57f,z-.38f,.12f,1.04f,.12f,trim);
                            }
                        }
                    }
                }
            }
            // Subdivide each clipped face identically. Shared vertices have identical
            // eave distances, including across a return and on tapered lots.
            var meshRoof=g;
            var ridgeTile=varied?C(family==0?0x693c35:family==1?0x4f5963:family==2?0x925945:family==3?0x535e60:0xb56545):C(0xac593f);
            Vector3 Ridge(Vector2 p)=>AtHeight(p,height+.18f+Min(3.1f,shape.Clearance(p)*roofScale*(varied?.42f+family*.065f:.57f)));
            void PitchFace(Vector2 a,Vector2 b,Vector2 c,int depth){
                if(depth==0){meshRoof.Tri(Ridge(a),Ridge(b),Ridge(c),ridgeTile);return;}
                var ab=(a+b)*.5f;var bc=(b+c)*.5f;var ca=(c+a)*.5f;
                PitchFace(a,ab,ca,depth-1);PitchFace(ab,b,bc,depth-1);
                PitchFace(ca,bc,c,depth-1);PitchFace(ab,bc,ca,depth-1);
            }
            for(int i=0;i<roof.Count;i+=3){
                if(pitched&&!hip)PitchFace(roof[i],roof[i+1],roof[i+2],2);
                else if(!hip){
                    g.Tri(AtHeight(roof[i],height),AtHeight(roof[i+1],height),AtHeight(roof[i+2],height),cap);
                }
                if(!preview&&shape.garageRight>shape.garageLeft)
                    g.Tri(AtHeight(roof[i],pitch),AtHeight(roof[i+2],pitch),AtHeight(roof[i+1],pitch),Concrete);
            }
            bool boutique=automatic&&retail&&Bay.AzureStreets&&Bay.World!=1&&!t.mapped&&!t.retainShell&&
                !t.district.historic&&!preview&&t.blockForm!=4;
            int firstHome=retail?Max(1,DistrictPlan.BusinessFloors(t)):1;
            int curvedFloors=automatic&&!office&&!preview?
                AzureCurve(shape,t,firstHome*pitch,pitch,floors-firstHome,wall,trim):0;
            bool measured=title!=null&&!title.free&&automatic&&!preview&&!t.retainShell&&
                !t.district.historic&&!t.mapped&&Bay.World!=1;
            bool neighbourhood=StreetRenovation(t)&&!industrial&&!preview;
            int renovation=Pick(9731,7);
            var seam=measured?new BendSides(title,streets):default;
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
                    // Carry the outline through corners without drawing roof triangulation.
                    var rim=normal*.21f;
                    var start=e.a-direction*.16f;var end=e.b+direction*.16f;
                    g.Quad(AtHeight(start-rim,height),AtHeight(start+rim,height),
                        AtHeight(end+rim,height),AtHeight(end-rim,height),SurveyOutline);
                    continue;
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
                // Both the clipped pitches and Hip start 18 cm above the
                // wall plate. Close that edge even along a shared return.
                if(pitched)Strip(0,length,height,height+.18f,0,trim);
                // Only the exposed part above a neighbour needs a facing.
                // The solid dividing wall belongs to the lower street station.
                if(measured&&!e.front&&seam.Shared(a,e.b,out float covered,out bool owner,out float sharedStart,out float sharedEnd)){
                    void Solid(float lo,float hi,float bottom){
                        Strip(lo,Min(hi,l0),bottom,pitch,0,wall);
                        Strip(Max(lo,r0),hi,bottom,pitch,0,wall);
                        Strip(lo,hi,Max(pitch,bottom),height,0,wall);
                    }
                    Solid(0,sharedStart,.03f);Solid(sharedEnd,length,.03f);
                    Solid(sharedStart,sharedEnd,owner?.03f:Min(height,covered));
                    if(owner||height>covered+.01f)Coping(a,e.b,normal,height,wall);
                    if(g.survey!=null)g.survey.records.Add($"seam,party,,,boundary,{(owner?"owner":"neighbour")}");
                    continue;
                }
                Strip(0,l0,.03f,pitch,0,retail?trim:wall);
                Strip(r0,length,.03f,pitch,0,retail?trim:wall);
                Strip(0,length,pitch,height,0,wall);
                if(flatBlock){
                    Coping(a,e.b,normal,height,wall);
                    Strip(0,length,height-.23f,height,.006f,wall);
                    Strip(0,length,height+.045f,height+.113f,.014f,Shade(wall,.72f));
                }else Strip(0,length,height-.23f,height+.17f,.006f,Stone);
                Strip(0,length,height-.32f,height-.23f,.013f,trim);
                // Projecting downpipes need a setback. Side walls may sit
                // directly on the lot boundary, even with no neighbour yet.
                if((e.front||normal.y>.99f)&&Fine&&automatic&&!t.mapped&&!t.district.historic&&Bay.World!=1&&
                   length>=5.4f&&height>=3&&height<27&&t.build==0&&!t.retainShell){
                    float drain=.205f;
                    if(e.front&&(Abs(shape.doorX-a.x)<1.62f||l0<.95f))drain=length-.205f;
                    if(!e.front||Abs(shape.doorX-a.x-direction.x*drain)>1.18f&&(drain<l0-.17f||drain>r0+.17f)){
                        var zinc=Color32.Lerp(Lead,Steel,.48f);
                        var run=a+direction*drain+normal*.109f;
                        mesh.Beam(AtHeight(a+direction*.07f+normal*.082f,height-.174f),
                            AtHeight(e.b-direction*.07f+normal*.082f,height-.174f),.095f,zinc);
                        mesh.Beam(AtHeight(run,.23f),AtHeight(run,height-.16f),.086f,zinc);
                        mesh.Beam(AtHeight(run,.23f),AtHeight(run+normal*.144f,.09f),.083f,Lead);
                        Strip(drain-.069f,drain+.069f,.52f,.58f,.164f,Lead);
                        for(int storey=1;storey<floors;storey++)
                            Strip(drain-.068f,drain+.068f,storey*pitch,storey*pitch+.056f,.164f,Lead);
                    }
                }
                if(e.front&&r0-l0>1.2f){
                    Strip(l0,r0,pitch-.33f,pitch,.03f,Lead);
                    Strip(l0,r0,pitch-.34f,pitch-.25f,.05f,Gold);
                    if(!industrial&&r0-l0>2.45f){
                        float bearing=Atan2(-direction.y,direction.x)*Rad2Deg;
                        var mid=a+direction*((l0+r0)*.5f);
                        mesh.Box(AtHeight(mid+normal*.115f,pitch-.15f),V(r0-l0,.32f,.41f),Lead,bearing);
                        if(Fine){
                            mesh.Box(AtHeight(mid+normal*.326f,pitch-.237f),V(r0-l0,.052f,.019f),Gold,bearing);
                            mesh.Box(AtHeight(mid+normal*.115f,pitch-.324f),V(1.45f,.04f,.14f),Light,bearing);
                        }
                        if(Fine){
                            // Deep beam behind the lintel and downlights over the approach.
                            mesh.Box(AtHeight(mid-normal*.41f,pitch-.103f),V(r0-l0,.19f,.91f),Concrete,bearing);
                            int lamps=Max(1,FloorToInt((r0-l0)/3));
                            for(int i=0;i<lamps;i++){
                                var spot=a+direction*Lerp(l0,r0,(i+.5f)/lamps)-normal*.52f;
                                mesh.Box(AtHeight(spot,pitch-.211f),V(.77f,.043f,.136f),Light,bearing);
                            }
                        }
                        // The survey reserves 25 cm outside either parking edge.
                        // Place columns in the solid wall or the side setback.
                        for(int side=-1;side<=1;side+=2){
                            float edge=side<0?l0:r0;
                            var pier=a+direction*Clamp(edge+side*.18f,.183f,length-.183f);
                            if(Abs(pier.x-shape.doorX)<1.35f)continue;
                            if(pier.x>shape.garageLeft+.025f&&pier.x<shape.garageRight-.025f){
                                // At an open corner the post must sit in the margin
                                // of the surveyed bay, clear of the vehicle path.
                                if(direction.x<.98f)continue;
                                float limit=side<0?shape.garageLeft:shape.garageRight;
                                float at=(limit-a.x)/direction.x;
                                if(at<-.17f||at>length+.17f)continue;
                                pier=a+direction*at;
                            }
                            mesh.Box(AtHeight(pier,pitch*.5f),V(.302f,pitch,.319f),wall,bearing);
                            if(!Fine)continue;
                            mesh.Box(AtHeight(pier,.335f),V(.358f,.59f,.358f),Lead,bearing);
                            mesh.Box(AtHeight(pier,.61f),V(.365f,.063f,.365f),Gold,bearing);
                            mesh.Box(AtHeight(pier,pitch-.254f),V(.61f,.36f,.421f),wall,bearing);
                        }
                    }
                }
                if(!flatBlock&&accentCourse!=0&&e.front&&!pitched&&length>3.5f){
                    // Raised end piers or a stepped masonry parapet follow each
                    // frontage, including curved runs split into short chords.
                    float rise=accentCourse==1?.58f:.34f;
                    // Close both faces from above and from the courtyard.
                    float bearing=Atan2(-direction.y,direction.x)*Rad2Deg;
                    mesh.Box(AtHeight(a+direction*(length*.5f)-normal*.07f,height+(.17f+rise)*.5f),
                        V(length,rise-.17f,.16f),wall,bearing);
                    if(Fine){
                        float angle=Atan2(-direction.y,direction.x)*Rad2Deg;
                        mesh.Box(AtHeight(a+direction*(length*.5f),height+rise),V(length,.11f,.29f),trim,angle);
                        if(accentCourse==1&&length>6){
                            mesh.Box(AtHeight(a+direction*(length*.5f),height+rise+.21f),
                                V(length*.48f,.42f,.24f),wall,angle);
                            mesh.Box(AtHeight(a+direction*(length*.5f),height+rise+.45f),
                                V(length*.49f,.09f,.31f),trim,angle);
                        }
                    }
                }
                if(Fine&&length>.85f&&!flatBlock){
                    // Return the coping over the wall and close its inner face.
                    // The raised rim casts a narrow shadow on the membrane.
                    var inward=normal*-.16f;
                    mesh.Quad(AtHeight(a,height+.17f),AtHeight(a+inward,height+.17f),
                              AtHeight(e.b+inward,height+.17f),AtHeight(e.b,height+.17f),Ivory);
                    mesh.Quad(AtHeight(e.b+inward,height),AtHeight(e.b+inward,height+.17f),
                              AtHeight(a+inward,height+.17f),AtHeight(a+inward,height),Lead);
                    if(length>6 && !e.front && normal.y>.99f && shape.garageRight<=shape.garageLeft){
                        var drain=a+direction*.23f+normal*.094f;
                        g.Cylinder(AtHeight(drain,.09f),.071f,height-.09f,Lead,6);
                        for(int j=1;j<floors;j+=2)
                            g.Cylinder(AtHeight(drain,j*pitch),.091f,.085f,Steel,6);
                    }
                }
                if(length<.85f)continue;
                bool street=e.front;
                float spacing=industrial?5.5f:office?2.35f:varied?2.8f+.17f*family:3.12f;
                int bays=Max(1,RoundToInt(length/spacing));
                if(automatic&&length>6){
                    // Group bays in pairs, slender piers or wider loggias.
                    float rhythm=family==1?2.33f:family==2?3.96f:family==3?2.68f:3.24f;
                    bays=Max(2,RoundToInt(length/rhythm));
                    if(Fine&&street&&family!=2){
                        float depth=family==1?.30f:.165f;
                        var lip=normal*depth;
                        Strip(0,length,height-.43f,height-.32f,depth,trim);
                        mesh.Quad(AtHeight(a+lip,height-.32f),AtHeight(a,height-.32f),
                            AtHeight(e.b,height-.32f),AtHeight(e.b+lip,height-.32f),Stone);
                        if(family==1)Strip(0,length,height-.58f,height-.51f,.12f,trim);
                    }
                }
                float step=length/bays;
                if(flatBlock&&street&&length>3.2f&&(office||retail)){
                    float angle=Atan2(-direction.y,direction.x)*Rad2Deg;
                    var mid=(a+e.b)*.5f;
                    var stone=Color32.Lerp(wall,Stone,.38f);
                    // Continuous lintel over the shop bays, returned around the drive.
                    float line=floors==1?height-.16f:pitch+.17f;
                    mesh.Box(AtHeight(mid+normal*.294f,line),V(length,.21f,.63f),stone,angle);
                    if(Fine)mesh.Box(AtHeight(mid+normal*.59f,line-.122f),V(length,.065f,.084f),Lead,angle);
                    for(int k=0;k<=bays;k++){
                        float along=Clamp(k*step,.24f,length-.24f);
                        var foot=a+direction*along;
                        if(Abs(foot.x-shape.doorX)<1.47f||t.blockForm==4&&Abs(foot.x-shape.secondDoor)<1.47f||
                            r0>l0&&along>l0-.54f&&along<r0+.54f)continue;
                        if(k>0&&k<bays&&(!Fine||!office&&k%2!=0))continue;
                        var axis=foot+normal*.22f;
                        mesh.Box(AtHeight(axis,line*.5f),V(.31f,line,.42f),stone,angle);
                        if(!Fine)continue;
                        mesh.Box(AtHeight(axis,.27f),V(.4f,.42f,.49f),Shade(stone,.65f),angle);
                        mesh.Box(AtHeight(axis,line-.22f),V(.39f,.23f,.51f),stone,angle);
                        if((k&1)==0){
                            mesh.Box(AtHeight(axis+normal*.23f,2.22f),V(.15f,.41f,.112f),Lead,angle);
                            mesh.Box(AtHeight(axis+normal*.29f,2.22f),V(.092f,.29f,.025f),Light,angle);
                        }
                    }
                }
                if(Fine&&shape.court&&!street&&length>5&&shape.garageLeft>=shape.garageRight){
                    // Shallow stone surrounds follow the clipped courtyard wall.
                    int arches=Max(2,RoundToInt(length/3.2f));
                    float span=length/arches;
                    for(int bay=0;bay<arches;bay++){
                        float mid=(bay+.5f)*span;
                        Strip(mid-span*.5f,mid-span*.5f+.18f,.07f,pitch-.85f,.16f,Ivory);
                        for(int part=0;part<8;part++){
                            float u=PI*part/8,arcEnd=PI*(part+1)/8;
                            var start=a+direction*(mid+Cos(u)*span*.47f)+normal*.18f;
                            var end=a+direction*(mid+Cos(arcEnd)*span*.47f)+normal*.18f;
                            mesh.Beam(AtHeight(start,pitch-.85f+.64f*Sin(u)),AtHeight(end,pitch-.85f+.64f*Sin(arcEnd)),.14f,Ivory);
                        }
                    }
                }
                int fitted=street&&automatic&&!office?(curvedFloors>0?curvedFloors:
                    AzureFront(t,a,direction,length,firstHome*pitch,pitch,floors-firstHome,wall,trim,entry:shape.doorX)):0;
                // The last unpaired storey is a recessed attic. A dark band
                // ties it to the roof rather than repeating a ground-storey bay.
                if(fitted>0&&firstHome+fitted+1==floors){
                    var zinc=family==0?C(0x735d53):family==2?C(0x526762):family==3?C(0x766e64):C(0x515e6d);
                    Strip(0,length,height-pitch-.17f,height-.32f,.009f,zinc);
                    Strip(0,length,height-pitch-.17f,height-pitch+.01f,.135f,Stone);
                    Strip(0,length,height-.47f,height-.31f,.085f,Lead);
                }
                int stride=Fine||fitted>0?1:Max(1,floors/6);
                for(int f=0;f<floors;f+=stride){
                    if(f>=firstHome&&f<firstHome+fitted)continue;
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
                        if(automatic&&!glass&&f>0)
                            half=step*(family==1?.264f:family==2?.38f:family==4?.322f:.29f);
                        bool door=gate&&doorAt>=i*step&&doorAt<(i+1)*step;
                        if(f==0&&x+half>l0&&x-half<r0)continue;
                        float bottom=y+(door?.08f:glass?.32f:industrial?1.7f:.81f);
                        float top=y+pitch*Min(stride,floors-f)-.48f;
                        float l=x-half,r=x+half;
                        bool display=boutique&&shop&&gate;
                        if(display)mesh.survey?.Attempt("Display","shopfront");
                        if(display&&!Fine)mesh.survey?.Reject("Display","detail level");
                        if(Fine&&gate){
                            // The actual threshold and the bay midpoint often
                            // differ on a bend. Reserve the moving leaves and
                            // both jambs, then glaze the remaining reveal.
                            if(x<doorAt)r=Min(r,doorAt-1.12f);
                            else l=Max(l,doorAt+1.12f);
                            if(r-l<.53f){if(display)mesh.survey?.Reject("Display","entrance");continue;}
                            x=(l+r)*.5f;half=(r-l)*.5f;
                            if(door){bottom=glass?.32f:.81f;door=false;}
                        }
                        if(shop&&gate&&!door&&t.condition.closed>0&&(display||i%2==0)){
                            if(display)mesh.survey?.Reject("Display","shuttered");
                            Strip(l,r,bottom,top,.065f,Lead);
                            for(float h=bottom;h<top;h+=.29f)Strip(l,r,h,Min(top,h+.22f),.085f,Steel);
                            continue;
                        }
                        var pane=door?C(0x213441):Pane(591+i*13+f*29);
                        if(treatment==Facade.Piers)Strip(l-.16f,l-.04f,y+.04f,top+.35f,.04f,trim);
                        if(treatment==Facade.Frames)Strip(l-.15f,r+.15f,bottom-.16f,top+.16f,.018f,trim);
                        else if(Fine)Strip(l-.07f,r+.07f,bottom-.09f,top+.09f,.018f,trim);
                        Strip(l,r,bottom,top,.029f,pane);
                        if(Fine&&mesh.urbanSurfaces&&top>bottom&&r>l&&r-l<5&&top-bottom<3.5f)
                            mesh.Glazing(door?8:7+Pick(3561+i*37+f*137+RoundToInt(a.x*9),16)/32f);
                        if(!Fine)continue;
                        if(display){
                            if(r-l<1.18f||l<.105f||r>length-.105f||top-bottom<1.84f){
                                mesh.survey?.Reject("Display",Abs(x-doorAt)<2?"entrance":"clearance");
                            }else{
                                float awningAngle=Atan2(-direction.y,direction.x)*Rad2Deg;
                                var p=a+direction*x;
                                var enamel=Color32.Lerp(ShopPaint,trim,.24f);
                                Strip(l,r,bottom,bottom+.28f,.061f,enamel);
                                Strip(l,r,top-.43f,top-.38f,.058f,Ink);
                                for(int j=-1;j<=1;j++){
                                    float u=x+(half-.03f)*j;
                                    Strip(u-.029f,u+.029f,bottom,top,.059f,Ink);
                                }
                                float fascia=(r-l)*(measured?.81f+.055f*Pick(9202+i,4):1);
                                mesh.Box(AtHeight(p+normal*.25f,top+.1f),V(fascia,.08f,.49f),enamel,awningAngle);
                                mesh.Box(AtHeight(p+normal*.47f,top-.016f),V(fascia,.17f,.05f),enamel,awningAngle);
                                mesh.Box(AtHeight(p+normal*.50f,top-.079f),V(fascia,.026f,.026f),Ivory,awningAngle);
                                if(!door&&r-l>1.62f&&top-bottom>2.07f)
                                    FittedDisplay(AtHeight(p,bottom),awningAngle,r-l-.106f,top-bottom,BuildingNames.TradeWord(seed),i);
                                mesh.survey?.Placed("Display");
                                continue;
                            }
                        }
                        // One vertical stack per frontage. The bay replaces
                        // projecting rails and screens within the same setback.
                        if(neighbourhood&&street&&e.front&&!office&&!shop&&!door&&!glass&&
                           f>0&&f<5&&r-l>=1.26f&&l>.31f&&r<length-.31f&&
                           (i+seed)%3==0&&renovation<=2&&curvedFloors==0&&
                           (!shape.hasBalcony||Vector2.Distance(shape.balcony,a+direction*x)>half+1.67f)){
                            BowWindow(a+direction*x,direction,normal,bottom,top,half,trim,pane,renovation);
                            continue;
                        }
                        bool tiltWindow=neighbourhood&&street&&e.front&&!glass&&!door&&
                            f>0&&f<=4&&renovation>=3&&curvedFloors==0&&accentCourse!=2&&
                            half>=.56f&&top-bottom>1.1f&&l>.24f&&r<length-.24f&&
                            Pick(6141+i*47+f*193,6)==0&&
                            (!shape.hasBalcony||Vector2.Distance(shape.balcony,a+direction*x)>half+1.67f);
                        if(tiltWindow)
                            TiltWindow(a+direction*x,direction,normal,bottom,top,half,trim,pane,i+f);
                        else Strip(x-.035f,x+.035f,bottom,top,.04f,Stone);
                        Strip(l,r,top-.48f,top-.42f,.043f,trim);
                        if(automatic&&street&&f>0&&f<10&&l>.17f&&r<length-.17f){
                            // Projecting fins and deep hoods cast real shadows
                            // within the front setback. Side walls can be shared.
                            if(family==0||family==3){
                                var pier=a+direction*(i*step+.092f);
                                mesh.Box(AtHeight(pier+normal*.085f,y+pitch*.5f),
                                    V(family==0?.18f:.115f,pitch,.22f),family==0?wall:trim,
                                    Atan2(-direction.y,direction.x)*Rad2Deg);
                            }else if(family==2||family==4){
                                var hood=normal*(family==2?.39f:.235f);
                                var s=a+direction*(l-.13f);var end=a+direction*(r+.13f);
                                mesh.Quad(AtHeight(s+hood,top+.12f),AtHeight(s,top+.19f),
                                    AtHeight(end,top+.19f),AtHeight(end+hood,top+.12f),trim);
                                Strip(l-.13f,r+.13f,top+.05f,top+.12f,hood.magnitude,trim);
                            }
                        }
                        if(!street)continue;
                        if(rowHouse&&f==0&&!door&&r-l>.68f){
                            var wood=C(profile%2==0?0x315859:0x813c30);
                            if(t.blockWeeks<=-2){
                                if(t.people==0){
                                    for(int j=0;j<4;j++){
                                        float h=Lerp(bottom,top,(j+.5f)/4);
                                        Strip(l,r,h-.16f,h+.16f,.21f,C(j%2==0?0x845f44:0x674e38));
                                    }
                                }
                                if(t.refuse>0&&i==0){
                                    var sack=a+direction*x+normal*.38f;
                                    for(int k=0;k<3;k++){
                                        var q=sack+direction*((k-1)*.34f);
                                        mesh.Blob(AtHeight(q,.29f),V(.25f,.25f+.07f*k,.24f),C(0x404745),(uint)Hash(seed,k+730));
                                        mesh.Box(AtHeight(q,.54f+.066f*k),V(.11f,.13f,.11f),Lead,0);
                                    }
                                }
                                Strip(l,r,bottom-.39f,bottom-.12f,.2f,C(0x645444));
                            }else{
                                if(profile==2||profile==4){
                                    Strip(l-.26f,l-.07f,bottom,top,.16f,wood);
                                    Strip(r+.07f,r+.26f,bottom,top,.16f,wood);
                                }else if(profile==0||profile==5){
                                    Strip(l-.08f,r+.08f,top-.21f,top+.05f,.4f,wood);
                                    mesh.Quad(AtHeight(a+direction*l+normal*.4f,top+.05f),AtHeight(a+direction*l,top+.2f),
                                        AtHeight(a+direction*r,top+.2f),AtHeight(a+direction*r+normal*.4f,top+.05f),wood);
                                }
                                if(t.blockWeeks>=2||profile%2==1){
                                    mesh.Box(AtHeight(a+direction*x+normal*.27f,bottom-.2f),V(r-l,.23f,.33f),wood,Atan2(-direction.y,direction.x)*Rad2Deg);
                                    for(int k=-1;k<=1;k++)MappedArt.Tuft(mesh,AtHeight(a+direction*(x+k*half*.65f)+normal*.27f,bottom-.08f),.34f,(uint)Hash(seed,511+i*3+k),true);
                                }
                            }
                        }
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
                        if(accentCourse!=0&&f>0&&f<=5&&step>1.95f&&r-l>1&&l>.16f&&r<length-.16f){
                            if(accentCourse==1&&!glass){
                                // Segmented brick arch with contrasting keystone.
                                for(int j=-3;j<=3;j++){
                                    float lift=.24f-.021f*j*j;
                                    Strip(x+half*(j-.5f)/3.5f,x+half*(j+.5f)/3.5f,
                                        top+lift,top+lift+(j==0?.19f:.105f),.083f,j==0?Ivory:trim);
                                }
                            }else if(accentCourse==2&&f%2==1){
                                // Paired sliding timber screens. Keep the view through the centre.
                                float panel=Min(.44f,half*.46f);
                                var wood=style==2?C(0x714638):C(0xae7751);
                                Strip(l,l+panel,bottom,top,.217f,wood);
                                Strip(r-panel,r,bottom,top,.217f,wood);
                                for(int j=1;j<5;j++){
                                    float levelY=Lerp(bottom,top,j*.2f);
                                    Strip(l,l+panel,levelY,levelY+.038f,.224f,Lead);
                                    Strip(r-panel,r,levelY,levelY+.038f,.224f,Lead);
                                }
                            }else if(accentCourse==3&&i%2==0){
                                // Folded metal sunshade, returned to the wall.
                                var lip=normal*.51f;
                                var p0=a+direction*l;var p1=a+direction*r;
                                mesh.Quad(AtHeight(p0+lip,top-.13f),AtHeight(p0,top+.13f),
                                    AtHeight(p1,top+.13f),AtHeight(p1+lip,top-.13f),trim);
                                Strip(l,r,top-.24f,top-.13f,.51f,style==3?Teal:trim);
                            }
                        }
                        if(style==3&&f>0){
                            Strip(Max(0,l-.21f),l-.08f,bottom,top,.055f,trim);
                            Strip(r+.08f,Min(length,r+.21f),bottom,top,.055f,trim);
                        }
                        float angle=Atan2(-direction.y,direction.x)*Rad2Deg;
                        if(shop||door){
                            float reach=varied?.36f+.09f*family:.55f;
                            var c=AtHeight(a+direction*x+normal*(reach*.5f+.015f),top+.08f);
                            if(varied&&door&&r-l>1.12f){
                                Strip(l,l+.11f,bottom,top,reach*.43f,trim);
                                Strip(r-.11f,r,bottom,top,reach*.43f,trim);
                            }
                            float shade=Min(step*.91f,r-l+.04f);
                            mesh.Box(c,new Vector3(shade,.18f,reach),shop?(varied&&family==2?trim:ShopPaint):door?Lead:trim,angle);
                            mesh.Box(c+AtHeight(normal*(reach*.5f-.035f),.04f),new Vector3(shade*.91f,.09f,.08f),Gold,angle);
                        }else if(!office&&!industrial&&f>0&&(i+seed)%3!=0){
                            var c=AtHeight(a+direction*x+normal*.27f,bottom-.17f);
                            mesh.Box(c,new Vector3(half*2+.18f,.11f,.54f),Ivory,angle);
                            if(automatic&&family!=2){
                                Strip(l,r,bottom-.14f,bottom-.06f,.51f,Lead);
                                int rails=Max(3,RoundToInt((r-l)/.21f));
                                for(int k=0;k<=rails;k++){
                                    float bar=Lerp(l,r,(float)k/rails);
                                    Strip(bar-.019f,bar+.019f,bottom-.11f,bottom+.41f,.51f,Lead);
                                }
                                if(street&&f<7&&r-l>1.12f&&Bay.World!=1&&!t.mapped&&!t.retainShell&&
                                   !t.district.historic&&t.condition.closed==0&&Pick(7102+i+f*113,5)==0){
                                    BalconyKit(mesh,AtHeight(a+direction*x,bottom-.115f),
                                        AtHeight(direction,0),AtHeight(normal,0),r-l,seed+i+f*113);
                                }else if(Pick(4201+i+f*53,4)==0&&r-l>1){
                                    var trough=a+direction*x+normal*.31f;
                                    mesh.Box(AtHeight(trough,bottom+.02f),V(.83f,.29f,.3f),C(0x975737),angle);
                                    for(int k=-1;k<=1;k++)
                                        MappedArt.Tuft(mesh,AtHeight(trough+direction*(k*.248f),bottom+.156f),.34f,(uint)Hash(seed,2108+i+f*53+k),true);
                                }
                            }else Strip(l,r,bottom-.11f,bottom+.39f,.5f,trim);
                            Strip(l,r,bottom+.4f,bottom+.45f,.52f,Stone);
                        }
                    }
                }
            }
            // Close the two reveals of the drive-through. Intersections
            // come in pairs, even where the aisle crosses an open court.
            if(!preview&&shape.garageRight>shape.garageLeft){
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
            if(!preview&&!t.district.basement)SurveyParking(t.wings.site,t.parcel.Width,t.parcel.Depth);
            else if(!preview&&shape.garageRight>shape.garageLeft){
                float span=shape.garageRight-shape.garageLeft;
                float x=(shape.garageLeft+shape.garageRight)*.5f;
                float z=Max(-t.parcel.Depth*.5f+3,shape.doorZ+3);
                B(x,.073f,z,Min(3.4f,span),.095f,5.6f,Lead);
                for(int i=-1;i<=1;i+=2)B(x+i*Min(1.53f,span*.42f),.133f,z,.106f,.04f,5.5f,Gold);
                B(x,pitch-.41f,z-2.79f,2.03f,.56f,.15f,Blue);
                if(Fine)StoreSign(x,pitch-.41f,z-2.88f,"P",.086f);
            }
            if(t.blockForm==4){
                float dx2=shape.secondDoor;
                Top(dx2,.19f,shape.doorZ,1.55f,.52f,Gold);
                if(!preview){
                    B(dx2,1.21f,shape.doorZ-.09f,1.82f,2.42f,.22f,trim);
                    B(dx2,1.14f,shape.doorZ-.24f,1.52f,2.28f,.09f,Steel);
                    B(dx2,1.53f,shape.doorZ-.31f,1.25f,.97f,.04f,Pane(184));
                    B(dx2,2.54f,shape.doorZ-.35f,2.12f,.15f,.8f,Lead);
                }
            }
            if(preview){
                Top(shape.doorX,.19f,shape.doorZ,1.55f,.52f,PlanEntry(t.kind));
                float sx=(t.parcel.Width-2)/16,sz=(t.parcel.Depth-2)/16;
                var grid=t.wings.site;
                for(int row=0;row<16;row++)for(int col=0;col<16;col++){
                    float u=(col-7.5f)*sx,v=(row-7.5f)*sz;
                    if(t.retainShell&&grid[col,row]==SiteUse.Paving)Top(u,.18f,v,sx,sz,Paving);
                    var tree=grid.At(col,row);
                    if((tree!=PlantChoice.Tree&&tree!=PlantChoice.Shrub)||!shape.Plantable(new Vector2(u,v)))continue;
                    float r=Min(sx,sz)*(tree==PlantChoice.Tree?.8f:.52f);
                    int type=grid.Variety(col,row);
                    B(u,.27f,v,r,.22f,r,type==3?C(0xda8954):type==2?C(0x9cba59):Hedge);
                }
                return;
            }
            if(!t.style.plain)ArcadeDetails(shape,t,rowHouse&&pitched?0:style,pitch,height,retail||office,trim,boutique,flatBlock);
            if(Fine)SharedSpaces(shape,t);
            bool loft=measured&&!pitched&&!flatBlock&&t.style.roof==RoofStyle.Auto&&
                (t.kind==Kind.Homes||retail||office)&&BendCrown(shape,height,wall,trim,office||retail);
            if(flatBlock)ServiceRoof(shape,height,wall,cap);
            else if(t.style.roof==RoofStyle.Solar){
                // A clearance disc encloses every corner of the panel, including on concave roofs.
                for(float z=-t.parcel.Depth*.5f+1;z<t.parcel.Depth*.5f;z+=2.1f)
                for(float x=-t.parcel.Width*.5f+1;x<t.parcel.Width*.5f;x+=3.4f){
                    var center=new Vector2(x,z);
                    if(!shape.RoofSpace(center,1.8f))continue;
                    B(x,height+.06f,z,3,.10f,1.48f,Steel);
                    for(int j=-1;j<=1;j++)B(x+j*.98f,height+.135f,z,.93f,.06f,1.38f,C(0x203d60));
                }
            }else if(!loft&&!pitched&&!industrial&&!t.style.plain)RoofLife(shape,height,style,t.style.roof==RoofStyle.Auto,neighbourhood&&renovation==4);
            if(!loft&&!flatBlock&&!pitched&&!shape.detached&&!t.style.plain&&t.style.roof!=RoofStyle.Solar){
                var roofPoint=new Vector2(shape.doorX,shape.doorZ+2.45f);
                if(shape.Inside(roofPoint)&&shape.Clearance(roofPoint)>1.25f)
                    Plant(roofPoint.x,height+.02f,roofPoint.y);
            }
            // Small rear gardens have no courtyard walk or planted beds.
            int scene=Pick(1601,4);
            bool furnished=TerraceGarden(shape,t,title);
            if(!furnished){
                if(t.kind==Kind.Homes&&!shape.court&&!t.retainShell&&!t.style.plain&&
                   shape.gardenRadius>=2.1f&&shape.gardenRadius<=2.7f&&scene<2)
                    Backyard(shape.garden.x,shape.garden.y,scene);
                else SurveyGarden(shape,industrial);
                if(!industrial&&!t.retainShell&&!t.style.plain&&g.plants!=null)
                    PlantRearSetback(shape,t);
            }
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
        // Only decorate empty grass in the guaranteed interior of the fitted
        // parcel. Keep the existing patio, garage aisle and painted cells clear.
        void PlantRearSetback(BlockEnvelope shape,Tile t){
            float dx=(t.parcel.Width-2)/16,dz=(t.parcel.Depth-2)/16;
            if(Min(dx,dz)<.45f)return;
            var site=t.wings.site;
            int sx=Max(3,CeilToInt(5.3f/dx)),sz=Max(3,CeilToInt(5.3f/dz));
            for(int row=14;row>=4;row-=sz)
            for(int col=1+Pick(558+row,2);col<=14;col+=sx){
                int key=1031+col+16*row;
                var q=new Vector2((col-7.5f)*dx,(row-7.5f)*dz);
                if(q.y<shape.doorZ+2.8f||q.x>shape.garageLeft-1.6f&&q.x<shape.garageRight+1.6f||
                   shape.gardenRadius>1.8f&&Vector2.Distance(q,shape.garden)<Min(6,shape.gardenRadius)+1.2f||
                   !shape.Plantable(q))continue;
                bool clear=true;
                for(int z=row-1;z<=row+1;z++)for(int x=col-1;x<=col+1;x++)
                    if(site[x,z]!=SiteUse.Grass||site.At(x,z)!=PlantChoice.Auto)clear=false;
                if(!clear)continue;
                float room=Min(shape.Clearance(q),Min(t.parcel.Width*.5f-Abs(q.x),t.parcel.Depth*.5f-Abs(q.y)));
                if(room<.96f)continue;
                if(room>=1.75f)Tree(q.x,q.y,Min(room*2.32f,5.4f+Pick(key,4)),key);
                if(Fine){
                    var p=AtHeight(q,.04f);
                    g.plants.Shrub(g,p+V(.32f,.37f,.09f),V(.58f,.4f,.49f),(uint)Hash(seed,key));
                    MappedArt.Tuft(g,p+V(-.42f,0,.28f),.54f,(uint)Hash(seed,key+91),true);
                }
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
                if(r>3.6f){
                    Tree(x,z,r*1.33f,851,.1f);
                    if(Fine&&g.plants!=null){
                        for(int j=-1;j<=1;j+=2)
                            g.plants.Shrub(g,V(x+j*r*.36f,.42f,z-r*.28f),V(.66f,.46f,.59f),(uint)Hash(seed,915+j));
                    }
                }
                else Planter(x,.09f,z,1.4f,1.2f);
                // Fit low raised beds around the shared tree. Narrow returns
                // can take one bed even if the opposite side is paved or painted.
                if(Fine&&shape.beds!=0)
                    for(int side=-1;side<=1;side+=2){
                        if((shape.beds&(side<0?1:2))==0)continue;
                        var bed=shape.Bed(side);
                        float px=bed.x,pz=bed.y;
                        B(px,.23f,pz,.91f,.29f,1.78f,Stone);
                        B(px,.38f,pz,.76f,.04f,1.62f,C(0x624533));
                        for(int j=-1;j<=1;j++){
                            B(px,.52f,pz+j*.5f,.65f,.27f,.46f,Hedge);
                            B(px+.1f*side,.69f,pz+j*.5f,.31f,.09f,.28f,(j+side)%2==0?Ivory:Gold);
                        }
                    }
                if(Fine&&r>2.6f)Bench(V(x,.09f,z+r*.56f),0);
            }
        }
    }
}
