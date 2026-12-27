using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        void Slab(float x,float y,float z,float w,float h,float d,float radius,Color32 color)
        {
            g.origin=new Vector3(x,0,0);
            g.CappedBox(y,z,w,h,d,radius,Min(.022f,h*.3f),color);
            g.origin=Vector3.zero;
        }
        void Shade(float x,float z,float w,float d)
        {
            Slab(x,0,z,w,.006f,d,.09f,C(0x85543e));
            Slab(x,.006f,z,w*.89f,.005f,d*.85f,.077f,C(0x6b412d));
        }
        void Table(float x,float z,float w,float d,float y,Color32 wood)
        {
            Shade(x,z,w*.97f,d);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                var foot=new Vector3(x+i*(w*.5f-.067f),.009f,z+j*(d*.5f-.054f));
                g.Beam(foot,new Vector3(x+i*(w*.5f-.135f),y-.036f,z+j*(d*.5f-.104f)),.047f,Walnut);
                g.Box(foot.x,.037f,foot.z,.054f,.061f,.054f,Gold);
            }
            Slab(x,y-.105f,z,w*.973f,.049f,d*.942f,.032f,Walnut);
            Slab(x,y-.062f,z,w,.062f,d,.047f,wood);
        }

        void WorkSeat(float x,float z,Color32 cloth)
        {
            Shade(x,z,.613f,.631f);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                g.Beam(new Vector3(x+i*.245f,.012f,z+j*.234f),
                    new Vector3(x+i*.185f,.416f,z+j*.174f),.043f,Walnut);
            Slab(x,.345f,z+.038f,.53f,.054f,.503f,.046f,Walnut);
            Slab(x,.397f,z+.038f,.549f,.055f,.514f,.062f,cloth);
            for(int i=-1;i<=1;i+=2)g.Beam(new Vector3(x+i*.203f,.379f,z-.167f),
                new Vector3(x+i*.203f,.949f,z-.25f),.034f,Walnut);
            Slab(x,.668f,z-.225f,.578f,.299f,.107f,.039f,cloth);
            Slab(x,.895f,z-.23f,.58f,.048f,.117f,.042f,Color32.Lerp(cloth,White,.24f));
        }

        void Bookcase(float x,float z,bool crafts)
        {
            Shade(x,z,1.218f,.519f);
            g.Box(x,1.014f,z-.214f,1.287f,1.965f,.061f,Walnut);
            for(int i=-1;i<=1;i+=2)g.Box(x+i*.599f,1.014f,z,.07f,2.007f,.498f,Oak);
            for(int i=0;i<=5;i++){
                float y=.08f+i*.38f;
                g.Box(x,y,z,1.286f,.046f,.514f,Maple);
                if(i==5)break;
                for(int j=0;j<12;j++){
                    float h=.195f+((j*7+i*29)%15)*.008f;
                    float bx=x-.503f+j*.089f;
                    if(crafts||i==0||i==3){
                        if(j%4==1){
                            g.Box(bx+.046f,y+.16f,z,.324f,.27f,.387f,Prints[(i*3+j)%8]);
                            g.Box(bx+.046f,y+.186f,z+.201f,.138f,.063f,.019f,Paper);
                            g.Box(bx+.046f,y+.184f,z+.217f,.085f,.022f,.018f,Ink);
                        }
                        continue;
                    }
                    g.Box(bx,y+.023f+h*.5f,z,.081f,h,.374f,Prints[(i*3+j*5)%8]);
                    g.Box(bx,y+h-.041f,z+.189f,.066f,.029f,.008f,Page);
                    g.Box(bx,y+.063f,z+.192f,.079f,.009f,.008f,Gold);
                }
            }
            Planter(x-.29f,2.005f,z,.562f);
        }

        void Credenza(float x,float z)
        {
            Shade(x,z,2.474f,.528f);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                g.Box(x+i*1.064f,.099f,z+j*.211f,.084f,.185f,.078f,Walnut);
            g.Box(x,.417f,z,2.417f,.519f,.533f,Walnut);
            for(int i=-1;i<=1;i++)for(int j=0;j<2;j++){
                float dx=x+i*.797f,y=.295f+j*.247f;
                g.Box(dx,y,z+.275f,.781f,.231f,.052f,i==0?Oak:accent);
                g.Box(dx,y+.049f,z+.319f,.162f,.019f,.042f,Gold);
            }
            Slab(x,.661f,z,2.479f,.041f,.586f,.037f,Maple);
        }

        void Planter(float x,float y,float z,float h)
        {
            float r=.157f*h;
            g.Cylinder(new Vector3(x,y,z),r*.72f,h*.289f,Fired,12,r);
            g.Cylinder(new Vector3(x,y+h*.242f,z),r*1.081f,h*.063f,Oak,12);
            g.Cylinder(new Vector3(x,y+h*.307f,z),r*.89f,.006f,Walnut,12);
            for(int j=0;j<11;j++){
                float a=j*2.39996f;
                var axis=new Vector3(Sin(a),0,Cos(a));
                var side=new Vector3(axis.z,0,-axis.x)*.079f*h;
                var stem=new Vector3(x,y+.299f*h,z);
                var low=stem+Vector3.up*h*(.033f+.025f*j)+axis*.068f*h;
                var high=low+axis*h*(.301f-.018f*j)+Vector3.up*h*(.148f+.028f*j);
                var mid=(low+high)*.5f+Vector3.up*.086f*h;
                g.Beam(stem,low,.014f*h,Pine);
                var col=j%3==0?Mint:j%3==1?Pine:C(0x479663);
                for(int s=-1;s<=1;s+=2){
                    var lip=mid+side*s-Vector3.up*.039f*h;
                    g.Tri(low,lip,mid,col);g.Tri(lip,high,mid,col);
                    g.Tri(low,mid,lip,col);g.Tri(lip,mid,high,col);
                }
                g.Beam(low,mid,.006f*h,Mint);
            }
        }

        void Lamp(float x,float y,float z)
        {
            var foot=new Vector3(x,y,z);
            g.Cylinder(foot,.124f,.036f,Walnut,16);
            g.Cylinder(foot+Vector3.up*.031f,.09f,.031f,Gold,12,.046f);
            g.Cylinder(foot+Vector3.up*.051f,.018f,.305f,Gold);
            g.Cylinder(foot+Vector3.up*.314f,.198f,.217f,lightBand==2?Paper:Light,16,.129f);
            g.Cylinder(foot+Vector3.up*.302f,.202f,.013f,Gold,16);
            g.Cylinder(foot+Vector3.up*.517f,.139f,.012f,Maple,16);
        }

        void Books(float x,float y,float z,int count)
        {
            for(int k=0;k<count;k++){
                float bx=x+Sin(k*2)*.024f;
                var cover=Prints[(k*5+2)%8];
                g.Box(bx,y+.021f,z,.274f,.035f,.17f,Page);
                g.Box(bx-.133f,y+.024f,z,.019f,.043f,.175f,cover);
                g.Box(bx,y+.044f,z,.289f,.009f,.175f,cover);
                g.Box(bx,y+.004f,z,.289f,.007f,.175f,cover);
                y+=.051f;
            }
        }

        void Rug(float x,float z,float w,float d)
        {
            g.Box(x,.011f,z,w,.016f,d,Page);
            g.Box(x,.021f,z,w-.061f,.012f,d-.058f,accent);
            g.Box(x,.033f,z,w-.127f,.015f,d-.131f,Paper);
            for(int j=-10;j<=10;j++){
                float size=(j%2==0?.49f:.27f)*d/11;
                g.Box(x,.045f,z+j*d*.042f,w-.186f,.009f,size,j%2==0?accent:Oak);
            }
        }

        void Lounge()
        {
            Rug(.012f,.851f,2.72f,1.794f);
            float x=0,z=-.041f;
            var deep=Color32.Lerp(accent,Ink,.36f);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)
                g.Box(i*.914f,.122f,z+j*.284f,.091f,.177f,.091f,Walnut);
            Slab(x,.174f,z,2.196f,.168f,.881f,.082f,deep);
            Slab(x,.304f,z-.299f,2.195f,.517f,.219f,.082f,deep);
            for(int j=-1;j<=1;j++){
                Slab(j*.602f,.323f,z+.079f,.595f,.128f,.633f,.067f,accent);
                Slab(j*.605f,.448f,z-.192f,.589f,.424f,.162f,.064f,accent);
                g.Box(j*.606f,.372f,z+.394f,.501f,.01f,.011f,deep);
            }
            for(int s=-1;s<=1;s+=2){
                Slab(1*s,.322f,z+.015f,.218f,.311f,.745f,.072f,deep);
                var dye=s>0?Gold:Page;
                g.Box(.692f*s,.611f,-.061f,.314f,.313f,.152f,dye,-17*s);
                g.Box(.678f*s,.612f,.012f,.058f,.061f,.018f,Fired,-17*s);
            }
            Table(-1.519f,.016f,.61f,.61f,.554f,Oak);
            Lamp(-1.512f,.557f,.015f);
            // Held open at lap height, the patterned jacket faces the camera.
            for(int s=-1;s<=1;s+=2){
                float v=s*.119f;
                g.Box(v,.712f,.422f,.238f,.229f,.036f,Page,-16*s);
                g.Box(v,.712f,.448f,.249f,.25f,.022f,s==1?Fired:Berry,-16*s);
                g.Box(v,.773f,.463f,.118f,.029f,.015f,Gold,-16*s);
            }
        }

        void Bedroom()
        {
            Rug(.014f,.422f,2.715f,1.755f);
            Slab(0,.092f,0,2.313f,.206f,1.267f,.08f,Walnut);
            Slab(0,.289f,0,2.233f,.179f,1.191f,.103f,Paper);
            Slab(1.134f,.089f,0,.104f,.835f,1.281f,.042f,Oak);
            Slab(.739f,.468f,-.016f,.548f,.119f,.804f,.094f,White);
            var cover=Color32.Lerp(accent,Denim,.32f);
            // A quilt gently domed across the shoulders, with two hanging edges.
            for(int i=0;i<22;i++){
                float z=(i-10.5f)*.058f;
                float top=.515f+.301f*Exp(-z*z*5.4f);
                g.Box(-.363f,top-.157f,z,1.494f,.314f,.059f,i%5==0?accent:cover);
                g.Box(.331f,top-.037f,z,.129f,.087f,.061f,Page);
                g.Box(-.84f,top-.003f,z,.052f,.009f,.061f,Gold);
            }
            Table(1.667f,.007f,.683f,.629f,.56f,Maple);
            Lamp(1.72f,.565f,-.09f);
            Books(1.579f,.563f,.166f,2);
            Credenza(-.824f,-1.688f);
            Planter(-.132f,.705f,-1.701f,.659f);
        }

        void Kitchen()
        {
            Credenza(1.09f,-1.68f);
            Credenza(-1.315f,-1.68f);
            for(int j=0;j<4;j++){
                float x=.041f+j*.201f;
                g.Cylinder(new Vector3(x,.711f,-1.698f),.081f,.181f,Prints[j+1],10);
                g.Cylinder(new Vector3(x,.888f,-1.698f),.087f,.034f,Maple,10);
            }
            g.Box(1.526f,.949f,-1.623f,.686f,.494f,.36f,Ink);
            g.Box(1.526f,1.147f,-1.423f,.664f,.077f,.055f,Steel);
            for(int j=0;j<3;j++)g.Box(1.327f+j*.205f,1.064f,-1.381f,.069f,.133f,.09f,Black);
            g.Box(1.525f,.802f,-1.411f,.629f,.046f,.145f,Steel);
            Cup(1.417f,.83f,-1.388f,Paper);
            Cup(1.631f,.83f,-1.388f,Gold);
        }
        void Cup(float x,float y,float z,Color32 dye)
        {
            g.Cylinder(new Vector3(x,y,z),.052f,.124f,dye,12,.062f);
            g.Cylinder(new Vector3(x,y+.124f,z),.051f,.004f,Tea,12);
            g.Box(x+.084f,y+.068f,z,.016f,.071f,.018f,dye);
            for(int i=-1;i<=1;i+=2)g.Box(x+.07f,y+.068f+.031f*i,z,.039f,.015f,.016f,dye);
        }
        void Worktop(Citizen person)
        {
            float y=deskHeight;
            float width=scene==Scene.School?.996f:1.637f;
            Table(0,.561f,width,.646f,y,Meals?Oak:Maple);
            if(Meals){
                g.Box(0,y+.006f,.491f,.649f,.011f,.409f,accent);
                g.Cylinder(new Vector3(0,y+.014f,.468f),.146f,.036f,Paper,24,.184f);
                g.Cylinder(new Vector3(0,y+.049f,.468f),.147f,.008f,scene==Scene.Dinner?Fired:Gold,24);
                for(int i=0;i<6;i++){
                    float a=i*1.0472f;
                    g.Box(Cos(a)*.092f,y+.065f,.468f+Sin(a)*.08f,.049f,.028f,.037f,
                        scene==Scene.Dinner?(i%2==0?Mint:Oak):(i%2==0?Page:Berry),i*45);
                }
                Cup(-.412f,y,.471f,Cloud);
                Books(.563f,y,.618f,2);
                return;
            }
            if(School){
                g.Box(0,y+.012f,.478f,.388f,.021f,.264f,Denim);
                for(int side=-1;side<=1;side+=2){
                    g.Box(side*.095f,y+.026f,.477f,.18f,.011f,.25f,Paper);
                    for(int j=0;j<6;j++)g.Box(side*.091f,y+.034f,.409f+j*.024f,.135f,.004f,.005f,Steel);
                }
                Books(-.286f,y,.747f,2);
                g.Cylinder(new Vector3(.344f,y,.596f),.059f,.126f,Fired,9);
                for(int i=0;i<6;i++)g.Beam(new Vector3(.335f,y+.067f,.588f),
                    new Vector3(.297f+i*.018f,y+.218f+(i%3)*.026f,.548f+i*.016f),.014f,Prints[i]);
            }else if(scene==Scene.Cafe){
                g.Box(.472f,y+.099f,.585f,.482f,.183f,.366f,Walnut);
                for(int i=0;i<4;i++)g.Cylinder(new Vector3(.316f+.102f*i,y+.17f,.555f),.056f,.053f,Maple,8,.041f);
                Cup(-.211f,y,.56f,Fired);Cup(-.413f,y,.574f,Paper);Cup(.039f,y,.548f,Sea);
                g.Box(-.562f,y+.153f,.705f,.337f,.308f,.058f,Ink);
                Lettering(person.Occupation=="Baker"?"BAKE":"CAFE",-.433f,y+.22f,.744f,.017f,Page);
            }else if(scene==Scene.Workshop){
                g.Box(0,y+.016f,.514f,1.075f,.032f,.416f,Ink);
                for(int j=0;j<3;j++){
                    var at=new Vector3((j-1)*.224f,y+.031f,.519f);
                    g.Cylinder(at,.085f,.059f,Steel,14);
                    g.Cylinder(at+Vector3.up*.033f,.047f,.118f,Cloud,12);
                    g.Cylinder(at+Vector3.up*.152f,.028f,.008f,Black,12);
                }
                g.Box(.544f,y+.085f,.612f,.143f,.169f,.364f,Fired);
                g.Box(.566f,y+.152f,.713f,.425f,.043f,.039f,Ink);
            }else{
                // Low keyboard and a side-mounted display keep the face clear.
                g.Box(0,y+.017f,.477f,.453f,.032f,.177f,Ink);
                for(int j=0;j<4;j++)for(int i=0;i<12;i++)
                    g.Box((i-5.5f)*.034f,y+.038f,.425f+j*.034f,.029f,.012f,.025f,Cloud);
                g.Box(-.373f,y+.029f,.668f,.252f,.033f,.172f,Steel);
                g.Box(-.373f,y+.18f,.668f,.064f,.316f,.045f,Ink);
                g.Box(-.373f,y+.319f,.698f,.584f,.328f,.05f,Ink,-26);
                g.Box(-.373f,y+.322f,.735f,.127f,.106f,.036f,Steel,-26);
                Cup(.459f,y,.502f,accent);
                Books(.584f,y,.728f,3);
            }
        }
    }
}
