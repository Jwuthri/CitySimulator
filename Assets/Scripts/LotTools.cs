using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly Vector2Int[] preferredSize=new Vector2Int[Names.Length];
        readonly HashSet<int> clearing=new HashSet<int>();
        readonly LotRules[] lotSettings=new LotRules[Names.Length];
        bool paintLots,rowLots,followRoad;
        bool RowLots=>rowLots && ChooseType && Zoned((Kind)tool);
        bool Painting=>ChooseType && paintLots && Zoned((Kind)tool);
        bool SingleLot=>ChooseType && !Painting && !RowLots && !FreeLot;
        void CopyLot(Tile source,bool withPlan=false){
            int kind=(int)source.kind;
            if(!Zoned(source.kind) && !Catalog.Civic(source))return;
            design[kind]=source.design;
            tier[kind]=source.rules.bands==0?source.income:0;
            lotSettings[kind]=source.rules;
            preferredSize[kind]=source.parcel.Active?
                new Vector2Int(Clamp(RoundToInt(source.parcel.Width/Size),1,Footprint.MaxSide),
                    Clamp(RoundToInt(source.parcel.Depth/Size),1,Footprint.MaxSide)):new Vector2Int(source.Width,source.Depth);
            fixedMetres[kind]=default;
            if(source.parcel.Active&&ParcelBook.For(tiles).sites.TryGetValue(source.parcel.address,out var shape)&&shape.streetLot)
                fixedMetres[kind]=new Vector2Int(shape.FrontMetres,shape.RearMetres);
            paintLots=rowLots=followRoad=false;
            PickTool(kind);
            copiedStyle=source.style;
            if(source.kind==Kind.Park){
                copiedGarden=Gardens.For(tiles).Get(source.garden);
                designGarden=copiedGarden!=null;
                if(designGarden){Notify("Park copied   ·   Place to revise the entrances");return;}
            }
            bool free=source.parcel.Active&&ParcelBook.For(tiles).sites.TryGetValue(source.parcel.address,out var p)&&p.painted;
            if(withPlan&&source.wings.site.Active){
                freeShape=free;brushNext=true;copiedPaint=source.wings;
                copiedSize=new Vector2Int(source.Width,source.Depth);
                Notify(free?"Draw a compatible outline to reuse this plan":"Choose a matching lot for the painted plan");return;
            }
            if(free){
                freeShape=brushNext=true;copiedPaint=source.wings;
                Notify("Draw a compatible outline to reuse this plan");return;
            }
            Notify("Lot settings copied   ·   Choose a location");
        }
        Vector2Int Preferred(int kind){
            var size=preferredSize[kind];
            if(size.x==0&&Zoned((Kind)kind)&&kind==tool)return LotTarget(Max(0,hover));
            return size.x>0?size:kind==12?new Vector2Int(2,2):Footprint.DefaultSize((Kind)kind,design[kind]);
        }
        Footprint Placement(){
            if(!RowLots && anchor>=0 && hover>=0 && anchor!=hover)
                return new Footprint(anchor%N,anchor/N,1,1).Include(hover);
            if(SingleLot&&AutoSize&&fitted.Area>0)return fitted;
            var size=Preferred(tool);
            int i=Max(hover,0);
            return new Footprint(i%N-(size.x-1)/2,i/N-(size.y-1)/2,size.x,size.y);
        }

        string CheckSite(Footprint box,int existing=-1){
            if(box.Width>Footprint.MaxSide || box.Depth>Footprint.MaxSide)return "Maximum footprint is 6 × 6";
            if(!box.Fits)return "Keep the entire site on the map";
            for(int n=0;n<box.Area;n++){
                int i=box.Cell(n);
                if(existing>=0 && Footprint.Owner(tiles,i)==existing)continue;
                if(Bay.Protected(i))return "Protected landmark";
                if(ParcelBook.For(tiles).Occupied(i))return "Reserved parcel";
                if(RealRegion.Active){
                    int owner=RealRegion.Current.owners[i];
                    if(owner>=0 && owner!=existing && tiles[owner].mapped)return "Clear mapped buildings first";
                }
                if(tiles[i].land==Land.Sea)return "Move the lot away from water";
                if(tiles[i].land==Land.Ridge)return "Move the lot off the slope";
                if(tiles[i].kind!=Kind.Empty)return "Clear the entire site first";
                for(int d=0;d<4;d++){
                    int other=EarthField.Next(i,d);
                    if(other>=0&&tiles[other].slip!=0)return "Leave the slip road frontage clear";
                }
                if(tiles[i].publicPath)return "Keep the promenade clear";
                if(Curves.Reserved(tiles,i))return "Leave space for the curved street";
                if(metro.Overhead(i)||rail.Overhead(i))return "Leave space for the elevated metro";
            }
            return null;
        }
        void Outline(Footprint box){
            Shader.SetGlobalVector("_SiteBounds",new Vector4(box.X,box.Z,box.Right+1,box.North+1));
            Shader.SetGlobalColor("_SiteLine",problem==null?Mint:Rose);
        }
        void ShadeSite(Footprint box,Color32 color){
            for(int z=Max(0,box.Z);z<=Min(N-1,box.North);z++)
            for(int x=Max(0,box.X);x<=Min(N-1,box.Right);x++)preview[Index(x,z)]=color;
        }
        void ShowReach(Footprint box,Tile t){
            int radius=Catalog.Reach(t,wallet.Outreach);
            if(radius==0)return;
            int cx=box.X+box.Right,cz=box.Z+box.North;
            int group=ServiceGroup(t,box);
            bool response=Catalog.Response(t.kind);
            int district=response?sim.VehicleGroup(t.parcel.Active?t.parcel.street:sim.SiteFront(box)):0;
            for(int z=Max(0,cz/2-radius);z<=Min(N-1,cz/2+radius);z++)
            for(int x=Max(0,cx/2-radius);x<=Min(N-1,cx/2+radius);x++){
                int i=Index(x,z);
                if(tiles[i].land!=Land.Plain || !Catalog.InRange(2*x-cx,2*z-cz,radius))continue;
                if(tiles[i].lotParent!=0)continue;
                if(contextVisible&&CityBarVisible&&Catalog.Response(t.kind)&&tiles[i].kind!=Kind.Empty)continue;
                bool linked=group!=0 && (t.kind==Kind.Park || tiles[i].group==group);
                if(linked&&response)linked=district!=0&&sim.VehicleGroup(sim.Frontage(i))==district;
                var tint=Palette((int)t.kind,(byte)(linked?76:29));
                if(tiles[i].Area==1)preview[i]=tint;
                else ShadeSite(Footprint.At(i,tiles[i]),tint);
            }
        }
        Footprint previewLot;
        Footprint FitTerrain(Footprint box){
            // Keep explicit drags exact. For a click, try the nearest same-size
            // rectangle still containing the pointer if an edge hits a bank or hill.
            if((anchor>=0 && anchor!=hover) || !box.Fits || box.Area==1 ||
                tiles[hover].land!=Land.Plain || tiles[hover].kind!=Kind.Empty)return box;
            bool blocked=false;
            for(int n=0;n<box.Area;n++)if(tiles[box.Cell(n)].land!=Land.Plain){blocked=true;break;}
            if(!blocked)return box;
            var best=box;
            int distance=int.MaxValue;
            for(int z=hover/N-box.Depth+1;z<=hover/N;z++)
            for(int x=hover%N-box.Width+1;x<=hover%N;x++){
                int d=(x-box.X)*(x-box.X)+(z-box.Z)*(z-box.Z);
                if(d==0 || d>=distance)continue;
                var candidate=new Footprint(x,z,box.Width,box.Depth);
                if(CheckSite(candidate)!=null || tool==12&&!ParkingRoad(candidate))continue;
                best=candidate;distance=d;
                if(d==1)return best;
            }
            return best;
        }
        void PreviewSite(){
            if(AutoSize&&(anchor<0||hover==anchor))fitted=FitSingle();
            var box=previewLot=fitted.Area>0?fitted:FitTerrain(Placement());
            if(tool==(int)Kind.Park&&designGarden&&copiedGarden?.traced==true&&box.Fits&&
                box.Width*4==copiedGarden.width&&box.Depth*4==copiedGarden.depth){
                var copy=RelocateGarden(copiedGarden,box);
                problem=ParkClear(copy,-1);
                price=Catalog.Price(box.SizeTile(Choice(),copy.address))*copy.UsedLots/box.Area+copy.price;
                if(problem==null&&wallet.Money<price)problem="Insufficient funds";
                for(int n=0;n<box.Area;n++){
                    int id=box.Cell(n);if(!copy.Includes(id))continue;
                    if(problem==null)brush.Add(id);
                    preview[id]=problem==null?Solid(0x2ceac4,194):Solid(0xff5749,110);
                }
                return;
            }
            problem=CheckSite(box);
            TerraceSection pad=default;
            if(box.Fits&&box.Area==1&&Zoned((Kind)tool)&&earth.grades.ContainsKey(box.Address))
                problem=brushNext?"Use single placement for a terrace":Terrace(box,Choice(),out pad);
            if(AutoSize&&fitted.Area>0&&problem=="Clear the entire site first"){
                problem=tiles[hover].kind==Kind.Road?"Move beside the road":
                    $"Occupied · {box.Width*Size} × {box.Depth*Size} m · Choose open land";
            }
            if(tool==12 && problem==null && !ParkingRoad(box))problem="Place beside a road";
            var t=Choice();
            if(problem==null&&Catalog.Depot(t)&&buses.DepotGate(box.Address,box.SizeTile(t,box.Address))<0)
                problem="The depot entrance needs a street buses can enter and leave";
            price=Catalog.Price(t)+pad.cost;
            if(problem==null && wallet.Money<price)problem="Insufficient funds";
            if(problem==null){
                ShowReach(box,t);
                if(!Architecture.Outdoor(t))view.ShowPlan(box,t,pinInk);
                for(int n=0;n<box.Area;n++)brush.Add(box.Cell(n));
            }
            Outline(box);
            ShadeSite(box,problem!=null?Solid(0xff5749,110):Solid(0x2ceac4,Architecture.Outdoor(t)?(byte)194:(byte)34));
            if(problem!=null && box.Fits){
                for(int n=0;n<box.Area;n++){
                    int i=box.Cell(n);
                    if(tiles[i].land!=Land.Plain)preview[i]=Solid(0xff3329,230);
                }
            }
        }
        readonly List<CurveParcel> removePreview=new();
        void ClearSite(int cell){
            int id=Footprint.Owner(tiles,cell);
            if(tiles[id].loadingMate!=0){problem="Restore curb parking first";return;}
            if(tiles[id].spanRoot!=0){problem="Remove the raised span first";return;}
            if(tiles[id].district.historic){problem="Remove historic protection first";return;}
            if(!clearing.Add(id))return;
            if(tiles[id].parcel.Active){
                brush.Add(id);removePreview.Add(ParcelBook.For(tiles).sites[id]);return;
            }
            var box=Footprint.At(id,tiles[id]);
            for(int n=0;n<box.Area;n++){
                int i=box.Cell(n);
                if(Footprint.Owner(tiles,i)!=id)continue;
                brush.Add(i);
                preview[i]=Palette(10,188);
            }
        }
        void ChargeSite(Footprint box,int id,Tile plan,int amount,bool renovation=false){
            var edit=new Edit{price=amount};
            if(renovation&&Zoned(plan.kind)&&!tiles[id].mapped){
                edit.renovated=id;edit.renovationLevel=plan.level;
            }
            for(int n=0;n<box.Area;n++){
                int i=box.Cell(n);
                edit.ids.Add(i);edit.before.Add(tiles[i]);
            }
            if(earth.grades.TryGetValue(id,out var grade)){
                string issue=Terrace(box,plan,out var pad);
                if(issue!=null||amount!=Catalog.Price(plan)+pad.cost||wallet.Money<amount){
                    Notify(issue??"Review the new terrace cost");return;
                }
                edit.foundation=grade;
                grade.shift=0;
                earth.Set(grade);
                view.Regrade(edit.ids);
            }
            int source=tiles[id].kind==plan.kind&&plan.quality>tiles[id].quality?id:pinnedFacility;
            if(source>=0)sim.TrackQueue(source,id,plan,ServiceGroup(plan,box),(int)(localTime*60),amount);
            box.Place(tiles,id,plan);
            if(Zoned(plan.kind)&&plan.level==0&&edit.before.TrueForAll(t=>t.kind==Kind.Empty))TrackBlock(edit);
            if(plan.kind==Kind.Park)RetireLesson(ParkLesson);
            if(Zoned(plan.kind))RetireLesson(ZoneLesson);
            wallet.Money-=amount;
            Record(edit);ApplyEdit(edit);PlayBuild();
        }
        void PreviewRow(){
            var plan=Choice();
            if(FollowRoad){PreviewFront(plan);return;}
            int start=anchor<0?hover:anchor,dx=hover%N-start%N,dz=hover/N-start/N;
            bool across=Abs(dx)>=Abs(dz);
            int count=1+(across?Abs(dx)/plan.Width:Abs(dz)/plan.Depth);
            int stepX=across?(dx<0?-plan.Width:plan.Width):0;
            int stepZ=across?0:dz<0?-plan.Depth:plan.Depth;
            for(int j=0;j<count;j++){
                var box=new Footprint(start%N-(plan.Width-1)/2+j*stepX,start/N-(plan.Depth-1)/2+j*stepZ,plan.Width,plan.Depth);
                string error=CheckSite(box);
                problem??=error;
                if(error==null)brush.Add(box.Address);
                ShadeSite(box,error!=null?Rose:Palette(tool,(byte)(j%2==0?62:34)));
            }
            price=count*Catalog.Price(plan);
            if(price>wallet.Money)problem="Insufficient funds";
            if(problem==null)view.ShowPlan(default,plan,pinInk,row:brush);
        }
        void BuildRow(){
            if(FollowRoad&&earth.grades.Count>0&&frontParcels.Exists(p=>!p.free&&p.cells.Exists(earth.grades.ContainsKey))){
                HoldRow();return;
            }
            var plan=FollowRoad?FrontPlan():Choice();plan.level=0;
            var edit=new Edit{price=price};
            if((FollowRoad||singleBend||FreeLot)&&frontParcels.Count>0)BuyParcels(plan,edit);
            else for(int j=0;j<brush.Count;j++){
                int id=brush[j];
                var box=subdivision.Count>0?subdivision[j]:new Footprint(id%N-(plan.Width-1)/2,id/N-(plan.Depth-1)/2,plan.Width,plan.Depth);
                for(int n=0;n<box.Area;n++){
                    int i=box.Cell(n);
                    edit.ids.Add(i);edit.before.Add(tiles[i]);
                }
                box.Place(tiles,id,DistrictPlan.Apply(plan,tiles[id].district,id));
            }
            if(Zoned(plan.kind))TrackBlock(edit);
            wallet.Money-=price;
            Record(edit);ApplyEdit(edit);PlayBuild();
        }
        void BuildSite(Footprint box,Tile plan,int amount){
            if(Zoned(plan.kind))plan.level=0;
            else plan.build=Catalog.Duration(plan);
            int id=box.Address;
            if(!Zoned(plan.kind))preferredSize[tool]=new Vector2Int(box.Width,box.Depth);
            if(remedyLot>=0&&plan.kind==remedyKind)TrackResponse(id);
            ChargeSite(box,id,DistrictPlan.Apply(plan,tiles[id].district,id),amount);
            if(remedyLot>=0)ReturnToIssue();
            noticeEnd=0;
            if(!tiles[id].connected)Notify(plan.kind==Kind.Homes?"Build a street along the edge of the home site":"Build a street within two tiles of the site");
        }
        string SizeHint(){
            var box=previewLot;
            if(Zoned((Kind)tool)){
                if(problem!=null)return problem=="Clear the entire site first"?"Occupied site · Choose open land":problem;
                return $"{box.Width*Size} × {box.Depth*Size} m   ·   {box.Area*Size*Size:N0} m²   ·   ${price:N0}";
            }
            return box.Dimensions+"   ·   "+(problem??("$"+price.ToString("N0")));
        }
        void FootprintPicker(float x,ref float y,float width){
            float top=y;
            Txt(R(x+3,y,130,29),"Footprint",15,White,true);
            if(Button(R(x+width-100,y,98,29),"Default")){preferredSize[tool]=default;Preview();}
            y+=37;
            var box=Placement();
            var size=Preferred(tool);
            int Adjust(float left,string title,int value,int shown){
                float span=(width-12)/2;
                Txt(R(left+2,top+37,58,34),title,13,Muted,true);
                float a=left+span-110;
                if(Button(R(a,top+37,33,34),"−"))value=Max(1,value-1);
                Txt(R(a+33,top+37,44,34),shown.ToString(),17,Mint,true,1);
                if(Button(R(a+77,top+37,33,34),"+"))value=Min(Footprint.MaxSide,value+1);
                return value;
            }
            var next=new Vector2Int(Adjust(x,"Width",size.x,box.Width),Adjust(x+(width+12)/2,"Depth",size.y,box.Depth));
            if(next!=size){preferredSize[tool]=next;Preview();}
            y+=46;
            Fill(R(x+2,y,width-4,1),Line);y+=10;
        }
        string Output(Tile t){
            if(Catalog.Depot(t))return Catalog.DepotSlots(t)+" coach stands";
            if(Catalog.Response(t.kind))return (Catalog.JobCapacity(t)*Catalog.UnitsPerWorker(t.kind)).ToString("N0")+" units  ·  "+Catalog.Radius(t)+" tile radius";
            if(t.level==0 && Zoned(t.kind))t.level=1;
            if(Catalog.Venue(t))return Catalog.JobCapacity(t)+" jobs  ·  "+Catalog.Radius(t)+" tile reach";
            if(Catalog.Mixed(t))return Catalog.Capacity(t)+" people  ·  "+Catalog.JobCapacity(t)+" jobs";
            if(Zoned(t.kind))return Catalog.Capacity(t).ToString("N0")+(t.kind==Kind.Homes?" residents":" jobs");
            if(t.kind==Kind.Clinic)return Catalog.Rooms(t)+" rooms  ·  "+Catalog.Beds(t)+" beds";
            if(t.kind==Kind.School)return Catalog.Posts(t)*Catalog.PupilsPerTeacher+" seats  ·  "+Catalog.Reach(t,wallet.Outreach)+" tile reach";
            if(Catalog.Supply(t)>0)return Catalog.Supply(t).ToString("N0")+" units";
            return "Service radius   "+Catalog.Reach(t,wallet.Outreach)+" tiles";
        }
    }
}
