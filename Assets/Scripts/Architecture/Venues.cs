using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Work in facade coordinates. The seating bowl keeps its long axis
        // along the long side of the parcel even on a cross street.
        public void Venue(float w,float d)
        {
            B(0,-.18f,0,w-.12f,.54f,d-.12f,Paving);
            var yaw=g.yaw;var scale=g.scale;
            if(design==4 && w<d){g.yaw+=90;(w,d)=(d,w);}
            float sx=w/(design==4?80:design==6?32:48),sz=d/(design==4?64:32);
            g.scale=V(sx,Clamp(Sqrt(sx*sz),.48f,1.3f),sz);
            if(design==4)Arena();
            else{
                if(design==5)Theater();
                if(design==6)Cinema();
                if(design==7)Casino();
                if(design==8)Museum();
                float edge=design==6?13:20;
                for(int s=-1;s<=1;s+=2){
                    Planter(edge*s,.1f,-13.8f,4,1.6f);
                    B((edge-3)*s,1.82f,-14,.14f,3.6f,.14f,Lead);
                    B((edge-3)*s,3.68f,-14,.56f,.5f,.56f,Light);
                    B((edge-3)*s,4,-14,.72f,.14f,.72f,Lead);
                    if(Fine)for(int j=0;j<4;j++)B(s*(5+j*1.25f),.5f,-15.2f,.18f,.84f,.18f,Steel);
                }
            }
            g.scale=scale;g.yaw=yaw;
        }

        void VenueDoors(float z,float y,int count){
            for(int i=-count;i<=count;i++){
                float x=i*2;
                B(x,y+1.66f,z,1.98f,3.32f,.26f,Lead);
                for(int k=-1;k<=1;k+=2){
                    B(x+k*.46f,y+1.48f,z-.15f,.82f,2.7f,.08f,Pane(47+i));
                    if(Fine)B(x+k*.12f,y+1.42f,z-.23f,.055f,.55f,.07f,Gold);
                }
                B(x,y+3.05f,z-.15f,1.78f,.23f,.12f,Light);
            }
        }

        void Theater(){
            var brick=C(0x964338);var slate=C(0x3a4c5c);
            B(0,6,2,38,12,23,brick);
            B(0,12,2,38.6f,.7f,23.6f,Ivory);
            Gable(0,12.3f,1.9f,37,22,4,slate,Stone,true);
            // Tall stage house and two copper-capped corner pavilions.
            B(0,15,7,20,10,12,brick);
            B(0,20,7,20.8f,.72f,12.8f,Stone);
            Gable(0,20.36f,7,20,12,2,slate,Stone,true);
            for(int s=-1;s<=1;s+=2){
                float x=s*15.5f;
                B(x,7.2f,-7,8,14.4f,8,brick);
                for(int j=0;j<4;j++)B(x,1+j*4.4f,-7,8.32f,.35f,8.32f,Ivory);
                B(x,14.6f,-7,8.7f,.58f,8.7f,Stone);
                g.Cylinder(V(x,14.9f,-7),4,1,slate,12,3.5f);
                g.Cylinder(V(x,15.9f,-7),3.5f,2.3f,Teal,12,1.7f);
                g.Cylinder(V(x,18.2f,-7),1.7f,.8f,Teal,12,.4f);
                Flag(x,19,-7,Red);
                for(int j=-1;j<=1;j++){
                    B(x+j*2.2f,7.4f,-11.06f,1.6f,10,.2f,Stone);
                    B(x+j*2.2f,7.4f,-11.2f,1.3f,9.5f,.13f,C(0x822635));
                    B(x+j*2.2f,7.4f,-11.29f,.17f,8,.1f,Gold);
                }
                for(int j=0;j<6;j++){
                    B(19*s,6,-2+j*2.7f,.6f,12,.55f,Stone);
                    B(19*s,7,-.66f+j*2.7f,.15f,5,1.55f,Pane(j));
                }
            }
            VenueDoors(-9.58f,.14f,4);
            B(0,4,-11.6f,21,.52f,4.5f,C(0x8a1826));
            B(0,4,-13.88f,21,.15f,.13f,Gold);
            Top(0,.13f,-12.5f,5,5.9f,C(0xa62630));
            for(int j=-2;j<=2;j++){
                float x=4*j;
                B(x,7,-9.66f,3.46f,5,.31f,Glass);
                B(x,7,-9.85f,.11f,5,.1f,Gold);
                for(int k=0;k<12;k++){
                    float a=k*PI/12,b=(k+1)*PI/12;
                    var u=V(x+Cos(a)*1.73f,9+Sin(a)*1.73f,-9.83f);
                    var v=V(x+Cos(b)*1.73f,9+Sin(b)*1.73f,-9.83f);
                    g.Tri(V(x,9,-9.83f),v,u,Glass);
                    g.Beam(u,v,.22f,Ivory);
                }
                B(x,5,-10.65f,3.8f,.3f,2.15f,Stone);
                if(Fine)for(int k=-5;k<=5;k++)B(x+k*.32f,5.55f,-11.6f,.12f,1,.12f,Ivory);
            }
            for(int j=-5;j<=5;j+=2)g.Cylinder(V(j*2,4.2f,-11.1f),.46f,7,Ivory,10,.34f);
            B(0,6.04f,-11.65f,20,.18f,.22f,Ivory);
            B(0,11.94f,-10.7f,22,1.95f,3.2f,C(0x692630));
            StoreSign(0,11.96f,-12.35f,"GRAND THEATER",.24f);
            B(0,13,-10.7f,23,.52f,3.6f,Ivory);
            Gable(0,13.3f,-9,22,6,2.4f,slate,Stone);
        }

        static readonly string[] CinemaLetters={"C","I","N","E","M","A"};
        void Cinema(){
            var ruby=C(0xa72234);var navy=C(0x192f44);
            B(0,5,2,28,10,23,navy);
            Parapet(0,10,2,28,23,Stone);
            for(int i=-1;i<=1;i++){
                B(8.6f*i,10.6f,3,7.9f,1.45f,17,Lead);
                Gable(8.6f*i,11.35f,3,7.9f,17,1.12f,Steel,Lead);
                Plant(i*8.6f,10.22f,12.4f);
            }
            for(int j=0;j<3;j++)B(0,5.6f+j*.65f,-9.35f,28-j*4,11+j*1.3f,1.2f,Ivory);
            for(int j=0;j<4;j++)B(0,8.6f+j*.56f,-10,27,.24f,.26f,ruby);
            VenueDoors(-10,.12f,2);
            for(int s=-1;s<=1;s+=2){
                for(int j=0;j<3;j++){
                    float x=(6.7f+j*2.65f)*s;
                    B(x,2.25f,-10.11f,2.37f,3.65f,.2f,Gold);
                    B(x,2.25f,-10.24f,2.1f,3.4f,.16f,j==0?Blue:j==1?ruby:Teal);
                    B(x,1.02f,-10.35f,1.85f,.37f,.11f,Light);
                    g.Box(x,2.6f,-10.36f,1.33f,1.33f,.08f,navy,0);
                    B(x,2.6f,-10.44f,.7f,1.02f,.11f,Gold);
                }
                for(int j=0;j<7;j++)B(s*14,4.7f,-7+j*3.2f,.5f,9.4f,.48f,Stone);
                for(int j=0;j<3;j++)B(s*(2.4f+j*.5f),11,-10.5f,.28f,7-j,.64f,ruby);
            }
            B(0,5.42f,-11.95f,22,2.27f,4.45f,ruby);
            B(0,5.42f,-14.2f,21.65f,1.67f,.25f,navy);
            StoreSign(0,5.43f,-14.35f,"DOUBLE FEATURE",.24f);
            for(int i=-1;i<=1;i+=2){
                B(0,5.42f+i*1.22f,-11.95f,22.55f,.22f,4.9f,Gold);
                if(Fine)for(int j=-24;j<=24;j++)B(j*.45f,5.42f+i*1.1f,-14.46f,.17f,.17f,.14f,Light);
            }
            B(0,12,-11.4f,3.7f,13,2.9f,ruby);
            for(int s=-1;s<=1;s+=2)B(1.65f*s,12,-12.9f,.16f,13,.16f,Light);
            for(int i=0;i<6;i++)StoreSign(0,17-i*1.74f,-12.9f,CinemaLetters[i],.29f);
            B(0,18.6f,-11.4f,4.1f,.3f,3.3f,Gold);
        }

        void Casino(){
            var obsidian=C(0x192939);var brass=C(0xc7914d);var amber=C(0xffbd4c,230);
            B(0,3.45f,1.8f,42,6.9f,22,obsidian);
            Parapet(0,7,1.8f,42,22,brass);
            for(int i=0;i<2;i++)B(0,4.9f+i*1.65f,1.8f,42.4f,.26f,22.45f,brass);
            // A bowed curtain wall, alternating tinted suites and slab edges.
            for(int k=-7;k<=7;k++){
                float a=k*.077f;
                float x=35*Sin(a),z=37-35*Cos(a);
                float h=22-Abs(k)*.68f;
                float yaw=-a*Rad2Deg;
                g.Box(x,7+h*.5f,z,2.93f,h,8.8f,obsidian,yaw);
                g.Box(x,7+h,z,3.25f,.58f,9.2f,brass,yaw);
                for(int j=0;j<7;j++){
                    float y=8.45f+h*j/7;
                    for(int s=-1;s<=1;s+=2){
                        float offset=s*4.44f;
                        g.Box(x-Sin(a)*offset,y,z+Cos(a)*offset,2.65f,h/7-.45f,.16f,Pane(j*17+k+14),yaw);
                    }
                }
                g.Box(x+Sin(a)*4.61f,6.6f+h*.5f,z-Cos(a)*4.61f,.17f,h+.65f,.22f,k%3==0?amber:brass,yaw);
            }
            VenueDoors(-9.25f,.12f,3);
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<6;i++){
                    B((9+i*2.1f)*s,2.38f,-9.34f,1.83f,4.32f,.4f,Glass);
                    B((10+i*2.1f)*s,3.4f,-9.64f,.22f,6.6f,.18f,brass);
                }
                g.Cylinder(V(s*8,.1f,-12),.6f,5,brass,12);
                g.Cylinder(V(s*15,.14f,-12.4f),2.5f,.42f,Stone,20);
                g.Cylinder(V(s*15,.57f,-12.4f),2.22f,.08f,Pool,20);
                g.Cylinder(V(s*15,.65f,-12.4f),.28f,2.4f,Pool,8,.08f);
            }
            B(0,5.2f,-10.8f,19,.9f,6.5f,brass);
            for(int j=-8;j<=8;j++){
                float a=j*.18f;
                g.Box(9*Sin(a),5.25f,-10-4.6f*Cos(a),2,1,.85f,amber,-a*Rad2Deg);
            }
            B(0,7.3f,-10,15,3.6f,1.4f,obsidian);
            StoreSign(0,7.3f,-10.75f,"CASINO",.54f);
        }

        void Museum(){
            var limestone=C(0xe0d4bb);var bronze=C(0x47847e);
            B(0,5.6f,2,43,11.2f,21,limestone);
            B(0,1,2,44,1.9f,22,Stone);
            B(0,11,2,44,.8f,22,Ivory);
            Gable(0,11.45f,2,43,21,3.35f,Lead,Ivory,true);
            for(int s=-1;s<=1;s+=2){
                for(int j=0;j<4;j++){
                    B(s*(12.7f+j*2.45f),6,-8.62f,1.55f,6,.28f,Glass);
                    B(s*(12.7f+j*2.45f),6,-8.8f,.13f,6,.11f,Stone);
                }
                for(int j=0;j<7;j++){
                    B(21.57f*s,6,-6.4f+j*2.78f,.24f,6,1.8f,Pane(j));
                    B(21.8f*s,6,-7.8f+j*2.78f,.68f,9,.52f,Ivory);
                }
            }
            for(int j=0;j<8;j++)B(0,.2f+j*.19f,-11.98f+j*.2f,24-j*.42f,.22f,7.7f-j*.4f,Stone);
            VenueDoors(-8.7f,1.64f,3);
            for(int j=-7;j<=7;j+=2){
                float x=j*1.31f;
                B(x,1.95f,-11.65f,1.72f,.58f,1.72f,Ivory);
                g.Cylinder(V(x,2.24f,-11.65f),.69f,8.4f,Ivory,12,.54f);
                g.Cylinder(V(x,10.5f,-11.65f),.55f,.62f,Stone,12,.89f);
                B(x,11.12f,-11.65f,1.83f,.26f,1.83f,Ivory);
            }
            B(0,11.95f,-10,22,1.57f,6,Stone);
            B(0,12,-13.1f,9,1.42f,.25f,Lead);
            StoreSign(0,12,-13.26f,"MUSEUM",.22f);
            Gable(0,12.78f,-8,22.4f,11,3.1f,bronze,Ivory);
            g.Cylinder(V(0,11.5f,3),8.2f,5.4f,Stone,32);
            g.Cylinder(V(0,14,3),8.35f,2.6f,Glass,32);
            for(int j=0;j<24;j++){
                float a=j*PI/12;
                B(Sin(a)*8.36f,15.4f,3+Cos(a)*8.36f,.48f,3,.48f,Ivory);
            }
            g.Cylinder(V(0,16.6f,3),8.8f,.62f,Ivory,32);
            for(int j=0;j<7;j++){
                float a=j*.2f,b=a+.2f;
                g.Cylinder(V(0,17.2f+6*Sin(a),3),8.6f*Cos(a),6*(Sin(b)-Sin(a)),bronze,32,8.6f*Cos(b));
                if(Fine)for(int k=0;k<16;k++){
                    float v=k*PI/8;
                    g.Beam(V(8.6f*Cos(a)*Cos(v),17.2f+6*Sin(a),3+8.6f*Cos(a)*Sin(v)),
                           V(8.6f*Cos(b)*Cos(v),17.2f+6*Sin(b),3+8.6f*Cos(b)*Sin(v)),.14f,Steel);
                }
            }
            g.Cylinder(V(0,23,3),1.6f,1.8f,Ivory,12);
            g.Cylinder(V(0,24.8f,3),1.93f,1,bronze,12,.16f);
        }
    }
}
