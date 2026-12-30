using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.FrontageStudy;

namespace Haven {
    public sealed partial class Mayor {
        // The clicked road determines both the side and how far to continue.
        // Keep the original plot's address. Only the outer edge may move.
        bool TurnRow(int target){
            if(gridReview||paired||(uint)target>=Count||tiles[target].kind!=Kind.Road||
                tiles[target].mapped||tiles[target].land!=Land.Plain)return false;
            var road=tiles[target];bool arc=Curves.Curved(road);
            var at=Curves.Center(tiles,target);
            int i=0;
            for(int j=1;j<reviewSites.Count;j++)
                if((reviewSites[j].Portal-at).sqrMagnitude<(reviewSites[i].Portal-at).sqrMagnitude)i=j;
            var source=reviewSites[i];var front=tiles[source.street];
            if(source.street==target||front.group!=road.group||road.roundabout)return false;
            var right=(source.Point(source.Last)-source.Point(0)).normalized;
            var back=(source.frame-source.Portal).normalized;
            var axis=arc?Curves.RowTangent(road,(road.curveFrom+road.curveTo)*.5f):
                (Streets.Links(tiles,target%N,target/N)&10)!=0?Vector3.right:Vector3.forward;
            if(Vector3.Dot(axis,back)<0)axis=-axis;
            if(Vector3.Dot(axis,back)<.45f)return false;
            var inward=Vector3.Cross(Vector3.up,axis);
            if(Vector3.Dot(inward,source.frame-at)<0)inward=-inward;
            int end=Vector3.Dot(inward,right)>0?0:1;
            var edge=source.Point(end==0?0:source.Last);
            var rear=source.Point(end==0?source.ring.Length-1:source.Last+1);
            var curb=at+inward*(road.RoadWidth*.5f);
            float reach=Vector3.Dot(at-rear,axis);
            if(reach<10||reach>360||Abs(Vector3.Dot(edge-curb,inward))>48&&!arc)return false;
            var oldUndo=undoStreet;RememberStreet();
            int initial=reviewSites.Count;
            var book=ParcelBook.For(tiles);
            bool clipped=false;
            if(!arc&&source.free&&source.ring.Length==4&&!FixedTitle(i)&&reviewTiles[i].blockForm==0){
                var outward=end==1?right:-right;
                float advance=Vector3.Dot(edge-curb,inward)/Max(.1f,-Vector3.Dot(inward,outward));
                var tip=edge+outward*advance;
                var last=rear+outward*(Vector3.Dot(rear-curb,inward)/Max(.1f,-Vector3.Dot(inward,outward)));
                var ring=new System.Collections.Generic.List<Vector2Int>(source.ring);
                ring[end]=Cm(tip-outward*3);
                ring[3-end]=Cm(last);
                ring.Insert(end==1?2:4,Cm(tip+axis*3));
                var corner=new CurveParcel{free=true,ring=ring.ToArray()};
                if(corner.SurveyShape()==null&&Curves.AttachShape(tiles,corner)&&corner.cells.Contains(source.address)&&
                    ParcelConflict(tiles,book,corner)==null&&!reviewSites.Exists(s=>s!=source&&corner.Overlaps(s))&&
                    !corner.cells.Exists(c=>metro.Overhead(c)||rail.Overhead(c)||tiles[c].metroStop)){
                    corner.Assign(source.address);
                    var plan=RefitTitle(corner,i);
                    if(BoundaryIssue(corner,plan)==null){
                        reviewSites[i]=corner;reviewTiles[i]=plan;clipped=true;
                        reach=Vector3.Dot(at-last,axis);
                        heldGaps.RemoveAll(g=>g.a*100==source.ring[end]||g.b*100==source.ring[end]);
                    }
                }
            }
            // Survey outward from the back of the corner. A curved arm uses
            // the same stations and ownership checks as an ordinary stroke.
            float depth=Clamp(Round(Vector3.Distance(edge,rear)),12,64);
            float width=Clamp(Round(Vector3.Distance(source.Point(0),source.Point(source.Last))),14,48);
            float distanceToEnd=Floor(reach+.001f);
            var origin=curb-axis*distanceToEnd;
            Curves.FrontRun run=null;
            int direction=1;
            if(arc){
                float u=(road.curveFrom+road.curveTo)*.5f;
                direction=Vector3.Dot(Curves.RowTangent(road,u),axis)>0?1:-1;
                var f=new Curves.Front(default,inward,target,u);
                run=new Curves.FrontRun(tiles,f,f,direction);
                distanceToEnd=Min(distanceToEnd,direction>0?run.target:run.Length-run.target);
            }
            fittingGap=true;
            try{
                for(float s=0;s+12<=distanceToEnd&&reviewSites.Count<FollowLimit;){
                    float next=Min(s+width,distanceToEnd);
                    if(distanceToEnd-next<12)next=distanceToEnd;
                    CurveParcel p;
                    if(arc){
                        p=run.Slice(tiles,run.target-direction*(distanceToEnd-s),run.target-direction*(distanceToEnd-next),RoundToInt(depth*100));
                        if(p==null||AllocateParcel(p,book)!=null){s+=2;continue;}
                    }else{
                        var a=origin+axis*s;var b=origin+axis*next;
                        p=new CurveParcel{free=true,ring=new[]{Cm(a),Cm(b),Cm(b+inward*depth),Cm(a+inward*depth)}};
                        if(!EndFits(p,rowBase)||Curves.Curved(tiles[p.street])||
                            Abs(Vector3.Dot(Curves.Center(tiles,p.street)-at,inward))>.2f){s+=2;continue;}
                    }
                    var t=p.DistrictModel(tiles,rowBase);
                    if(BoundaryIssue(p,t)!=null||skipped.Exists(d=>d.site!=null&&d.site.Overlaps(p))){s+=2;continue;}
                    reviewSites.Add(p);reviewTiles.Add(t);s=next;
                }
            }finally{fittingGap=false;}
            if(reviewSites.Count>initial){
                rowIndex=i;ReviewQuote();
                if(rowError==null){Notify(clipped?"Clipped corner · Undo to restore":"Open corner · Existing titles kept");return true;}
            }
            undoStreet();undoStreet=oldUndo;return false;
        }
    }
}
