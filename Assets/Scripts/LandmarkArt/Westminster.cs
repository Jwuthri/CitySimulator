using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Landmarks
    {
        static readonly Color32 Palace=C(0xd7a662), Honey=C(0xf2c782), Recess=C(0xac7d4e),
            LeadRoof=C(0x355660), ClockBlue=C(0x193e58), Dial=C(0xfff7da,195);

        static void Westminster(Geo g,int seed)
        {
            g.Box(0,.04f,0,43.95f,.19f,43.95f,Paving);
            g.Box(-1.21f,.15f,-7.69f,4.41f,.09f,18.12f,Lawn);
            g.Box(10.22f,.15f,18.88f,17.2f,.12f,3.83f,Lawn);
            g.plants?.Lawn(g,V(-1.21f,.199f,-7.69f),4.41f,18.12f,Lawn);
            g.plants?.Lawn(g,V(10.22f,.214f,18.88f),17.2f,3.83f,Lawn);
            for(int j=0;j<4;j++)
            {
                g.Tree(V(-1.28f,.21f,-14.1f+4.26f*j),5.7f,seed+j);
                g.Tree(V(4.05f+4.08f*j,.22f,18.82f),4.73f,seed+j+6);
                if(!g.low) Lamp(g,V(-17.34f+11.43f*j,.14f,-20.95f));
            }
            Hall(g,V(-10.55f,0,0),15.53f,35.42f,20.48f,4,9);
            Hall(g,V(10.31f,0,8.01f),17.13f,13.9f,16.07f,4,3);
            g.Box(.3f,6.55f,8.04f,9.82f,13.1f,9.22f,Palace);
            g.Box(.3f,13.27f,8.04f,9.89f,.63f,9.47f,LeadRoof);
            ClockTower(g,V(10.52f,0,-9.32f));
        }

        static void Hall(Geo g,Vector3 o,float width,float depth,float h,int nx,int nz)
        {
            g.Box(o+Vector3.up*(h*.5f),V(width,h,depth),Palace);
            g.Box(o+Vector3.up*1.54f,V(width+.64f,3.08f,depth+.64f),Recess);
            g.Box(o+Vector3.up*3.21f,V(width+.86f,.58f,depth+.86f),Limestone);
            g.Box(o+Vector3.up*h,V(width+1.08f,.81f,depth+1.08f),Honey);
            g.Box(o+Vector3.up*(h-.91f),V(width+.56f,.4f,depth+.56f),Recess);
            float top=h+6.25f;
            float x=width*.49f,z=depth*.49f;
            for(int i=0;i<2;i++)
            {
                int f=i*2;
                var a=o+Face(f,-x,h+.25f,z);
                var b=o+Face(f,x,h+.25f,z);
                var c=o+Face(f,0,top,z);
                g.Tri(a,c,b,Palace);
                g.Quad(a,o+Face(f,-x,h+.25f,-z),o+Face(f,0,top,-z),c,LeadRoof);
                g.Beam(a,c,.46f,Honey);
                g.Beam(c,b,.46f,Honey);
                Pane(g,o,f,0,h+2.43f,z+.051f,2.24f,2.31f,Glass);
            }
            g.Box(o+Vector3.up*top,V(.71f,.52f,depth+.31f),Gold);

            for(int f=0;f<4;f++)
            {
                int n=f%2==0 ? nx : nz;
                float r=(f%2==0 ? depth : width)*.5f;
                float w=f%2==0 ? width : depth;
                float pitch=w/n;
                for(int j=0;j<n;j++)
                {
                    float u=(j+.5f)*pitch-w*.5f;
                    float crown=h-2.19f;
                    float low=4.22f;
                    float half=pitch*.281f;
                    float spring=crown-1.73f;
                    Pane(g,o,f,u,(low+spring)*.5f,r+.035f,2*half,spring-low,Glass);
                    var a=o+Face(f,u-half,spring,r+.06f);
                    var b=o+Face(f,u,crown,r+.06f);
                    var c=o+Face(f,u+half,spring,r+.06f);
                    g.Tri(a,b,c,Glass);
                    g.Beam(a,b,.21f,Honey);
                    g.Beam(b,c,.21f,Honey);
                    Rail(g,o,f,u,(low+crown)*.5f,r+.13f,.18f,crown-low,.21f,Honey);
                    Rail(g,o,f,u,low+(spring-low)*.43f,r+.18f,half*2+.21f,.39f,.31f,Palace);
                    Rail(g,o,f,u-pitch*.5f,(h+3)*.5f,r+.14f,.54f,h-3,.72f,Honey);
                    Rail(g,o,f,u,h+.84f,r-.02f,pitch*.64f,1.12f,.91f,Palace);
                    if(g.low) continue;
                    Rail(g,o,f,u,low-.26f,r+.17f,half*2+.49f,.47f,.61f,Honey);
                    Rail(g,o,f,u,low+1.15f,r+.077f,half*1.88f,1.12f,.04f,C(0x718789,99));
                    Rail(g,o,f,u-pitch*.5f,h+.68f,r+.14f,.76f,1.27f,.88f,Honey);
                    g.Cylinder(o+Face(f,u-pitch*.5f,h+1.23f,r+.14f),.46f,1.68f,Honey,5,0);
                }
                Pinnacle(g,o+Face(f,w*.5f,0,r),h+3.45f,1.43f);
            }
        }

        static void Pinnacle(Geo g,Vector3 o,float h,float radius)
        {
            g.Cylinder(o,radius,h,Palace,8);
            g.Cylinder(o+Vector3.up*(h-.34f),radius*1.16f,.64f,Honey,8);
            g.Cylinder(o+Vector3.up*(h+.21f),radius*1.03f,3.29f,LeadRoof,8,0);
            g.Cylinder(o+Vector3.up*(h+3.32f),.14f,1.03f,Gold,6);
            if(!g.low)
            {
                g.Cylinder(o+Vector3.up*(h*.51f),radius*1.06f,.39f,Honey,8);
                g.Cylinder(o+Vector3.up*(h-3.79f),radius*1.09f,.39f,Honey,8);
            }
        }

        static void ClockTower(Geo g,Vector3 o)
        {
            g.Box(o+Vector3.up*29.7f,V(14.6f,59.4f,14.6f),Palace);
            g.Box(o+Vector3.up*1.51f,V(16.94f,3.02f,16.94f),Recess);
            g.Box(o+Vector3.up*3.2f,V(17.31f,.51f,17.31f),Honey);
            for(int level=0;level<5;level++)
            {
                float y=4.05f+level*7.38f;
                g.Box(o+Vector3.up*y,V(15.17f,.71f,15.17f),Recess);
                g.Box(o+Vector3.up*(y+.41f),V(15.4f,.21f,15.4f),Honey);
                for(int f=0;f<4;f++)
                for(int j=-2;j<=2;j++)
                {
                    float u=j*2.45f;
                    Pane(g,o,f,u,y+3.66f,7.34f,1.5f,5.56f,Recess);
                    Pane(g,o,f,u,y+3.66f,7.37f,1.01f,4.93f,level==0 ? Glass : ClockBlue);
                    if(!g.low)
                    {
                        Rail(g,o,f,u,y+3.66f,7.44f,.12f,5.12f,.21f,Palace);
                        Rail(g,o,f,u,y+4.93f,7.46f,1.23f,.17f,.26f,Honey);
                    }
                }
            }
            g.Box(o+Vector3.up*41.63f,V(16.64f,1.49f,16.64f),Recess);
            g.Box(o+Vector3.up*42.49f,V(17.11f,.49f,17.11f),Gold);
            g.Box(o+Vector3.up*51.24f,V(16.28f,17.24f,16.28f),Honey);
            g.Box(o+Vector3.up*59.86f,V(17.39f,.76f,17.39f),Recess);
            g.Box(o+Vector3.up*60.61f,V(18.33f,.83f,18.33f),Honey);
            for(int f=0;f<4;f++)
            {
                for(int j=-2;j<=3;j++)
                    Rail(g,o,f,j*2.45f-1.225f,22.32f,7.53f,.48f,38.18f,.62f,Honey);
                for(int s=-1;s<=1;s+=2)
                {
                    Rail(g,o,f,s*7.18f,22.66f,7.33f,1.03f,39.11f,.92f,Honey);
                    Rail(g,o,f,s*7.76f,51.16f,8.2f,.64f,17.14f,.54f,Gold);
                }
                Clock(g,o+Vector3.up*51.23f,f);
                var tower=o+Face(f,8.26f,60.81f,8.26f);
                Pinnacle(g,tower,4.49f,.89f);
                for(int j=-4;j<=4;j++)
                    Rail(g,o,f,j*1.71f,61.96f,8.49f,.63f,2.16f,.71f,Gold);
            }

            Batter(g,o,61.04f,9.58f,8.64f,4.71f,LeadRoof);
            Batter(g,o,70.55f,.83f,5.24f,5.03f,Gold);
            g.Box(o+Vector3.up*74.1f,V(8.93f,5.62f,8.93f),Slate);
            g.Box(o+Vector3.up*77.12f,V(10.05f,.74f,10.05f),Gold);
            Batter(g,o,77.51f,10.53f,5.14f,.43f,LeadRoof);
            for(int f=0;f<4;f++)
            {
                g.Beam(o+Face(f,8.59f,61.29f,8.59f),o+Face(f,4.62f,70.64f,4.62f),.32f,Gold);
                g.Beam(o+Face(f,5.13f,77.57f,5.13f),o+Face(f,.43f,88.03f,.43f),.27f,Gold);
                for(int j=-3;j<=3;j++)
                {
                    Rail(g,o,f,j*1.29f,74.21f,4.44f,.36f,5.72f,.38f,Gold);
                    if(!g.low)
                        g.Beam(o+Face(f,j*2.15f,61.09f,8.68f),o+Face(f,j*1.17f,70.6f,4.75f),.11f,Granite);
                }
            }
            g.Cylinder(o+Vector3.up*87.71f,.66f,4.64f,Gold,8,.14f);
            g.Cylinder(o+Vector3.up*89.37f,.94f,1.12f,Gold,8,.69f);
            g.Cylinder(o+Vector3.up*92.24f,.22f,.41f,Lit,6);
        }

        static void DialCircle(Geo g,Vector3 o,int f,float r,float depth,Color32 c)
        {
            int n=g.low?24:48;
            Vector3 center=o+Face(f,0,0,depth);
            var previous=center+Vector3.up*r;
            for(int j=1;j<=n;j++)
            {
                float a=j*2*PI/n;
                var next=center+Face(f,r*Sin(a),r*Cos(a),0);
                g.Tri(center,previous,next,c);
                previous=next;
            }
        }

        static void Clock(Geo g,Vector3 o,int f)
        {
            Pane(g,o,f,0,0,8.19f,14.81f,14.84f,ClockBlue);
            DialCircle(g,o,f,7.34f,8.25f,Gold);
            DialCircle(g,o,f,6.84f,8.28f,ClockBlue);
            DialCircle(g,o,f,6.51f,8.31f,Dial);
            for(int j=0;j<60;j++)
            {
                if(g.low && j%5!=0) continue;
                float a=j*PI/30;
                var up=Face(f,Sin(a),Cos(a),0);
                var right=Face(f,Cos(a),-Sin(a),0);
                var basePoint=o+Face(f,0,0,8.42f);
                g.Beam(basePoint+up*(j%5==0?5.03f:6.07f),basePoint+up*6.48f,j%5==0?.34f:.127f,ClockBlue);
                if(j%5!=0 || g.low) continue;
                // Hour cartouches and a gilded outer floral border.
                g.Beam(basePoint+up*5.07f-right*.34f,basePoint+up*5.07f+right*.34f,.16f,ClockBlue);
                g.Beam(basePoint+up*5.94f-right*.34f,basePoint+up*5.94f+right*.34f,.16f,ClockBlue);
                g.Box(basePoint+up*7.02f,V(.31f,.31f,.31f),Limestone);
            }
            for(int s=-1;s<=1;s+=2)
            for(int k=-1;k<=1;k+=2)
            {
                var p=o+Face(f,5.94f*s,5.94f*k,0);
                DialCircle(g,p,f,.99f,8.32f,Gold);
                DialCircle(g,p,f,.59f,8.36f,ClockBlue);
            }
            // A fixed 10:10 display keeps the hands readable at city scale.
            var pivot=o+Face(f,0,0,8.69f);
            g.Beam(pivot+Face(f,.57f,-.39f,0),pivot+Face(f,-3.21f,1.96f,0),.54f,ClockBlue);
            g.Beam(pivot+Face(f,-.74f,-.42f,0),pivot+Face(f,4.41f,2.54f,0),.37f,ClockBlue);
            DialCircle(g,o,f,.51f,9.01f,Gold);
        }
    }
}
