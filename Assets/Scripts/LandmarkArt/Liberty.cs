using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class Landmarks
    {
        static readonly Color32 Patina=C(0x5fafa0), Verdigris=C(0x46988c), Bronze=C(0x307369),
            GreenLight=C(0x82c6af), Fold=C(0x378479), Shadow=C(0x295d59);

        // Elliptical sculpture sections. A shared angular function makes the
        // folds of the fabric flow continuously across the individual rings.
        readonly struct Ring
        {
            public readonly Vector3 p;
            public readonly float rx,rz,fold;
            public Ring(float x,float y,float z,float w,float d,float depth=0)
            { p=V(x,y,z);rx=w;rz=d;fold=depth; }
            public Vector3 Point(float a)
            {
                float pleat=1+fold*(.76f*Cos(9*a+p.y*.14f)+.39f*Sin(5*a-p.y*.11f));
                return p+V(rx*Sin(a)*pleat,0,rz*Cos(a)*pleat);
            }
        }

        static void Sculpt(Geo g,Ring lower,Ring upper,Color32 paint,int count)
        {
            var a=lower.Point(0);
            var b=upper.Point(0);
            for(int i=1;i<=count;i++)
            {
                float angle=i*(2*PI/count);
                var c=lower.Point(angle);
                var d=upper.Point(angle);
                g.Quad(a,c,d,b,paint);
                a=c; b=d;
            }
        }

        // Tapered limbs, crown spikes and sculpted drapery folds.
        static void Tube(Geo g,Vector3 a,Vector3 b,float r0,float r1,Color32 c,int count=7)
        {
            var up=(b-a).normalized;
            var x=Vector3.Cross(up,Abs(up.z)>.96f ? Vector3.right : Vector3.forward).normalized;
            var z=Vector3.Cross(x,up);
            var v=z;
            for(int i=1;i<=count;i++)
            {
                float angle=i*2*PI/count;
                var n=Sin(angle)*x+Cos(angle)*z;
                if(r1>0)
                {
                    g.Quad(a+v*r0,a+n*r0,b+n*r1,b+v*r1,c);
                    g.Tri(b,b+v*r1,b+n*r1,c);
                }
                else g.Tri(a+v*r0,a+n*r0,b,c);
                g.Tri(a,a+n*r0,a+v*r0,c);
                v=n;
            }
        }

        static void Liberty(Geo g,int seed)
        {
            // A star-shaped fort surrounds the battered stone pedestal.
            g.Cylinder(V(0,-.2f,0),21.77f,.34f,Lawn,32);
            var previous=V(0,0,21.89f);
            for(int j=1;j<=22;j++)
            {
                float a=2*PI*j/22;
                float r=j%2==0 ? 21.89f : 16.82f;
                var point=V(Sin(a)*r,0,Cos(a)*r);
                var u=previous*.92f+Vector3.up*4.22f;
                var v=point*.92f+Vector3.up*4.22f;
                g.Quad(previous,point,v,u,j%2==0?Granite:C(0xa99d87));
                g.Tri(Vector3.up*4.22f,u,v,Paving);
                g.Beam(u,v,.33f,Limestone);
                if(!g.low && j%4==0) Lamp(g,v*.93f+Vector3.up*.31f);
                previous=point;
            }
            var o=Vector3.zero;
            g.Box(0,5.06f,0,23.6f,1.89f,23.6f,Granite);
            g.Box(0,6.07f,0,24.13f,.53f,24.13f,Limestone);
            Batter(g,o,6.28f,6.11f,11.21f,9.27f,C(0xbeab8f));
            g.Box(0,12.51f,0,20.21f,.86f,20.21f,Sandstone);
            g.Box(0,13.3f,0,20.95f,.76f,20.95f,Limestone);
            Batter(g,o,13.58f,12.19f,9.16f,7.22f,C(0xcabb9d));
            g.Box(0,26.08f,0,15.18f,.99f,15.18f,Granite);
            g.Box(0,26.87f,0,16.08f,.68f,16.08f,Limestone);
            g.Box(0,30.84f,0,13.66f,7.47f,13.66f,Sandstone);
            g.Box(0,34.72f,0,16.44f,.83f,16.44f,Limestone);
            g.Box(0,35.47f,0,17.5f,.75f,17.5f,Granite);
            g.Box(0,36.35f,0,18.54f,.99f,18.54f,Limestone);
            g.Box(0,37.51f,0,15.42f,1.37f,15.42f,Granite);
            for(int f=0;f<4;f++)
            {
                Rail(g,o,f,0,17.28f,8.67f,4.91f,7.32f,.81f,Granite);
                Rail(g,o,f,0,16.72f,9.09f,3.68f,5.77f,.31f,Slate);
                Rail(g,o,f,0,17.48f,9.26f,.19f,5.02f,.14f,Sandstone);
                for(int s=-1;s<=1;s+=2)
                {
                    g.Beam(Face(f,s*3.23f,20.23f,8.53f),Face(f,0,22.12f,8.53f),.54f,Limestone);
                    g.Beam(Face(f,s*8.73f,13.5f,8.9f),Face(f,s*6.97f,25.62f,7.06f),.61f,Limestone);
                    Rail(g,o,f,s*5.73f,30.97f,7.09f,1.83f,7.47f,.76f,Limestone);
                }
                for(int j=-2;j<=2;j++)
                {
                    Pane(g,o,f,j*1.78f,30.85f,6.882f,1.21f,4.41f,j%2==0?Slate:Glass);
                    Rail(g,o,f,j*1.78f,28.53f,7.04f,1.41f,.35f,.53f,Limestone);
                    if(!g.low) Rail(g,o,f,j*1.78f,34.04f,7.32f,.71f,.84f,1.12f,Granite);
                }
                Rail(g,o,f,0,37.82f,9,17.95f,.18f,.19f,Slate);
                if(!g.low) for(int j=-8;j<=8;j++) Rail(g,o,f,j,37.29f,9,.077f,1.16f,.077f,Slate);
            }

            // The weighted left hip and forward knee keep the robe asymmetric.
            int cloth=g.low?20:36;
            var hem=new Ring(0,38.08f,.69f,8.24f,6.2f,.102f);
            var ankle=new Ring(.17f,41.2f,.35f,7.94f,5.64f,.127f);
            var knee=new Ring(.61f,48.1f,-.34f,6.78f,5.13f,.115f);
            var hips=new Ring(.46f,55.42f,.16f,5.83f,4.41f,.086f);
            var waist=new Ring(.04f,59.23f,.24f,5.42f,4.08f,.073f);
            var chest=new Ring(-.24f,64.78f,-.36f,6.66f,4.57f,.05f);
            var shoulders=new Ring(-.39f,67.03f,.06f,6.78f,3.68f,.035f);
            var neck=new Ring(-.13f,69.23f,-.27f,2.21f,2.07f);
            Sculpt(g,hem,ankle,Verdigris,cloth);
            Sculpt(g,ankle,knee,Patina,cloth);
            Sculpt(g,knee,hips,Patina,cloth);
            Sculpt(g,hips,waist,Verdigris,cloth);
            Sculpt(g,waist,chest,Patina,cloth);
            Sculpt(g,chest,shoulders,Patina,cloth);
            Sculpt(g,shoulders,neck,GreenLight,cloth);
            g.Cylinder(V(-.13f,69,-.27f),2.18f,2.79f,Verdigris,12,1.83f);
            // Draped sash and compressed folds over the elbow.
            for(int j=0;j<4;j++)
            {
                float h=j*1.08f;
                var a=V(-5.74f,65.32f-h,-2.41f);
                var b=V(-2.41f,62.77f-h,-4.32f);
                var c=V(2.13f,60.18f-h,-3.82f);
                var d=V(6.02f,62.36f-h,-2.96f);
                var col=j%2==0?GreenLight:Verdigris;
                Tube(g,a,b,.47f,.68f,col);
                Tube(g,b,c,.68f,.59f,col);
                Tube(g,c,d,.59f,.37f,col);
            }
            Tube(g,V(5.97f,66.64f,0),V(7.43f,55.26f,.4f),2.84f,3.18f,Patina,10);
            Tube(g,V(7.43f,55.26f,.4f),V(8.36f,39.11f,2.18f),3.18f,1.88f,Verdigris,10);
            Tube(g,V(7.43f,55.26f,-1.57f),V(8.63f,39.2f,.19f),1.53f,.45f,Patina);
            Tube(g,V(-5.97f,66.43f,.38f),V(-6.71f,53.4f,.09f),2.73f,1.63f,Verdigris,10);
            if(!g.low)
            {
                for(int j=0;j<9;j++)
                {
                    float a=(j+.34f)*2*PI/9;
                    Tube(g,ankle.Point(a),knee.Point(a+.11f),.28f,.55f,Verdigris);
                    Tube(g,knee.Point(a+.11f),hips.Point(a+.23f),.57f,.15f,Verdigris);
                }
                g.Blob(V(-2.27f,38.87f,-5.23f),V(1.97f,.99f,2.41f),Bronze,(uint)seed);
            }
            Tablet(g);
            Torch(g);
            LibertyHead(g);
        }

        static void Tablet(Geo g)
        {
            var bl=V(4.06f,54.4f,-5.65f);
            var br=V(10.21f,55.48f,-4.66f);
            var tr=br+V(.81f,10.14f,2.15f);
            var tl=bl+V(.81f,10.14f,2.15f);
            var dz=V(0,0,1.26f);
            g.Quad(bl,tl,tr,br,Fold);
            g.Quad(br+dz,tr+dz,tl+dz,bl+dz,Patina);
            g.Quad(tl,tl+dz,tr+dz,tr,GreenLight);
            g.Quad(bl,br,br+dz,bl+dz,Bronze);
            g.Quad(br,tr,tr+dz,br+dz,Verdigris);
            g.Quad(bl,bl+dz,tl+dz,tl,Patina);
            g.Beam(tl,tr,.28f,GreenLight);
            g.Beam(bl,tl,.23f,GreenLight);
            g.Beam(br,tr,.24f,GreenLight);
            if(!g.low) for(int i=0;i<3;i++)
            {
                var p=Vector3.Lerp(tl,bl,.19f+i*.094f);
                g.Beam(p+(tr-tl)*.21f,p+(tr-tl)*.79f,.17f,Bronze);
            }
            Tube(g,V(6.41f,58.32f,.17f),V(9.48f,55.71f,-3.63f),2.54f,1.7f,Patina,10);
            Tube(g,V(9.41f,55.68f,-3.67f),V(6.49f,57.07f,-6.06f),1.38f,1.02f,GreenLight);
            for(int i=0;i<4;i++)
                Tube(g,V(7.19f,56.3f+i*.46f,-5.94f),V(5.29f,57.02f+i*.45f,-5.96f),.27f,.19f,Patina);
        }

        static void Torch(Geo g)
        {
            var elbow=V(-9.56f,74.47f,-1.15f);
            var wrist=V(-11.13f,82.73f,-2.07f);
            var grip=V(-11.26f,84.32f,-2.07f);
            Tube(g,V(-4.67f,65.07f,.27f),V(-8.32f,70.39f,-.83f),3.54f,2.63f,Patina,10);
            Tube(g,V(-8.32f,70.39f,-.83f),elbow,2.07f,1.56f,GreenLight,12);
            Tube(g,elbow,wrist,1.77f,1.09f,GreenLight,12);
            Tube(g,V(-8.48f,69.31f,-.54f),V(-9.49f,60.33f,.2f),2.12f,.57f,Verdigris,8);
            Tube(g,V(-7.64f,69.06f,-.97f),V(-8.52f,70.67f,-1.21f),3.02f,2.63f,Verdigris,12);
            Tube(g,wrist,grip,1.07f,1.51f,GreenLight,9);
            g.Cylinder(grip+Vector3.down*3.43f,.73f,7.04f,Bronze,10,.87f);
            g.Cylinder(grip+Vector3.down*3.59f,1.01f,.43f,Fold,10);
            for(int i=0;i<4;i++)
                g.Cylinder(grip+Vector3.up*(i*.53f-.74f),1.29f,.47f,Patina,10);
            g.Cylinder(grip+Vector3.up*2.49f,1.16f,2.33f,Verdigris,12,3.41f);
            g.Cylinder(grip+Vector3.up*4.77f,3.66f,.54f,GreenLight,16);
            g.Cylinder(grip+Vector3.up*5.24f,2.38f,1.81f,Bronze,12,2.03f);
            g.Cylinder(grip+Vector3.up*6.97f,2.26f,.51f,Gold,12);
            for(int i=0;i<12;i++)
            {
                float angle=i*PI/6;
                var v=V(Cos(angle),0,Sin(angle));
                g.Cylinder(grip+v*2.29f+Vector3.up*5.26f,.118f,1.72f,Gold,6);
                if(!g.low)
                {
                    var p=grip+v*3.41f+Vector3.up*5.25f;
                    g.Beam(p,p+Vector3.up*1.14f,.119f,Verdigris);
                    g.Beam(p+Vector3.up*1.14f,grip+V(Cos(angle+PI/6),0,Sin(angle+PI/6))*3.41f+Vector3.up*6.39f,.12f,Patina);
                }
            }
            var flame=C(0xffb82c,250);
            Tube(g,grip+V(0,7.33f,0),grip+V(.16f,9.66f,.18f),1.44f,2.08f,flame,10);
            Tube(g,grip+V(.16f,9.66f,.18f),grip+V(-.62f,12.55f,.21f),2.08f,1.04f,flame,10);
            Tube(g,grip+V(-.62f,12.55f,.21f),grip+V(.98f,15.12f,.23f),1.08f,0,Lit,10);
            Tube(g,grip+V(1.26f,9.23f,0),grip+V(2.07f,12.24f,0),.98f,0,C(0xff8d25,244),8);
        }

        static void LibertyHead(Geo g)
        {
            var chin=new Ring(0,69.61f,-1.43f,1.22f,1.87f);
            var cheek=new Ring(0,72.82f,-1.11f,2.96f,3.15f);
            var brow=new Ring(0,74.41f,-.97f,3.21f,3.43f);
            var hair=new Ring(0,76.74f,-.81f,3.44f,3.47f);
            Sculpt(g,chin,cheek,Patina,14);
            Sculpt(g,cheek,brow,GreenLight,14);
            Sculpt(g,brow,hair,Patina,14);
            g.Cylinder(V(0,76.6f,-.81f),3.53f,1.63f,Verdigris,14,2.31f);
            g.Cylinder(V(0,78.21f,-.81f),2.35f,.83f,Verdigris,14,.49f);
            g.Blob(V(0,73.11f,1.83f),V(3.31f,3.41f,2.21f),Bronze,211);
            for(int s=-1;s<=1;s+=2)
            {
                Tube(g,V(1.81f*s,76.03f,-3.01f),V(3.05f*s,73.61f,-1.13f),1.12f,.98f,Verdigris,8);
                Tube(g,V(3.05f*s,73.61f,-1.13f),V(2.62f*s,70.42f,.54f),.98f,1.23f,Fold,8);
                g.Beam(V(s*.59f,73.54f,-4.27f),V(s*1.94f,73.64f,-3.58f),.25f,Shadow);
                g.Beam(V(s*.52f,73.96f,-4.31f),V(s*1.99f,74.13f,-3.61f),.28f,GreenLight);
            }
            Tube(g,V(0,74.14f,-4.02f),V(0,72.54f,-4.48f),.23f,.44f,Patina,6);
            g.Beam(V(-.66f,71.58f,-3.86f),V(.66f,71.58f,-3.86f),.16f,Bronze);
            g.Cylinder(V(0,75.43f,-.86f),3.74f,1.42f,Fold,16,3.94f);
            g.Cylinder(V(0,76.79f,-.86f),4.11f,.42f,GreenLight,16);
            for(int i=-3;i<=3;i++)
            {
                float a=.486f*i;
                var axis=V(Sin(a),Cos(a),0);
                var basePoint=V(0,75.33f,-1.4f);
                Tube(g,basePoint+axis*2.84f,basePoint+axis*8.66f+Vector3.back*.42f,.77f,0,Patina,6);
            }
            if(!g.low) for(int i=0;i<16;i++)
            {
                float a=i*PI/8;
                var p=V(Sin(a)*3.77f,75.54f,-.86f+Cos(a)*3.77f);
                g.Cylinder(p,.17f,1.31f,GreenLight,5);
            }
        }
    }
}
