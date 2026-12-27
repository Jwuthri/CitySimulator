using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        static readonly Color32 Walnut=C(0x784836),Oak=C(0xbf8158),Maple=C(0xe7ad73),
            Sea=C(0x276776),Mint=C(0x83c3a4),Fired=C(0xcd5638),Page=C(0xfff1cb),Tea=C(0x985936),
            Paper=C(0xeee5cd),Pine=C(0x155953),Denim=C(0x2e4b74),Berry=C(0xa03745);
        static readonly Color32[] Prints={Denim,Gold,Fired,Sea,Page,Mint,Berry,Oak};

        // Floor contact shadows and the cast-light band are baked into this
        // one static draw when the resident's activity or daylight changes.
        void BuildRoom(Citizen person)
        {
            g.Clear();
            var plaster=scene==Scene.Workshop?C(0xccd4ce):scene==Scene.School?C(0xf2dead):
                scene==Scene.Cafe?C(0xe2b185):C(0xf3ddbc);
            if(scene==Scene.Sleep)plaster=C(0x97adc4);
            g.Box(0,-.082f,0,7,.144f,6,Walnut);
            for(int i=0;i<27;i++){
                float z=-2.31f+i*.194f;
                for(int piece=0;piece<3;piece++){
                    float x=(piece-1)*2.93f+(i%3-1)*.83f;
                    var dye=Color32.Lerp(Oak,Maple,((i*41+piece*11)%19)*.04f);
                    g.Box(x,-.019f,z,2.926f,.036f,.189f,dye);
                }
            }
            for(int s=-1;s<=1;s+=2){
                g.Box(s*3.42f,1.51f,.12f,.12f,3.06f,5.1f,plaster);
                g.Box(s*3.35f,.344f,.12f,.048f,.691f,5.1f,Sea);
                g.Box(s*3.33f,.704f,.12f,.082f,.059f,5.1f,White);
                g.Box(s*3.32f,.068f,.12f,.092f,.136f,5.1f,Walnut);
            }
            // Window opening [0.34,2.48] x [0.78,2.52].
            g.Box(-1.54f,1.53f,-2.14f,3.76f,3.1f,.14f,plaster);
            g.Box(2.95f,1.53f,-2.14f,.94f,3.1f,.14f,plaster);
            g.Box(1.41f,.39f,-2.14f,2.14f,.78f,.14f,plaster);
            g.Box(1.41f,2.81f,-2.14f,2.14f,.58f,.14f,plaster);
            var wainscot=Color32.Lerp(accent,Ink,.42f);
            g.Box(0,.333f,-2.048f,6.75f,.68f,.064f,wainscot);
            for(int j=-21;j<=21;j++)g.Box(j*.156f,.333f,-2.008f,.019f,.668f,.018f,Color32.Lerp(wainscot,Ink,.26f));
            g.Box(0,.678f,-2.01f,6.81f,.065f,.132f,White);
            g.Box(0,.058f,-1.995f,6.83f,.116f,.095f,Walnut);
            Window(person.Home);
            if(scene==Scene.School)Chalkboard();
            else if(scene==Scene.Workshop)Pegboard();
            else{
                Print(-.437f,1.638f,.996f,person.Home);
                Print(-1.487f,1.665f,.795f,person.Home+3);
            }
            Bookcase(-2.459f,-1.694f,scene==Scene.Workshop);
            Planter(2.397f,0,-1.315f,1.265f);
            if(scene==Scene.Sleep)Bedroom();
            else{
                if(scene==Scene.Reading)Lounge();
                else{
                    WorkSeat(0,0,accent);
                    Worktop(person);
                }
                if(scene==Scene.School){
                    for(int s=-1;s<=1;s+=2){
                        WorkSeat(1.337f*s,-1.172f,s>0?Fired:Sea);
                        Table(1.337f*s,-.65f,.95f,.492f,.61f,Maple);
                        Books(1.337f*s+.17f,.613f,-.65f,3);
                    }
                }else if(scene==Scene.Cafe||Meals)Kitchen();
                else{
                    Credenza(1.128f,-1.701f);
                    Lamp(1.663f,.708f,-1.65f);
                    Books(.694f,.702f,-1.677f,3);
                    Planter(.094f,.702f,-1.689f,.482f);
                }
            }
            g.Write(shell);Illuminate(shell,false);
            var colors=shell.colors32;
            var points=shell.vertices;
            for(int i=0;i<points.Length;i++){
                var p=points[i];
                if(p.z< -2.2f)continue;
                float lamp=Clamp01(1-Vector3.Distance(p,new Vector3(1.64f,1,-1.65f))*.52f);
                float light=Clamp01(.32f+.33f*p.x-.18f*p.z+.1f*p.y);
                float gain=lightBand==2?.865f+.195f*light:lightBand==1?.808f+.27f*light+.18f*lamp:
                    scene==Scene.Sleep?.42f+.39f*light+.38f*lamp:.68f+.11f*light+.28f*lamp;
                var pixel=colors[i];
                pixel.r=(byte)Clamp(pixel.r*(gain+(lightBand==1?.10f:0)),0,255);
                pixel.g=(byte)Clamp(pixel.g*gain,0,255);
                pixel.b=(byte)Clamp(pixel.b*(gain+(lightBand==0?.129f:-.015f)),0,255);
                colors[i]=pixel;
            }
            shell.colors32=colors;
        }

        void Window(int seed)
        {
            for(int i=0;i<3;i++){
                g.Box(.327f+i*1.082f,1.65f,-2.064f,i==1?.062f:.106f,1.857f,.142f,White);
                g.Box(1.41f,.78f+i*.867f,-2.061f,2.274f,i==1?.049f:.091f,.142f,White);
            }
            g.Box(1.41f,.767f,-1.991f,2.38f,.092f,.342f,Maple);
            g.Box(1.41f,2.602f,-1.871f,2.882f,.053f,.065f,Walnut);
            for(int j=0;j<4;j++)g.Box(1.41f,2.467f-j*.059f,-1.919f,2.244f,.04f,.079f,Paper);
            if(scene!=Scene.Workshop&&scene!=Scene.School){
                for(int s=-1;s<=1;s+=2)for(int j=0;j<6;j++){
                    float x=1.41f+s*(1.036f+j*.057f);
                    g.Box(x,1.38f,-1.851f+(j%2)*.055f,.075f,2.371f,.08f,
                        Color32.Lerp(accent,Ink,j%2==0?.074f:.25f));
                    g.Box(x,1.032f,-1.776f,.074f,.063f,.086f,Gold);
                    g.Box(x,2.568f,-1.884f,.044f,.113f,.038f,Gold);
                }
            }
            // Parallax skyline beyond the mullions. Every lot keeps its
            // own outlook when the camera moves or the resident switches tasks.
            bool night=lightBand==0;
            for(int i=0;i<22;i++){
                uint r=Hash((uint)(seed+791*i));
                float x=(i-10)*1.53f,top=.44f+(r%181)*.015f;
                float z=-10+(i%3)*.82f;
                var tint=Color32.Lerp(night?C(0x1c263e):C(0x7994aa),night?Denim:Cloud,((r>>8)%13)*.06f);
                g.Box(x,top-2.62f,z,1.409f,5.24f,1.138f,tint);
                g.Box(x+.147f,top+.166f,z,.67f,.374f,.62f,tint);
                for(int col=-1;col<=1;col++)for(int row=0;row<8;row++)
                    g.Box(x+col*.403f,top-.284f-row*.461f,z+.582f,.238f,.218f,.045f,
                        night?((row*7+col+(int)(r%9))%3==0?Gold:Ink):C(0x547f98));
            }
            if(night)for(int i=0;i<73;i++){
                uint r=Hash((uint)(i*23+117));
                g.Box((r%304)*.1f-12,2.2f+(r>>11)%44*.11f,-13,.026f,.026f,.013f,Light);
            }
        }

        void Print(float x,float y,float w,int seed)
        {
            g.Box(x,y,-2.012f,w,w*.862f,.084f,Walnut);
            g.Box(x,y,-1.964f,w*.934f,w*.803f,.017f,Paper);
            g.Box(x,y,-1.95f,w*.799f,w*.676f,.018f,seed%2==0?Mint:C(0xdfa173));
            Disc(x+.158f*w,y+.131f*w,-1.936f,.092f*w,seed%2==0?Gold:Page);
            for(int i=0;i<3;i++){
                float a=x-w*.398f+i*.188f*w;
                g.Tri(new Vector3(a,y-w*.331f,-1.924f+i*.005f),
                    new Vector3(a+w*.417f,y-w*.331f,-1.924f+i*.005f),
                    new Vector3(a+w*.165f,y+w*(i==1?.184f:.06f),-1.924f+i*.005f),i==1?Pine:i==0?Sea:Denim);
            }
        }

        void Disc(float x,float y,float z,float radius,Color32 dye)
        {
            Vector3 center=new Vector3(x,y,z);
            for(int i=0;i<20;i++){
                float a=i*PI*.1f,b=(i+1)*PI*.1f;
                g.Tri(center,center+new Vector3(Cos(a),Sin(a),0)*radius,
                    center+new Vector3(Cos(b),Sin(b),0)*radius,dye);
            }
        }

        void Chalkboard()
        {
            g.Box(-.962f,1.59f,-2.01f,2.351f,1.226f,.123f,Maple);
            g.Box(-.962f,1.59f,-1.939f,2.269f,1.136f,.036f,Pine);
            g.Box(-.962f,1.04f,-1.887f,2.38f,.074f,.142f,Maple);
            Lettering("ABC",-.372f,1.821f,-1.906f,.045f,White);
            Lettering("XYZ",-.372f,1.427f,-1.906f,.045f,Gold);
            Disc(-1.623f,1.706f,-1.912f,.201f,Gold);
            for(int i=0;i<7;i++)g.Box(-1.104f-i*.121f,1.166f,-1.912f,.074f,.07f+.034f*i,.014f,i%2==0?Page:Mint);
            g.Box(-.344f,1.092f,-1.863f,.135f,.032f,.035f,White);
            g.Box(-1.292f,1.098f,-1.868f,.186f,.048f,.074f,Fired);
        }
        void Lettering(string word,float x,float y,float z,float size,Color32 dye)
        {
            for(int c=0;c<word.Length;c++){
                int glyph=word[c]=='X'?0b101_101_010_101_101:Lot.SignGlyph(word[c]);
                for(int j=0;j<15;j++)if((glyph&(1<<(14-j)))!=0)
                    g.Box(x-(4*c+j%3)*size,y-(j/3)*size,z,size*.927f,size*.927f,.011f,dye);
            }
        }

        void Pegboard()
        {
            g.Box(-.907f,1.59f,-1.976f,2.11f,1.556f,.134f,Steel);
            for(int i=0;i<14;i++)for(int j=0;j<8;j++)
                g.Box(-1.868f+.144f*i,1.033f+j*.167f,-1.898f,.029f,.029f,.029f,Ink);
            for(int i=0;i<6;i++){
                float x=-1.747f+i*.279f;
                g.Box(x,1.656f,-1.834f,.046f,.532f,.052f,Cloud);
                g.Box(x,1.39f,-1.83f,.086f,.203f,.075f,i%2==0?Fired:Ink);
                g.Box(x,1.886f,-1.825f,.173f,.067f,.116f,Ink);
            }
        }
    }
}
