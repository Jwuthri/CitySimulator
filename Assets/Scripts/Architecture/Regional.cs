using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static readonly Color32[] ParisStones={
            C(0xead4b2),C(0xeadfc7),C(0xebcda6),C(0xf0dfbb),C(0xe2cfb3)
        };
        static readonly Color32[] LondonBrick={
            C(0xbc6d4f),C(0xc17a55),C(0x9d5543),C(0xc79a68),C(0xab6046),C(0xb48966)
        };
        static readonly Color32[] LondonDoors={
            C(0x204556),C(0x174e42),C(0xae302b),C(0x156d77),C(0x344366),C(0xf4ac40)
        };

        // Zinc mansard with dormers on the boulevard and courtyard elevations.
        public void ParisBlock()
        {
            int n=3+Pick(319,2);
            float cornice=4.14f+3.17f*n;
            var wall=ParisStones[Pick(426,ParisStones.Length)];
            Color32 zinc=Pick(127,3)==0 ? C(0x66798a) : C(0x4b6074);
            var o=Vector3.zero;
            const float w=14.91f,d=11.82f,front=d*.5f;

            Yard(Paving);
            B(0,1.99f,0,w+.15f,3.98f,d+.15f,Shade(wall,.89f));
            B(0,(cornice+3.97f)*.5f,0,w,cornice-3.97f,d,wall);
            B(0,4.02f,0,w+.51f,.39f,d+.48f,White);
            B(0,cornice-.27f,0,w+.55f,.25f,d+.53f,Stone);
            B(0,cornice,0,w+.82f,.31f,d+.88f,Ivory);

            // Boutique windows and carriage door, with contrasting fabric awnings.
            for(int i=-2;i<=2;i++)
            {
                float x=i*2.85f;
                Panel(o,0,x,1.92f,front+.131f,2.42f,3.34f,i==0?Pine:Pane(51+i));
                if(!Fine) continue;
                Panel(o,0,x,1.92f,front+.17f,.105f,3.34f,i==0?Gold:Lead);
                Panel(o,0,x,2.82f,front+.17f,2.41f,.12f,i==0?Gold:White);
                if(i==0) Panel(o,0,x,3.15f,front+.2f,2.17f,.46f,Glass);
            }
            if(Fine)
            {
                Awning(-4.26f,3.56f,-front-.09f,5.31f,accent);
                Awning(4.26f,3.56f,-front-.09f,5.31f,accent);
                for(int j=-1;j<=1;j+=2)
                {
                    B(j*1.37f,2.52f,-front-.26f,.21f,.48f,.27f,Light);
                    B(j*4.26f,3.79f,-front-.285f,5.42f,.56f,.16f,Pine);
                    StoreSign(j*4.26f,3.79f,-front-.38f,j<0?"CAFE":"PAIN",.088f);
                    Panel(o,0,j*.16f,1.61f,front+.19f,.075f,.47f,Gold);
                }
            }

            for(int f=0;f<4;f++)
            {
                bool longFace=f%2==0;
                float r=longFace ? front : w*.5f;
                float span=longFace ? w : d;
                int count=longFace ? 5 : 4;
                if(f!=0) Glaze(o,f,r+.077f,span-1.19f,.85f,2.22f,count,.67f,272);
                for(int j=0;j<n;j++)
                {
                    float y=4.31f+3.17f*j;
                    float pitch=(span-.91f)/count;
                    bool terrace=longFace && (j==0 || j==n-1);
                    for(int k=0;k<count;k++)
                    {
                        float u=(k-(count-1)*.5f)*pitch;
                        Window(o,f,u,y+1.36f,r+.04f,1.57f,2.23f,Pane(298+j*8+f*53+k));
                        if(!Fine) continue;
                        Panel(o,f,u,y+1.36f,r+.068f,.086f,2.24f,Ivory);
                        Panel(o,f,u,y+1.97f,r+.069f,1.56f,.087f,Ivory);
                        if(longFace)
                        {
                            Trim(o,f,u,y+2.57f,r+.12f,1.94f,.19f,.31f,Ivory);
                            if(!terrace)
                            {
                                Trim(o,f,u,y+.23f,r+.15f,1.86f,.15f,.39f,Ivory);
                                Panel(o,f,u,y+.58f,r+.34f,1.69f,.33f,Ink);
                            }
                        }
                    }
                    if(!terrace) continue;
                    Trim(o,f,0,y+.03f,r+.46f,w+.01f,.23f,1.18f,Ivory);
                    Panel(o,f,0,y+.59f,r+1.04f,w-.07f,.39f,Ink);
                    if(!Fine) continue;
                    Trim(o,f,0,y+.99f,r+1.04f,w,.097f,.094f,Dark);
                    Trim(o,f,0,y+.28f,r+1.04f,w,.071f,.083f,Ink);
                    for(int k=-16;k<=16;k++)
                        Panel(o,f,k*.454f,y+.59f,r+1.059f,.081f,.81f,Dark);
                    if(Pick(540+f+j,3)!=0)
                        Trim(o,f,2.57f,y+.89f,r+.75f,1.64f,.42f,.55f,Hedge);
                }
                float hw=(longFace ? w : d)*.5f+.24f;
                float run=r+.24f;
                const float bevel=1.64f;
                g.Quad(Local(f,-hw,cornice,run),Local(f,-hw+bevel,cornice+3.39f,run-bevel),
                       Local(f,hw-bevel,cornice+3.39f,run-bevel),Local(f,hw,cornice,run),zinc);
                if(!longFace) continue;
                for(int j=-1;j<=1;j++)
                {
                    float u=j*3.84f;
                    if(Fine)
                    {
                        Trim(o,f,u,cornice+1.19f,r-.27f,1.49f,1.96f,1.51f,Stucco);
                        Trim(o,f,u,cornice+2.21f,r-.29f,1.73f,.21f,1.71f,Lead);
                    }
                    else Panel(o,f,u,cornice+1.21f,r+.48f,1.51f,2,Ivory);
                    Panel(o,f,u,cornice+1.21f,r+.52f,1.05f,1.56f,Glass);
                }
            }
            Top(0,cornice+3.39f,0,w-2.8f,d-2.8f,Lead);
            if(Fine) B(0,cornice+3.47f,0,w-2.94f,.14f,.18f,Steel);
            for(int s=-1;s<=1;s+=2)
            {
                B(5.51f*s,cornice+3.86f,1.53f*s,1.17f,2.47f,2.21f,wall);
                B(5.51f*s,cornice+5.04f,1.53f*s,1.29f,.21f,2.33f,Stone);
                if(Fine) for(int j=-1;j<=1;j++)
                    g.Cylinder(V(5.51f*s,cornice+5.13f,1.53f*s+j*.63f),.218f,.67f,C(0xb26243),6);
            }
        }

        public void LondonTerrace()
        {
            const float center=1.03f,width=15.11f,depth=9.44f,front=center-depth*.5f;
            int floors=level==1 ? 2 : 3;
            float h=3.04f*floors+.29f;
            var brick=LondonBrick[Pick(733,LondonBrick.Length)];
            var slate=Pick(46,3)==0?C(0x595868):C(0x3e5265);
            bool bays=Pick(252,4)!=0;
            Yard(Lawn);
            Top(0,.05f,6.42f,15.43f,1.34f,Stone);
            B(0,h*.5f,center,width,h,depth,brick);
            B(0,.26f,center,width+.071f,.49f,depth+.09f,Shade(brick,.72f));
            B(0,h-.17f,center,width+.21f,.28f,depth+.21f,Stucco);
            Gable(0,h,center,width,depth,2.07f,slate,brick,true);

            for(int house=-1;house<=1;house++)
            {
                float x=house*(width/3);
                float door=x-1.39f;
                var color=LondonDoors[Pick(912+house,LondonDoors.Length)];
                var o=V(x,0,front);
                Path(door,-5.72f,1.42f,4.56f);
                Panel(o,0,-1.39f,1.55f,.074f,1.42f,2.75f,White);
                Panel(o,0,-1.39f,1.38f,.104f,1.12f,2.45f,color);
                if(Fine)
                {
                    Panel(o,0,-1.39f,2.22f,.13f,.83f,.49f,Glass);
                    Panel(o,0,-1.39f,1.06f,.14f,.46f,.099f,Gold);
                    Panel(o,0,-1.02f,1.43f,.14f,.1f,.14f,Gold);
                    B(door,.16f,front-.34f,1.54f,.31f,.68f,Stone);
                    B(door,2.93f,front-.11f,1.72f,.21f,.52f,White);
                    B(door+.77f,2.11f,front-.14f,.15f,.26f,.17f,Light);
                }

                for(int j=0;j<floors;j++)
                {
                    float y=3.04f*j;
                    Glaze(V(x,0,center),2,depth*.5f,4.57f,y+.91f,1.71f,2,.6f,72+j*8+house*3);
                    if(j>0) Sash(o,-1.39f,y+.87f,0,1.13f,146+house*3+j);
                    if(bays && j==0) BayWindow(o,house);
                    else Sash(o,.91f,y+.87f,0,1.52f,311+house*3+j);
                }
                B(x+.79f,.43f,-7.47f,3.33f,.83f,.59f,brick);
                if(Fine)
                {
                    B(x+.79f,.88f,-7.47f,3.41f,.14f,.71f,Stucco);
                    B(x+.74f,.54f,-6.51f,2.82f,1.05f,1.09f,Hedge);
                    B(x-2.32f,.58f,-7.43f,.46f,1.16f,.51f,brick);
                    B(x-2.32f,1.14f,-7.43f,.52f,.17f,.59f,Stone);
                    B(x-2.42f,.32f,-5.72f,.139f,.62f,3.37f,Ink);
                }
            }
            // Continuous ridge, party-wall firebreaks and paired clay chimney pots.
            for(int s=-1;s<=1;s+=2)
            {
                float x=s*width/6;
                B(x,h+1.79f,center,.92f,3.28f,1.56f,brick);
                B(x,h+3.45f,center,1.03f,.22f,1.74f,Stone);
                if(Fine)
                {
                    for(int j=-1;j<=1;j+=2)
                    {
                        g.Cylinder(V(x,h+3.55f,center+.39f*j),.24f,.68f,C(0xa66043),6);
                        g.Beam(V(x,h,center+j*(depth*.5f+.16f)),V(x,h+2.26f,center),.21f,Lead);
                    }
                    Glaze(V(0,0,center),s<0?3:1,width*.5f,7.43f,h-2.36f,1.62f,2,.32f,42);
                }
            }
            if(Pick(576,3)!=0) Tree(5.91f,-5.86f,4.68f,735);
        }

        void Sash(Vector3 o,float u,float y,float depth,float w,int tag)
        {
            if(Fine)
            {
                Panel(o,0,u,y+.87f,depth+.055f,w+.23f,1.97f,Ivory);
                Trim(o,0,u,y-.13f,depth+.102f,w+.42f,.15f,.34f,Stucco);
                Trim(o,0,u,y+1.87f,depth+.071f,w+.38f,.21f,.21f,White);
                Panel(o,0,u,y+.88f,depth+.11f,w,.085f,White);
            }
            Window(o,0,u,y+.87f,depth+.083f,w,1.74f,Pane(tag));
        }

        void BayWindow(Vector3 o,int house)
        {
            var c=o+V(.88f,0,-.68f);
            B(c.x,1.61f,c.z,2.36f,3.07f,1.42f,Stucco);
            B(c.x,3.18f,c.z,2.63f,.21f,1.66f,Lead);
            Sash(c,0,.84f,.71f,1.68f,471+house);
            if(!Fine) return;
            Panel(c,0,0,1.71f,.84f,.088f,1.74f,White);
            for(int f=1;f<=3;f+=2)
                Panel(c,f,0,1.71f,1.22f,.88f,1.74f,Glass);
        }
    }
}
