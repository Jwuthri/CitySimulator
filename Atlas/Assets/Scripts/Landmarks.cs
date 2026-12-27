using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    /// <summary>
    /// Landmark coordinates are local metres around a single map anchor.
    /// Append directly to the district buffers so the landmark shares the
    /// renderer, lighting, shadow and LOD policy of its surroundings.
    /// </summary>
    public static partial class Landmarks
    {
        static readonly Color32
            Limestone=C(0xece0c5), Sandstone=C(0xd6ba8f), Granite=C(0x918a7c),
            Paving=C(0xdad2bd), Lawn=C(0x91b957), Hedge=C(0x478553),
            Slate=C(0x384854), Gold=C(0xe8b659), Glass=C(0x415c6b),
            Lit=C(0xffe9ae,222), RedLamp=C(0xff5135,234);

        public static void Draw(Geo g,int city,int tile)
        {
            switch(city)
            {
                case 1: Eiffel(g,tile);break;
                case 2: GoldenGate(g);break;
                case 3: Liberty(g,tile);break;
                case 4: Westminster(g,tile);break;
            }
        }

        static Vector3 V(float x,float y,float z) => new Vector3(x,y,z);

        // Faces are numbered clockwise from the facade facing -Z.
        static Vector3 Face(int f,float u,float y,float r)
        {
            switch(f&3)
            {
                case 0:return V(u,y,-r);
                case 1:return V(r,y,u);
                case 2:return V(-u,y,r);
                default:return V(-r,y,-u);
            }
        }

        static void Rail(Geo g,Vector3 o,int f,float u,float y,float r,float w,float h,float depth,Color32 c)
        {
            g.Box(o+Face(f,u,y,r),f%2==0 ? V(w,h,depth) : V(depth,h,w),c);
        }

        static void Pane(Geo g,Vector3 o,int f,float u,float y,float r,float w,float h,Color32 c)
        {
            var a=o+Face(f,u-w*.5f,y-h*.5f,r);
            var across=Face(f,w,0,0);
            var up=Vector3.up*h;
            g.Quad(a,a+up,a+up+across,a+across,c);
        }

        // Square stone blocks, sloping roofs and transitions between stages.
        static void Batter(Geo g,Vector3 o,float y,float h,float lower,float upper,Color32 color)
        {
            for(int f=0;f<4;f++)
            {
                var a=o+Face(f,-lower,y,lower);
                var b=o+Face(f,lower,y,lower);
                var c=o+Face(f,-upper,y+h,upper);
                if(upper>0) g.Quad(a,c,o+Face(f,upper,y+h,upper),b,color);
                else g.Tri(a,c,b,color);
            }
            if(upper>0) g.Quad(o+V(-upper,y+h,-upper),o+V(-upper,y+h,upper),
                               o+V(upper,y+h,upper),o+V(upper,y+h,-upper),color);
        }

        static void Lamp(Geo g,Vector3 p)
        {
            g.Cylinder(p,.29f,.67f,Slate,6,.21f);
            g.Cylinder(p+Vector3.up*.63f,.135f,3.34f,Slate,6,.084f);
            g.Cylinder(p+Vector3.up*3.93f,.29f,.68f,Lit,6,.43f);
            g.Cylinder(p+Vector3.up*4.6f,.5f,.41f,Slate,6,0);
        }
    }
}
