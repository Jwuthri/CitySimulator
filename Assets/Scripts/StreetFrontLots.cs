using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    internal sealed partial class CurveParcel
    {
        public bool streetLot;
        internal static CurveParcel Rectangle(Vector2Int origin,Vector2Int along,Vector2Int back,int width,int depth,int street){
            var far=origin+along*width;
            var inset=back*depth;
            return new CurveParcel{free=true,streetLot=true,street=street,ring=new[]{
                origin*100,far*100,(far+inset)*100,(origin+inset)*100}};
        }

        // Axis-aligned surveys have an exact solution. Keep the one metre
        // perimeter used by the freehand fitter, including on save restoration.
        internal bool RectangleShape=>free&&ring.Length==4&&
            (ring[0].x==ring[1].x&&ring[1].y==ring[2].y&&ring[2].x==ring[3].x&&ring[3].y==ring[0].y||
             ring[0].y==ring[1].y&&ring[1].x==ring[2].x&&ring[2].y==ring[3].y&&ring[3].x==ring[0].x);
        internal int FrontMetres=>RoundToInt(Vector3.Distance(Point(0),Point(1)));
        internal int RearMetres=>RoundToInt(Vector3.Distance(Point(0),Point(3)));
    }

    public sealed partial class Mayor
    {
        readonly Vector2Int[] fixedMetres=new Vector2Int[Names.Length];
        bool MetreSize=>Zoned((Kind)tool)&&!AutoSize&&fixedMetres[tool].x>0;
        bool StreetSizing=>AutoSize||MetreSize;
        bool straightSurvey;
        void FixMetres(Vector2Int size){
            fixedMetres[tool]=size;
            preferredSize[tool]=new Vector2Int(CeilToInt(size.x/(float)Size),CeilToInt(size.y/(float)Size));
        }

        Vector2Int StreetSize(int seed){
            if(!Painting&&MetreSize)return fixedMetres[tool];
            var baseSize=LotTarget(seed);
            uint h=Geo.Hash((uint)seed+731u);
            return new Vector2Int(Max(13,baseSize.x*Size+(int)(h%11)-5),
                Max(15,baseSize.y*Size+(int)(h/11%13)-4));
        }
        bool RoadAt(Vector2Int p)=>Inside(p.x,p.y)&&StraightRoad(Index(p.x,p.y));
        bool StraightRoad(int id)=>tiles[id].kind==Kind.Road&&!tiles[id].mapped&&
            tiles[id].land==Land.Plain&&!Curves.Curved(tiles[id]);
        static Vector2Int Coord(int id)=>new(id%N,id/N);
        static int Dot(Vector2Int a,Vector2Int b)=>a.x*b.x+a.y*b.y;
        static Vector2Int Mark(Vector3 p)=>new(RoundToInt(p.x),RoundToInt(p.z));
        void StartStrip(){
            singleBend=straightSurvey=true;
            studyingFront=false;frontageStop=null;frontParcels.Clear();frontArea=frontBays=0;
        }
        void FinishStrip(Tile plan){
            if(frontParcels.Count==0)problem=frontageStop??"Start on clear frontage beside a street";
            else if(price>wallet.Money)problem="Insufficient funds";
            if(frontParcels.Count>0)view.ShowPlan(default,plan,pinInk,parcels:frontParcels);
        }

        // A station is a distance in metres along the selected pavement.
        // Lots may share address cells. The polygon, not the cell, owns the land.
        void Strip(Tile plan,Vector2Int road,Vector2Int along,Vector2Int back,int start,int end,
            int limit,int maxDepth,bool one=false,Vector2Int exact=default){
            Vector2Int curb=road*Size+back*8;
            var book=ParcelBook.For(tiles);
            bool locked=exact.x>0||MetreSize&&!Painting;
            int previous=0;
            for(int s=start;s+12<=end&&frontParcels.Count<limit;){
                int seed=Index(road.x,road.y)+s*71;
                var desired=exact.x>0?exact:StreetSize(one?Index(road.x,road.y):seed);
                int width=desired.x;
                if(!locked){
                    if(width==previous)width+=3;
                    width=Min(width,end-s);
                    if(!one&&end-s-width<12)width=end-s;
                }
                if(width>end-s){frontageStop="End of usable frontage";break;}
                CurveParcel site=null;
                int depth=Min(maxDepth,desired.y);
                if(locked&&depth!=desired.y){frontageStop="Not enough depth";break;}
                // Shrink automatically around shallow blocks and obstacles.
                // An exact request must always buy its entire quoted size.
                int w=width;
                while(w>=12&&site==null){
                    var street=road+along*FloorToInt((s+w*.5f+8)/Size);
                    if(!RoadAt(street)){frontageStop="End of street";break;}
                    int d=depth;
                    while(d>=12){
                        var p=CurveParcel.Rectangle(curb+along*s,along,back,w,d,Index(street.x,street.y));
                        string issue=p.SurveyShape()??AllocateParcel(p,book);
                        if(issue==null){site=p;break;}
                        frontageStop=issue;
                        if(locked||d==12)break;
                        d=Max(12,((d-1)/Size)*Size);
                    }
                    if(site!=null||locked||w==12)break;
                    w=Max(12,FloorToInt((s+w+7)/16f)*16-8-s);
                }
                if(site==null){
                    if(!Painting)break;
                    s+=Max(1,16-((s+8)%16+16)%16);continue;
                }
                frontageStop=null;
                frontParcels.Add(site);brush.Add(site.address);frontArea+=site.fit.area;
                var model=site.Plan(plan);
                frontBays+=ParkingRows.Count(model.wings.site,site.fit.Width,site.fit.Depth);
                price+=Catalog.Price(model);
                if(one)break;
                previous=w;s+=w;
            }
        }

        void StraightFront(Tile plan,bool single){
            StartStrip();
            var f=frontage[0];
            var road=Coord(f.road);
            var back=Mark(f.outward);
            var along=new Vector2Int(back.y,-back.x);
            if(frontage.Count>1)along=Coord(frontage[1].road)-road;
            int first=anchor>=0?anchor:hover;
            var from=frontPress.HasValue?Mark(frontPress.Value):Coord(first)*Size;
            var to=frontCursor.HasValue?Mark(frontCursor.Value):Coord(hover)*Size;
            int offset=Dot(from-road*Size,along);
            if(single||frontage.Count==1){
                var size=StreetSize(f.road);
                bool drag=single&&frontPress.HasValue&&anchor>=0&&Abs(Dot(to-from,along))>=12;
                int start=offset-size.x/2;
                if(drag){
                    start=Min(offset,Dot(to-road*Size,along));
                    size=new Vector2Int(Abs(Dot(to-from,along)),Max(Dot(from-road*Size,back),Dot(to-road*Size,back))-8);
                    if(size.y<12||size.x>96||size.y>96){problem="Choose a frontage and depth of 12–96 m";return;}
                }else{
                    // Snap the nearest edge to the end of an existing frontage.
                    int best=9;
                    var book=ParcelBook.For(tiles);
                    for(int i=-4;i<=4;i++){
                        var cell=road+back+along*i;
                        if(!Inside(cell.x,cell.y)||!book.At(Index(cell.x,cell.y),out var neighbors))continue;
                        foreach(var p in neighbors){
                            if(!p.RectangleShape)continue;
                            var a=Mark(p.Point(0))-road*Size;var b=Mark(p.Point(1))-road*Size;
                            if(Dot(a,back)!=8||Dot(b,back)!=8)continue;
                            int l=Min(Dot(a,along),Dot(b,along)),r=Max(Dot(a,along),Dot(b,along));
                            if(offset>=l&&offset<r){problem="Occupied frontage";return;}
                            int candidate=offset>=r?r:l-size.x;
                            int distance=Abs(candidate-(offset-size.x/2));
                            if(distance<best){best=distance;start=candidate;}
                        }
                    }
                }
                Strip(plan,road,along,back,start,start+size.x,1,96,true,drag?size:default);
            }else{
                int start=-8,end=(frontage.Count-1)*Size+8;
                if(frontPress.HasValue&&frontCursor.HasValue&&Dot(to-from,along)>=12){
                    start=Clamp(offset,-8,8);
                    end=Min(end,Dot(to-road*Size,along));
                }
                Strip(plan,road,along,back,start,end,FollowRoad?8:128,96);
            }
            FinishStrip(plan);
        }

        // Visit each contiguous street side once. Reserve the opposite side
        // of a shallow block for the return street.
        bool FillStreet(Tile plan){
            int first=anchor>=0?anchor:hover;
            var lo=Vector2Int.Min(Coord(first),Coord(hover));
            var hi=Vector2Int.Max(Coord(first),Coord(hover));
            bool In(Vector2Int p)=>p.x>=lo.x&&p.x<=hi.x&&p.y>=lo.y&&p.y<=hi.y;
            bool found=false;
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++){
                var cell=new Vector2Int(x,z);
                if(tiles[Index(x,z)].kind!=Kind.Empty&&!tiles[Index(x,z)].parcel.Active)continue;
                for(int k=0;k<4;k++){
                    var back=k==0?Vector2Int.up:k==1?Vector2Int.down:k==2?Vector2Int.right:Vector2Int.left;
                    var along=new Vector2Int(Abs(back.y),Abs(back.x));
                    var road=cell-back;
                    bool Open(Vector2Int p)=>In(p)&&RoadAt(p-back)&&
                        (tiles[Index(p.x,p.y)].kind==Kind.Empty||tiles[Index(p.x,p.y)].parcel.Active);
                    if(!RoadAt(road)||Open(cell-along))continue;
                    if(!found){StartStrip();found=true;}
                    int span=1,depth=1;
                    while(Open(cell+along*span))span++;
                    while(depth<6&&In(cell+back*depth)&&!RoadAt(cell+back*depth))depth++;
                    int cap=depth*Size;
                    if(depth>1&&RoadAt(cell+back*depth))cap/=2;
                    Strip(plan,road,along,back,-8,span*Size-8,128,cap);
                    if(frontParcels.Count>=128){frontageStop="128 sites per stroke";FinishStrip(plan);return true;}
                }
            }
            if(found)FinishStrip(plan);
            return found;
        }
    }
}

