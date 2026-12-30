using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        void CrossRoof(float x,float z,float y,float width,float rise,float length,Color32 slate,Color32 boards,Color32 trim){
            float s=width*.5f;
            var apex=V(x,y+rise,z);
            var ridge=apex+V(0,.079f,-.25f);
            var tail=V(x,y+rise+.079f,z+length);
            g.Tri(V(x-s,y-.026f,z),apex,V(x+s,y-.026f,z),boards);
            g.Beam(ridge,tail,.108f,Shade(slate,.88f));
            for(int side=-1;side<=1;side+=2){
                var eave=V(x+side*(s+.186f),y-.04f,z-.25f);
                var end=V(eave.x,eave.y,tail.z);
                var dark=Shade(slate,.80f);
                if(side<0)g.Quad(eave,end,tail,ridge,dark,dark,slate,slate);
                else g.Quad(ridge,tail,end,eave,slate,slate,dark,dark);
                if(!Fine)continue;
                var barge=eave-Vector3.up*.105f;
                g.Beam(barge,ridge-Vector3.up*.105f,.15f,trim);
                g.Beam(eave,ridge,.078f,Shade(slate,.72f));
                g.Beam(eave,end,.105f,C(0x43433e));
                float reach=Min(1.7f,length*.31f);
                g.Beam(barge,barge+Vector3.forward*reach,.125f,trim);
                g.Beam(V(x+side*s,y-.08f,z),V(x+side*s,y-.08f,z+reach),.146f,trim);
            }
            if(Fine)B(x,y-.092f,z-.08f,width+.18f,.145f,.21f,trim);
        }

        void Porch(float x,float z,float depth,float width,float pitch,int style,Color32 rail){
            float s=width*.5f;
            var plinth=C(0x81776a);var paving=C(0xbbb19e);
            var wood=C(style switch{0=>0x3d544d,1=>0x614335,2=>0x31424b,3=>0x6a3631,_=>0x2d4543});
            var metal=C(0x393c3b);
            float length=Max(.8f,depth-.51f);
            float y=Min(2.85f,pitch-.22f);
            B(x,.215f,z-length*.5f,width,.41f,length,plinth);
            B(x,.437f,z-length*.5f,width+.09f,.09f,length+.08f,paving);
            float opening=Min(1.84f,width-.38f);
            for(int i=0;i<2;i++)B(x,.128f+i*.086f,z-length-.29f+i*.13f,opening+.17f-i*.09f,.192f+i*.04f,.55f-i*.25f,paving);
            B(x,1.552f,z-.062f,1.44f,2.16f,.121f,C(0x292a27));
            B(x,1.543f,z-.138f,1.033f,2.077f,.084f,wood);
            B(x,1.973f,z-.185f,.805f,.834f,.022f,Ink);
            Window(V(x,0,z),0,0,1.97f,.206f,.759f,.802f,Pane(451),true);
            B(x,1.973f,z-.217f,.043f,.818f,.031f,wood);
            B(x,1.973f,z-.217f,.789f,.045f,.031f,wood);
            for(int side=-1;side<=1;side+=2){
                B(x+side*.613f,1.54f,z-.135f,.127f,2.18f,.202f,rail);
                B(x+side*.203f,1.024f,z-.195f,.361f,.728f,.045f,Shade(wood,.78f));
                B(x+side*.203f,1.024f,z-.217f,.291f,.653f,.038f,wood);
                var foot=V(x+side*(s-.15f),0,z-length+.143f);
                g.Box(foot+Vector3.up*1.49f,V(.146f,2.36f,.146f),rail);
                g.Box(foot+Vector3.up*.749f,V(.29f,.582f,.29f),paving);
                g.Box(foot+Vector3.up*1.071f,V(.325f,.085f,.325f),rail);
                g.Box(foot+Vector3.up*(y-.239f),V(.26f,.12f,.242f),rail);
                if(width>2.65f){
                    g.Beam(foot+Vector3.up*(y-.68f),foot+V(-side*.42f,y-.19f,0),.085f,rail);
                    B(x+side*.96f,2.13f,z-.139f,.19f,.386f,.177f,metal);
                    B(x+side*.96f,2.134f,z-.172f,.128f,.256f,.158f,C(0xffdeb2,183));
                }
            }
            B(x+.414f,1.415f,z-.214f,.073f,.193f,.135f,C(0xc7904a));
            B(x,2.66f,z-.16f,1.535f,.136f,.258f,rail);
            B(x,y-.11f,z-length*.5f,width+.13f,.212f,length+.17f,rail);
            if(style==1||style==4)CrossRoof(x,z-length,y,width+.08f,.75f,length+.16f,metal,wood,rail);
            else{
                float e=z-length-.165f;
                var a=V(x-s-.16f,y,e);
                var b=V(a.x,y+.41f,z);
                var v=V(width+.32f,0,0);
                g.Quad(a,b,b+v,a+v,metal);
                g.Beam(a,a+v,.113f,metal);
                for(int i=0;i<=8;i++)g.Beam(a+v*(i/8f),b+v*(i/8f),.033f,Lead);
                g.Tri(a,b,V(a.x,y,z),metal);
                g.Tri(a+v,V(a.x,y,z)+v,b+v,metal);
            }
        }
    }
}
