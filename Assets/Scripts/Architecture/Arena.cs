using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Tangent straight bays connect four quarter circles. Concentric paths
        // keep the circulation decks, seating, roof seams and structure aligned.
        internal static Vector3 Bowl(int bay,float radius,float y){
            bay%=48;
            int side=bay/12,step=bay%12;
            float x=side==0||side==3?20:-20,z=side<2?11:-11;
            float a=(side+Min(step,4)*.25f)*PI*.5f;
            float t=Max(0,step-4)/8f;
            if(side%2==0)x*=1-2*t;else z*=1-2*t;
            return V(x+radius*Cos(a),y,z+radius*Sin(a));
        }

        void Arena(){
            var darkEntry=C(0x24435a);
            B(0,.15f,0,56,.18f,38,C(0x286141));
            for(int i=0;i<16;i++)Top((i-7.5f)*3,.26f,0,3,31.1f,i%2==0?C(0x3e8c4c):C(0x509c54));
            Top(0,.29f,0,.14f,31,White);
            MarkArc(0,0,4.18f,0,2*PI,32);
            Top(0,.3f,0,.32f,.32f,White);
            for(int s=-1;s<=1;s+=2){
                Top(0,.29f,s*15.5f,48,.15f,White);
                Top(s*24,.29f,0,.15f,31,White);
                Top(s*19,.3f,0,.28f,.28f,White);
                MarkArc(19*s,0,4.18f,(s>0?PI:0)-.92f,(s>0?PI:0)+.92f,12);
                for(int j=0;j<2;j++){
                    float len=j==0?7.55f:2.5f,span=j==0?18.4f:8.4f;
                    Top(s*(24-len),.29f,0,.14f,span,White);
                    for(int k=-1;k<=1;k+=2)Top(s*(24-len*.5f),.29f,k*span*.5f,len,.14f,White);
                }
                for(int k=-1;k<=1;k+=2){
                    B(s*24,.88f,k*1.68f,.12f,1.25f,.12f,White);
                    g.Beam(V(s*24,1.5f,k*1.68f),V(s*25.2f,.3f,k*1.68f),.075f,Steel);
                    B(24*s,.91f,15.5f*k,.064f,1.3f,.064f,White);
                    B(24*s+.19f,1.46f,15.5f*k,.4f,.28f,.055f,Gold);
                    LightTower(32*s,24*k);
                }
                B(24*s,1.5f,0,.12f,.12f,3.48f,White);
                if(Fine){
                    for(int k=-6;k<=6;k++)g.Beam(V(24*s,1.48f,k*.27f),V(25.2f*s,.28f,k*.27f),.035f,Ivory);
                    for(int k=1;k<=5;k++)B((24+k*.23f)*s,1.5f-k*.23f,0,.04f,.04f,3.36f,Ivory);
                }
            }
            for(int i=0;i<48;i++)StandBay(i);
            for(int s=-1;s<=1;s+=2){
                B(0,3.7f,s*30,19,.55f,3.8f,Lead);
                for(int j=-3;j<=3;j++){
                    B(j*2.7f,1.8f,s*28.57f,2.6f,3.3f,.92f,darkEntry);
                    B(j*2.7f,3.22f,s*29.05f,2.45f,.15f,.08f,Light);
                    if(Fine)for(int k=-1;k<=1;k++)
                        B(j*2.7f+k*1.15f,1.65f,s*29.08f,.085f,3,.08f,Steel);
                }
                B(0,3.75f,s*31.82f,19,.19f,.1f,Light);
                for(int j=-3;j<=3;j++)B(j*2.8f,1.82f,s*31.4f,.24f,3.6f,.24f,Steel);
                B(0,5.4f,s*29.1f,17,2.6f,.6f,C(0x122d46));
                for(int j=-1;j<=1;j+=2){
                    B(7*j,5.4f,s*29.43f,1.1f,1.9f,.1f,Teal);
                    B(34.7f*s,9,3*j,.24f,4,.24f,Steel);
                }
                B(34.4f*s,9,0,.4f,3.2f,8,Lead);
                B(34.15f*s,9,0,.1f,2.75f,7.6f,C(0x132632));
                for(int j=-1;j<=1;j+=2)B(34*s,9,j*2.7f,.08f,2,1.65f,j<0?Blue:Red);
            }
            StoreSign(0,5.4f,-29.44f,"CITY ARENA",.31f);
        }

        void MarkArc(float x,float z,float radius,float start,float end,int steps){
            for(int j=0;j<steps;j++){
                float a=Lerp(start,end,j/(float)steps),b=Lerp(start,end,(j+1f)/steps);
                g.Quad(V(x+Cos(a)*(radius-.075f),.3f,z+Sin(a)*(radius-.075f)),
                       V(x+Cos(b)*(radius-.075f),.3f,z+Sin(b)*(radius-.075f)),
                       V(x+Cos(b)*(radius+.075f),.3f,z+Sin(b)*(radius+.075f)),
                       V(x+Cos(a)*(radius+.075f),.3f,z+Sin(a)*(radius+.075f)),White);
            }
        }

        void StandBay(int i){
            int n=i+1;
            var steel=C(0x536573);var dark=C(0x18354b);
            var mesh=g;
            void Band(float r,float h,float R,float H,Color32 c){
                mesh.Quad(Bowl(i,r,h),Bowl(n,r,h),Bowl(n,R,H),Bowl(i,R,H),c);
            }
            // Perimeter glazing and inclined concrete buttresses.
            Band(18,3.6f,17,.08f,i%3==1?dark:Glass);
            Band(18.1f,4,18.1f,3.5f,Ivory);
            Band(18.55f,8.6f,18,4,C(0x284760));
            Band(18.65f,8.7f,18.6f,8.3f,Steel);
            g.Beam(Bowl(i,17.25f,.1f),Bowl(i,19,9.2f),.45f,Stone);
            if(Fine)for(int j=1;j<4;j++){
                float t=j*.25f;
                g.Beam(Vector3.Lerp(Bowl(i,18.17f,4),Bowl(n,18.17f,4),t),
                       Vector3.Lerp(Bowl(i,18.7f,8.4f),Bowl(n,18.7f,8.4f),t),.16f,Steel);
            }
            Band(7.6f,.08f,7.6f,1.16f,i%4==0?Coral:i%4==1?Ivory:Teal);
            Band(7.6f,1.16f,8,1.16f,Concrete);
            int rows=Fine?12:6;
            for(int row=0;row<rows;row++){
                bool upper=row>=rows/2;
                float step=12f/rows,r=8+row*.72f*step+(upper?1:0),y=1.2f+row*.55f*step+(upper?1.25f:0);
                var seat=(i/2)%3==0?C(0x2269a1):i%3==0?C(0x64b4c7):C(0x328bb0);
                if(row==rows/2-1||row==rows-1)seat=Ivory;
                if(upper&&row<rows/2+2&&i%6==1)seat=dark;
                Band(r,y,r,y+.55f*step,Shade(seat,.67f));
                Band(r,y+.55f*step,r+.72f*step,y+.55f*step,seat);
                if(Fine){
                    var a=Bowl(i,r,y+.55f*step);var b=Bowl(n,r,y+.55f*step);
                    var c=Bowl(i,r+.72f,y+.55f*step);var e=Bowl(n,r+.72f,y+.55f*step);
                    for(int j=0;j<8;j++){
                        float u=j*.125f;
                        var l=Vector3.Lerp(c,e,u+.008f);var h=Vector3.Lerp(c,e,u+.115f);
                        if(j==0&&i%2==0){
                            var lift=Vector3.up*.025f;
                            g.Quad(a+lift,Vector3.Lerp(a,b,.125f)+lift,h+lift,l+lift,Stone);
                        }else if(!seat.Equals(dark)){
                            var lift=Vector3.up*.42f;
                            l=Vector3.Lerp(l,Vector3.Lerp(a,b,u+.008f),.24f);
                            h=Vector3.Lerp(h,Vector3.Lerp(a,b,u+.115f),.24f);
                            g.Quad(l,h,h+lift,l+lift,Shade(seat,.82f+.06f*((i+j*7+row)%5)));
                        }
                    }
                }
            }
            Band(12.32f,4.5f,13.32f,4.5f,Concrete);
            Band(13.32f,4.5f,13.32f,5.75f,dark);
            Band(13.27f,5.5f,13.27f,5.72f,Light);
            Band(17.64f,9.05f,18.55f,9.05f,Steel);
            Band(18.55f,9.05f,18.55f,10.25f,Glass);
            // Folded roof panels rise along the touchlines. The soffit,
            // perimeter fascia and exposed trusses also read from street level.
            float rise=1.7f*Pow(Abs(Bowl(i,12,0).z)/23,3);
            float next=1.7f*Pow(Abs(Bowl(n,12,0).z)/23,3);
            var a0=Bowl(i,13.8f,10.9f+rise);var b0=Bowl(n,13.8f,10.9f+next);
            var a1=Bowl(i,19.2f,10.3f+rise);var b1=Bowl(n,19.2f,10.3f+next);
            var ridge=(a0+b0+a1+b1)*.25f+Vector3.up*.54f;
            g.Tri(a0,b0,ridge,Ivory);g.Tri(b0,b1,ridge,C(0xd9e2e5));
            g.Tri(b1,a1,ridge,White);g.Tri(a1,a0,ridge,C(0xbeced7));
            g.Quad(a1,b1,b0,a0,Steel);
            g.Quad(a1,b1,b1-Vector3.up*.94f,a1-Vector3.up*.94f,steel);
            g.Beam(a0,b0,.23f,White);g.Beam(a1,b1,.29f,Ivory);
            var sill=Bowl(i,18.54f,8.58f);var end=Bowl(n,18.54f,8.58f);
            g.Quad(sill,a1-Vector3.up*.45f,b1-Vector3.up*.45f,end,dark);
            g.Quad(end,b1-Vector3.up*.45f,a1-Vector3.up*.45f,sill,Glass);
            g.Beam(Bowl(i,18.64f,8.6f),a1,.25f,Steel);
            if(Fine){
                g.Beam(a0,a1,.16f,steel);
                g.Beam(Bowl(i,18.55f,9),a0,.13f,Steel);
                g.Beam(a0-Vector3.up*.22f,b0-Vector3.up*.22f,.11f,Light);
            }
        }

        void LightTower(float x,float z){
            for(int i=-1;i<=1;i+=2){
                g.Beam(V(x+i*.9f,0,z),V(x+i*.4f,20,z),.26f,Steel);
                if(Fine)for(int k=0;k<4;k++)g.Beam(V(x+i*.5f,12+2*k,z),V(x-i*.5f,14+2*k,z),.11f,Lead);
            }
            B(x,20.5f,z,5.5f,2.4f,.38f,Lead);
            for(int j=-3;j<=3;j++)for(int k=-1;k<=1;k++)
                B(x+j*.75f,20.5f+k*.75f,z-Sign(z)*.25f,.62f,.61f,.22f,C(0xfff7d8,245));
        }
    }
}
