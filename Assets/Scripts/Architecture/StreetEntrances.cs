using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Split the opening reserved in the facade into the actual door,
        // sidelights and reveal. Fit to the width of the chosen wing.
        void FrontDoor(Tile t,Rect entry,float pitch,Color32 frame){
            float x=entry.center.x,z=entry.yMin;
            float width=Min(4.3f,entry.width*.7f);
            var o=V(x,0,z);
            bool shop=Catalog.Mixed(t)||t.kind==Kind.Shops&&!Catalog.Office(t);
            bool house=t.kind==Kind.Homes&&!shop;
            bool factory=t.kind==Kind.Industry;
            var wall=Skin(t);
            float height=Min(pitch-.52f,house?2.47f:factory?3.76f:2.68f);
            float door=Min(width*.8f,house?1.22f:2.08f);
            B(x,.115f,z-.27f,width+.13f,.18f,.55f,Stone);
            B(x,height*.5f,z-.084f,width,height,.16f,Ink);
            if(factory){
                Panel(o,0,0,height*.5f,.17f,width-.18f,height-.15f,Steel);
                if(Fine)for(float y=.18f;y<height;y+=.35f)Panel(o,0,0,y,.18f,width-.23f,.05f,Lead);
                Trim(o,0,0,height+.12f,.43f,width+.23f,.16f,.91f,Gold);
                return;
            }
            if(house){
                Panel(o,0,0,1.16f,.17f,door,2.08f,frame);
                Window(o,0,0,1.68f,.182f,door*.73f,.85f,Pane(332),true);
                if(Fine){
                    Panel(o,0,0,.71f,.18f,door*.72f,.71f,Shade(frame,.78f));
                    Trim(o,0,door*.37f,1.07f,.208f,.069f,.32f,.065f,Gold);
                }
            }else{
                Window(o,0,0,height*.5f,.18f,door,height-.19f,Pane(356),true);
                Panel(o,0,0,height*.5f,.2f,.09f,height,frame);
                if(Fine)for(int j=-1;j<=1;j+=2)Trim(o,0,j*.12f,1.01f,.245f,.053f,.60f,.11f,Steel);
            }
            for(int j=-1;j<=1;j+=2){
                float side=(width-door)*.5f-.24f;
                if(side>.09f)Window(o,0,j*(door+width)*.25f,height*.5f,.17f,side,height-.33f,Pane(336+j));
                Trim(o,0,j*(width*.5f+.035f),height*.5f,.17f,.18f,height,.43f,house?Stone:frame);
                if(Fine&&side>.57f){
                    Panel(o,0,j*(width+door)*.25f,height*.78f,.19f,side,.066f,Ink);
                    Panel(o,0,j*(width+door)*.25f,.35f,.19f,side,.14f,frame);
                }
            }
            float brim=Min(entry.width-.08f,width+.66f);
            if(shop){
                // Each retail unit gets a continuous fascia. The canopy
                // clears the aisle and stops short of the next wing.
                var canvas=ShopPaint;
                float w=entry.width-.08f;
                Trim(o,0,0,pitch-.33f,.20f,w,.64f,.47f,canvas);
                if(Fine&&w>3.1f){
                    string title=TradeName(t);
                    ShopTitle(V(x,pitch-.33f,z-.457f),title,w-.38f,.403f,Light,true);
                    Trim(o,0,0,pitch-.064f,.277f,w,.058f,.463f,Shade(canvas,.74f));
                    Trim(o,0,0,pitch-.603f,.264f,w,.036f,.442f,C(0xcaaf79));
                    float side=(width-door)*.5f-.24f;
                    if(side>.774f&&t.condition.closed==0)for(int j=-1;j<=1;j+=2)
                        DisplayStock(x+j*(width+door)*.25f,z-.307f,.46f,side-.043f,title,j);
                }
                if(Pick(268,3)==0){
                    Trim(o,0,0,pitch-.75f,.53f,w,.14f,.99f,Ink);
                    if(Fine)Panel(o,0,0,pitch-.78f,1.04f,w-.13f,.049f,Light);
                }else{
                    int n=Fine?Max(3,RoundToInt(w/.44f)):1;
                    for(int k=0;k<n;k++){
                        float l=-w*.5f+k*w/n;
                        var a=V(x+l,pitch-1.03f,z-.99f);var b=V(x+l,pitch-.65f,z-.11f);
                        var run=Vector3.right*(w/n);
                        var tint=k%2==0?canvas:Ivory;
                        g.Quad(a,b,b+run,a+run,tint);
                        Panel(o,0,l+w/(2*n),pitch-1.11f,.99f,w/n,.16f,tint);
                    }
                }
            }else{
                var canopy=house&&Pick(414,3)==1?Deck:frame;
                Trim(o,0,0,height+.09f,.51f,brim,.17f,.98f,canopy);
                if(Fine){
                    Panel(o,0,0,height+.04f,1.01f,brim-.14f,.042f,Light);
                    if(house&&entry.width>width+1.45f){
                        Trim(o,0,-width*.5f-.39f,1.51f,.11f,.42f,.66f,.23f,Shade(wall,.6f));
                        for(int i=0;i<3;i++)Panel(o,0,-width*.5f-.39f,1.34f+i*.17f,.234f,.27f,.048f,Gold);
                    }
                }
            }
        }

        // Low-rise generic homes share the interior survey's walls, doorway
        // and driveway. Regional street walls keep their own model dispatch.
        // The rear strip stops before the hedge and remains clear of
        // the driveway, front door, rear access easements and corner tree.
        void BackGarden(Rect body,Tile t){
            if(HomeFronts.Rear(t)||t.mapped||t.style.plain||Bay.World==1)return;
            float room=6.81f-body.yMax;
            if(room<1.26f)return;
            float x=-2.61f,z=6.77f-room*.5f;
            int garden=Pick(3073,4);
            if(garden==0&&room>2.4f){
                float depth=Min(3.6f,room-.3f);
                Top(x,.082f,z,5.38f,depth,Ivory);
                Top(x,.096f,z,4.96f,depth-.41f,C(0x5399a7));
                Top(x,.102f,z,4.64f,depth-.74f,C(0x347888));
                for(int side=-1;side<=1;side+=2){
                    g.Cylinder(V(x+2.41f,.106f,z+side*.24f),.037f,.56f,Steel,6);
                    B(x+2.23f,.65f,z+side*.24f,.41f,.055f,.056f,Steel);
                }
            }else if(garden==1&&room>1.9f){
                var timber=C(0x966345);
                B(x,1.01f,z,2.38f,1.93f,1.56f,timber);
                B(x,2.04f,z,2.63f,.16f,1.79f,Lead);
                B(x+1.21f,.93f,z,.058f,1.74f,.92f,Deck);
                for(int i=-3;i<=3;i++)B(x+i*.29f,1,z-.799f,.028f,1.84f,.042f,Deck);
                B(x+1.26f,.94f,z+.28f,.062f,.05f,.17f,Gold);
            }else if(garden==2&&room>2.38f){
                Top(x,.077f,z,4.63f,Min(2.1f,room-.1f),Deck);
                B(x,.43f,z,.15f,.71f,.15f,Steel);
                B(x,.804f,z,1.49f,.094f,.84f,Ivory);
                if(room>2.8f&&Pick(8106,2)==0){
                    // Slatted shade entirely inside the surveyed rear strip.
                    var wood=Shade(Deck,1.21f);
                    for(int i=-1;i<=1;i+=2){
                        for(int j=-1;j<=1;j+=2)
                            B(x+i*2.05f,1.32f,z+j*1.07f,.094f,2.52f,.094f,wood);
                        B(x,2.54f,z+1.07f*i,4.36f,.16f,.115f,wood);
                    }
                    for(int i=-5;i<=5;i++)B(x+i*.406f,2.66f,z,.235f,.073f,2.42f,wood);
                }
                for(int s=-1;s<=1;s+=2)Bench(V(x+s*1.38f,.08f,z),s);
            }else{
                for(int i=0;i<3;i++){
                    float bx=x+(i-1)*1.58f;
                    B(bx,.19f,z,1.39f,.31f,.93f,Deck);
                    B(bx,.35f,z,1.25f,.05f,.79f,C(0x583d30));
                    for(int k=-1;k<=1;k++)g.Blob(V(bx+.37f*k,.46f,z),V(.2f,.18f,.3f),
                        i==1?Hedge:Pine,(uint)Hash(seed,3300+i*3+k));
                }
            }
        }

        internal void GardenHouse(Tile t){
            var plate=FloorPlan.CompactPlate(t,seed);
            var body=plate.body;
            float x=body.center.x,z=body.center.y,w=body.width,d=body.height;
            var wall=Skin(t);var trim=Frame(t);
            Yard(C(0x88a263));
            Path(x,(body.yMin-8)*.5f,1.57f,body.yMin+8);
            if(!HomeFronts.Rear(t))Path(5.86f,-4.8f,3.06f,6.4f);
            Top(x,.046f,z,w+.67f,d+.63f,C(0x7b7961));
            // The caller already applies the lot's vertical growth scale.
            const float pitch=3.04f;
            float front=body.yMin;
            bool crafted=Dwelling(t,body,level,pitch,front+8,Min(8-Abs(x)-w*.5f,8-body.yMax));
            if(!crafted){
                if(StreetCharacter.Local(t))StreetCharacter.Finish(t,g.origin,ref wall,ref trim);
                Wing(t,x,z,w,d,level,pitch,wall,trim,true,0,w,Min(4.3f,w*.7f));
                if(KitName(t,level)==null||Min(w,d)<4.3f)FrontDoor(t,body,pitch,trim);
                B(x,.14f,front-.65f,2.57f,.24f,1.25f,Stone);
            }
            Tree(-5.88f,-5.76f,4.62f+Pick(7,3),17);
            if(Pick(8,4)>0)Tree(6.26f,6.02f,4.71f+Pick(79,3),98);
            if(!Fine)return;
            BackGarden(body,t);
            var o=V(x,0,z);
            for(int j=-1;j<=1;j+=2){
                float u=j*(w-1.35f)*.5f;
                if(crafted)continue;
                if(Pick(451,2)==0)Planter(x+u,.055f,front-.7f,1.23f,.66f);
                Trim(o,0,j*(w*.5f-.18f),level*pitch*.5f,d*.5f+.088f,.1f,level*pitch,.13f,Lead);
            }
            MappedArt.HedgeRow(g,V(-7.29f,.025f,.11f),.64f,.85f,14.2f,(uint)Hash(seed,103));
            MappedArt.HedgeRow(g,V(-1,.025f,7.34f),13.22f,.82f,.71f,(uint)Hash(seed,104));
            int fence=Pick(943,3);
            FrontFence(-4.6f,5.9f,fence,trim,101);
            FrontFence(2.39f,3.49f,fence,trim,102);
            if(!HomeFronts.Rear(t)&&HasDrivewayCar(level,seed))StreetVehicles.Parked(g,V(5.87f,.062f,-5.64f),-1,Accents[Pick(92,Accents.Length)]);
        }

        void FrontFence(float x,float span,int type,Color32 trim,int salt){
            const float z=-7.38f;
            if(type==0){
                MappedArt.HedgeRow(g,V(x,.025f,z),span,.73f,.65f,(uint)Hash(seed,salt));
                return;
            }
            if(g.Prop(type==1?"fence/NewWood":"fence/Stone",V(x,.045f,z),90,.17f,.91f,span))return;
            bool timber=type==1;
            int bays=CeilToInt(span/2);
            for(int i=0;i<=bays;i++){
                float cx=x+(span-.18f)*(i/(float)bays-.5f);
                B(cx,.48f,z,.17f,.94f,.17f,timber?trim:Stone);
                B(cx,.97f,z,.215f,.079f,.215f,Ivory);
            }
            if(timber){
                for(int i=0;i<4;i++)B(x,.22f+i*.177f,z,span-.15f,.129f,.077f,Deck);
            }else{
                B(x,.205f,z,span,.34f,.16f,Stone);
                B(x,.86f,z,span-.15f,.059f,.065f,trim);
                int bars=RoundToInt(span/.27f);
                for(int j=1;j<bars;j++)
                    B(x+span*(j/(float)bars-.5f),.61f,z,.032f,.49f,.032f,trim);
            }
        }

        void ResidentialRoof(float x,float z,float w,float d,float top,Color32 wall,Color32 trim){
            float rise=Min(Min(w,d)*.26f,2.85f);
            var tile=Pick(315,3)==0?C(0x904f3c):Pick(933,2)==0?C(0x514e49):C(0x53616b);
            bool hip=Pick(24,3)==0;
            if(hip)Hip(x,top,z,w-.28f,d-.28f,rise,tile);
            else{
                bool across=Pick(25,2)==0;
                Gable(x,top,z,w-.22f,d-.22f,rise,tile,wall,across);
                if(Fine&&across&&w>=8&&d>=7&&Pick(266,3)!=0)Dormer(x,top,z-d*.5f,tile);
                if(Fine&&!across){
                    var o=V(x,top,z);
                    Panel(o,0,0,rise*.31f,d*.5f+.031f,w*.14f,rise*.27f,trim);
                    for(int i=0;i<4;i++)Panel(o,0,0,rise*(.21f+i*.064f),d*.5f+.044f,w*.13f,.051f,Stone);
                }
            }
            if(Fine&&w>=6&&d>=5){
                // Downspout elbows turn back from the projecting eaves.
                bool across=hip||Pick(25,2)==0;
                for(int j=-1;j<=1;j+=2){
                    float u=x+j*(w*.5f+(across?-.2f:.09f));
                    float v=z+j*(d*.5f+(across?.09f:-.2f));
                    var elbow=V(u,top-.42f,v);
                    g.Beam(V(u,.19f,v),elbow,.099f,Lead);
                    g.Beam(elbow,elbow+V(across?0:j*.124f,.26f,across?j*.124f:0),.099f,Lead);
                    for(float k=.61f;k<top-.48f;k+=2.65f)B(u,k,v,.136f,.062f,.136f,Steel);
                }
            }
            if(w>=6&&Pick(54,4)!=0){
                B(x+w*.26f,top+rise*.71f,z+d*.11f,.62f,rise+.85f,.72f,wall);
                float h=top+rise*1.21f+.44f;
                B(x+w*.26f,h,z+d*.11f,.82f,.16f,.91f,Dark);
                if(Fine){
                    B(x+w*.26f,h-.2f,z+d*.11f,.718f,.11f,.814f,Stone);
                    for(int j=-1;j<=1;j+=2){
                        var basePoint=V(x+w*.26f,h+.08f,z+d*.11f+j*.19f);
                        g.Cylinder(basePoint,.14f,.244f,C(0x996048),8,.12f);
                        g.Cylinder(basePoint+Vector3.up*.24f,.146f,.063f,Lead,8);
                    }
                }
            }
        }
    }
}
