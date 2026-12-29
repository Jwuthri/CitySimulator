using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        internal static void AstraLavirotte(Geo g,MapFeature f,int lod)
            => new RappSculpture(g,f,lod).Build();

        // 29 avenue Rapp. Coordinates are measured from the left jamb of the
        // street elevation. Positive depth projects into the street.
        sealed class RappSculpture
        {
            readonly Geo g;
            readonly MapFeature f;
            readonly Vector3 origin,side,front;
            readonly float yaw;
            readonly bool fine,near;
            readonly Color32
                chalk=C(0xf7eedc), ash=C(0xc8bbaa), buff=C(0xe2c89d),
                honey=C(0xc6a472), sand=C(0xe5d1af), clay=C(0xb47c58),
                cocoa=C(0x775342), earth=C(0x98735b), umber=C(0x5f4940),
                jade=C(0x5c9281), moss=C(0x7e9870), reed=C(0xc2bc82),
                patina=C(0x436b61), iron=C(0x29332f), gold=C(0xd6ae65),
                slate=C(0x485363), zinc=C(0x8391a0), lead=C(0x36414e),
                voids=C(0x20232a), oak=C(0x743d25), walnut=C(0x49291e);
            readonly float[] bay={1.76f,5.18f,8.52f,11.93f};
            readonly int[] ware={0xb48e74,0xbb9f87,0xb79678,0xac866b,0xb19b88,0xc29c79,0xa48672};
            static readonly int[] directions={-1,1};
            public RappSculpture(Geo geo,MapFeature feature,int lod)
            {
                g=geo; f=feature; fine=lod==0; near=lod<2;
                PhotoFacade.Facing(f,11,out var mid,out front);
                side=Vector3.Cross(front,Vector3.up);
                origin=At(mid,0)-side*7.01f;
                yaw=Atan2(-side.z,side.x)*Rad2Deg;
            }
            Vector3 P(float x,float y,float z)=>origin+side*x+Vector3.up*y+front*z;
            Vector3 P(Vector3 a)=>P(a.x,a.y,a.z);
            static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
            static Color32 Shade(Color32 c,float k)=>new Color32((byte)Min(255,c.r*k),(byte)Min(255,c.g*k),(byte)Min(255,c.b*k),c.a);
            void B(float x,float y,float z,float w,float h,float d,Color32 c)
                =>g.Box(P(x,y,z),new Vector3(w,h,Abs(d)),c,yaw);
            void Face(float l,float b,float r,float t,float z,Color32 c)
                =>g.Quad(P(l,b,z),P(l,t,z),P(r,t,z),P(r,b,z),c);
            void Rod(Vector3 a,Vector3 b,float w,Color32 c)=>g.Beam(P(a),P(b),w,c);
            void Line(float x,float y,float u,float v,float z,float w,Color32 c)
                =>Rod(V(x,y,z),V(u,v,z),w,c);

            // A continuous, tapered arris follows the spline. The ridge and
            // flanks give the moulding its own highlight even in open shade.
            void Vine(float z,Color32 c,float w,float end,float x,float y,float a,float b,float d,float e,float u,float v,int n=8)
            {
                n=fine?n:near?Max(4,n*2/3):3;
                Vector3 l=default,h=default,r=default;
                for(int j=0;j<=n;j++){
                    float t=(float)j/n,s=1-t,k=s*s*s,m=3*t*s*s,o=3*t*t*s,q=t*t*t;
                    float xx=k*x+m*a+o*d+q*u,yy=k*y+m*b+o*e+q*v;
                    float tx=s*s*(a-x)+2*s*t*(d-a)+t*t*(u-d);
                    float ty=s*s*(b-y)+2*s*t*(e-b)+t*t*(v-e);
                    float rad=.5f*Lerp(w,end,t),ratio=rad/Max(.0001f,Sqrt(tx*tx+ty*ty));
                    var nl=P(xx-ty*ratio,yy+tx*ratio,z);
                    var nh=P(xx,yy,z+rad*1.25f);
                    var nr=P(xx+ty*ratio,yy-tx*ratio,z);
                    if(j>0){
                        g.Quad(l,nl,nh,h,c);
                        g.Quad(h,nh,nr,r,c);
                    }
                    l=nl;h=nh;r=nr;
                }
            }
            void Scroll(float x,float y,float z,float k,float sy,Color32 c,float w)
            {
                Vine(z,c,w,w*.71f,x,y,x+k*.95f,y+sy*.05f,x+k*1.29f,y+sy*.94f,x+k*.63f,y+sy);
                Vine(z,c,w*.71f,w*.54f,x+k*.63f,y+sy,x+k*.13f,y+sy*1.08f,x+k*.18f,y+sy*.45f,x+k*.48f,y+sy*.45f);
                Vine(z,c,w*.54f,w*.14f,x+k*.48f,y+sy*.45f,x+k*.75f,y+sy*.38f,x+k*.78f,y+sy*.75f,x+k*.53f,y+sy*.73f,5);
            }
            // A small, faceted relief with a rolled edge.
            void Jewel(float x,float y,float z,float w,float h,float d,Color32 c,int n=8,float tilt=0)
            {
                var center=P(x,y,z+d);
                Vector3 a=default,b=default;
                for(int i=0;i<=n;i++){
                    float t=i*2*PI/n,dy=h*Sin(t),dx=w*Cos(t)+tilt*dy;
                    var u=P(x+dx,y+dy,z);var v=P(x+dx*.72f,y+dy*.72f,z+d*.7f);
                    if(i!=0){g.Quad(a,b,v,u,c);g.Tri(center,v,b,c);}
                    a=u;b=v;
                }
            }
            // Extrados, intrados, voussoirs and front face of an elliptical arch.
            void Arch(float x,float spring,float z,float a,float b,float rim,float depth,
                      Color32 c,bool round=false,bool tiles=false,int n=20)
            {
                n=near?n:Max(8,n/2);
                var back=front*depth;
                Vector3 l=default,r=default;
                for(int i=0;i<=n;i++){
                    float t=i*(round?2:1)*PI/n;
                    var u=P(x+a*Cos(t),spring+b*Sin(t),z);
                    var v=P(x+(a+rim)*Cos(t),spring+(b+rim)*Sin(t),z);
                    if(i>0){
                        var tint=tiles?Shade(c,(i%2==0?.91f:1.06f)):c;
                        g.Quad(l,u,v,r,tint);
                        g.Quad(l,l-back,u-back,u,Shade(c,.76f));
                        g.Quad(r,v,v-back,r-back,c);
                        g.Quad(l-back,r-back,v-back,u-back,c);
                    }
                    l=u;r=v;
                }
            }
            void Turn(float x,float y,float z,float height,float radius,Color32 c,bool large=false)
            {
                int n=fine?8:5;
                float[] levels={0,.08f,.12f,.26f,.52f,.74f,.86f,.92f,1};
                float[] profile=large?new[]{1.12f,1.18f,1f,.74f,.82f,.72f,.64f,1.12f,1.24f}:
                    new[]{.84f,1f,.62f,.49f,1f,.74f,.42f,.92f,.91f};
                for(int j=1;j<levels.Length;j++){
                    Vector3 l=default,r=default;
                    for(int i=0;i<=n;i++){
                        float t=2*PI*i/n;
                        var delta=(Cos(t)*side+Sin(t)*front)*radius;
                        var u=P(x,y+height*levels[j-1],z)+delta*profile[j-1];
                        var v=P(x,y+height*levels[j],z)+delta*profile[j];
                        if(i>0)g.Quad(l,u,v,r,large&&(j<4||j>6)?moss:c);
                        l=u;r=v;
                    }
                }
            }

            void Mask(float x,float y,float z,float s,Color32 c)
            {
                Jewel(x,y,z,.225f*s,.32f*s,.2f*s,c,10);
                Jewel(x,y-.035f*s,z+.172f*s,.053f*s,.115f*s,.11f*s,c,5);
                Jewel(x,y-.166f*s,z+.159f*s,.076f*s,.023f*s,.04f*s,earth,6);
                foreach(int j in directions){
                    Jewel(x+j*.098f*s,y+.043f*s,z+.159f*s,.052f*s,.026f*s,.028f*s,umber,6);
                    Vine(z+.16f*s,c,.088f*s,.02f*s,x,y+.099f*s,x+.19f*s*j,y+.25f*s,
                         x+.27f*s*j,y+.058f*s,x+.29f*s*j,y-.26f*s);
                    Scroll(x,y+.29f*s,z+.06f*s,j*.39f*s,-.57f*s,c,.13f*s);
                }
            }
            // Exposed ashlar and the mottled ceramic courses. Every opening
            // is cut out row by row, leaving the glass behind the tile plane.
            void Courses(float l,float r,float b,float t,float z,int rows,float pitch,Color32 c,
                         float sill,float head,float w,float[] centers,bool enamel=false)
            {
                Face(l,b,r,t,z-.24f,Shade(c,.56f));
                for(int j=0;j<rows;j++){
                    float y=Lerp(b,t,(float)j/rows),v=Lerp(b,t,(j+1f)/rows);
                    for(int i=0;;i++){
                        float a=l+(i-(j%2)*.5f)*pitch;
                        if(a>=r)break;
                        float u=Min(r,a+pitch);a=Max(l,a);
                        int seed=(int)(Hash((uint)(i+53*j+92*b))%49);
                        var tint=enamel?C(ware[seed%7]):Shade(c,.96f+seed*.0017f);
                        void Fill(float x0,float y0,float x1,float y1){
                            if(x1-x0<.025f||y1-y0<.025f)return;
                            Face(x0,y0,x1,y1,z-.025f,Shade(tint,.75f));
                            Face(x0+.009f,y0+.01f,x1-.009f,y1-.009f,z,tint);
                        }
                        if(y>=head||v<=sill){Fill(a,y,u,v);continue;}
                        if(y<sill)Fill(a,y,u,sill);
                        if(v>head)Fill(a,head,u,v);
                        float p=a;
                        foreach(float x in centers){
                            if(x+w*.5f<=a||x-w*.5f>=u)continue;
                            Fill(p,Max(sill,y),x-w*.5f,Min(head,v));
                            p=Max(p,x+w*.5f);
                        }
                        Fill(p,Max(sill,y),u,Min(head,v));
                    }
                }
            }
            void French(float x,float b,float t,float z,float w,int drape=0,bool arched=false)
            {
                float h=t-b,mid=(t+b)*.5f;
                var glass=C(0x283841,143);
                B(x,mid,z-.18f,w+.06f,h+.06f,.12f,voids);
                Patch(g,P(x-w*.5f,b,z-.105f),P(x-w*.5f,t,z-.105f),
                    P(x+w*.5f,t,z-.105f),P(x+w*.5f,b,z-.105f),Surface(0x283945,drape==2?24:25));
                foreach(int s in directions){
                    B(x+s*w*.5f,mid,z-.07f,.11f,h+.08f,.25f,ash);
                    B(x+s*(w*.5f-.08f),mid,z-.048f,.07f,h,.085f,chalk);
                    if(drape>0){
                        float span=w*(drape==2?.43f:drape==3?.26f:.145f);
                        float u=x+s*(w*.5f-.09f-span*.5f);
                        for(int k=0;k<5;k++){
                            float a=u-span*.5f+k*span/5;
                            Face(a,b,a+span/5,t-.54f,z-.083f,Shade(drape==2?C(0x893d32):sand,k%2==0?.82f:1f));
                        }
                    }
                }
                B(x,mid,z-.014f,.081f,h,.082f,chalk);
                B(x,t-.54f,z-.024f,w,.074f,.074f,chalk);
                B(x,b,z+.015f,w+.24f,.124f,.29f,chalk);
                B(x,t,z-.043f,w+.17f,.10f,.28f,ash);
                if(arched){
                    Jewel(x,t-.06f,z-.09f,w*.484f,.36f,.035f,glass,18);
                    Arch(x,t-.06f,z+.05f,w*.484f,.36f,.106f,.22f,ash);
                }
            }
            void Flowers(float x,float y,float z,float w,int seed)
            {
                B(x,y,z,w,.18f,.245f,patina);
                B(x,y+.075f,z,w+.05f,.055f,.29f,iron);
                if(!near)return;
                for(int k=0;k<9;k++){
                    uint r=Hash((uint)(k+38*seed));
                    float a=x+w*(k-4)/9f,b=y+.12f+(r%17)*.013f;
                    Jewel(a,b-.08f,z+.06f,.12f,.15f,.118f,(r&1)==0?C(0x476638):C(0x638240),5,(k%3-1)*.45f);
                    if(k%4!=0)Jewel(a,b+.07f,z+.099f,.079f,.072f,.111f,k%3==1?C(0xff7992):C(0xd61f40),6);
                }
            }
            void Gate()
            {
                float x=8.52f;
                B(x,2.13f,-.049f,2.48f,4.26f,.124f,walnut);
                B(x,.063f,.078f,2.51f,.126f,.62f,ash);
                B(x,1.52f,.012f,.085f,3.02f,.086f,oak);
                Arch(x,3.74f,.23f,1.225f,.62f,.21f,.32f,sand);
                Jewel(x,3.73f,.008f,1.2f,.59f,.038f,walnut,20);
                foreach(int j in directions){
                    float a=x+j*.572f;
                    Jewel(a,3.52f,.066f,.461f,.479f,.033f,voids,18,j*.185f);
                    Jewel(x+j*.293f,2.031f,.062f,.26f,.852f,.047f,voids,14);
                    Jewel(x+j*.83f,2.095f,.054f,.241f,.85f,.044f,voids,14,j*.073f);
                    Jewel(a,.625f,.031f,.408f,.48f,.065f,oak,12);
                    Jewel(a,.625f,.092f,.303f,.37f,.032f,walnut);
                    Vine(.087f,oak,.095f,.21f,x,3.03f,x+j*.33f,3.97f,x+j*.97f,4.37f,x+j*1.09f,3.55f);
                    Vine(.093f,oak,.15f,.105f,x+j*1.09f,3.6f,x+j*1.22f,2.81f,x+j*.099f,2.91f,x,3.03f);
                    Vine(.098f,oak,.21f,.154f,x+j*.47f,.18f,x+j*.61f,1.8f,x+j*.256f,2.94f,x+j*1.16f,3.15f);
                    if(near)for(int k=0;k<4;k++){
                        float u=x+j*(.06f+.114f*k);
                        Vine(.112f,iron,.034f,.037f,x+j*.17f,1.15f,u,2.15f,u,2.79f,x+j*(.15f+k*.255f),3.67f);
                    }
                    Jewel(x+j*.097f,1.28f,.135f,.061f,.09f,.078f,gold,7);
                    // Long whiplash mouldings, with pendant figures on the hood.
                    float pier=x+j*1.23f;
                    B(pier,2.112f,.035f,.18f,4.22f,.36f,honey);
                    Vine(.205f,sand,.26f,.35f,pier,.38f,pier+j*.21f,1.68f,pier+j*1.38f,4.19f,pier,5.58f,15);
                    Vine(.23f,buff,.14f,.08f,pier,.46f,pier+j*.41f,2.3f,pier-j*.53f,4.39f,x,4.56f,14);
                    Scroll(pier,.15f,.25f,j*.69f,1.24f,sand,.19f);
                    Scroll(pier,4.39f,.264f,-j*.61f,.69f,buff,.148f);
                    Scroll(pier,3.08f,.28f,j*.45f,.93f,buff,.12f);
                    Vine(.25f,sand,.195f,.035f,pier+j*.42f,4.08f,pier+j*.44f,5.15f,x+j*.73f,5.07f,x,4.72f);
                    Jewel(pier+j*.16f,5.37f,.23f,.19f,.49f,.25f,buff,9,j*.23f);
                    Jewel(pier+j*.245f,5.91f,.25f,.153f,.206f,.182f,sand);
                    Vine(.346f,sand,.118f,.06f,pier+j*.17f,5.7f,pier-j*.19f,5.58f,pier+j*.1f,5.04f,pier-j*.36f,4.81f);
                }
                Mask(x,4.61f,.36f,1.19f,sand);
                B(6.035f,3.9f,.076f,.235f,.155f,.084f,lead);
                if(fine){
                    for(int k=0;k<2;k++){
                        float u=5.99f+k*.09f;
                        Arch(u,3.926f,.135f,.025f,.024f,.012f,.018f,chalk,k==1,false,10);
                        Line(u+.024f,3.926f,u-.019f,3.852f,.134f,.014f,chalk);
                    }
                    Line(5.97f,3.85f,6.02f,3.85f,.134f,.012f,chalk);
                }
            }

            void Base()
            {
                Courses(0,14.02f,0,4.88f,0,9,1.37f,buff,2.16f,4.18f,1.52f,new[]{.98f,2.66f,bay[1],bay[2],bay[3]});
                Courses(0,14.02f,4.88f,8.97f,0,8,1.65f,sand,5.76f,8.03f,1.76f,bay);
                // The entrance interrupts the plinth.
                foreach(int j in directions){
                    float u=j<0?3.5f:11.98f,w=j<0?7:4.02f;
                    B(u,1.17f,.07f,w,.21f,.27f,chalk);
                    B(u,2.15f,.06f,w,.115f,.26f,honey);
                    B(u,4.92f,.069f,w,.123f,.29f,honey);
                    B(u,.57f,.064f,w,.94f,.17f,ash);
                }
                French(.98f,2.16f,4.18f,0,1.52f);
                French(2.66f,2.16f,4.18f,0,1.52f);
                French(5.18f,2.16f,4.18f,0,1.52f);
                French(11.93f,1.36f,4.18f,.154f,1.52f,3);
                foreach(int j in directions){
                    Line(11.93f,2.39f,11.93f+j*.68f,2.01f,.245f,.084f,chalk);
                    Line(11.93f,2.39f,11.93f+j*.68f,2.78f,.245f,.084f,chalk);
                }
                for(int i=0;i<4;i++){
                    float x=bay[i];
                    if(i!=2){
                        B(x,.63f,.18f,1.54f,.49f,.081f,voids);
                        for(int j=-4;j<=4;j++)B(x+j*.16f,.63f,.24f,.041f,.51f,.045f,iron);
                        B(x,4.53f,.045f,i==0?3.32f:2.46f,.66f,.13f,patina);
                        foreach(int j in directions)Scroll(x,4.78f,.133f,j*(i==0?1.62f:1.12f),-.471f,moss,.138f);
                    }
                    French(x,5.76f,8.03f,0,1.76f,i%2,true);
                    Arch(x,6.79f,.63f,1.416f,1.71f,.215f,.67f,buff);
                    Arch(x,6.79f,.668f,1.56f,1.864f,.074f,.72f,sand);
                    foreach(int j in directions){
                        Scroll(x+j*1.49f,7.09f,.35f,-j*.48f,-.75f,buff,.169f);
                        Vine(.31f,sand,.32f,.055f,x+j*1.47f,7.02f,x+j*1.3f,7.46f,x+j*1.19f,7.5f,x+j*1.11f,7.88f);
                        Scroll(x,5.14f,.335f,j*.87f,.72f,patina,.129f);
                    }
                    Jewel(x,5.355f,.115f,.35f,.57f,.38f,moss);
                    Vine(.428f,reed,.21f,.023f,x,5.68f,x+.17f,5.39f,x,4.96f,x,4.61f);
                    Flowers(x,5.971f,.413f,1.36f,i);
                    Mask(x,8.567f,.67f,.66f,buff);
                }
                Gate();
                B(7,8.698f,.41f,14.08f,.231f,1.16f,ash);
                B(7,8.862f,.43f,14.14f,.137f,1.23f,chalk);
                B(7,9.015f,.876f,14.13f,.205f,.319f,chalk);
                B(7,9.821f,.879f,14.08f,.151f,.342f,chalk);
                for(int i=0;i<=4;i++){
                    float x=.22f+i*3.39f;
                    B(x,9.47f,.88f,.412f,1.02f,.417f,sand);
                    Jewel(x,9.987f,.87f,.212f,.175f,.213f,buff);
                    if(i<4)for(int k=0;k<10;k++)Turn(x+.35f+k*.30f,9.097f,.88f,.665f,.104f,buff);
                }
            }
            void Balcony(float x,float y,float w,float dist,int count,bool planted)
            {
                float z=dist-.075f;
                B(x,y-.104f,dist*.5f,w+.18f,.23f,dist,chalk);
                B(x,y-.257f,dist*.466f,w,.132f,dist*.936f,umber);
                for(int k=0;k<=2;k++){
                    float b=y+(k==0?.035f:k==1?.8f:.968f);
                    B(x,b,z,w,.052f,.064f,iron);
                    foreach(int j in directions)B(x+j*w*.5f,b,z*.5f,.052f,.053f,z,iron);
                }
                for(int i=0;i<=count;i++){
                    float a=x+w*(i/(float)count-.5f);
                    B(a,y+.5f,z,.046f,1.04f,.045f,iron);
                    if(i<count&&near){
                        float u=a+.5f*w/count;
                        foreach(int j in directions){
                            Scroll(u,y+.068f,z,j*.49f*w/count,.666f,iron,.048f);
                            Vine(z,iron,.036f,.026f,u,y+.066f,u+j*.201f,y+.5f,u-j*.17f,y+.67f,u+j*.19f,y+.939f);
                        }
                    }
                    if(planted&&i<count&&i%2==0)Flowers(a+w*.55f/count,y+.781f,z+.025f,w*.79f/count,i+2);
                }
            }
            void Gallery()
            {
                Courses(0,14.02f,8.96f,12.56f,0,9,.94f,earth,9.05f,11.76f,1.51f,bay,true);
                for(int i=0;i<4;i++)French(bay[i],9.05f,11.76f,0,1.51f,i==0?2:3);
                Courses(0,14.02f,12.56f,16.65f,0,10,.858f,earth,12.67f,15.37f,1.5f,new[]{1.76f,5.18f,6.85f,8.52f},true);
                French(1.76f,12.66f,15.37f,0,1.5f,1,true);
                for(int i=-1;i<=1;i++)French(6.85f+i*1.67f,12.67f,15.37f,0,1.5f,0,true);
                Balcony(1.76f,12.67f,2.19f,.74f,2,true);
                Balcony(6.85f,12.67f,4.99f,1.029f,5,true);
                Arch(6.85f,14.38f,.884f,3.78f,1.71f,.342f,.929f,earth,false,true,32);
                Arch(6.85f,14.38f,.916f,3.82f,1.75f,.074f,.12f,buff,false,false,32);
                Arch(6.85f,14.38f,.932f,4.087f,2.017f,.084f,.12f,clay,false,false,32);
                float oval=11.93f;
                Jewel(oval,14.155f,.035f,.779f,1.329f,.087f,voids,32);
                Arch(oval,14.155f,.244f,.71f,1.282f,.105f,.25f,chalk,true,false,32);
                Arch(oval,14.155f,.313f,.815f,1.387f,.221f,.34f,earth,true,true,32);
                B(oval,14.155f,.19f,.093f,2.58f,.087f,chalk);
                B(oval,14.875f,.182f,1.2f,.057f,.068f,chalk);
                B(oval,12.705f,.38f,2.48f,.329f,.88f,earth);
                foreach(int j in directions){
                    Scroll(oval,12.757f,.815f,j*1.059f,.861f,clay,.236f);
                    Mask(oval+j*.962f,13.226f,.71f,.812f,earth);
                    Scroll(oval+j*1.051f,12.661f,.54f,-j*.56f,-.71f,earth,.241f);
                    Scroll(6.85f+j*3.92f,14.41f,.861f,j*.55f,.69f,clay,.168f);
                    Scroll(6.85f+j*.067f,12.462f,.816f,j*.63f,-.638f,earth,.204f);
                    Scroll(6.85f+j*2.366f,12.462f,.56f,-j*.39f,-.51f,earth,.139f);
                }
                Mask(6.85f,16.417f,.952f,.85f,clay);
                Courses(0,14.02f,16.65f,20.12f,0,9,.846f,earth,16.84f,19.288f,1.53f,bay,true);
                for(int i=0;i<4;i++)French(bay[i],16.84f,19.288f,0,1.53f,i==0?3:1,true);
                B(7.05f,16.555f,.423f,13.37f,.339f,1.02f,umber);
                B(7.05f,16.769f,.447f,13.47f,.102f,1.061f,earth);
                B(7.05f,17.444f,.819f,13.33f,.094f,.239f,earth);
                float[] cols={3.031f,4.006f,6.346f,7.35f,9.69f,10.74f,13.12f};
                for(int i=0;i<cols.Length;i++){
                    float x=cols[i];
                    Turn(x,16.774f,.808f,2.438f,.184f,jade,true);
                    Jewel(x,17.194f,.955f,.134f,.412f,.105f,jade);
                    if(i==6)break;
                    float w=cols[i+1]-x,a=w*.5f;
                    Arch(x+a,19.16f,.984f,a-.096f,i%2==0?.486f:.712f,.193f,.784f,clay,false,true,14);
                    Arch(x+a,19.16f,1.016f,a-.124f,i%2==0?.458f:.684f,.072f,.064f,buff,false,false,14);
                    Mask(x+a,i%2==0?19.799f:20.029f,1.031f,.526f,earth);
                }
                for(int i=0;i<22;i++){
                    float a=.708f+i*.589f;
                    B(a,17.087f,.85f,.072f,.635f,.124f,patina);
                    if(near)foreach(int j in directions)Scroll(a+.279f,16.855f,.862f,j*.292f,.468f,moss,.084f);
                }
                B(7.01f,20.105f,.412f,13.81f,.233f,1.246f,umber);
                B(7.01f,20.249f,.421f,13.96f,.095f,1.292f,earth);
            }

            void Pitch(float l,float r,float b,float t,float z0,float z1,float back)
            {
                var a=P(l,b,z0);var u=P(l,t,z1);var v=P(r,t,z1);var e=P(r,b,z0);
                g.Quad(a,u,v,e,lead);
                g.Quad(u,P(l,t,back),P(r,t,back),v,Surface(0x738194,Zinc));
                g.Quad(P(r,b,back),P(r,t,back),P(l,t,back),P(l,b,back),sand);
                g.Quad(P(l,b,back),P(l,t,back),u,a,sand);
                g.Quad(e,v,P(r,t,back),P(r,b,back),sand);
                B((l+r)*.5f,t,z1,r-l+.115f,.12f,.231f,ash);
                int n=RoundToInt((t-b)*6);
                for(int j=0;j<n;j++){
                    float y=Lerp(b,t,j/(float)n),z=Lerp(z0,z1,j/(float)n);
                    float top=y+(t-b)*.923f/n,tip=z+(z1-z0)*.923f/n;
                    float step=fine?.365f:1.18f;
                    for(float x=l-(j%2)*step*.5f;x<r;x+=step){
                        float i=Max(x,l)+.008f,k=Min(x+step,r)-.008f;
                        if(k<=i)continue;
                        var c=Shade(slate,.89f+.036f*(Hash((uint)(x*271+120+j))%8));
                        g.Quad(P(i,y,z+.043f),P(i,top,tip+.012f),P(k,top,tip+.012f),P(k,y,z+.043f),c);
                    }
                }
            }
            void Roof()
            {
                Pitch(0,14.02f,20.219f,22.861f,.535f,-.513f,-8.927f);
                Pitch(7.67f,13.968f,22.857f,25.832f,-.479f,-1.874f,-8.68f);
                Pitch(1.24f,5.379f,23.947f,24.738f,-2.241f,-2.757f,-7.52f);
                B(3.31f,23.419f,-4.89f,4.102f,1.164f,5.18f,sand);
                French(3.334f,22.947f,23.961f,-2.093f,1.86f,0,true);
                B(11.424f,23.926f,-1.057f,1.256f,2.141f,1.356f,buff);
                Jewel(11.424f,24.285f,-.365f,.392f,.378f,.067f,lead,16);
                Face(11.032f,23.211f,11.816f,24.29f,-.281f,zinc);
                Arch(11.424f,24.285f,-.219f,.394f,.373f,.083f,.21f,sand);
                B(11.424f,23.186f,-.33f,1.013f,.121f,.423f,ash);
                g.Tri(P(10.797f,24.98f,-.375f),P(11.424f,25.362f,-.375f),P(12.051f,24.98f,-.375f),buff);
                foreach(int j in directions){
                    Line(11.424f,25.362f,11.424f+j*.747f,24.929f,-.291f,.146f,ash);
                    Line(11.424f,25.443f,11.424f+j*.768f,25.006f,-.297f,.073f,lead);
                }
                Balcony(3.97f,22.934f,6.928f,-.743f,7,false);
                for(int i=0;i<4;i++){
                    float x=2.019f+3.263f*i;
                    B(x,21.504f,-.155f,1.913f,2.482f,1.459f,cocoa);
                    French(x,20.367f,22.455f,.62f,1.451f,3);
                    Balcony(x,20.349f,2.228f,1.102f,2,i%2==1);
                    if(near)for(int k=0;k<20;k++)B(x,20.502f+k*.093f,.699f,1.328f,.068f,.046f,chalk);
                    B(x,22.523f,.303f,2.245f,.184f,.794f,earth);
                    foreach(int j in directions){
                        float a=x+j*.98f;
                        B(a,21.474f,.54f,.227f,2.293f,.354f,clay);
                        Scroll(x,23.173f,.72f,j*1.23f,-.777f,moss,.169f);
                        Vine(.81f,reed,.098f,.054f,x,23.264f,x+j*.289f,22.743f,a,22.568f,a+j*.119f,22.906f);
                        Turn(a,20.303f,1.037f,1.119f,.119f,patina,true);
                        Jewel(a,22.886f,.712f,.097f,.181f,.149f,reed);
                    }
                    Jewel(x,23.008f,.634f,.277f,.701f,.276f,moss);
                    Jewel(x,23.548f,.687f,.188f,.285f,.193f,reed);
                    Mask(x,23.246f,.946f,.858f,reed);
                    Vine(.942f,patina,.211f,.025f,x,23.134f,x-.074f,22.857f,x,22.54f,x,22.394f);
                }
                for(int i=0;i<3;i++){
                    float x=i==0?.564f:i==1?6.692f:12.975f;
                    float y=i==2?25.701f:24.28f;
                    B(x,(y+22.72f)*.5f,-6.361f,.727f,y-22.72f,2.04f,sand);
                    B(x,y,-6.361f,.904f,.171f,2.217f,ash);
                    for(int j=0;j<4;j++)g.Cylinder(P(x,y,-7.109f+j*.48f),.116f,.48f,clay,8,.104f);
                }
            }
            void Shell()
            {
                const float top=22.798f;
                g.SurveyCap(f,top,Surface(0x677484,Zinc),false);
                var p=f.points;
                for(int i=0;i<p.Length;i++){
                    if(i==11)continue;
                    var a=p[(i+1)%p.Length];var b=p[i];
                    var u=At(a,top);var v=At(b,top);
                    bool party=i==10||i==12||i==0;
                    if(party)g.Quad(a,u,v,b,ash);
                    else Patch(g,a,u,v,b,Surface(0xe2cfab,Paris));
                    var off=Right((b-a).normalized)*.104f;
                    g.Quad(u+off,u,v,v+off,zinc);
                    g.Quad(u+off-Vector3.up*.194f,u+off,v+off,v+off-Vector3.up*.194f,ash);
                    if(!party&&near)for(int j=1;j<=2;j++){
                        var shift=Vector3.up*(j==1?8.813f:16.68f)+off;
                        g.Beam(a+shift,b+shift,.181f,sand);
                    }
                }
                // Hipped zinc ridge follows the turn of the rear wing.
                var h1=P(.292f,24.627f,-16.148f);var h2=P(6.659f,24.627f,-21.611f);
                var roof=Surface(0x738292,Zinc);
                int[] edge={13,0,1,2,3,4,5};
                for(int j=0;j<edge.Length;j++){
                    var a=At(p[edge[j]],top);var b=At(p[edge[(j+1)%edge.Length]],top);
                    var h=j==1||j==2||j==3?h2:h1;
                    g.Tri(b,h,a,roof);
                    if(j==0)g.Tri(b,h2,h1,roof);
                    if(j==3)g.Tri(b,h1,h2,roof);
                    g.Beam(a,h,.094f,zinc);
                }
                g.Beam(h1,h2,.18f,zinc);
                for(int j=0;j<3;j++){
                    var a=Vector3.Lerp(h1,h2,.13f+.35f*j);
                    g.Box(a,.91f*Vector3.right+Vector3.up*1.732f+Vector3.forward*.76f,sand,yaw);
                    g.Box(a+Vector3.up*.852f,new Vector3(1.071f,.12f,.914f),ash,yaw);
                    foreach(int i in directions)g.Cylinder(a+Vector3.up*.91f+side*(i*.241f),.12f,.431f,clay);
                }
            }
            public void Build()
            {
                Shell();
                Base();
                Gallery();
                Roof();
                foreach(int j in directions){
                    float x=j<0?.078f:13.94f;
                    g.Cylinder(P(x,.01f,.121f),.076f,20.181f,zinc);
                    for(int i=0;i<7;i++)g.Cylinder(P(x,.437f+i*2.95f,.121f),.09f,.068f,lead);
                }
            }
        }
    }
}
