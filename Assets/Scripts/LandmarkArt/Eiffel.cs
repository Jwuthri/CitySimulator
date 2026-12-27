using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Landmarks
    {
        // Segmented iron legs splay towards four stone foundation pads.
        // Values describe the centre line and the half width at each level.
        static readonly float[] ParisHeight={1.6f,5.8f,10.1f,14.2f,18.6f,23.1f,27.4f,31.9f,36.4f};
        static readonly float[] ParisRadius={16.23f,14.69f,13.24f,11.83f,10.61f,9.26f,8.02f,6.99f,6.13f};
        static readonly float[] ParisWidth={2.86f,2.75f,2.67f,2.56f,2.44f,2.25f,2.04f,1.85f,1.71f};
        static readonly Color32 Iron=C(0x85513c), Copper=C(0xad6845), Rust=C(0x724a3d),
            Gilt=C(0xd69455), ParisGlass=C(0x445761,80);

        static void Eiffel(Geo g,int seed)
        {
            g.Box(0,.035f,0,43.94f,.19f,43.94f,Paving);
            g.Cylinder(V(0,.141f,0),11.5f,.058f,Granite,24);
            g.Cylinder(V(0,.203f,0),10.71f,.032f,Limestone,24);
            g.Cylinder(V(0,.239f,0),6.63f,.022f,Sandstone,20);
            g.Cylinder(V(0,.265f,0),5.63f,.028f,Limestone,20);
            for(int f=0;f<4;f++)
            {
                var foot=Face(f,16.23f,0,16.23f);
                g.Box(foot+Vector3.up*.43f,V(8.77f,.86f,8.77f),Granite);
                Batter(g,foot,.84f,1.3f,4.04f,3.45f,Sandstone);
                g.Box(foot+Vector3.up*2.12f,V(7.31f,.43f,7.31f),Iron);
                for(int side=-1;side<=1;side+=2)
                {
                    Rail(g,Vector3.zero,f,side*7.61f,.176f,18.26f,7.09f,.078f,6.53f,Lawn);
                    if(g.plants!=null){
                        bool alongX=f%2==0;
                        g.plants.Lawn(g,Face(f,side*7.61f,.219f,18.26f),alongX?7.09f:6.53f,alongX?6.53f:7.09f,Lawn);
                        g.plants.Row(g,Face(f,side*7.63f,.11f,21.23f),alongX?7.18f:.76f,.74f,alongX?.76f:7.18f,(uint)(f*2+side+1));
                    }else Rail(g,Vector3.zero,f,side*7.63f,.48f,21.23f,7.18f,.74f,.76f,Hedge);
                    g.Tree(Face(f,side*8.36f,.23f,18.6f),5.83f,seed+31*f+side);
                    if(!g.low) Lamp(g,Face(f,side*4.72f,.21f,15.48f));
                }
                // Primary columns at the corners of each latticed pier.
                for(int i=0;i<ParisHeight.Length-1;i++)
                {
                    float a=ParisRadius[i], b=ParisRadius[i+1];
                    float hw=ParisWidth[i], nw=ParisWidth[i+1];
                    float y=ParisHeight[i], top=ParisHeight[i+1];
                    var p=Face(f,a,y,a); var q=Face(f,b,top,b);
                    for(int face=0;face<4;face++)
                    {
                        var bl=p+Face(face,-hw,0,hw);
                        var br=p+Face(face,hw,0,hw);
                        var tl=q+Face(face,-nw,0,nw);
                        var tr=q+Face(face,nw,0,nw);
                        g.Beam(bl,tl,.68f,Copper);
                        g.Beam(tl,tr,.34f,Iron);
                        g.Beam(bl,tr,.29f,Iron);
                        if(!g.low || face==f || face==((f+1)&3))
                            g.Beam(br,tl,.27f,Copper);
                        if(g.low) continue;
                        var mid=Vector3.Lerp(bl,tr,.5f);
                        g.Beam((tl+tr)*.5f,mid,.16f,Gilt);
                        g.Beam((bl+br)*.5f,mid,.16f,Copper);
                    }
                    // Enclosed lift shaft set back from the iron.
                    g.Beam(p,q,1.29f,Rust);
                }
                ParisArch(g,f);
            }
            ParisDeck(g,18.45f,13.97f);
            ParisDeck(g,36.74f,8.66f);
            g.Cylinder(V(0,37,0),1.57f,48.6f,Rust,8,.68f);
            int bays=g.low ? 10 : 16;
            for(int i=0;i<bays;i++)
            {
                float a=i/(float)bays,b=(i+1f)/bays;
                float bottom=37.4f+47.35f*a,top=37.4f+47.35f*b;
                float w=2.13f+5.09f*Pow(1-a,2.17f),n=2.13f+5.09f*Pow(1-b,2.17f);
                for(int f=0;f<4;f++)
                {
                    var bl=Face(f,-w,bottom,w); var br=Face(f,w,bottom,w);
                    var tl=Face(f,-n,top,n); var tr=Face(f,n,top,n);
                    g.Beam(bl,tl,.57f,Copper);
                    g.Beam(bl,tr,.23f,Iron);
                    g.Beam(br,tl,.23f,Iron);
                    g.Beam(tl,tr,.29f,Copper);
                    if(g.low) continue;
                    g.Beam((bl+br)*.5f,(tl+tr)*.5f,.21f,Gilt);
                    g.Beam(Vector3.Lerp(bl,tl,.5f),Vector3.Lerp(br,tr,.5f),.13f,Rust);
                    if(i%3==0) g.Box(tr,V(.36f,.48f,.36f),Lit);
                }
            }
            ParisDeck(g,85,3.75f);
            g.Box(0,86.69f,0,5.47f,1.62f,5.47f,ParisGlass);
            g.Box(0,87.62f,0,6.27f,.48f,6.27f,Copper);
            Batter(g,Vector3.zero,87.83f,2.44f,2.74f,1.21f,Iron);
            g.Cylinder(V(0,90,0),1.41f,1.4f,Gilt,12);
            g.Cylinder(V(0,91.31f,0),.64f,4.25f,Iron,10,.36f);
            g.Cylinder(V(0,95.48f,0),.32f,6.18f,Copper,8,.14f);
            for(int j=0;j<4;j++) g.Cylinder(V(0,92.3f+j*1.43f,0),.93f-j*.13f,.2f,Gilt,8);
            g.Cylinder(V(0,101.54f,0),.24f,.63f,RedLamp,8);
        }

        static void ParisArch(Geo g,int f)
        {
            // An inset open spandrel follows the curve of the four legs.
            int count=g.low ? 12 : 24;
            Vector3 prev=default, outer=default;
            for(int j=0;j<=count;j++)
            {
                float a=(j/(float)count-.5f)*PI;
                float x=14.68f*Sin(a);
                float y=3.27f+12.12f*Cos(a);
                float r=18.91f-.313f*y;
                var p=Face(f,x,y,r);
                var q=Face(f,x*1.046f,y+1.07f,r-.19f);
                if(j>0)
                {
                    g.Beam(prev,p,.59f,Iron);
                    g.Beam(outer,q,.31f,Copper);
                    if(!g.low) g.Beam(prev,q,.17f,Gilt);
                }
                if(j%2==0) g.Beam(p,q,.23f,Iron);
                if(Abs(x)<10.8f)
                {
                    var top=Face(f,x,18f,13.54f);
                    g.Beam(q,top,.25f,Copper);
                    if(!g.low) g.Beam(q,top+Face(f,1.4f,0,0),.14f,Iron);
                }
                prev=p; outer=q;
            }
        }

        static void ParisDeck(Geo g,float y,float half)
        {
            var o=Vector3.zero;
            g.Box(0,y,0,half*2,.77f,half*2,Iron);
            g.Box(0,y+.36f,0,half*2+.26f,.22f,half*2+.26f,Gilt);
            for(int f=0;f<4;f++)
            {
                Rail(g,o,f,0,y-.54f,half-.26f,half*2,.65f,.66f,Rust);
                Rail(g,o,f,0,y+1.18f,half-.27f,half*2,.16f,.17f,Copper);
                Rail(g,o,f,0,y+.95f,half*.67f,half*.93f,1.14f,1.87f,ParisGlass);
                Rail(g,o,f,0,y+1.57f,half*.67f,half*.99f,.19f,2.13f,Copper);
                int n=CeilToInt(half);
                for(int j=-n;j<=n;j++)
                {
                    float u=(half-.28f)*j/n;
                    if(!g.low) Rail(g,o,f,u,y+.81f,half-.27f,.085f,.75f,.095f,Iron);
                    if(j%2==0) Rail(g,o,f,u,y-.38f,half+.085f,.28f,.3f,.11f,Lit);
                }
            }
        }
    }
}
