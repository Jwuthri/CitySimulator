using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        static readonly Color32 Cut=C(0x233840),Stone=C(0xd7d6cd),Plaster=C(0xf4eddc),Pane=C(0x87c3d0),
            Trace=C(0x4ae2bd,194),Glow=C(0xffda85,202),Azure=C(0x3485af);
        void BuildStorey()
        {
            g.Clear();
            var b=plan.Bounds;var hall=plan.Hall;
            // Low, detached model plinth and a drafting surface under the cut.
            g.Box(0,-10,0,540,.1f,540,C(0x102433,255));
            if(plan.Surveyed!=null){SurveyStorey();g.Write(shell);return;}
            if(eyeLevel){
                // Restore the ceiling and fittings omitted by the cutaway.
                float ceiling=Max(2.43f,plan.Pitch-.16f);
                float end=plan.Lift?plan.Stairs.yMin:b.yMax;
                g.Box(b.center.x,ceiling,(b.yMin+end)*.5f,b.width,.11f,end-b.yMin,Plaster);
                int rows=Clamp(CeilToInt((end-b.yMin)/3.8f),1,24),cols=Clamp(CeilToInt(b.width/4.4f),1,20);
                for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
                    float x=b.xMin+(i+.5f)*b.width/cols,z=Lerp(b.yMin,end,(j+.5f)/rows);
                    g.Box(x,ceiling-.073f,z,1.14f,.048f,.49f,Steel);
                    g.Box(x,ceiling-.104f,z,1.06f,.028f,.41f,C(0xfff3d4,201));
                }
            }
            float rear=plan.Lift?plan.Stairs.yMin:b.yMax;
            Plate(b.xMin,b.xMax,b.yMin,rear);
            if(plan.Lift){
                Rect st=plan.Stairs,el=plan.Elevator;
                Plate(b.xMin,st.xMin,rear,b.yMax);
                Plate(st.xMax,el.xMin,rear,b.yMax);
                Plate(el.xMax,b.xMax,rear,b.yMax);
                Plate(el.xMin,el.xMax,el.yMax,b.yMax);
                Staircase(st);
                Hoistway(el);
                CoreStore(b.xMin,st.xMin,rear,b.yMax);
                CoreStore(el.xMax,b.xMax,rear,b.yMax);
            }
            // A carpet runner leads from the vestibule to the cross corridor.
            g.Box(0,.011f,hall.center.y,hall.width-.092f,.024f,hall.height,C(0x638087));
            g.Box(0,.026f,hall.center.y,hall.width-.462f,.011f,hall.height,C(0x406574));
            for(int s=-1;s<=1;s+=2){
                g.Box(s*(hall.width*.5f-.283f),.038f,hall.center.y,.023f,.008f,hall.height,Glow);
                for(int j=0;j<2;j++){
                    float z=j==0?hall.yMin:hall.yMax;
                    if(j!=0&&!plan.Lift)continue;
                    WallX(s*(hall.xMax+b.xMax)*.5f,z,b.xMax-hall.xMax,.81f);
                }
                float x=b.xMax*s;
                EdgeWindows(x,plan.Lobby.yMin,hall.yMin);
                if(plan.Lift)EdgeWindows(x,hall.yMax,b.yMax);
                float halfDoor=level==0?.9f:0;
                float jamb=(level==0?plan.Entrance.x:0)+s*halfDoor;
                WallX((s*b.xMax+jamb)*.5f,b.yMin,b.xMax-jamb*s,.42f);
            }
            WallX(0,b.yMax,b.width,1.17f);
            for(int i=0;i<plan.Rooms.Length;i++){
                var r=plan.Rooms[i];
                var box=r.Bounds;
                if(i>1)WallX(box.center.x,box.yMin,box.width,.77f);
                EdgeWindows(r.Door.x<0?b.xMin:b.xMax,box.yMin,box.yMax);
                RoomFrame(r,i==chosenRoom);
                if(i!=chosenRoom)RoomSlider(r,0);
                Furnish(r,plan.Use(level,i),i==chosenRoom);
            }
            Vestibule();
            if(platform&&level==0)LobbyLift();
            g.Write(shell);
        }

        void Plate(float left,float right,float front,float back)
        {
            if(right<=left||back<=front)return;
            float x=(left+right)*.5f,z=(front+back)*.5f;
            g.Box(x,-.181f,z,right-left,.35f,back-front,Cut);
            g.Box(x,-.079f,z,right-left,.159f,back-front,Stone);
        }
        void WallX(float x,float z,float width,float h)
        {
            if(eyeLevel)h=plan.Pitch;
            g.Box(x,h*.5f,z,width,h,.142f,Plaster);
            g.Box(x,.097f,z,width,.164f,.173f,Walnut);
            g.Box(x,h,z,width+.009f,.069f,.166f,Cut);
        }
        void EdgeWindows(float x,float lo,float hi)
        {
            float w=hi-lo,z=(hi+lo)*.5f;
            g.Box(x,.296f,z,.163f,.592f,w,Plaster);
            g.Box(x,.616f,z,.204f,.079f,w,Oak);
            int bays=Clamp(RoundToInt(w/2.7f),1,9);
            for(int j=0;j<bays;j++){
                float span=w/bays,center=lo+(j+.5f)*span;
                if(eyeLevel){
                    g.Box(x,1.65f,center,.074f,1.27f,span-.04f,Pane);
                    g.Box(x,1.66f,center,.13f,1.31f,.058f,Cloud);
                    g.Box(x,1.66f,lo+j*span,.174f,1.32f,.144f,Cut);
                    g.Box(x,2.24f,center,.145f,.12f,span,Cut);
                    g.Box(x,2.3f+(plan.Pitch-2.3f)/2,center,.135f,Max(.02f,plan.Pitch-2.3f),span,Plaster);
                }
                g.Box(x,.86f,center,.068f,.433f,span-.113f,Pane);
                g.Box(x,.939f,center,.079f,.101f,span-.102f,C(0xc1e2e3));
                g.Box(x,.85f,center,.11f,.45f,.031f,Cloud);
                g.Box(x,.86f,lo+j*span,.16f,.458f,.148f,Cut);
            }
            g.Box(x,1.098f,z,.168f,.073f,w,Cut);
        }
        void RoomFrame(FloorRoom r,bool chosen)
        {
            float x=r.Door.x,z=r.Door.z;
            float edge=(r.Bounds.height-FloorPlan.RoomDoorWidth)*.5f;
            for(int s=-1;s<=1;s+=2){
                float dz=z+s*(.56f+edge*.5f);
                if(eyeLevel){
                    g.Box(x,(plan.Pitch+.94f)*.5f,dz,.149f,plan.Pitch-.94f,edge,Plaster);
                    g.Box(x,1.7f,z+s*.608f,.217f,.86f,.096f,Walnut);
                    g.Box(x,2.13f+(plan.Pitch-2.13f)*.5f,z+s*.28f,.16f,plan.Pitch-2.13f,.56f,Plaster);
                }
                g.Box(x,.47f,dz,.149f,.94f,edge,Plaster);
                g.Box(x,.13f,dz,.167f,.236f,edge,Steel);
                g.Box(x,.946f,dz,.17f,.058f,edge,Cut);
                g.Box(x,.645f,z+s*.608f,.217f,1.29f,.096f,Walnut);
                g.Box(x,1.309f,z+s*.608f,.221f,.052f,.102f,chosen?Trace:Maple);
            }
            g.Box(x,.025f,z,.219f,.047f,1.119f,chosen?Trace:Maple);
            float toward=-r.Side;
            g.Box(x+.09f*toward,.694f,z-.803f,.057f,.18f,.247f,Cut);
            g.Box(x+.12f*toward,.701f,z-.803f,.025f,.068f,.157f,chosen?Trace:Glow);
        }
        void RoomSlider(FloorRoom r,float opening)
        {
            float x=r.Door.x,z=r.Door.z;
            for(int s=-1;s<=1;s+=2){
                float dz=z+s*(.282f+.569f*opening);
                if(eyeLevel){
                    g.Box(x,1.66f,dz,.065f,.95f,.55f,Oak);
                    g.Box(x,1.68f,dz,.08f,.65f,.386f,Pane);
                }
                g.Box(x,.585f,dz,.062f,1.148f,.552f,Oak);
                g.Box(x,.82f,dz,.071f,.455f,.392f,Pane);
                g.Box(x,.596f,dz,.076f,.041f,.425f,Maple);
                g.Box(x,.512f,dz-s*.183f,.12f,.239f,.033f,Gold);
                g.Box(x,1.176f,dz,.08f,.047f,.552f,Walnut);
            }
        }
        void Vestibule()
        {
            var lob=plan.Lobby;
            float z=lob.center.y,x=lob.xMax;
            float door=level==0?plan.Entrance.x:0;
            for(int j=-1;j<=1;j+=2){
                // Reserve the full entry-to-corridor segment, including
                // the elbow in a wing with an off-centre exterior door.
                float clear=Max(0,j*door);
                if(x-clear>1.22f)Planter(j*(x-.412f),.01f,z,.962f);
                if(x-clear<3.445f)continue;
                float left=j*Min(x-1.636f,clear+3.457f);
                g.Box(left,.207f,z,1.702f,.36f,.581f,Walnut);
                for(int k=-1;k<=1;k++){
                    float a=left+k*.554f;
                    Slab(a,.386f,z,.551f,.117f,.607f,.054f,j<0?Sea:Denim);
                    Slab(a,.488f,z+.239f,.551f,.412f,.115f,.036f,j<0?Sea:Denim);
                }

            }
            if(level==0){
                float edge=lob.yMin;
                g.origin=new Vector3(door,0,0);
                for(int s=-1;s<=1;s+=2){
                    g.Box(.989f*s,.736f,edge,.179f,1.47f,.217f,Cut);
                    g.Box(.989f*s,1.488f,edge,.181f,.044f,.218f,Trace);
                }
                g.Box(0,.019f,z,1.673f,.034f,Min(1.11f,lob.height-.12f),Sea);
                for(int j=-5;j<=5;j++)g.Box(.144f*j,.038f,z,.055f,.009f,.941f,Ink);
                g.Box(0,-.093f,edge-.788f,2.162f,.179f,1.584f,Cloud);
                for(int j=-1;j<=1;j+=2){
                    g.Box(j*1.081f,-.013f,edge-.794f,.067f,.128f,1.591f,Cut);
                    g.Box(j*1.081f,.057f,edge-.796f,.049f,.019f,1.582f,Glow);
                }
                g.origin=Vector3.zero;
                if(Abs(door)>1.53f){
                    for(int s=-1;s<=1;s+=2)g.Box(door*.5f,.017f,z+s*.383f,Abs(door),.013f,.038f,Sea);
                }
            }
            for(int i=1;i<CeilToInt(lob.height/.69f);i++)
                g.Box(0,.004f,lob.yMin+i*.69f,lob.width,.007f,.014f,Steel);
        }
        void Staircase(Rect r)
        {
            float baseY=level==plan.Floors-1?-plan.Pitch:0;
            float z=plan.FlightEnd;
            g.Box(r.center.x,baseY-.11f,r.center.y,r.width,.216f,r.height,Cut);
            float tread=plan.Tread,step=plan.Riser;
            var nosing=usingLift?Maple:Glow;
            for(int n=0;n<2;n++){
                float x=n==0?plan.LeftFlight:plan.RightFlight;
                int dir=n==0?1:-1;
                float start=n==0?r.yMin:z;
                float y=baseY+n*plan.Pitch*.5f;
                for(int j=0;j<plan.Steps;j++){
                    float depth=start+dir*tread*(j+.5f),top=y+(j+1)*step;
                    g.Box(x,top-step*.66f,depth,r.width*.5f-.026f,step*1.32f,tread+.008f,Walnut);
                    g.Box(x,top-.034f,depth,r.width*.5f-.017f,.073f,tread+.02f,Maple);
                    g.Box(x,top+.008f,depth-dir*tread*.376f,r.width*.5f-.087f,.017f,.023f,nosing);
                }
                for(int side=-1;side<=1;side+=2){
                    float rail=x+side*(r.width*.25f-.054f);
                    var a=new Vector3(rail,y+.839f,start);
                    var b=new Vector3(rail,y+plan.Pitch*.5f+.839f,start+dir*tread*plan.Steps);
                    g.Beam(a,b,.065f,Sea);
                    g.Beam(a-Vector3.up*.351f,b-Vector3.up*.351f,.028f,Steel);
                    for(int j=0;j<=plan.Steps;j++){
                        if(j%2!=0&&j!=plan.Steps)continue;
                        var p=Vector3.Lerp(a,b,j/(float)plan.Steps);
                        g.Beam(p,p-Vector3.up*.92f,.033f,Ink);
                    }
                }
            }
            float mid=baseY+plan.Pitch*.5f;
            g.Box(r.center.x,mid-.083f,(z+r.yMax)*.5f,r.width,.165f,r.yMax-z,Oak);
            WallRail(r.xMin,r.xMax,r.yMax-.071f,mid);
            for(int s=-1;s<=1;s+=2){
                float x=s<0?r.xMin:r.xMax;
                g.Box(x,mid+.412f,(z+r.yMax)*.5f,.046f,.853f,r.yMax-z,Steel);
            }
        }
        void WallRail(float left,float right,float z,float y)
        {
            g.Box((left+right)*.5f,y+.823f,z,right-left,.074f,.072f,Sea);
            for(int i=0;i<=6;i++)g.Box(Lerp(left,right,i/6f),y+.409f,z,.038f,.818f,.036f,Steel);
        }
        void Hoistway(Rect r)
        {
            float x=r.center.x,z=r.yMin;
            g.Box(x,-plan.Pitch-.141f,r.center.y,r.width,.236f,r.height,Ink);
            for(int s=-1;s<=1;s+=2){
                g.Box(x+s*1.203f,.69f,r.center.y,.116f,1.741f,r.height,Steel);
                g.Box(x+s*.947f,.809f,z,.637f,1.615f,.122f,Ink);
                g.Box(x+s*.689f,.821f,z-.062f,.112f,1.643f,.047f,Steel);
                g.Box(x+s*.707f,1.672f,z,.164f,.081f,.175f,usingLift?Trace:Glow);
                g.Box(x+s*1.145f,1.15f,r.yMax-.113f,.119f,2.34f,.102f,Ink);
                g.Box(x+s*1.145f,1.15f,r.yMax-.042f,.041f,2.318f,.029f,Gold);
            }
            g.Box(x+.942f,.714f,z-.092f,.214f,.325f,.077f,Steel);
            g.Box(x+.942f,.774f,z-.14f,.099f,.09f,.047f,Trace);
            g.Box(x+.942f,.643f,z-.14f,.099f,.09f,.047f,Glow);
            g.Box(x,.029f,z,1.284f,.05f,.182f,Gold);
        }
        void BuildLift()
        {
            lining.enabled=plan.Lift;
            if(!plan.Lift)return;
            var r=plan.Elevator;
            g.Clear();
            float x=r.center.x,z=r.center.y;
            g.Box(x,-.079f,z,2.263f,.182f,2.33f,Ink);
            g.Box(x,.012f,z,2.127f,.022f,2.22f,Gold);
            g.Box(x,.021f,z,2.018f,.024f,2.107f,Sea);
            for(int i=-1;i<=1;i++){
                g.Box(x+i*.714f,1.064f,r.yMax-.113f,.707f,2.123f,.101f,Steel);
                g.Box(x+i*.714f,1.411f,r.yMax-.175f,.603f,1.003f,.032f,Pane);
            }
            g.Box(x,.799f,r.yMax-.254f,1.928f,.054f,.052f,Gold);
            g.Box(x,2.107f,r.yMax-.16f,2.128f,.095f,.126f,Light);
            for(int s=-1;s<=1;s+=2){
                g.Box(x+s*1.073f,.427f,z,.067f,.904f,2.227f,Ink);
                g.Box(x+s*1.073f,.897f,z,.094f,.069f,2.243f,Gold);
            }
            g.Write(tunnel);
        }
        void UpdateDoors(IndoorPose pose)
        {
            if(entry==pose.EntryOpen&&open==pose.RoomOpen&&liftOpen==pose.DoorOpen)return;
            entry=pose.EntryOpen;open=pose.RoomOpen;liftOpen=pose.DoorOpen;
            g.Clear();
            if(chosenRoom>=0&&chosenRoom<plan.RoomCount(level))RoomSlider(plan.Rooms[chosenRoom],open);
            for(int s=-1;s<=1;s+=2){
                if(level==0){
                    // Retract into the pocket, clipping the hidden edge where
                    // the exterior door sits close to a corner.
                    float inner=.008f+.932f*entry;
                    float span=Min(.884f,(s>0?plan.Bounds.xMax:-plan.Bounds.xMin)-plan.Entrance.x*s-inner-.081f);
                    if(span<.01f)continue;
                    float x=plan.Entrance.x+s*(inner+span*.5f);
                    float z=plan.Entrance.z;
                    g.Box(x,.621f,z,span,1.257f,.082f,Sea);
                    g.Box(x,.731f,z,Max(.04f,span-.115f),.926f,.098f,Pane);
                    g.Box(x,.74f,z,span-.02f,.06f,.115f,White);
                    g.Box(x-(span*.5f-.10f)*s,.652f,z,.037f,.353f,.141f,Gold);
                }
                if(plan.Lift){
                    var r=plan.Elevator;
                    float x=r.center.x+s*(.316f+.632f*liftOpen);
                    g.Box(x,.767f,r.yMin+.027f,.619f,1.472f,.072f,Steel);
                    g.Box(x,1.179f,r.yMin-.028f,.453f,.327f,.037f,Pane);
                    g.Box(x,.317f,r.yMin-.012f,.606f,.083f,.019f,Ink);
                }
            }
            g.Write(doorLeaves);
        }
    }
}
