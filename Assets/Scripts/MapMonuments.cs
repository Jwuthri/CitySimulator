using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
namespace Haven
{
    static class MapMonuments
    {
        static readonly Color32 Stone=C(0xe2c391),Pale=C(0xf9e4b7),Dark=C(0x926847),
            Glaze=C(0x443833),Gold=C(0xffc657,155),Light=C(0xffdb9a,204);
        static Vector3 P(float x,float h,float z)=>new Vector3(x,h,z);
        // A local model of the basilica. The spire cluster sits on the mapped site.
        public static void Basilica(Geo g)
        {
            g.yaw=43;
            g.Box(0,14,0,49,28,82,Stone);
            g.Box(0,14,0,73,28,32,Stone);
            g.Box(0,28,0,22,24,74,Pale);
            g.Box(0,28,0,69,19,17,Pale);
            for(int j=-3;j<=3;j++){
                float z=j*10;
                g.Cylinder(P(0,39,z),7.58f,9,Stone,8,1.22f);
                for(int s=-1;s<=1;s+=2){
                    g.Beam(P(s*23,25,z),P(s*10,39,z),2.2f,Pale);
                    g.Cylinder(P(s*22,24,z),4.1f,12,Stone,9,1.1f);
                    g.Cylinder(P(s*22,36,z),1.18f,3,Gold,7,.22f);
                    g.Box(s*24.61f,14,z,1,19,5.5f,Dark);
                }
            }
            void Pinnacle(float x,float z,float h,float width,float baseY,int palette){
                float cap=h-7;
                Vector3 A(float r,float angle,float y)=>P(x+r*Sin(angle),y,z+r*Cos(angle));
                for(int i=0;i<6;i++){
                    float y=Lerp(baseY,cap,i/6f);
                    float y1=Lerp(baseY,cap,(i+1f)/6f);
                    float r=width*(1-i*i*.0225f);
                    float r1=width*(1-(i+1)*(i+1)*.0225f);
                    g.Cylinder(P(x,y,z),r,y1-y,Stone,12,r1);
                    g.Cylinder(P(x,y,z),r+.22f,.56f,Pale,12);
                    for(int q=0;q<10;q++){
                        float a=q*PI*.2f;
                        g.Beam(A(r,a,y),A(r1,a,y1),.57f,Pale);
                        g.Beam(A(r-.06f,a+.31f,y+.94f),A(r1-.08f,a+.31f,y1-.85f),.72f,Glaze);
                    }
                }
                g.Cylinder(P(x,cap,z),1.88f,2.7f,Gold,8,2.27f);
                g.Cylinder(P(x,cap+2.68f,z),2.28f,2.74f,palette==0?Light:palette==1?C(0xbf5541):C(0x69bca2),8,.97f);
                g.Beam(P(x,cap+4,z),P(x,h+1,z),.88f,Pale);
                g.Beam(P(x-1.57f,h-.47f,z),P(x+1.57f,h-.47f,z),.88f,Gold);
            }
            for(int s=-1;s<=1;s+=2){
                for(int j=-3;j<=3;j+=2)Pinnacle(s*31,j*6,Abs(j)==1?112:99,5.71f,18,j<0?2:1);
                for(int j=-3;j<=3;j++){
                    g.Beam(P(s*25,29,j*5),P(s*36,4,j*5),2.5f,Pale);
                    g.Cylinder(P(j*6,24,s*40),3.1f,17,Stone,8,.36f);
                    g.Box(j*6,13,s*41,4.57f,20,.8f,Dark);
                }
                for(int j=-1;j<=1;j+=2)Pinnacle(s*12,j*12,133,6.5f,38,0);
            }
            Pinnacle(0,-26,138,8.3f,37,0);
            Pinnacle(0,0,168,10,40,0);
            g.Beam(P(0,165,0),P(0,174,0),1.7f,Light);
            g.Beam(P(0,170,-4),P(0,170,4),1.7f,Light);
            g.Beam(P(-4,170,0),P(4,170,0),1.7f,Light);
        }
        public static void Spire(Geo g)
        {
            g.Cylinder(P(0,683,0),3.5f,65,C(0xdce9ee),12,1.12f);
            g.Cylinder(P(0,748,0),1.19f,80,C(0xeaf9ff),8,.42f);
            for(int i=0;i<5;i++)g.Cylinder(P(0,727+25*i,0),1.18f,1.18f,C(0xff6963,243),8);
        }
    }
}
