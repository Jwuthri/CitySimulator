using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal static partial class TransitModels
    {
        static void Bar(Geo g,float y,float z){
            g.Box(0,y-.08f,z,1.62f,.1f,.36f,Tyre);
            g.Box(0,y,z,1.54f,.10f,.31f,Alloy);
            g.Box(-.5f,y+.035f,z,.55f,.15f,.33f,C(0xe81726,200));
            g.Box(.5f,y+.035f,z,.55f,.15f,.33f,C(0x125fd9,200));
        }
        static void Cruiser(Geo g){
            Vehicle(g,1,false,true);
            var navy=C(0x132b51);
            g.Box(0,.675f,0,1.96f,.21f,4.46f,navy);
            g.Box(0,.85f,1.68f,1.87f,.08f,1.02f,navy);
            g.Box(0,.85f,-1.82f,1.87f,.08f,.79f,navy);
            for(int i=0;i<16;i++)g.Box(0,.54f,-1.94f+i*.255f,1.97f,.096f,.245f,i%2==0?White:navy);
            Bar(g,1.47f,-.17f);
        }

        static void FireEngine(Geo g){
            var crimson=C(0xc42022);var yellow=C(0xfce253);var rail=C(0x66717c);
            Vehicle(g,6,false,true);
            g.Box(0,.73f,0,2.16f,.64f,5.35f,crimson);
            g.Box(0,1.62f,-.91f,2.14f,1.68f,3.52f,crimson);
            g.Box(0,1.45f,1.19f,2.10f,1.3f,1.11f,crimson);
            g.Box(0,2.19f,1.61f,2.13f,.24f,1.91f,crimson);
            g.Box(0,1.67f,2.37f,1.96f,.87f,.089f,Glass);
            g.Box(0,1.67f,2.43f,.044f,.87f,.05f,Tyre);
            g.Box(0,1.14f,2.45f,2.15f,.23f,.41f,crimson);
            g.Box(0,.76f,2.70f,1.14f,.44f,.055f,Tyre);
            for(int j=0;j<4;j++)g.Box(0,.6f+j*.10f,2.736f,1.06f,.035f,.02f,Alloy);
            for(int s=-1;s<=1;s+=2){
                g.Box(s*1.067f,1.52f,-.95f,.065f,1.18f,3.03f,rail);
                for(int j=0;j<9;j++)g.Box(s*1.101f,1.04f+j*.127f,-.95f,.014f,.111f,3,Alloy);
                g.Box(s*1.119f,1.53f,-.73f,.042f,1.23f,.13f,crimson);
                g.Box(s*1.075f,1.68f,1.56f,.042f,.71f,1.39f,Glass);
                g.Box(s*1.089f,1.7f,1.36f,.05f,.83f,.087f,crimson);
                g.Box(s*1.083f,.91f,.01f,.06f,.13f,5.29f,yellow);
                g.Box(s*.36f,2.58f,-.85f,.087f,.18f,3.61f,Alloy);
                g.Box(s*.86f,.75f,2.71f,.34f,.19f,.055f,Headlamp);
                g.Box(s*.96f,2.23f,-2.69f,.14f,.21f,.05f,Tail);
                for(int j=0;j<5;j++)
                    g.Beam(new Vector3(0,1.16f+j*.22f,-2.69f),
                        new Vector3(s*.84f,.82f+j*.22f,-2.69f),.10f,yellow);
            }
            for(int k=0;k<11;k++)g.Box(0,2.58f,-2.51f+k*.33f,.72f,.076f,.065f,rail);
            Bar(g,2.445f,1.68f);
        }
    }
}