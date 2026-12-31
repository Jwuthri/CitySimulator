using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.FrontageStudy;

namespace Haven
{
    public sealed partial class Mayor
    {
        SurveyNode? snappedNode;
        bool dotPress;
        bool DotStroke=>ZoneCompact&&anchor>=0&&dotPress&&frontPress.HasValue&&frontCursor.HasValue;
        bool ReleaseSnap=>Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt);

        // Work in UI pixels, including the raised end of each stake. The
        // temporary outline must never attract its own moving end point.
        bool PickNode(Vector2 mouse,Vector3 ground,out SurveyNode node,bool edit=false){
            node=default;
            if(!ZoneCompact||guideMode!=3||distance>680||Painting&&!edit||
               (HasBatch?streetStudy:view.zoneBuildings)||!edit&&ReleaseSnap)return false;
            float best=11*11;
            float range=Max(6,distance*.085f);
            bool found=false;
            var up=Vector3.Lerp(Vector3.up,cam.transform.up,.36f).normalized;
            foreach(var sample in surveyMarks){
                var m=sample;
                if((m.point-ground).sqrMagnitude>range*range)continue;
                if(edit){
                    if(m.site<0||m.site>=reviewSites.Count||FixedTitle(m.site))continue;
                }else{
                    if(parcelDrag!=null&&(m.site==parcelDrag.index||m.site==parcelDrag.neighbor))continue;
                    if(m.site==StrokeNode){
                        if(!m.covered.HasValue)continue;
                        m.point=m.covered.Value;m.stake=false;
                    }
                    if(!FreeLot&&parcelDrag==null&&!m.curb)continue;
                }
                var screen=cam.WorldToScreenPoint(m.point);
                if(screen.z<=0)continue;
                var delta=mouse-UIPosition(screen);
                if(m.stake){
                    var stem=Project(m.point+up*(m.radius*1.85f))-UIPosition(screen);
                    delta-=stem*Clamp01(Vector2.Dot(delta,stem)/Max(.01f,stem.sqrMagnitude));
                }
                float d=delta.sqrMagnitude;
                if(d>=best)continue;
                found=true;best=d;node=m;
            }
            return found;
        }
        Vector3 SurveyPointer(Vector2 mouse,Vector3 ground,bool start){
            snappedNode=null;
            if(start)dotPress=false;
            if(PickNode(mouse,ground,out var m)){
                m.point.y=0;snappedNode=m;
                if(start)dotPress=m.curb;
                return m.point;
            }
            return new Vector3(Round(ground.x),0,Round(ground.z));
        }

        void NodeHalo(Vector3 point,Color color){
            var at=Project(point);
            Fill(R(at.x-9,at.y-9,18,18),Ink,9);
            Fill(R(at.x-7,at.y-7,14,14),color,7);
            Fill(R(at.x-4,at.y-4,8,8),Ink,4);
        }
        void SurveyHover(){
            if(Event.current.type!=EventType.Repaint||hover<0||Painting||!GripArea(W,mouseUI))return;
            if(snappedNode.HasValue&&!ReleaseSnap)NodeHalo(snappedNode.Value.point+Vector3.up*.52f,Mint);
            if(DotStroke&&!FreeLot)NodeHalo(frontPress.Value+Vector3.up*.52f,Gold);
        }

