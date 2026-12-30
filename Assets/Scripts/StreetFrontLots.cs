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
        // Size the legal plots independently of the simulation's 16 m addresses.
        // Explicit metre dimensions still take precedence over either automatic mode.
        const int ZoneStep=4;
        readonly bool[] largePlots=new bool[Names.Length];
        bool SmallPlots=>Zoned((Kind)tool)&&!largePlots[tool]&&(Painting||AutoSize);
        bool MetreSize=>Zoned((Kind)tool)&&!AutoSize&&fixedMetres[tool].x>0;
        bool StreetSizing=>AutoSize||MetreSize;
        const int FollowLimit=24;
        bool straightSurvey;
        void FixMetres(Vector2Int size){
            fixedMetres[tool]=size;
            preferredSize[tool]=new Vector2Int(CeilToInt(size.x/(float)Size),CeilToInt(size.y/(float)Size));
        }

        Vector2Int SmallStreetSize(int seed){
            var kind=(Kind)tool;
            int model=design[tool],floors=lotSettings[tool].minFloors;
            bool low=floors<3&&(model==0||model==1)&&(kind==Kind.Homes||kind==Kind.Shops);
            bool tall=floors>=8||kind==Kind.Industry||(kind==Kind.Homes?model==6:model==5);
            bool factory=kind==Kind.Industry&&(model==3||model==5);
            int width=factory?7:tall?5:low?3:4;
            uint h=Geo.Hash((uint)seed+731u);
            if((h&1)!=0)width++;
            // A narrow title spans a second address row. This lets adjacent
            // 12 m frontages coexist without competing for one city address.
            int depth=factory?9:tall?6:low&&width>=4?4:5;
            if((h&2)!=0)depth++;
            return new Vector2Int(width*ZoneStep,depth*ZoneStep);
        }

        Vector2Int StreetSize(int seed){
            if(!Painting&&MetreSize)return fixedMetres[tool];
            if(SmallPlots)return SmallStreetSize(seed);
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

        // Keep the full curb. Retreat one rear corner until a wedge clears
        // adjacent titles. The free survey is also used on save restoration.
        CurveParcel EndWedge(Tile plan,Vector2Int start,Vector2Int along,Vector2Int back,int w,int d,int street){
            var fit=FitBoundary(plan,start,along,back,w,d,street);
            if(fit!=null)return fit;
            for(int inset=4;inset<=w-12;inset+=4)
            for(int side=0;side<2;side++){
                var p=CurveParcel.Rectangle(start,along,back,w,d,street);
                p.streetLot=false;
                p.ring[2+side]+=along*((side==0?-1:1)*inset*100);
                if(EndFits(p,plan))return p;
            }
            return null;
        }

        // A station is a distance in metres along the selected pavement.
        // Lots may share address cells. The polygon, not the cell, owns the land.
        void Strip(Tile plan,Vector2Int road,Vector2Int along,Vector2Int back,int start,int end,
            int limit,int maxDepth,bool one=false,Vector2Int exact=default){
            int half=tiles[Index(road.x,road.y)].RoadWidth/2;
            Vector2Int curb=road*Size+back*half;
            var book=ParcelBook.For(tiles);
            bool locked=exact.x>0||MetreSize&&!Painting;
            int previous=0,lastEnd=start;
            string firstObstacle=null;
            void Gap(int to){
                if(one||to<=lastEnd)return;
                unusedStreet+=to-lastEnd;
                stripGaps.Add((curb+along*lastEnd,curb+along*to,back*Min(maxDepth,StreetSize(Index(road.x,road.y)).y),
                    firstObstacle??frontageStop??"No complete lot"));
                firstObstacle=null;
            }
            int minimum=locked&&plan.kind==Kind.Homes?8:12;
            for(int s=start;s+minimum<=end&&frontParcels.Count<limit;){
                int seed=Index(road.x,road.y)+s*71;
                var desired=exact.x>0?exact:StreetSize(one?Index(road.x,road.y):seed);
                int width=desired.x;
                if(!locked){
                    if(SmallPlots){
                        if(maxDepth<=Size)width=Max(width,Size);
                        // Split a short tail between the last two lots. Never
                        // turn a 16 m request into a 27 m corner property.
                        int left=end-s;
                        if(left>width&&left-width<12&&left>=24)
                            width=Clamp(RoundToInt(left/(2f*ZoneStep))*ZoneStep,12,left-12);
                    }else if(width==previous)width+=3;
                    width=Min(width,end-s);
                    if(!one&&end-s-width<12){
                        int remaining=end-s;
                        width=remaining>=32&&remaining>width+5?remaining/2:remaining;
                    }
                }
                if(width>end-s){frontageStop=$"Need {width} m · {end-s} m left";break;}
                CurveParcel site=null;
                int depth=Min(maxDepth,desired.y);
                if(locked&&depth!=desired.y){frontageStop="Not enough depth";break;}
                // Shrink automatically around shallow blocks and obstacles.
                // An exact request must always buy its entire quoted size.
                int w=width;
                while(w>=minimum&&site==null){
                    var street=road+along*FloorToInt((s+w*.5f+8)/Size);
                    if(!RoadAt(street)||tiles[Index(street.x,street.y)].RoadWidth!=2*half){frontageStop="End of street";break;}
                    int d=depth;
                    while(d>=12){
                        var p=CurveParcel.Rectangle(curb+along*s,along,back,w,d,Index(street.x,street.y));
                        string issue=p.SurveyShape()??AllocateParcel(p,book);
                        if(issue==null){site=p;break;}
                        if(!locked&&!one&&d==depth&&w==width){
                            site=EndWedge(plan,curb+along*s,along,back,w,d,Index(street.x,street.y));
                            if(site!=null)break;
                        }
                        frontageStop=issue;
                        if(locked||d==12)break;
                        int step=SmallPlots?ZoneStep:Size;
                        d=Max(12,((d-1)/step)*step);
                    }
                    if(site!=null||locked||w==12)break;
                    w=SmallPlots?Max(12,w-ZoneStep):Max(12,FloorToInt((s+w+7)/16f)*16-8-s);
                }
                if(site==null){
                    if(!Painting)break;
                    firstObstacle??=frontageStop;
                    s+=Max(1,16-((s+8)%16+16)%16);continue;
                }
                frontageStop=null;
                site.compactDrive=SmallPlots;
                site.frontageWidth=tiles[site.street].corridor;
                frontParcels.Add(site);brush.Add(site.address);frontArea+=site.fit.area;
                var model=site.DistrictModel(tiles,plan);
                CheckPolicy(site,model);
                frontBays+=ParkingRows.Count(model.wings.site,site.fit.Width,site.fit.Depth);
                price+=Catalog.Price(model);
                if(one)break;
                Gap(s);previous=w;s+=w;lastEnd=s;
            }
            if(!one&&lastEnd<end&&frontParcels.Count>=limit)frontageStop=$"{limit} lots · Continue at gold edge";
            Gap(end);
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
                int minWidth=plan.kind==Kind.Homes?8:12;
                bool drag=single&&frontPress.HasValue&&anchor>=0&&Abs(Dot(to-from,along))>=minWidth;
                int start=offset-size.x/2;
                if(drag){
                    start=Min(offset,Dot(to-road*Size,along));
                    size=new Vector2Int(Abs(Dot(to-from,along)),Max(Dot(from-road*Size,back),Dot(to-road*Size,back))-tiles[f.road].RoadWidth/2);
                    if(size.y<12||size.x>96||size.y>96){problem=$"Frontage {minWidth}–96 m  ·  Depth 12–96 m";return;}
                }else{
                    // Snap the nearest edge to the end of an existing frontage.
                    if(SmallPlots)start=RoundToInt(start/(float)ZoneStep)*ZoneStep;
                    int best=SmallPlots?5:9;
                    var book=ParcelBook.For(tiles);
                    for(int i=-4;i<=4;i++){
                        var cell=road+back+along*i;
                        if(!Inside(cell.x,cell.y)||!book.At(Index(cell.x,cell.y),out var neighbors))continue;
                        foreach(var p in neighbors){
                            if(!p.RectangleShape)continue;
                            var a=Mark(p.Point(0))-road*Size;var b=Mark(p.Point(1))-road*Size;
                            int offsetToCurb=tiles[f.road].RoadWidth/2;
                            if(Dot(a,back)!=offsetToCurb||Dot(b,back)!=offsetToCurb)continue;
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
                Strip(plan,road,along,back,start,end,FollowRoad?FollowLimit:128,96);
                if(FollowRoad&&frontageStop==null&&frontCursor.HasValue&&Dot(to-road*Size,along)>end)
                    frontageStop="End of usable street · Check land and links";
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
        static void CheckPlanting(){
            var original=new SiteGrid{floors=1};
            var grid=original;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                grid.PlantAt(x,z,(PlantChoice)((x+z)%4));
            if(grid.Same(original)||grid.Key==original.Key)
                throw new System.InvalidOperationException("Planting must invalidate the site preview");
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(grid.At(x,z)!=(PlantChoice)((x+z)%4)||original.At(x,z)!=PlantChoice.Auto)
                    throw new System.InvalidOperationException("Planting stroke changed another cell or prior plan");
                grid[x,z]=SiteUse.Paving;
                if(grid.At(x,z)!=PlantChoice.Auto)throw new System.InvalidOperationException("Plant left on driveway");
            }
        }
        public static void Run(){
            CheckPlanting();
            var starter=Bay.Generate(true);
            int courts=0,corners=0;
            foreach(var plot in ParcelBook.For(starter).sites.Values){
                var shape=plot.Envelope(starter[plot.address]);
                if(shape==null)continue;
                var floor=FloorPlan.Create(default,plot.address,starter[plot.address],plot.fit.yaw,0,true,map:starter);
                var issue=floor.Surveyed==null?"no fit":floor.Check();
                if(issue!=null)throw new System.InvalidOperationException($"Survey failure {plot.address} {plot.fit.Width}x{plot.fit.Depth} {shape.doorX} {shape.garageLeft} {shape.garageRight} {issue}");
                if(shape.court&&!shape.Inside(shape.garden))courts++;
                if(plot.ring.Length>4)corners++;
            }
            int savedCity=Bay.World;
            try{
                for(int region=1;region<=4;region++){
                    Bay.World=region;
                    var data=Bay.Generate(true);
                    int fitted=0;
                    foreach(var plot in ParcelBook.For(data).sites.Values){
                        var tile=data[plot.address];
                        var shape=plot.Envelope(tile);
                        if(shape==null)continue;
                        var floor=FloorPlan.Create(default,plot.address,tile,plot.fit.yaw,0,true,map:data);
                        var issue=floor.Surveyed==null?"no fit":floor.Check();
                        if(issue!=null)throw new System.InvalidOperationException($"Survey failure city {region} {plot.address} {issue}");
                        fitted++;
                    }
                    Debug.Log($"Survey interiors city {region} {fitted}");
                }
            }finally{Bay.World=savedCity;}
            Debug.Log($"Starter survey: {courts} courtyard blocks and {corners} angled properties");
            if(courts==0||corners==0)throw new System.InvalidOperationException("Missing starter blocks");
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
                    var shell=parcel.Envelope(t);
                    if(shell!=null&&!far){
                        var test=new FloorPlan{Kind=t.kind,Lot=parcel.address};
                        if(!test.FitSurvey(shell,t,default,0)||test.Check()!=null)throw new System.InvalidOperationException($"Survey failure {kind} {size} {test.Surveyed?.rooms.Count} {test.Surveyed?.bounds}");
                    }
                    var geo=new Geo{low=far,yaw=parcel.fit.yaw};
                    if(kind==Kind.Offices&&(shell==null||size.x==41&&(!shell.court||shell.Inside(shell.garden))))
                        throw new System.InvalidOperationException("Missing urban shell or open court "+size);
                    new Lot(geo,131,1,t.design).ParcelBuilding(t,parcel.fit.Width,parcel.fit.Depth,parcel);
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
                var elbow=new CurveParcel{free=true,street=street,ring=new[]{
                    Corner(-32,0),Corner(32,0),Corner(32,32),Corner(0,32),Corner(0,64),Corner(-32,64)}};
                if(elbow.SurveyShape()!=null)throw new System.InvalidOperationException("Invalid elbow");
                elbow.Assign(elbow.cells[0]);
                var shell=elbow.Envelope(elbow.Plan(new Tile{kind=Kind.Shops,level=1,design=2}));
                if(shell==null)throw new System.InvalidOperationException("No generated elbow");
                var elbowPlan=new FloorPlan{Kind=Kind.Shops,Lot=elbow.address};
                if(!elbowPlan.FitSurvey(shell,elbow.Plan(new Tile{kind=Kind.Shops,level=1,design=2}),default,0)||elbowPlan.Check()!=null)
                    throw new System.InvalidOperationException($"Survey failure elbow {angle} {elbowPlan.Surveyed?.rooms.Count}");
                var rotation=Quaternion.Euler(0,elbow.fit.yaw,0);
                for(int k=0;k<shell.roof.Count;k+=3){
                    var c=(shell.roof[k]+shell.roof[k+1]+shell.roof[k+2])/3;
                    var world=elbow.fit.Center+rotation*new Vector3(c.x,0,c.y);
                    if(!elbow.Contains(world)||!shell.Inside(c))
                        throw new System.InvalidOperationException("Roof outside wall or property "+angle+" "+c);
                }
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
