using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    // A renderer and its street actors must agree on the actual opening,
    // including the detected sill in a perspective-corrected photo.
    internal static class StudioRooms
    {
        internal static Rect Window(PhotoFacade side,float width,float height){
            if(!side.rooms)return default;
            Rect best=default;
            float score=float.MaxValue;
            void Consider(float x,float y,float w,float h){
                if(w<.86f||h<1.05f)return;
                float rank=Abs(x+w*.5f-width*.5f)+Abs(y-3.75f)*2;
                if(rank>=score)return;
                best=new Rect(x,y,w,h);score=rank;
            }
            if(side.plan!=null){
                foreach(var p in side.plan.parts){
                    if(p.kind!="window"&&p.kind!="arched_window"&&p.kind!="storefront")continue;
                    float cell=width*(p.right-p.left)/1000f/p.count;
                    float w=p.count==1?cell:cell*.7f,h=height*(p.top-p.bottom)/1000f;
                    if(p.kind=="arched_window")h-=Min(h*.39f,w*.48f);
                    for(int i=0;i<p.count;i++)Consider(width*p.left/1000f+i*cell+(cell-w)*.5f,height*p.bottom/1000f,w,h);
                }
            }else if(side.relief){
                float bay=width/side.columns,story=height/side.rows;
                for(int row=0;row<side.rows;row++)for(int col=0;col<side.columns;col++){
                    float l=.22f,r=.78f,s=.20f,t=.83f;
                    if(side.openings?.Length==side.columns*side.rows*4){
                        int i=4*(row*side.columns+col);
                        l=side.openings[i]/255f;r=side.openings[i+1]/255f;
                        s=side.openings[i+2]/255f;t=side.openings[i+3]/255f;
                    }
                    if(s>.01f)Consider((col+l)*bay,(row+s)*story,(r-l)*bay,(t-s)*story);
                }
            }
            return best;
        }
        internal static bool Match(Rect r,float x,float y)=>r.width>0&&Abs(r.x-x)<.003f&&Abs(r.y-y)<.003f;
        internal static float Floor(Rect r)=>Max(.035f,r.y-Min(.66f,Max(.1f,2.05f-r.height)));
    }

    public static partial class MappedArt
    {
        static void Furnish(Geo g,Vector3 origin,Vector3 along,Rect window){
            float w=window.width,baseY=StudioRooms.Floor(window),h=window.yMax-baseY+.18f;
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var back=-Right(along);
            var start=origin+along*window.center.x+Vector3.up*baseY;
            void Item(float x,float y,float z,float a,float b,float d,int rgb,byte lit=0){
                g.Box(start+along*x+Vector3.up*y+back*z,new Vector3(a,b,d),C(rgb,lit),yaw);
            }
            // Recessed plaster shell, walnut floor and a reading nook.
            Item(0,h*.5f,2.32f,w+.22f,h,.09f,0xd2b18e,112);
            Item(0,-.045f,1.16f,w+.2f,.09f,2.34f,0x895438);
            Item(0,h,1.16f,w+.2f,.08f,2.34f,0xe6d2ac);
            for(int i=-1;i<=1;i+=2)Item(i*(w*.5f+.04f),h*.5f,1.16f,.08f,h,2.34f,0xb8977b);
            Item(-w*.12f,.26f,1.8f,w*.62f,.43f,.68f,0x46605c);
            Item(-w*.12f,.64f,2.06f,w*.64f,.54f,.18f,0x486f6b);
            Item(-w*.12f,.5f,1.76f,w*.6f,.13f,.46f,0x71938b);
            Item(-w*.28f,.73f,1.87f,w*.19f,.31f,.14f,0xe9ae64);
            Item(-w*.14f,h*.69f,2.23f,w*.42f,h*.33f,.06f,0x573327);
            Item(-w*.14f,h*.69f,2.18f,w*.38f,h*.29f,.05f,0x52727a);
            Item(-w*.19f,h*.7f,2.14f,w*.2f,h*.14f,.04f,0xf2ad6c);
            Item(w*.32f,.77f,1.73f,.045f,1.54f,.045f,0x71452b);
            Item(w*.32f,1.47f,1.73f,Min(.43f,w*.27f),.31f,.39f,0xffda91,243);
            Item(-w*.41f,window.center.y-baseY,.09f,w*.16f,window.height,.07f,0x9b5445);
            Item(-w*.35f,window.center.y-baseY,.05f,w*.04f,window.height,.07f,0xc37e5a);
        }
        static void ShopGraphic(Geo g,PhotoFacade sign,Vector3 origin,Vector3 edge,float height){
            float width=edge.magnitude;
            var along=edge/width;var front=Right(along);
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            float w=Min(width*.8f,8),h=Min(1.02f,height*.22f),y=Min(height*.78f,3.13f);
            if(sign.graphic==1){w=h=Min(1.5f,Min(width*.38f,height*.3f));}
            if(sign.graphic==3){w=width*.93f;h=Min(3.4f,height*.94f);y=h*.5f+.045f;}
            if(sign.graphic==4){w=Min(width*.7f,height*.65f);h=w*.59f;y=height*.66f;}
            var mid=origin+edge*.5f+Vector3.up*y+front*(sign.graphic==3?.34f:.94f);
            g.Box(mid-front*.10f,new Vector3(w+.13f,h+.13f,.18f),C(0x282e32),yaw);
            for(int i=-1;i<=1;i+=2)g.Box(mid+along*(i*w*.34f)-front*.48f,new Vector3(.08f,h*.53f,.95f),C(0x333335),yaw);
            var a=along*(w*.5f);var b=Vector3.up*(h*.5f);
            Color32 UV(byte x,byte y)=>new Color32(x,y,sign.slice,2);
            g.Quad(mid-a-b,mid-a+b,mid+a+b,mid+a-b,UV(0,0),UV(0,255),UV(255,255),UV(255,0));
        }
    }

    public sealed partial class HarborView
    {
        readonly MaterialPropertyBlock indoorMotion=new();
        internal int indoorCount;
        void DrawRooms(float time){
            indoorCount=0;
            foreach(var f in furnished){
                if(!StillPresent(f)||(f.points[0]-cam.transform.position).sqrMagnitude>140*140)continue;
                var main=f.photo.BaseWall();
                if(main==null)continue;
                float h=f.height-f.minHeight;
                if(main.roof==2)h-=Min(3.4f,h*.2f);
                foreach(var side in f.photo.Layers()){
                    if(!side.rooms||side.graphic!=0)continue;
                    PhotoFacade.Facing(f,side.face,out var mid,out var front);
                    if(Vector3.Dot(cam.transform.position-mid,front)<0)continue;
                    float w=PhotoFacade.Width(f,side.face);
                    var r=StudioRooms.Window(side,w,h);
                    if(r.width==0)continue;
                    var along=Vector3.Cross(front,Vector3.up);
                    int seed=f.tile+side.face*71,look=seed%6;
                    if(staffReports!=null&&staffReports.TryResident(f.tile,0,out var resident)){
                        seed=resident.Id;look=StreetActor.Look(resident);
                    }else if(map[f.tile].kind==Kind.Homes)continue;
                    var model=streetLibrary.Citizen(look,seed);
                    if(!model.near)continue;
                    float run=Min(1.75f,r.width*.33f),t=Repeat(time*.85f+seed%11,4*run+2);
                    bool returning=t>2*run+1;
                    if(returning)t-=2*run+1;
                    float x=(Min(t,2*run)-run)*(returning?-1:1);
                    var pos=mid+along*(r.center.x-w*.5f+x)-front*.82f;
                    pos.y=f.minHeight+StudioRooms.Floor(r);
                    var dir=Vector3.Slerp(returning?-along:along,front,SmoothStep(0,1,InverseLerp(2*run-.3f,2*run+.4f,t)));
                    indoorMotion.SetVector("_Stride",StreetModels.Resident(t>=2*run?-1:(int)(time*32)%48,seed));
                    Graphics.DrawMesh(model.near,Matrix4x4.TRS(pos,Quaternion.LookRotation(dir),Vector3.one*Min(1,(r.yMax-StudioRooms.Floor(r))/1.82f)),model.material,0,cam,0,indoorMotion);
                    if(++indoorCount>=24)return;
                }
            }
        }
    }
}
