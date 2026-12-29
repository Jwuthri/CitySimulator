using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal sealed partial class CabinView
    {
        void SurveyStorey(){
            var layout=plan.Surveyed;
            var shape=layout.shell;
            if(level==0){
                var grounds=new Lot(g,Grid.StyleSeed(plan.Lot%Grid.N,plan.Lot/Grid.N),1);
                var basePoint=g.origin;
                g.origin=basePoint-Vector3.up*.32f;
                if(plan.Basement)g.origin-=Vector3.up*3.25f;
                grounds.SurveyParking(plan.Site,plan.Plot.Width,plan.Plot.Depth);
                if(plan.Basement)g.origin+=Vector3.up*3.25f;
                if(shape.court)grounds.SurveyGarden(shape,plan.Kind==Kind.Industry);
                g.origin=basePoint;
            }
            var tris=level==0?layout.lower:layout.upper;
            Vector3 P(Vector2 v,float y)=>new Vector3(v.x,y,v.y);
            for(int k=0;k<tris.Count;k+=3){
                var a=tris[k];var b=tris[k+1];var c=tris[k+2];
                g.Tri(P(a,0),P(b,0),P(c,0),C(0x719097));
                g.Tri(P(a,-.29f),P(c,-.29f),P(b,-.29f),Cut);
            }
            void Rail(Vector2 a,Vector2 b,bool entry){
                var v=b-a;float width=v.magnitude;
                if(width<.01f)return;
                var mid=(a+b)*.5f;
                float angle=Atan2(-v.y,v.x)*Rad2Deg;
                g.Box(P(mid,-.146f),new Vector3(width,.29f,.09f),Cut,angle);
                if(entry)return;
                g.Box(P(mid,.26f),new Vector3(width,.52f,.13f),Plaster,angle);
                g.Box(P(mid,.71f),new Vector3(width,.38f,.065f),Pane,angle);
                g.Box(P(mid,.93f),new Vector3(width,.065f,.16f),Cut,angle);
                int spans=Max(1,RoundToInt(width/2.35f));
                for(int i=0;i<spans;i++)g.Box(P(a+v*(i/(float)spans),.72f),new Vector3(.085f,.44f,.13f),Cut,angle);
            }
            bool drive=level==0&&shape.garageLeft<shape.garageRight;
            var cuts=new System.Collections.Generic.List<float>();
            foreach(var edge in shape.walls){
                var a=edge.a;var b=edge.b;
                cuts.Clear();cuts.Add(0);cuts.Add(1);
                void Split(float x){
                    if(Abs(b.x-a.x)<.00001f)return;
                    float t=(x-a.x)/(b.x-a.x);
                    if(t>0&&t<1)cuts.Add(t);
                }
                if(drive){Split(shape.garageLeft);Split(shape.garageRight);}
                if(level==0&&edge.front){Split(shape.doorX-.9f);Split(shape.doorX+.9f);}
                cuts.Sort();
                for(int j=1;j<cuts.Count;j++){
                    var p=Vector2.Lerp(a,b,cuts[j-1]);var q=Vector2.Lerp(a,b,cuts[j]);
                    float x=(p.x+q.x)*.5f;
                    if(drive&&x>shape.garageLeft&&x<shape.garageRight)continue;
                    Rail(p,q,level==0&&edge.front&&Abs(x-shape.doorX)<.9f);
                }
            }
            if(drive)for(int side=0;side<2;side++){
                float x=side==0?shape.garageLeft:shape.garageRight;
                cuts.Clear();
                foreach(var e in shape.walls)if((e.a.x>x)!=(e.b.x>x))
                    cuts.Add(Lerp(e.a.y,e.b.y,(x-e.a.x)/(e.b.x-e.a.x)));
                cuts.Sort();
                for(int i=1;i<cuts.Count;i+=2)Rail(new Vector2(x,cuts[i-1]),new Vector2(x,cuts[i]),false);
            }
            if(plan.Lift){
                if(plan.Stairs.width>0)Staircase(plan.Stairs);
                Hoistway(plan.Elevator);
            }
            for(int i=0;i<plan.RoomCount(level);i++){
                var r=plan.Rooms[i];var b=r.Bounds;
                WallX(b.center.x,b.yMin,b.width,.78f);
                WallX(b.center.x,b.yMax,b.width,.78f);
                EdgeWindows(b.center.x+b.width*.5f*r.Side,b.yMin,b.yMax);
                RoomFrame(r,i==chosenRoom);
                if(i!=chosenRoom)RoomSlider(r,0);
                Furnish(r,plan.Use(level,i),i==chosenRoom);
            }
        }
    }
}
