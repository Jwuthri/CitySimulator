using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        // All occupied furniture bands stop short of the through route to
        // the target. Depth is measured from the outside face of the wall.
        bool CafeBay(FloorRoom room,IndoorUse use)=>plan.Dining&&use==IndoorUse.Retail&&
            room.Bounds.height>=3.75f&&room.Bounds.width>=2.54f;
        void Furnish(FloorRoom room,IndoorUse use,bool chosen)
        {
            var b=room.Bounds;
            int side=room.Side;
            float mid=b.center.y,w=b.width,d=b.height,outer=room.Door.x+side*w;
            int seed=(int)(Hash((uint)(plan.Lot+room.Index*73+level*409))%997);
            var fabric=Prints[(seed+3)%8];
            if((seed+3)%8==4||(seed+3)%8==7)fabric=Sea;
            bool compact=plan.Rooms.Length>14&&!chosen;
            bool timber=use==IndoorUse.Bedroom||use==IndoorUse.Apartment||use==IndoorUse.Living||use==IndoorUse.Library;
            bool tiled=use==IndoorUse.Clinic||use==IndoorUse.Bathroom;
            var ground=timber?Color32.Lerp(Maple,Oak,(seed%7)*.056f):
                tiled?C(0x96babe):use==IndoorUse.Workshop?Steel:Color32.Lerp(Stone,Paper,(seed%8)*.12f);
            if(chosen)ground=Color32.Lerp(ground,C(0x91e6ce),.24f);
            g.Box(b.center.x,.013f,mid,w-.09f,.027f,d-.077f,ground);
            if(!compact){
                int count=Clamp(RoundToInt(d/(timber?.257f:.714f)),3,26);
                for(int j=0;j<count;j++){
                    float dz=d/count,z=b.yMin+(j+.5f)*dz;
                    g.Box(b.center.x,.028f,z,w-.132f,.005f,dz-.015f,Color32.Lerp(ground,White,.04f+.031f*((j*3+seed)%5)));
                    if(timber)g.Box(b.center.x+Sin((seed+j)*7.43f)*w*.335f,.031f,z,.016f,.007f,dz,ground);
                }
                if(tiled)for(int i=1;i<Min(16,RoundToInt(w/.72f));i++)
                    g.Box(b.xMin+i*.72f,.03f,mid,.017f,.009f,d-.107f,ground);
            }
            if(chosen){
                for(int s=-1;s<=1;s+=2){
                    g.Box(b.center.x+s*(w*.5f-.158f),.038f,mid,.053f,.009f,d-.259f,Trace);
                    g.Box(b.center.x,.038f,mid+s*(d*.5f-.146f),w-.26f,.009f,.053f,Trace);
                }
            }
            // A narrow threshold runner indicates the current destination.
            g.Box(room.Door.x+side*.448f,.042f,mid,.529f,.016f,.874f,chosen?Sea:fabric);
            if(chosen)for(int i=-1;i<=1;i+=2)
                g.Beam(new Vector3(room.Door.x+side*.341f,.057f,mid+i*.18f),
                       new Vector3(room.Door.x+side*.543f,.057f,mid),.035f,Trace);
            float spare=Min(1.37f,d*.5f-.721f);
            float rear=b.yMax-.145f,front=b.yMin+.149f;
            // Limit office density in very large imported blocks. Larger
            // groups use fewer details than a small private residence.
            int bays=Clamp(FloorToInt(w/2.79f),1,compact?4:8);
            float bay=w/bays;
            for(int j=0;j<bays;j++){
                float x=outer-side*bay*(j+.5f);
                bool detail=!compact&&(bays<4||j==bays-1);
                // Wider suites have a living and cooking bay beside the
                // sleeping area. Preserve the full transverse route.
                if(use==IndoorUse.Apartment&&j>0){
                    if(j%2==1){
                        Counter(x,rear-.319f,false,Sea);
                        g.Box(x-.491f,.918f,rear-.311f,.443f,.025f,.362f,Ink);
                        g.Cylinder(new Vector3(x-.529f,.929f,rear-.313f),.104f,.068f,Steel,10);
                        if(detail)Cup(x+.48f,.912f,rear-.341f,Gold);
                        Files(x,front+.231f,1.803f,fabric);
                        if(detail){
                            Books(x+.396f,.712f,front+.177f,3);
                            Planter(x-.517f,.714f,front+.193f,.498f);
                        }
                    }else{
                        Sofa(x,rear-.371f,2.08f,fabric);
                        MediaStand(x,front+.226f,1.728f);
                    }
                    continue;
                }
                switch(use){
                    case IndoorUse.Apartment:
                    case IndoorUse.Bedroom:
                        BedSuite(x,front,rear,spare,side,fabric,use==IndoorUse.Apartment,detail);
                        break;
                    case IndoorUse.Living:
                        Sofa(x,rear-.371f,2.08f,fabric);
                        MediaStand(x,front+.211f,1.715f);
                        if(d>=4.32f)Table(x,rear-.998f,1.074f,.421f,.46f,Maple);
                        break;
                    case IndoorUse.Office:
                    case IndoorUse.Classroom:
                        Desk(x,rear,side,use==IndoorUse.Classroom,detail);
                        if(use==IndoorUse.Classroom)Board(x,front-.025f,true);
                        else Files(x,front+.225f,1.896f,fabric);
                        break;
                    case IndoorUse.Retail:
                    case IndoorUse.Library:
                    case IndoorUse.Storage:
                        bool library=use==IndoorUse.Library;
                        if(j==0&&level==0&&CafeBay(room,use)){
                            float at=rear-.512f;
                            Table(x,at,.81f,.711f,.736f,Oak);
                            for(int s=-1;s<=1;s+=2){
                                float seat=x+s*.645f;
                                Slab(seat,.358f,at,.405f,.079f,.435f,.045f,fabric);
                                Slab(seat+s*.198f,.419f,at,.053f,.426f,.432f,.024f,Walnut);
                                g.Box(seat,.19f,at,.087f,.357f,.094f,Steel);
                                g.Cylinder(new Vector3(x+s*.211f,.741f,at),.148f,.022f,White,14);
                                g.Cylinder(new Vector3(x+s*.211f,.765f,at),.102f,.026f,Fired,12);
                                Cup(x+s*.162f,.741f,at+.241f,Sea);
                            }
                        }else Shelves(x,rear-.211f,library,detail);
                        if(use==IndoorUse.Storage)Crates(x,front+.36f,side);
                        else Counter(x,front+.319f,use==IndoorUse.Retail,fabric,detail);
                        break;
                    case IndoorUse.Kitchen:
                        Counter(x,rear-.318f,false,Sea);
                        g.Box(x-.505f,.916f,rear-.316f,.479f,.026f,.369f,Ink);
                        for(int s=-1;s<=1;s+=2)
                            g.Cylinder(new Vector3(x-.51f+s*.102f,.921f,rear-.31f),.088f,.023f,Steel,10);
                        Table(x,front+.358f,1.613f,.65f,.758f,Oak);
                        Cup(x+.49f,.761f,front+.33f,White);
                        break;
                    case IndoorUse.Clinic:
                    case IndoorUse.Bathroom:
                        bool clinic=use==IndoorUse.Clinic;
                        Slab(x,.088f,rear-.333f,1.871f,clinic?.488f:.374f,.668f,.082f,Cloud);
                        Slab(x,clinic?.574f:.453f,rear-.333f,1.72f,.063f,.57f,.074f,clinic?Mint:Pane);
                        Slab(x+.58f,.646f,rear-.333f,.363f,.082f,.491f,.067f,White);
                        if(!clinic){
                            g.Box(x+.58f,.572f,rear-.333f,.427f,.153f,.554f,Cloud);
                            g.Box(x+.579f,.683f,rear-.327f,.246f,.031f,.347f,Pane);
                        }else if(detail){
                            float pole=x-1.087f;
                            g.Cylinder(new Vector3(pole,.036f,rear-.323f),.117f,.046f,Ink,8);
                            g.Box(pole,.752f,rear-.323f,.031f,1.404f,.03f,Steel);
                            g.Box(pole+.085f,1.443f,rear-.323f,.205f,.031f,.034f,Steel);
                            g.Box(pole+.158f,1.244f,rear-.323f,.141f,.348f,.094f,Cloud);
                            g.Box(pole+.158f,1.166f,rear-.323f,.143f,.156f,.101f,Pane);
                        }
                        Files(x,front+.194f,1.587f,White);
                        if(clinic){
                            g.Box(x,.727f,front+.196f,.393f,.039f,.159f,Fired);
                            g.Box(x,.729f,front+.196f,.159f,.046f,.393f,Fired);
                        }else g.Cylinder(new Vector3(x,.707f,front+.194f),.166f,.113f,White,14,.212f);
                        break;
                    default:
                        Counter(x,rear-.311f,false,Steel);
                        g.Box(x,.996f,rear-.31f,1.533f,.211f,.489f,Ink);
                        for(int s=-1;s<=1;s+=2){
                            g.Cylinder(new Vector3(x+s*.37f,1.094f,rear-.328f),.175f,.149f,Gold,12);
                            g.Cylinder(new Vector3(x+s*.37f,1.247f,rear-.328f),.108f,.058f,Steel,10);
                        }
                        Crates(x,front+.353f,side);
                        break;
                }
            }
            if(w>3.74f){
                float x=room.Door.x+side*.446f;
                SmallTree(x,.031f,rear-.33f,.936f,compact);
                if(use!=IndoorUse.Classroom){
                    Slab(x,.061f,front+.254f,.555f,.806f,.461f,.026f,Walnut);
                    g.Box(x,.874f,front+.25f,.586f,.041f,.49f,Oak);
                    for(int k=0;k<3;k++){
                        g.Box(x,.214f+k*.243f,front+.49f,.49f,.221f,.029f,Maple);
                        g.Box(x,.268f+k*.243f,front+.516f,.129f,.019f,.026f,Gold);
                    }
                }
            }
        }

        void SmallTree(float x,float y,float z,float h,bool compact)
        {
            if(!compact){Planter(x,y,z,h);return;}
            g.Cylinder(new Vector3(x,y,z),.122f,.267f,Fired,6,.172f);
            g.Cylinder(new Vector3(x,y+.257f,z),.209f,h-.257f,Pine,7,.075f);
        }
        void BedSuite(float x,float front,float rear,float d,int side,Color32 fabric,bool flat,bool detail)
        {
            float z=rear-d*.5f,head=x+side*.974f;
            Slab(x,.116f,z,2.054f,.201f,d,.064f,Walnut);
            Slab(x,.308f,z,1.964f,.187f,d-.044f,.051f,White);
            Slab(x-side*.27f,.48f,z,1.477f,.097f,d-.012f,.031f,fabric);
            g.Box(x+side*.413f,.581f,z,.132f,.046f,d-.074f,Page);
            g.Box(head,.465f,z,.076f,.868f,d+.054f,Oak);
            int pillows=d>.994f?2:1;
            for(int i=0;i<pillows;i++)
                Slab(x+side*.727f,.501f,z+(i+.5f-pillows*.5f)*d*.48f,.353f,.085f,d*.84f/pillows,.069f,White);
            if(flat)Sofa(x,front+.344f,1.747f,fabric,true);
            else Files(x,front+.222f,1.77f,fabric);
            if(detail){
                for(int k=0;k<3;k++)g.Box(x-side*(.62f+.061f*k),.579f,z,.021f,.014f,d-.086f,Maple);
                g.Box(x-side*.414f,.583f,z,.119f,.023f,d-.068f,Color32.Lerp(fabric,Page,.34f));
                for(int j=-1;j<=1;j+=2)g.Box(x-side*.138f,.543f,z+j*(d*.5f-.027f),1.294f,.034f,.053f,Page);
                if(!flat)Books(x+.336f,.711f,front+.227f,3);
            }
        }
        void Sofa(float x,float z,float width,Color32 fabric,bool reverse=false)
        {
            int s=reverse?-1:1;
            var trim=Color32.Lerp(fabric,Ink,.37f);
            Slab(x,.12f,z,width,.21f,.621f,.049f,trim);
            Slab(x,.316f,z+s*.221f,width,.518f,.161f,.045f,fabric);
            for(int j=-1;j<=1;j++)Slab(x+j*(width-.254f)/3,.325f,z-s*.05f,(width-.285f)/3,.13f,.472f,.045f,fabric);
            for(int j=-1;j<=1;j+=2){
                Slab(x+j*(width*.5f-.069f),.313f,z,.139f,.301f,.627f,.033f,trim);
                g.Box(x+j*(width*.5f-.352f),.576f,z,.262f,.26f,.102f,j==1?Page:Gold,j*17);
            }
        }
        void Files(float x,float z,float w,Color32 fabric)
        {
            g.Box(x,.346f,z,w,.592f,.403f,Walnut);
            Slab(x,.651f,z,w+.059f,.054f,.444f,.031f,Maple);
            for(int i=-1;i<=1;i++){
                g.Box(x+i*w/3,.371f,z+.217f,w*.314f,.514f,.044f,fabric);
                g.Box(x+i*w/3,.548f,z+.245f,.139f,.028f,.042f,Gold);
            }
        }
        void MediaStand(float x,float z,float w)
        {
            Files(x,z,w,Sea);
            g.Box(x,.864f,z,.113f,.362f,.066f,Steel);
            g.Box(x,1.089f,z,1.183f,.701f,.056f,Ink);
            g.Box(x,1.103f,z+.041f,1.118f,.613f,.042f,Denim);
        }
        void Desk(float x,float back,int side,bool school,bool detail)
        {
            float z=back-.341f;
            Table(x,z,1.572f,.604f,.753f,Maple);
            if(!school){
                g.Box(x,.914f,z,.095f,.352f,.068f,Ink);
                g.Box(x,1.087f,z,.614f,.358f,.067f,Cut);
                g.Box(x,1.091f,z-.038f,.562f,.305f,.019f,Azure);
                g.Box(x,.781f,z-.192f,.454f,.037f,.129f,Ink);
            }else{
                g.Box(x,.771f,z,.418f,.041f,.261f,White);
                g.Box(x,.794f,z,.018f,.011f,.26f,Denim);
            }
            if(detail){
                Books(x+side*.537f,.757f,z,2);
                float pen=x-side*.502f;
                g.Cylinder(new Vector3(pen,.754f,z),.084f,.121f,school?Fired:Sea,9);
                for(int k=0;k<4;k++)g.Beam(new Vector3(pen,.83f,z),
                    new Vector3(pen-.065f+k*.042f,.97f+.062f*(k%2),z+.059f*k-.083f),
                    .021f,Prints[k]);
                // A tucked-in chair sits under the worktop, keeping both
                // the entrance and the route to the resident's spot free.
                float at=z-(windowStudio?.657f:.221f);
                g.Cylinder(new Vector3(x,.051f,at),.16f,.046f,Ink,9);
                g.Box(x,.246f,at,.057f,.354f,.057f,Steel);
                Slab(x,.399f,at,.407f,.075f,.32f,.04f,school?Gold:Denim);
                Slab(x,.432f,at-.153f,.421f,.346f,.056f,.017f,school?Gold:Denim);
            }
            else g.Box(x+side*.537f,.792f,z,.235f,.041f,.179f,Fired);
        }
        void Board(float x,float z,bool classroom)
        {
            g.Box(x,.846f,z,1.891f,.777f,.075f,Oak);
            g.Box(x,.851f,z+.046f,1.796f,.699f,.034f,classroom?Pine:Cut);
            for(int j=0;j<5;j++)g.Box(x-.567f+j*.251f,.898f,z+.071f,.183f,.061f+j*.03f,.027f,j%2==0?Page:Gold);
        }
        void Shelves(float x,float z,bool books,bool detail)
        {
            g.Box(x,.541f,z+.18f,2.171f,1.027f,.073f,Walnut);
            for(int i=0;i<=3;i++){
                float y=.094f+i*.318f;
                g.Box(x,y,z,2.226f,.056f,.438f,Oak);
                int n=detail&&books?15:detail?9:5;
                if(i==3)break;
                for(int j=0;j<n;j++){
                    float h=.168f+((j*7+i*19)%9)*.011f;
                    g.Box(x+(j-(n-1)*.5f)*2.104f/n,y+.029f+h*.5f,z,1.99f/n,h,.303f,Prints[(i*5+j*3)%8]);
                }
            }
        }
        void Counter(float x,float z,bool register,Color32 trim,bool detailed=false)
        {
            Slab(x,.049f,z,2.017f,.802f,.538f,.051f,trim);
            Slab(x,.836f,z,2.097f,.069f,.59f,.042f,Maple);
            if(register){
                g.Box(x+.387f,.985f,z,.408f,.145f,.322f,Ink);
                g.Box(x+.387f,1.111f,z,.355f,.16f,.044f,Steel);
                g.Box(x+.387f,1.115f,z+.025f,.305f,.102f,.012f,C(0x55e8ce));
                if(!detailed)return;
                // The narrow basket sits inside the counter footprint and
                // uses the same static storey batch as the till.
                float cx=x-.48f;
                g.Box(cx,.926f,z,.66f,.04f,.4f,Oak);
                for(int edge=-1;edge<=1;edge+=2){
                    g.Box(cx+edge*.319f,.993f,z,.032f,.128f,.4f,Walnut);
                    g.Box(cx,.993f,z+edge*.184f,.62f,.119f,.028f,Maple);
                }
                for(int j=0;j<4;j++)for(int k=-1;k<=1;k+=2){
                    float u=cx+(j-1.5f)*.145f, v=z+.077f*k;
                    var fruit=(j+k)%3==0?C(0xe34d36):j%2==0?C(0xffbe3c):C(0x88bd46);
                    g.Cylinder(new Vector3(u,1.023f,v),.068f,.133f,fruit,7);
                    g.Box(u+.02f,1.099f,v,.065f,.016f,.035f,C(0x416b39));
                }
                g.Box(x+.794f,1.024f,z,.214f,.239f,.243f,C(0xe3ac65));
                for(int j=-1;j<=1;j+=2){
                    g.Box(x+.794f+j*.056f,1.184f,z,.014f,.093f,.014f,Walnut);
                }
                g.Box(x+.794f,1.231f,z,.125f,.014f,.014f,Walnut);
            }
        }
        void Crates(float x,float z,int side)
        {
            for(int j=-1;j<=1;j++){
                int levels=j==side?2:1;
                for(int k=0;k<levels;k++){
                    g.Box(x+j*.618f,.294f+k*.531f,z,.587f,.514f,.563f,Oak);
                    g.Box(x+j*.618f,.313f+k*.531f,z,.094f,.508f,.572f,Paper);
                }
            }
        }
        void CoreStore(float left,float right,float front,float rear)
        {
            float width=right-left;
            if(width<.691f)return;
            int bays=Clamp(FloorToInt(width/1.77f),1,7);
            for(int j=0;j<bays;j++){
                float x=left+width*(j+.5f)/bays;
                if(width/bays<1.722f)SmallTree(x,.019f,front+.534f,.94f,true);
                else{
                    Files(x,front+.586f,1.463f,Sea);
                    SmallTree(x-.391f,.709f,front+.58f,.573f,true);
                    Books(x+.327f,.716f,front+.567f,2);
                }
                if(width/bays>2.442f)Shelves(x,rear-.439f,false,false);
                else g.Box(x,.719f,rear-.438f,width/bays-.214f,1.406f,.591f,Steel);
            }
        }
    }
}
