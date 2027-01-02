using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Geo
    {
        // Only the survey material reads these local coordinates. Four vertices
        // per ring keep dense streets inexpensive and the curves smooth at zoom.
        internal void SurveyMark(Vector3 center,Vector3 across,Vector3 along,Color32 color,bool post){
            kitUv??=new List<Vector3>();
            while(kitUv.Count<Count)kitUv.Add(default);
            Quad(center-across-along,center+across-along,center+across+along,center-across+along,color);
            float h=post?2.25f:1,mode=post?2:1;
            kitUv.Add(new Vector3(-1,-h,mode));kitUv.Add(new Vector3(1,-h,mode));
            kitUv.Add(new Vector3(1,h,mode));kitUv.Add(new Vector3(-1,h,mode));
        }
    }

    public sealed partial class Mayor
    {
        static readonly Color32 curbInk=Geo.C(0xb7edff,253),titleInk=Geo.C(0xf9fcff,255);
        static readonly Color32 surveyBase=Geo.C(0x101925,189);
        readonly Dictionary<Vector2Int,int> surveyPins=new();
        // Each visible dot keeps its owner, so picking and drawing share the
        // exact same samples, even at a shared edge or a change of zoom.
        struct SurveyNode {
            internal Vector3 point;
            internal Vector3? covered;
            internal Color32 color;
            internal float radius;
            internal bool stake,curb,corner;
            internal int site,segment;
        }
        const int StrokeNode=-2,StreetNode=-1,GridNode=-3;
        readonly List<SurveyNode> surveyMarks=new();
        int markingSite;
        float pinRadius,pinSpacing;
        int markStep,surveyHeading,surveyPitch;
        bool fineSurvey;
        Vector3 surveyCenter;
        int streetMarks,parcelMarks,activeStakes;

        void GridLine(Vector3 a,Vector3 b){
            a.y=b.y=.48f;
            var n=GuideSide((b-a).normalized)*pinRadius;
            GuideBand(a,b,n,n,-.08f,.08f,Geo.C(0xe0f9fb,65));
        }

        // Use a single set of marks for road edges, existing property, the
        // pending batch and the current stroke. Earlier entries win at seams.
        void ShowSurvey(){
            int size=Clamp(RoundToInt(distance/10),3,70);
            int center=reviewingRow||hover<0?Index(Clamp(RoundToInt(focus.x/Size),0,N-1),Clamp(RoundToInt(focus.z/Size),0,N-1)):hover;
            int heading=RoundToInt(angle/3),pitch=RoundToInt(tilt/4);
            int step=DrawingZone&&size<=14?1:size<=14||DrawingZone&&size<=24?ZoneStep:size<=24?4:size<44?8:16;
            if(guideMode==3&&markStep==step&&guideSize==size&&guideEnd==center&&surveyHeading==heading&&surveyPitch==pitch)return;
            guideMode=3;guideSize=size;guideEnd=center;surveyHeading=heading;surveyPitch=pitch;
            guideArt.Clear();surveyPins.Clear();surveyMarks.Clear();
            streetMarks=parcelMarks=activeStakes=0;
            pinRadius=Clamp(size*.048f,.20f,1.85f);
            fineSurvey=size<=24;
            markStep=step;
            if(markStep==1)pinRadius=.19f;
            if(markStep==ZoneStep)pinRadius=Min(pinRadius,.38f);
            pinSpacing=markStep*.72f;
            int x=center%N,z=center/N;
            surveyCenter=Pos(x,z);
            if(FreeLot&&!ZoneCompact&&!reviewingRow&&fineSurvey&&hover>=0){
                var extent=markStep*7;
                for(int i=-6;i<=6;i++){
                    var a=surveyCenter+Vector3.right*(i*markStep);
                    var b=surveyCenter+Vector3.forward*(i*markStep);
                    GridLine(a-Vector3.forward*extent,a+Vector3.forward*extent);
                    GridLine(b-Vector3.right*extent,b+Vector3.right*extent);
                }
            }
            // Subdivide the actual surveyed perimeter, including both arcs of a
            // curved property. The small planning grid never crosses a roof.
            markingSite=StrokeNode;
            if(!reviewingRow&&hover>=0){
                int active=0;
                if(surveyOrder.Count>1){
                    float nearest=float.MaxValue;
                    var cursor=frontCursor??surveyCenter;
                    for(int i=0;i<surveyOrder.Count;i++){
                        var (box,p)=surveyOrder[i];
                        float d=((p?.fit.Center??box.Center)-cursor).sqrMagnitude;
                        if(d<nearest){active=i;nearest=d;}
                    }
                }
                for(int j=0;j<surveyOrder.Count;j++){
                    int i=(j+active)%surveyOrder.Count;
                    var (box,p)=surveyOrder[i];PlotMarks(p,box,j==0,problem!=null);
                }
                if(FreeLot&&surveyOrder.Count==0){
                    var ring=outline.ring;
                    for(int i=0;i+1<ring.Count;i++)
                        MarkSide(FrontageStudy.Position(ring[i]),FrontageStudy.Position(ring[i+1]),i==0,true,false);
                    if(ring.Count>0)SurveyPin(FrontageStudy.Position(ring[ring.Count-1]),titleInk,true);
                }
            }
            if(HasBatch)for(int j=0;j<reviewSites.Count;j++){
                int i=(rowIndex+j)%reviewSites.Count;
                markingSite=i;
                PlotMarks(reviewSites[i],gridReview?reviewBoxes[i]:default,reviewingRow&&j==0,
                    i==rowProblem||reviewingRow&&j==0&&parcelDrag?.issue!=null);
            }
            parcelMarks=surveyMarks.Count;
            markingSite=StreetNode;
            if(size<=49){
                int span=Clamp(CeilToInt(distance*.82f/Size),6,19);
                Boundaries(x-span,z-span,x+span,z+span,NearbyEdge,true);
            }
            if(ZoneCompact&&FreeLot&&!reviewingRow&&fineSurvey&&hover>=0){
                markingSite=GridNode;
                int radius=markStep==1?9:5;
                for(int dz=-radius;dz<=radius;dz++)for(int dx=-radius;dx<=radius;dx++)
                    SurveyPin(surveyCenter+new Vector3(dx*markStep,0,dz*markStep),Geo.C(0xebffff,138),false);
            }
            foreach(var m in surveyMarks)
                guideArt.SurveyMark(m.point,Vector3.right*m.radius,Vector3.forward*m.radius,m.color,false);
            // Upright pegs are reserved for the parcel currently being edited.
            // Tilt them slightly toward the screen even in a top-down view.
            var up=Vector3.Lerp(Vector3.up,cam.transform.up,.36f).normalized;
            foreach(var m in surveyMarks)if(m.stake){
                float r=m.radius*.51f;
                guideArt.SurveyMark(m.point+up*(r*1.9f),cam.transform.right*r,up*(r*2.25f),
                    m.color.Equals(GuideRed)?GuideRed:titleInk,true);
            }
            guideArt.Write(guideRibbon);
        }

        void PlotMarks(CurveParcel p,Footprint box,bool active,bool invalid){
            if(p==null){
                var a=Pos(box.X,box.Z)-new Vector3(8,0,8);
                var w=Vector3.right*(box.Width*Size);var d=Vector3.forward*(box.Depth*Size);
                MarkSide(a,a+w,false,active,invalid);MarkSide(a+w,a+w+d,false,active,invalid);
                MarkSide(a+w+d,a+d,false,active,invalid);MarkSide(a+d,a,false,active,invalid);
                return;
            }
            if(p.free){
                for(int i=0;i<p.ring.Length;i++)MarkSide(p.Point(i),p.Point((i+1)%p.ring.Length),i==0,active,invalid,i);
                return;
            }
            int last=p.Last,end=p.ring.Length-1;
            MarkArc(p,0,last,true,active,invalid);
            MarkArc(p,last+1,end,false,active,invalid);
            MarkSide(p.Point(last),p.Point(last+1),false,active,invalid,last);
            MarkSide(p.Point(end),p.Point(0),false,active,invalid,end);
        }

        void MarkArc(CurveParcel p,int start,int end,bool curb,bool active,bool invalid){
            float length=0;
            for(int i=start;i<end;i++)length+=Vector3.Distance(p.Point(i),p.Point(i+1));
            int steps=Max(1,RoundToInt(length/markStep));
            float offset=0;int k=0;
            for(int i=start;i<end;i++){
                var a=p.Point(i);var b=p.Point(i+1);
                var ink=EdgeLine(a,b,curb,active,invalid);
                float segment=Vector3.Distance(a,b);
                while(k<steps&&k*length/steps<offset+segment){
                    SurveyPin(Vector3.Lerp(a,b,(k*length/steps-offset)/segment),ink,active,segment:i,corner:k==0,curb:curb);k++;
                }
                offset+=segment;
            }
        }

        Color32 EdgeLine(Vector3 a,Vector3 b,bool curb,bool active,bool invalid){
            a.y=b.y=.52f;
            var ink=invalid?GuideRed:curb?curbInk:titleInk;
            var n=GuideSide((b-a).normalized)*pinRadius;
            float width=active?.152f:.09f;
            GuideBand(a,b,n,n,-width-.09f,width+.09f,surveyBase);
            GuideBand(a,b,n,n,-width,width,ink);
            return ink;
        }
        void MarkSide(Vector3 a,Vector3 b,bool curb,bool active,bool invalid,int segment=0){
            var ink=EdgeLine(a,b,curb,active,invalid);
            int steps=Max(1,RoundToInt(Vector3.Distance(a,b)/markStep));
            for(int i=0;i<steps;i++)SurveyPin(Vector3.Lerp(a,b,i/(float)steps),ink,active,segment:segment,corner:i==0,curb:curb||i==0&&segment==1);
        }
        void SurveyPin(Vector3 point,Color32 ink,bool active,bool nearby=false,int segment=0,bool corner=false,bool curb=false){
            point.y=.52f;
            var key=Vector2Int.FloorToInt(new Vector2(point.x,point.z)/pinSpacing);
            for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                if(surveyPins.TryGetValue(key+new Vector2Int(x,z),out int index)){
                    var other=surveyMarks[index];
                    float gap=(point-other.point).sqrMagnitude;
                    if(gap>=pinSpacing*pinSpacing)continue;
                    // Keep the closest stationary snap target under a moving
                    // stake. Otherwise approaching a dot can erase the target.
                    if(other.site==StrokeNode&&markingSite!=StrokeNode&&
                       (!other.covered.HasValue||gap<(other.covered.Value-other.point).sqrMagnitude)){
                        other.covered=point;other.curb=curb;
                        surveyMarks[index]=other;
                    }
                    return;
                }
            surveyPins[key]=surveyMarks.Count;
            bool post=active&&guideSize<36;
            if(post)activeStakes++;
            if(nearby)streetMarks++;
            surveyMarks.Add(new SurveyNode{point=point,color=ink,stake=post,site=markingSite,segment=segment,
                corner=corner,curb=curb,radius=pinRadius*(markingSite==GridNode?.59f:active?1.24f:nearby?.94f:1.03f)});
        }

        void NearbyEdge(Vector3 a,Vector3 b,string label){
            float range=Clamp(guideSize*8.2f,82,300);
            if(((a+b)*.5f-surveyCenter).sqrMagnitude>range*range)return;
            bool property=label=="Property";
            a.y=b.y=.33f;
            if(property){
                var n=GuideSide((b-a).normalized)*pinRadius;
                GuideBand(a,b,n,n,-.084f,.084f,Geo.C(0xeeeff5,190));
            }
            int steps=Max(1,RoundToInt(Vector3.Distance(a,b)/markStep));
            for(int i=0;i<=steps;i++){
                var point=Vector3.Lerp(a,b,i/(float)steps);
                if((point-surveyCenter).sqrMagnitude>range*range)continue;
                SurveyPin(point,property?titleInk:curbInk,false,true,curb:!property);
            }
        }
    }
}
