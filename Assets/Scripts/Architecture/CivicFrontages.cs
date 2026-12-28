using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // One survey determines the shell, floor cutaways and the entrance.
        internal void CivicBlock(Tile t){
            var plate=FloorPlan.CompactPlate(t,seed);
            var r=plate.body;
            CivicColours(t,out var wall,out var band);
            bool school=t.kind==Kind.School;
            float door=Min(4.8f,r.width*.42f),front=r.yMin;
            Yard(school?Lawn:Paving);
            Top(0,.052f,r.center.y,r.width+.68f,r.height+.61f,Stone);
            Top(0,.057f,(front-8)*.5f,door+.76f,front+8,Paving);
            Wing(t,0,r.center.y,r.width,r.height,plate.floors,plate.pitch,wall,band,true,0,r.width,door);
            CivicDoor(t,0,front,door,plate.floors*plate.pitch,band);
            if(!Fine)return;
            for(int s=-1;s<=1;s+=2){
                float x=s*5.23f;
                if(school){
                    Top(x,.061f,front-1.16f,4.16f,2.16f,Paving);
                    Bench(V(x,.062f,front-.97f),0);
                    Tree(x,-6.41f,4.2f,922+s);
                    B(x,.29f,-7.54f,4.48f,.51f,.31f,wall);
                    B(x,.56f,-7.54f,4.55f,.09f,.37f,Stone);
                    for(int k=-6;k<=6;k++)B(x+k*.34f,.95f,-7.54f,.046f,.8f,.046f,band);
                    B(x,1.34f,-7.54f,4.26f,.069f,.062f,band);
                }else{
                    Planter(x,.06f,front-.98f,2.87f,1.1f);
                    B(x,.74f,-6.81f,1.25f,1.38f,.28f,band);
                    B(x,1.57f,-6.81f,1.25f,.92f,.31f,Teal);
                    B(x,1.57f,-6.98f,.68f,.19f,.05f,White);
                    B(x,1.57f,-6.98f,.19f,.68f,.05f,White);
                    for(int k=0;k<3;k++)B(x,.57f+k*.15f,-6.96f,.81f,.063f,.04f,Stone);
                }
            }
        }

        void CivicColours(Tile t,out Color32 wall,out Color32 band){
            bool ward=t.kind==Kind.Clinic;
            wall=ward?C(0xe4ece8):Pick(921,2)==0?C(0xb66248):C(0xd68b58);
            band=ward?Pick(920,2)==0?C(0x166876):C(0x305477):C(0x374754);
            t.style.Colours(ref wall,ref band);
        }

        void CivicWindows(Tile t,Vector3 o,int face,float r,float center,float span,int floor,float pitch,Color32 band){
            if(span<1)return;
            bool ward=t.kind==Kind.Clinic;
            int count=Max(1,RoundToInt(span/(ward?3.6f:2.86f)));
            float step=(span-.27f)/count,y=pitch*floor;
            float sill=ward?.84f:.64f,h=pitch-sill-.57f;
            Panel(o,face,center,y+sill+h*.5f,r+.024f,span-.25f,h+.23f,band);
            for(int i=0;i<count;i++){
                float u=center+step*(i-(count-1)*.5f);
                float w=step-(ward?.14f:.27f);
                Window(o,face,u,y+sill+h*.5f,r+.05f,w,h,Pane(912+floor*59+face*31+i));
                if(!Fine)continue;
                Panel(o,face,u,y+sill+h*.72f,r+.083f,w,.064f,White);
                Panel(o,face,u-w*.16f,y+sill+h*.5f,r+.087f,.065f,h,White);
                if(!ward)Trim(o,face,u-step*.5f,y+pitch*.5f,r+.18f,.14f,pitch,.39f,Stone);
            }
            if(!Fine)return;
            Trim(o,face,center,y+pitch-.43f,r+.19f,span-.09f,.13f,.43f,ward?band:Gold);
            Trim(o,face,center,y+sill-.14f,r+.1f,span-.11f,.12f,.21f,ward?Steel:Stone);
            if(ward)Panel(o,face,center,y+.24f,r+.04f,span-.26f,.076f,Steel);
        }

        void CivicDoor(Tile t,float x,float front,float w,float height,Color32 band){
            if(height>5.4f&&!t.wings.Custom){
                Portal(t,x,front,w,height,band);
                if(t.kind!=Kind.School||w<2.3f)return;
                var p=V(x,height-1.33f,front-.67f);
                B(x,p.y,front-.41f,1.94f,1.94f,.48f,band);
                for(int i=0;i<24;i++){
                    float a=i*PI/12,b=(i+1)*PI/12;
                    var v=V(Sin(a),Cos(a),0);
                    g.Tri(p,p+v*.84f,p+V(Sin(b),Cos(b),0)*.84f,Ivory);
                    if(Fine&&(i&1)==0)g.Beam(p+v*.67f-Vector3.forward*.02f,p+v*.79f-Vector3.forward*.02f,.046f,Dark);
                }
                g.Beam(p,p+V(-.38f,.21f,-.04f),.082f,Ink);
                g.Beam(p,p+V(.13f,.62f,-.04f),.063f,Ink);
                return;
            }
            // Shallow hood fits a one-storey site or a hand-drawn wing.
            B(x,1.38f,front-.045f,w,2.76f,.17f,band);
            if(Fine)Lobby(x,front-.14f,.06f,w*.85f,Steel);
            else Panel(V(x,0,front),0,0,1.34f,.16f,w*.84f,2.58f,Glass);
            float depth=t.wings.Custom?.85f:1.82f;
            B(x,2.87f,front-depth*.5f,w+.28f,.43f,depth,band);
            if(Fine&&w>2.45f)StoreSign(x,2.87f,front-depth-.012f,t.kind==Kind.Clinic?"CLINIC":"SCHOOL",.071f);
        }
    }
}
