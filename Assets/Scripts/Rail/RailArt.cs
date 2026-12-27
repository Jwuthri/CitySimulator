using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class RailNetwork
    {
        static readonly Color32 Iron=C(0x354d5c), Concrete=C(0xb9b8aa), Cream=C(0xfff1d4),
            Gold=C(0xf5bd49),Glass=C(0x24516c),Dark=C(0x203844),Light=C(0xffebb3,230);

        static void Viaduct(Geo g,RailPath path,int index)
        {
            Vector3 lift=Vector3.up*DeckHeight;
            Vector3 last=Vector3.zero;
            Color32 track=C(0x6e797c),steel=C(0xd6dbd4);
            for(int j=1;j<path.nodes.Count;j++)
            {
                Vector3 a=path.nodes[j-1]+lift,b=path.nodes[j]+lift;
                Vector3 side=Side((b-a).normalized);
                Vector3 r=j+1==path.nodes.Count?side:Side((path.nodes[j+1]-path.nodes[j-1]).normalized);
                if(j==1)last=side;
                Vector3 low=Vector3.down*.99f;
                Strip(g,a,b,last,r,-3.55f,3.55f,track);
                Strip(g,b+low,a+low,r,last,-3.55f,3.55f,Iron);
                for(int s=-1;s<=1;s+=2)
                {
                    Vector3 p=a+last*(s*3.55f),q=b+r*(s*3.55f);
                    if(s==1)g.Quad(p,q,q+low,p+low,Iron);
                    else g.Quad(q,p,p+low,q+low,Iron);
                    g.Beam(p,q,.25f,Concrete);
                    g.Beam(p+low*.76f,q+low*.76f,.18f,Painted(index));
                    Vector3 up=Vector3.up*.16f;
                    for(int k=-1;k<=1;k+=2)
                    {
                        float x=s*1.72f+k*.69f;
                        Strip(g,a+up,b+up,last,r,x-.095f,x+.095f,steel);
                    }
                }
                if(path.Length<4200)
                {
                    int n=Max(1,RoundToInt((b-a).magnitude/2));
                    for(int k=0;k<n;k++)
                    {
                        Vector3 start=Vector3.Lerp(a,b,k/(float)n)+Vector3.up*.068f;
                        Vector3 offset=(b-a).normalized*.17f;
                        Strip(g,start-offset,start+offset,side,side,-3.05f,3.05f,Iron);
                    }
                }
                last=r;
            }
            // Portal frames straddle both traffic lanes at regular intervals.
            int count=Max(1,RoundToInt(path.Length/31f));
            for(int j=0;j<=count;j++)
            {
                g.origin=path.At(path.Length*j/count,out Vector3 dir);
                g.yaw=Atan2(dir.x,dir.z)*Rad2Deg;
                g.Box(0,8.35f,0,10.12f,.82f,1.27f,Concrete);
                g.Box(0,8.02f,0,10.33f,.23f,1.54f,Iron);
                for(int side=-1;side<=1;side+=2)
                {
                    float x=side*4.59f;
                    g.Box(x,2.44f,0,.74f,11.16f,1.16f,Concrete);
                    g.Box(x,.62f,0,1.02f,1.23f,1.46f,Iron);
                    g.Beam(new Vector3(x,5.87f,0),new Vector3(x-side*1.84f,8.04f,0),.69f,Concrete);
                    g.Box(x,8.38f,0,.82f,.55f,1.37f,Painted(index));
                }
            }
            g.origin=default;g.yaw=0;
        }

        static void Entrance(Geo g,int index,bool junction)
        {
            float x=5.95f,z=junction?5.88f:0;
            float d=junction?3.12f:5.64f;
            var color=Painted(index);
            g.Box(x,.145f,z,2.82f,.23f,d+.33f,C(0xd2d4c8));
            g.Box(x,.29f,z,2.21f,.09f,d-.14f,Dark);
            for(int step=0;step<6;step++)
                g.Box(x,.34f+.07f*step,z+d*(.39f-.12f*step),1.94f,.14f,d*.12f,Iron);
            for(int side=-1;side<=1;side+=2)
            {
                float u=x+side*1.12f;
                g.Box(u,.64f,z,.16f,.95f,d,color);
                g.Box(u,1.13f,z,.18f,.09f,d,Cream);
                for(int k=-1;k<=1;k+=2)g.Box(u,1.63f,z+k*(d*.45f),.145f,3.08f,.145f,Iron);
            }
            g.Box(x,3.08f,z,2.85f,.27f,d+.37f,color);
            g.Box(x,3.23f,z,2.39f,.08f,d-.07f,C(0x537c8b));
            for(int j=-1;j<=1;j++)g.Box(x,3.29f,z+j*d*.25f,2.49f,.079f,.083f,Iron);
            g.Box(x,2.92f,z,1.52f,.11f,d,Light);
            // Double-sided enamel metro roundel and raised M glyph.
            g.Box(x,3.56f,z,.16f,1.13f,.16f,Iron);
            g.Box(x,4.49f,z,1.86f,1.75f,.33f,Dark);
            g.Box(x,4.49f,z,1.65f,1.55f,.38f,color);
            for(int face=-1;face<=1;face+=2)
            for(int s=-1;s<=1;s+=2)
            {
                float a=x+s*.49f,b=z+face*.204f;
                g.Box(a,4.49f,b,.18f,1.13f,.07f,Light);
                g.Beam(new Vector3(a,4.95f,b),new Vector3(x,4.36f,b),.159f,Light);
            }
        }

        static void Platform(Geo g,int index)
        {
            Color32 paint=Painted(index);
            float height=DeckHeight+1.02f;const float offset=0;
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*4.82f;
                g.Box(x,height-.27f,offset,2.91f,.55f,42,Concrete);
                g.Box(side*3.55f,height+.04f,offset,.32f,.066f,41.89f,Gold);
                g.Box(side*6.15f,height+.66f,offset,.088f,.14f,41.95f,Iron);
                for(int j=-2;j<=2;j++)
                {
                    float z=offset+j*4.81f;
                    g.Box(side*5.96f,height+1.61f,z,.22f,3.22f,.24f,Iron);
                    g.Beam(new Vector3(side*5.96f,height+2.31f,z),
                           new Vector3(side*4.24f,height+3.08f,z),.14f,Iron);
                }
                g.Box(x,height+3.26f,offset,3.57f,.26f,21.24f,paint);
                g.Box(x,height+3.42f,offset,2.82f,.11f,20.49f,Cream);
                g.Box(x,height+3.51f,offset,1.71f,.09f,19.12f,Glass);
                g.Box(x,height+3.06f,offset,.38f,.15f,19,Light);
                // Glazed accessible lift towers and longitudinal information boards.
                float liftZ=offset+side*7;
                g.Box(x,height*.5f,liftZ,2.36f,height,2.75f,Glass);
                for(int j=0;j<=4;j++)g.Box(x,height*j/4f,liftZ,2.44f,.19f,2.84f,Iron);
                g.Box(x,.93f,liftZ,2.43f,1.75f,1.6f,Concrete);
                g.Box(x,2.39f,liftZ,2.56f,.42f,2.82f,paint);
                g.Box(x,height+2.16f,offset,.2f,.79f,4.03f,Dark);
                g.Box(x,height+2.2f,offset,.217f,.15f,2.75f,Light);
                g.Box(x,height+.48f,offset-side*3.2f,.59f,.22f,3.86f,paint);
                // Inset lamps along the full four-coach boarding zone.
                for(int j=-6;j<=6;j++)
                    g.Box(side*3.56f,height+.086f,offset+j*3.22f,.13f,.042f,.47f,Light);
            }
        }

        // Each short articulated carriage uses a separate transform so bogies
        // follow bends rather than swinging the entire train around one pivot.
        static void Coach(Geo g,int index,bool distant=false)
        {
            bool underground=index<Modes;
            Color32 Paint(int hex,byte glow=0)=>C(hex,underground?(byte)255:glow);
            Color32 basePaint=Paint(Hues[index]),ivory=Paint(0xf5eed7),trim=Paint(0x23394b),glass=Paint(0x2f4e65);
            g.Box(0,.49f,0,2.36f,.56f,9.81f,trim);
            g.Box(0,1.14f,0,2.81f,.92f,9.78f,basePaint);
            g.Box(0,2.11f,0,2.81f,1.07f,9.64f,glass);
            if(distant){
                // Keep the silhouette, roof livery, window band and headlamps.
                // The air vents, door frames and window dividers are subpixel.
                g.Box(0,2.81f,0,2.81f,.41f,9.84f,ivory);
                g.Box(0,3.08f,0,2.51f,.16f,9.22f,basePaint);
                g.Box(0,3.2f,0,1.61f,.17f,3.44f,Paint(0xb2bcc0));
                for(int s=-1;s<=1;s+=2)
                    for(int j=-1;j<=1;j+=2)
                        g.Box(j*.91f,1.24f,s*4.89f,.42f,.27f,.122f,Paint(0xffefd2,235));
                return;
            }
            g.CappedBox(2.605f,0,2.81f,.41f,9.84f,.19f,.148f,ivory);
            g.CappedBox(2.998f,0,2.51f,.152f,9.22f,.28f,.109f,basePaint);
            g.CappedBox(3.133f,0,1.61f,.17f,3.44f,.21f,.107f,Paint(0xb2bcc0));
            for(int k=-3;k<=3;k++)g.Box(0,3.32f,k*.42f,1.28f,.08f,.09f,trim);
            for(int k=-4;k<=4;k++)g.Box(0,2.11f,k*1.11f,2.84f,1.08f,.098f,ivory);
            for(int s=-1;s<=1;s+=2)
            {
                var sky=Paint(0x739cb0);
                var corner=new Vector3(s*1.408f,1.602f,-s*4.788f);
                var up=Vector3.up*.996f;
                var span=Vector3.forward*(s*9.576f);
                g.Quad(corner,corner+up,corner+span+up,corner+span,trim,sky,sky,trim);
                // Both ends can lead when the service reverses direction.
                var left=new Vector3(-s*1.214f,1.598f,s*4.979f);
                var right=new Vector3(-left.x,left.y,left.z);
                var rake=new Vector3(0,.96f,-s*.126f);
                g.Quad(left,right,right+rake,left+rake,glass,glass,sky,sky);
                g.Beam(left,right,.074f,trim);
                g.Beam(left,left+rake,.089f,ivory);
                g.Beam(right,right+rake,.089f,ivory);
                g.Beam(left+rake,right+rake,.085f,trim);
                g.Beam((left+right)*.5f,(left+right)*.5f+rake,.062f,trim);
                g.Box(0,3.164f,s*3.064f,1.39f,.04f,1.268f,trim);
                g.Box(0,3.19f,s*3.064f,1.23f,.035f,1.11f,ivory);
                for(int side=-1;side<=1;side+=2){
                    float z=s*3.06f;
                    g.Box(side*1.428f,1.59f,z,.056f,2.11f,1.422f,trim);
                    g.Box(side*1.465f,2.534f,z,.026f,.086f,1.289f,Light);
                    g.Box(side*1.465f,.746f,z,.026f,.115f,1.289f,Gold);
                }
                g.Box(0,.31f,s*3.06f,2.55f,.56f,1.62f,trim);
                g.Box(0,2.61f,s*4.89f,1.65f,.27f,.12f,Paint(0xffc264,190));
                for(int j=-1;j<=1;j+=2)
                    g.Box(j*.91f,1.24f,s*4.89f,.42f,.27f,.122f,Paint(0xffefd2,235));
            }
        }
    }
}
