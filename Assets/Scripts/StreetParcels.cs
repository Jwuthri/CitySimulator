using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public static partial class Curves
    {
        const int Stations=1000000;
        const float PropertyLine=WalkEdge+.18f;

        // Survey the actual offset edge. Distance on the inside can be
        // considerably shorter than distance along the road centreline.
        internal sealed partial class FrontRun
        {
            readonly Tile parent;
            readonly Arc arc;
            readonly int side;
            readonly List<int> road=new();
            readonly List<float> length=new();
            readonly float start,end;
            internal readonly int direction;
            internal readonly float origin,target;
            internal float Length=>length[length.Count-1];
            Vector3 Edge(float u)=>arc.Point(u)+Side(arc.Tangent(u))*(side*PropertyOffset(parent.corridor));
            internal float ParameterAt(float d)=>Station(d)/(float)Stations;
            internal Vector3 PointAt(float d)=>Edge(ParameterAt(d));
            internal void MarkRun(HashSet<int> visited){foreach(int id in road)visited.Add(id);}
            internal Vector3 NormalAt(float d)=>Side(arc.Tangent(ParameterAt(d)))*side;
            internal Vector3[] Margin(float from,float depth)=>Margin(from,depth,target);
            internal Vector3[] Margin(float from,float depth,float target){
                int n=CeilToInt(Abs(target-from)/3)+1;
                var ring=new Vector3[2*n];
                for(int i=0;i<n;i++){
                    float u=Station(Lerp(from,target,i/(float)(n-1)))/(float)Stations;
                    ring[i]=Edge(u)+Vector3.up*.5f;
                    ring[ring.Length-1-i]=ring[i]+Side(arc.Tangent(u))*(side*depth);
                }
                return ring;
            }
            float Distance(float u){
                float s=Clamp01((u-start)/(end-start))*(length.Count-1);
                int i=Min(length.Count-2,(int)s);
                return Lerp(length[i],length[i+1],s-i);
            }
            int Station(float distance){
                int j=length.BinarySearch(Clamp(distance,0,Length));
                if(j<0)j=~j;
                int i=Max(0,j-1);
                float k=i+InverseLerp(length[i],length[i+1],distance);
                return RoundToInt(Stations*Lerp(start,end,k/(length.Count-1)));
            }
            internal FrontRun(Tile[] map,Front first,Front last,int sign){
                parent=map[first.road];arc=new Arc(parent);
                side=Vector3.Dot(Side(arc.Tangent(first.u)),first.outward)<0?-1:1;
                direction=first.u==last.u?sign:first.u<last.u?1:-1;
                road.Add(first.road);
                // Only an unbroken chain of eligible, built intervals counts.
                for(int step=-1;step<=1;step+=2){
                    int id=first.road;
                    for(int j=0;j<128;j++){
                        int next=-1;
                        foreach(int offset in Offsets){
                            int n=id+offset;
                            if((uint)n>=Count||Abs(n%N-id%N)>1)continue;
                            ref var t=ref map[n];
                            if(!Same(parent,t)||t.corridor!=parent.corridor||t.mapped||t.land!=Land.Plain||t.curveTo<=t.curveFrom)continue;
                            if(step<0?t.curveTo==map[id].curveFrom:t.curveFrom==map[id].curveTo){next=n;break;}
                        }
                        if(next<0)break;
                        if(step<0)road.Insert(0,next);else road.Add(next);
                        id=next;
                    }
                }
                start=map[road[0]].curveFrom;end=map[road[road.Count-1]].curveTo;
                int count=Clamp(CeilToInt((end-start)*Max(arc.Derivative(start).magnitude,arc.Derivative(end).magnitude)/1.5f),8,8192);
                var previous=Edge(start);
                length.Add(0);
                for(int j=1;j<=count;j++){
                    var p=Edge(Lerp(start,end,j/(float)count));
                    length.Add(Length+(p-previous).magnitude);previous=p;
                }
                origin=Distance(first.u);target=Distance(last.u);
            }
            internal float Snap(ParcelBook book,float d){
                float best=3.01f,result=d;
                var edge=Edge(Station(d)/(float)Stations);
                int col=RoundToInt(edge.x/Size),row=RoundToInt(edge.z/Size);
                for(int z=Max(0,row-1);z<=Min(N-1,row+1);z++)
                for(int x=Max(0,col-1);x<=Min(N-1,col+1);x++){
                    if(!book.At(Index(x,z),out var bucket))continue;
                    foreach(var p in bucket){
                        if(!p.Parent(parent)||side!=p.side)continue;
                        float u=(direction>0?p.to:p.from)/(float)Stations;
                        if(u<start||u>end)continue;
                        float v=Distance(u);
                        if(Abs(v-d)<best){best=Abs(v-d);result=v;}
                    }
                }
                return result;
            }
            internal CurveParcel Slice(Tile[] map,float left,float right,int depth){
                return SliceStations(map,Station(Min(left,right)),Station(Max(left,right)),Abs(right-left),depth);
            }
            CurveParcel SliceStations(Tile[] map,int lo,int hi,float metres,int depth){
                float mid=(lo+hi)*.5f/Stations;
                int street=-1;
                foreach(int id in road)if(map[id].curveFrom<=mid&&map[id].curveTo>=mid){street=id;break;}
                if(street<0||lo>=hi)return null;
                var p=new CurveParcel{a=parent.curveA,c=parent.curveC,b=parent.curveB,
                    frontageWidth=parent.corridor,side=side,from=lo,to=hi,street=street,depth=depth};
                return Survey(p,2*CeilToInt(metres/5))?p:null;
            }
        }

        internal static bool ResurveyPair(Tile[] map,CurveParcel a,CurveParcel b,int metres,out CurveParcel left,out CurveParcel right){
            left=right=null;
            if(a.free||b.free||a.a!=b.a||a.b!=b.b||a.c!=b.c||a.side!=b.side||
                a.frontageWidth!=b.frontageWidth||a.to!=b.from&&a.from!=b.to)return false;
            bool forward=a.to==b.from;
            int offset=forward?metres:-metres;
            left=ResizeBend(map,a,forward?1:0,offset);
            right=ResizeBend(map,b,forward?0:1,offset);
            return left!=null&&right!=null;
        }

        internal static CurveParcel ResizeBend(Tile[] map,CurveParcel old,int edge,int metres){
            var p=new CurveParcel{compactDrive=old.compactDrive,a=old.a,b=old.b,c=old.c,side=old.side,depth=old.depth,
                frontageWidth=old.frontageWidth,from=old.from,to=old.to,street=old.street};
            if(edge==2){
                p.depth+=100*metres;
                return p.depth>=1200&&p.depth<=9600&&Survey(p,old.Last)?p:null;
            }
            var arc=new Arc(p.a,p.c,p.b);
            float u=(edge==0?p.from:p.to)/(float)Stations;
            int station=RoundToInt(Stations*(u+metres/arc.Derivative(u).magnitude));
            if(edge==0)p.from=station;else p.to=station;
            if(p.from<0||p.to>Stations||p.from>=p.to)return null;
            float mid=(p.from+p.to)*.5f/Stations;
            var pos=arc.Point(mid);int x=RoundToInt(pos.x/Size),z=RoundToInt(pos.z/Size);
            for(int j=Max(0,z-2);j<=Min(N-1,z+2);j++)for(int i=Max(0,x-2);i<=Min(N-1,x+2);i++){
                var t=map[Index(i,j)];
                if(!p.Parent(t)||t.corridor!=p.frontageWidth||mid<t.curveFrom||mid>t.curveTo)continue;
                p.street=Index(i,j);return Survey(p,old.Last)?p:null;
            }
            return null;
        }
        static bool Survey(CurveParcel p,int count){
            var arc=new Arc(p.a,p.c,p.b);
            var shape=new FrontageStudy();
            var back=new Vector2Int[count+1];
            float length=0;
            Vector3 last=default;
            for(int i=0;i<=count;i++){
                float u=(p.from+(p.to-p.from)*(i/(float)count))/Stations;
                var normal=Side(arc.Tangent(u))*p.side;
                var edge=arc.Point(u)+normal*PropertyOffset(p.frontageWidth);
                if(i>0)length+=(edge-last).magnitude;
                last=edge;
                shape.ring.Add(FrontageStudy.Cm(edge));
                back[i]=FrontageStudy.Cm(edge+normal*(p.depth*.01f));
            }
            if(length<7.95f||length>96.1f)return false;
            for(int i=count;i>=0;i--)shape.ring.Add(back[i]);
            return p.Survey(shape);
        }

        internal static bool OtherBend(Tile[] map,int id,CurveParcel p){
            int x=id%N,z=id/N;
            for(int v=Max(0,z-1);v<=Min(z+1,N-1);v++)
            for(int u=Max(0,x-1);u<=Min(x+1,N-1);u++){
                ref var t=ref map[Index(u,v)];
                if(!Curved(t)||!Overlap(new Arc(t),t.curveFrom,t.curveTo,id))continue;
                if(!p.Parent(t))return true;
                if(p.free){
                    var arc=new Arc(t);
                    for(int j=0;j<=12;j++)
                    {
                        var sample=arc.Point(Lerp(t.curveFrom,t.curveTo,j/12f));
                        if(p.NearEdge(sample,t.corridor==0?7.4f:t.RoadWidth*.5f)||p.Contains(sample))return true;
                    }
                }
            }
            return false;
        }

        // Recompute and compare the centimetre survey before attaching it.
        // A demolished road is legal. A substituted frontage is not.
        internal static CurveParcel Restore(CurveParcel saved,Tile[] map,WingPlan? draft=null){
            if(saved!=null&&saved.yardWidth!=0){
                if(saved.yardBase==null||saved.ring==null)return null;
                var original=new CurveParcel{address=saved.address,street=saved.street,free=saved.free,painted=saved.painted,
                    compactDrive=saved.compactDrive,frontageWidth=saved.frontageWidth,streetLot=saved.yardStreet,
                    a=saved.a,b=saved.b,c=saved.c,side=saved.side,from=saved.from,to=saved.to,
                    depth=saved.free?0:saved.depth-(saved.yardSide==0?saved.yardWidth*100:0),ring=saved.yardBase};
                if(!saved.free&&saved.yardSide!=0){
                    if(saved.yardSide<0)original.from=saved.yardStation;else original.to=saved.yardStation;
                }
                var yard=Restore(original,map,draft)?.WithYard(map,saved.yardWidth,saved.yardSide,saved.yardPlant);
                if(yard!=null&&saved.yardMarks is {Length:>0}){
                    if(saved.yardMarks.Length!=yard.gardenPoints.Length||System.Array.Exists(saved.yardMarks,m=>m>2))return null;
                    yard.yardMarks=saved.yardMarks;
                }
                return yard!=null&&yard.SameQuote(saved)?yard:null;
            }
            if(saved!=null&&saved.free)return RestoreShape(saved,map,draft);
            if(saved==null||(uint)saved.address>=Count||(uint)saved.street>=Count||
               (uint)saved.a>=Count||(uint)saved.b>=Count||(uint)saved.c>=Count||
               saved.frontageWidth!=0&&saved.frontageWidth!=6&&saved.frontageWidth!=12&&saved.frontageWidth!=20||saved.a==saved.b||saved.c==saved.b||
               (saved.side!=1&&saved.side!=-1)||saved.from<0||saved.to>Stations||saved.from>=saved.to||
               saved.depth<1200||saved.depth>9600||saved.ring==null||saved.ring.Length<10||
               saved.ring.Length>82||saved.ring.Length%4!=2)return null;
            var p=new CurveParcel{compactDrive=saved.compactDrive,a=saved.a,c=saved.c,b=saved.b,from=saved.from,to=saved.to,
                frontageWidth=saved.frontageWidth,side=saved.side,street=saved.street,depth=saved.depth,address=saved.address};
            var arc=new Arc(p.a,p.c,p.b);
            float mid=(p.from+p.to)*.5f/Stations;
            if(!arc.BendFits()||(arc.Point(mid)-GridPoint(p.street)).sqrMagnitude>32*32||
               !Survey(p,saved.Last)||!p.SameQuote(saved)||!p.cells.Contains(p.address))return null;
            var road=map[p.street];
            if(p.Parent(road)){
                if(mid<road.curveFrom||mid>road.curveTo)return null;
            }else{
                // A cleared cell may now host unrelated infrastructure.
                // Validate the missing interval against the original trace.
                // Joined endpoints donate their interval to the adjoining tile.
                if(!Trace(arc,p.a,trace))return null;
                int i=trace.IndexOf(p.street);
                if(i<0||i!=1&&mid<cuts[i]||i!=trace.Count-2&&mid>cuts[i+1])return null;
            }
            p.Assign(saved.address);
            return p;
        }
    }

    public sealed partial class Mayor
    {
        readonly List<CurveParcel> frontParcels=new(8),quotedParcels=new(8);
        int frontArea,frontBays;
        static string ParcelConflict(Tile[] map,ParcelBook book,CurveParcel p,HashSet<int> restoring=null,CurveParcel replacing=null,bool allowCut=false){
            foreach(int id in p.cells){
                ref var t=ref map[id];
                if(t.land!=Land.Plain&&!(allowCut&&!p.free&&BendGrade(map,id)))return t.land==Land.Sea?"Waterfront":"Hillside";
                if(Bay.Protected(id))return "Protected landmark";
                if(RealRegion.Active){
                    int owner=RealRegion.Current.owners[id];
                    if(owner>=0&&map[owner].mapped)return "Clear mapped buildings first";
                }
                if(t.mapped)return "Mapped site";
                if(map[id].publicPath)foreach(var path in PublicPaths.For(map).lines)
                    if(path.Overlaps(p))return "Keep the promenade clear";
                if(Ring.Corner(map,id))return "Leave room for the roundabout";
                if(Curves.InBoulevard(map,id,p))return "Leave room for the wide sidewalk";
                if(t.kind==Kind.Road&&(t.corridor==12||t.corridor==6)&&!Curves.Curved(t)&&!Curves.RoadOverlap(t,id,id,p))continue;
                if(t.kind!=Kind.Empty&&!t.parcel.Active&&!p.Parent(t)&&restoring?.Contains(id)!=true)
                    return "Existing street or building";
                if(Curves.OtherBend(map,id,p))return "Another curved street";
                if(book.At(id,out var bucket))foreach(var old in bucket)
                    if(old!=replacing&&p.Overlaps(old))return "Occupied frontage";
            }
            return null;
        }

        string AllocateParcel(CurveParcel p,ParcelBook book){
            string obstacle=ParcelConflict(tiles,book,p,allowCut:FollowRoad&&!singleBend||fittingGap);
            if(obstacle!=null)return obstacle;
            if(addingLots&&ReservedGround(p))return "Already in the plan";
            foreach(var neighbor in fittingGap?reviewSites:frontParcels)if(p.Overlaps(neighbor))return "Overlapping lots";
            int best=-1;float score=float.MaxValue;
            foreach(int id in p.cells){
                if(metro.Overhead(id)||rail.Overhead(id)||tiles[id].metroStop)return "Transit clearance";
                if(ReservedAddress(id)||tiles[id].kind!=Kind.Empty||(fittingGap?reviewSites.Exists(site=>site.address==id):brush.Contains(id)))continue;
                float d=(p.frame-Pos(id%N,id/N)).sqrMagnitude;
                if(d<score){best=id;score=d;}
            }
            // Only reassign a tentative address. Never move a purchased title.
            if(best<0&&!fittingGap&&(FollowRoad||SmallPlots)&&frontParcels.Count==brush.Count){
                var seen=new HashSet<int>();
                bool Move(CurveParcel plot){
                    foreach(int cell in plot.cells){
                        if(ReservedAddress(cell)||tiles[cell].kind!=Kind.Empty||!seen.Add(cell))continue;
                        int index=brush.IndexOf(cell);
                        if(index>=0){
                            var prior=frontParcels[index];
                            var old=prior.DistrictModel(tiles,FrontPlan());
                            if(!Move(prior))continue;
                            brush[index]=prior.address;
                            var next=prior.DistrictModel(tiles,FrontPlan());
                            price+=Catalog.Price(next)-Catalog.Price(old);
                            frontBays+=ParkingRows.Count(next.wings.site,prior.fit.Width,prior.fit.Depth)-ParkingRows.Count(old.wings.site,prior.fit.Width,prior.fit.Depth);
                        }
                        plot.Assign(cell);return true;
                    }
                    return false;
                }
                if(Move(p))return null;
            }
            if(best<0)return "No free address";
            p.Assign(best);
            return null;
        }

        void PreviewParcels(Tile plan,bool joined=false){
            var book=ParcelBook.For(tiles);
            int sign=anchor<0||hover>=anchor?1:-1;
            // Exact two-dot spans are ordered by survey station, independent of drag direction.
            var firstFront=frontage[0];var lastFront=frontage[^1];
            if(DotStroke&&!joined&&!singleBend&&firstFront.u>lastFront.u)(firstFront,lastFront)=(lastFront,firstFront);
            var run=new Curves.FrontRun(tiles,firstFront,lastFront,sign);
            int seed=firstFront.road;
            float Span(int j){
                if(MetreSize)return fixedMetres[tool].x;
                if(!AutoSize)return plan.Width*Size;
                if(SmallPlots)return SmallStreetSize(seed+j*71).x;
                int hash=(int)(Geo.Hash((uint)(seed+j*71))%5);
                return Clamp(LotTarget(seed+j*71).x*Size+2*(hash-2),12,48);
            }
            int Depth(int j)=>MetreSize?fixedMetres[tool].y:SmallPlots?SmallStreetSize(seed+j*71).y:
                AutoSize?LotTarget(seed+j*71).y*Size:plan.Depth*Size;
            float minimum=(MetreSize&&plan.kind==Kind.Homes||SmallPlots&&CompactHomeFrontage)?7.99f:11;
            float span=Span(0);
            int dir=run.direction;
            float requested=run.origin-dir*span*.5f;
            float usable=Min(span,run.Length);
            bool dots=DotStroke&&Abs(run.target-run.origin)>=minimum;
            float edge=joined||dots?run.origin:run.Snap(book,Clamp(requested,dir>0?0:usable,dir>0?run.Length-usable:run.Length));
            for(int j=0;j<(singleBend?1:FollowLimit)&&frontParcels.Count<FollowLimit;j++){
                span=Span(j);
                if(dots){
                    float left=Abs(run.target-edge);
                    if(left<minimum)break;
                    if(singleBend||AutoSize&&left<span+minimum)span=Min(left,96);
                }
                float next=Clamp(edge+dir*span,0,run.Length);
                if((joined||dots||MetreSize&&j>0)&&(next-run.target)*dir>0)next=run.target;
                if(!AutoSize&&Abs(next-edge)+.01f<span){
                    frontageStop=$"Need {span:0.#} m · {Abs(next-edge):0.#} m left on bend";break;
                }
                if(Abs(next-edge)<minimum){frontageStop="End of usable frontage";break;}
                if(j>0&&(run.target-(edge+next)*.5f)*dir<-.42f*span)break;
                CurveParcel site=null;
                int targetDepth=Depth(j)*100;
                for(float width=Abs(next-edge);width>=minimum&&site==null;width-=ZoneStep){
                    next=edge+dir*width;
                    for(int depth=targetDepth;depth>=1200;depth-=200){
                    var candidate=run.Slice(tiles,edge,next,depth);
                    frontageStop=candidate==null?"Bend too tight":AllocateParcel(candidate,book);
                    if(frontageStop==null){site=candidate;break;}
                    if(!AutoSize){frontageStop=$"{span:0.#} × {targetDepth/100} m · "+frontageStop;break;}
                    }
                    if(!AutoSize)break;
                }
                if(site==null)break;
                site.compactDrive=SmallPlots;
                frontParcels.Add(site);brush.Add(site.address);
                frontArea+=site.fit.area;
                var model=site.DistrictModel(tiles,plan);
                CheckPolicy(site,model);
                frontBays+=ParkingRows.Count(model.wings.site,site.fit.Width,site.fit.Depth);
                price+=Catalog.Price(model);
                edge=next;
            }
            if(joined||!singleBend){
                int left=RoundToInt(Max(0,(run.target-edge)*dir));
                unusedStreet+=left;
                if(left>0){
                    if(frontParcels.Count>=FollowLimit)frontageStop=$"{FollowLimit} lots · Continue at gold edge";
                    var ring=run.Margin(edge,Depth(0));
                    float area=0;
                    for(int i=0;i<ring.Length;i++)area+=Vector3.Cross(ring[i]-ring[0],ring[(i+1)%ring.Length]-ring[0]).y;
                    bendGaps.Add((ring,left,Abs(area)*.5f,frontageStop??"End of row",run,edge));
                }
            }
            if(joined)return;
            if(earth.grades.Count>0&&frontParcels.Count>0){
                var graded=new HashSet<int>();
                foreach(var parcel in frontParcels)foreach(int cell in parcel.cells)
                    if(earth.grades.TryGetValue(cell,out var grade)&&graded.Add(cell))price+=BendPrice(grade);
            }
            if(brush.Count==0)problem=frontageStop??"Try a longer street";
            else if(price>wallet.Money)problem="Insufficient funds";
            else view.ShowPlan(default,plan,pinInk,parcels:frontParcels);
        }

        void BuyParcels(Tile plan,Edit edit){
            var book=ParcelBook.For(tiles);
            edit.added=frontParcels.ToArray();
            foreach(var p in edit.added){
                int id=p.address;
                var before=tiles[id];
                edit.ids.Add(id);edit.before.Add(before);
                var t=p.DistrictModel(tiles,plan);t.land=before.land;t.metroMask=before.metroMask;
                tiles[id]=t;book.Add(tiles,p);
            }
        }

        static void RestoreParcels(Tile[] map,CurveParcel[] records){
            if(records==null||records.Length==0||records.Length>map.Length)throw new InvalidDataException("Invalid curved sites");
            var book=ParcelBook.For(map);
            var claims=new HashSet<int>();
            foreach(var saved in records){
                if(saved==null||(uint)saved.address>=Count||!claims.Add(saved.address))throw new InvalidDataException("Duplicate site");
                var t=map[saved.address];
                if(!Zoned(t.kind)&&!(saved.free&&saved.painted&&(Catalog.ServiceSite(t.kind)||Catalog.Depot(t)))||!t.rules.Planned||!t.wings.Custom||t.mapped||t.Area!=1||t.turns!=0||
                   t.lotParent!=0||t.curveA!=saved.a||t.curveB!=saved.b||t.curveC!=saved.c)
                    throw new InvalidDataException("Invalid site owner");
            }
            foreach(var saved in records){
                var p=Curves.Restore(saved,map);
                if(p==null||ParcelConflict(map,book,p,claims)!=null)throw new InvalidDataException("Invalid site boundary");
                book.Add(map,p);
            }
        }
    }
}
