using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal readonly partial struct Lot
    {
        // Each I part is a pair of residential storeys, facing local -X.
        // Validate both resolutions before emitting anything. Some sets extend
        // onto the next cell or include a return wall and must stay on full lots.
        static bool IsWall(CityKits.Part part){
            if(part==null||part.triangles.Length<6)return false;
            var b=part.bounds;
            return b.min.z>=-3.025f&&b.max.z<=3.025f&&b.size.z>=5.95f&&
                b.min.y>=-.04f&&b.max.y<=6.12f&&b.size.y>=5.9f&&
                b.max.x<=-2.56f&&b.min.x>=-4.31f;
        }

        internal static bool AzureHome(Tile t)=>Bay.AzureStreets&&Bay.World!=1&&
            CityKits.Active&&t.kind==Kind.Homes&&!t.mapped&&!t.retainShell&&t.build==0&&
            !t.district.historic&&t.style.Automatic&&!t.style.plain&&!Architecture.RegionalHome(t,Bay.World);

        // A measured curb is subdivided at the survey samples. Span adjacent
        // samples with short chords, but never bridge a gap or a sharp return.
        int AzureCurve(BlockEnvelope shape,Tile t,float start,float pitch,int floors,Color32 wall,Color32 trim){
            if(floors<2||!AzureHome(t))return 0;
            float left=float.MaxValue,right=float.MinValue,total=0;
            int fronts=0;
            foreach(var e in shape.walls){
                if(!e.front)continue;
                if(e.b.x<=e.a.x)return 0;
                left=Min(left,e.a.x);right=Max(right,e.b.x);
                total+=e.b.x-e.a.x;fronts++;
            }
            if(fronts<2||Abs(total-(right-left))>.015f)return 0;
            left+=.39f;right-=.39f;
            int count=Max(1,RoundToInt((right-left)/6));
            float step=(right-left)/count;
            if(step<4.95f||step>7.1f||count>24)return 0;
            Vector2 Sample(float x){
                foreach(var e in shape.walls){
                    if(e.front&&x>=e.a.x-.001f&&x<=e.b.x+.001f)
                        return new Vector2(x,Lerp(e.a.y,e.b.y,(x-e.a.x)/(e.b.x-e.a.x)));
                }
                return new Vector2(x,float.NaN);
            }
            var begin=Sample(left);
            for(int i=0;i<count;i++){
                var end=Sample(left+(i+1)*step);
                if(!float.IsFinite(end.y+begin.y)||Abs(end.y-begin.y)>1.1f)return 0;
                foreach(var e in shape.walls){
                    if(!e.front||e.a.x<=begin.x||e.a.x>=end.x)continue;
                    if(Abs(e.a.y-Lerp(begin.y,end.y,(e.a.x-begin.x)/step))>.095f)return 0;
                }
                begin=end;
            }
            int fitted=0;begin=Sample(left);
            for(int i=0;i<count;i++){
                var end=Sample(left+(i+1)*step);
                var along=(end-begin).normalized;
                // Place the back of the reveal outside the entire clipped wall.
                var front=begin+new Vector2(along.y,-along.x)*.095f;
                fitted=AzureFront(t,front,along,(end-begin).magnitude,start,pitch,floors,wall,trim,true,i,count,shape.doorX);
                begin=end;
            }
            return fitted;
        }

        int AzureFront(Tile t,Vector2 origin,Vector2 tangent,float length,float start,float pitch,int floors,Color32 wall,Color32 trim,bool chord=false,int offset=0,int spans=0,float entry=float.NaN){
            if(floors<2||length<(chord?4.95f:5.85f)||!AzureHome(t))return 0;
            float margin=chord?.06f:.47f;
            float run=length-margin*2;
            int count=Clamp(RoundToInt(run/6),Max(1,CeilToInt(run/7.35f)),Max(1,FloorToInt(run/4.8f)));
            float step=run/count;
            if(step<4.8f||step>7.35f)return 0;
            var normal=new Vector2(tangent.y,-tangent.x);
            float yaw=Atan2(-tangent.x,-tangent.y)*Rad2Deg;
            int rows=Min(6,floors/2);
            int rhythm=Pick(5140,3);
            var paint=Color32.Lerp(Geo.C(0xffffff),wall,.77f);
            float lip=0;
            for(int i=0;i<count;i++){
                var center=origin+tangent*(margin+step*(i+.5f));
                int bay=offset+i;
                bool portal=entry>=center.x-step*tangent.x*.5f&&entry<center.x+step*tangent.x*.5f;
                int group=(bay+(rhythm==1?1:0))/(rhythm==2?3:2);
                // A three-bay walk-up reads as one run plus the stair
                // stack. Longer façades can carry a third repeated treatment.
                int role=portal?2:Max(count,spans)<=3?0:group%2;
                if(chord&&Max(count,spans)>1&&!portal&&(bay==0||bay==spans-1))
                    role=1+Pick(8129+bay,3);
                if(!Panel(t,role,out var name,out var slot,out var kit))return 0;
                var near=kit.Get(slot);var far=kit.Get(slot,true);
                var part=g.low?far:near;
                float recess=Max(near.bounds.max.x,far.bounds.max.x)+3;
                float projection=-3-Min(near.bounds.min.x,far.bounds.min.x);
                float depth=Min(1,(chord?.65f:.76f)/Max(.01f,projection+recess));
                float reveal=.04f+recess*depth;
                lip=Max(lip,reveal);
                var size=V(depth,2*pitch/6.12f,(step-.05f)/6.05f);
                if(chord){
                    // The stair stack is continuous even where the wall turns.
                    float height=rows*2*pitch;
                    float outstand=portal?.34f:.16f+.055f*Pick(8244,3);
                    float angleBay=Atan2(-tangent.y,tangent.x)*Rad2Deg;
                    var mid=AtHeight(center+normal*(outstand*.5f),start+height*.5f);
                    for(int side=-1;side<=1;side+=2){
                        var jamb=mid+AtHeight(tangent*(side*(step*.5f-.12f)),0);
                        g.Box(jamb,V(.19f,height,outstand),portal?Stone:trim,angleBay);
                    }
                    if(Fine){
                        var lintel=AtHeight(center+normal*(outstand*.5f),start+height-.11f);
                        g.Box(lintel,V(step-.11f,.19f,outstand+.19f),Stone,angleBay);
                        g.Box(lintel-Vector3.up*.15f,V(step-.14f,.075f,outstand+.12f),Lead,angleBay);
                    }
                }
                g.buildingKit??=name;
                g.survey?.sequence.Add(name+"/"+slot+(portal?"*":""));
                for(int row=0;row<rows;row++){
                    float y=start+2*row*pitch;
                    var anchor=AtHeight(center+normal*(reveal-3*depth),y+.035f);
                    g.KitPart(part,anchor,size,yaw,paint);
                    g.survey?.Module(name,slot,slot,part,kit,g.low);
                    if(g.survey!=null)g.survey.bays++;
                    if(kit.sockets.TryGetValue(slot,out var sockets))
                        BayDetails(sockets,anchor,size,yaw,step,AtHeight(normal,0),bay*163+row*37,portal,
                            (chord?.70f:.82f)-reveal+3*depth);
                }
            }
            float h=rows*2*pitch,angle=Atan2(-tangent.y,tangent.x)*Rad2Deg;
            for(int i=0;i<=count;i++){
                var p=origin+tangent*(margin+i*step)+normal*(lip*.5f);
                g.Box(AtHeight(p,start+h*.5f),V(i==0||i==count?.23f:.14f,h,lip+.09f),trim,angle);
            }
            for(int i=0;i<=rows;i++){
                var p=origin+tangent*(length*.5f)+normal*(lip*.5f);
                g.Box(AtHeight(p,start+i*2*pitch-.045f),V(run+.28f,.215f,lip+.16f),i==rows?Stone:trim,angle);
            }
            return rows*2;
        }
    }
}
