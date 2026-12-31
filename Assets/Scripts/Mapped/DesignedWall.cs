using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public static partial class MappedArt
    {
        // A plan only describes the selected elevation. PhotoBuilding supplies
        // the rest of the shell, including the footprint, cap and courtyards.
        static void DesignedWall(Geo g,PhotoFacade side,Vector3 origin,Vector3 edge,float height,int lod,Rect room){
            var plan=side.plan;
            float width=edge.magnitude;
            bool hybrid=side.Hybrid;
            bool fine=lod==Close&&side.ornate;
            var pale=C(0xffebc6);
            int trimBudget=48,scrollBudget=160;
            var along=edge/width;
            var front=Right(along);
            float yaw=Atan2(-along.z,along.x)*Rad2Deg;
            var wall=C(FacadePlan.Color(plan.wall));
            var trim=C(FacadePlan.Color(plan.trim));
            var metal=C(FacadePlan.Color(plan.metal));
            var pane=C(FacadePlan.Color(plan.glass),143);
            if(fine){
                trim=Color32.Lerp(trim,pale,.65f);
                metal=C(0x211f20);
            }
            var reveal=Color32.Lerp(wall,metal,.52f);
            Vector3 P(float x,float y,float d)=>origin+along*x+Vector3.up*y+front*d;
            void Face(float x,float y,float w,float h,float d,Color32 color){
                if(hybrid&&d==0){
                    StonePrint(g,side,origin,along,width,height,x,y,w,h,d);return;
                }
                g.Quad(P(x,y,d),P(x,y+h,d),P(x+w,y+h,d),P(x+w,y,d),color);
            }
            void Box(float x,float y,float w,float h,float d,float deep,Color32 color){
                g.Box(P(x+w*.5f,y+h*.5f,d-deep*.5f),new Vector3(w,h,deep),color,yaw);
            }
            void Rail(Vector3 a,Vector3 b,float size,Color32 color)=>g.Beam(a,b,size,color);
            void Balcony(float x,float y,float w,float h,bool curved){
                if(fine&&h>.34f)h=Max(.82f,h);
                float depth=Min(.88f,.34f*w);
                float slab=Min(.16f,.2f*h);
                int steps=lod==Close?Clamp(CeilToInt(w/(fine?.43f:.19f)),3,64):4;
                bool scroll=fine&&scrollBudget>=steps&&h>.37f;
                if(scroll)scrollBudget-=steps;
                else if(fine)steps=Clamp(CeilToInt(w/.19f),3,48);
                var a=P(x,y,0);
                for(int i=0;i<=steps;i++){
                    float u=(float)i/steps;
                    var down=P(x+w*u,y,depth*(curved?.45f+2.2f*u*(1-u):1));
                    var up=down+Vector3.up*(h-.024f);
                    var back=P(x+w*u,y,0);
                    Rail(down,up,.038f,metal);
                    if(i==0||i==steps)Rail(up,back+Vector3.up*(h-.024f),.058f,metal);
                    if(i>0){
                        var ab=a+Vector3.up*slab;
                        var db=down+Vector3.up*slab;
                        g.Quad(a,ab,db,down,trim);
                        g.Quad(ab,P(x+w*(i-1)/steps,y+slab,0),back+Vector3.up*slab,db,trim);
                        g.Quad(a,down,back,P(x+w*(i-1)/steps,y,0),reveal);
                        Rail(a+Vector3.up*(h-.024f),up,.062f,metal);
                        if(scroll){
                            IronLace(g,a,down,front,slab,h,metal);
                            Rail(a+Vector3.up*(h-.12f),down+Vector3.up*(h-.12f),.023f,metal);
                            Rail(a+Vector3.up*(slab-.04f),down+Vector3.up*(slab-.04f),.047f,pale);
                            if(i==1||i==steps||i%3==0){
                                float u0=x+w*(i-.5f)/steps;
                                Box(u0-.09f,y-.11f,.18f,.12f,depth*.84f,depth*.85f,trim);
                                Rail(P(u0,y-.25f,.03f),P(u0,y-.08f,depth*.72f),.12f,trim);
                            }
                        }
                        if(lod==Close)Rail(a+Vector3.up*(h*.32f),down+Vector3.up*(h*.32f),.029f,metal);
                    }
                    a=down;
                }
            }
            void Opening(string kind,float x,float y,float w,float h){
                bool door=kind=="door"||kind=="arched_door";
                bool arch=kind=="arched_window"||kind=="arched_door"||kind=="arch";
                bool oval=kind=="oval";
                float bar=Min(.105f,Min(w,h)*.1f);
                float rise=oval?h*.5f:arch?Min(h*.39f,w*.48f):0;
                if(kind=="arch")rise=h;
                float ledge=y+h-rise;
                var color=door?metal:pane;
                float cx=x+w*.5f;
                if(oval&&fine&&w<.9f&&h<.65f){
                    Rosette(g,P(cx,y+h*.5f,.135f),along,front,Min(w,h)*.49f,trim);return;
                }
                if(!arch&&!oval&&!door&&lod==Close&&w>.52f&&h>.74f&&trimBudget-->0){
                    Casement(g,side,P(x,y,0),along,front,w,h,trim,metal,StudioRooms.Match(room,x,y));
                    return;
                }
                if(arch||oval){
                    int n=lod==Close?12:5;
                    if(oval)n*=2;
                    Vector3 prev=P(x,ledge,.06f);
                    for(int i=1;i<=n;i++){
                        float theta=(oval?2:1)*PI*i/n;
                        var p=P(cx-w*.5f*Cos(theta),ledge+rise*Sin(theta),.06f);
                        if(kind!="arch")g.Tri(P(cx,ledge,.06f),prev,p,color);
                        Rail(prev+front*.07f,p+front*.07f,bar*1.18f,trim);
                        prev=p;
                    }
                    if(kind=="arch")return;
                }
                if(!oval){
                    if(!StudioRooms.Match(room,x,y))Face(x,y,w,ledge-y,.06f,color);
                    Box(x,y,bar,ledge-y,.17f,.17f,trim);
                    Box(x+w-bar,y,bar,ledge-y,.17f,.17f,trim);
                    if(!arch)Box(x,y+h-bar,w,bar,.17f,.17f,trim);
                    if(!door)Box(x,y,w,bar,.23f,.23f,trim);
                }
                if(lod!=Close)return;
                if(kind=="storefront"){
                    int bays=Clamp(RoundToInt(w/1.45f),2,10);
                    for(int i=1;i<bays;i++)Box(x+w*i/bays-bar*.24f,y,bar*.48f,h,.105f,.055f,metal);
                }else Box(cx-bar*.2f,y,bar*.4f,h,.105f,.055f,trim);
                Box(x,y+h*(door?.74f:.62f),w,bar*.4f,.106f,.055f,trim);
                if(door){
                    Box(x+w*.12f,y+h*.14f,w*.3f,h*.43f,.091f,.04f,reveal);
                    Box(x+w*.58f,y+h*.14f,w*.3f,h*.43f,.091f,.04f,reveal);
                    Box(cx+bar*.5f,y+h*.32f,bar*.48f,h*.13f,.15f,.05f,trim);
                }
            }
            void Clipped(float x,float y,float w,float h,float d,Color32 tint){
                if(room.width<=0||!room.Overlaps(new Rect(x,y,w,h))){Face(x,y,w,h,d,tint);return;}
                if(y<room.y)Face(x,y,w,room.y-y,d,tint);
                if(y+h>room.yMax)Face(x,room.yMax,w,y+h-room.yMax,d,tint);
                float a=Max(y,room.y),b=Min(y+h,room.yMax);
                if(x<room.x)Face(x,a,room.x-x,b-a,d,tint);
                if(x+w>room.xMax)Face(room.xMax,a,x+w-room.xMax,b-a,d,tint);
            }
            Clipped(0,0,width,height,0,wall);
            if(!hybrid&&lod==Close&&!string.IsNullOrEmpty(plan.material)&&plan.material!="plaster"){
                bool timber=plan.material=="wood",brick=plan.material=="brick";
                var joint=Color32.Lerp(wall,brick?trim:metal,brick?.43f:.31f);
                float coursing=brick?.124f:plan.material=="stone"?.48f:1.35f;
                float gap=brick?.012f:.023f;
                if(!timber)for(int j=1;j<=128&&j*coursing<height-gap;j++)
                    Clipped(0,j*coursing,width,gap,.009f,joint);
                if(!brick){
                    float pitch=timber?.21f:plan.material=="stone"?1.68f:2.7f;
                    for(int i=1;i<=96&&i*pitch<width-gap;i++)
                        Clipped(i*pitch,0,gap,height,.011f,joint);
                }
            }
            if(room.width>0)Furnish(g,origin,along,room);
            foreach(var p in plan.parts){
                float cell=width*(p.right-p.left)/1000f/p.count;
                float y=height*p.bottom/1000f,h=height*(p.top-p.bottom)/1000f;
                float w=p.count==1?cell:cell*.7f;
                for(int i=0;i<p.count;i++){
                    float x=width*p.left/1000f+i*cell+(cell-w)*.5f;
                    if(w<.035f||h<.035f)continue;
                    switch(p.kind){
                        case "band":case "pier":
                            if(lod!=Far){
                                bool band=p.kind=="band";
                                float depth=band?.18f:.082f;
                                Box(x,y,w,h,depth,depth,trim);
                                if(hybrid)StonePrint(g,side,origin,along,width,height,x,y,w,h,depth+.006f);
                                if(fine&&h>.075f){
                                    Box(x,y+h-.037f,w,.045f,depth+.06f,depth+.06f,pale);
                                    Box(x,y,w,.035f,depth+.035f,depth+.035f,trim);
                                    if(!band&&w>.19f&&h>.6f){
                                        Box(x+.03f,y+.05f,.032f,h-.1f,.116f,.05f,pale);
                                        Box(x+w-.062f,y+.05f,.032f,h-.1f,.116f,.05f,pale);
                                    }
                                }
                            }
                            break;
                        case "panel":
                            if(hybrid)StonePrint(g,side,origin,along,width,height,x,y,w,h,.021f);
                            else Clipped(x,y,w,h,.018f,reveal);
                            break;
                        case "awning":
                            if(lod!=Far)g.Quad(P(x,y,.78f),P(x,y+h,.07f),P(x+w,y+h,.07f),P(x+w,y,.78f),metal);
                            break;
                        case "balcony":case "curved_balcony":
                            if(lod!=Far)Balcony(x,y,w,h,p.kind=="curved_balcony");
                            break;
                        default:
                            if(lod==Far){
                                if(p.kind!="arch")Face(x,y,w,h,.07f,pane);
                            }else Opening(p.kind,x,y,w,h);
                            break;
                    }
                }
            }
            if(lod==Close&&side.wear>0)WeatherStone(g,side,origin,along,front,width,height);
            if(lod!=Far&&side.shop!=0)Arcade(g,side,origin,along,front,width,height,lod);
        }
    }
}
