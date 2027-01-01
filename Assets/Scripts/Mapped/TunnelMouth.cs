using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // The cut-and-cover approach stays on the existing street datum. A
        // dark, lined reveal hides the transition to the below-ground spline.
        static void TunnelMouth(Geo g,MapFeature f,int city,int lod){
            var mouth=f.points[0];var into=(f.points[1]-mouth).normalized;
            if(into.sqrMagnitude<.9f)return;
            var across=Right(into);
            float yaw=Atan2(into.x,into.z)*Rad2Deg;
            float half=f.width*.5f;
            bool arcade=f.height>0;
            float depth=arcade?f.height*.5f:7.2f;
            if(arcade&&depth<1){
                BoxDeck();
                return;
            }
            void BoxDeck()=>g.Box(mouth+into*depth+Vector3.up*.09f,
                new Vector3(half*2,.022f,2*depth),Surface(0x616266,Street),yaw);
            bool stone=(city==5||city==7||city==8||city==10)&&f.width<=9;
            float spring=stone?3.32f:3.83f,crown=stone?1.02f:.51f;
            var up=Vector3.up;
            Vector3 P(float x,float y,float z)=>mouth+across*x+up*y+into*z;
            void Box(float x,float y,float z,float w,float h,float d,Color32 color)=>
                g.Box(P(x,y,z),new Vector3(w,h,d),color,yaw);
            var ashlar=C(stone?0xb8a892:0xa5a6a2);
            var concrete=C(stone?0x8c8273:0x757b7e);
            var ledge=C(stone?0xd1c4ab:0xb7baba);
            var iron=C(0x283137);var lining=C(0x53565a);var black=C(0x080d12);
            float cap=spring+crown+.68f;
            int count=lod==Close?18:lod==Mid?10:6;
            Vector3 Arch(int i,float lift,float z){
                float a=PI*i/count;
                return P(-Cos(a)*(half+lift),spring+Sin(a)*(crown+lift),z);
            }
            // Vertical stone joints follow the curve. The outer cornice,
            // soffit and throat are solid even from a steep overhead view.
            for(int i=0;i<count;i++){
                var a=Arch(i,0,0);var b=Arch(i+1,0,0);
                var c=Arch(i,.33f,0);var d=Arch(i+1,.33f,0);
                var surface=i%3==0?ashlar:ledge;
                g.Quad(a,c,d,b,surface);
                g.Quad(c,c+up*(cap-c.y),d+up*(cap-d.y),d,concrete);
                g.Quad(a,b,b+into*depth,a+into*depth,lining,lining,black,black);
                if(lod==Close&&stone&&i>0)g.Beam(a-into*.008f,c-into*.008f,.016f,lining);
            }
            if(!arcade)Box(0,cap*.5f,depth,half*2,cap,.11f,black);
            Box(0,cap+.093f,depth*.5f-.08f,half*2+1.64f,.19f,depth+.16f,ledge);
            // Set the planted deck back from the stone coping. Exposed
            // utility boxes and drainage runs belong on concrete portals.
            if(!arcade){
                Box(0,cap+.197f,depth*.5f+.15f,half*2+1.17f,.048f,depth-.36f,
                    stone?Surface(0x718949,Lawn):Surface(0x969591,Gravel));
                if(lod==Close&&!stone){
                    for(int i=-1;i<=1;i++){
                        Box(i*1.38f,cap+.326f,depth-.93f,1.15f,.23f,1.42f,iron);
                        for(int j=0;j<7;j++)Box(i*1.38f,cap+.469f,depth-1.5f+j*.19f,1.1f,.058f,.084f,lining);
                    }
                }
            }
            Box(0,cap-.095f,-.045f,half*2+1.54f,.086f,.17f,ashlar);
            // Keep paint and lights above the imported asphalt, including
            // the wider roads' slight height bias.
            g.Quad(P(-half,.113f,0),P(-half,.113f,depth),P(half,.113f,depth),P(half,.113f,0),
                C(0x44474a),arcade?lining:black,arcade?lining:black,C(0x44474a));
            if(lod==Close){
                for(int side=-1;side<=1;side+=2){
                    float x=side*(half-.4f);
                    g.Quad(P(x-.056f,.118f,0),P(x-.056f,.118f,depth),P(x+.056f,.118f,depth),P(x+.056f,.118f,0),
                        ledge,lining,lining,ledge);
                }
            }
            for(int sign=-1;sign<=1;sign+=2){
                float x=sign*(half+.36f);
                Box(x,cap*.5f,depth*.5f,.72f,cap,depth,concrete);
                Box(sign*(half+.165f),spring*.5f,-.077f,.33f,spring,.17f,ashlar);
                Box(sign*(half-.111f),.207f,depth*.5f,.228f,.21f,depth,lining);
                Box(sign*(half-.03f),spring*.5f,depth*.5f,.065f,spring,depth,lining);
                if(lod==Far)continue;
                // Battered retaining walls, coping and recessed reflector posts.
                var low=P(sign*(half+.72f),.48f,-2.48f);
                var high=P(x,2.48f,-.09f);
                var foot=P(x,.102f,-.09f);
                var toe=P(sign*(half+.72f),.102f,-2.48f);
                var edge=across*(sign*.21f);
                g.Quad(toe-edge,low-edge,high-edge,foot-edge,concrete);
                g.Quad(foot+edge,high+edge,low+edge,toe+edge,concrete);
                g.Quad(toe+edge,low+edge,low-edge,toe-edge,ashlar);
                g.Beam(low,high,.44f,ashlar);
                Box(sign*(half+.62f),.36f,-2.55f,.44f,.53f,.41f,lining);
                Box(sign*(half+.62f),.488f,-2.764f,.263f,.115f,.035f,C(0xffc25e,145));
                for(int k=0;k<3;k++){
                    float z=depth*(.15f+.31f*k);
                    Box(sign*(half-.088f),2.89f,z,.109f,.095f,.22f*depth,C(0xffdfa7,(byte)(190-k*43)));
                    Box(sign*(half-.163f),.342f,z,.13f,.072f,.22f,C(0xeac277,120));
                }
                if(lod!=Close)continue;
                
                if(!arcade&&!stone){
                    float outer=sign*(half+.73f);
                    Box(outer,cap-.29f,depth*.5f,.067f,.18f,depth,ashlar);
                    for(int j=1;j<depth;j+=2){
                        Box(outer,cap*.5f,j,.042f,cap-.43f,.028f,lining);
                        Box(outer+sign*.045f,.55f,j,.17f,.89f,.48f,ashlar);
                    }
                }
                for(int j=0;j<7;j++)
                    Box(sign*(half+.155f),.43f+j*.437f,-.169f,.333f,.021f,.024f,lining);
                Box(sign*(half-.083f),1.16f,depth*.5f,.052f,.164f,depth,C(0xd2b585));
                Box(sign*(half+.57f),3.89f,-.16f,.16f,.51f,.35f,iron);
                Box(sign*(half+.57f),3.84f,-.35f,.125f,.32f,.036f,C(0xffead1,160));
            }
            // A short bank returns the roof to grade, without stretching
            // across to another road above a long tunnel.
            var r=across*(half+.74f);
            var peak=P(0,cap+.19f,depth);
            var toeBack=P(0,.077f,depth+Min(5,depth));
            var cover=stone?Surface(0x6e804f,Lawn):concrete;
            if(!arcade){
                g.Quad(peak-r,toeBack-r,toeBack+r,peak+r,cover);
                g.Tri(peak-r,P(0,.067f,depth)-r,toeBack-r,concrete);
                g.Tri(peak+r,toeBack+r,P(0,.067f,depth)+r,concrete);
            }
            if(lod==Far)return;
            // Reversible lane signals follow the source direction and the
            // local driving side. One narrow lane gets one panel.
            var life=GeometryRegion?.atlas?.life;
            if(life?.AccessOnly(mouth)==true){
                // A courtyard or blind access gets a no-through-road plate
                // and a recessed slatted gate instead of a green lane arrow.
                float x=(city==8||city==9?-1:1)*(half+.34f);
                Box(x,2.36f,-.2f,.64f,.76f,.09f,C(0x255890));
                Box(x,2.27f,-.252f,.106f,.41f,.02f,ledge);
                Box(x,2.53f,-.252f,.43f,.145f,.02f,C(0xcf392e));
                Box(0,1.48f,depth-.17f,half*2,2.84f,.12f,iron);
                for(float h=.22f;h<2.9f;h+=.18f)Box(0,h,depth-.26f,half*2,.088f,.076f,lining);
                return;
            }
            bool exitOnly=life?.ExitOnly(mouth)==true;
            int lanes=f.width<6?1:2;
            for(int i=0;i<lanes;i++){
                float x=lanes==1?0:(i==0?-1:1)*Min(1.92f,half*.5f);
                bool enter=f.minHeight!=0?f.minHeight>0:lanes==1||x*(city==8||city==9?-1:1)>0;
                if(exitOnly)enter=false;
                float y=cap-.397f;
                Box(x,y,-.148f,.824f,.588f,.2f,iron);
                Box(x,y,-.251f,.72f,.48f,.036f,black);
                var lamp=enter?C(0x68eda0,215):C(0xff5841,207);
                for(int sign=-1;sign<=1;sign+=2)
                    g.Beam(P(x+sign*.157f,y+.121f,-.28f),P(x+(enter?0:-sign*.157f),y-.126f,-.28f),.062f,lamp);
                if(enter)g.Beam(P(x,y+.17f,-.28f),P(x,y-.126f,-.28f),.057f,lamp);
            }
            if(lod==Close){
                for(int j=-1;j<=1;j++)
                    Box(0,cap+.45f+.243f*j,.19f,half*2+1.48f,.043f,.064f,iron);
                int posts=CeilToInt(f.width/1.75f);
                for(int j=0;j<=posts;j++)
                    Box((half+.7f)*(2f*j/posts-1),cap+.437f,.19f,.055f,.56f,.055f,iron);
            }
        }
    }
}
