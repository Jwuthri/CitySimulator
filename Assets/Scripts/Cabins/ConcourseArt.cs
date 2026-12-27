using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        static readonly Color32 Porcelain=C(0xdcd9c8),Rail=C(0x384e59),TealLamp=C(0x64ffdb,229),
            AmberLamp=C(0xffbf58,220),WarmLamp=C(0xffe8bc,238);

        void BuildConcourse()
        {
            g.Clear();
            float breadth=WingJourney.PassageWidth,edge=breadth*.5f;
            float clear=2*halfRun-2.16f;
            g.Box(0,-10,0,540,.1f,540,C(0x102433,255));
            g.Box(0,-.519f,0,halfRun*2+2.97f,.291f,breadth+.63f,Cut);
            g.Box(0,-.221f,0,clear,.422f,breadth+.23f,Rail);
            g.Box(0,-.231f,-edge-.125f,clear,.105f,.066f,Maple);
            g.Box(0,-.082f,0,clear,.164f,breadth,Steel);
            int tiles=Clamp(CeilToInt(clear/.674f),2,144);
            for(int i=0;i<tiles;i++){
                float w=clear/tiles,x=w*(i+.5f)-clear*.5f;
                g.Box(x,.009f,0,w-.014f,.018f,1.226f,i%2==0?Plaster:Porcelain);
                for(int side=-1;side<=1;side+=2)
                    g.Box(x,.009f,side*(edge+.646f)*.5f,w-.017f,.019f,edge-.657f,i%2==0?Sea:C(0x306570));
            }
            for(int s=-1;s<=1;s+=2){
                g.Box(0,.025f,s*.626f,clear,.014f,.048f,Glow);
                g.Box(0,.03f,s*.792f,clear,.018f,.031f,TealLamp);
                g.Box(0,.044f,s*(edge-.062f),clear,.079f,.094f,Cut);
            }
            int arrows=Clamp(FloorToInt(clear/2.35f),1,28);
            for(int j=0;j<arrows;j++){
                float x=clear*((j+.5f)/arrows-.5f);
                for(int s=-1;s<=1;s+=2){
                    g.Beam(new Vector3(x-.13f,.025f,.225f*s),new Vector3(x+.054f,.025f,0),.037f,Sea);
                    g.Beam(new Vector3(x+.016f,.025f,.225f*s),new Vector3(x+.20f,.025f,0),.037f,Sea);
                }
            }
            g.Box(0,1.138f,edge+.151f,clear,2.284f,.176f,Cut);
            g.Box(0,2.263f,edge-.033f,clear,.101f,.547f,Rail);
            g.Box(0,2.189f,edge-.272f,clear,.039f,.069f,WarmLamp);
            g.Box(0,.138f,edge+.007f,clear,.25f,.097f,Steel);
            g.Box(0,.32f,edge-.049f,clear,.042f,.058f,AmberLamp);
            int bays=Clamp(RoundToInt(clear/3.27f),1,22);
            float bay=clear/bays;
            for(int i=0;i<bays;i++){
                float x=bay*(i+.5f)-clear*.5f;
                g.Box(x,1.194f,edge+.042f,bay-.068f,1.98f,.114f,Porcelain);
                g.Box(x,.58f,edge-.026f,bay-.081f,.41f,.037f,Sea);
                for(int k=-1;k<=1;k++){
                    float top=2.13f;
                    g.Box(x,top+k*.037f,edge-.057f,bay-.105f,.017f,.026f,Oak);
                }
                if(i%3==1&&bay>2.67f){
                    // Recessed waiting bench and curved armrests.
                    for(int s=-1;s<=1;s+=2){
                        g.Box(x+.836f*s,.226f,edge-.287f,.064f,.421f,.397f,Ink);
                        g.Box(x+.868f*s,.557f,edge-.285f,.045f,.163f,.04f,Steel);
                        g.Box(x+.868f*s,.629f,edge-.237f,.048f,.041f,.334f,Steel);
                    }
                    for(int j=0;j<4;j++)
                        g.Box(x,.454f,edge-.152f-j*.103f,1.891f,.072f,.094f,j%2==0?Oak:Maple);
                    g.Box(x,1.489f,edge-.037f,1.86f,.397f,.089f,Ink);
                    LinkSign("LINK",x-.256f,1.576f,edge-.098f,.046f,WarmLamp);
                    ArrowSign(x+.59f,1.49f,edge-.117f,TealLamp);
                }else{
                    Mural(x,edge-.081f,Min(bay-.34f,2.837f),i);
                }
                float post=x-bay*.5f;
                g.Box(post,1.194f,edge-.074f,.096f,2.192f,.129f,Steel);
                g.Box(post,1.231f,edge-.141f,.043f,1.394f,.061f,WarmLamp);
                // A low guard at the cut plane leaves the visitor visible.
                g.Box(post,.203f,-edge+.047f,.074f,.381f,.079f,Rail);
                g.Box(x,.397f,-edge+.047f,bay,.042f,.066f,Steel);
                if(bay>2.375f)
                    g.Box(x,.245f,-edge+.047f,bay-.239f,.077f,.058f,i%2==0?Maple:Sea);
            }
            Shaft(-1);Shaft(1);
            g.Write(shell);
        }

        void ArrowSign(float x,float y,float z,Color32 light)
        {
            g.Box(x,y,z,.308f,.04f,.018f,light);
            for(int s=-1;s<=1;s+=2)
                g.Beam(new Vector3(x+.143f,y,z),new Vector3(x+.018f,y+s*.121f,z),.039f,light);
        }
        void LinkSign(string label,float x,float y,float z,float size,Color32 dye)
        {
            for(int n=0;n<label.Length;n++){
                int glyph=Lot.SignGlyph(label[n]);
                for(int bit=0;bit<15;bit++)if((glyph&(1<<(14-bit)))!=0){
                    float start=(n*4+bit%3-(label.Length*2-1))*size;
                    g.Box(x+start,y-size*(bit/3),z,size*.939f,size*.939f,.029f,dye);
                }
            }
        }
        void Mural(float x,float z,float width,int index)
        {
            // Silkscreen-style landscape assembled on the tile panels.
            g.Box(x,1.397f,z,width,1.014f,.074f,Walnut);
            g.Box(x,1.397f,z-.04f,width-.069f,.946f,.034f,Paper);
            g.Box(x,1.397f,z-.067f,width-.155f,.863f,.026f,index%2==0?Pane:Maple);
            Vector3 sun=new Vector3(x+width*.172f,1.596f,z-.09f);
            for(int k=0;k<16;k++){
                float a=k*PI*.125f,b=a+PI*.125f;
                g.Tri(sun,sun+.146f*new Vector3(Cos(b),Sin(b),0),
                    sun+.146f*new Vector3(Cos(a),Sin(a),0),index%2==0?Gold:White);
            }
            for(int i=0;i<3;i++){
                float left=x+width*(i*.213f-.396f),back=z-.105f-i*.007f;
                g.Tri(new Vector3(left,.979f,back),
                    new Vector3(left+.172f*width,1.364f+.27f*(i%2),back),
                    new Vector3(left+.364f*width,.979f,back),
                    i==0?Denim:i==1?Sea:Pine);
            }
        }

        static readonly int[] Digits={
            0b111_101_101_101_111,0b010_110_010_010_111,0b111_001_111_100_111,
            0b111_001_111_001_111,0b101_101_111_001_001,0b111_100_111_001_111,
            0b111_100_111_101_111,0b111_001_010_010_010,0b111_101_111_101_111,0b111_101_111_001_111
        };
        void WingNumber(int number,float x,float y,float z,Color32 lamp)
        {
            int count=number>99?3:number>9?2:1;
            float unit=count==1?.116f:count==2?.103f:.084f;
            for(int j=0;j<count;j++,number/=10){
                int glyph=Digits[number%10];
                for(int k=0;k<15;k++)if((glyph&(1<<(14-k)))!=0)
                    g.Box(x+(k%3+2*count-3-j*4)*unit,y-(k/3)*unit,z,unit*.918f,unit*.918f,.029f,lamp);
            }
        }

        void Shaft(int side)
        {
            float top=-WingJourney.Basement,x=side*halfRun;
            var guide=side<0?AmberLamp:TealLamp;
            var enamel=side<0?C(0xa25b34):C(0x227675);
            g.Box(x,-.209f,0,2.173f,.348f,2.972f,Ink);
            g.Box(x,top*.5f+.629f,1.277f,2.242f,top+1.35f,.209f,Rail);
            g.Box(x,top*.5f+.57f,1.159f,1.913f,top+1.25f,.042f,Ink);
            for(int j=-2;j<=2;j++){
                g.Box(x+j*.253f,top*.5f+.41f,1.114f,.034f,top+1.23f,.08f,Steel);
                g.Box(x+.249f*side,(j+2)*.847f+.412f,1.029f,1.322f,.061f,.084f,Rail);
            }
            for(int s=-1;s<=1;s+=2){
                float post=x+s*1.051f;
                g.Box(post,top*.5f+.515f,1.119f,.166f,top+1.451f,.19f,Steel);
                g.Box(post,top*.5f+.496f,1.012f,.031f,top+1.378f,.032f,guide);
                g.Box(x+side*1.075f,top*.5f+.098f,s*.991f,.172f,top+.47f,.175f,Rail);
                g.Box(x+side*1.132f,top*.5f+.147f,s*.932f,.082f,top+.489f,.089f,enamel);
                g.Box(x-side*1.127f,1.007f,s*1.096f,.118f,2.035f,.165f,Rail);
                g.Box(x-side*1.122f,1.061f,s*.965f,.089f,1.644f,.055f,guide);
                g.Box(x+side*1.693f,top+.52f,s*.906f,1.237f,.064f,.053f,Gold);
                for(int j=0;j<3;j++)
                    g.Box(x+side*(1.17f+j*.523f),top+.256f,s*.906f,.034f,.521f,.034f,Steel);
            }
            // The landing slab tops out exactly at the lobby datum.
            g.Box(x+side*1.692f,top-.184f,0,1.231f,.328f,2.344f,Ink);
            g.Box(x+side*1.692f,top-.038f,0,1.231f,.074f,2.354f,Plaster);
            g.Box(x+side*1.692f,top-.125f,-1.174f,1.216f,.035f,.039f,guide);
            Planter(x+side*1.889f,top,.357f,.852f);
            for(int j=0;j<4;j++){
                float y=j*1.012f;
                g.Box(x+side*1.161f,y+.477f,0,.142f,.972f,1.918f,j%2==0?Sea:Rail);
                g.Box(x+side*1.171f,y+.884f,-.992f,.139f,.058f,.049f,guide);
            }
            g.Box(x,top+1.173f,1.041f,2.241f,.794f,.18f,Cut);
            g.Box(x,top+.848f,.927f,2.118f,.027f,.032f,guide);
            int wing=(side<0?passage.StartPlan:passage.EndPlan).WingIndex+1;
            WingNumber(wing,x,top+1.402f,.924f,guide);
            for(int s=-1;s<=1;s+=2)
                g.Box(x+s*.66f,top+1.181f,.929f,.36f,.032f,.031f,guide);
            g.Box(x,top+1.613f,1.057f,2.315f,.099f,.31f,enamel);
            g.Box(x-side*1.112f,2.035f,0,.177f,.092f,2.38f,Steel);
            g.Box(x-side*1.108f,1.966f,0,.076f,.048f,1.91f,WarmLamp);
        }

        void BuildPlatform()
        {
            g.Clear();
            g.Box(0,-.101f,0,2.004f,.19f,1.995f,Ink);
            g.Box(0,-.159f,0,2.014f,.038f,2.014f,AmberLamp);
            g.Box(0,.001f,0,1.997f,.026f,1.994f,Steel);
            g.Box(0,.017f,0,1.901f,.015f,1.896f,Gold);
            g.Box(0,.028f,0,1.788f,.012f,1.776f,Sea);
            for(int s=-1;s<=1;s+=2){
                float z=s*.953f;
                g.Box(0,.247f,z,1.945f,.407f,.083f,Rail);
                g.Box(0,.38f,z,1.915f,.055f,.094f,TealLamp);
                g.Box(0,.779f,z,1.954f,.063f,.063f,Maple);
                for(int j=-1;j<=1;j++)
                    g.Box(j*.911f,.579f,z,.048f,.381f,.044f,Steel);
            }
            g.Write(tunnel);
        }

        void PassageGates(float amount)
        {
            g.Clear();
            for(int s=-1;s<=1;s+=2){
                float x=s*(halfRun-1.108f);
                for(int edge=-1;edge<=1;edge+=2){
                    float z=edge*(.426f+.866f*amount);
                    g.Box(x,.613f,z,.064f,1.196f,.829f,Ink);
                    g.Box(x,.824f,z,.087f,.573f,.709f,Pane);
                    g.Box(x,.417f,z,.096f,.064f,.738f,Gold);
                }
            }
            g.Write(doorLeaves);
        }
    }
}
