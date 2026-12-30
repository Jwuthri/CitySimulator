using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using static Haven.RescueHardware;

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

        static void ResponseBar(Geo g,float y,float z){
            g.Box(0,y-.068f,z,1.374f,.069f,.277f,Tyre);
            g.Box(0,y,z,1.394f,.108f,.253f,White);
            for(int s=-1;s<=1;s+=2){
                for(int i=0;i<5;i++)g.Box(s*(.31f+i*.084f),y,z,.081f,.114f,.259f,
                    i==2?C(0x8edfff,216):C(0x0866dd,166));
                g.Cylinder(new Vector3(s*.67f,y-.056f,z),.126f,.113f,C(0x0962de,166),16);
            }
        }

        static void FireEngine(Geo g){
            var red=C(0xb51b22);var rail=C(0x66717c);
            ResponseBar(g,2.128f,1.82f);
            // Slatted roller shutters, hose outlets and telescoping roof ladder.
            for(int s=-1;s<=1;s+=2){
                for(int k=0;k<3;k++){
                    float z=-2.006f+1.145f*k;
                    g.Box(s*.977f,1.598f,z,.042f,1.073f,1.086f,Tyre);
                    for(int j=0;j<16;j++)
                        g.Box(s*1.001f,1.135f+.062f*j,z,.016f,.058f,1.025f,Alloy);
                    g.Box(s*1.022f,1.165f,z,.043f,.046f,.39f,rail);
                }
                for(int j=0;j<2;j++){
                    var socket=new Vector3(.947f*s,.756f,-1.72f+j*.72f);
                    Tube(g,socket,socket+Vector3.right*(s*.136f),.114f,Tyre);
                    Tube(g,socket+Vector3.right*(s*.121f),socket+Vector3.right*(s*.171f),.097f,Alloy);
                    Tube(g,socket+Vector3.right*(s*.171f),socket+Vector3.right*(s*.19f),.072f,red);
                }
                g.Box(s*.827f,2.655f,-.78f,.061f,.137f,3.53f,rail);
                g.Box(s*.347f,2.756f,-.62f,.075f,.139f,3.781f,Alloy);
                g.Box(s*.347f,2.756f,1.208f,.082f,.145f,.188f,red);
                g.Box(s*.67f,.728f,2.661f,.28f,.139f,.042f,Headlamp);
                g.Box(s*.877f,2.55f,-2.617f,.142f,.148f,.149f,C(0x1475e8,172));
            }
            for(int k=0;k<12;k++)g.Box(0,2.761f,-2.41f+k*.316f,.72f,.045f,.062f,rail);
            g.Box(0,.811f,2.647f,.998f,.396f,.058f,Tyre);
            for(int j=0;j<5;j++)g.Box(0,.659f+j*.072f,2.684f,.951f,.017f,.027f,Alloy);
        }
    }
}