#if UNITY_EDITOR
namespace Haven
{
    public static class CurveParcelChecks
    {
        public static void Run(){
            var map=new Tile[Count];
            int street=Index(70,70),checkedModels=0;
            map[street]=new Tile{kind=Kind.Road,level=1};
            foreach(var back in new[]{Vector2Int.up,Vector2Int.down,Vector2Int.left,Vector2Int.right})
            foreach(var size in new[]{new Vector2Int(12,12),new Vector2Int(17,39),new Vector2Int(31,19),new Vector2Int(41,45)}){
                var along=new Vector2Int(back.y,-back.x);
                var start=new Vector2Int(70,70)*Size+back*8-along*(size.x/2);
                var parcel=CurveParcel.Rectangle(start,along,back,size.x,size.y,street);
                if(parcel.SurveyShape()!=null||parcel.fit.area!=size.x*size.y||parcel.cells.Contains(street))
                    throw new System.InvalidOperationException("Invalid street survey "+size);
                parcel.Assign(parcel.cells[0]);
                var restored=Curves.Restore(parcel,map);
                if(restored==null||!restored.SameQuote(parcel)||restored.fit.Center!=parcel.fit.Center)
                    throw new System.InvalidOperationException("Changed street boundary after reload");
                foreach(var kind in new[]{Kind.Homes,Kind.Shops,Kind.Offices,Kind.Industry})
                foreach(bool far in new[]{false,true}){
                    var t=parcel.Plan(new Tile{kind=kind,design=kind==Kind.Industry?3:kind==Kind.Offices?2:1,level=1});
                    var geo=new Geo{low=far,yaw=parcel.fit.yaw};
                    Architecture.Draw(geo,t,131);
                    var mesh=geo.Bake();var bounds=mesh.bounds;Object.DestroyImmediate(mesh);
                    float x=(back.x==0?size.x:size.y)*.5f+.05f,z=(back.x==0?size.y:size.x)*.5f+.05f;
                    if(geo.Count==0||bounds.min.x< -x||bounds.max.x>x||bounds.min.z< -z||bounds.max.z>z)
                        throw new System.InvalidOperationException($"Parcel overhang {kind} {size} {back} {bounds}");
                    checkedModels++;
                }
            }
            // The arm beyond the rectangular core is paintable. The cutout
            // remains available to another owner, including after re-survey.
            foreach(int angle in new[]{0,37,90,186,270}){
                var q=Quaternion.Euler(0,angle,0);
                Vector2Int Corner(int x,int z)=>FrontageStudy.Cm(Pos(70,70)+q*new Vector3(x,0,z+8));
                var shape=new CurveParcel{free=true,painted=true,street=street,ring=new[]{
                    Corner(-32,0),Corner(32,0),Corner(32,32),Corner(0,32),Corner(0,64),Corner(-32,64)}};
                if(shape.SurveyShape()!=null||!shape.PrepareBrush()||!shape.Editable(3,12)||shape.Editable(12,12))
                    throw new System.InvalidOperationException("Invalid freehand brush boundary "+angle);
                shape.Assign(shape.cells[0]);
                var model=shape.Plan(new Tile{kind=Kind.Homes,design=2});
                model.wings.site[3,12]=SiteUse.Building;
                map[shape.address]=model;
                var copy=Curves.Restore(shape,map);
                if(copy==null||!copy.FitsPlan(model.wings)||copy.fit.Center!=shape.fit.Center)
                    throw new System.InvalidOperationException("Painted plan did not survive restore "+angle);
                var school=model;school.kind=Kind.School;school.design=1;school.level=1;
                var garden=school;garden.parcel.area+=256;
                if(Catalog.Price(garden)<=Catalog.Price(school)||Catalog.Posts(garden)!=Catalog.Posts(school)||
                    Catalog.FullUpkeep(garden)!=Catalog.FullUpkeep(school))
                    throw new System.InvalidOperationException("Landscaping changed school operations");
                var larger=school;larger.quality++;
                if(Catalog.Posts(larger)<=Catalog.Posts(school)||!shape.FitsPlan(larger.wings))
                    throw new System.InvalidOperationException("School expansion failed");
                larger.serviceCut=50;
                if(Catalog.JobCapacity(larger)>=Catalog.Posts(larger))
                    throw new System.InvalidOperationException("Unfunded school posts");
                map[shape.address].wings.site[12,12]=SiteUse.Parking;
                if(Curves.Restore(shape,map)!=null)
                    throw new System.InvalidOperationException("Restored paint outside the lot");
                map[shape.address]=default;
            }
            Debug.Log($"Street parcel checks passed. {checkedModels} models across four orientations and both detail levels.");
        }
    }
}
#endif
