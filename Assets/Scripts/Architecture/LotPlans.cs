using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    public static partial class Architecture
    {
        public static bool Outdoor(Tile t)=>t.kind==Kind.Parking&&!(Catalog.Depot(t)&&t.parcel.Active) || t.kind==Kind.Park ||
            !t.parcel.Active && (Catalog.Response(t.kind)||t.kind==Kind.Power||t.kind==Kind.Water);
        public static bool CustomModel(Tile t)=>(Catalog.NewBuilding(t) || t.wings.Custom || t.Area>1 || t.layout!=0 || t.quality!=0) && t.kind>=Kind.Homes;
        public static Vector3 CoreOffset(Tile t,int yaw){
            int w=yaw%180==0?t.Width:t.Depth;
            int d=yaw%180==0?t.Depth:t.Width;
            float shift=t.layout==0?0:t.layout==1?-1:1;
            return new Vector3(shift*(w==1?1.5f:5),0,Abs(shift)*(d==1?1.5f:4));
        }
        static float CoreSize(Tile t)=>t.layout==0?1:.8f;
        public static Vector3 RotorHub(Tile t,int yaw)=>CoreOffset(t,yaw)+Hub;

        // Every caller supplies the center of the site and its actual street
        // orientation. District, pick mesh and catalog share the same plan.
        public static void Draw(Geo g,Tile t,int seed,Tile[] streets=null){
            int first=g.Count;var pivot=g.origin;float bearing=g.yaw;
            DrawWithPaths(g,t,seed,streets);
            if(Grid.Zoned(t.kind))g.WeatherWalls(first,Geo.Patina(t));
            if(t.condition.daysLeft>0&&!Viability.Protected(t))g.RepairDeck(first,pivot,bearing);
        }
        static void DrawWithPaths(Geo g,Tile t,int seed,Tile[] streets){
            if(t.walkEdges==0){DrawSite(g,t,seed,streets);return;}
            // Keep the same reserved space in the detailed, distant and
            // picking meshes. Rotate the building inside its remaining site.
            var origin=g.origin;float heading=g.yaw;var scale=g.scale;
            HomeFronts.Bounds(t.walkEdges,out var offset,out var fit);
            if(RoundToInt(heading)%180!=0)(fit.x,fit.z)=(fit.z,fit.x);
            g.origin+=offset;g.scale=Vector3.Scale(scale,fit);
            DrawSite(g,t,seed,streets);
            g.origin=origin;g.yaw=0;g.scale=scale;
            HomeFronts.Pave(g,t);
            g.yaw=heading;
        }
        internal static void DrawSite(Geo g,Tile t,int seed,Tile[] streets){
            int yaw=RoundToInt(g.yaw);
            bool sideways=yaw%180!=0;
            float w=(sideways?t.Depth:t.Width)*16,d=(sideways?t.Width:t.Depth)*16;
            // Offices share the existing commercial kit, including its tower variant.
            if(t.kind==Kind.Offices && !t.parcel.Active && t.build==0 && !Catalog.ForSale(t)){
                t.kind=Kind.Shops;
                if(t.design==0)t.design=2;
            }
            // A stored finish may predate growth into a regional block. Protect
            // its silhouette even when this lot came from a painted save.
            if(!StreetKit||t.mapped||RegionalHome(t,Bay.World))t.style=default;
            var site=new Lot(g,seed,ModelLevel(t),t.design,t.income,t.brand);
            if(t.parcel.Active){
                CurveParcel parcel=null;
                if(streets!=null&&ParcelBook.For(streets).sites.TryGetValue(t.parcel.address,out parcel)){
                    if(g.openPit&&!Catalog.ForSale(t))g.excavation=ParcelExcavation.Create(parcel);
                    if(g.excavation==null)site.ParcelGround(parcel,t);
                }
                g.openPit=g.excavation!=null;
                site.ParcelBuilding(t,t.parcel.Width,t.parcel.Depth,parcel,streets);
                return;
            }
            if(Catalog.ForSale(t)){site.ForSale(t.kind,w,d);return;}
            if(t.build>0&&(Grid.Zoned(t.kind)||Civic(t)||Catalog.Response(t.kind))){
                site.BuildingSite(t,w,d,null,streets);
                return;
            }
            if(Catalog.Response(t.kind)){
                site.Station(t,w,d);
                return;
            }
            if(t.garden>0&&streets!=null&&Gardens.For(streets).Get(t.garden) is GardenPlan park&&(t.build==0||park.traced)){
                site.GardenDesign(park);return;
            }
            if(Catalog.Depot(t)){site.BusDepot(t,w,d);return;}
            if(t.kind==Kind.Parking){site.CarPark(t,w,d);return;}
            if(Catalog.Venue(t) && Catalog.Stage(t)>=3){site.Venue(w,d);return;}
            if(!CustomModel(t)){
                if(t.style.Key!=0 && !CanFinish(t) && t.build==0 && !Outdoor(t)){site.StyledSingle(t);return;}
                if(t.lotWidth!=0 && Grid.Zoned(t.kind) && t.design!=0 && !Catalog.Mixed(t))
                    g.scale.y*=1+.095f*Max(0,t.level-1);
                // Decide the regional shell before selecting a level of detail.
                if(RegionalHome(t,Bay.World))DrawModel(g,t,seed);
                else if(Civic(t)&&CanFinish(t))site.CivicBlock(t);
                else if(t.kind==Kind.Industry&&CanFinish(t))site.Works(t);
                else if(t.kind==Kind.Homes&&ModelLevel(t)<=2&&CanFinish(t))site.GardenHouse(t);
                else if(CanFinish(t)){
                    int address=Grid.Index(RoundToInt(g.origin.x/Grid.Size),RoundToInt(g.origin.z/Grid.Size));
                    site.StreetBlock(t,t.kind==Kind.Shops&&CityPlaces.DiningLot(address,t),
                        SideStreets(streets,address,yaw),StreetCharacter.Joins(streets,address,yaw,t));
                }
                else if(g.streetLibrary!=null && t.build==0 && !Catalog.Mixed(t) &&
                    (t.kind==Kind.Homes || t.kind==Kind.Shops))
                {
                    int address=Grid.Index(RoundToInt(g.origin.x/Grid.Size),RoundToInt(g.origin.z/Grid.Size));
                    site.StreetExterior(t.kind==Kind.Homes,CityPlaces.DiningLot(address,t),!HomeFronts.Rear(t));
                }
                else DrawModel(g,t,seed);
                g.scale=Vector3.one;
                return;
            }
            if(t.build>0 && Catalog.Stage(t)<3){
                site.Workyard(t,w,d);
                DrawModel(g,t,seed);
                return;
            }
            if(Outdoor(t)){
                var offset=CoreOffset(t,yaw);
                float s=CoreSize(t);
                site.Grounds(t,w,d,offset,s);
                var origin=g.origin;
                g.origin+=Quaternion.Euler(0,yaw,0)*offset+Vector3.up*.04f;
                g.scale=new Vector3(s,1,s);
                DrawModel(g,t,seed);
                g.scale=Vector3.one;g.origin=origin;
            }else if(t.wings.Custom)site.Designed(t,w,d);
            else site.Wings(t,w,d);
        }
    }

    internal readonly partial struct Lot
    {
        static Color32 SaleColour(Kind kind)=>C(kind==Kind.Homes?0x32bc79:kind==Kind.Shops?0x389de6:kind==Kind.Offices?0xa57de1:0xf4ad32);
        public void ForSale(Kind kind,float width,float depth){
            var paint=SaleColour(kind);
            Top(0,.04f,0,width-.45f,depth-.45f,paint);
            Top(0,.07f,0,width-1.8f,depth-1.8f,Lawn);
            for(int face=0;face<4;face++){
                float span=((face&1)==0?width:depth)-1.2f;
                float edge=(((face&1)==0?depth:width)-1.2f)*.5f;
                Trim(Vector3.zero,face,0,.94f,edge,span,.28f,.18f,paint);
                if(!Fine)continue;
                Trim(Vector3.zero,face,0,.41f,edge,span,.2f,.16f,paint);
                int bays=CeilToInt(span/5);
                for(int i=0;i<bays;i++)
                    Trim(Vector3.zero,face,span*((float)i/bays-.5f),.65f,edge,.28f,1.3f,.28f,Ivory);
            }
            SaleBoard(depth,paint);
        }
        void SaleBoard(float depth,Color32 paint){
            // A single, two-sided board on the street edge of the whole parcel.
            float z=4-depth*.5f;
            for(int side=-1;side<=1;side+=2)B(side*2.85f,.8f,z,.25f,1.6f,.25f,Ink);
            B(0,2.35f,z,7,1.7f,.24f,C(0x193246));
            B(0,3.3f,z,7.14f,.2f,.32f,paint);
            if(!Fine)return;
            StoreSign(0,2.35f,z-.12f,"FOR SALE",.2f);
            StoreSign(0,2.35f,z+.12f,"FOR SALE",.2f,2);
        }

        public void Station(Tile t,float width,float depth){
            bool waste=t.kind==Kind.Waste,police=t.kind==Kind.Police;
            var accent=C(waste?0x37805f:police?0x285e99:0xc64130);
            var pane=C(0x305061);
            float w=width*.82f,d=depth*.57f,z=depth*.10f,front=z-d/2;
            int floors=Architecture.Storeys(t);
            float h=5+3.3f*(floors-1);
            B(0,-.1f,0,width-.2f,.34f,depth-.2f,Concrete);
            Top(0,.09f,-depth*.32f,w,depth*.27f,C(0x687479));
            if((police||waste)&&Modules(t,0,z,w,d,floors,h/floors,true)){
                string word=police?"POLICE":t.design==4?"LANDFILL":"RECYCLE";
                if(waste&&t.design==4){
                    for(int s=-1;s<=1;s+=2)B(2.84f*s,1.6f,front-.32f,.18f,3.4f,.22f,Steel);
                    Top(0,.126f,z,w-.9f,d-.9f,C(0x67564b));
                    int compartments=Max(2,FloorToInt(w/5));
                    float bin=(w-2)/compartments;
                    for(int a=0;a<compartments;a++){
                        float cx=(a+.5f-compartments*.5f)*bin;
                        B(cx,.42f,z+d*.09f,bin-.18f,.72f,d*.62f,C(0x51443b));
                        B(cx+bin*.48f,1,z+d*.09f,.14f,1.94f,d*.66f,Concrete);
                        for(int k=0;k<4;k++){
                            float cz=z+d*(.32f-.15f*k);
                            float fullness=Clamp01(t.refuse/(float)Catalog.Storage(t));
                            float mound=(.57f+Pick(a*16+k,15)*.086f)*(.28f+fullness*1.65f);
                            g.Blob(V(cx,.83f,cz),V(bin*.48f,mound,d*.15f),C(k%2==0?0x816754:0x554c42),(uint)(143+a*31+k));
                            if(Fine)for(int r=0;r<2+FloorToInt(fullness*6);r++){
                                int seed=29*a+13*k+73*r;
                                B(cx+(Pick(seed,13)-6)*bin*.041f,.8f+mound*.8f,cz+(Pick(seed+4,13)-6)*.074f,
                                    .39f,.37f,.43f,C(r%3==0?0x444d54:r%3==1?0xa79478:0x7c8271));
                            }
                        }
                    }
                }
                B(0,3.61f,front-.32f,6.6f,1.13f,.39f,accent);
                if(Fine)StoreSign(0,3.61f,front-.54f,word,.16f);
                if(police)B(w*.33f,h+2,z,.14f,4,.14f,Steel);
                ParkService(police?9:10,-w*.20f,-depth*.34f,90);
                if(width>=30)ParkService(police?9:10,w*.29f,-depth*.34f,90);
                return;
            }
            B(0,h/2,z,w,h,d,C(0xe9e2cd));
            B(0,h,z,w+.45f,.45f,d+.45f,accent);
            B(0,h+.24f,z,w-.55f,.15f,d-.55f,C(0x828d93));
            FanBank(-w*.28f,z,h+.32f,d*.55f);
            RoofCore(w*.12f,z+d*.19f,h+.32f,3.4f,3,accent);
            if(w>20){
                Solar(-1,h+.34f,z-d*.3f,3);
                Solar(3,h+.34f,z-d*.3f,3);
            }
            int bays=Max(2,FloorToInt(w*.74f/4));
            float pitch=w*.74f/bays;
            for(int i=0;i<bays;i++){
                float x=-w*.48f+pitch*(i+.5f);
                B(x,2,front-.08f,pitch-.45f,4,.18f,police?pane:Steel);
                B(x,2.7f,front-.21f,pitch-.68f,.72f,.1f,police?accent:pane);
                Top(x-pitch*.48f,.11f,-depth*.32f,.14f,depth*.24f,C(0xffe69e));
                if(t.kind==Kind.Fire&&Fine&&!t.mapped){
                    // Recessed engine bays and an illuminated dispatch strip.
                    B(x,2.05f,front-.22f,pitch-.51f,4.05f,.16f,C(0x872b24));
                    for(int k=0;k<8;k++)B(x,.36f+k*.46f,front-.324f,pitch-.66f,.415f,.065f,C(0xc64937));
                    for(int k=-1;k<=1;k++){
                        float section=(pitch-.82f)/3;
                        B(x+k*section,2.55f,front-.38f,section-.06f,.55f,.09f,C(0x263942));
                        B(x+k*section,2.63f,front-.433f,section-.12f,.22f,.032f,C(0x647884));
                    }
                    B(x,4.18f,front-.4f,pitch-.47f,.18f,.74f,Steel);
                    B(x,4.06f,front-.67f,1.52f,.08f,.08f,C(0xffe2a7,150));
                    for(int side=-1;side<=1;side+=2){
                        float guard=x+side*(pitch*.5f-.31f);
                        g.Cylinder(V(guard,.1f,front-.89f),.085f,.87f,C(0xe5b84c));
                        g.Cylinder(V(guard,.69f,front-.89f),.09f,.12f,C(0x232d36));
                    }
                }
                if(waste){
                    B(x,.93f,-depth*.34f,pitch-.7f,1.74f,3,accent);
                    B(x,1.87f,-depth*.34f,pitch-.53f,.22f,3.13f,C(i%2==0?0xe4b755:0x5d96ab));
                }
            }
            for(int i=1;i<floors;i++){
                B(0,3+3.3f*i,z,w+.12f,1.62f,d+.12f,pane);
                for(float x=1-w/2;x<w/2;x+=3)B(x,3+3.3f*i,front-.13f,.24f,2,.22f,Concrete);
            }
            float tower=police?h+1:waste?6:10+t.design*2+t.quality;
            B(w*.36f,tower/2,front+1,w*.22f,tower,4,accent);
            B(w*.36f,tower-.93f,front-1.04f,w*.18f,.66f,.12f,pane);
            B(w*.36f,1.6f,front-1.1f,2,3,.16f,pane);
            B(w*.36f,3.3f,front-1.44f,w*.23f,.26f,1.45f,Concrete);
            if(Fine){
                string label=waste?"RECYCLE":police?"POLICE":"FIRE";
                float pixel=Min(.26f,w*.21f/(4*label.Length));
                StoreSign(w*.36f,police?tower-3:waste?4:8,front-1.02f,label,pixel);
                for(int i=-1;i<=1;i+=2){
                    B(i*w*.5f,3,z,.14f,1.25f,d*.8f,pane);
                    for(float v=z-d*.4f;v<=z+d*.4f;v+=2)
                        B(i*w*.5f,3,v,.21f,1.5f,.14f,Concrete);
                }
                if(!police && !waste)
                    for(float y=5;y<tower-2;y+=2)
                        B(w*.36f,y,front-1.13f,.8f,.8f,.1f,pane);
            }
            if(!waste)B(w*.36f,tower+2,front+1,.14f,4,.14f,Steel);
        }

        public void Workyard(Tile t,float width,float depth){
            B(0,-.21f,0,width-.05f,.45f,depth-.05f,C(0xbf9066));
            if(t.Area==1)return;
            int stage=Catalog.Stage(t);
            for(float z=8-depth/2;z<depth/2;z+=16)
            for(float x=8-width/2;x<width/2;x+=16){
                if(Abs(x)<15 && Abs(z)<15){
                    if(Abs(x)+Abs(z)>0)B(x*1.48f,.22f,z*1.48f,2,.43f,3.6f,Stone);
                    continue;
                }
                if(stage>0)B(x,.15f,z,14,.3f,14,Concrete);
                if(stage==2){
                    for(int k=0;k<4;k++)B(x+(k%2==0?-6:6),2.3f,z+(k<2?-6:6),.5f,4.6f,.5f,Stone);
                    B(x,4.68f,z,14,.24f,14,Stone);
                }else for(int i=0;i<3;i++)B(x+i-.9f,.44f,z,.8f,.78f,5,Steel);
            }
        }

        public void Grounds(Tile t,float width,float depth,Vector3 core,float scale){
            B(0,-.22f,0,width-.04f,.48f,depth-.04f,Lawn);
            Path(core.x,0,2.4f,depth);
            Path(0,core.z,width,2.4f);
            int n=0;
            for(float x=4-width/2;x<width/2;x+=8)
            for(float z=4-depth/2;z<depth/2;z+=8){
                n++;
                if(Abs(x-core.x)<8*scale+2.9f && Abs(z-core.z)<8*scale+2.9f)continue;
                if(Abs(x-core.x)<2.1f || Abs(z-core.z)<2.1f)continue;
                if(t.kind==Kind.Power && t.layout!=2){
                    B(x,.12f,z,6,.16f,5,Concrete);Solar(x,.45f,z,2);
                }else if(t.kind==Kind.Water && t.layout!=2){
                    g.Cylinder(V(x,.05f,z),2.84f,1.2f,Concrete,12);
                    g.Cylinder(V(x,1.26f,z),2.45f,.08f,Pool,12);
                }else{
                    Tree(x,z,4.8f+Pick(n,3),n);
                    if(Fine){
                        Bench(V(x,.03f,z-2.6f),0);
                        for(int i=-2;i<=2;i++){
                            var pos=V(x+i*.55f,.025f,z+.94f-.12f*i*i);
                            if(Abs(pos.x-core.x)>1.68f && Abs(pos.z-core.z)>1.68f)
                                MappedArt.Tuft(g,pos,.57f,(uint)Hash(seed,521+n*5+i),i%2==0);
                        }
                    }
                }
            }
            if(t.layout!=0){
                float x=(t.layout==1?1:-1)*(width*.5f-1.43f);
                for(float z=2-depth/2;z<depth/2;z+=5)Tree(x,z,3.6f,++n);
            }
            for(int i=0;i<t.quality;i++)GardenLamp(i*2.5f-3.5f,1.1f-depth/2);
        }

        // Continuous floor plates and a single entrance replace repeated houses
        // on large sites. The back bar joins one or two lower garden wings.
        public void Wings(Tile t,float width,float depth){
            bool medical=t.kind==Kind.Clinic, school=t.kind==Kind.School;
            bool industrial=t.kind==Kind.Industry;
            bool commercial=t.kind==Kind.Shops || Catalog.Mixed(t);
            int storeys=Architecture.Storeys(t);
            var court=new CourtPlan(t,width,depth);
            float pitch=court.pitch;
            Color32 band=medical?C(0x157f80):school?C(0xb65237):industrial?C(0xd48d48):
                commercial?CurtainWalls[Pick(565,CurtainWalls.Length)]:income==3?Pine:accent;
            Color32 wall=medical?White:school?C(0xffe5ba):industrial?Steel:commercial?Ivory:plaster;
            if(Catalog.NewBuilding(t)){
                bool tall=t.design==Catalog.LastDesign(t.kind);
                band=tall?C(0x237987):C(0xbb5939);
                wall=tall?C(0xe1ecec):C(0xf3cf99);
                if(industrial){band=tall?C(0x75ccbf):Gold;wall=tall?Ink:C(0xa35542);}
                if(school)band=tall?C(0x354575):C(0x408f64);
                if(medical)band=tall?C(0x355d99):C(0xb33949);
            }
            t.style.Colours(ref wall,ref band);
            B(0,-.24f,0,width-.04f,.55f,depth-.04f,Paving);
            float span=court.main.width,bar=court.main.height,front=court.main.yMin,mid=court.main.center.y;
            float side=court.side,entry=t.layout==1?side*.5f:0;
            int wings=court.wings;
            float opening=span-side*wings;
            // Court and entrance share one axis, including a mirrored,
            // rotated or one-tile-wide plan. Keep every canopy in the site.
            float door=Min(5.7f,Min(span*.32f,opening-.95f));
            for(int i=0;i<wings;i++){
                var wing=court.Return(i);
                Wing(t,wing.center.x,wing.center.y,side,wing.height,Max(1,storeys-1),pitch,
                    wall,band,false,0,side,0);
            }
            Wing(t,0,mid,span,bar,storeys,pitch,wall,band,true,entry,opening,door);
            float height=storeys*pitch;
            if(Architecture.Civic(t)&&Architecture.CanFinish(t)){
                CivicColours(t,out _,out band);
                CivicDoor(t,entry,front,door,height,band);
            }else Portal(t,entry,front,door,height,band);
            Forecourt(t,entry,front,door,opening,width,depth,band);
            if(t.build>0){
                for(float x=-span/2;x<=span/2;x+=3)B(x,height*.5f,front-.87f,.12f,height,.12f,Steel);
                for(int j=1;j<=storeys;j++)B(0,pitch*j-.4f,front-.85f,span,.17f,.68f,Gold);
            }
        }

        void Wing(Tile t,float x,float z,float width,float depth,int floors,float pitch,
                  Color32 wall,Color32 band,bool main,float entry,float opening,float door,bool topWing=false)
        {
            if(Modules(t,x,z,width,depth,floors,pitch,main&&door>0,entry))return;
            float height=floors*pitch;
            var o=V(x,0,z);
            bool industrial=t.kind==Kind.Industry;
            bool home=t.kind==Kind.Homes;
            bool retail=Catalog.Mixed(t)||t.kind==Kind.Shops&&(t.design==1||t.design==4);
            bool office=t.kind==Kind.Shops&&(t.design==2||t.design==5);
            bool modular=Architecture.CanFinish(t);
            bool civic=modular&&Architecture.Civic(t);
            if(civic)CivicColours(t,out wall,out band);
            else if(modular){
                wall=Skin(t);band=Frame(t);
                if(t.kind==Kind.Industry)wall=Color32.Lerp(wall,Steel,.52f);
                if(t.kind==Kind.Shops&&floors>=7)TowerColours(t,ref wall,ref band);
            }
            t.style.Colours(ref wall,ref band);
            B(x,height*.5f,z,width,height,depth,wall);
            for(int f=0;f<4;f++){
                // The rear of an extension is entirely inside the main bar.
                if(!main && f==2)continue;
                float span=f%2==0?width:depth;
                float radius=(f%2==0?depth:width)*.5f;
                bool portal=f==0&&main&&door>0;
                bool inner=!main && (x<0?f==1:f==3);
                for(int j=0;j<floors;j++){
                    float y=j*pitch;
                    float sill=y+(industrial?pitch*.61f:office?.34f:.81f);
                    bool joined=portal&&j<Max(1,floors-1);
                    float center=joined?entry:0;
                    float visible=joined?opening:span;
                    int tag=70+j*43+f*111;
                    var finish=t.style.Floor(j,floors);
                    if(finish!=Facade.Auto){
                        float lo=center-visible*.5f,hi=center+visible*.5f;
                        if(portal && (!t.wings.Custom || j==0)){
                            StyledFloor(finish,o,f,radius,lo,entry-door*.5f-.17f,y,pitch,tag,band);
                            StyledFloor(finish,o,f,radius,entry+door*.5f+.17f,hi,y,pitch,tag+21,band);
                        }else StyledFloor(finish,o,f,radius,lo,hi,y,pitch,tag,band);
                        continue;
                    }
                    if(civic){
                        if(portal&&(!t.wings.Custom||j==0)){
                            // The top floor spans the entire bar, even when
                            // the entrance is offset by a shorter side wing.
                            for(int s=-1;s<=1;s+=2){
                                float jamb=entry+s*door*.5f;
                                float edge=center+s*visible*.5f;
                                CivicWindows(t,o,f,radius,(jamb+edge)*.5f,(edge-jamb)*s,j,pitch,band);
                            }
                        }else CivicWindows(t,o,f,radius,center,visible,j,pitch,band);
                        continue;
                    }
                    bool market=j==0&&(f==0||inner)&&(retail||industrial);
                    if(modular){
                        // The door is reserved on the ground floor only. Short returns
                        // are solved in their own metric frame with no projecting decks.
                        if(portal&&j==0){
                            float half=(visible-door)*.5f-.19f;
                            for(int s=-1;s<=1;s+=2)
                                StreetBays(t,o,f,radius,half,entry+s*(visible-half)*.5f,j,pitch,office,industrial,wall,band,false);
                        }else StreetBays(t,o,f,radius,visible,center,j,pitch,office,industrial,wall,band,
                            home&&main&&f==0&&portal&&(!t.wings.Custom||z-depth*.5f>=-t.SiteDepth(0)*.5f+1));
                        continue;
                    }
                    if(portal){
                        float left=entry-door*.5f-.17f,right=entry+door*.5f+.17f;
                        Elevation(t,o,f,radius,center-visible*.5f,left,sill,j,office,market,tag,band);
                        Elevation(t,o,f,radius,right,center+visible*.5f,sill,j,office,market,tag+21,band);
                    }else{
                        Elevation(t,o,f,radius,-visible*.5f,visible*.5f,sill,j,office,market,tag,band);
                    }
                    if(industrial || market || portal&&j==0)continue;
                    // One front and a return replace six faces per floor band.
                    float line=y+.18f;
                    Panel(o,f,center,line,radius+.166f,visible,.22f,band);
                    if(Fine){
                        var a=o+Local(f,center-visible*.5f,line+.109f,radius+.166f);
                        var b=a+Local(f,0,0,-.171f);
                        var step=Local(f,visible,0,0);
                        g.Quad(a,b,b+step,a+step,Ivory);
                    }
                }
                if(civic || !Fine || t.style.ground!=Facade.Auto || t.style.middle!=Facade.Auto || t.style.top!=Facade.Auto)continue;
                // Glazed stair at the public end of each wing.
                if(!main && f==0 && !industrial && !home && width>=7){
                    var c=o+Local(f,0,0,radius);
                    float bay=Min(3.87f,width*.32f);
                    float start=retail?pitch:0;
                    if(height>start)StairGlass(c,bay,start,height,pitch,band);
                }
                if(f==2||portal||home||industrial||span<7)continue;
                int columns=Min(9,CeilToInt(span/7.5f));
                for(int k=0;k<=columns;k++){
                    float u=(span-.43f)*(k/(float)columns-.5f);
                    Trim(o,f,u,height*.5f,radius+.13f,.27f,height,.35f,office?Steel:Ivory);
                }
            }
            if(t.style.roof!=RoofStyle.Auto)StyledRoof(t,x,z,width,depth,height,wall,band);
            else if(modular&&(home||t.kind==Kind.Shops)&&Tower(t,o,width,depth,floors,pitch,wall,band))return;
            else if(modular&&home&&!Catalog.Mixed(t)&&Min(width,depth)>4.5f&&
                    (floors<=2&&Pick(916,5)!=0||floors<=4&&Pick(817,4)==0))
                ResidentialRoof(x,z,width,depth,height,wall,band);
            else if(modular&&(home||t.kind==Kind.Shops))
                StreetRoof(t,o,width,depth,height,wall,band);
            else WingRoof(t,x,z,width,depth,height,t.wings.Custom?topWing:main,band);
        }
    }
}
