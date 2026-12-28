using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    public static partial class Architecture
    {
        public static readonly Vector3 Hub = new Vector3(0,22f,0);

        // Separate mesh, centered on the shaft for animation by the scene.
        public static void Rotor(Geo g)
        {
            var white = C(0xfffdf1);
            var edge = C(0xc2d3da);
            var tip = C(0xf27550);
            for (int j=0;j<3;j++)
            {
                float a = j*Mathf.PI*2/3;
                var axis = new Vector3(Mathf.Sin(a),Mathf.Cos(a),0);
                var width = new Vector3(axis.y,-axis.x,0);
                var depth = Vector3.forward*.075f;
                var root = axis*1.37f;
                var outer = axis*6.61f;
                var end = axis*7.49f;
                g.Beam(Vector3.zero,root,.37f,white);
                var l = root-width*.22f-depth;
                var r = root+width*.69f-depth;
                var l2 = outer-width*.22f-depth;
                var r2 = outer+width*.13f-depth;
                var l3 = end-width*.22f-depth;
                var r3 = end+width*.055f-depth;
                var back = depth*2;
                g.Quad(l,l2,r2,r,white);
                g.Quad(l+back,r+back,r2+back,l2+back,white);
                g.Quad(l2,l3,r3,r2,tip);
                g.Quad(l2+back,r2+back,r3+back,l3+back,tip);
                g.Quad(l,l+back,l3+back,l3,edge);
                g.Quad(r,r2,r2+back,r+back,edge);
                g.Quad(r2,r3,r3+back,r2+back,tip);
                g.Quad(l3,l3+back,r3+back,r3,tip);
                g.Quad(l,r,r+back,l+back,edge);
            }
            g.Blob(new Vector3(0,0,-.12f),new Vector3(.88f,.88f,1.03f),white,226);
        }
    }

    internal readonly partial struct Lot
    {
        public void Energy()
        {
            Yard(Lawn);
            Path(0,0,2.38f,16);
            Top(0,.075f,-4.15f,13.8f,2.41f,Paving);
            Top(0,.074f,1.41f,4.25f,4.52f,Concrete);
            g.Cylinder(V(0,.08f,1.41f),1.84f,.58f,Stone,12);
            g.Cylinder(V(0,.62f,1.41f),1.06f,21.42f,White,12,.55f);
            g.Cylinder(V(0,.6f,1.41f),1.074f,2.78f,Teal,12,.986f);
            g.Cylinder(V(0,21.22f,1.41f),.64f,.48f,Lead,10);
            B(0,22f,1.68f,1.52f,1.45f,3.39f,White);
            B(0,22f,3.18f,1.59f,1.48f,.45f,Teal);
            B(0,22.89f,2.61f,.21f,.39f,.21f,C(0xe75b37,239));

            for(int side=-1;side<=1;side+=2)
            {
                float x = side*4.76f;
                B(x,.76f,-.07f,.42f,1.51f,4.92f,Ink);
                B(x,.57f,-5.87f,.44f,1.08f,.42f,Lead);
                B(x,.62f,4.58f,.44f,1.24f,2.89f,Lead);
                Solar(x,1.24f,-2.12f,3);
                Solar(x,1.01f,-5.98f,1);
                Solar(x,.92f,3.58f,2);
                if (Fine)
                {
                    B(x,.97f,-5.98f,3.28f,.14f,.23f,Lead);
                    B(x,1.1f,4.44f,3.27f,.15f,.23f,Lead);
                }
            }
            B(0,1.31f,5.88f,3.31f,2.61f,3.16f,Stucco);
            B(0,2.58f,5.88f,3.79f,.33f,3.49f,Teal);
            if (Fine)
            {
                Panel(V(0,0,5.88f),0,0,1.08f,1.63f,1.43f,2.02f,Ink);
                if(Architecture.StreetKit){
                    for(int j=-1;j<=1;j+=2){
                        float cx=j*1.13f;
                        for(int k=0;k<7;k++)B(cx,.76f+k*.16f,4.264f,.61f,.069f,.11f,Lead);
                        B(cx,2.13f,4.23f,.5f,.15f,.19f,Light);
                    }
                    B(0,2.21f,4.056f,1.76f,.14f,.64f,Teal);
                    Plant(0,2.76f,5.82f);
                }
                Tree(-6.49f,-3.87f,3.86f,731);
                Tree(6.67f,-3.87f,3.46f,732);
                for(int s=-1;s<=1;s+=2) B(s*7.34f,.49f,0,.48f,.97f,14.33f,Hedge);
            }
        }

        public void Reservoir()
        {
            Yard(Paving);
            // Elevated drinking water tower, with a tapered tank and steel frame.
            var center = V(-2.34f,0,1.66f);
            for(int j=0;j<6;j++)
            {
                float a = j*Mathf.PI/3;
                float b = (j+1)*Mathf.PI/3;
                var p = V(Mathf.Sin(a),0,Mathf.Cos(a));
                var q = V(Mathf.Sin(b),0,Mathf.Cos(b));
                var foot = center+p*3.26f;
                var head = center+p*2.68f+Vector3.up*8.55f;
                g.Beam(foot,head,.52f,Ivory);
                g.Beam(head,center+q*2.68f+Vector3.up*8.55f,.38f,Blue);
                if (Fine)
                {
                    g.Beam(foot,center+q*2.68f+Vector3.up*8.55f,.15f,Steel);
                    g.Beam(head,center+q*3.26f,.15f,Steel);
                }
            }
            g.Cylinder(center,.68f,8.54f,Blue,8);
            g.Cylinder(center+Vector3.up*7.1f,1.44f,2.31f,Ivory,12,4.31f);
            g.Cylinder(center+Vector3.up*9.4f,4.31f,4.74f,Ivory,12);
            g.Cylinder(center+Vector3.up*9.44f,4.38f,.63f,Blue,12);
            g.Cylinder(center+Vector3.up*12.61f,4.36f,1.32f,Blue,12);
            g.Cylinder(center+Vector3.up*13.89f,4.49f,.38f,White,12);
            g.Cylinder(center+Vector3.up*14.23f,4.43f,1.63f,Teal,12,.26f);
            g.Cylinder(center+Vector3.up*15.66f,.51f,.57f,White,8);
            if(Fine&&Architecture.StreetKit){
                // Inspection catwalk, rim posts and two levels of safety rail.
                for(int j=0;j<16;j++){
                    float a=j*Mathf.PI/8,b=(j+1)*Mathf.PI/8;
                    var p=center+V(Mathf.Sin(a)*4.58f,10.06f,Mathf.Cos(a)*4.58f);
                    var q=center+V(Mathf.Sin(b)*4.58f,10.06f,Mathf.Cos(b)*4.58f);
                    g.Beam(p,q,.26f,Lead);
                    g.Beam(p,p+Vector3.up,.064f,Steel);
                    for(int k=1;k<=2;k++)g.Beam(p+Vector3.up*(k*.5f),q+Vector3.up*(k*.5f),.063f,White);
                }
            }

            for(int j=0;j<2;j++)
            {
                var p = V(4.71f,0,4.12f-j*5.85f);
                g.Cylinder(p,2.72f,1.48f,Stone,12);
                g.Cylinder(p+Vector3.up*1.48f,2.43f,.028f,Pool,12);
                g.Beam(p+V(-2.7f,1.65f,0),p+V(2.7f,1.65f,0),.24f,Steel);
                g.Cylinder(p+Vector3.up*1.53f,.42f,.63f,Ink,8);
            }
            B(-2.78f,1.42f,-5.13f,7.72f,2.86f,3.49f,Stucco);
            B(-2.78f,2.95f,-5.13f,7.96f,.28f,3.82f,Blue);
            Glaze(V(-2.78f,0,-5.13f),0,1.76f,6.92f,1.04f,1.28f,3,.72f,67);
            Plant(-4.73f,3.08f,-5.13f);
            Tree(4.85f,-6.17f,5.38f,59);
            if (Fine) Planter(4.75f,0,-6.18f,4.22f,1.63f);
        }

        void Silo(float x,float z,float height,Color32 band)
        {
            int sides = Fine ? 10 : 6;
            g.Cylinder(V(x,0,z),1.4f,height,Steel,sides);
            g.Cylinder(V(x,height,z),1.46f,1.1f,Ivory,sides,.38f);
            g.Cylinder(V(x,height-.99f,z),1.43f,.72f,band,sides);
            if (Fine)
            {
                g.Cylinder(V(x,height*.3f,z),1.43f,.23f,Ink,sides);
                B(x+1.39f,height*.5f,z,.15f,height,.14f,Ink);
                B(x,height+1.08f,z,.66f,.28f,.63f,Ink);
            }
        }

        public void Works(Tile t=default)
        {
            bool tanks = design==3 || design==0 && (level>=3 || Pick(51,3)==1);
            float w = tanks ? 9.18f : 13.32f;
            float x = tanks ? -2.11f : 0;
            float z = 2.1f;
            float h = 3.62f+level*1.13f;
            float front = z-5;
            var siding = Pick(384,2)==0 ? C(0x9aa6ae) : C(0xd2c8b2);
            var trim = Accents[Pick(234,Accents.Length)];
            bool fitted=t.kind==Kind.Industry;
            if(fitted){siding=Skin(t);trim=Frame(t);}
            Yard(Concrete);
            Top(0,.049f,-5.27f,15.32f,4.92f,Lead);
            if(fitted&&Modules(t,x,z,w,10,1,h,true)){
                if(tanks)for(int j=0;j<3;j++)Silo(5.23f,5.36f-3.38f*j,h+2.93f,trim);
                return;
            }
            B(x,h*.5f,z,w,h,10,siding);
            B(x,h-.29f,z,w+.14f,.54f,10.16f,trim);
            if (tanks)
            {
                Silo(5.23f,5.36f,h+2.93f,trim);
                Silo(5.23f,1.98f,h+2.93f,trim);
                Silo(5.23f,-1.4f,h+1.43f,trim);
                B(5.23f,h+3.81f,3.67f,.68f,.34f,3.44f,Ink);
                B(2.32f,h+.78f,5.36f,5.82f,.46f,.46f,Lead);
            }
            int bays = tanks ? 2 : 3;
            float pitch = w/bays;
            for(int j=0;j<bays;j++)
            {
                var o = V(x+pitch*(j-(bays-1)*.5f),0,z);
                Panel(o,0,0,1.82f,5.048f,pitch-.94f,3.61f,Ink);
                Panel(o,0,0,1.82f,5.072f,pitch-1.24f,3.47f,Steel);
                if (!Fine) continue;
                for(int i=0;i<5;i++)
                    Panel(o,0,0,.61f+i*.61f,5.097f,pitch-1.25f,.075f,Lead);
                B(o.x,3.81f,front-.32f,pitch-.23f,.19f,1.07f,trim);
                B(o.x,3.68f,front-.66f,1.44f,.1f,.13f,Light);
                Top(o.x+pitch*.41f,.061f,-5.3f,.112f,4.17f,Gold);
                if(fitted){
                    for(int k=-1;k<=1;k++) Window(o,0,k*.83f,2.19f,5.12f,.73f,.39f,Pane(81+j));
                    for(int k=-1;k<=1;k+=2){
                        float post=o.x+k*(pitch*.5f-.43f);
                        B(post,.49f,front-.44f,.165f,.94f,.165f,Gold);
                        B(post,.75f,front-.44f,.174f,.19f,.174f,Ink);
                    }
                }
            }
            for(int f=1;f<=3;f++)
            {
                float run = f%2==0 ? 5 : w*.5f;
                float span = f%2==0 ? w : 10;
                // Preserve the loading doors on the street side.
                if(fitted && t.style.ground!=Facade.Auto){
                    StyledFloor(t.style.ground,V(x,0,z),f,run,-span*.5f,span*.5f,0,h,13+f,trim);
                    continue;
                }
                Glaze(V(x,0,z),f,run,span-.51f,h-2.17f,1.28f,5,.89f,13);
                if (Fine)
                    for(int i=-2;i<=2;i++)
                        Trim(V(x,0,z),f,i*span*.233f,h*.5f,run+.064f,.21f,h,.18f,Lead);
            }

            if (fitted && t.style.roof!=RoofStyle.Auto)
                StyledRoof(t,x,z,w,10,h,siding,trim);
            else if (design==1||design!=2&&Pick(691,3)!=0)
            {
                // Three sawtooth bays with a north-light strip.
                for (int j=0;j<3;j++)
                {
                    var a = V(x-w*.5f-.09f,h,z-5+j*3.34f);
                    var b = a+V(0,1.56f,3.34f);
                    var c = b-Vector3.up*1.56f;
                    var across = V(w+.18f,0,0);
                    g.Quad(a,b,b+across,a+across,j==0 ? Ivory : Stone);
                    g.Quad(c,c+across,b+across,b,Glass);
                    g.Tri(a,c,b,siding);
                    g.Tri(a+across,b+across,c+across,siding);
                    if (Fine) g.Beam(b,b+across,.18f,White);
                }
            }
            else
            {
                Parapet(x,h,z,w,10,Lead);
                Plant(x+1.48f,h+.17f,4.92f);
                Plant(x-1.48f,h+.17f,4.92f);
                Solar(x-1.72f,h+.18f,-1.26f,3);
                Solar(x+2.09f,h+.18f,-1.26f,3);
            }
            if (level>=2 && design!=2)
            {
                float chimney = h+4.22f+Pick(255,5);
                var p = V(x-w*.31f,h-.14f,5.44f);
                g.Cylinder(p,.81f,chimney-h,Lead,8,.59f);
                for(int j=1;j<=3;j++)
                    g.Cylinder(p+Vector3.up*(chimney-h-j*.61f),.68f,.6f,j==2 ? White : Red,8);
                g.Cylinder(V(p.x,chimney-.11f,p.z),.48f,.05f,Dark,8);
            }
            if (Fine)
            {
                B(5.22f,1.14f,-5.46f,4.18f,2.26f,2.21f,trim);
                B(5.22f,2.26f,-5.46f,4.24f,.09f,2.29f,Shade(trim,.83f));
                for(int i=-3;i<=3;i++)
                    B(5.22f+i*.57f,1.14f,-6.59f,.09f,2.09f,.08f,Shade(trim,.81f));
            }
        }
    }
}
