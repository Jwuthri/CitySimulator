using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        static readonly Color32[] CurtainWalls =
        {
            C(0x4193a5), C(0x427891), C(0x4f8aa8), C(0x59819a),
            C(0x4d9e9c), C(0x547188), C(0x3d85a0), C(0x438eae)
        };

        public void Commerce()
        {
            if (level<=2) Store();
            else if (level==3) Hotel();
            else Tower();
        }

        void ShopWindows(float x,float front,float width,int bays,Color32 color)
        {
            var o = V(x,0,front);
            float w = width/bays;
            for(int j=0;j<bays;j++)
            {
                float u = w*(j-(bays-1)*.5f);
                if (Fine && bays==5 && j==2)
                {
                    Lobby(x,front,.06f,w-.14f,Steel);
                    continue;
                }
                if (Fine && bays==4 && j==2)
                {
                    Lobby(x+u,front,.06f,w-.24f,accent);
                    continue;
                }
                Window(o,0,u,1.56f,.052f,w-.22f,2.68f,Pane(142+j));
                Panel(o,0,u,.35f,.074f,w-.28f,.22f,color);
                if (Fine)
                {
                    if (bays!=3) ShopDisplay(o,u,w-.22f,bays==4,j);
                    Panel(o,0,u,1.52f,.09f,.09f,2.68f,White);
                    Panel(o,0,u,2.36f,.09f,w-.26f,.1f,White);
                }
            }
        }

        // Sun-faded canvas stripes, with a rolled lower hem.
        void Awning(float x,float y,float z,float w,Color32 c)
        {
            int count = Fine ? (int)(w/1.14f)*2+1 : 1;
            float pitch = w/count;
            var up = V(0,.53f,1.21f);
            var across = V(pitch,0,0);
            for(int j=0;j<count;j++)
            {
                var p = V(x-w*.5f+pitch*j,y-.53f,z-1.25f);
                var fabric = j%2==0 ? c : White;
                g.Quad(p,p+up,p+up+across,p+across,fabric);
                g.Quad(p-Vector3.up*.26f,p,p+across,p+across-Vector3.up*.26f,fabric);
            }
        }

        void Store()
        {
            float w = 10.7f+Pick(731,3)*.8f;
            float h = level==1 ? 4.16f : 7.25f;
            var o = V(0,0,1.5f);
            Yard(Paving);
            B(0,h*.5f,1.5f,w,h,9.7f,plaster);
            ShopWindows(0,-3.35f,w-.52f,4,accent);
            B(0,3.55f,-3.47f,w+.16f,.92f,.28f,accent);
            if (level==2)
            {
                Glaze(o,0,4.85f,w-.38f,4.73f,1.64f,4,.67f,23);
                Glaze(o,2,4.85f,w-.38f,4.73f,1.62f,4,.62f,52);
            }
            for (int f=1;f<=3;f+=2)
            {
                Glaze(o,f,w*.5f,8.7f,1.42f,1.38f,3,.62f,61);
                if (level==2) Glaze(o,f,w*.5f,8.7f,4.7f,1.62f,3,.67f,63);
            }

            bool cafe = Pick(666,3)!=0;
            if (cafe)
            {
                Awning(-w*.239f,3.12f,-3.35f,w*.46f,accent);
                Awning(w*.239f,3.12f,-3.35f,w*.46f,accent);
                if (Fine)
                {
                    Top(-3.06f,.054f,-5.8f,5.6f,3.74f,Deck);
                    Parasol(-4.22f,.078f,-5.8f,accent);
                    Parasol(-1.42f,.078f,-5.8f,accent);
                }
            }
            else
            {
                B(0,3.06f,-4.2f,w+.23f,.21f,1.93f,White);
                for (int i=-1;i<=1;i+=2)
                    B(i*(w*.5f-.33f),1.58f,-4.94f,.24f,3.16f,.24f,Ink);
                Planter(-3.58f,.05f,-6.57f,5.29f,1.48f);
            }
            if (Fine)
            {
                RetailFront(w,cafe);
            }
            if (level==2 && Pick(67,4)==0)
                Hip(0,h,1.5f,w,9.7f,1.57f,roof);
            else
            {
                Parapet(0,h,1.5f,w,9.7f,Ivory);
                B(-2.4f,h+.87f,3.35f,3.94f,1.67f,3.36f,Stucco);
                Plant(1.37f,h+.17f,3.81f);
                Plant(3.72f,h+.17f,3.81f);
                if (Pick(601,2)==0) Solar(1.62f,h+.18f,-1.64f,2);
                else if (Fine) Top(0,h+.19f,-.73f,w-3,2.5f,Lead);
            }
            Tree(5.74f,-5.88f,4.46f+Pick(311,3),28);
            if (Fine) Tree(-6.63f,6.21f,4.61f,81);
        }

        void Hotel()
        {
            int floors = Pick(276,3)+4;
            float h = 3.24f+floors*3f;
            float w = 12.43f;
            float z = .86f;
            var o = V(0,0,z);
            var trim = Pick(432,2)==0 ? accent : Ivory;
            Yard(Paving);
            B(0,h*.5f,z,w,h,11,plaster);
            ShopWindows(0,z-5.5f,w-.51f,5,accent);
            B(0,3.18f,z-6.29f,7.46f,.28f,2.44f,trim);
            for(int i=-1;i<=1;i+=2)
                B(i*3.3f,1.56f,z-7.26f,.23f,3.12f,.23f,Stone);
            bool modern = Pick(362,2)==0;
            for (int side=0;side<4;side++)
            {
                float width = side%2==0 ? w : 11;
                float r = (side%2==0 ? 11 : w)*.5f;
                for (int j=0;j<floors;j++)
                {
                    float y = j*3+3.91f;
                    Glaze(o,side,r,width-.65f,y,1.93f,5,modern ? .86f : .62f,243+j*8);
                    if (Fine) Trim(o,side,0,y-.19f,r+.12f,width-.4f,.14f,.34f,Ivory);
                }
                if (!modern) continue;
                for(int s=-1;s<=1;s+=2)
                    Trim(o,side,s*width*.28f,h*.5f+1.7f,r+.26f,.42f,h-2.73f,.58f,trim);
            }
            B(0,3.47f,z,w+.37f,.39f,11.39f,trim);
            Parapet(0,h,z,w,11,trim);
            B(0,h+1.42f,z+1.36f,8.14f,2.78f,5.29f,plaster);
            Glaze(V(0,h,z+1.36f),0,2.65f,7.6f,.53f,1.96f,4,.9f,255);
            B(0,h+2.98f,z+1.36f,8.66f,.32f,5.8f,Ivory);
            Plant(2.26f,h+3.14f,z+1.84f);
            if (Fine)
            {
                Marquee(z-7.51f,3.18f,Pick(315,2)==0?"PALACE HOTEL":"HOTEL LIDO",7.42f);
                Top(0,h+.22f,z-3.14f,10.75f,3.4f,Deck);
                Parasol(-2.52f,h+.25f,z-3,accent);
                Parasol(.46f,h+.25f,z-3,accent);
                Planter(4.48f,h+.26f,z-3.26f,1.31f,2.91f);
            }
            Tree(-5.61f,-6.32f,5.81f,275);
            Tree(5.61f,-6.32f,5.06f,276);
        }

        // Curtain walls with chamfered corners. Every floor has a spandrel
        // and a contiguous ribbon of sky-colored glass, divided into bays.
        void TowerSection(float y,int floors,float w,float d,float bevel,
                          int style,Color32 glass,Color32 belt,int firstFloor)
        {
            const float step = 3.26f;
            float height = step * floors;
            var o = V(0,y,.38f);
            Color32 joints = Shade(glass,.75f);
            for (int f=0;f<4;f++)
            {
                float half = (f%2==0?w:d)*.5f;
                float r = (f%2==0?d:w)*.5f;
                float length = 2*(half-bevel);
                var a = o + Local(f,half-bevel,0,r);
                var b = o + Local(f,half,0,r-bevel);
                var up = Vector3.up*height;
                g.Quad(a,a+up,b+up,b,style==2 ? Ivory : joints);
                g.Tri(o+up,b+up,a+up,belt);
                g.Tri(o+up,a+up,o+up+Local(f,bevel-half,0,r),belt);
                Window(o,f,0,height*.5f,r,length,height,glass);
                // Full-height fins and curtain wall mullions.
                int bays = style==2 ? 4 : 5;
                for (int m=0;m<=bays;m++)
                {
                    float u = length*(m/(float)bays-.5f);
                    if (style==0 && m>0 && m<bays || style==2 && (m==1 || m==3))
                    {
                        if(Fine) Trim(o,f,u,height*.5f,r+.16f,.25f,height+.19f,.46f,belt);
                        else Panel(o,f,u,height*.5f,r+.09f,.25f,height,belt);
                    }
                    else if (Fine)
                        Panel(o,f,u,height*.5f,r+.069f,.112f,height,joints);
                }
                for (int j=0;j<floors;j++)
                {
                    int row = j+firstFloor;
                    float baseY = j*step;
                    float spandrel = style==1 ? .68f : .41f;
                    Panel(o,f,0,baseY+spandrel*.5f,r+.034f,length,spandrel,belt);
                    if (!Fine) continue;
                    Panel(o,f,0,baseY+spandrel+.13f,r+.038f,length,.25f,joints);
                    // A small random set of brighter panes keeps night lights
                    // stochastic without duplicating a facade's full mesh.
                    for (int m=0;m<bays;m++)
                    {
                        int i = Pick(853+f*300+row*8+m,11);
                        if (i<6) continue;
                        float u = length*((m+.5f)/bays-.5f);
                        var c = i==6 ? Shade(glass,.86f) : Color32.Lerp(glass,C(0x96c6d1),.24f);
                        c.a = i>=8 ? (byte)(130+i*8) : (byte)0;
                        Window(o,f,u,baseY+step*.57f,r+.047f,length/bays-.11f,step*.64f,c);
                    }
                }
            }
        }

        // The corner lines of the glass lantern turn as they approach its
        // crown. Floor rings use shared endpoints to keep the shell watertight.
        static Vector3 Turn(Vector3 point, float sin, float cos, float height)
            => V(point.x*cos-point.z*sin,height,.38f+point.z*cos+point.x*sin);

        void Lantern(int floors,Color32 glass)
        {
            float spin = Pick(361,2)==0 ? .98f : -.98f;
            float y = 4.33f;
            float s = 0, c = 1;
            var seam = Shade(glass,.76f);
            // Merge pairs of distant floor rings while preserving the full
            // height and rotation, including the last ring on odd floor counts.
            int stride=Fine?1:2;
            for(int j=0;j<floors;j+=stride)
            {
                int end=Mathf.Min(j+stride,floors);
                float t = (float)end/floors;
                float scale = 1-t*t*.28f;
                float sNext = Mathf.Sin(t*spin)*scale;
                float cNext = Mathf.Cos(t*spin)*scale;
                float top = 4.33f+end*3.26f;
                for(int f=0;f<4;f++)
                {
                    var p = Local(f,-4.31f,0,5.92f);
                    var q = Local(f,4.31f,0,5.92f);
                    var r = Local(f,5.92f,0,4.31f);
                    var a = Turn(p,s,c,y);
                    var b = Turn(q,s,c,y);
                    var d = Turn(r,s,c,y);
                    var aa = Turn(p,sNext,cNext,top);
                    var bb = Turn(q,sNext,cNext,top);
                    var dd = Turn(r,sNext,cNext,top);
                    var sillA = Vector3.Lerp(a,aa,.145f);
                    var sillB = Vector3.Lerp(b,bb,.145f);
                    g.Quad(a,sillA,sillB,b,j%4==0 ? White : Steel);
                    g.Quad(b,bb,dd,d,White);
                    if (Fine)
                    {
                        for(int k=0;k<4;k++)
                        {
                            float u = k*.25f;
                            var pane = Pick(1800+f*130+j*4+k,3)==0
                                ? Color32.Lerp(glass,C(0x9fcad8),.25f) : glass;
                            if (Pick(3700+f*130+j*4+k,3)==0) pane.a=188;
                            g.Quad(Vector3.Lerp(sillA,sillB,u),Vector3.Lerp(aa,bb,u),
                                   Vector3.Lerp(aa,bb,u+.235f),Vector3.Lerp(sillA,sillB,u+.235f),pane);
                            g.Quad(Vector3.Lerp(sillA,sillB,u+.235f),Vector3.Lerp(aa,bb,u+.235f),
                                   Vector3.Lerp(aa,bb,u+.25f),Vector3.Lerp(sillA,sillB,u+.25f),seam);
                        }
                    }
                    else g.Quad(sillA,aa,bb,sillB,glass);
                    if (end!=floors) continue;
                    var center = V(0,top,.38f);
                    g.Tri(center,bb,aa,White);
                    g.Tri(center,dd,bb,White);
                }
                y=top; s=sNext; c=cNext;
            }
            var o = V(0,y,.38f);
            int sides=Fine?12:7;
            g.Cylinder(o,3.94f,2.26f,glass,sides,3.58f);
            g.Cylinder(o+Vector3.up*2.23f,3.79f,.42f,White,sides);
            g.Cylinder(o+Vector3.up*2.64f,2.93f,2.21f,Steel,sides,1.21f);
            g.Cylinder(o+Vector3.up*4.8f,1.21f,.31f,White,sides);
            g.Cylinder(o+Vector3.up*5.08f,.41f,8f,Ivory,8,.11f);
            g.Cylinder(o+Vector3.up*13.04f,.18f,.38f,C(0xff3e32,251),6);
        }

        void Tower()
        {
            int style = Pick(23,4);
            int floors = level==5 ? 14+Pick(591,9) : 7+Pick(591,5);
            int top = style==3 ? 1 : Mathf.Max(2,floors/4);
            int main = floors-top;
            float bevel = style==1 ? 2.28f : style==2 ? 1.18f : .44f;
            float w = 11.98f;
            float d = 11.54f;
            float h = 4.33f+floors*3.26f;
            var glass = CurtainWalls[Pick(316,CurtainWalls.Length)];
            var belt = style==1 ? C(0xd0e6e5) : style==3 ? Ink : White;
            Yard(Paving);
            B(0,2.14f,.38f,12.49f,4.28f,11.99f,Ink);
            ShopWindows(0,-5.62f,12.26f,5,Teal);
            B(0,3.45f,-6.48f,7.84f,.27f,2.4f,belt);
            B(0,4.06f,.38f,13.2f,.57f,12.7f,belt);
            if (Fine)
            {
                Marquee(-7.68f,3.45f,style==0?"PLAZA":style==1?"ATLAS":style==2?"NOVA":"ORBIT",7.82f);
                for(int j=0;j<=5;j++) B((j-2.5f)*2.452f,1.9f,-5.68f,.22f,3.74f,.32f,belt);
                Planter(-4.93f,.055f,-6.94f,3.45f,1.3f);
                Planter(4.93f,.055f,-6.94f,3.45f,1.3f);
                Tree(5.76f,-6.85f,4.61f,334);
            }
            if (level==5 && style==3)
            {
                Lantern(floors,Color32.Lerp(glass,C(0x38a6bb),.43f));
                return;
            }

            // The crown steps back from a sky terrace, with differing widths,
            // vertical blades or a rooftop lantern depending on the architect.
            TowerSection(4.33f,main,w,d,bevel,style,glass,belt,0);
            float ledge = 4.33f+main*3.26f;
            float cut = style==0 ? 1.42f : style==3 ? 3.44f : 2.59f;
            TowerSection(ledge,top,w-cut,d-cut,bevel*.7f,style,glass,belt,main);
            if (style==1)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    B(4.86f*s,ledge+.34f,.38f,.81f,.63f,6.86f,Hedge);
                    B(0,ledge+.34f,.38f+4.81f*s,6.47f,.63f,.82f,Hedge);
                }
                g.Cylinder(V(0,h,.38f),3.79f,1.98f,Glass,12,2.83f);
                g.Cylinder(V(0,h+1.97f,.38f),2.98f,.26f,belt,12);
                g.Cylinder(V(0,h+2.21f,.38f),2.72f,1.94f,Steel,12,1.52f);
            }
            else if (style==2)
            {
                // Sloping paired fins rise above the roof.
                for(int s=-1;s<=1;s+=2)
                {
                    float x = 4.06f*s;
                    g.Beam(V(x,h+1.71f,-3.42f),V(x,h+7.69f,4.32f),.54f,White);
                    B(x,h+3.63f,4.32f,.54f,7.86f,.54f,White);
                    B(x,h+.81f,-3.42f,.54f,1.83f,.54f,White);
                }
                B(0,h+1.38f,.91f,6.44f,2.78f,5.89f,Lead);
                B(0,h+2.87f,.91f,6.58f,.23f,6.02f,Ivory);
                g.Beam(V(-4.1f,h+7.69f,4.32f),V(4.1f,h+7.69f,4.32f),.53f,White);
            }
            else
            {
                B(0,h+1.42f,.38f,6.98f,2.92f,6.12f,style==0 ? Steel : glass);
                B(0,h+2.88f,.38f,7.16f,.31f,6.33f,belt);
                B(0,h+3.42f,.38f,4.96f,.91f,3.78f,Lead);
            }
            if (level==5 || style==0)
            {
                float spire = 6+Pick(291,7);
                g.Cylinder(V(0,h+2,.38f),.28f,spire,White,6,.09f);
                g.Cylinder(V(0,h+spire+2,.38f),.21f,.41f,C(0xff402d,255),6);
            }
            if (Fine && style!=1)
            {
                Plant(2.48f,h+.08f,-3.31f);
                Plant(-2.48f,h+.08f,-3.31f);
            }
        }
    }
}
