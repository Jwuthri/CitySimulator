using UnityEngine;
using static Haven.Geo;
namespace Haven
{
    internal readonly partial struct Lot
    {
        static readonly Color32[] Clapboard={C(0xf4b495),C(0x91c7bc),C(0x9bbfdd),C(0xffdc8b),C(0xcaa8bd),C(0xdce2a1)};
        static readonly Color32[] Brick={C(0xb57055),C(0x9d5b47),C(0xb88261),C(0x9e6042),C(0xc38a77)};
        void Rowhouse(bool pacific)
        {
            Yard(pacific?Lawn:Paving);
            const int count=2;
            float width=pacific?6.3f:7.36f;
            float step=pacific?7.05f:7.62f;
            const float front=4.48f;
            for(int u=0;u<count;u++){
                float x=(u-.5f)*step;
                int floors=pacific?2+Pick(335+u,2):3+Pick(422+u,2);
                float height=1.07f+2.98f*floors;
                Color32 body=pacific?Clapboard[Pick(70+u,Clapboard.Length)]:Brick[Pick(331+u,Brick.Length)];
                var trim=pacific?Ivory:C(0xe0be95);
                var cornice=pacific?White:Pine;
                var o=V(x,0,.72f);
                B(x,height*.5f,.72f,width,height,10.4f,body);
                B(x,.54f,.72f,width+.18f,1.04f,10.65f,Stone);
                B(x,height,.72f,width+.38f,.46f,10.77f,cornice);
                for(int j=0;j<floors;j++){
                    float y=1.08f+j*2.98f;
                    Glaze(o,2,5.2f,width-.43f,y+.52f,1.92f,3,.59f,u*30+j);
                    Glaze(o,u==0?3:1,width*.5f,9.42f,y+.52f,1.86f,3,.56f,55+j);
                    for(int a=-1;a<=1;a++){
                        float dx=x+a*width*.304f;
                        bool door=a==-1&&j==0;
                        float inset=pacific&&a> -1?.77f:0;
                        float z=-front-inset;
                        if(inset>0)B(dx,y+1.45f,z+.36f,2,2.93f,.92f,body);
                        B(dx,y+1.49f,z-.15f,1.46f,door?2.73f:2.12f,.16f,trim);
                        B(dx,y+1.45f,z-.24f,1.19f,door?2.56f:1.92f,.09f,door?accent:Pane(210+u+j+a));
                        if(Fine){
                            B(dx,y+1.81f,z-.3f,1.28f,.09f,.09f,trim);
                            B(dx,y+2.62f,z-.22f,1.64f,.16f,.33f,trim);
                        }
                    }
                    B(x,y+2.82f,-front-.12f,width+.1f,.19f,.49f,cornice);
                    if(pacific)B(x+.96f,y+2.9f,-front-.6f,4.21f,.23f,1.28f,trim);
                }
                float left=x-width*.5f,right=x+width*.5f;
                if(pacific){
                    float ridge=height+2.69f;
                    g.Tri(V(left,height,-4.71f),V(x,ridge,-4.71f),V(right,height,-4.71f),body);
                    g.Tri(V(right,height,6.1f),V(x,ridge,6.1f),V(left,height,6.1f),body);
                    for(int side=-1;side<=1;side+=2){
                        float eave=x+(width*.5f+.25f)*side;
                        var a=V(eave,height,-4.89f);var b=V(x,ridge,-4.89f);
                        var c=V(x,ridge,6.15f);var d=V(eave,height,6.15f);
                        if(side<0)g.Quad(a,d,c,b,Steel);else g.Quad(a,b,c,d,Steel);
                        g.Beam(a,b,.23f,trim);
                    }
                    B(x,height+.99f,-4.81f,1.2f,1.13f,.21f,trim);
                    B(x,height+.99f,-4.95f,.85f,.92f,.12f,Glass);
                }else{
                    B(x,height+.24f,-4.56f,width+.2f,.48f,.81f,Pine);
                    B(x+2.25f,height+.76f,4.45f,.87f,1.49f,1.19f,body);
                    B(x,height+.34f,1.35f,width-.38f,.21f,8.89f,Lead);
                    if(Fine)for(int t=-4;t<=4;t++)B(x+t*.8f,height-.26f,-4.76f,.28f,.58f,.39f,Pine);
                }
                float stair=x-width*.304f;
                for(int s=0;s<5;s++)B(stair,.116f*(5-s),-5.14f-.41f*s,1.84f,.23f*(5-s),.51f,Stone);
                for(int a=-1;a<=1;a+=2)g.Beam(V(stair+a*.89f,2.06f,-4.86f),V(stair+a*.89f,.97f,-7.12f),.11f,Pine);
                Tree(x+1.64f,-6.7f,4.47f,562+u);
            }
        }
    }
}
