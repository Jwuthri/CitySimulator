using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        void BuildHall(int kind){
            g.Clear();
            bool gallery=kind==8,show=kind<=6;
            var wood=C(gallery?0xd3bb99:0x67392e);
            var gold=C(gallery?0x574735:0xd99b58);
            var wall=C(gallery?0xf2eadc:kind==7?0x43213b:0x261e32);
            var light=C(gallery?0xffffed:0xffcf84,245);
            g.Box(0,-.12f,0,16,.24f,18,C(gallery?0xd3c7b4:kind==7?0x79213c:0x411a27));
            g.Box(0,8,0,16,.2f,18,wall);
            for(int s=-1;s<=1;s+=2){
                g.Box(8*s,4,0,.2f,8,18,wall);
                g.Box(0,4,9*s,16,8,.2f,wall);
                g.Box(7.85f*s,1,0,.13f,2,18,wood);
                g.Box(0,1,8.83f*s,16,2,.13f,wood);
                for(int i=-4;i<=4;i++){
                    g.Box(7.7f*s,4,i*2,.29f,8,.3f,wood);
                    g.Box(7.53f*s,4,i*2,.06f,7.8f,.06f,gold);
                    g.Box(7.46f*s,4,i*2,.1f,1.45f,.13f,light);
                }
                for(int j=0;j<3;j++){
                    float h=j==0?2:6.9f+j*.23f;
                    g.Box(7.69f*s,h,0,.4f,.07f,18,gold);
                    g.Box(0,h,s*8.64f,16,.07f,.38f,gold);
                }
                for(int i=0;i<3;i++){
                    g.Box(s*(1+2*i),7.8f,0,gallery?1.85f:.12f,.08f,17,light);
                    g.Box(0,7.68f,s*(1+3*i),16,.21f,.23f,wood);
                }
                g.Box(s*5,1.46f,-8.65f,2,2.92f,.22f,gold);
                g.Box(s*5,1.42f,-8.49f,1.86f,2.84f,.16f,C(0x32273a));
                g.Box(s*5,3.15f,-8.55f,.62f,.16f,.12f,C(0x58ffb9,240));
            }
            if(show)Auditorium(kind==5);
            else if(gallery)Gallery();
            else GamingFloor();
            g.Write(shell);
        }

        void ClubChair(int cloth){
            g.Cylinder(Vector3.zero,.29f,.09f,C(0x201823),12);
            g.Cylinder(new Vector3(0,.08f,0),.09f,.32f,C(0xce9152));
            g.Box(0,.402f,.06f,.65f,.12f,.56f,C(cloth));
            g.Box(0,.675f,-.22f,.67f,.71f,.16f,C(cloth));
            g.Box(0,.97f,-.307f,.61f,.02f,.02f,C(0xd2a56e));
            for(int s=-1;s<=1;s+=2)
                g.Box(.33f*s,.58f,.05f,.075f,.12f,.56f,C(0x291d27));
        }

        void Auditorium(bool stage){
            for(int r=0;r<6;r++){
                float h=r*.26f,z=.25f-r*1.32f;
                g.Box(0,h-.08f,z,15,.16f,1.34f,C(0x491c31));
                g.Box(0,h-.23f,z+.64f,15,.4f,.04f,C(0x33172b));
                for(int s=-1;s<=1;s+=2)
                    g.Box(s*.48f,h+.01f,z+.61f,.14f,.025f,.055f,C(0xffac5b,240));
                for(int i=0;i<10;i++){
                    float x=(i-4.5f)*.98f+(i<5?-.5f:.5f);
                    g.origin=places[r*10+i]=new Vector3(x,h,z);
                    ClubChair(stage?0xb02a41:0x435075);
                }
                g.origin=default;
            }
            g.Box(0,.39f,6.2f,14,.78f,5.5f,C(0x5f352d));
            for(int i=0;i<40;i++)
                g.Box((i-19.5f)*.35f,.79f,6.2f,.346f,.03f,5.5f,C(stage?0xb87449:0x302335));
            for(int i=-12;i<=12;i++){
                g.Box(i*.5f,.81f,3.54f,.2f,.06f,.12f,C(0xffbe6e,240));
                g.Cylinder(new Vector3(i*.57f,6.45f,4.9f),.36f,1.6f,C(i%2==0?0x94112f:0xc62a3e),12);
            }
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<6;i++)
                    g.Cylinder(new Vector3(s*(5.18f+i*.44f),.8f,5+.14f*(i%2)),.34f,6,C(i%2==0?0xb11d37:0x82102a),12);
                g.Box(s*5.01f,3.68f,4.55f,.075f,5.86f,.09f,C(0xffc679,190));
            }
            g.Box(0,6.52f,4.53f,10.1f,.08f,.1f,C(0xffc679,190));
            if(!stage){
                g.Box(0,3.69f,5.65f,10.5f,5.88f,.16f,C(0x0b1120));
                g.Box(0,3.7f,5.52f,9.9f,5.2f,.03f,C(0xffffff,255));
            }else{
                g.Box(0,3.7f,8.2f,12,6,.1f,C(0x163355));
                for(int i=0;i<110;i++)
                    g.Box(Sin(i*17.31f)*5.5f,3.95f+Cos(i*8.57f)*2.5f,8,.034f,.045f,.06f,C(0xffecad,240));
                for(int i=0;i<64;i++){
                    float u=i*PI/32;
                    g.Box(2.48f*Cos(u),3.65f+2.48f*Sin(u),7.9f,.18f,.18f,.1f,C(0xffce78,245));
                }
            }
        }

        void Performance(float t){
            for(int i=-2;i<=2;i++){
                float beat=t*2.3f+i*.7f,sway=Sin(beat);
                g.origin=new Vector3(i*1.7f+.38f*sway,.81f,4.54f+.83f*Abs(i));
                g.yaw=180+33*sway+360*SmoothStep(0,1,Repeat(t*.19f,1)*5-3);
                var silk=C(i==0?0xffcc63:i%2==0?0xe34052:0x31cabc,55);
                var skin=C(0xffb98d);
                float h=.91f+.09f*Cos(2*beat);
                g.Cylinder(Vector3.zero,.65f,.012f,C(0x754231),24);
                g.Cylinder(new Vector3(0,h-.32f,0),.52f,.39f,silk,16,.15f);
                g.Cylinder(new Vector3(0,h,0),.135f,.48f,silk,12,.22f);
                g.Cylinder(new Vector3(0,h+.47f,0),.16f,.32f,skin,12);
                g.Cylinder(new Vector3(0,h+.69f,0),.18f,.16f,C(0x35172b),12,.11f);
                for(int s=-1;s<=1;s+=2){
                    Vector3 knee=new Vector3(s*.21f,h*.49f,.12f);
                    g.Beam(new Vector3(.1f*s,h,0),knee,.15f,skin);
                    g.Beam(knee,new Vector3(s*.32f,Max(0,s*sway)*.25f,0),.12f,skin);
                    float a=beat*s;
                    Vector3 elbow=new Vector3(s*(.4f+.12f*Cos(a)),h+.41f+.29f*Sin(a),0);
                    g.Beam(new Vector3(.15f*s,h+.4f,0),elbow,.13f,silk);
                    g.Beam(elbow,elbow+new Vector3(.31f*s*Cos(a),.36f*Sin(a+.65f),.1f),.1f,skin);
                }
            }
            g.origin=default;g.yaw=0;
        }

        void GamingFloor(){
            for(int k=0;k<6;k++){
                Vector3 center=new Vector3(k%3*4.8f-4.8f,0,k<3?-3:3);
                g.Cylinder(center,2.22f,.012f,C(0xca9557),48);
                g.Cylinder(center,2.17f,.02f,C(0x401f39),48);
                g.Cylinder(center,.51f,.71f,C(0x452a27),16,.36f);
                g.Cylinder(center+Vector3.up*.7f,1.16f,.12f,C(0xbf8242),40);
                g.Cylinder(center+Vector3.up*.818f,1.08f,.014f,C(0x117967),40);
                g.Cylinder(center+Vector3.up*.832f,.54f,.01f,C(0xe6bc78),32);
                g.Cylinder(center+Vector3.up*.843f,.525f,.01f,C(0x154e46),32);
                for(int l=0;l<3;l++)
                    g.Cylinder(center+Vector3.up*(4.6f+.19f*l),.66f+.21f*l,.14f,C(0xffce83,240),32);
                g.Cylinder(center+Vector3.up*5,.04f,3,C(0xf3ad51));
                for(int j=0;j<6;j++){
                    g.yaw=j*60;
                    g.origin=places[6*k+j]=center+Quaternion.Euler(0,g.yaw,0)*Vector3.back*1.53f;
                    ClubChair(0x863956);
                }
                g.origin=default;g.yaw=0;
            }
            for(int i=-5;i<=5;i++){
                float x=i*1.22f;
                g.Box(x,1.33f,8,1.1f,2.66f,1,C(0x180f26));
                g.Box(x,1.78f,7.48f,1,1.46f,.08f,C(i%2==0?0xfa356b:0x38aecc,215));
                g.Box(x,1.74f,7.4f,.87f,1.18f,.09f,C(0x381548));
                for(int j=-1;j<=1;j++)g.Box(x+j*.26f,1.8f,7.34f,.18f,.36f,.05f,C(0xffcf62,230));
            }
        }

        void PlayHand(int n,float t,Vector3 seat,float yaw,float reach){
            g.origin=seat;g.yaw=yaw;
            float deal=SmoothStep(0,1,Repeat(t*.26f+n*.13f,1)*6);
            for(int i=0;i<2;i++){
                g.Box(i*.14f-.08f,.863f,1.42f-deal*.74f,.12f,.012f,.19f,C(0xfff7de),i*12);
                g.Box(i*.14f-.08f,.871f,1.42f-deal*.74f,.05f,.006f,.06f,C(i==0?0xc71233:0x1c2437));
            }
            for(int i=0;i<5;i++)
                g.Cylinder(new Vector3(.26f,.84f+.021f*i,.55f+(i==4?.23f*reach:0)),.061f,.021f,C(i%2==0?0xff433d:0xffe7c7),12);
            g.origin=default;g.yaw=0;
        }

        void Gallery(){
            for(int i=0;i<4;i++){
                g.yaw=i*90;
                var axis=Quaternion.Euler(0,g.yaw,0);
                for(int j=0;j<6;j++)places[i*6+j]=axis*new Vector3(-5.5f,0,(j-3)*11/6f);
                for(int j=-1;j<=1;j++){
                    g.origin=axis*new Vector3(i%2==0?-7.27f:-8.23f,2.65f,j*4);
                    g.Box(0,0,0,.19f,3.2f,2.94f,C(0x543826));
                    g.Box(.11f,0,0,.05f,3,2.76f,C(0xfff2dc));
                    g.Box(.15f,0,0,.05f,2.68f,2.45f,C((i+j)%2==0?0x194868:0xe4ac4a));
                    for(int l=0;l<6;l++){
                        float a=i*4+j+l*3.8f;
                        g.Box(.19f+l*.02f,Sin(a)*.75f,Cos(a)*.71f,.018f,.28f+.12f*l,.65f,C(l%3==0?0xe45232:l%3==1?0x22948d:0xffe7ba));
                    }
                    g.Box(.18f,-1.83f,0,.1f,.24f,.49f,C(0xfff5dc));
                }
            }
            g.yaw=0;g.origin=default;
            for(int i=-1;i<=1;i++){
                g.origin=new Vector3(i*3.58f,0,0);
                g.Box(0,.48f,0,1.86f,.96f,1.86f,C(0xfaf6e9));
                g.Box(0,.98f,0,1.62f,.07f,1.62f,C(0x393536));
                for(int j=0;j<28;j++){
                    float a=j*.16f;
                    g.Box(.28f*Sin(a),1.06f+j*(i==0?.139f:.094f),0,1.58f,.15f,.46f,
                        C(i==0?0xc87c32:i>0?0x247776:0x284356),j*(i+2)*6);
                }
            }
            g.origin=default;
        }
    }
}
