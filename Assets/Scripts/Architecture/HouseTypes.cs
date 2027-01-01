using UnityEngine;
using static Haven.Geo;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // The central entrance stays on the address line in every variation.
        // Projections stop short of the drive, public pavement and side lot.
        void GardenVilla(Tile t,Rect body,int floors,float pitch,float apron,int style){
            float x=body.center.x,z=body.center.y,w=body.width,d=body.height,f=body.yMin;
            float h=pitch*floors;
            bool modern=style==0||style==3;
            var iron=C(0x343b3c);
            var chalk=FinishPaint(Pick(6044,2)==0?0xe6ddc7:0xc8c5b9,22);
            var timber=FinishPaint(Pick(6045,2)==0?0xaa7452:0x80563c,24);
            var brick=FinishPaint(Pick(6046,2)==0?0x8b4d3b:0x804c42,25);
            var trim=modern?iron:C(0xede3cc);
            var wall=modern?chalk:style==2?brick:FinishPaint(0xabb4ae,21);
            if(StreetCharacter.Local(t))StreetCharacter.Finish(t,g.origin,ref wall,ref trim);
            var o=V(x,0,z);
            B(x,.246f,z,w+.15f,.47f,d+.15f,C(0x80776b));
            B(x,(h+.45f)*.5f,z,w,h-.45f,d,wall);
            B(x,.459f,z,w+.2f,.123f,d+.2f,modern?iron:C(0xbaa994));
            if(floors==2){
                B(x,pitch+.026f,z,w+.26f,.171f,d+.26f,modern?chalk:trim);
                if(modern)B(x,pitch*1.5f,z,w+.039f,pitch,d+.039f,style==0?timber:chalk);
            }
            for(int face=0;face<4;face++){
                float span=face%2==0?w:d, r=(face%2==0?d:w)*.5f;
                if(Fine){
                    for(int j=-1;j<=1;j+=2){
                        float edge=j*(span*.5f-.137f);
                        Trim(o,face,edge,h*.499f,r+.079f,.089f,h-.15f,.112f,iron);
                        if(!modern)for(int k=0;k<3*floors;k++)
                            Trim(o,face,edge,pitch*(k+.74f)/3,r+.062f,.34f,.35f,.157f,trim);
                    }
                }
                for(int l=0;l<floors;l++){
                    int count=Clamp(RoundToInt(span/(modern?3.91f:2.95f)),2,6);
                    if(face==0)count=span>13?5:3;
                    for(int j=0;j<count;j++){
                        float u=((j+.5f)/count-.5f)*span;
                        if(face==0&&l==0&&j==count/2)continue;
                        bool wide=modern&&(face==0||face==2);
                        bool screen=modern&&(face==1||face==3)&&j==0;
                        float opening=wide?Min(span/count-.54f,3.74f):Min(span/count-.92f,1.39f);
                        float mid=screen?2.09f:wide?1.55f:1.68f;
                        float height=screen?.68f:wide?2.06f:1.693f;
                        float y=pitch*l+mid;
                        if(wide)Trim(o,face,u,y,r+.038f,opening+.365f,height+.36f,.119f,iron);
                        if(wide){
                            // The dark return is in front of the main wall.
                            Window(o,face,u,y,r+.11f,opening,height,Pane(6301+j+l*29+face*7));
                            for(int k=-1;k<=1;k+=2)
                                Trim(o,face,u+opening*.1667f*k,y,r+.126f,.064f,height,.048f,iron);
                        }else Sash(o,face,u,y,r,opening,height,trim,modern?1:2,6371+face*97+l*19+j);
                        if(!Fine)continue;
                        if(modern&&face==0&&j==0){
                            int slats=Min(9,FloorToInt(opening/.285f));
                            for(int k=0;k<slats;k++)
                                Trim(o,face,u-opening*.5f+.049f+.125f*k,y,r+.224f,.053f,height+.327f,.169f,timber);
                        }
                        if(!modern&&face==0){
                            for(int k=-1;k<=1;k+=2){
                                float at=u+k*(opening*.5f+.369f);
                                if(Abs(at)+.28f>span*.5f-.14f)continue;
                                Trim(o,face,at,y,r+.111f,.408f,height,.089f,C(0x334b48));
                                for(int m=0;m<6;m++)
                                    Panel(o,face,at,y-.61f+.235f*m,r+.162f,.347f,.043f,C(0x253834));
                            }
                        }
                    }
                }
            }
            float depth=Min(apron-.22f,1.97f);
            if(modern){
                // A solid roof edge shades the ribbon glazing. The metal cap
                // encloses the membrane, lift vents and solar thermal array.
                B(x,h-.08f,z,w+.54f,.23f,d+.54f,iron);
                B(x,h+.132f,z,w+.61f,.256f,d+.61f,chalk);
                B(x,h+.292f,z,w+.63f,.085f,d+.63f,iron);
                Top(x,h+.339f,z,w-.066f,d-.066f,Ballast(Lead));
                if(Pick(6159,3)>0)Solar(x-w*.19f,h+.346f,z-.66f,2);
                RoofServices(x+w*.214f,h+.34f,z+.56f,0);
                float side=Pick(6162,2)>0?1:-1;
                float run=Min(w*.32f,4.22f);
                float cx=x+side*(w*.5f-run*.5f-.39f);
                // Open pergola beyond the living room and a deep entry recess.
                B(cx,.199f,f-depth*.5f,run,.352f,depth,Lead);
                B(cx,.39f,f-depth*.5f,run+.11f,.063f,depth+.12f,timber);
                B(cx,2.83f,f-depth,run+.16f,.189f,.16f,iron);
                for(int j=-1;j<=1;j+=2)
                    B(cx+j*(run*.5f-.065f),1.558f,f-depth,.117f,2.5f,.117f,iron);
                for(int k=0;k<=10;k++)B(cx+run*(k*.1f-.5f),2.957f,f-depth*.5f,.074f,.134f,depth+.25f,timber);
                B(x,1.589f,f-.095f,2.21f,2.4f,.23f,timber);
                B(x,.184f,f-depth*.5f,2,.29f,depth,Stone);
                B(x,.373f,f-depth*.34f,1.88f,.134f,depth*.68f,C(0x9b978d));
                B(x,1.513f,f-.248f,1.254f,2.18f,.117f,iron);
                B(x,1.517f,f-.316f,1.064f,2.057f,.045f,C(0x554338));
                B(x+.36f,1.47f,f-.382f,.034f,.69f,.055f,Steel);
                B(x,2.777f,f-depth*.44f,2.41f,.156f,depth+.24f,iron);
                if(Fine){
                    Window(V(x,0,f),0,-.81f,1.57f,.246f,.238f,2.044f,Pane(6321),true);
                    B(x+.89f,2.12f,f-.242f,.129f,.36f,.09f,Light);
                }
            }else{
                var roof=FinishPaint(style==2?0x484949:0x556164,23);
                float rise=Min(3.08f,d*.29f);
                if(style==2)Hip(x,h,z,w-.13f,d-.13f,rise,roof);
                else Gable(x,h,z,w-.095f,d-.11f,rise,roof,wall,true);
                for(int sign=-1;sign<=1;sign+=2){
                    float u=x+sign*(w*.5f-.73f);
                    float cap=h+(style==2?rise*Min(1,2.3f/Min(w,d)):rise)+.74f;
                    B(u,(h+cap)*.5f-.15f,z,.755f,cap-h+.34f,.919f,brick);
                    B(u,cap,z,.926f,.159f,1.046f,trim);
                    if(Fine)for(int j=-1;j<=1;j+=2)g.Cylinder(V(u,cap+.073f,z+j*.216f),.13f,.29f,C(0x8f5241),7);
                }
                for(int face=0;face<4;face++)
                    Trim(o,face,0,h-.19f,(face%2==0?d:w)*.5f+.059f,(face%2==0?w:d)+.26f,.176f,.25f,trim);
                if(Fine)Porch(x,f,depth,Min(3.35f,w*.295f),pitch,style==2?1:0,trim);
            }
            if(!Fine)return;
            for(int j=-1;j<=1;j+=2){
                float cx=x+j*w*.341f;
                if(modern&&(Pick(6162,2)>0?1:-1)==j)continue;
                float length=w*.233f;
                B(cx,.237f,f-.409f,length,.346f,.577f,modern?C(0x7d8077):brick);
                Top(cx,.413f,f-.409f,length-.084f,.495f,C(0x493d35));
                for(int j2=0;j2<5;j2++){
                    var pt=V(cx+length*(j2*.186f-.363f),.42f,f-.42f);
                    MappedArt.Tuft(g,pt,.444f+.09f*Pick(6335+j2,4),(uint)Hash(seed,6376+j2),true);
                }
            }
        }
    }
}