        // An endpoint moves the existing corner. An intermediate dot pulls
        // a new vertex out of the edge. Both sides use identical centimetres.
        readonly struct Knot {
            internal readonly int index;
            internal readonly bool insert;
            internal Knot(int segment,bool atCorner){index=atCorner?segment:segment+1;insert=!atCorner;}
        }
        static bool MatchingKnot(CurveParcel p,Vector2Int at,out Knot knot){
            knot=default;
            if(!p.free)return false;
            for(int i=0;i<p.ring.Length;i++){
                if(p.ring[i]!=at)continue;
                knot=new Knot(i,true);return true;
            }
            for(int i=1;i<p.ring.Length;i++){
                var a=p.ring[i];Vector2 line=p.ring[(i+1)%p.ring.Length]-a;
                float u=Vector2.Dot(at-a,line)/line.sqrMagnitude;
                if(u<=0||u>=1||((Vector2)(at-a)-line*u).sqrMagnitude>1)continue;
                knot=new Knot(i,false);return true;
            }
            return false;
        }
        void StartNode(SurveyNode m,Vector3 start){
            int i=m.site;
            var p=reviewSites[i];
            if(i!=rowIndex){rowIndex=i;ReviewQuote();}
            batchAll=false;
            if(!p.free){
                int edge=m.segment==p.ring.Length-1||m.corner&&m.segment==0?0:m.segment==p.Last?1:2;
                StartBoundary(i,edge,start);return;
            }
            // The access edge stays on its street. Its two ends adjust the
            // whole side of a rectangular title, including a shared seam.
            if(p.RectangleShape&&(m.segment==0||m.corner&&m.segment==1)){
                StartBoundary(i,m.corner?m.segment:2,start);return;
            }
            if(m.segment==0&&!m.corner){
                var back=Quaternion.Euler(0,p.fit.yaw,0)*Vector3.forward;
                parcelDrag=new ParcelDrag{index=i,neighbor=-1,edge=-1,start=start,previous=undoStreet,original=p,
                    plan=reviewTiles[i],node=m.point,axis=back};
                RememberStreet();return;
            }
            var d=new ParcelDrag{index=i,neighbor=-1,edge=-1,start=start,previous=undoStreet,original=p,
                plan=reviewTiles[i],node=m.point,knot=new Knot(m.segment,m.corner)};
            for(int j=0;j<reviewSites.Count;j++){
                if(j==i||!MatchingKnot(reviewSites[j],Cm(m.point),out var k))continue;
                if(FixedTitle(j)){Notify("The adjacent lot is fixed");return;}
                d.neighbor=j;d.adjacent=reviewSites[j];d.other=reviewTiles[j];d.twin=k;break;
            }
            parcelDrag=d;RememberStreet();
        }

        CurveParcel PullNode(CurveParcel original,Knot knot,Vector2Int target,out string issue){
            var ring=new List<Vector2Int>(original.ring);
            if(parcelDrag.axis!=Vector3.zero){
                var delta=target-Cm(parcelDrag.node);
                for(int i=2;i<ring.Count;i++)ring[i]+=delta;
            }else if(knot.insert)ring.Insert(knot.index,target);
            else ring[knot.index]=target;
            // Straightening a kink removes it, including on the adjoining lot.
            if(ring.Count>4&&knot.index>=2){
                var before=ring[knot.index-1];var after=ring[(knot.index+1)%ring.Count];
                if(Cross(before,target,after)==0&&Vector2.Dot(target-before,target-after)<=0)ring.RemoveAt(knot.index);
            }
            var p=new CurveParcel{free=true,street=original.street,ring=ring.ToArray(),compactDrive=original.compactDrive};
            p.streetLot=original.streetLot&&p.RectangleShape&&ring.TrueForAll(v=>v.x%100==0&&v.y%100==0);
            issue=p.SurveyShape();
            if(issue==null&&!Curves.AttachShape(tiles,p))issue="Keep the first edge on a street";
            return p;
        }
        void MoveNode(Vector3 at){
            var d=parcelDrag;
            Vector3 offset=at-d.start;
            var target=d.node+new Vector3(Round(offset.x),0,Round(offset.z));
            if(offset.sqrMagnitude>=1&&PickNode(mouseUI,at,out var other))target=other.point;
            if(d.axis!=Vector3.zero)target=d.node+d.axis*Round(Vector3.Dot(target-d.node,d.axis));
            else if(d.knot.index<2){
                var front=(d.original.Point(1)-d.original.Point(0)).normalized;
                target=d.node+front*Vector3.Dot(target-d.node,front);
            }
            var next=Cm(target);
            if(next==d.target)return;
            d.target=next;d.metres=RoundToInt(Vector2Int.Distance(next,Cm(d.node))*.01f);
            d.issue=null;
            var a=d.original;var b=d.adjacent;var t=d.plan;var u=d.other;
            if(d.metres>0){
                a=PullNode(a,d.knot,next,out d.issue);
                if(d.issue==null)d.issue=CheckResize(d.index,a,out t);
                if(d.issue==null&&b!=null){
                    b=PullNode(b,d.twin,next,out d.issue);
                    if(d.issue==null)d.issue=CheckResize(d.neighbor,b,out u);
                    if(d.issue==null&&a.Overlaps(b))d.issue="Keep the boundary clear";
                }
                if(d.issue!=null)return;
            }
            reviewSites[d.index]=a;reviewTiles[d.index]=t;
            if(b!=null){reviewSites[d.neighbor]=b;reviewTiles[d.neighbor]=u;}
            ReviewQuote();
        }
    }
}
