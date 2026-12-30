using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Same street openings and silhouette at both detail levels. The
        // corner modules stay outside the two 2.4 m pedestrian axes.
        public void PocketGarden()
        {
            int plan=Pick(630,4),turn=Pick(631,4);
            Yard(Lawn);
            Path(0,0,2.4f,16);
            Path(-4.6f,0,6.8f,2.4f);
            Path(4.6f,0,6.8f,2.4f);
            if(plan==0)WaterCourt();
            if(plan==3){
                GardenDisc(V(0,.082f,0),3.36f,C(0x388882),Fine?24:12);
                GardenDisc(V(0,.088f,0),2.96f,C(0xde965c),Fine?24:12);
                g.Prop("prop/Playground",V(0,.093f,0),turn*90,5.71f,3.34f,5.6f);
                if(Fine)for(int j=0;j<6;j++){
                    float z=-6.65f+j*.51f;
                    bool pair=j==1||j==4;
                    for(int k=pair?-1:0;k<=1;k+=2){
                        Top(k*.26f,.092f,z,.49f,.49f,Ivory);
                        Top(k*.26f,.097f,z,.43f,.43f,j%2==0?Teal:Coral);
                    }
                }
            }
            if(plan==1){
                // Circular promenade. Leave the four axes open through the
                // centre and use the islands between the paths for flowers.
                for(int i=0;i<16;i++){
                    float a=i*Mathf.PI/8,b=(i+1)*Mathf.PI/8;
                    var p=V(Mathf.Sin(a),0,Mathf.Cos(a));
                    var q=V(Mathf.Sin(b),0,Mathf.Cos(b));
                    var up=Vector3.up*.074f;
                    g.Quad(up+p*4.54f,up+p*6.1f,up+q*6.1f,up+q*4.54f,Ivory);
                }
            }
            if(plan==2){
                Top(0,.073f,0,6.7f,6.7f,C(0xd68b64));
                Top(0,.08f,0,5.9f,5.9f,Ivory);
                for(int i=0;i<4;i++)
                    g.Tri(V(0,.09f,0),Local(i,1.52f,.09f,1.52f),Local(i,-1.52f,.09f,1.52f),
                        i%2==0?Teal:C(0x8bc4ac));
            }
            for(int i=0;i<4;i++){
                int f=(turn+i)&3;
                if(plan==2&&i==0){ShadeTerrace(f);continue;}
                if(plan==3&&i==0){LilyPond(f);continue;}
                float d=plan==1?5.53f:4.85f+.23f*Pick(673+i,4);
                var tree=Local(f,d,.05f,d);
                Tree(tree.x,tree.z,4.8f+.64f*Pick(677+i,4),681+i);
                if(plan==1||plan==3||i%2==0){
                    var bed=Local(f,plan==1?2.35f:5.65f,.04f,plan==1?2.35f:2.38f);
                    float w=plan==1?1.55f:2.84f;
                    if(Fine)Planter(bed.x,.04f,bed.z,f%2==0?w:1.42f,f%2==0?1.42f:w);
                    else Top(bed.x,.09f,bed.z,f%2==0?w:1.42f,f%2==0?1.42f:w,Hedge);
                    if(Fine)for(int k=-1;k<=1;k++)
                        MappedArt.Tuft(g,bed+Local(f,k*w*.3f,.52f,0),.57f,(uint)Hash(seed,711+i*3+k),true);
                }
                if(!Fine)continue;
                if(plan!=1&&i%2==1)Bench(Local(f,2.02f,.05f,5.32f),f+1);
                if(i==2){
                    var light=Local(f,1.95f,0,6.93f);
                    GardenLamp(light.x,light.z);
                }
            }
        }

        // Paving and water only need the upward-facing fan.
        void GardenDisc(Vector3 o,float radius,Color32 color,int sides)
        {
            var p=o+Vector3.forward*radius;
            for(int i=1;i<=sides;i++){
                float a=i*2*Mathf.PI/sides;
                var next=o+V(Mathf.Sin(a)*radius,0,Mathf.Cos(a)*radius);
                g.Tri(o,p,next,color);
                p=next;
            }
        }

        void WaterCourt()
        {
            // The stone rim leaves over two metres of clear paving all around.
            int sides=Fine?16:8;
            GardenDisc(V(0,.085f,0),4.53f,Ivory,sides);
            g.Cylinder(V(0,.085f,0),2.22f,.42f,Stone,sides);
            GardenDisc(V(0,.523f,0),1.93f,Pool,sides);
            g.Cylinder(V(0,.523f,0),.47f,1.32f,White,6,.21f);
            g.Cylinder(V(0,1.84f,0),.21f,.44f,Ivory,8,1.05f);
            if(!Fine)return;
            GardenDisc(V(0,2.305f,0),.95f,Pool,8);
            for(int i=0;i<4;i++){
                var crest=Local(i,0,2.43f,1.19f);
                g.Beam(Local(i,0,2.29f,.86f),crest,.085f,C(0xaff4ed));
                g.Beam(crest,Local(i,0,.52f,1.41f),.085f,C(0xaff4ed));
            }
        }

        void ShadeTerrace(int f)
        {
            var o=Local(f,4.48f,.07f,4.6f);
            Trim(o,f,0,0,0,5.52f,.085f,4.6f,Paving);
            for(int j=-1;j<=1;j+=2){
                Trim(o,f,j*2.28f,1.49f,1.66f,.18f,3,.18f,Pine);
                Trim(o,f,j*2.28f,1.49f,-1.66f,.18f,3,.18f,Pine);
                if(Fine)Bench(o+Local(f,0,.04f,j*1.37f),j<0?f:f+2);
            }
            Trim(o,f,0,3,0,5.15f,.19f,3.91f,Deck);
            if(Fine)for(int j=-4;j<=4;j++)
                Trim(o,f,j*.57f,3.15f,0,.51f,.14f,4.22f,j%2==0?Ivory:Coral);
        }

        void LilyPond(int f)
        {
            var o=Local(f,4.54f,.04f,4.54f);
            int sides=Fine?14:8;
            g.Cylinder(o,2.76f,.21f,Stone,sides);
            GardenDisc(o+Vector3.up*.228f,2.49f,C(0x349f9e),sides);
            if(!Fine)return;
            for(int j=0;j<5;j++){
                var p=o+Local(f,j*.65f-1.24f,.23f,.77f+.52f*(j%2));
                GardenDisc(p+Vector3.up*.025f,.32f,Hedge,6);
                if(j%2==0)g.Cylinder(p+Vector3.up*.025f,.155f,.2f,C(0xff98a4),5,.046f);
            }
        }
    }
}
