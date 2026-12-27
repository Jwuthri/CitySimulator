using UnityEngine;
using static Haven.Geo;

namespace Haven
{
    internal static class BusArt
    {
        static readonly Color32 Steel=C(0x3b535c), Glass=C(0x243b4e), Dark=C(0x17212a),
            White=C(0xfff8e4), Silver=C(0xbecbd2), Board=C(0x102939),
            Light=C(0xffefbc,237), Amber=C(0xffbf47,221), Ruby=C(0xf84e3c,126);
        static readonly byte[] Segments = { 6,91,79,102,109,125,7,127 };

        // Seven-segment line numbers remain legible when looking down a street.
        static void Number(Geo g,int index,Vector3 center,float width,bool side)
        {
            int bits=Segments[index];
            for(int j=0;j<7;j++)
            {
                if((bits&(1<<j))==0) continue;
                bool horizontal=j==0 || j==3 || j==6;
                float x=horizontal ? 0 : (j==1 || j==2 ? .5f : -.5f);
                float y=j==0?1:j==3?-1:j==6?0:(j==1 || j==5 ? .5f:-.5f);
                float span=(horizontal ? .94f:.24f)*width;
                var offset=side ? new Vector3(0,y,-x) : new Vector3(center.z>0 ? -x : x,y,0);
                g.Box(center+offset*width,
                      new Vector3(side ? .039f:span,width*(horizontal ? .24f:.84f),side ? span:.039f),Amber);
            }
        }

        static void Wheel(Geo g,float x,float z,int side)
        {
            const int faces=10;
            Vector3 center=new Vector3(x,.427f,z);
            Vector3 depth=Vector3.right*(side*.27f);
            Vector3 last=Vector3.up*.425f;
            for(int j=1;j<=faces;j++)
            {
                float t=j*2*Mathf.PI/faces;
                Vector3 p=new Vector3(0,Mathf.Cos(t)*.425f,side*Mathf.Sin(t)*.425f);
                g.Quad(center+last,center+p,center+p+depth,center+last+depth,Dark);
                var rim=center+depth;
                g.Quad(rim+last*.55f,rim+last,rim+p,rim+p*.55f,Dark);
                g.Tri(rim,rim+last*.55f,rim+p*.55f,Silver);
                last=p;
            }
        }

        public static void Coach(Geo g,int index)
        {
            var route=BusNetwork.Color(index);
            bool doubleDeck=Bay.World==8 || Bay.World==4;
            var paint=doubleDeck ? C(0xe53127):route;
            g.Box(0,.39f,0,2.18f,.37f,8.06f,Dark);
            g.Box(0,.73f,0,2.42f,.81f,8.41f,paint);
            g.Box(0,1.07f,0,2.44f,.21f,8.44f,doubleDeck?route:White);
            g.Box(0,1.81f,0,2.39f,1.28f,8.35f,Glass);
            g.Box(0,2.51f,0,2.43f,.14f,8.43f,White);
            g.Box(0,2.69f,0,2.45f,.23f,8.44f,paint);
            g.Box(0,2.83f,0,2.25f,.13f,8.18f,White);
            if(doubleDeck){
                g.Box(0,2.86f,0,2.46f,.26f,8.44f,paint);
                g.Box(0,3.47f,0,2.38f,1.06f,8.29f,Glass);
                for(int j=-4;j<=4;j++)g.Box(0,3.48f,j*1.014f,2.41f,1.09f,.13f,paint);
                g.Box(0,4.1f,0,2.47f,.26f,8.43f,paint);
                g.Box(0,4.25f,-.74f,1.53f,.09f,1.26f,Silver);
            }
            else{
                // Roof equipment, battery cover and hatch.
                g.Box(0,3.03f,-.66f,1.84f,.3f,4.48f,Silver);
                g.Box(0,3.19f,-.66f,1.63f,.05f,4.24f,White);
                g.Box(0,2.94f,2.72f,1.27f,.1f,1.22f,Glass);
                for(int j=-2;j<=2;j++)
                    g.Box(0,3.226f,-2.06f+j*.172f,1.28f,.024f,.098f,Steel);
            }
            for(int j=-3;j<=3;j++)
                g.Box(0,1.81f,j*1.105f,2.42f,1.28f,.105f,Dark);
            for(int j=-1;j<=1;j+=2)
            {
                for(int k=-1;k<=1;k+=2) Wheel(g,.99f*j,2.62f*k,j);
                g.Box(j*.85f,.73f,4.217f,.44f,.21f,.06f,Light);
                g.Box(j*1.01f,.72f,-4.217f,.21f,.49f,.066f,Ruby);
                g.Box(j*1.128f,1.75f,4.07f,.132f,1.44f,.25f,paint);
                g.Box(j*1.128f,1.75f,-4.07f,.132f,1.44f,.25f,paint);
                g.Box(j*1.31f,2.37f,3.96f,.31f,.095f,.14f,Steel);
                g.Box(j*1.43f,2.21f,3.96f,.111f,.39f,.14f,Dark);
                // Recess for the separate sliding door panels.
                float door=j>0 ? 3.34f:-1.36f;
                g.Box(RealRegion.Active && (Bay.World==8 || Bay.World==9)?-1.218f:1.218f,1.44f,door,.058f,2.12f,1.16f,Dark);
            }
            g.Box(0,.46f,4.215f,2.27f,.16f,.09f,Steel);
            g.Box(0,.68f,-4.219f,1.35f,.28f,.069f,Steel);
            g.Box(0,.74f,4.214f,.54f,.18f,.06f,White);
            g.Box(0,2.35f,4.19f,1.92f,.52f,.092f,Board);
            Number(g,index,new Vector3(-.69f,2.35f,4.236f),.176f,false);
            for(int i=0;i<5;i++) g.Box(-.32f+i*.25f,2.35f,4.24f,.174f,.13f,.038f,Amber);
            g.Box(.69f,2.19f,-4.19f,.58f,.61f,.09f,Board);
            Number(g,index,new Vector3(.69f,2.19f,-4.24f),.18f,false);
        }

