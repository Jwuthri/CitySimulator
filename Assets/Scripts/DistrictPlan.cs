using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    [System.Serializable]
    public struct DistrictPlan
    {
        public byte style,min,max,setback,shops,bays;
        public bool continuous,basement,historic;
        public bool Active=>max>0;
        public bool Valid=>style<=4&&setback<=5&&shops<=75&&bays<=12&&
            (!Active?style+min+setback+shops+bays==0&&!continuous&&!basement&&!historic:
            min>0&&max>=min&&max<=24&&(shops==0||min>=2)&&(!basement||bays>0));

        internal static Tile Apply(Tile t,DistrictPlan code,int id){
            if(!code.Active||!Zoned(t.kind)||t.mapped)return t;
            t.district=code;
            if(!t.rules.Planned)t.rules=LotRules.Preset(2);
            t.rules.minFloors=code.min;t.rules.maxFloors=code.max;
            if(t.kind==Kind.Homes&&code.shops>0)t.design=4;
            if(code.bays>0){
                int share=Min(65,15+code.bays*5);
                t.rules.building=(byte)Min(t.rules.building,90-share);
                t.rules.parking=(byte)Max(t.rules.parking,share);
            }
            t.wings=t.rules.Layout(t.rules.Floors(t.level),t.design,((id%N+id/N)&1)!=0);
            return t;
        }
        internal static int BusinessFloors(Tile t)=>!Catalog.Mixed(t)?0:t.district.shops==0?1:
            Unity.Mathematics.math.clamp((t.wings.Tallest*t.district.shops+50)/100,1,Unity.Mathematics.math.max(1,t.wings.Tallest-1));
    }

    internal sealed partial class CurveParcel
    {
        internal Tile DistrictModel(Tile[] map,Tile t){
            var code=map[address].district;
            // A full driveway would eat half a narrow frontage. Resolve the
            // preset once at quotation, never rewrite a saved or painted plan.
            if(streetLot&&compactDrive&&FrontMetres<=10&&!painted&&!code.Active&&
               !t.district.Active&&t.kind==Kind.Homes&&t.design<=1&&!t.parcel.Active&&
               (t.rules.AutoTerrace||!t.rules.Planned&&t.design==1)){
                if(!t.rules.Planned)t.rules=LotRules.Preset(1);
                t.rules.parking=0;
                t.shellSetback=2;
            }
            return Measure(Plan(!painted&&code.Active?DistrictPlan.Apply(t,code,address):t));
        }
    }

    public sealed partial class Mayor
    {
        bool districtBrush,eraseDistrict;
        DistrictPlan policy=new DistrictPlan{min=3,max=6,continuous=true};
        readonly HashSet<int> districtCells=new();
        readonly List<Tile> districtChanges=new();
        static readonly string[] characters={"Local","Parisian","Terrace","Riviera","Modern"};
        void DistrictSheet(float x,float y){
            x+=16;y+=54;
            Txt(R(x,y,440,24),"ARCHITECTURE",12,SecondaryInk,true);
            y+=26;
            for(int i=0;i<characters.Length;i++)
                if(PlannerButton(R(x+i*88,y,85,31),characters[i],policy.style==i)){policy.style=(byte)i;eraseDistrict=false;Preview();}
            y+=40;
            int Field(float left,string text,int value,int low,int high,int delta=1,string units=""){
                Txt(R(left,y,212,23),text,13,SecondaryInk,true);
                Fill(R(left,y+24,208,30),ChoiceBg,7);
                if(PlannerIcon(R(left+4,y+25,31,27),23,"Decrease"))value-=delta;
                if(PlannerIcon(R(left+173,y+25,31,27),22,"Increase"))value+=delta;
                value=Clamp(value,low,high);
                Txt(R(left+35,y+24,138,30),value+units,15,TypeInk,true,1);
                return value;
            }
            var prior=policy;
            policy.min=(byte)Field(x,"Minimum floors",policy.min,policy.shops>0?2:1,24);
            policy.max=(byte)Field(x+228,"Maximum floors",policy.max,policy.min,24);
            y+=61;
            policy.setback=(byte)Field(x,"Extra setback",policy.setback,0,5,1," m");
            policy.shops=(byte)Field(x+228,"Commercial floor share",policy.shops,0,75,5,"%");
            if(policy.shops>0){policy.min=(byte)Max(2,(int)policy.min);policy.max=(byte)Max(policy.min,policy.max);}
            y+=61;
            policy.bays=(byte)Field(x,"Minimum parking bays",policy.bays,policy.basement?1:0,12);
            if(PlannerButton(R(x+228,y+22,208,33),"Underground parking",policy.basement)){
                policy.basement=!policy.basement;
                if(policy.basement&&policy.bays==0)policy.bays=1;
            }
            y+=66;
            if(PlannerButton(R(x,y,208,32),"Continuous façades",policy.continuous))policy.continuous=!policy.continuous;
            if(PlannerButton(R(x+228,y,208,32),"Historic protection",policy.historic))policy.historic=!policy.historic;
            if(!prior.Equals(policy)){eraseDistrict=false;Preview();}
            y+=42;
            if(PlannerButton(R(x,y,440,27),policy.historic?"Protect selected lots":districtRetrofit?"Include existing developments":"Vacant land only",districtRetrofit||policy.historic)&&!policy.historic){districtRetrofit=!districtRetrofit;Preview();}
            Txt(R(x,y+26,445,23),"New housing uses whole floors for shops. Larger lots fit more bays.",12,SecondaryInk);
            Txt(R(x,y+49,440,25),problem??(brush.Count+" sites  ·  "+(eraseDistrict?"Remove rules":"Apply rules")),13,problem==null?PositiveInk:ErrorInk,true);
            if(PlannerButton(R(x,y+79,206,32),"Remove rules",eraseDistrict)){eraseDistrict=!eraseDistrict;Preview();}
            if(PlannerButton(R(x+226,y+79,210,32),"Back to zoning",true)){districtBrush=false;anchor=-1;Preview();}
        }
        void DistrictPreview(){
            districtCells.Clear();districtChanges.Clear();
            var book=ParcelBook.For(tiles);
            for(int i=0;i<tiles.Length;i++)if(tiles[i].district.Active)
                preview[i]=tiles[i].district.historic?new Color32(246,173,72,144):new Color32(70,131,240,122);
            if(hover<0)return;
            int a=anchor<0?hover:anchor;
            int x0=Min(a%N,hover%N),x1=Max(a%N,hover%N),z0=Min(a/N,hover/N),z1=Max(a/N,hover/N);
            if((x1-x0+1)*(z1-z0+1)>4096){problem="Select up to 4,096 cells per stroke";return;}
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                int cell=Index(x,z);
                if(book.At(cell,out var sites)){foreach(var p in sites)districtCells.Add(p.address);}
                else districtCells.Add(Footprint.Owner(tiles,cell));
            }
            foreach(int id in districtCells){
                var t=tiles[id];
                if(t.level>0&&!policy.historic&&!eraseDistrict&&!districtRetrofit)continue;
                if(t.mapped||Bay.Protected(id)||t.land!=Land.Plain||t.kind!=Kind.Empty&&!Zoned(t.kind)||
                   Architecture.RegionalHome(t,Bay.World)||RealRegion.Active&&RealRegion.Current.owners[id]>=0)continue;
                if(eraseDistrict&&!t.district.Active)continue;
                var rule=eraseDistrict?default:policy;
                if(t.district.historic&&!eraseDistrict)continue;
                if(t.parcel.Active&&book.sites.TryGetValue(id,out var p)){
                    if(p.painted||Bay.World==1)continue;
                    var generated=p.Plan(t).wings;
                    t.rules.SetHeight(ref generated,t.level);
                    if(!generated.Same(t.wings))continue;
                    if(rule.historic&&!eraseDistrict){
                        t.district.historic=true;
                        if(!t.district.Active){
                            t.district.min=t.rules.minFloors;t.district.max=t.rules.maxFloors;
                        }
                    }else if(!eraseDistrict){
                        var next=DistrictPlan.Apply(t,rule,id);
                        next.design=t.design;
                        if(next.design!=4)next.district.shops=0;
                        next=p.Plan(next);
                        next.rules.SetHeight(ref next.wings,t.level);
                        if(!CheckPolicy(p,next))return;
                        t=next;
                    }else t.district=default;
                    foreach(int cell in p.cells)preview[cell]=eraseDistrict?Rose:Mint;
                }else{
                    if(t.wings.Custom||t.kind!=Kind.Empty&&Bay.World==1)continue;
                    t.district=rule;
                }
                brush.Add(id);districtChanges.Add(t);preview[id]=eraseDistrict?Rose:Mint;
            }
        }
        // Old fixed-size tools still quote in cells. Survey those lots when
        // any address has a district rule so their preview, title and entrance
        // use the same local frame as freehand and curved development.
        void DistrictRows(){
            if(problem!=null||!Zoned((Kind)tool)||brush.Count==0||singleBend||FollowRoad&&frontParcels.Count>0||FreeLot||brushNext||Bay.World==1)return;
            bool single=SingleLot;
            if(!activeCode.Active&&(single?!tiles[previewLot.Address].district.Active:!brush.Exists(id=>tiles[id].district.Active)))return;
            var plan=Choice();
            int count=single?1:brush.Count;
            var shapes=new List<CurveParcel>(count);
            int amount=0,bays=0,area=0;
            for(int j=0;j<count;j++){
                int id=single?previewLot.Address:brush[j];
                var box=single?previewLot:subdivision.Count>0?subdivision[j]:
                    new Footprint(id%N-(plan.Width-1)/2,id/N-(plan.Depth-1)/2,plan.Width,plan.Depth);
                int road=HomeFronts.Street(tiles,id,box);
                if(road<0||Curves.Curved(tiles[road])){problem="Use a surveyed street frontage in this district";return;}
                var back=road/N<box.Z?Vector2Int.up:road/N>box.North?Vector2Int.down:
                    road%N<box.X?Vector2Int.right:Vector2Int.left;
                var side=new Vector2Int(back.y,-back.x);
                int w=(back.x==0?box.Width:box.Depth)*Size,d=(back.x==0?box.Depth:box.Width)*Size;
                var origin=new Vector2Int((box.X+box.Right)*8,(box.Z+box.North)*8)-side*(w/2)-back*(d/2);
                int offset=tiles[road].RoadWidth/2-8;
                origin+=back*offset;d-=offset;
                var p=CurveParcel.Rectangle(origin,side,back,w,d,road);
                if(p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)){problem="Move the lot closer to the street";return;}
                p.Assign(id);
                var t=p.DistrictModel(tiles,plan);
                CheckPolicy(p,t);
                amount+=Catalog.Price(t);area+=p.fit.area;
                bays+=ParkingRows.Count(t.wings.site,p.fit.Width,p.fit.Depth);
                shapes.Add(p);
            }
            StartStrip();brush.Clear();price=amount;frontBays=bays;frontArea=area;
            foreach(var p in shapes){brush.Add(p.address);frontParcels.Add(p);}
            FinishStrip(plan);
        }

        bool CheckPolicy(CurveParcel p,Tile t){
            var issue=PolicyIssue(p.address,p,t,p.street,p.fit.yaw);
            if(issue==null)return true;
            problem??=issue;return false;
        }
        static string PolicyIssue(int id,CurveParcel p,Tile t,int street,int yaw){
            var code=t.district;
            if(!code.Active)return null;
            if(code.historic)return "Historic protection";
            if(t.rules.minFloors<code.min||t.rules.maxFloors>code.max)return "Outside district floor limits";
            if(t.kind==Kind.Homes&&code.shops>0&&!Catalog.Mixed(t))return "Mixed use required";
            if(t.kind==Kind.Industry&&code.basement&&p?.Envelope(t)==null)
                return "Underground parking needs a survey";
            if(code.bays>0){
                var model=t;model.level=Max(1,t.level);
                var parking=new ParkingLot(id,model,street,yaw,p);
                if(parking.usable<code.bays)return $"{parking.usable} usable bays · {code.bays} required";
            }
            if(code.continuous&&t.kind!=Kind.Industry&&p?.Envelope(t)==null)
                return "No continuous façade fits";
            return null;
        }
        void PaintDistrict(){
            Preview();
            if(problem!=null||brush.Count==0){Notify(problem??"Choose vacant land or generated lots");return;}
            var edit=new Edit();
            for(int k=0;k<brush.Count;k++){
                int id=brush[k];edit.ids.Add(id);edit.before.Add(tiles[id]);tiles[id]=districtChanges[k];
            }
            Record(edit);ApplyEdit(edit);traffic.Refresh();Notify(eraseDistrict?"District rules removed":"District rules applied");
        }
    }
}
