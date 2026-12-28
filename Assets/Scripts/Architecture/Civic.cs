using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        public void Hospital()
        {
            Yard(Paving);
            var cross = C(0xe73435,157);
            var o = V(0,0,1.61f);
            B(0,6.86f,1.61f,12.82f,13.72f,10.42f,White);
            for (int f=0;f<4;f++)
            {
                float r = f%2==0 ? 5.21f : 6.41f;
                float span = f%2==0 ? 12.82f : 10.42f;
                for (int j=0;j<4;j++)
                {
                    Glaze(o,f,r,span-.69f,j*3.28f+.92f,1.92f,6,.91f,238+j*7);
                    if (Fine) Trim(o,f,0,j*3.28f+.78f,r+.12f,span-.46f,.22f,.32f,Teal);
                }
            }
            Parapet(0,13.76f,1.61f,12.82f,10.42f,White);
            B(-3.1f,7.36f,-3.89f,3.86f,14.72f,2.08f,Teal);
            B(-3.1f,12.41f,-5.03f,2.93f,.84f,.28f,White);
            B(-3.1f,12.41f,-5.04f,.84f,2.93f,.31f,White);
            for(int j=0;j<3;j++)
                Glaze(V(-3.1f,0,-3.89f),0,1.04f,3.41f,j*3.17f+1.04f,1.98f,3,.9f,671+j*5);

            B(2.07f,1.79f,-3.86f,5.71f,3.58f,1.51f,Ivory);
            ShopWindows(2.07f,-4.615f,5.21f,3,White);
            B(2.07f,3.47f,-5.29f,6.13f,.34f,2.82f,cross);
            B(2.07f,3.21f,-6.43f,5.8f,.12f,.15f,Light);
            B(-.48f,1.63f,-6.32f,.21f,3.26f,.21f,White);
            B(4.62f,1.63f,-6.32f,.21f,3.26f,.21f,White);
            Planter(-3.84f,.04f,-6.51f,5.82f,1.62f);
            Tree(-6.21f,-6.08f,5.42f,211);
            Tree(6.48f,-5.06f,4.76f,212);

            // Raised pad is legible in top-down service views.
            g.Cylinder(V(.48f,13.94f,1.58f),4.59f,.43f,White,16);
            g.Cylinder(V(.48f,14.37f,1.58f),4.24f,.034f,cross,16);
            Top(-.68f,14.43f,1.58f,.73f,4.17f,White);
            Top(1.64f,14.43f,1.58f,.73f,4.17f,White);
            Top(.48f,14.43f,1.58f,1.66f,.76f,White);
            if (!Fine) return;
            for (int j=0;j<8;j++)
            {
                float a = j*Mathf.PI*.25f;
                g.Cylinder(V(.48f+4.39f*Mathf.Cos(a),14.37f,1.58f+4.39f*Mathf.Sin(a)),
                           .106f,.21f,Light,5);
            }
            Plant(-4.77f,13.96f,4.81f);
            Plant(-4.77f,13.96f,3.02f);
            for(int j=0;j<7;j++) Top(.57f+j*.51f,.075f,-7.25f,.26f,1.23f,White);
        }

        public void Academy()
        {
            Yard(Lawn);
            Path(0,-5.27f,4.28f,5.46f);
            Path(0,-3.82f,14.14f,1.92f);
            var wall = C(0xf2bc79);
            var tile = C(0xc8543c);
            var o = V(0,0,2.34f);
            B(0,3.36f,2.34f,13.39f,6.72f,8.48f,wall);
            B(0,.29f,2.34f,13.66f,.58f,8.72f,Stone);
            B(0,3.42f,2.34f,13.72f,.28f,8.81f,White);
            for (int f=0;f<4;f++)
            {
                float r = f%2==0 ? 4.24f : 6.695f;
                float span = f%2==0 ? 13.39f : 8.48f;
                for (int j=0;j<2;j++)
                {
                    Glaze(o,f,r,span-.6f,1.14f+j*3.16f,1.95f,f%2==0 ? 7 : 4,.74f,261+j*8);
                    if (Fine) Trim(o,f,0,.97f+j*3.16f,r+.08f,span-.58f,.18f,.27f,Ivory);
                }
            }
            Hip(0,6.75f,2.34f,13.68f,8.81f,2.21f,tile);
            // Bell tower with a clock on each face.
            var bell = V(0,0,-1.78f);
            B(0,5.52f,-1.78f,3.92f,11.04f,3.89f,Stucco);
            B(0,10.84f,-1.78f,4.23f,.32f,4.22f,White);
            B(0,7.83f,-1.78f,4.19f,.29f,4.2f,White);
            for(int f=0;f<4;f++)
                g.Tri(bell+Local(f,-2.26f,11,2.26f),bell+Vector3.up*13.96f,
                      bell+Local(f,2.26f,11,2.26f),tile);
            B(0,14.36f,-1.78f,.16f,1.04f,.16f,Gold);
            for(int f=0;f<4;f++)
            {
                var center = bell+Local(f,0,9.36f,2.01f);
                if (Fine)
                {
                    for(int j=0;j<12;j++)
                    {
                        float a = j*Mathf.PI/6;
                        float b = (j+1)*Mathf.PI/6;
                        var p = center+Local(f,Mathf.Sin(a),Mathf.Cos(a),0);
                        var q = center+Local(f,Mathf.Sin(b),Mathf.Cos(b),0);
                        g.Tri(center,p,q,White);
                        g.Beam(p,q,.12f,Ink);
                    }
                    center += Local(f,0,0,.09f);
                    g.Beam(center,center+Local(f,.49f,.23f,0),.12f,Ink);
                    g.Beam(center,center+Local(f,-.29f,.74f,0),.12f,Ink);
                }
                else Panel(bell,f,0,9.36f,2.04f,1.42f,1.42f,White);
            }

            ShopWindows(0,-3.73f,3.26f,2,Blue);
            B(0,3.36f,-4.12f,4.32f,.37f,1.69f,White);
            B(0,.24f,-4.39f,4.15f,.48f,1.51f,Stone);
            B(0,.13f,-5.3f,4.61f,.26f,.47f,Stone);
            for(int s=-1;s<=1;s+=2)
            {
                B(s*1.74f,1.77f,-4.67f,.27f,3.02f,.27f,White);
                Tree(s*5.73f,-5.84f,6.15f,334+s);
                if (Fine) Bench(V(s*4.57f,.07f,-2.86f),0);
            }
            Flag(-3.29f,0,-6.56f,Blue);
            Glaze(bell,0,1.96f,3.28f,4.36f,2.21f,3,.82f,283);
        }

        void Bench(Vector3 o,int face)
        {
            if(Fine){
                MappedArt.ParkSeat(g,o,Local(face,1,0,0),Local(face,0,0,-1));
                return;
            }
            Trim(o,face,0,.53f,0,2.04f,.13f,.64f,Deck);
            Trim(o,face,0,.88f,-.28f,2.04f,.47f,.1f,Deck);
            for(int i=-1;i<=1;i+=2)
                Trim(o,face,.73f*i,.27f,0,.13f,.54f,.57f,Ink);
        }

        void GardenLamp(float x,float z)
        {
            if(Fine){MappedArt.ParkLantern(g,V(x,0,z));return;}
            B(x,1.52f,z,.14f,3.04f,.14f,Ink);
            g.Cylinder(V(x,2.97f,z),.29f,.58f,Light,5,.43f);
            g.Cylinder(V(x,3.55f,z),.49f,.32f,Ink,5,0);
        }

        void Fountain()
        {
            if(g.Prop(Pick(943,2)==0?"prop/Fountain_Tiered":"prop/Fountain_RoseVase",V(0,.1f,0),0,6.57f,3.85f,6.57f))return;
            var c = C(0x9fe5e0);
            g.Cylinder(V(0,.08f,0),3.56f,.25f,Stone,14);
            g.Cylinder(V(0,.31f,0),3.27f,.48f,Ivory,14);
            g.Cylinder(V(0,.79f,0),2.99f,.025f,Pool,14);
            g.Cylinder(V(0,.81f,0),.65f,1.55f,Stucco,8,.38f);
            g.Cylinder(V(0,1.91f,0),.48f,.68f,Ivory,10,1.44f);
            g.Cylinder(V(0,2.59f,0),1.38f,.038f,Pool,10);
            g.Cylinder(V(0,2.63f,0),.32f,1.11f,c,8,.11f);
            if (!Fine) return;
            for (int i=0;i<8;i++)
            {
                float a = i*Mathf.PI*.25f;
                var v = V(Mathf.Sin(a),0,Mathf.Cos(a));
                g.Beam(v*1.36f+Vector3.up*2.58f,v*1.61f+Vector3.up*2.2f,.089f,c);
                g.Beam(v*1.61f+Vector3.up*2.2f,v*1.72f+Vector3.up*.81f,.091f,c);
            }
        }

        void Gazebo()
        {
            if(g.Prop("prop/GazeboA",V(0,.11f,0),0,6.63f,5.83f,6.63f))return;
            g.Cylinder(V(0,.08f,0),3.52f,.35f,Stone,8);
            g.Cylinder(V(0,.43f,0),3.22f,.19f,Deck,8);
            for(int i=0;i<8;i++)
            {
                float a = i*Mathf.PI/4;
                var v = V(Mathf.Sin(a),0,Mathf.Cos(a));
                g.Cylinder(v*2.83f+Vector3.up*.62f,.13f,2.98f,Ivory,6);
            }
            g.Cylinder(V(0,3.5f,0),3.62f,.29f,Ivory,8);
            g.Cylinder(V(0,3.79f,0),3.64f,1.93f,Teal,8,.57f);
            g.Cylinder(V(0,5.72f,0),.49f,.95f,White,8);
            g.Cylinder(V(0,6.67f,0),.83f,.88f,Teal,8,0);
        }

        public void Garden()
        {
            int type = Pick(330,5);
            Yard(C(0x92be58));
            Path(0,0,2.51f,16);
            Path(0,0,16,2.51f);
            g.Cylinder(V(0,.069f,0),4.63f,.038f,Paving,14);
            if (type<3) Fountain();
            else if (type==3) Gazebo();
            else
            {
                g.Cylinder(V(0,.107f,0),2.89f,.31f,Stone,12);
                g.Cylinder(V(0,.418f,0),2.55f,.024f,Lawn,12);
                Tree(0,0,9.71f,91,.43f);
                if (Fine) for(int i=0;i<10;i++)
                {
                    float a = i*Mathf.PI/5;
                    var toward=V(Mathf.Sin(a),0,Mathf.Cos(a));
                    uint key=(uint)Hash(seed,681+i);
                    g.Blob(toward*1.46f+Vector3.up*.578f,V(.59f,.377f,.57f),i%2==0?Hedge:Pine,key);
                    MappedArt.Tuft(g,toward*2.086f+Vector3.up*.442f,.495f+.039f*(i%3),key,true);
                }
            }

            for(int f=0;f<4;f++)
            {
                var corner = Local(f,5.25f,.05f,5.29f);
                Tree(corner.x,corner.z,5.46f+Pick(123+f,4),157+f);
                var v = Local(f,2.57f,.05f,6.26f);
                Tree(v.x,v.z,3.83f+Pick(125+f,3),211+f);
                if (!Fine) continue;
                var p = Local(f,-5.58f,.05f,2.22f);
                Bench(p,f);
                for(int side=-1;side<=1;side+=2){
                    var end=Local(f,side*4.64f,.029f,7.39f);
                    MappedArt.HedgeRow(g,end,f%2==0?5.5f:.76f,.79f,f%2==0?.76f:5.5f,(uint)Hash(seed,443+f*2+side));
                }
                var light = Local(f,-2.11f,0,4.72f);
                GardenLamp(light.x,light.z);
                for (int k=0;k<4;k++)
                {
                    var blossom=Local(f,3.9f+.714f*k,.034f,3.36f-.225f*(k%2));
                    uint key=(uint)Hash(seed,520+f*4+k);
                    MappedArt.Tuft(g,blossom,.58f+.046f*(k%3),key,true);
                    g.Blob(blossom+Local(f,0,.256f,.72f),V(.56f,.423f,.58f),k%2==0?Hedge:Pine,key);
                }
            }
        }
    }
}
