using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.FrontageStudy;
using static Haven.Grid;

namespace Haven
{
    public static partial class Curves
    {
        internal sealed partial class FrontRun
        {
            internal static FrontRun FromSite(Tile[] map,CurveParcel site){
                var path=new Arc(site.a,site.c,site.b);
                Front At(int station){
                    float u=station/(float)Stations;
                    return new Front(path.Point(u),Side(path.Tangent(u))*site.side,site.street,u);
                }
                return new FrontRun(map,At(site.from),At(site.to),1);
            }
            // Preserve the exact stations at both ends. Reprojecting rounded
            // points can leave slivers between an edited lot and its neighbour.
            internal CurveParcel Section(Tile[] map,CurveParcel site,float lo,float hi,CurveParcel merge=null){
                float span=target-origin;
                if(span<.01f)return null;
                float a=origin+lo*span,b=origin+hi*span;
                if(a<-.01f||b>Length+.01f)return null;
                int StationAt(float fraction,float metres)=>fraction==0?site.from:fraction==1?site.to:Station(metres);
                if(merge!=null){
                    int first=Min(site.from,merge.from),last=Max(site.to,merge.to);
                    return SliceStations(map,first,last,Distance(last/(float)Stations)-Distance(first/(float)Stations),site.depth);
                }
                return SliceStations(map,StationAt(lo,a),StationAt(hi,b),b-a,site.depth);
            }
            internal float Fraction(Vector3 point){
                float best=float.MaxValue,d=0;
                for(int i=0;i<length.Count;i++){
                    var edge=Edge(Lerp(start,end,i/(float)(length.Count-1)));
                    float gap=(point-edge).sqrMagnitude;
                    if(gap<best){best=gap;d=length[i];}
                }
                return (d-origin)/Max(.01f,target-origin);
            }
        }
    }

    internal sealed partial class CurveParcel
    {
        // The first side must stay first. The rest of the perimeter can have
        // different setbacks, sloping sides and intermediate survey dots.
        internal static List<Vector2Int> ClipFront(List<Vector2Int> polygon,Vector2Int cut,Vector2Int back,bool right){
            var output=new List<Vector2Int>();
            long Side(Vector2Int v)=>Cross(cut,back,v);
            bool keepPositive=(Side(polygon[1])>0)==right;
            int crossings=0;
            for(int i=0;i<polygon.Count;i++){
                var a=polygon[i];var b=polygon[(i+1)%polygon.Count];
                long l=Side(a),r=Side(b);
                if(l==0||(l>0)==keepPositive)output.Add(a);
                if((l<0)!=(r<0))crossings++;
                if(l<0&&r>0||l>0&&r<0)
                    output.Add(a+Vector2Int.RoundToInt((Vector2)(b-a)*(l/(float)(l-r))));
            }
            // Reject a split through an inlet that would create an island.
            return crossings==2&&output.Count>=4?output:null;
        }

        internal static List<Vector2Int> JoinedBoundary(CurveParcel a,CurveParcel b){
            // Orient both surveys in street order, even for opposing strokes.
            var left=new List<Vector2Int>(a.ring);
            var right=new List<Vector2Int>(b.ring);
            if(a.winding!=b.winding){
                right.Reverse(0,2);right.Reverse(2,right.Count-2);
            }
            if(left[0]==right[1])(left,right)=(right,left);
            if(left[1]!=right[0]||Cross(left[0],left[1],right[1])!=0||
                Vector2.Dot(left[1]-left[0],right[1]-right[0])<=0)return null;
            // Walk the common seam out from the curb. Preserve the step where
            // one garden extends beyond the other, including a kink in the seam.
            int i=2,j=right.Count-1;
            var common=left[1];
            while(i<left.Count&&j>=2&&left[i]==right[j]){common=left[i++];j--;}
            bool shared=i<left.Count&&j>=2&&Cross(common,left[i],right[j])==0&&
                Vector2.Dot(left[i]-common,right[j]-common)>0;
            if(i==2&&!shared)return null;
            var ring=new List<Vector2Int>{left[0],right[1]};
            for(int k=2;k<=j;k++)ring.Add(right[k]);
            if(!shared)ring.Add(common);
            for(;i<left.Count;i++)ring.Add(left[i]);
            return ring;
        }
    }

