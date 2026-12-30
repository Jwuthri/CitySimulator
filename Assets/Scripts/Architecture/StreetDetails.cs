using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    // Street-facing details share the district material, including the
    // independent emissive masks for glazing, fixtures and signage.
    internal readonly partial struct Lot
    {
        // Splayed jambs and a shaded lintel inset the glass behind the
        // stone surround. Only the front surfaces of the frame are needed.
        void WindowReveal(Vector3 o,int face,float u,float sill,float r,float w,float h,int tag)
        {
            float mid=sill+h*.5f;
            float top=sill+h;
            float inner=r+.03f,outer=r+.143f;
            var shade=Shade(Stone,.76f);
            for(int side=-1;side<=1;side+=2)
            {
                float edge=u+side*w*.5f;
                var a=o+Local(face,edge,sill,inner);
                var b=o+Local(face,edge+.025f*side,sill,outer);
                var up=Vector3.up*h;
                if(side==1)g.Quad(a,a+up,b+up,b,shade);
                else g.Quad(b,b+up,a+up,a,shade);
                Panel(o,face,edge+side*.064f,mid,outer,.087f,h+.15f,Ivory);
            }
            var left=o+Local(face,u-w*.5f,top,inner);
            var right=o+Local(face,u+w*.5f,top,inner);
            var outwards=Local(face,0,0,outer-inner);
            g.Quad(left,left+outwards,right+outwards,right,shade);
            Panel(o,face,u,top+.047f,outer,w+.23f,.1f,Ivory);
            if(g.urbanSurfaces){
                // Projecting stone sill with a drip edge and shadow below.
                Trim(o,face,u,sill-.047f,r+.111f,w+.24f,.095f,.247f,Stone);
                Panel(o,face,u,sill-.13f,r+.011f,w+.19f,.075f,Shade(Stone,.56f));
                Trim(o,face,u,top+.115f,r+.105f,w+.31f,.054f,.222f,Stone);
            }else Panel(o,face,u,sill-.041f,outer,w+.24f,.09f,Stone);
            Panel(o,face,u,mid,r+.075f,.075f,h,Ivory);
            Panel(o,face,u,top-.42f,r+.078f,w,.057f,White);
            // Keep a consistent joinery pattern across a whole frontage.
            int framing=Pick(6103,6);
            if(sill>3&&w>1.1f&&h>1.3f){
                if(framing==1||framing==3)
                    Panel(o,face,u,mid-.26f,r+.081f,w,.051f,framing==1?Lead:Ivory);
                if(framing==2)
                    Trim(o,face,u,top+.16f,r+.166f,w+.23f,.09f,.34f,Lead);
                if(framing==4&&Pick(4191+tag,3)==0){
                    Trim(o,face,u,sill+.04f,r+.211f,w*.76f,.21f,.26f,C(0x95563c));
                    Trim(o,face,u,sill+.19f,r+.22f,w*.79f,.14f,.285f,Hedge);
                }
            }
            int blind=Pick(621+tag,6);
            if(blind<3)
            {
                float drop=.18f+.22f*blind;
                Panel(o,face,u,top-drop*.5f,r+.049f,w-.035f,drop,blind==0?Steel:Stone);
                Panel(o,face,u,top-drop,r+.061f,w-.035f,.05f,Lead);
            }
        }

        void Porch(float x,float front,float height,float width,bool terrace)
        {
            var o=V(x,0,front);
            Panel(o,0,0,2.12f,.11f,.052f,.54f,Ivory);
            Panel(o,0,0,2.12f,.11f,.74f,.048f,Ivory);
            Panel(o,0,0,1.46f,.096f,.38f,.076f,Gold);
            B(x+.41f,1.55f,front-.121f,.078f,.134f,.094f,Gold);
            Top(x,.551f,front-.52f,1.05f,.57f,Deck);
            for(int side=-1;side<=1;side+=2)
            {
                Panel(o,0,side*.185f,1.05f,.089f,.31f,.5f,Shade(accent,.72f));
                Panel(o,0,side*.185f,1.05f,.104f,.25f,.44f,accent);
                B(x+side*1.14f,.76f,front-1.32f,.32f,.46f,.32f,Stone);
                B(x+side*1.14f,2.74f,front-1.32f,.31f,.16f,.31f,Ivory);
                // Garden gate piers and stone caps.
                B(x+side*1.03f,.55f,-7.35f,.37f,1.1f,.88f,Stone);
                B(x+side*1.03f,1.12f,-7.35f,.45f,.11f,.99f,Ivory);
                if(!terrace)
                    B(x+side*(width*.5f-.13f),height*.5f,front-.083f,.107f,height,.12f,Lead);
            }
            B(x+1.03f,1.33f,-7.55f,.39f,.31f,.45f,accent);
            B(x+1.03f,1.5f,-7.55f,.46f,.063f,.57f,Ink);
            Panel(V(x+1.03f,0,-7.55f),0,0,1.39f,.239f,.29f,.045f,Dark);
            // Box of seasonal flowers outside the left-hand window.
            float box=x-width*.305f;
            B(box,1.03f,front-.28f,1.61f,.29f,.38f,Deck);
            B(box,1.21f,front-.28f,1.51f,.18f,.36f,Pine);
            for(int i=-3;i<=3;i++)
            {
                float y=1.33f+.034f*Pick(566+i,4);
                Panel(V(box,0,front),0,i*.208f,y,.471f,.135f,.153f,i%2==0?Gold:Coral);
            }
        }

        void Dormer(float x,float y,float front,Color32 tile)
        {
            var o=V(x,y,front+.78f);
            B(x,y+.92f,front+1.87f,2.18f,1.44f,2.23f,plaster);
            Panel(o,0,0,1.09f,.06f,1.64f,.84f,Ink);
            for(int s=-1;s<=1;s+=2)
                Window(o,0,s*.393f,1.09f,.093f,.72f,.71f,Pane(26+s));
            B(x,y+.64f,front+.72f,1.93f,.11f,.37f,Ivory);
            B(x,y+1.62f,front+2.27f,2.48f,.13f,3.39f,Shade(tile,.74f));
            B(x,y+1.72f,front+2.27f,2.54f,.11f,3.45f,tile);
        }

        void BalconyRail(Vector3 o,int face,float u,float y,float r,float width,Color32 rail,int floor)
        {
            bool street=face==0 && floor<5;
            int bays=width>7?7:3;
            if(street && g.urbanSurfaces){
                // Open steel balustrades expose the windows behind the rail.
                int rails=Mathf.CeilToInt(width/.145f);
                for(int j=0;j<=rails;j++){
                    float center=u+(width-.06f)*(j/(float)rails-.5f);
                    Panel(o,face,center,y+.507f,r+.988f,.026f,.793f,Ink);
                    Panel(o,face+2,-center,y+.507f,-r-.988f,.026f,.793f,Ink);
                }
            }else{
                Panel(o,face,u,y+.49f,r+.988f,width,.79f,rail);
                Panel(o,face+2,-u,y+.49f,-r-.975f,width,.79f,Shade(rail,.82f));
            }
            if(!street)return;
            for(int j=0;j<=bays;j++)
                Panel(o,face,u+(width-.08f)*(j/(float)bays-.5f),y+.49f,r+1.004f,.055f,.81f,Ink);
            Panel(o,face,u,y+.181f,r+1.003f,width,.046f,Steel);
            int choice=Pick(680+floor,4);
            if(choice==0 || choice==2)
            {
                float sx=u+width*.27f;
                Trim(o,face,sx,y+.74f,r+1.16f,1.23f,.27f,.33f,Deck);
                Trim(o,face,sx,y+.93f,r+1.16f,1.18f,.19f,.35f,Hedge);
                for(int j=-2;j<=2;j++)
                    Panel(o,face,sx+.236f*j,y+1.033f+.03f*(j%2),r+1.346f,.18f,.112f,choice==0?Gold:Coral);
            }
            else if(floor<=2)
            {
                float sx=u+width*.33f;
                Trim(o,face,sx,y+.35f,r+.48f,.44f,.52f,.44f,Stone);
                g.Blob(o+Local(face,sx,y+.92f,r+.49f),V(.37f,.59f,.37f),Hedge,(uint)seed);
            }
        }

        void Lobby(float x,float front,float floor,float width,Color32 frame)
        {
            var o=V(x,floor,front);
            float w=width*.5f;
            float height=floor>.2f ? 2.43f : 2.74f;
            if(g.urbanSurfaces)frame=C(0x413e39);
            Panel(o,0,0,height*.5f,.04f,width,height,Dark);
            for(int side=-1;side<=1;side+=2)
            {
                float u=side*w*.5f;
                Panel(o,0,u,1.23f,.065f,w-.15f,1.95f,g.urbanSurfaces?C(0x416577,65):C(0x416577,118));
                if(g.urbanSurfaces)g.Glazing(8);
                Panel(o,0,u,(height+2.28f)*.5f,.07f,w-.15f,height-2.36f,C(0xffebb9,172));
                Panel(o,0,u,.96f,.08f,w-.15f,.052f,Stone);
                Panel(o,0,u,.81f,.08f,w-.15f,.027f,Stone);
                Trim(o,0,side*(w-.046f),height*.5f,.095f,.112f,height,.22f,frame);
                Trim(o,0,side*.14f,1.13f,.128f,.04f,g.urbanSurfaces?.89f:.56f,.095f,g.urbanSurfaces?C(0xe9c287):Gold);
            }
            Trim(o,0,0,height+.045f,.12f,width+.15f,.14f,.28f,frame);
            Panel(o,0,0,height*.5f,.113f,.067f,height,Steel);
            Panel(o,0,0,.14f,.1f,width-.22f,.14f,Lead);
            Top(x,floor+.014f,front-.54f,width*.87f,.77f,Ink);
            Top(x,floor+.018f,front-.86f,width*.74f,.023f,Gold);
        }

        void ShopDisplay(Vector3 o,float u,float width,bool goods,int bay)
        {
            Panel(o,0,u,2.64f,.074f,width-.08f,.32f,C(0xffdea0,202));
            Panel(o,0,u,2.23f,.075f,width,.15f,Ink);
            for(int side=-1;side<=1;side+=2)
                Trim(o,0,u+side*width*.5f,1.56f,.07f,.085f,2.72f,.18f,Dark);
            if(!goods)
            {
                // Pendant lights and planter silhouettes in large lobby bays.
                Panel(o,0,u-.43f,1.95f,.08f,.034f,.6f,Ink);
                Panel(o,0,u-.43f,1.63f,.084f,.41f,.15f,Light);
                Panel(o,0,u+.36f,.76f,.075f,.46f,.65f,Stone);
                Panel(o,0,u+.36f,1.2f,.077f,.58f,.4f,Pine);
                return;
            }
            for(int shelf=0;shelf<2;shelf++)
            {
                float y=.68f+shelf*.7f;
                Panel(o,0,u,y,.08f,width,.1f,Deck);
                for(int j=0;j<6;j++)
                {
                    int index=bay*12+shelf*6+j;
                    float h=.19f+Pick(786+index,4)*.082f;
                    float x=u+(j-2.5f)*(width-.12f)/6;
                    var paint=Accents[Pick(557+index,Accents.Length)];
                    Panel(o,0,x,y+h*.5f+.05f,.081f,width*.13f,h,paint);
                    Panel(o,0,x,y+h*.44f+.05f,.086f,width*.096f,.066f,White);
                }
            }
            Trim(o,0,u,.27f,.12f,width+.09f,.12f,.3f,Stone);
        }

        void Marquee(float front,float y,string name,float width)
        {
            B(0,y,front-.024f,width,.66f,.16f,Ink);
            StoreSign(0,y,front-.118f,name,.094f);
            var o=V(0,y,front);
            for (int side=-1;side<=1;side+=2)
                Panel(o,0,0,.292f*side,.122f,width-.086f,.046f,Gold);
            B(0,y-.316f,front+.24f,width-.23f,.052f,.094f,Light);
        }

        void RetailFront(float width,bool cafe)
        {
            int style=Pick(526,5);
            string shop=cafe ? style switch {
                0=>"BISTRO",1=>"COFFEE",2=>"CAFE LIDO",3=>"BAKERY",_=>"PIZZA"
            }:style switch {
                0=>"MARKET",1=>"BOOKS",2=>"FLORA",3=>"DELI",_=>"RECORDS"
            };
            B(0,3.55f,-3.624f,width-.2f,.8f,.07f,Shade(accent,.58f));
            StoreSign(0,3.55f,-3.682f,shop,.132f);
            // Projecting enamel sign with pictograms on both walking approaches.
            float sx=width*.5f-.52f;
            B(sx,4.34f,-4.02f,.31f,2.13f,1.26f,Ink);
            for(int side=-1;side<=1;side+=2)
            {
                var o=V(sx,4.34f,-4.02f);
                int face=side==1?1:3;
                Panel(o,face,0,0,.166f,1.15f,1.99f,accent);
                Panel(o,face,0,0,.179f,.94f,1.78f,Dark);
                if(cafe)
                {
                    Panel(o,face,-.07f,-.12f,.19f,.49f,.42f,Light);
                    Panel(o,face,.24f,-.1f,.19f,.21f,.23f,Light);
                    Panel(o,face,.24f,-.1f,.201f,.11f,.13f,Dark);
                    Panel(o,face,0,-.43f,.19f,.77f,.08f,Light);
                    for(int k=-1;k<=1;k++)
                        Panel(o,face,k*.14f,.36f,.19f,.048f,.26f-.05f*k,Light);
                }
                else
                {
                    Panel(o,face,0,-.18f,.19f,.67f,.65f,Light);
                    Panel(o,face,0,.21f,.19f,.41f,.33f,Light);
                    Panel(o,face,0,.206f,.2f,.24f,.21f,Dark);
                }
            }
            // Menu board with a hinged rear support and chalked specials.
            float x=3.48f;
            B(x,.67f,-6.45f,.86f,1.27f,.096f,Deck);
            var board=V(x,0,-6.45f);
            Panel(board,0,0,.72f,.063f,.76f,1.02f,Pine);
            StoreSign(x,1.05f,-6.52f,cafe?"MENU":"SALE",.039f);
            for(int i=0;i<4;i++)
            {
                Panel(board,0,-.087f,.82f-i*.151f,.08f,.42f-.037f*i,.034f,Ivory);
                Panel(board,0,.23f,.82f-i*.151f,.08f,.14f,.044f,Gold);
            }
            for(int s=-1;s<=1;s+=2)
                g.Beam(V(x+s*.35f,.04f,-5.82f),V(x+s*.35f,1.26f,-6.44f),.087f,Deck);
            if(!cafe)return;
            for(int i=0;i<2;i++)
            {
                float seat=-4.22f+i*2.8f;
                for(int s=-1;s<=1;s+=2)
                {
                    B(seat,.28f,-5.8f+s*.97f,.14f,.51f,.14f,Lead);
                    B(seat,.52f,-5.8f+s*.97f,.48f,.09f,.46f,Deck);
                    B(seat,.75f,-5.8f+s*1.18f,.48f,.47f,.083f,accent);
                }
            }
        }
    }
}
