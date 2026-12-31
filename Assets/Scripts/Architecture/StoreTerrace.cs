using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Two courses of dressed stone in the paving and a recessed entry
        // grille. Shared by the residential, retail and office podiums.
        void Threshold(float front,float walk,bool office){
            int rows=Max(2,RoundToInt(walk/.76f));
            float pitch=walk/rows;
            var stone=C(Pick(8170,2)==0?0xa49585:0x96938c);
            Top(0,.061f,front-walk*.5f,2.42f,walk,C(0x58534c));
            for(int j=0;j<rows;j++)for(int i=0;i<2;i++)
                Top(i==0?-.605f:.605f,.068f,front-pitch*(j+.5f),1.193f,pitch-.018f,
                    Shade(stone,.939f+Pick(8180+j*2+i,7)*.017f));
            float span=office?2.39f:1.78f;
            Top(0,.082f,front-.56f,span,.8f,Lead);
            for(int i=0;i<9;i++)
                Top(0,.088f,front-.22f-.085f*i,span-.08f,.052f,C(0x555351));
        }

        void TableService(float x,float z,int salt){
            // Leave some places set for one and some cleared for the next customer.
            var porcelain=C(0xf5edd9);var rim=C(0xb29a5c);
            var coffee=C(0x482819);
            int order=Pick(salt,5);
            g.Cylinder(V(x,.808f,z),.462f,.014f,rim,13);
            for(int side=-1;side<=1;side+=2){
                float u=x+side*.278f;
                if(order==0||side==1&&order<=2){
                    B(u,.843f,z,.154f,.018f,.248f,ShopPaint);
                    B(u,.854f,z,.134f,.007f,.227f,porcelain);
                    for(int i=0;i<4;i++)
                        B(u,.86f,z-.068f+.038f*i,i==0?.092f:.064f,.006f,i==0?.027f:.009f,Ink);
                    continue;
                }
                float v=z+side*.104f;
                g.Cylinder(V(u,.832f,v),.094f,.015f,porcelain,9,.105f);
                g.Cylinder(V(u,.847f,v),.042f,.089f,porcelain,9,.064f);
                g.Cylinder(V(u,.936f,v),.054f,.003f,coffee,8);
                B(u,.892f,v+side*.071f,.024f,.052f,.043f,porcelain);
                B(u,.839f,z-side*.104f,.152f,.014f,.129f,C(0xeee2c4));
                if(order>=3){
                    B(u,.867f,z-side*.104f,.107f,.045f,.081f,C(0xb77136));
                    B(u,.894f,z-side*.104f,.077f,.012f,.084f,C(0xe2a85c));
                }
            }
        }

        // Keep the central entrance and its full pavement approach open.
        void ShopApron(float front,float width,bool restaurant){
            string trade=restaurant?"CAFE":BuildingNames.TradeWord(seed);
            bool food=restaurant||trade=="BAKERY"||trade=="PASTA"||trade=="BENTO"||trade=="PIZZA"||trade=="TEA"||trade=="BEAN"||trade=="CAFE"||trade=="DELI";
            var black=C(0x293231);var wood=C(0x91613e);
            float sign=Pick(8155,2)==0?1:-1;
            float center=sign*width*.305f;
            float z=front-2.02f;
            if(food){
                // Folding timber chairs with two different seat positions.
                for(int j=-1;j<=1;j+=2){
                    float x=j*center;
                    g.Cylinder(V(x,.074f,z),.268f,.064f,black,9);
                    g.Cylinder(V(x,.135f,z),.048f,.632f,black,7);
                    g.Cylinder(V(x,.766f,z),.458f,.065f,C(0xcebd9f),13);
                    g.Cylinder(V(x,.831f,z),.081f,.19f,ShopPaint,7,.103f);
                    MappedArt.Tuft(g,V(x,1.017f,z),.226f,(uint)Hash(seed,8142+j),true);
                    TableService(x,z,8520+j);
                    for(int side=-1;side<=1;side+=2){
                        float dx=x+side*.823f;
                        float dz=z+Pick(8150+j*4+side,3)*.085f;
                        B(dx,.512f,dz,.45f,.064f,.457f,wood);
                        for(int k=-1;k<=1;k+=2){
                            float at=dz+k*.184f;
                            g.Beam(V(dx+side*.18f,.075f,at),V(dx-side*.162f,.516f,at),.038f,black);
                            g.Beam(V(dx-side*.18f,.075f,at),V(dx+side*.199f,.518f,at),.038f,black);
                            g.Beam(V(dx+side*.199f,.518f,at),V(dx+side*.279f,.983f,at),.038f,black);
                            B(dx+side*.257f,.866f+k*.077f,dz,.047f,.12f,.45f,wood);
                        }
                    }
                }
                if(Pick(8151,3)!=1){
                    // A canvas parasol, bracketed to a weighted foot against the wall.
                    float u=center;
                    g.Cylinder(V(u,.073f,z+.81f),.216f,.105f,black,8);
                    g.Cylinder(V(u,.164f,z+.81f),.029f,2.217f,black,7);
                    // The rear edge clears the 1.03 m projecting shop awning.
                    var hub=V(u,2.461f,z-.287f);
                    g.Beam(V(u,2.368f,z+.81f),hub,.052f,black);
                    g.Beam(V(u,1.88f,z+.81f),V(u,2.411f,z+.224f),.033f,black);
                    for(int k=0;k<10;k++){
                        float a=k*PI*.2f,b=(k+1)*PI*.2f;
                        var p=hub+V(1.273f*Cos(a),-.328f,1.273f*Sin(a));
                        var q=hub+V(1.273f*Cos(b),-.328f,1.273f*Sin(b));
                        var col=k%2==0?ShopPaint:C(0xe3d6b8);
                        g.Tri(hub,q,p,col);g.Tri(hub,p,q,Shade(col,.77f));
                        g.Quad(q,q+Vector3.down*.123f,p+Vector3.down*.123f,p,col);
                        g.Beam(hub,p,.026f,black);
                    }
                }
            }else{
                bool florist=trade=="FLORA";
                for(int j=-1;j<=1;j+=2){
                    float x=j*center;
                    B(x,.329f,z+.869f,2.37f,.532f,.73f,wood);
                    for(int k=0;k<3;k++)B(x,.236f+.139f*k,z+.498f,2.315f,.035f,.03f,C(0x52382a));
                    if(trade=="BOOKS"||trade=="SALON"){
                        DisplayStock(x,z+.89f,.596f,2.21f,trade,j);
                        continue;
                    }
                    for(int i=-2;i<=2;i++){
                        float u=x+i*.436f;
                        if(florist){
                            g.Cylinder(V(u,.594f,z+.81f),.143f,.35f,C(0x964f33),8,.213f);
                            MappedArt.Tuft(g,V(u,.918f,z+.81f),.39f+.098f*Pick(i+8505,4),(uint)Hash(seed,i+985),true);
                        }else{
                            B(u,.689f,z+.858f,.406f,.181f,.606f,Stone);
                            for(int a=0;a<3;a++){
                                var color=FasciaPaint[Pick(8487+a*17+i,6)];
                                if(trade=="MARKET"){
                                    color=i<0?C(0xc49139):i==1?C(0x64833b):C(0xab4836);
                                    for(int k=-1;k<=1;k+=2)
                                        g.Blob(V(u+k*.092f,.808f,z+.657f+a*.199f),V(.093f,.087f,.099f),color,(uint)Hash(seed,i*7+a+k));
                                }else B(u,.792f,z+.657f+a*.199f,.329f,.11f+.048f*Pick(a*27+i+8872,3),.182f,color);
                            }
                        }
                    }
                }
            }
            // A chalkboard just outside the 2.42 m entrance path.
            float tx=-sign*1.943f,tz=front-3.096f;
            for(int j=-1;j<=1;j+=2)for(int k=-1;k<=1;k+=2)
                g.Beam(V(tx+j*.316f,.067f,tz+k*.246f),V(tx+j*.316f,1.122f,tz),.057f,wood);
            B(tx,1.11f,tz,.738f,.072f,.099f,wood);
            B(tx,.652f,tz-.158f,.593f,.849f,.073f,black);
            for(int i=0;i<5;i++)B(tx,.965f-i*.119f,tz-.197f,.303f+Pick(8374+i,4)*.047f,i==0?.046f:.018f,.014f,Ivory);
        }
    }
}
