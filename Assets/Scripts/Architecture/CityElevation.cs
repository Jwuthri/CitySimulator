using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // The plinth, shaft and attic share one surveyed plate. A recessed
        // attic exposes walkable space on the roof of the floor below it.
        bool CityElevation(Tile t,StreetPlate p,bool home,bool office,bool restaurant){
            if(!t.style.Automatic||t.style.plain||t.style.roof!=RoofStyle.Auto||
               t.district.historic||t.retainShell||t.mapped||t.finish!=0||t.build!=0)return false;
            // Keep local infill while allowing the four tower families to appear
            // on the same ordinary homes that the growth simulation upgrades.
            if(home&&p.floors>=9&&Bay.World!=1&&KitName(t,p.floors)?.Contains("HighRise")==true)return false;
            int variant=Pick(4336,6);
            bool local=StreetCharacter.Local(t);
            if(local&&variant!=5){
                if(t.constructionEra==1&&variant==2)variant=1;
                if(t.constructionEra==3&&variant==1)variant=2;
            }
            if(variant==5)return false; // retain occasional period infill
            bool glass=office&&(variant==0||variant==2||variant==4);
            bool clinker=!glass&&(variant==1||variant==4);
            bool fins=office&&variant==0&&Pick(8043,2)!=0;
            bool ribbon=variant==2||variant==3;
            var frame=fins?C(0xc5bca4):variant==0?C(0x9b7756):variant==2?C(0x989f9c):C(0x343d40);
            var stone=FinishPaint(variant==1?0xc3ac8b:variant==2?0xbfc4c0:0xdacfb9,22);
            var wall=glass?C(variant==0?0x374950:variant==4?0x263e47:0x4a6164):
                clinker?FinishPaint(variant==1?0x944f38:0x69413a,25):stone;
            if(local){
                if(glass)StreetCharacter.Finish(t,g.origin,ref stone,ref frame);
                else StreetCharacter.Finish(t,g.origin,ref wall,ref frame);
            }
            var soffit=C(0x706555);
            var slab=C(ribbon?0xe3dece:0xbcb6a9);
            float w=p.width,d=p.depth,z=p.z,h=p.pitch,top=h*p.floors,front=z-d*.5f;
            var o=V(0,0,z);
            B(0,h*.5f,z,w,h,d,home?wall:C(0x4d4b45));
            StreetEntry(front,w,h,home,office,restaurant,home||office?frame:ShopPaint,Facade.Auto,t.condition.closed>0);
            for(int f=1;f<4;f++){
                float span=f==2?w:d,r=(f==2?d:w)*.5f;
                int bays=Max(2,RoundToInt(span/3.5f));
                float dx=span/bays;
                for(int i=0;i<bays;i++){
                    float u=(i+.5f)*dx-span*.5f;
                    if(!home&&f==2&&i==0){
                        Panel(o,f,u,1.29f,r+.045f,1.49f,2.56f,Lead);
                        if(Fine)Panel(o,f,u,1.25f,r+.075f,1.28f,2.42f,frame);
                        continue;
                    }
                    float sill=home?.78f:.32f;
                    Window(o,f,u,(h+sill-.45f)*.5f,r+.05f,dx-.42f,h-.45f-sill,Pane(4581+i+f*11));
                    if(Fine){
                        Trim(o,f,u-dx*.5f+.15f,h*.5f,r+.081f,.32f,h,.24f,stone);
                        Panel(o,f,u,h*.5f,r+.085f,.075f,h-.58f,frame);
                    }
                }
            }
            B(0,h-.055f,z,w+.51f,.23f,d+.5f,home?slab:frame);
            if(Fine){
                B(0,h-.227f,z,w+.37f,.117f,d+.38f,soffit);
                if(office||home){
                    float width=office?5.28f:3.9f;
                    B(0,2.79f,front-.74f,width,.18f,1.58f,frame);
                    B(0,2.69f,front-.79f,width-.22f,.04f,1.35f,soffit);
                    for(int j=-1;j<=1;j+=2){
                        B(j*(width*.5f-.2f),1.36f,front-1.21f,.115f,2.71f,.115f,frame);
                        B(j*.83f,2.653f,front-1.25f,.11f,.04f,.11f,Light);
                    }
                }
            }
            if(office&&p.floors>=7&&(variant==2||variant==4)){
                CornerTower(p,variant==2);
                return true;
            }
            bool attic=home&&p.floors>=3&&p.floors<=8&&(variant==0||variant==1&&Pick(6384,2)==0);
            int recess=attic?1:p.floors<4||variant==4?0:Min(p.floors/3,1+Pick(4337,4));
            // Set some shafts back behind a low street wall. Keep lift plant
            // on the last deck and vary the two retreat axes independently.
            int podium=office&&p.floors>=8&&Pick(13823,3)!=0?2+Pick(13824,3):0;
            int split=p.floors-recess;
            float inset=Min((w-7.6f)*.5f,.63f+Pick(13821,6)*.31f);
            float back=Min((d-7.5f)*.5f,.69f+Pick(13822,5)*.28f);
            float shift=(Pick(4338,3)-1)*Max(0,inset-.4f);
            float roofX=0,roofZ=z,roofW=w,roofD=d;
            for(int part=0;part<3;part++){
                int first=part==0?1:part==1?Max(1,podium):split;
                int last=part==0?podium:part==1?split:p.floors;
                if(first>=last)continue;
                bool crown=part==2;
                float step=crown?1:part==1&&podium>0?(recess==0?1:.51f):0;
                var center=V(shift*step,0,z+Max(0,back-.44f)*step);
                float width=w-2*inset*step,depth=d-2*back*step;
                roofX=center.x;roofZ=center.z;roofW=width;roofD=depth;
                float start=first*h,end=last*h;
                var face=crown&&!glass?C(0x514e47):wall;
                B(center.x,(start+end)*.5f,center.z,width,end-start,depth,face);
                for(int f=0;f<4;f++){
                    float span=f%2==0?width:depth,r=(f%2==0?depth:width)*.5f;
                    bool balcony=home&&f%2==0&&!crown;
                    int count=Max(2,RoundToInt(span/(glass?1.72f:home?3.4f:2.69f)));
                    float dx=(span-.34f)/count;
                    var pier=glass?frame:clinker?wall:stone;
                    if(!ribbon||crown){
                        for(int j=0;j<=count;j++){
                            float u=(j-count*.5f)*dx;
                            bool broad=j==0||j==count||variant==0&&j%3==0;
                            if(fins&&!crown){
                                // A full-height brise-soleil terminates above the parapet.
                                float extra=j==0||j==count?.52f:1.19f;
                                Trim(center,f,u,(start+end+extra)*.5f,r+.276f,.225f,end-start+extra,.67f,pier);
                                continue;
                            }
                            float size=glass?(broad?.19f:.066f):broad?.37f:.25f;
                            if(Fine||broad)Trim(center,f,u,(start+end)*.5f,r+.124f,size,end-start,
                                broad?.32f:.21f,pier);
                        }
                    }
                    for(int floor=first;floor<last;floor++){
                        float y=floor*h;
                        bool band=ribbon||floor==first||floor%5==0&&glass&&!fins;
                        if(band)Trim(center,f,0,y+.117f,r+.165f,span+.35f,ribbon?.34f:.215f,.37f,glass?frame:slab);
                        if(!Fine){
                            Panel(center,f,0,y+h*.52f,r+.052f,span-.68f,h*(glass?.77f:.56f),Glass);
                            if(!balcony)continue;
                        }
                        for(int j=0;j<count;j++){
                            float u=(j-(count-1)*.5f)*dx;
                            int stack=Pick(13831+f,3);
                            int endBay=variant%2==0?0:count-1;
                            if(stack==1&&floor%2==0)endBay=count-1-endBay;
                            bool terrace=balcony&&(j==endBay||ribbon&&j==1||stack==2&&j==count-1-endBay);
                            float bottom=terrace?.22f:glass?.38f:.75f;
                            float window=dx*(glass?.91f:ribbon||terrace?.82f:.657f);
                            float opening=h-bottom-(glass?.32f:.43f);
                            int key=4601+floor*131+f*37+j;
                            if(Fine){
                                float mid=y+bottom+opening*.5f;
                                Panel(center,f,u,mid,r+.024f,window+.14f,opening+.17f,C(0x262b2c));
                                Window(center,f,u,mid,r+.049f,window,opening,Pane(key));
                                if(!glass){
                                    Panel(center,f,u+window*.13f,mid,r+.073f,.063f,opening,frame);
                                    Panel(center,f,u,mid+opening*.253f,r+.078f,window,.055f,frame);
                                    if(!terrace&&f%2==0)Trim(center,f,u,y+bottom-.052f,r+.125f,window+.23f,.123f,.27f,slab);
                                }
                            }
                            if(terrace)Loggia(center,f,u,y,r,dx-.16f,slab,frame,key);
                        }
                    }
                }
                if(attic){
                    AtticStorey(p,frame);
                    return true;
                }
                B(center.x,end+.043f,center.z,width+.52f,.24f,depth+.51f,glass?frame:slab);
                B(center.x,end+.213f,center.z,width+.128f,.14f,depth+.13f,Ballast(Lead));
                if(last<p.floors){
                    for(int f=0;f<4;f++){
                        float span=f%2==0?width:depth,r=(f%2==0?depth:width)*.5f;
                        Trim(center,f,0,end+.51f,r-.086f,span,.58f,.2f,frame);
                        if(Fine)Trim(center,f,0,end+.834f,r-.086f,span+.08f,.075f,.26f,slab);
                    }
                }
            }
            if(p.floors==1)B(0,top+.156f,z,w+.132f,.162f,d+.132f,Ballast(Lead));
            float roofY=top+(p.floors==1?.237f:.283f);
            var deck=V(roofX,0,roofZ);
            for(int f=0;f<4;f++){
                float span=f%2==0?roofW:roofD,r=(f%2==0?roofD:roofW)*.5f;
                Trim(deck,f,0,roofY+.155f,r-.038f,span,.39f,.19f,glass?frame:wall);
                if(Fine)Trim(deck,f,0,roofY+.371f,r-.035f,span+.186f,.071f,.266f,frame);
            }
            CityPlant(roofX,roofZ,roofY,p.floors,frame,variant);
            return true;
        }

        void Loggia(Vector3 o,int f,float u,float y,float r,float w,Color32 edge,Color32 metal,int key){
            Trim(o,f,u,y+.08f,r+.61f,w,.2f,1.26f,edge);
            if(!Fine)return;
            Trim(o,f,u,y+.184f,r+.64f,w-.08f,.025f,1.16f,C(0x827869));
            Trim(o,f,u,y+1.21f,r+1.186f,w,.065f,.075f,metal);
            Trim(o,f,u,y+.33f,r+1.186f,w,.045f,.06f,metal);
            for(int side=-1;side<=1;side+=2){
                float x=u+side*(w*.5f-.05f);
                Trim(o,f,x,y+.676f,r+1.184f,.056f,1.06f,.056f,metal);
                Trim(o,f,x,y+1.21f,r+.63f,.066f,.065f,1.115f,metal);
                Trim(o,f,x,y+.68f,r+.6f,.051f,.9f,1.06f,edge);
            }
            for(int j=1;j<14;j++)Panel(o,f,u+(j/14f-.5f)*w,y+.76f,r+1.188f,.031f,.87f,metal);
            if(Pick(key+40,3)!=0){
                float x=u+(Pick(key+11,2)==0?1:-1)*(w*.5f-.62f);
                Trim(o,f,x,y+.41f,r+.866f,.92f,.45f,.395f,C(0x87543b));
                for(int j=-1;j<=1;j++)
                    MappedArt.Tuft(g,o+Local(f,x+j*.25f,y+.62f,r+.86f),.38f+.095f*Pick(key+j,4),(uint)Hash(seed,key+j),true);
            }
        }

        void CityPlant(float x,float z,float y,int floors,Color32 metal,int variant){
            // Enclose the lift head in a louvred mechanical screen.
            if(floors>2){
                float h=floors>8?2.46f:1.95f;
                float w=variant==0?4.8f:3.23f;
                B(x-.77f,y+h*.5f,z+.96f,w,h,2.88f,metal);
                B(x-.77f,y+h,z+.96f,w+.24f,.19f,3.08f,Steel);
                if(floors>9&&variant%2==0){
                    g.Cylinder(V(x-1,y+h,z+.64f),.069f,3.83f,Steel,6,.029f);
                    B(x-1,y+h+2.8f,z+.733f,.16f,1.05f,.15f,Ivory);
                }
                if(Fine){
                    for(float k=.3f;k<h-.16f;k+=.16f)
                        B(x-1.34f,y+k,z-.509f,w-1.42f,.067f,.14f,Lead);
                    B(x+w*.5f-1.38f,y+.89f,z-.5f,.86f,1.78f,.065f,Dark);
                }
            }
            if(!Fine)return;
            if(floors<=2){
                // Glazed rooflight with a curb and narrow zinc glazing bars.
                B(x-2.19f,y+.18f,z+1.19f,2.76f,.36f,3.55f,Lead);
                for(int i=-1;i<=1;i++){
                    B(x-2.19f+i*.847f,y+.37f,z+1.19f,.798f,.053f,3.29f,C(0x607887,20));
                    B(x-2.19f+i*.847f,y+.402f,z+1.19f,.841f,.045f,.055f,Steel);
                }
                B(x+.69f,y+.123f,z+.76f,1.7f,.21f,.43f,Steel);
                for(int i=0;i<3;i++)
                    g.Cylinder(V(x-3+i*.44f,y,z-2.74f),.13f,.53f,Lead,8);
            }
            RoofServices(x+2.06f,y,z+.7f,0);
            if(floors>6||variant%2==0){
                RoofServices(x-.49f,y,z-1.55f,0);
                B(x+1.59f,y+.26f,z-1.55f,2.03f,.48f,.58f,Steel);
                B(x+2.38f,y+.26f,z-1.01f,.49f,.48f,1.16f,Steel);
            }
        }
    }
}
