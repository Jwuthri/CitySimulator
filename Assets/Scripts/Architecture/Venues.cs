using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        public void Venue(float w,float d)
        {
            B(0,-.18f,0,w-.12f,.54f,d-.12f,Paving);
            if(design==4){Arena(w,d);return;}
            bool theater=design==5,cinema=design==6,casino=design==7;
            var facade=theater?C(0xb55b48):cinema?C(0x324358):casino?C(0x244052):Ivory;
            var trim=theater?Gold:cinema?C(0xe1443e):casino?C(0xffbe56):Stone;
            float h=casino?16:cinema?9:12;
            float front=-d*.29f;
            B(0,h/2,d*.07f,w*.8f,h,d*.72f,facade);
            B(0,h,d*.07f,w*.83f,.65f,d*.75f,trim);
            B(0,h+.4f,d*.07f,w*.75f,.35f,d*.67f,Lead);
            B(0,2.3f,front,w*.72f,4.5f,.5f,Glass);
            for(int i=-3;i<=3;i++){
                float x=i*w*.11f;
                B(x,2.3f,front-.32f,.26f,4.5f,.25f,Steel);
                if(!cinema&&!casino)
                    g.Cylinder(V(x,.1f,front-d*.092f),w*.016f,h*.76f,Ivory,10);
            }
            if(theater||design==8){
                B(0,h*.78f,front-d*.055f,w*.8f,1,d*.15f,Ivory);
                for(int i=0;i<3;i++)B(0,.19f+i*.15f,front-d*.095f,w*(.84f-i*.035f),.18f,d*(.21f-i*.037f),Stone);
                if(theater){
                    B(0,4.2f,front-d*.085f,w*.39f,.75f,d*.2f,Red);
                    B(0,h+2,d*.18f,w*.57f,4,d*.34f,facade);
                    B(0,h+4,d*.18f,w*.6f,.6f,d*.35f,Lead);
                }else{
                    g.Cylinder(V(0,h+.5f,d*.07f),d*.24f,2,Stone,20);
                    g.Cylinder(V(0,h+2.5f,d*.07f),d*.23f,4,Teal,20,d*.09f);
                    g.Cylinder(V(0,h+6.5f,d*.07f),d*.09f,1,Ivory,12);
                }
            }else{
                B(0,4.4f,front-d*.08f,w*.74f,1,d*.16f,trim);
                B(0,4.4f,front-d*.165f,w*.7f,.56f,.15f,Light);
                if(cinema){
                    for(int i=-1;i<=1;i++){
                        B(i*w*.215f,6.9f,front-.3f,w*.17f,3.5f,.4f,Ivory);
                        B(i*w*.215f,6.9f,front-.55f,w*.15f,3.1f,.18f,i==0?Red:i<0?Blue:Gold);
                    }
                    for(int i=-2;i<=2;i++)B(i*w*.14f,h+1,d*.13f,w*.115f,1.6f,d*.55f,Steel);
                }else{
                    for(int i=0;i<3;i++){
                        B(0,7+i*3,0,w*.82f,.48f,d*.64f,Gold);
                        B(0,h+1+i*2,0,w*(.66f-i*.17f),2,d*(.54f-i*.13f),i==2?Gold:Glass);
                    }
                    for(int i=-1;i<=1;i+=2){
                        g.Cylinder(V(i*w*.36f,0,front),w*.055f,h+2,Glass,12);
                        g.Cylinder(V(i*w*.36f,h+2,front),w*.057f,2,Gold,12,w*.025f);
                    }
                }
            }
        }

        void Arena(float w,float d)
        {
            float pitch=w*.59f,depth=d*.54f;
            B(0,.23f,0,w*.93f,.35f,d*.93f,Lead);
            for(int i=0;i<10;i++)Top((i-4.5f)*pitch/10,.44f,0,pitch/10,depth,i%2==0?C(0x438758):C(0x529862));
            Top(0,.48f,0,.25f,depth,White);
            for(int j=0;j<20;j++){
                float a=j*PI/10,b=(j+1)*PI/10;
                g.Beam(V(Cos(a)*depth*.14f,.52f,Sin(a)*depth*.14f),V(Cos(b)*depth*.14f,.52f,Sin(b)*depth*.14f),.18f,White);
            }
            for(int side=-1;side<=1;side+=2){
                Top(0,.48f,side*depth*.49f,pitch,.28f,White);
                Top(side*pitch*.49f,.48f,0,.28f,depth,White);
                Top(side*pitch*.36f,.48f,0,.25f,depth*.53f,White);
                for(int i=-1;i<=1;i+=2){
                    Top(side*pitch*.425f,.48f,i*depth*.26f,pitch*.13f,.28f,White);
                    B(side*pitch*.49f,1.55f,i*depth*.1f,.22f,2.3f,.22f,White);
                    B(side*w*.43f,8,i*d*.43f,.55f,16,.55f,Steel);
                    B(side*w*.43f,16,i*d*.43f,w*.068f,1.85f,.65f,Light);
                }
                B(side*pitch*.49f,2.7f,0,.22f,.22f,depth*.21f,White);
                for(int i=0;i<6;i++){
                    float height=1.8f+i*1.4f;
                    var seat=i==3?Ivory:i%2==0?Blue:Teal;
                    B(0,height/2,side*d*(.3f+i*.029f),w*.92f,height,d*.03f,seat);
                    B(side*w*(.32f+i*.026f),height/2,0,w*.027f,height,d*.57f,seat);
                }
                B(0,10,side*d*.433f,w*.95f,.72f,d*.13f,Ivory);
                B(side*w*.45f,9.4f,0,w*.08f,.65f,d*.72f,Steel);
            }
        }
    }
}