    public sealed partial class Mayor
    {
        sealed class ParcelChange {
            internal readonly List<CurveParcel> sites=new();
            internal readonly List<Tile> plans=new();
            internal int partner=-1;
            internal bool copies;
            internal string issue;
        }
        bool EditablePlan(int i)=>!FixedTitle(i)&&!reviewTiles[i].district.historic&&!reviewSites[i].painted;

        CurveParcel FitOutline(List<Vector2Int> ring,out string error){
            error="Leave one continuous street frontage";
            if(ring==null||ring.Count<4)return null;
            for(int i=ring.Count-1;i>=2&&ring.Count>4;i--){
                var before=ring[i-1];var after=ring[(i+1)%ring.Count];
                if(Cross(before,ring[i],after)==0&&Vector2.Dot(before-ring[i],after-ring[i])<=0)ring.RemoveAt(i);
            }
            var site=new CurveParcel{free=true,ring=ring.ToArray()};
            site.streetLot=site.RectangleShape&&site.FrontMetres<=96&&site.RearMetres<=96&&
                ring.TrueForAll(v=>v.x%100==0&&v.y%100==0);
            error=site.SurveyShape();
            if(error==null&&!Curves.AttachShape(tiles,site))error="Keep the front on a street";
            return error==null?site:null;
        }

        ParcelChange Partition(CurveParcel source,int count,float cut=.5f,float slope=0,Curves.FrontRun run=null){
            var change=new ParcelChange();
            if(!source.free)run??=Curves.FrontRun.FromSite(tiles,source);
            var width=StreetWidth(source);
            var axis=(Vector2)(source.ring[1]-source.ring[0]);
            var back=new Vector2(-axis.y,axis.x)*source.winding;
            var rest=source.free?new List<Vector2Int>(source.ring):null;
            float lo=0;
            for(int k=1;k<=count;k++){
                float hi=k==count?1:count==2?cut:k/(float)count;
                if(source.free&&source.RectangleShape)hi=Round(hi*width)/width;
                CurveParcel p;
                if(!source.free)p=run.Section(tiles,source,lo,hi);
                else{
                    var part=rest;
                    if(k<count){
                        var origin=source.ring[0]+Vector2Int.RoundToInt(axis*hi);
                        var end=origin+Vector2Int.RoundToInt(back+axis*slope);
                        part=CurveParcel.ClipFront(rest,origin,end,false);
                        rest=CurveParcel.ClipFront(rest,origin,end,true);
                        if(rest==null){change.issue="Move the cut away from the notch";return change;}
                    }
                    p=FitOutline(part,out change.issue);
                }
                if(p==null){change.issue??="Leave two usable street edges";return change;}
                change.sites.Add(p);lo=hi;
            }
            change.issue=CheckLayout(change);
            return change;
        }
        ParcelChange CombinePlan(int index){
            var change=new ParcelChange{partner=index};
            if(index<0||index==rowIndex||!EditablePlan(index)){
                change.issue="Choose an adjoining lot";return change;
            }
            var a=reviewSites[rowIndex];var b=reviewSites[index];
            CurveParcel p=null;
            if(a.free&&b.free)p=FitOutline(CurveParcel.JoinedBoundary(a,b),out change.issue);
            else if(!a.free&&!b.free&&a.a==b.a&&a.b==b.b&&a.c==b.c&&a.side==b.side&&
                    a.depth==b.depth&&(a.from==b.to||a.to==b.from))
                p=Curves.FrontRun.FromSite(tiles,a).Section(tiles,a,0,1,b);
            if(p==null){change.issue??="Choose lots on the same street edge";return change;}
            if(Abs(p.fit.area-a.fit.area-b.fit.area)>(a.free?1:4)){
                change.issue="Keep the outside boundary intact";return change;
            }
            change.sites.Add(p);
            change.issue=CheckLayout(change);
            return change;
        }

        ParcelChange CopyAlongStreet(CurveParcel source,int steps,Curves.FrontRun run){
            var change=new ParcelChange{copies=true};
            int direction=steps<0?-1:1;
            if(!source.free)run??=Curves.FrontRun.FromSite(tiles,source);
            for(int n=1;n<=Abs(steps);n++){
                int offset=direction*n;
                CurveParcel p;
                if(source.free){
                    var delta=(source.ring[1]-source.ring[0])*offset;
                    var ring=new List<Vector2Int>();
                    foreach(var v in source.ring)ring.Add(v+delta);
                    p=FitOutline(ring,out change.issue);
                    if(p!=null){
                        var road=tiles[p.street];
                        if(Curves.Curved(road)||road.RoadWidth!=tiles[source.street].RoadWidth||
                           (Curves.Center(tiles,p.street)-p.Portal).sqrMagnitude>225)p=null;
                    }
                }else p=run.Section(tiles,source,offset,offset+1);
                if(p==null){change.issue??="End of street";break;}
                change.sites.Add(p);
            }
            if(change.sites.Count==0)change.issue??="Drag past either side";
            if(change.issue==null)change.issue=CheckLayout(change);
            return change;
        }

