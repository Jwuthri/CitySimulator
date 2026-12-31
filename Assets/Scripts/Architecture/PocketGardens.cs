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
                if(g.plants!=null){
                    // Uneven beds against the back edge of the lawn, leaving
                    // the axes, the public seats and the picnic corner open.
                    uint border=(uint)Hash(seed,738+i);
                    for(int n=0;n<10;n++){
                        uint sprig=Geo.Hash(border+(uint)n);
                        var pos=Local(f,3.11f+n*.451f,.06f,7.17f-.035f*(sprig%12));
                        float height=.27f+((sprig>>5)%17)*.025f;
                        if(i==3&&n<6)continue;
                        if((sprig&3)==1)MappedArt.Tuft(g,pos,height,(border&~127u)|(sprig&127),true);
                        else g.plants.Grass(g,pos,height,sprig);
                    }
                }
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

        // Leave the paved annulus clear for pedestrians. Use concentric
        // courses, with radial joints staggered from one course to the next.
        void CourtRing(Vector3 center,float inner,float outer,int stones,float shift,Color32 color,bool joints){
            float step=2*Mathf.PI/stones;
            float gap=joints?.008f/outer:0;
            for(int i=0;i<stones;i++){
                float a=step*(i+shift)+gap,b=step*(i+1+shift)-gap;
                var x=V(Mathf.Sin(a),0,Mathf.Cos(a));var y=V(Mathf.Sin(b),0,Mathf.Cos(b));
                g.Quad(center+x*inner,center+x*outer,center+y*outer,center+y*inner,
                    joints?Shade(color,.89f+.022f*Pick(17113+i+stones,8)):color);
            }
        }

        void WaterCourt()
        {
            int sides=Fine?32:12;
            var limestone=C(0xb9aa90);var joint=C(0x766d5c);var bronze=C(0x48675e);
            GardenDisc(V(0,.085f,0),4.53f,Paving,sides);
            if(Fine){
                GardenDisc(V(0,.091f,0),4.48f,joint,48);
                for(int i=0;i<5;i++){
                    float inner=2.21f+.45f*i;
                    CourtRing(V(0,.102f,0),inner,inner+.443f,40+i*4,.5f*(i%2),
                        i==0||i==4?C(0xa3957f):C(0xc9bfa8),true);
                }
            }
            g.Cylinder(V(0,.085f,0),2.22f,.39f,limestone,sides);
            g.Cylinder(V(0,.472f,0),2.27f,.11f,joint,sides,2.295f);
            // A dark wet waterline inside the coping, and a deeper centre.
            GardenDisc(V(0,.589f,0),1.978f,C(0x467976),sides);
            g.Cylinder(V(0,.59f,0),.62f,.174f,limestone,12,.57f);
            g.Cylinder(V(0,.76f,0),.46f,.98f,Stone,12,.23f);
            g.Cylinder(V(0,1.738f,0),.24f,.426f,limestone,sides,1.041f);
            g.Cylinder(V(0,2.161f,0),1.055f,.112f,Stone,sides);
            GardenDisc(V(0,2.279f,0),.956f,C(0x558682),sides);
            if(!Fine)return;
            CourtRing(V(0,.597f,0),1.969f,2.293f,sides,0,Stone,true);
            CourtRing(V(0,.595f,0),1.895f,1.969f,sides,0,C(0x335754),false);
            g.Cylinder(V(0,.124f,0),2.25f,.065f,joint,sides,2.227f);
            g.Cylinder(V(0,.428f,0),2.225f,.048f,C(0x85765e),sides,2.265f);
            g.Cylinder(V(0,.755f,0),.568f,.082f,Stone,12,.445f);
            g.Cylinder(V(0,1.587f,0),.307f,.11f,bronze,12,.328f);
            g.Cylinder(V(0,1.69f,0),.328f,.117f,Stone,12,.465f);
            g.Cylinder(V(0,2.118f,0),1.01f,.04f,bronze,32,1.056f);
            g.Cylinder(V(0,2.28f,0),.24f,.235f,bronze,12,.106f);
            g.Cylinder(V(0,2.512f,0),.153f,.192f,bronze,12,.016f);
            for(int i=0;i<8;i++){
                float a=Mathf.PI*i/4;
                var dir=V(Mathf.Sin(a),0,Mathf.Cos(a));
                var spout=dir*1.076f+Vector3.up*2.219f;
                g.Beam(spout-dir*.097f,spout,.089f,bronze);
                // Ballistic jets, with individual droplets and broken ripples.
                var last=spout;
                float reach=.44f+.029f*Pick(17231+i,6);
                for(int j=1;j<=9;j++){
                    float t=j/9f;
                    var tip=spout+dir*(reach*t)+Vector3.up*(.34f*t-1.95f*t*t);
                    g.Beam(last,tip,.037f-.016f*t,j%3==0?C(0xb6d2cf):C(0x8cb6b8));
                    last=tip;
                }
                GardenDisc(last,.087f,C(0xa8c7bd),8);
                CourtRing(last,.151f,.167f,14,0,C(0x80a9a3),true);
                CourtRing(last,.247f,.258f,16,.5f,C(0x5c9190),true);
                for(int k=0;k<5;k++){
                    float b=k*2.4f+i;
                    var here=last+V(Mathf.Sin(b)*.096f,.015f+Pick(17133+i*5+k,8)*.012f,Mathf.Cos(b)*.096f);
                    g.Tri(here,here+Vector3.up*.038f,here+dir*.029f,C(0xb9dada));
                }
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
