using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // One list of surveyed sites feeds the plans, permits, invoice and purchase.
        readonly List<Footprint> subdivision=new();
        readonly HashSet<int> allocated=new();
        Footprint fitted;
        bool AutoSize=>Zoned((Kind)tool)&&preferredSize[tool].x==0;

        // Frontage and depth in street coordinates. Stable per location, even
        // when a paused player changes overlays or extends a stroke.
        Vector2Int LotTarget(int id){
            if(SmallPlots){
                // Off-street fallback only supports whole address cells.
                var size=SmallStreetSize(id);
                return new Vector2Int(Max(1,RoundToInt(size.x/(float)Size)),Max(1,RoundToInt(size.y/(float)Size)));
            }
            var k=(Kind)tool;
            int d=design[tool],floors=lotSettings[tool].minFloors;
            int v=(int)(Geo.Hash((uint)(id+tool*947))%6);
            if(k==Kind.Industry){
                if(d==1||d==4)return new Vector2Int(2,v<3?1:2);
                return new Vector2Int(d==3||d==5||v>=2?3:2,v>=4?3:2);
            }
            if(floors>=8||k==Kind.Homes&&d==6||k!=Kind.Homes&&d==5)
                return new Vector2Int(v<2?2:3,v==5?3:2);
            if(k==Kind.Homes&&d==5)return new Vector2Int(v<4?2:3,v<3?1:2);
            if(k==Kind.Homes&&(d==1||d==0&&floors<3))
                return new Vector2Int(v<3?1:2,v==3?1:2);
            if(k==Kind.Shops&&(d==1||d==0&&floors<3))
                return new Vector2Int(v<2?1:v==5?3:2,v==2||v==3?1:2);
            return new Vector2Int(v<4?2:3,v==0&&d!=3?1:v==5?3:2);
        }

        bool RoadSide(int x,int z)=>Inside(x,z)&&tiles[Index(x,z)].kind==Kind.Road;
        int FrontScore(Footprint b,bool side){
            for(int i=0;i<(side?b.Depth:b.Width);i++){
                if(side?RoadSide(b.X-1,b.Z+i)||RoadSide(b.Right+1,b.Z+i):
                    RoadSide(b.X+i,b.Z-1)||RoadSide(b.X+i,b.North+1))return 1;
            }
            return 0;
        }
        Footprint FitSingle(){
            var best=new Footprint(hover%N,hover/N,1,1);
            if(tiles[hover].kind>=Kind.Homes){
                int owner=Footprint.Owner(tiles,hover);
                if(!tiles[owner].mapped&&!tiles[owner].parcel.Active)return Footprint.At(owner,tiles[owner]);
            }
            if(CheckSite(best)!=null)return best;
            var target=LotTarget(hover);
            int high=int.MinValue;
            for(int turn=0;turn<2;turn++){
                int maxW=turn==0?target.x:target.y,maxD=turn==0?target.y:target.x;
                for(int w=maxW;w>0;w--)for(int d=maxD;d>0;d--)
                for(int i=0;i<w;i++)for(int j=0;j<d;j++){
                    var b=new Footprint(hover%N-i,hover/N-j,w,d);
                    if(!b.Fits)continue;
                    int score=FrontScore(b,turn!=0)*1000+b.Area*40-Abs(w-1-2*i)-Abs(d-1-2*j);
                    if(score<=high||CheckSite(b)!=null)continue;
                    best=b;high=score;
                }
            }
            return best;
        }

        void AddPlot(Footprint b,Tile t){
            subdivision.Add(b);brush.Add(b.Address);
            for(int n=0;n<b.Area;n++)allocated.Add(b.Cell(n));
            price+=Catalog.Price(b.SizeTile(t,b.Address));
            ShadeSite(b,Palette(tool,(byte)(brush.Count%2==0?78:42)));
        }

        // Pack from the chosen edge. A blocked site never consumes an address
        // or any part of the next site. The final plot absorbs a short remainder.
        bool PackPlot(Tile t,int x,int z,int dx,int dz,int nx,int nz,int span,int depth){
            var size=LotTarget(Index(x,z));
            if(!SmallPlots&&Painting&&depth==1)size.x=Max(size.x,2);
            if(Painting&&t.kind==Kind.Homes){
                // Avoid creating a second row of unsellable rear houses. On
                // opposing streets leave the rear frontage for the other side.
                int length=Min(depth,Footprint.MaxSide);
                for(int n=1;n<=length;n++){
                    int col=x+nx*n,row=z+nz*n;
                    if(!RoadSide(col,row))continue;
                    length=n==1?1:(n+1)/2;break;
                }
                size.y=SmallPlots?Min(length,size.y):Min(length,Max(size.y,Min(3,length)));
            }
            if(!SmallPlots&&subdivision.Count>0){
                var previous=subdivision[^1];
                int lastWidth=nx==0?previous.Width:previous.Depth;
                int lastDepth=nx==0?previous.Depth:previous.Width;
                if(previous.Contains(Index(x-dx,z-dz))&&size.x==lastWidth&&Min(size.y,depth)==lastDepth){
                    // Break a repeated frontage without exceeding the drawn edge.
                    if(depth==1)size.x=lastWidth==2?3:2;
                    else if(size.x==1||size.x==2&&t.kind==Kind.Industry)size.x++;
                    else if(size.x>2||size.y>1)size.x--;
                    else size.y=2;
                }
            }
            if(!SmallPlots&&span==size.x+1&&depth==1&&size.x<4)size.x++;
            Footprint best=default;
            for(int w=Min(size.x,span);w>=1;w--)
            for(int d=Min(size.y,depth);d>=1;d--){
                if(w*d<=best.Area)continue;
                int ex=x+dx*(w-1)+nx*(d-1),ez=z+dz*(w-1)+nz*(d-1);
                var b=new Footprint(Min(x,ex),Min(z,ez),Abs(ex-x)+1,Abs(ez-z)+1);
                if(!b.Fits)continue;
                bool taken=false;
                for(int n=0;n<b.Area;n++)if(allocated.Contains(b.Cell(n))){taken=true;break;}
                if(!taken&&CheckSite(b)==null)best=b;
            }
            if(best.Area==0)return false;
            AddPlot(best,t);return true;
        }
        void FinishPlots(Tile t,int through=-1){
            if(brush.Count==0)problem??=frontageStop??(Painting&&t.kind==Kind.Homes?"Include open land beside a road":"No clear land in the selection");
            else if(price>wallet.Money)problem??="Insufficient funds";
            if(problem!=null){
                foreach(var b in subdivision)ShadeSite(b,Rose);
            }else if(brush.Count<=128)
                view.ShowPlan(default,t,pinInk,row:brush,front:through<0?null:frontage,through:through,plots:subdivision);
        }
        void Subdivide(){
            var t=Choice();
            if(Painting&&FillStreet(t))return;
            if(RowLots){
                Curves.Frontage(tiles,anchor>=0?anchor:hover,hover,frontage,anchor>=0?frontPress:frontCursor,frontCursor);
                if(frontage.Count>0&&!Curves.Curved(tiles[frontage[0].road])){StraightFront(t,false);return;}
            }
            int start=anchor<0?hover:anchor;
            int x0=Min(start%N,hover%N),z0=Min(start/N,hover/N);
            int x1=Max(start%N,hover%N),z1=Max(start/N,hover/N);
            frontageStop=null;
            if(RowLots){
                bool across=x1-x0>=z1-z0;
                int dx=across?(hover%N<start%N?-1:1):0,dz=across?0:(hover/N<start/N?-1:1);
                int x=start%N,z=start/N;
                int nx=across?0:RoadSide(x+1,z)?-1:1,nz=across?(RoadSide(x,z+1)?-1:1):0;
                int span=1+(across?x1-x0:z1-z0);
                for(int i=0;i<span;i++){
                    int a=x+i*dx,b=z+i*dz;
                    if(allocated.Contains(Index(a,b)))continue;
                    if(!PackPlot(t,a,b,dx,dz,nx,nz,span-i,3)){problem="Row blocked at "+a+" / "+b;break;}
                }
            }else{
                // Give perimeter streets first pick, then divide the remaining interior.
                for(int pass=0;pass<(t.kind==Kind.Homes?1:2);pass++)
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                    int i=Index(x,z);
                    if(allocated.Contains(i)||tiles[i].kind!=Kind.Empty||tiles[i].land!=Land.Plain)continue;
                    if(pass==1||RoadSide(x,z-1))PackPlot(t,x,z,1,0,0,1,x1-x+1,z1-z+1);
                    else if(RoadSide(x,z+1))PackPlot(t,x,z,1,0,0,-1,x1-x+1,z-z0+1);
                    else if(RoadSide(x-1,z))PackPlot(t,x,z,0,1,1,0,z1-z+1,x1-x+1);
                    else if(RoadSide(x+1,z))PackPlot(t,x,z,0,1,-1,0,z1-z+1,x-x0+1);
                }
            }
            FinishPlots(t);
        }
        string PlotSummary()=>$"{brush.Count} "+(brush.Count==1?"site":"sites")+$"   ·   {allocated.Count*Size*Size:N0} m²   ·   ${price:N0}";
    }
}
