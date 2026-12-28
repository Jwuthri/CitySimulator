using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Detail for expanded sites. Positions are in the same lot coordinates as
    // the floor plans, so a rotation also rotates every landing and storefront.
    internal readonly partial struct Lot
    {
        void Elevation(Tile t,Vector3 o,int face,float radius,float left,float right,
                       float sill,int floor,bool office,bool shop,int tag,Color32 band)
        {
            float span=right-left;
            if(span<1.05f)return;
            float u=(left+right)*.5f;
            bool loading=t.kind==Kind.Industry;
            if(shop && span>=2.8f && face==0){
                StoreBays(o+Local(0,u,0,radius),span,loading,tag,band);
                return;
            }
            bool home=t.kind==Kind.Homes;
            bool balcony=home&&design!=1&&floor!=0&&face!=2&&span>4.8f;
            float h=loading?1.24f:shop?2.52f:office?2.51f:balcony?2.14f:1.81f;
            if(balcony)sill-=.365f;
            if(shop&&!loading)sill=.22f;
            float middle=sill+h*.5f;
            int n=Max(1,RoundToInt((span-.36f)/(balcony?3.67f:office?2.99f:2.67f)));
            float step=(span-.36f)/n;
            float w=step*(office||shop?.94f:home?.74f:.8f);
            if(!Fine){
                Window(o,face,u,middle,radius+.058f,span*.92f,h*.89f,Glass);
                if(balcony)Panel(o,face,u,sill+.25f,radius+.78f,span*.93f,.53f,Steel);
                return;
            }
            for(int i=0;i<n;i++){
                float center=u+step*(i-(n-1)*.5f);
                var tint=Pane(tag+i);
                if(office)tint=Color32.Lerp(tint,band,.48f);
                Window(o,face,center,middle,radius+.035f,w,h,tint);
                // Limit deep reveals to the lower street-facing windows.
                if(face==0&&floor==0&&!office&&!loading)
                    WindowReveal(o,face,center,sill,radius,w,h,tag+i);
                else if(face!=2 && (floor<3||balcony))
                    Panel(o,face,center,middle,radius+.065f,.067f,h,office?Steel:White);
                if(!balcony || (i+floor)%2!=0)continue;
                float length=Min(step*.93f,4.35f);
                float y=sill-.145f;
                // A slab, tinted balustrade and two returns. A single inset
                // planter or screen breaks up the vertical repetition.
                Trim(o,face,center,y,radius+.43f,length,.159f,.94f,White);
                var glass=income==1?Stone:C(0x6ca4ad);
                Window(o,face,center,y+.478f,radius+.89f,length,.75f,glass);
                Panel(o,face,center,y+.888f,radius+.91f,length,.091f,Ink);
                for(int side=-1;side<=1;side+=2)
                    Panel(o,face+side,-side*(radius+.46f),y+.478f,side*center+length*.5f,.86f,.75f,glass);
                if(floor<=3&&Pick(tag+i,5)<=t.quality){
                    Trim(o,face,center,y+.855f,radius+1.023f,1.13f,.245f,.28f,Deck);
                    Trim(o,face,center,y+1.041f,radius+1.025f,1.11f,.19f,.29f,Hedge);
                }
            }
            if(floor==0 && t.kind==Kind.School)
                Trim(o,face,u,sill+h+.17f,radius+.215f,span-.15f,.124f,.59f,band);
        }

        void StoreBays(Vector3 o,float span,bool loading,int tag,Color32 band)
        {
            int n=Clamp(RoundToInt(span/(loading?5.9f:6.48f)),1,6);
            float step=span/n;
            float w=step-.32f;
            if(!Fine){
                Panel(o,0,0,1.57f,.06f,span-.42f,2.72f,loading?MetalDoor:Glass);
                return;
            }
            for(int i=0;i<n;i++){
                float u=(i-(n-1)*.5f)*step;
                float x=o.x+u;
                if(loading){
                    Panel(o,0,u,1.79f,.046f,w,3.51f,Ink);
                    Panel(o,0,u,1.78f,.067f,w-.48f,3.35f,MetalDoor);
                    for(int j=1;j<=7;j++)Panel(o,0,u,.1f+j*.411f,.087f,w-.48f,.035f,Lead);
                    for(int j=-1;j<=1;j++)
                        Window(o,0,u+j*w*.225f,2.37f,.1f,w*.19f,.316f,Pane(tag+j));
                    Trim(o,0,u,3.65f,.33f,w,.19f,.73f,band);
                    for(int j=-1;j<=1;j+=2)
                        Trim(o,0,u+j*(w*.5f-.13f),.48f,.48f,.17f,.97f,.17f,Gold);
                    continue;
                }
                int style=Pick(tag+5*i,5);
                var canvas=style==0?Coral:style==1?Pine:style==2?Teal:style==3?Deck:band;
                float door=Min(w*.31f,1.37f);
                float panel=w-door-.2f;
                float center=u+door*.5f;
                Window(o,0,u,1.42f,.038f,w,2.641f,Pane(tag+i));
                Panel(o,0,u,2.145f,.096f,w,.075f,White);
                Panel(o,0,u-w*.5f+door,1.145f,.096f,.082f,2.11f,White);
                Panel(o,0,u-w*.5f+door-.164f,1.13f,.117f,.058f,.58f,Gold);
                Panel(o,0,center,.35f,.065f,panel,.42f,Ink);
                Panel(o,0,center,.76f,.065f,panel,.087f,Light);
                for(int item=0;item<6;item++){
                    float height=.24f+.088f*Pick(337+item+tag+i,5);
                    Panel(o,0,center+(item-2.5f)*panel*.16f,.81f+height*.5f,.087f,
                        panel*.125f,height,Accents[Pick(item+tag,8)]);
                }
                Awning(x,2.85f,o.z,w,canvas);
                B(x,2.907f,o.z-.128f,w,.578f,.29f,Ink);
                string name=style==0?"CAFE":style==1?"FLORA":style==2?"DELI":style==3?"BAKERY":"BOOKS";
                StoreSign(x,2.907f,o.z-.302f,name,.084f);
            }
        }
        static readonly Color32 MetalDoor=C(0xabb8bc);

        void StairGlass(Vector3 o,float w,float start,float height,float pitch,Color32 edge)
        {
            float h=height-start;
            B(o.x,start+h*.5f,o.z-.187f,w,h,.41f,Dark);
            for(float y=start;y<height-.5f;y+=pitch){
                Window(o,0,0,y+pitch*.51f,.41f,w-.22f,pitch-.23f,C(0x3f788b,150));
                Panel(o,0,0,y+pitch*.16f,.435f,w-.22f,.13f,Steel);
                if(Fine)Panel(o,0,0,y+pitch*.855f,.434f,w*.7f,.048f,Light);
            }
            for(int side=-1;side<=1;side+=2)
                Trim(o,0,side*(w*.5f-.055f),start+h*.5f,.33f,.19f,h,.49f,edge);
            if(Fine){
                Panel(o,0,0,start+h*.5f,.446f,.082f,h,Ivory);
                if(w>4)for(int j=-1;j<=1;j+=2)
                    Panel(o,0,w*.27f*j,start+h*.5f,.446f,.068f,h,Steel);
            }
            Trim(o,0,0,height+.144f,.36f,w+.27f,.25f,.87f,edge);
        }

        void Forecourt(Tile t,float entry,float front,float door,float opening,float width,float depth,Color32 band)
        {
            float street=-depth*.5f,court=front-street,mid=street+court*.5f;
            bool medical=t.kind==Kind.Clinic;
            bool service=t.kind==Kind.Industry;
            bool covered=t.layout!=0;
            float path=Min(door+.31f,medical?5.75f:3.79f);
            Top(entry,.058f,mid,path,court,medical?Lead:Concrete);
            if(Fine){
                for(int side=-1;side<=1;side+=2)
                    Top(entry+side*(path*.5f-.12f),.072f,mid,.113f,court,medical?White:Stone);
                if(medical && path>4 && court>=8){
                    for(int i=-3;i<=3;i++)Top(entry+i*.54f,.088f,street+2.24f,.27f,1.68f,White);
                }else{
                    int n=Min(14,FloorToInt(court/1.42f));
                    for(int i=1;i<n;i++)Top(entry,.069f,street+i*court/n,path-.48f,.065f,Paving);
                }
            }
            if(service)return;
            float gap=(opening-path)*.5f;
            if(gap>2.31f){
                int rows=Clamp(FloorToInt((court-.85f)/6.66f),1,Fine?7:4);
                float pitch=(court-1.55f)/rows;
                float bed=Min(gap-1.12f,4.17f);
                for(int side=-1;side<=1;side+=2){
                    float x=entry+side*(path+gap)*.5f;
                    if(CityKits.Active&&side<0&&gap>=10&&court>=4.5f&&t.kind==Kind.School&&t.build==0){
                        Top(x,.09f,street+2.1f,9.8f,3.35f,Lead);
                        ParkService(t.design==5?12:11,x,street+2.1f,90);
                        continue;
                    }
                    for(int i=0;i<rows;i++){
                        float z=street+.57f+pitch*(i+.5f);
                        float d=Min(5.5f,pitch*.85f);
                        float h=Min(5.4f+Pick(82+i,3),Min(gap*1.25f,(z-street)*2.27f));
                        Top(x,.061f,z,bed,d,Lawn);
                        if(Fine){
                            B(x,.167f,z,bed,.235f,d,Ivory);
                            Top(x,.299f,z,bed-.218f,d-.238f,Lawn);
                            if(i%2==0&&bed>2.5f&&d>3.25f)
                                Bench(V(x,.306f,z-d*.322f),0);
                        }
                        Tree(x,z,h,318+i+side*127,Fine?.297f:.061f);
                    }
                }
            }
            // A short arcade links the inpatient drop-off with the entrance.
            if(medical && court>11 && opening>10){
                float length=Min(9.3f,court-6);
                float z=front-3.1f-length*.5f;
                B(entry,3.23f,z,door+.22f,.224f,length,band);
                if(Fine){
                    for(int j=-1;j<=1;j+=2){
                        B(entry+j*door*.473f,1.626f,z-length*.463f,.21f,3.25f,.22f,Ink);
                        B(entry+j*door*.46f,3.105f,z,.074f,.06f,length-.226f,Light);
                    }
                    for(int i=0;i<5;i++)
                        Top(entry,3.366f,z+length*(i-2)*.19f,door-.4f,length*.153f,C(0x99c5cc));
                }
            }
            if(!Fine)return;
            if(covered && width>=32){
                for(int side=-1;side<=1;side+=2){
                    if(t.layout==1&&side>0)continue;
                    float x=side*(width*.5f-3.52f);
                    B(x,.256f,street+.774f,3.57f,.43f,.73f,Stone);
                    B(x,.57f,street+.774f,3.43f,.33f,.64f,Hedge);
                }
            }
            if(opening>9 && court>5){
                int lamps=Min(t.quality+1,Max(1,FloorToInt((court-1)/5)));
                for(int k=0;k<lamps;k++)
                    for(int side=-1;side<=1;side+=2)
                        GardenLamp(entry+side*(path*.5f+.49f),street+1.17f+k*5.2f);
            }
            if(t.kind==Kind.School&&opening>14 && court>=11){
                Flag(entry+opening*.364f,.06f,street+1.04f,band);
            }
        }

        void Portal(Tile t,float x,float front,float w,float height,Color32 band)
        {
            bool medical=t.kind==Kind.Clinic;
            float door=Min(w-.41f,2.96f);
            var o=V(x,0,front);
            bool shelter=medical&&w>4.6f;
            float awning=shelter?3.1f:2.08f;
            if(height>5.4f&&t.kind!=Kind.Industry){
                if(Fine)StairGlass(o,w,3.22f,height,3.22f,band);
                else Panel(o,0,0,(height+3.22f)*.5f,.42f,w,height-3.22f,Glass);
            }
            if(medical){
                var center=V(x,height-1.47f,front-.65f);
                B(x,center.y,center.z,2.52f,2.52f,.28f,Teal);
                Panel(center,0,0,0,.16f,1.83f,.55f,White);
                Panel(center,0,0,0,.17f,.55f,1.83f,White);
            }
            B(x,3.04f,front-awning*.5f,w+.63f,.304f,awning+.12f,medical?Red:band);
            if(!Fine){
                Panel(o,0,0,1.48f,.09f,w,2.84f,Glass);
                return;
            }
            Panel(o,0,0,1.48f,.015f,w,2.84f,Ink);
            Lobby(x,front,.068f,door,Steel);
            for(int side=-1;side<=1;side+=2){
                if(w-door>.81f)Window(o,0,side*(w+door)*.25f,1.44f,.051f,(w-door)*.5f-.23f,2.51f,Glass);
                float pos=side*(w*.5f-.11f);
                Trim(o,0,pos,1.48f,awning-.23f,.19f,2.96f,.25f,Stone);
                Trim(o,0,pos,2.24f,awning-.083f,.126f,.644f,.058f,Light);
            }
            if(t.quality>0){
                Top(x,3.21f,front-awning*.5f,w-.28f,awning-.3f,Glass);
                int panes=3+t.quality;
                for(int i=1;i<panes;i++)
                    Top(x,3.227f,front-awning*i/panes,w-.28f,.078f,Steel);
                for(int side=-1;side<=1;side+=2)
                    Trim(o,0,side*(w*.5f-.18f),2.862f,awning*.51f,.067f,.06f,awning-.33f,Light);
            }
            var fascia=V(x,3.043f,front-awning-.09f);
            Panel(fascia,0,0,0,.02f,w+.58f,.603f,medical?C(0xa92f31):Ink);
            string word=t.kind==Kind.Industry&&design>=4?(design==4?"PRESS":"TECH"):
                t.kind==Kind.Shops&&design>=4?(design==4?"MARKET":"TOWER"):
                medical&&design==4?"URGENT":medical?(t.design==1?"CLINIC":"HOSPITAL"):t.kind==Kind.School?
                (design==3?"CAMPUS":"SCHOOL"):t.kind==Kind.Industry?"DEPOT":Catalog.Mixed(t)?"ARCADE":
                t.kind==Kind.Shops?(design==3?"HOTEL":design==1?"MARKET":"PLAZA"):Pick(343,2)==1?"CEDARS":"LINDEN";
            StoreSign(x,fascia.y,fascia.z-.041f,word,.083f);
            Top(x,.064f,front-awning*.5f,w-.4f,awning,Concrete);
        }
    }
}
