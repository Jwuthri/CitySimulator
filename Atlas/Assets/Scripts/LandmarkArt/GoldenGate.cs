using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Landmarks
    {
        static readonly Color32 Orange=C(0xe14a2b), GateLight=C(0xfe7042),
            GateShade=C(0xa83525), Rope=C(0xc43826);

        static void GoldenGate(Geo g)
        {
            // The roadway and its pedestrian deck are owned by the street
            // graph. The two portals, anchorages and cables all clear its lanes.
            for(int end=-1;end<=1;end+=2)
            {
                float z=end*48;
                g.Box(0,-2.85f,z,20.8f,4.1f,9.24f,Granite);
                g.Box(0,-1.03f,z,20.25f,.88f,8.75f,Limestone);
                g.Box(0,-.09f,z,13.02f,.14f,4.56f,GateShade);
                for(int s=-1;s<=1;s+=2)
                {
                    g.Box(s*7.53f,.18f,z,4.23f,1.58f,6.37f,Granite);
                    g.Box(s*7.53f,.97f,z,4.45f,.41f,6.54f,Sandstone);
                    g.Box(s*7.36f,2.23f,z,3.43f,2.38f,5.41f,GateShade);
                    // Paired recessed flutes break the shafts into setbacks.
                    for(int j=0;j<5;j++)
                    {
                        float y=2.45f+j*8.42f;
                        float x=(7.33f-j*.143f)*s;
                        float width=2.94f-j*.17f;
                        float depth=4.62f-j*.344f;
                        g.Box(x,y+4.19f,z,width,8.48f,depth,Orange);
                        g.Box(x,y+.11f,z,width+.09f,.28f,depth+.09f,GateLight);
                        for(int i=-1;i<=1;i+=2)
                        {
                            g.Box(x,y+4.19f,z+i*(depth*.5f+.04f),width*.39f,8.22f,.13f,GateShade);
                            g.Box(x+i*(width*.5f+.04f),y+4.19f,z,.13f,8.22f,depth*.45f,GateShade);
                            if(g.low) continue;
                            g.Box(x+.26f*width,y+4.15f,z+i*(depth*.5f+.13f),.12f,8.13f,.29f,GateLight);
                            g.Box(x-.26f*width,y+4.15f,z+i*(depth*.5f+.13f),.12f,8.13f,.29f,GateLight);
                        }
                    }
                    g.Box(s*6.76f,44.89f,z,2.62f,.77f,3.78f,GateShade);
                    g.Box(s*6.76f,45.38f,z,2.21f,.38f,3.5f,Orange);
                    g.Box(s*6.76f,45.96f,z,1.31f,.84f,1.86f,GateLight);
                    g.Cylinder(V(s*6.76f,46.38f,z),.28f,.56f,RedLamp,8);
                    g.Box(s*6.54f,.42f,end*93.54f,2.43f,2.55f,4.16f,Granite);
                    g.Box(s*6.54f,1.74f,end*93.54f,2.62f,.28f,4.26f,Limestone);
                }
                for(int j=0;j<5;j++)
                {
                    float h=10.06f+j*8.42f;
                    float depth=2.47f-j*.12f;
                    g.Box(0,h,z,13.54f,1.23f,depth,Orange);
                    g.Box(0,h+.61f,z,13.54f,.16f,depth+.12f,GateLight);
                    g.Box(0,h-.63f,z,13.54f,.18f,depth+.13f,GateShade);
                    for(int s=-1;s<=1;s+=2)
                    {
                        // Haunches under the horizontal portal braces.
                        float x=(6.11f-j*.107f)*s;
                        g.Beam(V(x,h-2.03f,z),V(x-1.73f*s,h-.36f,z),.69f,Orange);
                        g.Box(0,h,z+s*depth*.5f,11.24f,.38f,.13f,GateShade);
                        if(!g.low) for(int k=-4;k<=4;k++)
                            g.Box(k*1.12f,h,z+s*depth*.5f,.13f,1.06f,.19f,GateLight);
                    }
                }
            }

            for(int s=-1;s<=1;s+=2)
            {
                float x=s*6.43f;
                g.Box(x,.05f,0,.41f,.68f,192,Orange);
                g.Box(x,1.18f,0,.26f,.21f,192,GateLight);
                g.Box(x,-1.25f,0,.38f,.26f,192,GateShade);
                Vector3 previous=default;
                int n=g.low ? 48 : 96;
                for(int i=0;i<=n;i++)
                {
                    float z=Lerp(-96,96,i/(float)n);
                    float part=Abs(z)/48;
                    float y=part<1 ? 6.3f+38.71f*part*part :
                                     1.32f+43.69f*Pow(Max(0,2-part),1.22f);
                    var p=V(s*6.76f,y,z);
                    if(i>0)
                    {
                        g.Beam(previous,p,.59f,Rope);
                        if(!g.low) g.Beam(previous+Vector3.up*.21f,p+Vector3.up*.21f,.19f,GateLight);
                    }
                    if(i%2==0 && Abs(Abs(z)-48)>2.9f && Abs(z)<94)
                    {
                        g.Beam(V(x,.19f,z),p,g.low?.19f:.137f,Orange);
                        if(!g.low)
                        {
                            g.Box(p,V(.73f,.74f,.44f),GateShade);
                            g.Box(x,.72f,z,.29f,1.01f,.29f,Orange);
                        }
                    }
                    previous=p;
                }
                if(g.low) continue;
                for(int j=-96;j<96;j+=4)
                {
                    g.Beam(V(x,-1.27f,j),V(x,-.17f,j+2),.18f,Orange);
                    g.Beam(V(x,-.17f,j+2),V(x,-1.27f,j+4),.18f,Orange);
                    if(j%16!=0 || Abs(j)==48 || Abs(j)>89) continue;
                    g.Beam(V(x,.27f,j),V(x,4.29f,j),.14f,Orange);
                    g.Beam(V(x,4.29f,j),V(x-s*1.24f,4.55f,j),.14f,Orange);
                    g.Box(x-s*1.31f,4.5f,j,.69f,.17f,.33f,Lit);
                }
            }
        }
    }
}
