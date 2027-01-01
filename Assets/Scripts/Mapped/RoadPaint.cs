using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal int paintCuts;
        // A bridge is divided into pieces at most six metres long. Open
        // only the inner barrier where another carriageway enters its deck.
        readonly HashSet<(MapFeature road,int segment,int side)> merges=new();
        internal bool Guarded(MapFeature road,int segment,int side)=>!merges.Contains((road,segment,side));
        void MergeBarriers(Ribbon ramp,Ribbon lane){
            if(ramp.f.height<=0||ramp.f==lane.f||lane.f.width<4)return;
            var normal=MappedStreets.Right(ramp.axis);
            for(int sign=-1;sign<=1;sign+=2){
                if(!Guarded(ramp.f,ramp.index,sign))continue;
                var start=ramp.origin+normal*(sign*ramp.half);
                // Include the vehicle overhang before and after the merge.
                for(int j=-5;j<=11;j++){
                    float t=j/6f;
                    var p=start+ramp.axis*(ramp.length*t);
                    float along=Clamp(Vector3.Dot(p-lane.origin,lane.axis),0,lane.length);
                    var delta=p-lane.origin-lane.axis*along;
                    if(delta.sqrMagnitude>(lane.half+.45f)*(lane.half+.45f))continue;
                    float h=ramp.f.height+Lerp(ramp.rise,ramp.fall,t);
                    float y=lane.f.height+Lerp(lane.rise,lane.fall,along/lane.length);
                    if(h-y>1.35f||y-h>1.2f)continue;
                    merges.Add((ramp.f,ramp.index,sign));
                    break;
                }
            }
        }
        sealed class Ribbon {
            internal MapFeature f;
            internal Vector3 origin,axis;
            internal float length,half,rise,fall;
            internal float DeckAt(Vector2 range)=>Lerp(rise,fall,(range.x+range.y)*.5f/length);
            internal int index,seen;

            // Clip a second oriented ribbon to our two long edges, then
            // project the remaining intersection onto our centreline.
            internal bool Conflict(Ribbon other,out Vector2 range){
                float lo=length,hi=0;
                var normal=MappedStreets.Right(axis);
                var offset=other.origin-origin;
                var along=other.axis*other.length;
                var side=MappedStreets.Right(other.axis)*other.half;
                Vector2 Local(Vector3 p)=>new(Vector3.Dot(axis,p),Vector3.Dot(normal,p));
                var a=Local(offset-side);var b=Local(offset+side);
                var c=Local(offset+along+side);var d=Local(offset+along-side);
                void Add(float x){lo=Min(lo,x);hi=Max(hi,x);}
                void Edge(Vector2 p,Vector2 q){
                    if(Abs(p.y)<half-.005f)Add(p.x);
                    if(p.y>q.y)(p,q)=(q,p);
                    if(q.y-p.y<.0001f)return;
                    float slope=(q.x-p.x)/(q.y-p.y);
                    if(p.y<=-half&&q.y>-half+.005f)Add(p.x+(-half-p.y)*slope);
                    if(p.y<half-.005f&&q.y>=half)Add(p.x+(half-p.y)*slope);
                }
                Edge(a,b);Edge(b,c);Edge(c,d);Edge(d,a);
                range=new Vector2(Max(0,lo-.18f),Min(length,hi+.18f));
                return hi-lo>.035f;
            }
            // StreetDetails puts a low guardrail just outside a flat
            // service ramp. Suppress only the portion inside a neighbouring
            // carriageway, including parallel merges at the foot of a deck.
            internal void RailGap(Ribbon lane){
                if(f.height<=0||f.width>5||f==lane.f||lane.f.width<4||
                   f.height+.085f+f.width*.001f+Max(rise,fall)>.29f)return;
                float width=half;
                half+=.25f;
                bool overlap=Conflict(lane,out var gap);
                half=width;
                if(!overlap||gap.y<=gap.x)return;
                var point=origin+axis*((gap.x+gap.y)*.5f);
                float along=Vector3.Dot(point-lane.origin,lane.axis);
                float floor=lane.f.height+.085f+Lerp(lane.rise,lane.fall,along/lane.length);
                if(floor>1.45f)return;
                Clear(new Vector2(Max(0,gap.x-.6f),Min(length,gap.y+.6f)));
            }
            internal void Clear(Vector2 range){
                f.clearPaint??=new List<Vector2>[f.points.Length];
                InsertCut(f.clearPaint[index]??=new List<Vector2>(),range);
            }
        }

        internal static void InsertCut(List<Vector2> ranges,Vector2 range){
            int i=0;
            while(i<ranges.Count&&ranges[i].y+.25f<range.x)i++;
            while(i<ranges.Count&&ranges[i].x<=range.y+.25f){
                range=new Vector2(Min(range.x,ranges[i].x),Max(range.y,ranges[i].y));
                ranges.RemoveAt(i);
            }
            ranges.Insert(i,range);
        }

        void IndexPaint(){
            var cells=new Dictionary<int,List<Ribbon>>();
            int serial=0;
            foreach(var f in RoadLines()){
                if(f.type!=2||f.height<0)continue;
                for(int i=1;i<f.points.Length;i++){
                    var a=f.points[i-1];var b=f.points[i];
                    float length=(b-a).magnitude;
                    if(length<.02f)continue;
                    var axis=(b-a)/length;
                    float half=Max(.6f,f.width*.5f);
                    var r=new Ribbon{origin=a,axis=axis,length=length,half=half,f=f,index=i};
                    if(f.height>0){
                        r.rise=Deck(a);
                        r.fall=Deck(b);
                    }else if(f.width>5){
                        float head=corners.Across(a,axis),tail=corners.Across(b,axis);
                        if(length>=14+(head+tail)*.5f){
                            if(head>0)r.Clear(new(0,head*.5f+3.65f));
                            if(tail>0)r.Clear(new(length-tail*.5f-3.65f,length));
                        }
                    }
                    serial++;
                    for(int x=FloorToInt((Min(a.x,b.x)-half)/24);x<=FloorToInt((Max(a.x,b.x)+half)/24);x++)
                    for(int z=FloorToInt((Min(a.z,b.z)-half)/24);z<=FloorToInt((Max(a.z,b.z)+half)/24);z++){
                        int key=x+z*512;
                        if(!cells.TryGetValue(key,out var list))cells[key]=list=new();
                        foreach(var t in list){
                            if(t.seen==serial||t.f==f&&Abs(t.index-i)==1)continue;
                            t.seen=serial;
                            MergeBarriers(r,t);MergeBarriers(t,r);
                            r.RailGap(t);t.RailGap(r);
                            if(!r.Conflict(t,out var u)||!t.Conflict(r,out var v))continue;
                            // Keep both sets under an overpass. Only clip
                            // raised ribbons at a common deck elevation.
                            if((f.height>0)!=(t.f.height>0)){
                                // An ungraded service bridge can cross the ground
                                // road at tyre level. Open the narrow side rails
                                // over the overlap, preserving the through road.
                                var raised=f.height>0?r:t;
                                var mask=f.height>0?u:v;
                                if(raised.f.width<=5 && raised.DeckAt(mask)<.06f &&
                                   Abs(Vector3.Dot(axis,t.axis))<.985f)raised.Clear(mask);
                                continue;
                            }
                            if(Abs(r.DeckAt(u)-t.DeckAt(v))>.25f)continue;
                            // Give one continuous set of lines to coincident
                            // ways. At a crossing both sets must stop.
                            if(Abs(Vector3.Dot(axis,t.axis))>.985f){
                                if(half<=t.half)r.Clear(u);else t.Clear(v);
                            }else{r.Clear(u);t.Clear(v);}
                            paintCuts++;
                        }
                        list.Add(r);
                    }
                }
            }
        }
    }
}
