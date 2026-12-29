using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // Baked once and shared by instancing. The sole meets the pavement at y=0.
    // Eight key poses plus their midpoints cover two steps. The final pose is at rest.
    internal static class StreetPeople
    {
        public const int WalkFrames=16, Standing=WalkFrames;
        // Populate attachment points while baking the actual limbs. The
        // street renderer never has to solve a second animation or rig.
        static readonly Vector3[] grip=new Vector3[8*(WalkFrames+1)];
        internal static Vector3 Grip(int style,int frame)=>grip[style*(WalkFrames+1)+frame];
        internal static float BodyScale(int style)=>Widths[style&7];
        public static void Build(Geo g, int style, int frame)
        {
            new Figure(g, style & 7, frame).Draw();
        }

        // Ochre field jacket, coral blazer, knitwear, suit, track top, plum coat,
        // school backpack and a cardigan. The outfits also read at street scale.
        static readonly int[] Coat = {0x987246,0x934742,0x43675f,0x27364a,0xb5b5aa,0x694756,0x46645e,0x865744};
        static readonly int[] Trim = {0x614331,0xd6ad92,0xb28d50,0x182334,0x394758,0xb98675,0x99623e,0xd1b89a};
        static readonly int[] Pants = {0x344e68,0x204d57,0x523d4d,0x25354c,0x21617a,0x383758,0x303b51,0x53655c};
        static readonly int[] Hair = {0x452b26,0x2c1d29,0xab492e,0x291f27,0x352335,0x563330,0x422834,0xc4ccd2};
        static readonly int[] Skin = {0xda8e62,0x99593e,0xffc59a,0xd89467,0x8b4f38,0xeda27c,0xbf754d,0xf2bb8a};
        static readonly int[] Shoes = {0x6d412e,0xf3e4c6,0x844232,0x422d31,0x38414a,0x522937,0x913d36,0x462f26};
        static readonly float[] Heights = {1,.983f,.965f,1.033f,1.008f,.98f,.735f,.946f};
        static readonly float[] Widths = {1,.94f,.91f,1.04f,1.022f,.945f,.782f,1.008f};
        internal static float StrideScale(int style)=>Widths[style&7]*(style==7?.83f:1);
        static readonly float[] FootZ = {.315f,.155f,0,-.155f,-.3f,-.31f,-.068f,.192f};
        static readonly float[] Lift = {0,0,0,0,0,.024f,.074f,.052f};
        static readonly float[] Pitch = {11,0,0,0,-15,-34,-16,3};
        static readonly Color32 Cream=C(0xe4dfd3), Ink=C(0x202135), Chestnut=C(0x693d30);
        static readonly Color32 Gold=C(0xf6bd4e), Sea=C(0x1e7582), Red=C(0x80342c);

        sealed class Figure
        {
            readonly Geo g;
            readonly int k,f;
            readonly bool rest,halfStep;
            readonly float width,height,waist,phase,sway,lean,twist;
            readonly Color32 skin,hair,coat,trim,pants,skinShade,hairLight;
            readonly Vector3 head;
            readonly float headScale;

            public Figure(Geo target,int style,int frame)
            {
                g=target; k=style; rest=frame==Standing;
                halfStep=(frame&1)!=0;
                f=(frame/2)&7;
                width=Widths[k]; height=Heights[k];
                skin=C(Skin[k]); hair=C(Hair[k]); coat=C(Coat[k]); trim=C(Trim[k]); pants=C(Pants[k]);
                skinShade=Color32.Lerp(skin,C(0x7d302b),.28f);
                hairLight=Color32.Lerp(hair,C(0xffdfaa),k==7?.28f:.135f);
                float a=(f+(halfStep?.5f:0))*PI*.25f;
                phase=rest?0:Cos(a);
                sway=rest?0:.024f*Sin(a);
                waist=rest?.866f:.848f-.017f*Cos(2*a-.6f);
                lean=k==7?.086f:rest?.004f:k==6?.04f:.029f;
                twist=-phase*.025f;
                head=new Vector3(sway*.7f,1.512f+waist-.861f,lean+.022f);
                headScale=k==6?.88f:.755f;
            }

            public void Draw()
            {
                Leg(1,f); Leg(-1,(f+4)&7);
                Body();
                Arm(1); Arm(-1);
                Head();
            }

            // Model space stays in metres until the final emission. The six-sided
            // limb sections share an actual joint ring, so a bent knee has no gap.
            Vector3 P(Vector3 p)=>new Vector3(p.x*width,p.y*height,p.z*width);
            void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)=>g.Quad(P(a),P(b),P(c),P(d),color);
            void T(Vector3 a,Vector3 b,Vector3 c,Color32 color)=>g.Tri(P(a),P(b),P(c),color);
            void Patch(Vector3 a,Vector3 b,Vector3 c,Color32 paint)
            {
                if(Vector3.Cross(b-a,c-a).z<0)T(b,a,c,paint);else T(a,b,c,paint);
            }
            void Stripe(Vector3 a,Vector3 b,float r,Color32 color)
            {
                var v=new Vector3(a.y-b.y,b.x-a.x,0).normalized*r;
                Q(a-v,b-v,b+v,a+v,color);
            }
            void Rect(Vector3 o,float x,float y,Color32 color)
            {
                var a=Vector3.right*x; var b=Vector3.up*y;
                Q(o-a-b,o+a-b,o+a+b,o-a+b,color);
            }
            static Vector3[] Hex(Vector3 p,float w,float d)
            {
                var x=Vector3.right*w; var z=Vector3.forward*d;
                return new[]{p-x*.54f+z,p+x*.54f+z,p+x,p+x*.54f-z,p-x*.54f-z,p-x};
            }
            static Vector3[] Oct(Vector3 p,float w,float d)
            {
                var x=Vector3.right*w; var z=Vector3.forward*d;
                return new[]{p-x*.62f+z,p+x*.62f+z,p+x+z*.45f,p+x-z*.45f,
                    p+x*.62f-z,p-x*.62f-z,p-x-z*.45f,p-x+z*.45f};
            }
            Vector3[] Join(Vector3[] lo,Vector3[] hi,Color32 color)
            {
                int start=g.Count;
                for(int i=0,j=lo.Length-1;i<lo.Length;j=i++)
                    Q(lo[j],lo[i],hi[i],hi[j],color);
                g.ShadeRing(start,lo.Length);
                return hi;
            }
            void Lid(Vector3[] r,Color32 color,bool bottom=false)
            {
                int n=r.Length;
                for(int i=0;i<n/2-1;i++){
                    if(bottom)Q(r[i],r[n-1-i],r[n-2-i],r[i+1],color);
                    else Q(r[i],r[i+1],r[n-2-i],r[n-1-i],color);
                }
            }
            // Small faceted ovals for hair knots, knit pompoms and ears.
            void Oval(Vector3 o,float w,float h,float d,Color32 color)
            {
                var r=Oct(o-Vector3.up*h*.88f,w*.54f,d*.54f);
                Lid(r,color,true);
                r=Join(r,Oct(o,w,d),color);
                r=Join(r,Oct(o+Vector3.up*h*.88f,w*.54f,d*.54f),color);
                Lid(r,color);
            }

            float Sample(float[] keys,int pose) => halfStep?(keys[pose]+keys[(pose+1)&7])*.5f:keys[pose];

            void Leg(int side,int pose)
            {
                float range=k==7?.83f:1;
                float angle=(rest?0:Sample(Pitch,pose))*Deg2Rad;
                var up=new Vector3(0,Cos(angle),-Sin(angle));
                var toe=new Vector3(0,Sin(angle),Cos(angle));
                float step=rest?side*.026f:Sample(FootZ,pose)*range;
                float y=rest?0:Sample(Lift,pose)+Max(.077f*toe.y,-.19f*toe.y);
                var foot=new Vector3(side*(rest?.112f:.085f),y,step);
                var ankle=foot+up*.105f;
                var hip=new Vector3(sway+side*.085f,waist,side*phase*.021f);
                float dy=hip.y-ankle.y,dz=ankle.z-hip.z;
                float span=Sqrt(dy*dy+dz*dz);
                // Two equal links solve to the forward-facing bend of the knee.
                float bend=Sqrt(Max(.0004f,.382f*.382f-span*span*.25f));
                var knee=(hip+ankle)*.5f+new Vector3(0,dz,dy)*(bend/span);
                var r=Hex(ankle-up*.026f,.054f,.062f);
                bool shorts=k==4;
                r=Join(r,Hex(Vector3.Lerp(ankle,knee,.24f),.064f,.069f),shorts?Cream:pants);
                r=Join(r,Hex(knee,.065f,.076f),shorts?skin:pants);
                r=Join(r,Hex(Vector3.Lerp(knee,hip,.29f),.085f,.084f),shorts?skin:pants);
                Join(r,Hex(hip,.102f,.106f),pants);
                // Heel, sole and toe rotate as a rigid unit about the contact edge.
                Vector3[] Shoe(float lift,float w,float front,float back)
                {
                    var s=Hex(foot+up*lift,w,1);
                    for(int i=0;i<s.Length;i++){
                        float z=i<2?front:i==2||i==5?.039f:back;
                        s[i]=foot+up*lift+toe*z+Vector3.right*(s[i].x-foot.x);
                    }
                    return s;
                }
                r=Shoe(0,.061f,.19f,-.077f);
                var sole=k==3||k==7?Ink:Cream;
                Lid(r,sole,true);
                r=Join(r,Shoe(.024f,.062f,.19f,-.077f),sole);
                var leather=C(Shoes[k]);
                r=Join(r,Shoe(.103f,.057f,.07f,-.071f),leather); Lid(r,leather);
                if(k<3||k==4||k==6){
                    var lace=foot+up*.088f+toe*.111f; var ran=Vector3.right*.035f;
                    var along=(up*.69f-toe)*.009f;
                    Q(lace-ran-along,lace+ran-along,lace+ran+along,lace-ran+along,Cream);
                }
            }

            Vector3 Torso(float x,float y,float z)=>new Vector3(
                x+sway*(1-y*.65f),waist+y,z+lean*(y/.52f)+twist*x*8*y);
            void Body()
            {
                Vector3[] Slice(float y,float w,float d)
                {
                    var r=Oct(new Vector3(0,y,0),w,d);
                    for(int i=0;i<8;i++) r[i]=Torso(r[i].x,y,r[i].z);
                    return r;
                }
                var r=Slice(-.063f,.189f,.128f);Lid(r,pants,true);
                r=Join(r,Slice(.036f,.195f,.132f),pants);
                bool coatTail=k==1||k==5||k==3;
                r=Slice(coatTail?-.096f:.008f,coatTail?.213f:.199f,.143f);
                Lid(r,coat,true);
                r=Join(r,Slice(.072f,.187f,.139f),Color32.Lerp(coat,Ink,.17f));
                r=Join(r,Slice(.118f,.179f,.13f),k==6?trim:coat);
                // Softly gathered waist and a fuller chest under the shoulders.
                var fold=Slice(.153f,.184f,.135f);
                fold[0].y+=.028f;fold[4].y-=.017f;
                r=Join(r,fold,Color32.Lerp(coat,Ink,.12f));
                r=Join(r,Slice(.189f,.178f,.13f),coat);
                r=Join(r,Slice(.332f,.199f,.144f),coat);
                r=Join(r,Slice(.442f,.174f,.122f),k==4?trim:coat);
                r=Join(r,Slice(.503f,.075f,.077f),coat);
                Lid(r,coat);
                var neck=Hex(Torso(0,.49f,0),.058f,.059f);
                Join(neck,Hex(head-Vector3.up*.062f,.054f,.056f),skinShade);

                // Layered shirt fronts follow the same twist as the torso rings.
                if(k==0||k==1||k==3||k==7){
                    var a=Torso(-.078f,.47f,.144f);var b=Torso(.078f,.47f,.144f);
                    var v=Torso(0,.228f,.166f);
                    Patch(a,b,v,k==0?Sea:Cream);
                    for(int sign=-1;sign<=1;sign+=2){
                        Patch(Torso(sign*.078f,.47f,.15f),Torso(sign*.116f,.382f,.153f),
                            Torso(0,.203f,.171f),trim);
                    }
                    Stripe(Torso(0,.212f,.159f),Torso(0,.014f,.152f),.007f,trim);
                    for(int i=0;i<2;i++)Rect(Torso(.018f,.088f+i*.078f,.156f),.009f,.009f,Gold);
                    if(k==3){
                        Patch(Torso(-.03f,.477f,.153f),Torso(.03f,.477f,.153f),Torso(0,.417f,.158f),Red);
                        Patch(Torso(0,.44f,.158f),Torso(-.029f,.297f,.171f),Torso(.029f,.297f,.171f),Red);
                        Patch(Torso(0,.233f,.173f),Torso(-.029f,.297f,.171f),Torso(.029f,.297f,.171f),Red);
                    }
                }
                if(k==2||k==5||k==7){
                    var scarf=Slice(.442f,.14f,.161f);
                    scarf=Join(scarf,Slice(.528f,.129f,.122f),trim); Lid(scarf,trim);
                    if(k!=7)Stripe(Torso(.052f,.466f,.179f),Torso(.098f,.234f,.174f),.036f,trim);
                }
                if(k==4){
                    Stripe(Torso(0,.327f,.148f),Torso(0,.474f,.124f),.006f,Ink);
                    var collar=Slice(.47f,.115f,.105f);
                    collar=Join(collar,Slice(.512f,.088f,.091f),trim);Lid(collar,trim);
                }
                if(k==6){
                    Stripe(Torso(-.126f,.318f,.156f),Torso(.126f,.318f,.156f),.017f,k==4?Red:Cream);
                    Rect(Torso(.073f,.392f,.149f),.028f,.021f,k==4?Gold:trim);
                }
                if(k==2||k==5){
                    // A folded scarf follows the torso through the stride.
                    var wool=k==2?C(0xc78243):C(0x6e9b97);
                    var collar=Hex(Torso(0,.484f,.008f),.146f,.13f);
                    collar=Join(collar,Hex(Torso(0,.534f,.014f),.128f,.116f),wool);
                    Lid(collar,wool);
                    Stripe(Torso(.068f,.502f,.123f),Torso(.012f,.351f,.183f),.066f,wool);
                    Stripe(Torso(.012f,.351f,.183f),Torso(.043f,.23f,.189f),.058f,wool);
                }
                if(k==0||k==6){
                    var bag=k==0?Sea:C(0x354da0);
                    var bottom=Hex(Torso(0,.1f,-.184f),.143f,.088f);Lid(bottom,bag,true);
                    var top=Join(bottom,Hex(Torso(0,.397f,-.197f),.158f,.098f),bag);
                    top=Join(top,Hex(Torso(0,.479f,-.187f),.109f,.061f),bag);Lid(top,bag);
                    g.Box(P(Torso(0,.198f,-.289f)),P(new Vector3(.164f,.133f,.039f)),trim);
                    for(int s=-1;s<=1;s+=2){
                        Stripe(Torso(.127f*s,.465f,.136f),Torso(.134f*s,.301f,.155f),.023f,bag);
                        Stripe(Torso(.134f*s,.301f,.155f),Torso(.172f*s,.147f,.126f),.021f,bag);
                        g.Beam(P(Torso(.13f*s,.451f,-.166f)),P(Torso(.13f*s,.49f,.13f)),.041f*width,bag);
                    }
                }else if(k==1||k==5){
                    var strap=k==5?Chestnut:Ink;
                    Stripe(Torso(.124f,.48f,.16f),Torso(-.131f,.053f,.17f),.014f,strap);
                    g.Box(P(Torso(-.1f,.044f,.178f)),P(new Vector3(.205f,.146f,.077f)),strap);
                    Rect(Torso(-.1f,.049f,.221f),.024f,.01f,Gold);
                }
            }

            void Arm(int side)
            {
                float swing=side*phase*(k==7?.6f:1);
                var joint=Torso(side*.186f,.395f,0);
                var elbow=Torso(side*.214f,.135f+.026f*swing*swing,-.051f-.113f*swing);
                var wrist=Torso(side*.219f,-.123f+.067f*Max(0,-swing),.031f-.202f*swing);
                var fingers=wrist+new Vector3(-side*.012f,-.119f,.027f-.034f*swing);
                if(side==1){
                    int frame=rest?Standing:f*2+(halfStep?1:0);
                    grip[k*(WalkFrames+1)+frame]=P(Vector3.Lerp(fingers,wrist,.39f));
                }
                var r=Hex(fingers,.021f,.024f); Lid(r,skinShade,true);
                r=Join(r,Hex(Vector3.Lerp(fingers,wrist,.42f),.034f,.044f),skin);
                r=Join(r,Hex(wrist,.034f,.034f),skin);
                r=Join(r,Hex(Vector3.Lerp(wrist,elbow,.14f),.055f,.058f),k==4?skin:trim);
                r=Join(r,Hex(elbow,.062f,.064f),k==4?skin:coat);
                r=Join(r,Hex(Vector3.Lerp(elbow,joint,.72f),.072f,.081f),coat);
                r=Join(r,Hex(joint,.069f,.083f),coat);
                r=Join(r,Hex(joint+new Vector3(-side*.032f,.051f,0),.047f,.058f),k==4?trim:coat);
                Lid(r,coat);
            }

            Vector3 H(float x,float y,float z)=>head+new Vector3(x,y,z)*headScale;
            Vector3[] Halo(float y,float z,float w,float d)
            {
                return Oct(H(0,y,z),w*headScale*.84f,d*headScale*.93f);
            }
            void Head()
            {
                float breadth=k==3||k==0?1.06f:k==2||k==5?.96f:1;
                g.ResidentHead(P(head),P(new Vector3(breadth,1,1)*headScale),skin,hair,k);
                for(int s=-1;s<=1;s+=2){
                    float x=s*.046f*breadth;
                    Oval(H(x,0,.118f),.015f,.007f,.011f,C(0xc4afa0));
                    Oval(H(x,0,.131f),.0047f,.0048f,.0024f,Ink);
                    Stripe(H(x-.021f*s,.024f,.139f),H(x+.006f*s,.029f,.136f),.0028f,hair);
                    Stripe(H(x+.006f*s,.029f,.136f),H(x+.027f*s,.021f,.126f),.0023f,hair);
                    if(k==1||k==5)Oval(H(.116f*s,-.054f,.002f),.005f,.009f,.005f,Gold);
                }
                if(k==0||k==7)Glasses();
                Haircut();
            }

            void Glasses()
            {
                Color32 frame=k==7?Chestnut:Ink;
                for(int s=-1;s<=1;s+=2){
                    Vector3 Outer(float a,float f)=>H(s*.048f+.042f*Cos(a)*f,.003f+.031f*Sin(a)*f,.146f);
                    for(int i=0;i<8;i++){
                        float a=i*PI*.25f;
                        float b=(i+1)*PI*.25f;
                        Q(Outer(a,1),Outer(b,1),Outer(b,.82f),Outer(a,.82f),frame);
                    }
                    Stripe(H(s*.089f,.012f,.146f),H(s*.114f,.019f,.015f),.006f,frame);
                }
                Rect(H(0,.011f,.146f),.012f,.005f,frame);
            }

            void Haircut()
            {
                bool bob=k==2, cap=k==4, beanie=k==6;
                // The lower edge follows the temples, ears and nape. Raising
                // one front corner makes a side part instead of a helmet edge.
                const int strands=16;
                Vector3[] Scalp(float t){
                    var ring=new Vector3[strands];
                    for(int i=0;i<strands;i++){
                        float a=i*2*PI/strands;
                        float side=Sin(a),front=Cos(a);
                        float edge=Lerp(bob?-.164f:-.097f,k==7?.093f:.069f,
                            SmoothStep(0,1,InverseLerp(bob?.32f:-.74f,.92f,front)));
                        edge+=.018f*side*Max(0,front);
                        float sweep=Max(0,front)*(.5f-.5f*side);
                        float phi=Lerp(Asin(Clamp(edge/.18f,-.79f,.78f)),PI*.5f,t);
                        float radius=Cos(phi)+.12f*(1-t)+.21f*Max(0,-edge/.16f)*(1-t);
                        float volume=bob?.023f*(1-t):0;
                        ring[i]=H((.129f+volume)*side*radius-.007f*t,
                            Lerp(edge,.178f,Sin(t*PI*.5f))+.024f*sweep*Sin(t*PI),
                            (.17f+volume)*front*radius-.008f);
                    }
                    return ring;
                }
                var locks=Scalp(0);
                for(int j=1;j<=4;j++)
                    locks=Join(locks,Scalp(j*.2f),j<3?hair:hairLight);
                for(int i=0;i<strands;i++)T(locks[i],locks[(i+1)%strands],H(-.007f,.178f,-.008f),hairLight);
                if(beanie||cap){
                    var band=Halo(.069f,-.009f,.174f,.184f);
                    band=Join(band,Halo(.108f,-.009f,.176f,.186f),cap?Ink:Red);
                    band=Join(band,Halo(.174f,-.009f,.148f,.165f),cap?Red:trim);
                    band=Join(band,Halo(.213f,-.007f,.071f,.078f),cap?Red:trim);
                    Lid(band,cap?Red:trim);
                    if(cap){
                        var brim=Hex(H(0,.081f,.16f),.081f,.052f);
                        Lid(brim,Ink,true);
                        brim=Join(brim,Hex(H(0,.092f,.16f),.081f,.052f),Ink);Lid(brim,Ink);
                        Rect(H(0,.127f,.177f),.019f,.014f,Cream);
                    }else Oval(H(0,.24f,-.008f),.028f,.026f,.028f,Cream);
                    return;
                }
                if(k==1||k==5){
                    float y=k==1?.198f:.097f;
                    float z=k==1?-.075f:-.161f;
                    Oval(H(0,y,z),.063f,.059f,.061f,hair);
                    if(k==5){
                        var tip=Hex(H(.023f,-.236f,-.209f),.047f,.042f);
                        var mid=Join(tip,Hex(H(0,-.07f,-.24f),.053f,.047f),hair);
                        Join(mid,Hex(H(0,.083f,-.16f),.048f,.039f),hair);
                    }
                    var band=Halo(.086f,-.017f,.163f,.178f);
                    Join(band,Halo(.115f,-.017f,.164f,.178f),k==1?Gold:trim);
                    return;
                }
            }
        }
    }
}
