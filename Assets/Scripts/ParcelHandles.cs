using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool quickZone;
        void ReviewToggle(float x,float y){
            if(PlannerButton(R(x,y,70,31),"Review",!quickZone||holdNextRow,
                "Review before buying · drag parcel edges to resize")){
                quickZone=!quickZone||holdNextRow;
                holdNextRow=false;
            }
        }

        // Edge 0 and 1 are the start and end of the frontage, 2 is the back.
        // Retain the original surveys so successive mouse events never accumulate rounding.
        sealed class ParcelDrag {
            internal int index,neighbor,edge,metres;
            internal CurveParcel original,adjacent;
            internal Tile plan,other;
            internal Vector3 start,axis,node;
            internal Vector2Int target;
            internal Knot knot,twin;
            internal System.Action previous;
            internal string issue;
        }
        ParcelDrag parcelDrag;
        bool ShowGrips=>!gridReview&&!streetStudy&&!pickingFront&&blockTab==0&&!choosingForm&&seamUnlocked;
        bool CanResize(int i)=>!FixedTitle(i)&&(!reviewSites[i].free||reviewSites[i].RectangleShape);

        static int StreetWidth(CurveParcel p){
            if(p.free)return p.FrontMetres;
            float width=0;
            for(int k=0;k<p.Last;k++)width+=Vector3.Distance(p.Point(k),p.Point(k+1));
            return RoundToInt(width);
        }
        static int StreetDepth(CurveParcel p){
            if(!p.free)return RoundToInt(p.depth*.01f);
            if(p.RectangleShape)return p.RearMetres;
            var back=Quaternion.Euler(0,p.fit.yaw,0)*Vector3.forward;
            float deepest=0;
            for(int i=2;i<p.ring.Length;i++)deepest=Max(deepest,Vector3.Dot(p.Point(i)-p.Point(0),back));
            return RoundToInt(deepest);
        }
        int AdjacentParcel(int i,int edge){
            if(edge==2)return -1;
            var p=reviewSites[i];
            for(int j=0;j<reviewSites.Count;j++){
                if(i==j)continue;
                var q=reviewSites[j];
                if(p.free!=q.free)continue;
                if(!p.free){
                    if(p.a==q.a&&p.b==q.b&&p.c==q.c&&p.side==q.side&&
                        (edge==0?p.from==q.to:p.to==q.from))return j;
                }else if(p.ring[edge]==q.ring[1-edge]&&q.ring.Length==4){
                    var a=p.ring[3-edge]-p.ring[edge];var b=q.ring[2+edge]-q.ring[1-edge];
                    if(Vector2.Dot(((Vector2)a).normalized,((Vector2)b).normalized)>.9999f)return j;
                }
            }
            return -1;
        }

        Vector3 ParcelGrip(int i,int edge,out Vector3 axis){
            var p=reviewSites[i];int end=p.ring.Length-1;
            if(edge==2){
                var back=p.free?(p.Point(2)+p.Point(3))*.5f:p.Point(end-p.Last/2);
                axis=(back-p.Portal).normalized;return back;
            }
            int k=edge*p.Last;
            axis=edge==0?(p.Point(1)-p.Point(0)).normalized:(p.Point(k)-p.Point(k-1)).normalized;
            var depth=p.Point(end-k)-p.Point(k);
            int j=AdjacentParcel(i,edge);
            if(j>=0)depth=Vector3.ClampMagnitude(depth,StreetDepth(reviewSites[j]));
            return p.Point(k)+depth*.5f;
        }

        CurveParcel ResizedSite(CurveParcel old,int edge,int metres){
            if(!old.free)return Curves.ResizeBend(tiles,old,edge,metres);
            int width=old.FrontMetres+(edge==0?-metres:edge==1?metres:0);
            int depth=old.RearMetres+(edge==2?metres:0);
            if(width<8||width>96||depth<12||depth>96)return null;
            var p=new CurveParcel{free=true,streetLot=old.streetLot,compactDrive=old.compactDrive,
                street=old.street,ring=(Vector2Int[])old.ring.Clone()};
            var shift=Vector2Int.RoundToInt(((Vector2)(old.ring[edge==2?3:1]-old.ring[0])).normalized*(100*metres));
            p.ring[edge]+=shift;p.ring[edge==2?3:3-edge]+=shift;
            return p.SurveyShape()==null&&Curves.AttachShape(tiles,p)?p:null;
        }

        string CheckResize(int i,CurveParcel p,out Tile plan){
            plan=default;
            if(p==null)return "Keep the lot on the street and within size limits";
            if(StreetWidth(p)<(reviewTiles[i].kind==Kind.Homes?8:12))return "Frontage too narrow";
            int id=RowId(i);
            if(!p.cells.Contains(id))return "Keep the lot’s address inside its boundary";
            var conflict=ParcelConflict(tiles,ParcelBook.For(tiles),p);
            if(conflict!=null)return conflict;
            foreach(int cell in p.cells)if(metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop)return "Transit clearance";
            for(int k=0;k<reviewSites.Count;k++)
                if(k!=parcelDrag.index&&k!=parcelDrag.neighbor&&p.Overlaps(reviewSites[k]))return $"Overlaps lot {k+1}";
            foreach(var gap in skipped)if(gap.site!=null&&p.Overlaps(gap.site))return "Keep the skipped lot clear";
            p.Assign(id);plan=RefitTitle(p,i);
            if(plan.blockForm!=0){
                var shell=p.Envelope(plan);
                if(shell==null||plan.blockForm==2&&!shell.ell||plan.blockForm==3&&!shell.court)return "Keep the selected building shape";
            }
            return BoundaryIssue(p,plan);
        }

        void UpdateParcelDrag(Vector3 at){
            var d=parcelDrag;
            if(d.edge<0){MoveNode(at);return;}
            int i=d.index,j=d.neighbor;
            int m=RoundToInt(Vector3.Dot(at-d.start,d.axis));
            if(m==d.metres)return;
            d.metres=m;d.issue=null;
            var a=d.original;var b=d.adjacent;var t=d.plan;var other=d.other;
            if(m!=0){
                a=ResizedSite(a,d.edge,m);
                d.issue=CheckResize(i,a,out t);
                if(d.issue==null&&j>=0){
                    b=ResizedSite(b,1-d.edge,m);
                    d.issue=CheckResize(j,b,out other);
                    if(d.issue==null&&a.Overlaps(b))d.issue="Keep the boundary clear";
                }
                if(d.issue!=null)return;
            }
            reviewSites[i]=a;reviewTiles[i]=t;
            if(j>=0){reviewSites[j]=b;reviewTiles[j]=other;}
            ReviewQuote();
        }
        void EndParcelDrag(bool cancel){
            var d=parcelDrag;parcelDrag=null;
            if(cancel||d.metres==0||d.issue!=null){
                undoStreet();undoStreet=d.previous;
                if(!cancel&&d.issue!=null)Notify(d.issue);
            }
        }
        void OnApplicationFocus(bool focused){
            if(!focused)ClearParcelTool();
            if(!focused&&zoneSliding)FinishZoneSlider(true);else if(!focused&&parcelDrag!=null)EndParcelDrag(true);
        }

        bool GripArea(float right,Vector2 pt)=>pt.x>14&&pt.x<right-14&&pt.y>93&&pt.y<H-94&&
            !PlanObstructed(R(pt.x-16,pt.y-16,32,32));
        int GripHit(float right,out int index){
            index=rowIndex;
            if(!GripArea(right,mouseUI))return -1;
            int edge=-1;float best=17*17;
            if(CanResize(index))for(int e=0;e<3;e++){
                var pt=Project(ParcelGrip(index,e,out _));
                float dist=(mouseUI-pt).sqrMagnitude;
                if(GripArea(right,pt)&&dist<best){edge=e;best=dist;}
            }
            if(edge!=-1)return edge;
            // The numbered badges remain selectable. A press directly on any
            // other side or rear line also selects its lot and starts a drag.
            foreach(var pt in badgePoints)if((pt-mouseUI).sqrMagnitude<16*16)return -1;
            best=7*7;
            for(int k=0;k<reviewSites.Count;k++){
                int i=(rowIndex+k)%reviewSites.Count;
                if(!CanResize(i))continue;
                var p=reviewSites[i];
                for(int v=p.Last;v<p.ring.Length;v++){
                    var a=Project(p.Point(v));var line=Project(p.Point((v+1)%p.ring.Length))-a;
                    float u=Clamp01(Vector2.Dot(mouseUI-a,line)/Max(.01f,line.sqrMagnitude));
                    float dist=(a+u*line-mouseUI).sqrMagnitude;
                    if(dist>=best)continue;
                    best=dist;index=i;edge=v==p.Last?1:v==p.ring.Length-1?0:2;
                }
            }
            return edge;
        }
        void ParcelPointer(float right){
            var e=Event.current;
            Vector3 Pointer()=>Ground(new Vector3(mouseUI.x*scale,Screen.height-mouseUI.y*scale,0));
            if(parcelDrag!=null){
                if(e.type==EventType.MouseDown){if(e.button==1)EndParcelDrag(true);e.Use();}
                else if((e.type==EventType.MouseDrag||e.type==EventType.MouseUp)&&e.button==0){
                    UpdateParcelDrag(Pointer());
                    if(e.type==EventType.MouseUp)EndParcelDrag(false);
                    e.Use();
                }
                return;
            }
            if(!ShowGrips||e.type!=EventType.MouseDown||e.button!=0)return;
            int edge=GripHit(right,out int i);
            if(ZoneCompact&&GripArea(right,mouseUI)&&!OverArrow(edge,i)&&PickNode(mouseUI,Pointer(),out var dot,true)){
                e.Use();StartNode(dot,Pointer());return;
            }
            if(edge<0)return;
            e.Use();
            StartBoundary(i,edge,Pointer());
        }
        bool OverArrow(int edge,int index)=>edge>=0&&index==rowIndex&&
            (Project(ParcelGrip(index,edge,out _))-mouseUI).sqrMagnitude<11*11;

        void StartBoundary(int i,int edge,Vector3 start){
            int j=AdjacentParcel(i,edge);
            if(j>=0&&!CanResize(j)){Notify("The adjacent lot is fixed");return;}
            if(i!=rowIndex){rowIndex=i;ReviewQuote();}
            ParcelGrip(i,edge,out var axis);
            parcelDrag=new ParcelDrag{index=i,neighbor=j,edge=edge,axis=axis,start=start,previous=undoStreet,
                original=reviewSites[i],adjacent=j>=0?reviewSites[j]:null,plan=reviewTiles[i],other=j>=0?reviewTiles[j]:default};
            RememberStreet();
        }

        void ParcelGrips(float right){
            if(!ShowGrips||Event.current.type!=EventType.Repaint)return;
            var d=parcelDrag;
            int hot=GripHit(right,out int hovered);
            if(d!=null){hovered=rowIndex;hot=d.edge;}
            if(ZoneCompact){
                if(d!=null&&d.edge<0){
                    var target=d.metres==0?d.node:FrontageStudy.Position(d.target);
                    if(d.issue!=null&&d.axis==Vector3.zero){
                        int n=d.original.ring.Length,at=d.knot.index;
                        DesignLine(Project(d.original.Point((at+n-1)%n)),Project(target),2,Rose);
                        DesignLine(Project(target),Project(d.original.Point((at+(d.knot.insert?0:1))%n)),2,Rose);
                    }
                    NodeHalo(target,d.issue==null?Mint:Rose);
                    return;
                }
                if(d==null&&GripArea(right,mouseUI)&&!OverArrow(hot,hovered)&&
                    PickNode(mouseUI,Ground(new Vector3(mouseUI.x*scale,Screen.height-mouseUI.y*scale,0)),out var dot,true)){
                    NodeHalo(dot.point,Mint);hot=-1;
                }
            }
            void Draw(int i,int edge){
                var center=ParcelGrip(i,edge,out var axis);
                var pt=Project(center);
                if(!GripArea(right,pt))return;
                int j=AdjacentParcel(i,edge);
                bool selected=i==hovered&&edge==hot;
                Color tint=j>=0&&!CanResize(j)?SecondaryInk:selected?d?.issue!=null?Rose:Mint:White;
                float r=selected?14:11;
                Fill(R(pt.x-r-2,pt.y-r-2,2*r+4,2*r+4),Ink,r+2);
                Fill(R(pt.x-r,pt.y-r,2*r,2*r),tint,r);
                var v=(Project(center+axis)-pt).normalized;
                var normal=new Vector2(-v.y,v.x);
                DesignLine(pt-v*6,pt+v*6,2,Ink);
                for(int s=-1;s<=1;s+=2){
                    var end=pt+v*(6*s);
                    DesignLine(end,pt+v*(2*s)+normal*4,2,Ink);
                    DesignLine(end,pt+v*(2*s)-normal*4,2,Ink);
                }
            }
            if(CanResize(rowIndex))for(int edge=0;edge<3;edge++)Draw(rowIndex,edge);
            if(hovered!=rowIndex&&hot>=0)Draw(hovered,hot);
            if(ZoneCompact)return;
            int index=hot>=0?hovered:rowIndex;
            var p=reviewSites[index];
            string label=$"Lot {index+1}    {StreetWidth(p)} × {StreetDepth(p)} m   ·   {p.fit.area} m²";
            string hint=CanResize(index)?"Drag edges to resize":"Fixed lot";
            if(d!=null){
                if(d.neighbor>=0)label+=$"    Lot {d.neighbor+1}    {StreetWidth(reviewSites[d.neighbor])} m wide";
                hint=d.issue??$"{d.metres:+0;-0;0} m    ·    Esc to cancel";
            }
            float w=d==null?388:d.issue==null?520:636;
            var rect=R((right-w)/2,H-138,w,35);
            Fill(rect,Ink,9);
            Txt(rect,label+"     "+hint,14,d?.issue!=null?Rose:White,true,1);
        }
    }
}
