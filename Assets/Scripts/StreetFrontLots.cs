using UnityEngine;
using System.Collections.Generic;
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
        internal int FrontMetres{
            get{
                float length=0;
                for(int i=0;i<Last;i++)length+=Vector3.Distance(Point(i),Point(i+1));
                return RoundToInt(length);
            }
        }
        internal int RearMetres=>RoundToInt(Vector3.Distance(Point(0),Point(3)));
    }

    public sealed partial class Mayor
    {
        readonly Vector2Int[] fixedMetres=new Vector2Int[Names.Length];
        // Size the legal plots independently of the simulation's 16 m addresses.
        // Explicit metre dimensions still take precedence over either automatic mode.
        const int ZoneStep=2;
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

        bool CompactHomeFrontage=>(Kind)tool==Kind.Homes&&lotSettings[tool].minFloors<3&&design[tool]<=1;

        Vector2Int SmallStreetSize(int seed){
            var kind=(Kind)tool;
            int model=design[tool],floors=lotSettings[tool].minFloors;
            bool low=floors<3&&(model==0||model==1)&&(kind==Kind.Homes||kind==Kind.Shops);
            bool tall=floors>=8||kind==Kind.Industry||(kind==Kind.Homes?model==6:model==5);
            bool factory=kind==Kind.Industry&&(model==3||model==5);
            uint h=Geo.Hash((uint)seed+731u);
            // Dimensions are metres. Changing the snap interval must never
            // scale factories or towers. Reserve a second address row for
            // narrow houses even when two front doors share a road cell.
            int width=factory?28:tall?20:low?12:16;
            int depth=factory?36:tall?24:20;
            if(CompactHomeFrontage){
                width=8+2*(int)(h%3);
                depth=22;
            }else if((h&1)!=0)width+=low?2:4;
            return new Vector2Int(width,depth+2*(int)((h>>3)%3));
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
            int limit,int maxDepth,bool one=false,Vector2Int exact=default,int dragDepth=0,bool meet=false){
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
            bool narrow=SmallPlots&&CompactHomeFrontage;
            int minimum=(locked||narrow)&&plan.kind==Kind.Homes?8:12;
            for(int s=start;s+minimum<=end&&frontParcels.Count<limit;){
                int seed=Index(road.x,road.y)+s*71;
                var desired=exact.x>0?exact:StreetSize(one?Index(road.x,road.y):seed);
                if(dragDepth>0)desired.y=dragDepth;
                int width=desired.x;
                if(!locked){
                    if(SmallPlots){
                        if(maxDepth<=Size)width=Max(width,Size);
                        // Split a short tail between the last two lots. Never
                        // turn a 16 m request into a 27 m corner property.
                        int left=end-s;
                        if(left>width&&left-width<minimum&&left>=2*minimum)
                            width=Clamp(RoundToInt(left/(2f*ZoneStep))*ZoneStep,minimum,left-minimum);
                    }else if(width==previous)width+=3;
                    width=Min(width,end-s);
                    if(!one&&end-s-width<minimum){
                        int remaining=end-s;
                        width=remaining>=32&&remaining>width+5?remaining/2:remaining;
                    }
                }
                if(width>end-s){frontageStop=$"Need {width} m · {end-s} m left";break;}
                CurveParcel site=null;
                int depth=meet&&!locked?maxDepth:Min(maxDepth,desired.y);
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
                        if(issue==null&&Painting){
                            p.compactDrive=SmallPlots;
                            var m=p.DistrictModel(tiles,plan);
                            if(new ParkingLot(p.address,m,p.street,p.fit.yaw,p,entranceOnly:true).fromStreet==null)issue="No usable entrance";
                        }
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
                    if(site!=null||locked||w==minimum)break;
                    w=SmallPlots?Max(minimum,w-ZoneStep):Max(12,FloorToInt((s+w+7)/16f)*16-8-s);
                }
                if(site==null){
                    if(!Painting)break;
                    firstObstacle??=frontageStop;
                    s+=Max(1,16-((s+8)%16+16)%16);continue;
                }
                if(Painting&&fillFace!=null&&!fillFace.Allows(site,tiles)){s+=w;continue;}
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
            int travel=Dot(to-from,along);
            int minWidth=plan.kind==Kind.Homes?8:12;
            bool dotRow=DotStroke&&!single&&Abs(travel)>=minWidth;
            if(dotRow&&travel<0){along=-along;offset=-offset;}
            if(single||frontage.Count==1&&!dotRow){
                var size=StreetSize(f.road);
                bool drag=single&&frontPress.HasValue&&anchor>=0&&Abs(Dot(to-from,along))>=minWidth;
                int start=offset-size.x/2;
                if(drag){
                    start=Min(offset,Dot(to-road*Size,along));
                    size=new Vector2Int(Abs(Dot(to-from,along)),Max(Dot(from-road*Size,back),Dot(to-road*Size,back))-tiles[f.road].RoadWidth/2);
                    if(DotStroke&&size.y<12)size.y=StreetSize(f.road).y;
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
                if(frontPress.HasValue&&frontCursor.HasValue&&Dot(to-from,along)>=minWidth){
                    start=Clamp(offset,-8,8);
                    end=Min(end,Dot(to-road*Size,along));
                }
                int depth=dotRow?Dot(to-road*Size,back)-tiles[f.road].RoadWidth/2:0;
                Strip(plan,road,along,back,start,end,FollowRoad?FollowLimit:128,96,dragDepth:depth>=12?Min(96,depth):0);
                if(FollowRoad&&frontageStop==null&&frontCursor.HasValue&&Dot(to-road*Size,along)>end)
                    frontageStop="End of usable street · Check land and links";
            }
            FinishStrip(plan);
        }

        // Walk each continuous offset curb once in station order. Select by
        // the land behind it so dragging from either corner buys the same lots.
        bool FillCurbs(Tile plan,Vector2Int lo,Vector2Int hi){
            var seen=new System.Collections.Generic.HashSet<int>();
            var book=ParcelBook.For(tiles);
            bool started=false;
            bool InsideBox(Vector3 p)=>fillFace!=null||p.x>=lo.x*Size-8.01f&&p.x<=hi.x*Size+8.01f&&
                p.z>=lo.y*Size-8.01f&&p.z<=hi.y*Size+8.01f;
            for(int z=Max(0,lo.y-1);z<=Min(N-1,hi.y+1);z++)
            for(int x=Max(0,lo.x-1);x<=Min(N-1,hi.x+1);x++){
                int id=Index(x,z);var road=tiles[id];
                if(!Curves.Curved(road)||road.kind!=Kind.Road||road.mapped||road.land!=Land.Plain||road.curveTo<=road.curveFrom||!seen.Add(id))continue;
                for(int side=-1;side<=1;side+=2){
                    var normal=Vector3.Cross(Vector3.up,Curves.RowTangent(road,road.curveFrom))*side;
                    var f=new Curves.Front(default,normal,id,road.curveFrom);
                    var run=new Curves.FrontRun(tiles,f,new Curves.Front(default,normal,id,road.curveTo),1);
                    run.MarkRun(seen);
                    bool Selected(float s){
                        if(fillFace==null)return InsideBox(run.PointAt(s)+run.NormalAt(s)*2);
                        for(int offset=2;offset<=22;offset+=2){
                            var q=run.PointAt(s)+run.NormalAt(s)*offset;
                            var cell=new Vector2Int(RoundToInt(q.x/Size),RoundToInt(q.z/Size));
                            if(!Inside(cell.x,cell.y))return false;
                            if(tiles[Index(cell.x,cell.y)].kind!=Kind.Road)return fillFace.Has(cell)&&fillFace.Interior(q);
                        }
                        return false;
                    }
                    float s=0;
                    while(s<run.Length){
                        if(!Selected(s)){s+=1;continue;}
                        float end=s;
                        while(end<run.Length&&Selected(end))end=Min(end+1,run.Length);
                        if(!started){StartStrip();started=true;}
                        while(end-s>=1){
                            if(frontParcels.Count>=128){frontageStop="128 sites per stroke";return true;}
                            var size=StreetSize(id+RoundToInt(s)*71);
                            int minimum=SmallPlots&&CompactHomeFrontage?8:11;
                            float width=end-s<size.x+minimum?end-s:size.x;
                            int depth=Min(96,size.y);
                            // Leave the opposite bank its share of a shallow block.
                            var mid=run.PointAt(s+width*.5f);
                            var dir=run.NormalAt(s+width*.5f);
                            for(int m=12;m<=depth*2+8;m+=2){
                                var v=mid+dir*m;int u=RoundToInt(v.x/Size),j=RoundToInt(v.z/Size);
                                if(!Inside(u,j)||!InsideBox(v))break;
                                if(tiles[Index(u,j)].kind==Kind.Road){depth=Min(depth,m/2);break;}
                            }
                            CurveParcel site=null;
                            string issue="Narrow remainder";
                            for(float w=width;w>=minimum&&site==null;w-=ZoneStep)
                            for(int d=depth;d>=12;d-=2){
                                var p=run.Slice(tiles,s,s+w,d*100);
                                if(p==null){issue="Bend too tight";continue;}
                                bool fits=true;
                                for(int i=0;i<p.ring.Length;i++)if(!InsideBox(p.Point(i))){fits=false;break;}
                                if(!fits){issue="Extend selection";continue;}
                                issue=AllocateParcel(p,book);if(issue!=null)continue;
                                if(fillFace!=null&&!fillFace.Allows(p,tiles)){issue="Outside block";continue;}
                                p.compactDrive=SmallPlots;
                                var t=p.DistrictModel(tiles,plan);
                                if(!t.wings.Valid()||new ParkingLot(p.address,t,p.street,p.fit.yaw,p,entranceOnly:true).fromStreet==null){
                                    issue="No usable entrance";continue;
                                }
                                site=p;width=w;break;
                            }
                            if(site==null){
                                float gap=width<12?width:Min(8,end-s);
                                if(end-s-gap<11)gap=end-s;
                                var outline=run.Margin(s,Max(1,depth),s+gap);
                                bendGaps.Add((outline,RoundToInt(gap),gap*depth,issue,run,s));
                                unusedStreet+=RoundToInt(gap);frontageStop=issue;s+=gap;continue;
                            }
                            var model=site.DistrictModel(tiles,plan);
                            frontParcels.Add(site);brush.Add(site.address);frontArea+=site.fit.area;
                            CheckPolicy(site,model);
                            frontBays+=ParkingRows.Count(model.wings.site,site.fit.Width,site.fit.Depth);
                            price+=Catalog.Price(model);s+=width;
                        }
                        s=end;
                    }
                }
            }
            return started;
        }

        // Four neighbours keep the two banks of a diagonal separate. Deck
        // ownership (spanRoot) is independent of the ground-level road.
        sealed class StreetFace {
            internal readonly HashSet<int> land=new();
            internal Vector2Int lo,hi;
            // Refine the coarse candidate against swept pavement, including
            // intervals donated to adjoining curve cells at junctions.
            int width,height;
            Vector3 origin;
            byte[] mask;
            int Pixel(Vector3 v){
                int x=FloorToInt((v.x-origin.x)*2),y=FloorToInt((v.z-origin.z)*2);
                return (uint)x<width&&(uint)y<height?x+y*width:-1;
            }
            internal bool Interior(Vector3 v){
                int i=Pixel(v);return i>=0&&mask[i]==2;
            }
            internal bool Enclosed(Tile[] map,int seed,out Vector3 gap){
                // A diagonal's last road cell can be two tiles beyond
                // the last patch of open ground at an acute junction.
                const int reach=2;
                origin=Pos(lo.x-reach-1,lo.y-reach-1);
                width=(hi.x-lo.x+2*reach+2)*32;height=(hi.y-lo.y+2*reach+2)*32;
                gap=default;
                if(width*height>3000000)return false;
                mask=new byte[width*height];
                void Sweep(Vector3 a,Vector3 b,float half){
                    var d=b-a;d.y=0;float length=d.magnitude;
                    if(length<.001f)return;
                    d/=length;a-=origin;b-=origin;
                    int x0=Max(0,FloorToInt(2*(Min(a.x,b.x)-half))),x1=Min(width-1,CeilToInt(2*(Max(a.x,b.x)+half)));
                    int y0=Max(0,FloorToInt(2*(Min(a.z,b.z)-half))),y1=Min(height-1,CeilToInt(2*(Max(a.z,b.z)+half)));
                    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
                        float u=x*.5f+.25f-a.x,v=y*.5f+.25f-a.z;
                        float along=Clamp(u*d.x+v*d.z,0,length);
                        u-=along*d.x;v-=along*d.z;
                        if(u*u+v*v<=half*half)mask[y*width+x]=1;
                    }
                }
                for(int z=Max(0,lo.y-reach);z<=Min(N-1,hi.y+reach);z++)
                for(int x=Max(0,lo.x-reach);x<=Min(N-1,hi.x+reach);x++){
                    int id=Index(x,z);var t=map[id];
                    if(t.kind!=Kind.Road)continue;
                    float half=t.RoadWidth*.5f;
                    if(Curves.Curved(t)){
                        Curves.PavementAxis(t,0,out var a,out _);
                        for(int j=1;j<=12;j++){
                            Curves.PavementAxis(t,j/12f,out var b,out _);
                            Sweep(a,b,half);a=b;
                        }
                    }else{
                        var c=Pos(x,z);
                        for(int k=0;k<4;k++){
                            int n=EarthField.Next(id,k);
                            if(n<0||map[n].kind!=Kind.Road)continue;
                            var neighbour=map[n];
                            // A curve terminus owns the centre of its tile. The
                            // joining straight arm extends to that mouth.
                            if(Curves.Curved(neighbour)){
                                if((neighbour.curveA==n&&neighbour.curveFrom==0)||
                                    (neighbour.curveB==n&&neighbour.curveTo==1))
                                    Sweep(c,Pos(n%N,n/N),Min(half,neighbour.RoadWidth*.5f));
                                continue;
                            }
                            Sweep(c,(c+Pos(n%N,n/N))*.5f,half);
                        }
                    }
                }
                int root=Pixel(Pos(seed%N,seed/N));
                if(root<0||mask[root]!=0)return false;
                // Save the incoming direction so a leak points at the opening
                // in the road barrier instead of the edge of our search box.
                var back=new sbyte[mask.Length];
                var todo=new Queue<int>();todo.Enqueue(root);mask[root]=2;
                void Visit(int i,sbyte dir){if(mask[i]==0){mask[i]=2;back[i]=dir;todo.Enqueue(i);}}
                while(todo.Count>0){
                    int i=todo.Dequeue(),x=i%width,y=i/width;
                    if(x==0||y==0||x==width-1||y==height-1){
                        while(i!=root){
                            var q=origin+new Vector3(i%width*.5f+.25f,0,i/width*.5f+.25f);
                            int a=RoundToInt(q.x/Size),b=RoundToInt(q.z/Size);
                            if(Inside(a,b)&&map[Index(a,b)].kind==Kind.Road)gap=q;
                            i+=Abs(back[i])==1?back[i]:back[i]/2*width;
                        }
                        return false;
                    }
                    Visit(i-1,1);Visit(i+1,-1);Visit(i-width,2);Visit(i+width,-2);
                }
                land.RemoveWhere(i=>!Interior(Pos(i%N,i/N)));
                return true;
            }
            internal bool Has(Vector2Int p)=>Inside(p.x,p.y)&&land.Contains(Index(p.x,p.y));
            internal bool Has(Vector3 v)=>Has(new Vector2Int(RoundToInt(v.x/Size),RoundToInt(v.z/Size)));
            internal bool Allows(CurveParcel p,Tile[] map){
                if(!Has(p.fit.Center)||mask!=null&&!Interior(p.fit.Center))return false;
                // IndexCells includes every intersecting tile. Boundary road
                // cells are checked against the actual curb by the survey.
                foreach(int id in p.cells)if(!land.Contains(id)&&map[id].kind!=Kind.Road)return false;
                return true;
            }
        }
        StreetFace fillFace,heldFace;
        Vector3 faceBreak;
        StreetFace TraceFace(int seed,out string issue){
            faceBreak=default;issue="Pick open land";
            if((uint)seed>=Count||tiles[seed].kind==Kind.Road)return null;
            var face=new StreetFace{lo=Coord(seed),hi=Coord(seed)};
            var queue=new Queue<int>();queue.Enqueue(seed);face.land.Add(seed);
            while(queue.Count>0){
                int cell=queue.Dequeue();var v=Coord(cell);
                face.lo=Vector2Int.Min(face.lo,v);face.hi=Vector2Int.Max(face.hi,v);
                if(v.x==0||v.y==0||v.x==N-1||v.y==N-1||face.land.Count>1024){
                    issue=face.land.Count>1024?"Too large · drag area":"Open edge · drag area";return null;
                }
                void Visit(int id){
                    if(tiles[id].kind!=Kind.Road&&face.land.Add(id))queue.Enqueue(id);
                }
                Visit(cell+1);Visit(cell-1);Visit(cell+N);Visit(cell-N);
            }
            if(!face.Enclosed(tiles,seed,out faceBreak)){
                issue=faceBreak==default?"Unclear · drag area":"Open curb · drag area";return null;
            }
            issue=null;return face;
        }

        bool FillStreet(Tile plan){
            int first=anchor>=0?anchor:hover;
            var lo=Vector2Int.Min(Coord(first),Coord(hover));
            var hi=Vector2Int.Max(Coord(first),Coord(hover));
            fillFace=null;
            if(anchor>=0&&first==hover){
                fillFace=TraceFace(first,out var issue);
                if(fillFace==null){problem=issue;return true;}
                lo=fillFace.lo;hi=fillFace.hi;
            }
            bool In(Vector2Int p)=>fillFace!=null?fillFace.Has(p):p.x>=lo.x&&p.x<=hi.x&&p.y>=lo.y&&p.y<=hi.y;
            bool found=FillCurbs(plan,lo,hi);
            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++){
                var cell=new Vector2Int(x,z);
                if(!In(cell))continue;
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
                    var opposite=cell+back*depth;
                    bool meet=fillFace!=null&&depth>1&&RoadAt(opposite);
                    if(meet){
                        // Share the actual curb-to-curb clearance, including
                        // differing street widths and an odd metre at the seam.
                        int clear=(depth+1)*Size-(tiles[Index(road.x,road.y)].RoadWidth+tiles[Index(opposite.x,opposite.y)].RoadWidth)/2;
                        cap=(clear+(k%2==0?1:0))/2;
                    }else if(depth>1&&RoadAt(opposite))cap/=2;
                    Strip(plan,road,along,back,-8,span*Size-8,128,cap,meet:meet);
                    if(frontParcels.Count>=128){frontageStop="128 sites per stroke";FinishStrip(plan);return true;}
                }
            }
            if(found)FinishStrip(plan);
            else if(fillFace!=null){problem="No clear frontage";return true;}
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
        // The inside corner of this south-facing L used to split by a
        // fraction of a millimetre where two clipping paths met.
        static void CheckRoofSupport(Tile[] map){
            var parcel=CurveParcel.Rectangle(new Vector2Int(824,1016),Vector2Int.right,Vector2Int.down,20,40,Index(52,64));
            if(parcel.SurveyShape()!=null)throw new System.InvalidOperationException("Invalid roof fixture");
            parcel.compactDrive=true;
            parcel.Assign(Index(52,62));
            var rules=LotRules.Preset(2);rules.parking=0;
            var home=new Tile{kind=Kind.Homes,design=2,rules=rules,level=1};
            var shape=parcel.Envelope(parcel.Plan(home));
            var wing=new Vector2(-7.9f,4);
            if(shape==null||!shape.ell||!shape.RoofSupported()||!shape.RoofSpace(wing,1.8f))
                throw new System.InvalidOperationException("Unsupported L roof at "+parcel.address);
            if(shape.RoofSpace(wing,2.6f))
                throw new System.InvalidOperationException("Roof equipment overhangs the side wing");
            shape.roof.RemoveRange(0,3);
            if(shape.RoofSupported())throw new System.InvalidOperationException("Missing roof triangle accepted");

            // The shallow bend on the triangular block must survive wall
            // simplification and rebuilding the parcel from its saved survey.
            int a=Index(48,59),c=Index(52,63),b=Index(55,68);
            var ids=new List<int>();
            if(!Curves.Plan(map,a,c,b,ids,out var error))throw new System.InvalidOperationException(error);
            Curves.Apply(map,ids,a,c,b);
            var front=new Curves.Front(default,Vector3.right,a);
            var run=new Curves.FrontRun(map,front,front,1);
            var bend=run.Slice(map,113,133,2200);
            if(bend==null)throw new System.InvalidOperationException("Missing curved roof fixture");
            bend.compactDrive=true;
            bend.Assign(Index(54,64));
            var restored=Curves.Restore(bend,map);
            if(restored==null||restored.Envelope(restored.Plan(home))?.RoofSupported()!=true)
                throw new System.InvalidOperationException("Unsupported curved roof at "+bend.address);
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
            foreach(var size in new[]{new Vector2Int(8,22),new Vector2Int(10,24),new Vector2Int(12,12),new Vector2Int(17,39),new Vector2Int(31,19),new Vector2Int(41,45)}){
                var along=new Vector2Int(back.y,-back.x);
                var start=new Vector2Int(70,70)*Size+back*8-along*(size.x/2);
                var parcel=CurveParcel.Rectangle(start,along,back,size.x,size.y,street);
                parcel.compactDrive=size.x<12;
                if(parcel.SurveyShape()!=null||parcel.fit.area!=size.x*size.y||parcel.cells.Contains(street))
                    throw new System.InvalidOperationException("Invalid street survey "+size);
                parcel.Assign(parcel.cells[0]);
                var restored=Curves.Restore(parcel,map);
                if(restored==null||!restored.SameQuote(parcel)||restored.fit.Center!=parcel.fit.Center)
                    throw new System.InvalidOperationException("Changed street boundary after reload");
                foreach(var kind in new[]{Kind.Homes,Kind.Shops,Kind.Offices,Kind.Industry})
                foreach(bool far in new[]{false,true}){
                    if(size.x<12&&kind!=Kind.Homes)continue;
                    var t=parcel.Plan(new Tile{kind=kind,design=kind==Kind.Industry?3:kind==Kind.Offices?2:1,level=1});
                    var shell=parcel.Envelope(t);
                    if(shell!=null&&!far){
                        if(!shell.RoofSupported())throw new System.InvalidOperationException($"Unsupported roof {kind} {size} {back}");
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
                if(shell==null||!shell.RoofSupported())throw new System.InvalidOperationException("Unsupported elbow roof "+angle);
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
            CheckRoofSupport(map);
            Debug.Log($"Street parcel checks passed. {checkedModels} models across four orientations and both detail levels.");
        }
    }
}
#endif
