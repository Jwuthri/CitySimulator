using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        static void WeatherStone(Geo g,PhotoFacade side,Vector3 origin,Vector3 axis,Vector3 front,float width,float height){
            var stain=C(0x89745d);
            var rng=new System.Random(side.seed^side.face);
            float R()=>(float)rng.NextDouble();
            Vector3 P(float x,float y,float z)=>origin+axis*x+Vector3.up*y+front*z;
            int wear=Clamp(side.wear,1,3);
            for(int i=0;i<Min(56,RoundToInt(width*wear));i++){
                float x=R()*width,top=height-.06f;
                float depth=.24f+R()*.68f*wear;
                g.Tri(P(x,top,.034f),P(x+.021f,top,.034f),P(x+.015f,top-depth,.034f),stain);
            }
            if(wear>=2){
                var p=P(width*.06f,Min(height,2.1f),.115f);
                for(int i=0;i<10;i++){
                    var q=p+axis*(R()-.45f)*.24f-Vector3.up*(R()*.12f+.06f);
                    g.Beam(p,q,.017f,Dark);p=q;
                }
            }
            if(wear>=3)for(int i=0;i<9;i++){
                float x=width-.12f-R()*.48f;
                var p=P(x,.02f,.16f);
                for(int j=0;j<8+i;j++){
                    var q=p+axis*(R()-.46f)*.19f+Vector3.up*.17f;
                    g.Beam(p,q,.027f,C(0x56432f));
                    var tip=q+axis*((j%2==0?1:-1)*.19f);
                    g.Quad(p,tip-Vector3.up*.09f,tip,q,C(j%2==0?0x637b39:0x35583c));p=q;
                }
            }
        }
        static void Arcade(Geo g,PhotoFacade side,Vector3 origin,Vector3 axis,Vector3 front,float width,float height,int lod){
            if(width<3||height<2.6f)return;
            bool dining=side.shop!=1;
            var cloth=C(side.shop==1?0x254139:side.shop==2?0x9b4533:0x274e6a);
            var cream=C(0xfbe8c4);var iron=C(0x292b29);var wood=C(0xaf7442);
            float yaw=Atan2(-axis.z,axis.x)*Rad2Deg;
            Vector3 P(float x,float y,float d)=>origin+axis*x+Vector3.up*y+front*d;
            void B(float x,float y,float d,float w,float h,float depth,Color32 c)=>g.Box(P(x,y,d),new Vector3(w,h,depth),c,yaw);
            float top=Min(3f,height*.96f);
            B(width*.5f,top*.47f,.34f,width*.97f,top*.94f,.16f,C(0x365262,158));
            B(width*.5f,top-.15f,.44f,width,.31f,.24f,cloth);
            int bays=Clamp(RoundToInt(width/2.65f),1,12);
            for(int i=0;i<=bays;i++)B(width*i/bays,top*.5f,.46f,.18f,top,.27f,cloth);
            int stripes=bays*6;
            for(int i=0;i<stripes;i++){
                float l=i*width/stripes,r=(i+1)*width/stripes;
                var col=i%2==0?cloth:cream;
                g.Quad(P(l,top-.28f,.52f),P(r,top-.28f,.52f),P(r,top-.57f,1.42f),P(l,top-.57f,1.42f),col);
                B((l+r)/2,top-.64f,1.42f,r-l,.15f,.043f,col);
            }
            if(lod!=Close)return;
            for(int i=0;i<bays;i++){
                float x=(i+.5f)*width/bays;
                B(x,top-.4f,.68f,.32f,.11f,.23f,C(0xffd497,231));
                if(!dining){
                    for(int n=-1;n<=1;n++){
                        B(x+n*.53f,.44f,.54f,.48f,.8f,.24f,wood);
                        B(x+n*.53f,1.08f,.54f,.34f,.48f,.17f,n==0?cloth:cream);
                    }
                }else if(width/bays>2.05f&&i!=bays/2){
                    B(x,.76f,1.16f,.71f,.07f,.65f,cream);
                    B(x,.38f,1.16f,.076f,.76f,.076f,iron);
                    B(x,.853f,1.16f,.11f,.15f,.11f,cloth);
                    for(int j=-1;j<=1;j+=2){
                        B(x+j*.61f,.47f,1.16f,.42f,.067f,.4f,wood);
                        B(x+j*.8f,.71f,1.16f,.052f,.48f,.42f,wood);
                        for(int k=-1;k<=1;k+=2)B(x+j*.61f,.23f,1.16f+k*.16f,.055f,.46f,.055f,iron);
                    }
                }
            }
        }
    }
}