        // Validate the complete replacement before touching the review list.
        // A narrow strip can straddle two 16 m cells. Match the tentative
        // addresses together so a flexible neighbour can yield the only free cell.
        string CheckLayout(ParcelChange change){
            var sites=change.sites;
            if(reviewSites.Count+sites.Count-(change.copies?0:change.partner>=0?2:1)>128)return "128 lots per purchase";
            bool Keep(int i)=>change.copies||i!=rowIndex&&i!=change.partner;
            var used=new HashSet<int>();
            for(int i=0;i<reviewSites.Count;i++)if(Keep(i))used.Add(RowId(i));
            foreach(var gap in skipped)if(gap.site!=null)used.Add(gap.site.address);
            var original=reviewTiles[rowIndex];
            var candidates=new List<int>[sites.Count];
            for(int i=0;i<sites.Count;i++){
                var p=sites[i];p.compactDrive=reviewSites[rowIndex].compactDrive;
                if(StreetWidth(p)<(original.kind==Kind.Homes?8:12))return "Frontage too narrow";
                var conflict=ParcelConflict(tiles,ParcelBook.For(tiles),p,allowCut:true);
                if(conflict!=null)return conflict;
                for(int j=0;j<reviewSites.Count;j++)if(Keep(j)&&p.Overlaps(reviewSites[j]))return $"Overlaps lot {j+1}";
                foreach(var gap in skipped)if(gap.site!=null&&p.Overlaps(gap.site))return "Keep the skipped lot clear";
                for(int j=0;j<i;j++)if(p.Overlaps(sites[j]))return "Lots overlap";
                var cells=candidates[i]=new List<int>();
                foreach(int id in p.cells){
                    if(metro.Overhead(id)||rail.Overhead(id)||tiles[id].metroStop)return "Transit clearance";
                    if(!p.free&&earth.pools.ContainsKey(id))return "Drain the frontage";
                    if(!used.Contains(id)&&tiles[id].kind==Kind.Empty)cells.Add(id);
                }
                float Dist(int id)=>(p.frame-Pos(id%N,id/N)).sqrMagnitude;
                cells.Sort((x,y)=>Dist(x).CompareTo(Dist(y)));
            }
            var taken=new Dictionary<int,int>();
            bool AssignLot(int index,HashSet<int> seen){
                foreach(int id in candidates[index]){
                    if(!seen.Add(id))continue;
                    if(taken.TryGetValue(id,out int other)&&!AssignLot(other,seen))continue;
                    taken[id]=index;sites[index].Assign(id);return true;
                }
                return false;
            }
            for(int i=0;i<sites.Count;i++)if(!AssignLot(i,new HashSet<int>()))return "Leave space for each address";
            foreach(var p in sites){
                var t=original;
                t.parcel=default;t.district=default;t.benchCut=0;t.siteScore=default;
                t.retainShell=false;t.level=0;
                t=p.DistrictModel(tiles,t);
                string error=BoundaryIssue(p,t);
                if(error!=null)return error;
                change.plans.Add(t);
            }
            return null;
        }
        void AcceptLayout(ParcelChange change){
            if(change==null||change.issue!=null||change.sites.Count==0||change.plans.Count!=change.sites.Count)return;
            var prior=undoStreet;
            RememberStreet();
            var restore=undoStreet;
            int at=rowIndex;
            if(change.copies)at++;
            else{
                reviewSites.RemoveAt(at);reviewTiles.RemoveAt(at);
                if(change.partner>=0){
                    int other=change.partner>at?change.partner-1:change.partner;
                    reviewSites.RemoveAt(other);reviewTiles.RemoveAt(other);
                    if(other<at)at--;
                }
            }
            reviewSites.InsertRange(at,change.sites);reviewTiles.InsertRange(at,change.plans);
            rowIndex=at;batchAll=false;
            ReviewQuote();
            undoStreet=()=>{restore();undoStreet=prior;};
        }
    }
}
