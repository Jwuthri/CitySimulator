using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        float Pitch=>regional?1.03f:.90f;
        static readonly Color32 Ink=C(0x172935),Steel=C(0x91acb8),White=C(0xfff8df),
            Gold=C(0xffba35),Light=C(0xfffdec),Cloud=C(0xe3ebea),Black=C(0x101c25);

        void Chair(Vector3 pos,int index)
        {
            g.origin=pos;
            var cloth=regional?C(0x21516a):bus?C(0x24578b):C(0x116d79);
            var edge=Color32.Lerp(cloth,Ink,.53f);
            int side=Sign(pos.x)>0?1:-1;
            g.Box(0,.012f,.038f,.543f,.015f,.562f,Ink);
            g.Box(0,.198f,0,.134f,.392f,.17f,Steel);
            g.CappedBox(.293f,.055f,.546f,.086f,.532f,.053f,.021f,Ink);
            g.CappedBox(.37f,.064f,.532f,.081f,.504f,.042f,.023f,cloth);
            // Curved shells with inset fabric panels, stitched bolsters and seat handles.
            g.CappedBox(.366f,-.222f,.548f,.694f,.088f,.03f,.037f,Cloud);
            g.Box(0,.722f,-.165f,.459f,.572f,.058f,cloth);
            g.Box(0,.699f,-.271f,.412f,.373f,.013f,Steel);
            g.Box(0,.601f,-.283f,.344f,.164f,.018f,Ink);
            g.Box(0,.755f,-.279f,.294f,.119f,.01f,Cloud);
            g.Box(0,.783f,-.288f,.254f,.029f,.01f,livery);
            for(int s=-1;s<=1;s+=2){
                g.Box(.219f*s,.728f,-.137f,.064f,.57f,.107f,edge);
                g.Box(.185f*s,.736f,-.102f,.009f,.524f,.012f,livery);
                g.Box(.196f*s,.403f,.076f,.018f,.087f,.43f,edge);
            }
            for(int j=0;j<8;j++){
                float x=(j-3.5f)*.045f;
                var dye=j%3==0?livery:edge;
                g.Box(x,.454f,.177f,.013f,.007f,.208f,dye);
                g.Box(x,.709f,-.132f,.012f,.307f,.012f,dye);
            }
            if(regional){
                g.CappedBox(.956f,-.214f,.506f,.315f,.147f,.047f,.059f,edge);
                g.Box(0,1.164f,-.137f,.31f,.174f,.021f,White);
                g.Box(0,1.103f,-.122f,.31f,.022f,.013f,livery);
            }else{
                var grip=bus?Gold:Steel;
                for(int s=-1;s<=1;s+=2)g.Box(.139f*s,1.082f,-.222f,.038f,.116f,.043f,grip);
                g.Box(0,1.143f,-.222f,.317f,.034f,.043f,grip);
            }
            int aisle=(index%4==1||index%4==2)?-side:side;
            g.Box(aisle*.259f,.531f,-.041f,.037f,.228f,.044f,Steel);
            g.Box(aisle*.259f,.639f,.028f,.054f,.051f,.339f,Ink);
            g.origin=Vector3.zero;
        }

        void BuildCabin()
        {
            g.Clear();
            float z=(rows-1)*Pitch*.5f+1.76f,w=regional?1.49f:1.405f;
            g.Box(0,-.042f,0,w*2,.08f,2*z,C(0x354550));
            g.Box(0,.004f,0,.505f,.007f,z*2,C(0x617481));
            g.Box(0,2.359f,0,w*2,.14f,2*z,Cloud);
            if(network>=Passengers.M+MetroNetwork.Editable&&network<Passengers.S){
                for(int k=0;k<Passengers.Aisle;k+=2){
                    float at=AisleZ(k)-.35f,x=AisleFace(k)*.248f;
                    g.Box(x,1.15f,at,.032f,2.3f,.032f,Steel);
                    g.Box(x,1.41f,at,.039f,.59f,.039f,Gold);
                    g.Box(x,.035f,at,.092f,.07f,.092f,Ink);
                }
            }
            for(int s=-1;s<=1;s+=2){
                float x=s*w;
                g.Box(x,.388f,0,.092f,.777f,z*2,Cloud);
                g.Box(x,2.041f,0,.092f,.542f,z*2,Cloud);
                g.Box(x*.968f,.773f,0,.112f,.057f,z*2,Ink);
                g.Box(x*.969f,.706f,0,.074f,.073f,z*2,livery);
                g.Box(x*.971f,1.773f,0,.086f,.071f,z*2,Ink);
                g.Box(x*.968f,1.851f,0,.081f,.063f,z*2,livery);
                g.Box(s*.266f,.009f,0,.023f,.016f,z*2,Gold);
                g.Box(s*.714f,2.248f,0,.253f,.102f,z*2,Steel);
                g.Box(s*.714f,2.19f,0,.196f,.026f,z*2,Light);
                g.Box(s*.455f,2.034f,0,.049f,.047f,z*2,bus?Gold:Steel);
                g.Box(s*1.17f,1.995f,0,.43f,.078f,z*2,Steel);
                g.Box(s*.96f,2.047f,0,.047f,.122f,z*2,Ink);
                for(int j=0;j<=rows;j++){
                    float at=(j-rows*.5f)*Pitch;
                    if(j%2==0){
                        g.Box(x,1.265f,at,.09f,1.055f,.117f,Black);
                        g.Box(.965f*x,1.265f,at,.053f,1.032f,.078f,Steel);
                        g.Box(.455f*s,2.168f,at,.032f,.257f,.043f,Steel);
                        // Stop-request strips on bus pillars, service maps over
                        // the glass and fastening collars under the rack.
                        if(bus){
                            g.Box(.937f*x,1.16f,at,.044f,.153f,.082f,Gold);
                            g.Box(.917f*x,1.177f,at,.021f,.056f,.053f,C(0xe74037));
                        }
                        g.Beam(new Vector3(.955f*x,1.81f,at),new Vector3(.96f*s,1.986f,at),.037f,Steel);
                        if(j<rows){
                            float center=at+Pitch;
                            g.Box(.917f*s,2.107f,center,.043f,.204f,1.38f,White);
                            g.Box(.89f*s,2.104f,center,.017f,.023f,1.14f,livery);
                            for(int dot=-3;dot<=3;dot++){
                                float stop=center+dot*.176f;
                                g.Box(.879f*s,2.103f,stop,.012f,.049f,.049f,Ink);
                                g.Box(.869f*s,2.103f,stop,.011f,.029f,.029f,dot==0?Gold:White);
                                g.Box(.892f*s,2.163f,stop,.012f,.012f,.107f,Steel);
                            }
                        }
                    }
                    if(!regional){
                        g.Box(s*.455f,1.954f,at,.039f,.168f,.046f,Ink);
                        for(int k=-1;k<=1;k+=2)g.Beam(new Vector3(s*.455f,1.886f,at),
                            new Vector3(s*.455f,1.759f,at+k*.076f),.028f,Gold);
                        g.Box(s*.455f,1.76f,at,.028f,.029f,.178f,Gold);
                    }
                    g.Box(s*.714f,2.181f,at,.211f,.023f,.036f,Ink);
                }
                g.Box(0,1.14f,s*z,w*2,2.32f,.094f,Cloud);
                for(int k=-1;k<=1;k+=2){
                    g.Box(k*.349f,1.01f,s*(z-.064f),.672f,2.017f,.043f,Steel);
                    g.Box(k*.349f,1.263f,s*(z-.092f),.541f,.93f,.017f,Ink);
                    g.Box(k*.349f,.61f,s*(z-.093f),.64f,.086f,.016f,livery);
                    g.Box(k*.761f,1.067f,s*(z-.18f),.045f,2.114f,.045f,Gold);
                }
                // A framed travel poster with a dawn skyline.
                float wall=s*(z-.064f);
                g.Box(1.071f,1.334f,wall,.526f,.815f,.04f,Ink);
                g.Box(1.071f,1.334f,wall-.024f*s,.478f,.763f,.021f,C(0x59abc0));
                g.Box(1.071f,1.072f,wall-.037f*s,.478f,.241f,.012f,White);
                g.Box(1.179f,1.526f,wall-.04f*s,.106f,.106f,.012f,Gold);
                for(int bar=0;bar<7;bar++){
                    float size=.052f+.041f*((bar*3+1)%6);
                    g.Box(.876f+bar*.065f,1.193f+size*.5f,wall-.049f*s,.062f,size,.012f,bar%2==0?Ink:C(0x245c77));
                }
                g.Box(1.071f,1.131f,wall-.049f*s,.39f,.023f,.012f,Ink);
                g.Box(1.071f,1.064f,wall-.049f*s,.262f,.021f,.012f,livery);
                g.Box(0,1.935f,s*(z-.109f),1.17f,.228f,.057f,Ink);
                string label=bus?"CITY BUS":regional?"REGIONAL":"METRO";
                for(int j=0;j<label.Length;j++){
                    int glyph=Lot.SignGlyph(label[j]);
                    for(int k=0;k<15;k++)if((glyph&(1<<(14-k)))!=0)
                        g.Box(s*(j*4+k%3-label.Length*2+1)*.029f,1.995f-k/3*.029f,s*(z-.145f),.024f,.024f,.012f,Gold);
                }
            }
            for(int n=0;n<perCar;n++)if(n/4!=nearRow)Chair(places[n],n);
            g.Write(shell);
            Illuminate(shell,false);
        }
        void BuildTunnel()
        {
            g.Clear();
            for(int s=-1;s<=1;s+=2){
                g.Box(s*3.54f,1,0,.27f,6,90,C(0x202c3a));
                for(int j=-12;j<12;j++){
                    float z=j*3;
                    g.Box(s*3.29f,1,z,.25f,5,.29f,C(0x374956));
                    g.Box(s*3.09f,1.64f,z,.145f,.426f,.234f,Ink);
                    g.Box(s*2.99f,1.64f,z,.078f,.349f,.145f,j%4==0?Gold:White);
                }
                for(int j=0;j<4;j++)g.Box(s*3.1f,.6f+j*.135f,0,.079f,.066f,88,j==2?livery:Black);
            }
            g.Write(tunnel);
        }
    }
}
