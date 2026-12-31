using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // The centre light of a shop window, in the local frame of the bay.
        // Merchandise stays between the glass back and the projecting sash.
        void DisplayStock(float x,float z,float baseY,float width,string trade,int bay){
            int salt=15200+bay*47;
            var brass=C(0xb4935b);var oak=C(0x724729);
            var paper=C(0xe1d5b5);var metal=C(0x363630);
            float step=width/3;
            bool flowers=trade=="FLORA",books=trade=="BOOKS";
            bool food=trade=="BAKERY"||trade=="BREAD"||trade=="MARKET"||trade=="DELI"||trade=="PIZZA"||trade=="PASTA";
            float shelf=baseY+.238f;
            B(x,shelf-.12f,z,width,.231f,.206f,oak);
            B(x,shelf-.02f,z,width+.023f,.044f,.228f,brass);
            for(int i=-1;i<=1;i++){
                float u=x+step*i;
                var enamel=FasciaPaint[Pick(salt+7+i,FasciaPaint.Length)];
                if(flowers){
                    float h=.183f+.046f*Pick(salt+45+i,5);
                    g.Cylinder(V(u,shelf,z),.079f,h,enamel,7,.106f);
                    g.Cylinder(V(u,shelf+h-.042f,z),.114f,.034f,brass,7);
                    MappedArt.Tuft(g,V(u,shelf+h,z),.37f+.057f*Pick(salt+21+i,6),(uint)Hash(seed,salt+i),true);
                }else if(books){
                    int n=Max(3,FloorToInt(step/.087f));
                    for(int j=0;j<n;j++){
                        float h=.206f+Pick(salt+i*11+j,6)*.028f;
                        float dx=u+step*((j+.5f)/n-.5f);
                        B(dx,shelf+h*.5f,z,step/n-.009f,h,.185f,FasciaPaint[Pick(salt+j+i*7,6)]);
                        B(dx,shelf+h-.067f,z-.1f,step/n-.024f,.019f,.018f,brass);
                    }
                    B(u,shelf+.499f,z,step,.052f,.193f,oak);
                    B(u,shelf+.722f,z,step*.65f,.39f,.075f,enamel);
                    B(u,shelf+.786f,z-.048f,step*.47f,.031f,.023f,paper);
                }else if(food){
                    B(u,shelf+.038f,z,step*.93f,.079f,.207f,Deck);
                    var goods=trade!="MARKET"?C(i==0?0xc38840:0xa1652d):
                        C(i==0?0x9f3b25:i==1?0x70803a:0xe29b35);
                    for(int j=-1;j<=1;j++){
                        float dx=step*.27f*j;
                        g.Blob(V(u+dx,shelf+.11f,z),V(step*.129f,.089f,.102f),goods,(uint)Hash(seed,salt+i*4+j));
                    }
                    B(u,shelf+.333f,z,step,.037f,.193f,metal);
                    B(u,shelf+.38f,z,step*.78f,.054f,.163f,paper);
                    for(int j=-1;j<=1;j+=2)
                        g.Cylinder(V(u+step*.17f*j,shelf+.401f,z),.067f,.123f,goods,7,.081f);
                }else{
                    // Rows of coffee tins, ceramic cups or salon product bottles.
                    for(int j=-1;j<=1;j+=2){
                        float dx=u+j*step*.19f;
                        float h=(trade=="SALON"?.246f:.142f)+.025f*Pick(salt+j*5+i,4);
                        g.Cylinder(V(dx,shelf,z),.067f,h,enamel,7,.074f);
                        g.Cylinder(V(dx,shelf+h,z),.067f,.031f,brass,7);
                        B(dx,shelf+h*.54f,z-.074f,.081f,h*.59f,.014f,paper);
                    }
                    if(i==0){
                        B(x,shelf+.51f,z,step*.9f,.25f,.076f,paper);
                        for(int j=0;j<3;j++)B(x,shelf+.566f-j*.058f,z-.046f,step*(.62f-.09f*j),.016f,.017f,metal);
                    }
                }
                B(u,shelf-.116f,z-.116f,Min(step*.44f,.16f),.093f,.018f,paper);
                B(u,shelf-.107f,z-.128f,Min(step*.26f,.109f),.017f,.011f,metal);
            }
        }

        void FittedDisplay(Vector3 at,float angle,float span,float opening,string trade,int bay){
            var origin=g.origin;float yaw=g.yaw;
            g.origin=g.WorldPoint(at);g.yaw=yaw+angle;
            // Keep all fittings inside the projecting awning's footprint.
            B(0,.13f,-.145f,span,.258f,.264f,Shade(ShopPaint,.75f));
            B(0,.288f,-.158f,span,.058f,.319f,Deck);
            DisplayStock(0,-.187f,.318f,Min(2.18f,span*.83f),trade,bay);
            B(0,opening-.182f,-.061f,span*.93f,.387f,.089f,ShopPaint);
            ShopTitle(V(0,opening-.18f,-.12f),trade,span*.811f,.244f,Light,true);
            g.origin=origin;g.yaw=yaw;
        }
    }
}
