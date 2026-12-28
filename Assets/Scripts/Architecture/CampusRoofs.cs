using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        void WingRoof(Tile t,float x,float z,float width,float depth,float height,bool main,Color32 band)
        {
            float shortest=Min(width,depth);
            if((t.kind==Kind.Homes&&design==1||t.kind==Kind.School&&design!=3&&t.quality==0)&&
               t.layout==0&&shortest>7){
                Hip(x,height,z,width,depth,Min(4.36f,shortest*.211f),roof);
                if(Fine||Architecture.CanFinish(t)){
                    float chimney=x+width*.17f;
                    float h=Min(4.36f,shortest*.211f);
                    B(chimney,height+h*.82f,z,.79f,h*.66f+1.18f,.96f,Stone);
                    B(chimney,height+h*1.15f+.58f,z,.98f,.135f,1.06f,Lead);
                }
                return;
            }
            Parapet(x,height+.043f,z,width,depth,White);
            float deck=height+.228f;
            if(t.kind==Kind.Industry){
                FactoryRoof(x,z,width,depth,deck);
                return;
            }
            if(main&&t.kind==Kind.Clinic&&(!Architecture.CanFinish(t)||height>=10&&shortest>=10)){
                LandingPad(x,z,deck,Min(5.65f,shortest*.388f));
                if(width>=24){
                    RoofCore(x-width*.337f,z,deck,Min(6.7f,width*.206f),Min(5.3f,depth-.8f),band);
                    if(Fine){
                        Top(x-width*.199f,deck+.016f,z,width*.288f,1.37f,Lead);
                        FanBank(x+width*.337f,z,deck,depth);
                    }
                }
                if(Fine && width>21 && depth>=13){
                    for(int sign=-1;sign<=1;sign+=2){
                        float start=z-depth*.5f+1.63f;
                        Solar(x+sign*width*.326f,deck+.08f,start,Min(3,FloorToInt((depth-6)/3.72f)));
                    }
                }
                return;
            }
            if(main&&t.kind==Kind.School)Flag(x-width*.408f,deck,z-depth*.365f,Blue);
            if(width>=9 && depth>=6.5f){
                float blockWidth=Min(width*.304f,8.5f);
                float blockDepth=Min(depth*.39f,5.22f);
                RoofCore(x-width*.239f,z+depth*.211f,deck,blockWidth,blockDepth,band);
                if(!Fine)return;
                if(width>=13.5f)FanBank(x+width*.28f,z+depth*.23f,deck,depth*.44f);
                if(depth>=9){
                    float size=Min(width-1.38f,23);
                    var center=V(x,deck,z-depth*.251f);
                    if(t.kind==Kind.Homes||t.kind==Kind.Clinic||t.kind==Kind.Shops&&design==3)
                        Terrace(center,size,Min(depth*.42f,9.72f),band);
                    else{
                        int n=Min(5,FloorToInt(size/4.15f));
                        for(int i=0;i<n;i++)
                            Solar(x+(i-(n-1)*.5f)*4.15f,deck+.11f,z-depth*.408f+1,Min(4,Max(1,(int)(depth*.19f))));
                    }
                }
            }else if(Fine && shortest>=3.4f){
                Plant(x,deck,z);
                if(depth>8)Solar(x,deck+.23f,z-depth*.28f,1);
                else if(width>9)Plant(x+width*.32f,deck,z);
            }
        }

        void RoofCore(float x,float z,float y,float width,float depth,Color32 band)
        {
            float h=Min(3,depth*.6f+1);
            B(x,y+h*.5f,z,width,h,depth,Ivory);
            B(x,y+h,z,width+.38f,.277f,depth+.38f,band);
            if(!Fine)return;
            var o=V(x,y,z);
            Window(o,0,0,h*.48f,depth*.5f+.03f,width-.62f,h*.78f,Glass);
            Panel(o,0,0,h*.48f,depth*.5f+.076f,.116f,h*.78f,Steel);
            for(int i=0;i<4;i++)
                Panel(o,1,0,h*.44f+.21f*i,width*.5f+.06f,depth*.79f,.104f,Lead);
            if(width>5)Plant(x,y+h+.15f,z);
        }

        void FanBank(float x,float z,float y,float depth)
        {
            int count=depth<5?1:depth<11?2:3;
            float length=count*1.66f;
            B(x,y+.46f,z,3.64f,.93f,length,Steel);
            B(x,y+.94f,z,3.74f,.105f,length+.126f,LightSteel);
            for(int j=0;j<count;j++){
                float v=z+1.66f*(j-(count-1)*.5f);
                for(int i=-1;i<=1;i+=2){
                    var center=V(x+.88f*i,y+1.013f,v);
                    // Planar fan grille, no cylinder sides hidden inside the box.
                    var a=Vector3.forward*.67f;
                    for(int k=1;k<=8;k++){
                        var b=V(.67f*Sin(k*PI*.25f),0,.67f*Cos(k*PI*.25f));
                        g.Tri(center,center+a,center+b,k%2==0?Lead:Ink);
                        a=b;
                    }
                }
            }
        }
        static readonly Color32 LightSteel=C(0xc7d4d6);

        void Terrace(Vector3 c,float w,float d,Color32 band)
        {
            Top(c.x,c.y+.028f,c.z,w,d,Deck);
            float rack=Min(w*.45f,5.4f);
            float x=c.x-w*.216f;
            for(int s=-1;s<=1;s+=2){
                B(x,c.y+2.46f,c.z+d*.298f*s,rack+.46f,.178f,.176f,Ink);
                for(int j=-1;j<=1;j+=2)
                    B(x+j*rack*.5f,c.y+1.27f,c.z+d*.298f*s,.144f,2.54f,.151f,White);
            }
            for(int j=-3;j<=3;j++)
                B(x+j*rack*.16f,c.y+2.602f,c.z,.216f,.133f,d*.798f,White);
            Bench(V(x,c.y+.046f,c.z+d*.106f),0);
            float right=c.x+w*.247f;
            B(right,c.y+.28f,c.z+d*.309f,w*.423f,.492f,.76f,Stone);
            B(right,c.y+.63f,c.z+d*.309f,w*.403f,.359f,.692f,Hedge);
            if(d>5.3f){
                Top(right,c.y+.056f,c.z-d*.13f,w*.38f,d*.53f,Lawn);
                Tree(right,c.z-d*.15f,3.12f,802,c.y+.055f);
            }else{
                B(right,c.y+.369f,c.z-.56f,w*.29f,.699f,.74f,band);
                B(right,c.y+.742f,c.z-.56f,w*.31f,.131f,.82f,White);
            }
        }

        void LandingPad(float x,float z,float y,float r)
        {
            int n=Fine?20:10;
            // The pavement behind this raised pad is opaque. One open
            // drum with painted rings replaces three nested cylinders.
            var center=V(x,y+.42f,z);
            var edge=Vector3.forward*r;
            var drop=Vector3.down*.45f;
            for(int k=1;k<=n;k++){
                float angle=k*(2*PI/n);
                var next=V(r*Sin(angle),0,r*Cos(angle));
                var a=center+edge;var b=center+next;
                var u=center+edge*.91f;var v=center+next*.91f;
                g.Quad(a+drop,b+drop,b,a,Lead);
                g.Quad(u,a,b,v,White);
                g.Tri(center,u,v,C(0x34867c));
                edge=next;
            }
            for(int side=-1;side<=1;side+=2)
                Top(x+side*r*.25f,y+.451f,z,r*.15f,r,White);
            Top(x,y+.464f,z,r*.5f,r*.15f,White);
            if(!Fine)return;
            for(int i=0;i<8;i++){
                var p=V(x+r*.958f*Sin(PI*i/4),y+.485f,z+r*.958f*Cos(PI*i/4));
                B(p.x,p.y,p.z,.17f,.17f,.17f,C(0xff4c38,252));
            }
        }

        void FactoryRoof(float x,float z,float w,float d,float y)
        {
            int n=Clamp(FloorToInt(d/5.4f),1,9);
            float run=(d-.6f)/n;
            float h=Min(2.36f,run*.279f);
            float half=w*.5f-.43f;
            for(int i=0;i<n;i++){
                float end=z-d*.5f+.32f+run*i;
                var a=V(x-half,y,end);
                var b=V(x-half,y+h,end);
                var c=V(x-half,y,end+run);
                var v=Vector3.right*half*2;
                g.Quad(a,b,b+v,a+v,Glass);
                g.Quad(b,c,c+v,b+v,Steel,Lead,Lead,Steel);
                g.Tri(a,c,b,LightSteel);g.Tri(a+v,b+v,c+v,LightSteel);
                if(!Fine)continue;
                B(x,y+h,end,2*half,.134f,.224f,Ivory);
                for(float step=1.86f;step<2*half;step+=3.19f)
                    Panel(a,0,step,h*.5f,.026f,.17f,h,Ink);
            }
        }
    }
}