        public static void Door(Geo g)
        {
            g.Box(0,1.44f,0,.045f,2.08f,.526f,Dark);
            g.Box(.027f,1.53f,0,.025f,1.69f,.43f,C(0x48728a));
            g.Box(.043f,1.17f,0,.021f,.083f,.43f,Silver);
        }

        public static void Stop(Geo g,int number,bool compact)
        {
            Color32 c=BusNetwork.Color(number);
            float w=compact ? 3.17f : 4.63f;
            g.Box(0,.11f,0,2.04f,.15f,w+.25f,Silver);
            g.Box(.82f,1.48f,0,.088f,2.36f,w-.29f,C(0x81b4be));
            g.Box(.79f,1.41f,0,.115f,.09f,w-.29f,White);
            for(int j=-1;j<=1;j+=2)
            {
                g.Box(.79f,1.47f,j*(w*.5f-.15f),.15f,2.72f,.15f,Steel);
                g.Box(0,1.53f,j*(w*.5f-.15f),1.62f,2.17f,.079f,C(0x94c9cc));
                g.Box(-.81f,1.47f,j*(w*.5f-.15f),.14f,2.72f,.15f,Steel);
                g.Box(.39f,.41f,j*w*.19f,.44f,.51f,.09f,Steel);
            }
            g.Box(.35f,.67f,0,.64f,.104f,w-.98f,C(0xc18053));
            g.Box(.65f,.99f,0,.085f,.43f,w-.98f,C(0xc18053));
            g.Box(-.11f,2.79f,0,2.29f,.29f,w+.21f,c);
            g.Box(-.11f,2.98f,0,2.14f,.13f,w+.11f,White);
            g.Box(-.23f,3.07f,0,1.38f,.067f,w-.42f,C(0x3c6881));
            for(int j=-2;j<=2;j++) g.Box(-.23f,3.11f,j*w*.18f,1.39f,.036f,.035f,Silver);
            g.Box(-.21f,2.62f,0,.23f,.1f,w-.71f,Light);
            // Backlit timetable on the outbound end wall.
            g.Box(0,1.55f,w*.5f-.15f,1.19f,1.72f,.12f,Board);
            g.Box(0,1.57f,w*.5f-.15f,1.02f,1.51f,.17f,Geo.C(0xf1e6cc,104));
            for(int j=-2;j<=2;j++) g.Box(.02f,1.54f+j*.249f,w*.5f-.15f,.71f,.072f,.19f,j==2 ? c:Steel);
            g.Box(-1.11f,1.84f,w*.31f,.107f,3.56f,.102f,Steel);
            g.Box(-1.11f,3.56f,w*.31f,.18f,1.06f,.92f,c);
            g.Box(-1.19f,3.56f,w*.31f,.069f,.86f,.72f,Board);
            Number(g,number,new Vector3(-1.23f,3.56f,w*.31f),.313f,true);
        }

        public static void Person(Geo g)
        {
            g.Box(0,1.03f,0,.46f,.64f,.31f,C(0xffb243));
            g.Box(0,1.57f,0,.319f,.39f,.319f,C(0xc6865f));
            g.Box(0,1.73f,-.018f,.34f,.144f,.33f,Steel);
            g.Box(0,1.11f,-.23f,.35f,.48f,.22f,C(0x4c7d82));
            for(int s=-1;s<=1;s+=2)
            {
                g.Box(s*.122f,.363f,0,.16f,.72f,.235f,Glass);
                g.Box(s*.256f,1.02f,0,.115f,.51f,.18f,C(0xc6865f));
            }
        }
    }
}
