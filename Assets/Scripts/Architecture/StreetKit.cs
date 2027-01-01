using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Architecture
    {
        // Geometry and shading switches do not enter the simulation or the save.
        public static bool StreetKit=true;
        public static bool CoastalLight=true;
        public static bool RegionalHome(Tile t,int world){
            int level=ModelLevel(t);
            return t.kind==Kind.Homes&&!Catalog.Mixed(t)&&!CustomModel(t)&&
                (world==1&&level==3||world==2&&level<=2||world==3&&level==3||world==4&&level<=2);
        }
        public static bool CanFinish(Tile t){
            if(!StreetKit||t.mapped||RegionalHome(t,Bay.World)||t.build!=0||Catalog.ForSale(t)||Catalog.Venue(t))return false;
            if(CustomModel(t))return !Outdoor(t);
            return Civic(t)||!Catalog.Mixed(t)&&(t.kind==Kind.Homes||t.kind==Kind.Shops||t.kind==Kind.Offices||t.kind==Kind.Industry);
        }

        internal static bool Civic(Tile t)=>t.kind==Kind.Clinic||t.kind==Kind.School;

        // Bits 1 and 3 match the return faces in Local. Keep the primary
        // address and entrance fixed when the second frontage is decorated.
        internal static int SideStreets(Tile[] map,int id,int yaw){
            if(map==null)return 0;
            var dir=Quaternion.Euler(0,yaw,0)*Vector3.right;
            int dx=RoundToInt(dir.x),dz=RoundToInt(dir.z),x=id%Grid.N,z=id/Grid.N;
            return (Grid.At(map,x+dx,z+dz)==Kind.Road?2:0)|(Grid.At(map,x-dx,z-dz)==Kind.Road?8:0);
        }

        // Two 3 m window bays per 6 m module. End piers absorb short residues.
        // Narrow returns get their own bay count. No extension of the legal plate.
        public static int Bays(float span){
            int modules=FloorToInt(span/6);
            float remainder=span-modules*6;
            return Max(1,modules*2+(remainder>=4.9f?2:remainder>=2.35f?1:0));
        }
    }

    internal readonly struct StreetPlate
    {
        internal readonly float width,depth,z,pitch;
        internal readonly int floors;
        internal StreetPlate(float width,float depth,float z,int floors,float pitch){
            this.width=width;this.depth=depth;this.z=z;this.floors=floors;this.pitch=pitch;
        }
    }

    internal readonly partial struct Lot
    {
        // The same envelope drives the floor survey, the street mesh and the
        // skyline. Finishes, damage, ownership and the camera never resize it.
        internal StreetPlate Plate(Tile t){
            bool homes=t.kind==Kind.Homes;
            var baseline=StandardPlate(homes);
            if(t.mapped||t.retainShell||t.district.historic||Architecture.CustomModel(t)||
               Catalog.Mixed(t)||t.design==3&&!homes)return baseline;
            int form=Pick(13741,5);
            float width,depth,front,height;
            if(homes){
                // Narrow, deep walk-ups and broad blocks with shallow plans.
                width=9.67f+.97f*form+Pick(13742,4)*.107f;
                depth=11.61f-.49f*form+Pick(13743,4)*.13f;
                front=-5.68f+Pick(13744,6)*.236f;
                height=2.89f+Pick(13745,5)*.086f;
            }else if(level<=2){
                width=8.44f+1.28f*form+Pick(13742,4)*.13f;
                depth=10.56f-.58f*form+Pick(13743,5)*.145f;
                front=-4.31f+Pick(13744,6)*.304f;
                height=(level==1?3.58f:3.49f)+Pick(13745,5)*(level==1?.279f:.131f);
            }else{
                width=9.94f+.966f*form+Pick(13742,3)*.092f;
                depth=11.95f-.668f*form+Pick(13743,4)*.147f;
                front=-5.99f+Pick(13744,6)*.244f;
                height=(level==3?3.02f:3.21f)+Pick(13745,5)*.117f;
            }
            if(Bay.World==0&&!t.protectedSite&&t.constructionEra!=0){
                // Older buildings have taller rooms. The survey and both
                // meshes still derive every sill and landing from this plate.
                height+=t.constructionEra==1?.12f+.07f*Pick(13746,4):t.constructionEra==3?-.08f:.04f;
            }
            // Reserve the rear clearance for ledges, balconies and corner arcs.
            front=Min(front,(homes?6.31f:7.18f)-depth);
            return new StreetPlate(width,depth,front+depth*.5f,baseline.floors,height);
        }

        StreetPlate StandardPlate(bool homes){
            if(homes){
                int floors=(level==3?3+Pick(17,2):level==4?5+Pick(17,3):9+Pick(17,5))+(design==3?2:0);
                return new StreetPlate(11.3f+Pick(18,3)*.54f,10.25f+Pick(19,3)*.58f,.45f,floors,2.9f);
            }
            if(level<=2)return new StreetPlate(10.7f+.8f*Pick(731,3),9.7f,1.5f,level,level==1?4.16f:3.625f);
            if(level==3)return new StreetPlate(12.43f,11,.86f,5+Pick(276,3),3.04f);
            return new StreetPlate(11.98f,11.54f,.38f,level==5?15+Pick(591,9):8+Pick(591,5),3.34f);
        }
        internal static readonly Color32[] Masonry={C(0xe1d5bf),C(0xab7058),C(0xbbb9aa),C(0xd6b88f),C(0x95897f),C(0xd6dbd6)};
        internal static readonly Color32[] Joinery={C(0x28534e),C(0x824a39),C(0x354252),C(0x746049),C(0x476873)};
        static readonly Color32[] RoofDecks={C(0x686969),C(0x8e8980),C(0x697d78)};
        static readonly Color32[] FasciaPaint={C(0x185556),C(0x903e34),C(0x2d425b),C(0x465939),C(0x704050),C(0x83512c)};
        string TradeName(Tile t)=>TradeName(t,seed);
        internal static string TradeName(Tile t,int addressSeed)=>t.kind switch{
            Kind.Clinic=>"CLINIC",Kind.School=>"SCHOOL",Kind.Police=>"POLICE",Kind.Waste=>"DEPOT",
            Kind.Industry=>"INDUSTRY",Kind.Offices=>"OFFICE",
            Kind.Shops when t.design==3=>"HOTEL",
            Kind.Shops or Kind.Homes when BuildingNames.Retail(t)=>BuildingNames.Sign(BuildingNames.Shop(t.brand==0?addressSeed:t.brand)),
            Kind.Parking=>"DEPOT",Kind.Fire=>"FIRE",Kind.Power=>"POWER",Kind.Water=>"WATER",
            _=>"OFFICE"
        };
        Color32 ShopPaint=>FasciaPaint[Pick(2853,FasciaPaint.Length)];
        void Fascia(Vector3 point,Vector3 normal,string word,float width,float height){
            var along=Vector3.Cross(normal,Vector3.up);
            float degrees=Atan2(-along.z,along.x)*Rad2Deg;
            g.Box(point,V(width,height,.14f),ShopPaint,degrees);
            g.Box(point+Vector3.up*(height*.47f),V(width+.03f,.033f,.18f),Stone,degrees);
            Lettering(point+normal*.075f,along,normal,word,Min((width-.16f)/(word.Length*4),height*.136f));
        }
        int Finish(Tile t,int shift,int mask,int salt,int count){
            int chosen=(t.finish>>shift)&mask;
            return chosen==0?Pick(salt,count):(chosen-1)%count;
        }
        Color32 Skin(Tile t)=>RenderWall(t.district.style,Masonry[Finish(t,0,7,811,Masonry.Length)],Pick(51,2));
        Color32 Frame(Tile t)=>Joinery[Finish(t,3,7,813,Joinery.Length)];
        int Crown(Tile t)=>Finish(t,6,3,814,RoofDecks.Length);

        internal void StreetBlock(Tile t,bool restaurant,int sides,int joins){
            bool home=t.kind==Kind.Homes;
            bool office=!home&&(Catalog.Office(t)||level>=4);
            var p=Plate(t);
            var wall=Skin(t);var frame=Frame(t);
            if(!home&&p.floors>=7)TowerColours(t,ref wall,ref frame);
            if(StreetCharacter.Local(t))StreetCharacter.Finish(t,g.origin,ref wall,ref frame);
            float front=p.z-p.depth*.5f,h=p.floors*p.pitch;
            Yard(Paving);
            Top(0,.045f,p.z,p.width+.57f,p.depth+.62f,C(0x817e73));
            var o=V(0,0,p.z);
            bool composed=CityElevation(t,p,home,office,restaurant);
            if(composed){
                // The entrance is built into the street-facing podium.
            }else if(Modules(t,0,p.z,p.width,p.depth,p.floors,p.pitch,true)){
                // Keep the path to the simulated street door in the same place.
                if(Fine){
                    Lobby(0,front-.24f,.07f,office?2.41f:1.79f,frame);
                    B(0,2.86f,front-.46f,3.06f,.14f,1.06f,frame);
                    if(!home&&!office)Fascia(V(0,3.25f,front-.54f),Vector3.back,restaurant?"CAFE":TradeName(t),3.16f,.56f);
                }
            }else{
                B(0,h*.5f,p.z,p.width,h,p.depth,wall);
                for(int f=0;f<4;f++){
                    float span=f%2==0?p.width:p.depth;
                    float r=(f%2==0?p.depth:p.width)*.5f;
                    var baseColor=office?Dark:home?Shade(wall,.73f):frame;
                    Panel(o,f,0,p.pitch*.5f,r+.015f,span,p.pitch,baseColor);
                    if(f!=0&&t.style.ground!=Facade.Auto)
                        StyledFloor(t.style.ground,o,f,r,-span*.5f,span*.5f,0,p.pitch,f*71,frame);
                    else if(f!=0)StreetBays(t,o,f,r,span,0,0,p.pitch,office,false,wall,frame,true);
                    else StreetEntry(front,span,p.pitch,home,office,restaurant,frame,t.style.ground,t.condition.closed>0);
                    if(Fine){
                        Trim(o,f,0,p.pitch-.065f,r+.085f,span+.16f,.18f,.23f,Shade(wall,.91f));
                        Panel(o,f,0,.20f,r+.04f,span,.28f,Dark);
                        if((sides&(1<<f))!=0){
                            // Turn the frontage onto the side street. The glazing
                            // continues past the pier without adding a second door.
                            float head=Min(p.pitch-.36f,2.82f);
                            Trim(o,f,0,head,r+.36f,span-.08f,.16f,.83f,frame);
                            for(int k=-1;k<=1;k+=2)
                                Trim(o,f,k*(span*.5f-.19f),head*.5f,r+.15f,.34f,head,.33f,Stone);
                            if(!home&&!office){
                                Panel(o,f,0,head-.14f,r+.78f,span-.12f,.23f,frame);
                                for(int k=-5;k<=5;k++)Panel(o,f,k*span*.09f,head-.14f,r+.788f,.096f,.23f,Ivory);
                            }
                        }
                    }
                    for(int j=1;j<p.floors;j++){
                        var finish=t.style.Floor(j,p.floors);
                        if(finish!=Facade.Auto)StyledFloor(finish,o,f,r,-span*.5f,span*.5f,j*p.pitch,p.pitch,j*31+f*71,frame);
                        else StreetBays(t,o,f,r,span,0,j,p.pitch,office,false,wall,frame,true);
                    }
                }
                if(t.style.roof!=RoofStyle.Auto)StyledRoof(t,o.x,o.z,p.width,p.depth,h,wall,frame);
                else if(!Tower(t,o,p.width,p.depth,p.floors,p.pitch,wall,frame))
                    StreetRoof(t,o,p.width,p.depth,h,wall,frame);
            }
            if(joins!=0||sides!=0&&StreetCharacter.Compact(t))StreetEnds(t,p,sides,joins,wall,frame);
            if(!Fine)return;
            if(!t.mapped){
                if(composed&&!home&&!office)AddressPlate(V(p.width*.5f-.19f,1.68f,front-.559f),Vector3.right,Vector3.back,0);
                else AddressPlate(V(0,2.56f,front-.385f),Vector3.right,Vector3.back,0);
            }
            // A public walk through the middle always reaches the same entrance.
            float walk=8+front;
            if(composed)Threshold(front,walk,office);
            else Top(0,.061f,front-walk*.5f,2.42f,walk,Stone);
            if(composed&&BuildingNames.Retail(t)&&!home&&!office&&t.condition.closed==0&&walk>3.52f){
                ShopApron(front,p.width,restaurant);
            }else if(walk>2.1f){
                int sign=Pick(831,2)==0?-1:1;
                float side=sign*(p.width*.5f-1.1f),z=front-walk*.60f;
                B(side,.31f,z,1.68f,.53f,.79f,Concrete);
                B(side,.583f,z,1.52f,.038f,.65f,C(0x544633));
                for(int j=0;j<5;j++)MappedArt.Tuft(g,V(side+(j-2)*.29f,.6f,z),.42f+.11f*Pick(j+821,3),(uint)Hash(seed,j+638),true);
                if(Pick(832,3)==0)GardenLamp(-side,z);
                else if(walk>2.8f)Bench(V(-side,.06f,z),0);
            }
        }
        void StreetEntry(float front,float width,float pitch,bool home,bool office,bool restaurant,Color32 frame,Facade ground,bool shut=false){
            if(!home&&!office&&ground==Facade.Auto&&Fine){
                RetailFront(front,width,pitch,restaurant?"CAFE":BuildingNames.TradeWord(seed),shut);
                return;
            }
            var o=V(0,0,front);
            float door=office?2.58f:1.96f,head=Min(pitch-.49f,2.66f);
            Panel(o,0,0,head*.5f,.056f,door+.42f,head,Dark);
            Window(o,0,0,head*.5f,.08f,door-.2f,head-.18f,Pane(904),true);
            for(int side=-1;side<=1;side+=2){
                float u=side*(width+door)*.25f,w=(width-door)*.5f-.77f;
                if(ground!=Facade.Auto){
                    StyledFloor(ground,o,0,0,u-w*.5f,u+w*.5f,0,pitch,906+side,frame);
                    continue;
                }
                float sill=home?.66f:.32f;
                Window(o,0,u,(sill+head)*.5f,.048f,w,head-sill,Pane(906+side));
                if(!Fine)continue;
                for(int b=-1;b<=1;b++)Panel(o,0,u+b*w*.305f,(sill+head)*.5f,.074f,.073f,head-sill,Ink);
                Trim(o,0,side*(door*.5f+.11f),head*.5f,.22f,.25f,head,.46f,Stone);
                Trim(o,0,side*(width*.5f-.18f),pitch*.5f,.105f,.35f,pitch,.25f,Stone);
            }
            if(!Fine)return;
            Panel(o,0,0,head*.5f,.1f,.085f,head-.11f,Steel);
            Trim(o,0,0,head+.06f,.52f,door+.79f,.14f,1.06f,frame);
            Panel(o,0,0,head-.045f,1.024f,door*.76f,.045f,Light);
            if(!office&&!home){
                B(0,head+.45f,front-.16f,4.24f,.61f,.32f,frame);
                string trade=restaurant?"CAFE":BuildingNames.TradeWord(seed);
                ShopTitle(V(0,head+.45f,front-.34f),trade,3.81f,.417f,Light,true);
            }
        }

        void StreetBays(Tile t,Vector3 o,int face,float r,float span,float center,int floor,float pitch,
                        bool office,bool industrial,Color32 wall,Color32 frame,bool balcony){
            float width=span-.28f;
            if(width<.48f)return;
            float bottom=floor*pitch;
            bool market=floor==0&&(t.kind==Kind.Shops||Catalog.Mixed(t))&&!office;
            float sill=industrial?pitch*.55f:office||market?.38f:.74f;
            float glass=industrial?pitch*.3f:pitch-sill-(office?.41f:.49f);
            int salt=face*53+floor*137;
            if(!Fine){
                int groups=office?1:Clamp(RoundToInt(width/3.4f),1,4);
                float bay=width/groups;
                for(int i=0;i<groups;i++)
                    Panel(o,face,center+(i-(groups-1)*.5f)*bay,bottom+sill+glass*.5f,r+.044f,
                        bay*(office?.94f:.65f),glass*.92f,Pane(salt+47+i));
                return;
            }
            int count=Architecture.Bays(width);
            float step=Min(3.47f,width/count);
            bool lodge=balcony&&t.kind==Kind.Homes&&floor>0&&width>4.8f&&(face==0||face==2&&Pick(848,2)==1);
            int side=Pick(843,2)==0?0:count-1;
            for(int k=0;k<count;k++){
                int tag=salt+k+801;
                float u=center+(k-(count-1)*.5f)*step;
                bool terrace=lodge&&(k==side||count>=4&&k==count-1-side&&floor%3!=1);
                float w=step*(office||market?.922f:industrial?.8f:terrace?.72f:.59f);
                float low=bottom+(terrace?.22f:sill);
                float high=bottom+sill+glass;
                Window(o,face,u,(high+low)*.5f,r+.042f,w,high-low,Pane(tag));
                bool near=face==0||floor<3;
                if(!near)continue;
                Panel(o,face,u,(low+high)*.5f,r+.068f,.064f,high-low,frame);
                if(!office&&face==0){
                    // Two deep jambs, a shadow line and a projecting stone sill.
                    var up=Vector3.up*(high-low);
                    var outwards=Local(face,0,0,.15f);
                    var left=o+Local(face,u-w*.5f,low,r+.04f);
                    var right=left+Local(face,w,0,0);
                    g.Quad(left+outwards,left+up+outwards,left+up,left,Shade(wall,.73f));
                    g.Quad(right,right+up,right+up+outwards,right+outwards,Shade(wall,.67f));
                    Panel(o,face,u,high-.058f,r+.06f,w,.108f,Dark);
                    Panel(o,face,u,low-.043f,r+.195f,w+.15f,.102f,Stone);
                    g.Quad(left,right,right+outwards,left+outwards,Stone);
                }
                if(terrace){
                    float run=Min(2.6f,step-.08f);
                    Trim(o,face,u,bottom+.08f,r+.49f,run,.16f,1.02f,Shade(wall,.92f));
                    Panel(o,face,u,bottom+1.13f,r+1,run,.065f,frame);
                    Panel(o,face,u,bottom+.34f,r+1,run,.35f,frame);
                    for(int j=-3;j<=3;j++)Panel(o,face,u+j*(run-.08f)/6,bottom+.8f,r+1,.045f,.65f,frame);
                    for(int j=-1;j<=1;j+=2){
                        var v=o+Local(face,u+j*run*.49f,bottom+1.13f,r+.53f);
                        Trim(v,face,0,0,0,.051f,.064f,.94f,frame);
                    }
                    if(Pick(tag+813,3)==1){
                        Trim(o,face,u,bottom+.52f,r+.91f,.98f,.24f,.24f,Deck);
                        Trim(o,face,u,bottom+.69f,r+.91f,1.03f,.19f,.25f,Hedge);
                    }
                }
            }
            if(office||floor==1)Panel(o,face,center,bottom+.105f,r+.087f,width,.16f,frame);
        }

        void StreetRoof(Tile t,Vector3 o,float w,float d,float top,Color32 wall,Color32 frame){
            int style=Crown(t);
            float x=o.x,z=o.z;
            bool lowRise=top<=10.6f&&AutomaticLowRise(t);
            var deck=lowRise?Ballast(RoofDecks[style]):RoofDecks[style];
            Top(x,top+.021f,z,w,d,deck);
            if(Min(w,d)<2.2f)return;
            float lip=style==2?.62f:.39f;
            var trim=style==1?Shade(wall,.81f):frame;
            for(int f=0;f<4;f++){
                float span=f%2==0?w:d,edge=(f%2==0?d:w)*.5f;
                if(Fine&&lowRise){
                    Trim(o,f,0,top+lip*.5f,edge-.086f,span,lip,.21f,wall);
                    Trim(o,f,0,top+lip,edge-.09f,span,.092f,.288f,Stone);
                    Panel(o,f,0,top+lip-.132f,edge+.026f,span,.061f,trim);
                }else if(Fine)Trim(o,f,0,top+lip*.5f,edge-.041f,span,lip,.18f,trim);
                else Panel(o,f,0,top+lip*.5f,edge+.032f,span,lip,trim);
            }
            if(w<5||d<4)return;
            float sign=Pick(856,2)*2-1,core=Min(w*.34f,5.8f);
            float thick=Min(d*.32f,4.3f);
            float cx=x+w*.20f*sign,cz=z+d*.13f;
            float rise=style==2?2.18f:style==1?1.19f:1.74f;
            B(cx,top+rise*.5f,cz,core,rise,thick,Shade(wall,.91f));
            B(cx,top+rise,cz,core+.18f,.16f,thick+.18f,trim);
            if(lowRise&&Fine){
                B(cx,top+.126f,cz,core+.23f,.23f,thick+.2f,Lead);
                Top(cx,top+rise+.085f,cz,core-.12f,thick-.12f,deck);
                for(int side=-1;side<=1;side+=2){
                    float face=cz+side*thick*.5f;
                    B(cx,top+rise-.52f,face,core*.72f,.52f,.048f,Ink);
                    for(int j=0;j<4;j++)B(cx,top+rise-.71f+j*.126f,face+side*.039f,core*.72f,.055f,.079f,Steel);
                }
            }
            if(!Fine||w<8||d<6)return;
            if(w>=10&&d>=10)RoofServices(x-w*.26f*sign,top+.04f,z+d*.14f,style);
            else Plant(x-w*.26f*sign,top+.04f,z+d*.14f);
            if(Bay.World!=1&&t.style.Key==0&&!t.style.plain&&d>=10&&w>=9&&Pick(871,3)==0){
                // Paired sawtooth rooflights clear of the service core.
                float front=z-d*.39f;
                for(int j=0;j<2;j++){
                    float low=front+j*d*.117f,high=low+d*.103f;
                    var span=Vector3.right*w*.64f;
                    var a=V(x-w*.32f,top+.09f,low);var b=V(a.x,top+.79f,high);
                    g.Quad(a,b,b+span,a+span,C(0x678393,20));
                    B(x,top+.42f,high,w*.64f,.78f,.096f,trim);
                    for(int k=0;k<=4;k++)g.Beam(a+span*(k*.25f),b+span*(k*.25f),.061f,frame);
                    g.Tri(a,V(a.x,a.y,high),b,trim);
                    g.Tri(a+span,b+span,V(a.x,a.y,high)+span,trim);
                }
            }else if(style==2)Top(x,top+.04f,z-d*.28f,w*.77f,d*.24f,Pine);
            else if(style==0)Solar(x,top+.1f,z-d*.26f,1);
            else for(int j=-1;j<2;j++)Top(x+j*w*.21f,top+.04f,z-d*.27f,w*.16f,d*.14f,Lead);
        }
    }
}
