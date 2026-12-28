using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        void TowerColours(Tile t,ref Color32 wall,ref Color32 frame){
            bool fluted=Pick(966,2)==1;
            if(t.style.wall==0)wall=fluted?C(0x28525c):Color32.Lerp(wall,Steel,.38f);
            if(t.style.trim==0)frame=fluted?C(0x384757):C(0x4e697a);
        }

        // The crown is unoccupied plant space. Keep the slab, lobby and
        // inhabited floors in the exact same frame as the floor survey.
        bool Tower(Tile t,Vector3 o,float w,float d,int floors,float pitch,Color32 wall,Color32 frame){
            if(floors<7||Min(w,d)<5.4f)return false;
            bool housing=t.kind==Kind.Homes;
            int type=housing?2:Pick(966,2);
            float top=floors*pitch,x=o.x,z=o.z;
            Color32 rim=housing?Shade(wall,1.07f):type==1?Steel:Ivory;
            if(t.style.middle==Facade.Auto&&t.style.top==Facade.Auto){
                for(int f=0;f<4;f++){
                    float span=(f%2==0?w:d),r=(f%2==0?d:w)*.5f;
                    // Slender blades frame glazed bays. On apartments keep
                    // balcony openings clear and wrap the slab edges instead.
                    if(!housing){
                        int bays=Architecture.Bays(span-.28f);
                        float h=top-pitch;
                        for(int i=0;i<=bays;i++){
                            if(!Fine&&i>0&&i<bays)continue;
                            float u=(span-.28f)*(i/(float)bays-.5f);
                            bool main=i==0||i==bays||type==1&&i%3==0;
                            Trim(o,f,u,pitch+h*.5f,r+.11f,main?.24f:.086f,h,main?.36f:.17f,main?rim:Steel);
                            if(type==1&&Fine&&i<bays)
                                Trim(o,f,u+(span-.28f)/bays*.5f,pitch+h*.5f,r+.12f,.077f,h,.28f,Steel);
                        }
                    }
                    if(type==1){
                        // Recessed glazing between paired metal fins.
                        float h=top-pitch,u=(span-.28f)*(.5f-.5f/Architecture.Bays(span-.28f));
                        for(int s=-1;s<=1;s+=2)
                            Trim(o,f,u+s*.24f,pitch+h*.5f,r+.19f,.103f,h,.42f,rim);
                        continue;
                    }
                    for(int j=housing?3:5;j<floors;j+=housing?3:5){
                        float y=pitch*j;
                        if(Fine)Trim(o,f,0,y,r+.13f,span+.16f,.23f,.37f,rim);
                        else Panel(o,f,0,y,r+.09f,span,.24f,rim);
                    }
                }
            }
            if(housing){
                SkyTerrace(x,z,top,w,d,wall,frame);
                return true;
            }
            B(x,top+.12f,z,w+.16f,.24f,d+.16f,rim);
            Top(x,top+.25f,z,w-.32f,d-.32f,Lead);
            float rise=Clamp(top*.075f,2.2f,5.1f);
            float cw=w*(type==0?.74f:.52f),cd=d*(type==0?.69f:.77f);
            float offset=type==0?0:w*.14f;
            B(x+offset,top+rise*.5f,z,cw,rise,cd,frame);
            B(x+offset,top+rise,z,cw+.18f,.23f,cd+.18f,rim);
            var core=V(x+offset,top,z);
            for(int f=0;f<4;f++){
                float span=f%2==0?cw:cd,r=(f%2==0?cd:cw)*.5f;
                Panel(core,f,0,rise*.54f,r+.02f,span-.61f,rise-.98f,Dark);
                if(Fine)for(int j=0;j<5;j++)
                    Trim(core,f,0,.7f+(rise-1.26f)*j*.25f,r+.079f,span-.55f,.068f,.16f,Steel);
            }
            if(type==0){
                B(x,top+rise*1.23f,z,cw*.61f,rise*.46f,cd*.67f,Steel);
                B(x,top+rise*1.46f,z,cw*.61f+.09f,.16f,cd*.67f+.09f,rim);
                float mast=rise*1.35f;
                g.Cylinder(V(x,top+rise*1.46f,z),.18f,mast,Lead,6,.052f);
                B(x,top+rise*1.46f+mast,z,.17f,.21f,.17f,C(0xec413a,207));
            }else{
                float sx=x+offset-cw*.45f;
                for(int j=0;j<3;j++){
                    float h=rise*(1.69f-j*.23f);
                    B(sx+j*cw*.14f,top+h*.5f,z,.21f,h,cd+.25f,rim);
                }
            }
            return true;
        }

        void SkyTerrace(float x,float z,float top,float w,float d,Color32 wall,Color32 frame){
            B(x,top+.12f,z,w+.16f,.24f,d+.16f,Ivory);
            Top(x,top+.25f,z,w-.32f,d-.32f,Lead);
            // Planted roof terrace, lift room and timber shade frame.
            B(x+w*.19f,top+1.36f,z+d*.15f,w*.39f,2.24f,d*.42f,wall);
            B(x+w*.19f,top+2.54f,z+d*.15f,w*.39f+.22f,.16f,d*.42f+.22f,frame);
            B(x,top+.51f,z-d*.385f,w*.81f,.53f,.58f,Pine);
            B(x,top+.85f,z-d*.385f,w*.8f,.29f,.55f,Hedge);
            float span=Min(w*.34f,6),run=Min(d*.43f,5),cx=x-w*.22f;
            for(int i=-1;i<=1;i+=2)
                for(int j=-1;j<=1;j+=2)B(cx+i*span*.5f,top+1.43f,z+j*run*.5f,.14f,2.39f,.14f,frame);
            for(int j=-1;j<=1;j+=2)B(cx,top+2.63f,z+j*run*.5f,span+.29f,.14f,.17f,frame);
            if(Fine){
                for(int k=0;k<10;k++)B(cx+span*(k/9f-.5f),top+2.75f,z,span*.061f,.11f,run+.32f,Deck);
                Bench(V(cx,top+.26f,z+.32f),0);
            }else B(cx,top+2.73f,z,span+.28f,.13f,run+.32f,Deck);
        }
    }
}
