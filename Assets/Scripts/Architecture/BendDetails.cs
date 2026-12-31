using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
namespace Haven
{
    // Two adjacent titles use identical survey stations. Project the opposing
    // wall onto their shared spoke. A gap, yard or vacant lot has no party wall.
    internal readonly struct BendSides
    {
        readonly Vector2 a,b,c,d;
        readonly float left,right;
        readonly Vector2 leftRange,rightRange;
        public BendSides(CurveParcel p,Tile[] streets){
            var inv=Quaternion.Euler(0,-p.fit.yaw,0);
            Vector2 Point(Vector3 point){
                var delta=inv*(point-p.fit.Center);
                return new Vector2(delta.x,delta.z);
            }
            a=Point(p.Point(0));b=Point(p.Point(p.ring.Length-1));
            c=Point(p.Point(p.Last));d=Point(p.Point(p.Last+1));
            left=right=0;leftRange=rightRange=default;
            if(streets==null)return;
            var book=ParcelBook.For(streets);
            foreach(var cell in p.cells){
                if(!book.At(cell,out var bucket))continue;
                foreach(var q in bucket){
                    if(q==p||q.free||p.a!=q.a||p.c!=q.c||p.b!=q.b||p.side!=q.side||p.frontageWidth!=q.frontageWidth)continue;
                    if(q.to!=p.from&&q.from!=p.to||q.to==p.from&&left>0||q.from==p.to&&right>0)continue;
                    var t=streets[q.address];
                    if(t.build!=0||Catalog.ForSale(t)||t.mapped||t.retainShell||!t.style.Automatic||t.style.plain||
                        t.district.historic||t.kind==Kind.Industry||q.Envelope(t) is not BlockEnvelope shape||shape.detached)continue;
                    float h=.22f+WingPlan.Pitch(t.kind)*Max(1,t.wings.Tallest);
                    var start=q.to==p.from?a:c;var end=q.to==p.from?b:d;
                    var dir=(end-start).normalized;
                    var rot=Quaternion.Euler(0,q.fit.yaw,0);
                    Vector2 Convert(Vector2 point)=>Point(q.fit.Center+rot*new Vector3(point.x,0,point.y));
                    float lo=float.MaxValue,hi=float.MinValue;
                    foreach(var e in shape.walls){
                        if(e.front)continue;
                        var u=Convert(e.a);var v=Convert(e.b);
                        if(!On(u,start,end)||!On(v,start,end))continue;
                        float k=Vector2.Dot(u-start,dir),l=Vector2.Dot(v-start,dir);
                        lo=Min(lo,Min(k,l));hi=Max(hi,Max(k,l));
                    }
                    if(hi<=lo)continue;
                    if(q.to==p.from){left=h;leftRange=new Vector2(lo,hi);}
                    else{right=h;rightRange=new Vector2(lo,hi);}
                }
            }
        }
        static bool On(Vector2 point,Vector2 start,Vector2 end){
            var dir=(end-start).normalized;
            return Abs(Vector2.Dot(point-start,new Vector2(-dir.y,dir.x)))<.016f;
        }
        internal bool Shared(Vector2 p,Vector2 q,out float height,out bool owner,out float from,out float to){
            owner=right>0&&On(p,c,d)&&On(q,c,d);
            height=owner?right:left;
            from=to=0;
            if(!owner&&!(left>0&&On(p,a,b)&&On(q,a,b)))return false;
            var start=owner?c:a;var end=owner?d:b;var range=owner?rightRange:leftRange;
            var dir=(end-start).normalized;
            float offset=Vector2.Dot(p-start,dir),length=(q-p).magnitude;
            if(Vector2.Dot(q-p,dir)>0){from=range.x-offset;to=range.y-offset;}
            else{from=offset-range.y;to=offset-range.x;}
            from=Max(0,from);to=Min(to,length);
            return to-from>.02f;
        }
    }

    internal readonly partial struct Lot
    {
        // A recessed stair hall follows the tangent at the actual entrance.
        // Both levels use the same clearance disc and folded metal silhouette.
        bool BendCrown(BlockEnvelope shape,float height,Color32 wall,Color32 trim,bool shop){
            if(Pick(9240,4)==0)return false;
            foreach(var e in shape.walls){
                if(!e.front||shape.doorX<e.a.x-.001f||shape.doorX>e.b.x+.001f)continue;
                var along=(e.b-e.a).normalized;
                var inward=new Vector2(-along.y,along.x);
                var door=new Vector2(shape.doorX,shape.doorZ);
                float offset=2.95f+.23f*Pick(9241,4);
                var center=door+inward*offset;
                float clear=shape.Clearance(center);
                if(!shape.Inside(center)||clear<1.82f)continue;
                float width=Min(4.66f,clear*1.48f),depth=Min(2.8f,clear*.98f);
                float rise=(shop?1.14f:1.57f)+.23f*Pick(9242,4);
                float yaw=Atan2(-along.y,along.x)*Rad2Deg;
                var mesh=g;var origin=AtHeight(center,height);
                var q=Quaternion.Euler(0,yaw,0);
                void Box(float x,float y,float z,float w,float h,float d,Color32 color)=>
                    mesh.Box(origin+q*V(x,y,z),V(w,h,d),color,yaw);
                var zinc=Pick(9243,2)==0?C(0x485866):C(0x62625d);
                Box(0,.08f,0,width+.2f,.18f,depth+.18f,Stone);
                Box(0,rise*.5f,0,width,rise,depth,shop?zinc:wall);
                Box(0,rise,0,width+.26f,.16f,depth+.25f,zinc);
                Box(0,rise+.11f,0,width-.06f,.1f,depth-.06f,Lead);
                if(Fine){
                    for(int side=-1;side<=1;side+=2){
                        float z=side*(depth*.5f+.024f);
                        Box(0,rise*.55f,z,width-.4f,rise*.6f,.06f,C(0x304351));
                        for(int j=-2;j<=2;j++)Box(j*(width-.42f)/4,rise*.55f,z*1.035f,.065f,rise*.65f,.08f,trim);
                        Box(0,rise*.23f,z,width-.21f,.09f,.18f,trim);
                    }
                    for(int j=-3;j<=3;j++)Box(j*width/8,rise+.18f,0,.04f,.06f,depth-.12f,Steel);
                }
                return true;
            }
            return false;
        }
    }
}
