using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        struct RowPad{
            internal int id,street;
            internal string reason;
            internal TerraceSection cut;
            internal bool plant;
        }
        readonly List<RowPad> pads=new();
        readonly List<int> rowSpine=new();
        int padSide=1,padLimit=4,padGap=-1,padCost,padVolume,padCount;
        Kind padUse=Kind.Homes;
        bool plantBank;
        void SurveyPads(){
            pads.Clear();rowSpine.Clear();padCount=padCost=padVolume=0;
            if(!StreetTools||tiles[selected].mapped||Bay.Protected(selected))return;
            if(!Curves.Section(tiles,selected,rowSpine)){
                int links=Streets.Links(tiles,selected%N,selected/N);
                if(links!=5&&links!=10)return;
                int step=links==5?N:1;
                for(int k=-3;k<=4;k++){
                    int at=selected+k*step;
                    if((uint)at>=Count||Journey.Blocks(selected,at,N)!=Abs(k)||tiles[at].kind!=Kind.Road||Curves.Curved(tiles[at]))continue;
                    rowSpine.Add(at);
                }
            }
            if(rowSpine.Count<2)return;
            if(rowSpine[0]>rowSpine[^1])rowSpine.Reverse();
            var plan=new Tile{kind=padUse};
            // Every accepted pad draws from the same remaining network budget.
            var future=plan;future.level=1;
            int begin=Clamp(rowSpine.IndexOf(selected)-3,0,Max(0,rowSpine.Count-8));
            for(int i=begin;i<Min(begin+8,rowSpine.Count);i++){
                int road=rowSpine[i];
                var delta=Curves.Center(tiles,rowSpine[Min(rowSpine.Count-1,i+1)])-Curves.Center(tiles,rowSpine[Max(0,i-1)]);
                int step=Abs(delta.z)>Abs(delta.x)?(delta.z>0?1:-1):(delta.x>0?-N:N);
                int at=road+padSide*step;
                if((uint)at>=Count||Journey.Blocks(road,at,N)!=1||pads.Exists(v=>v.id==at))continue;
                var p=new RowPad{id=at,street=road};
                var t=tiles[at];
                if(t.kind!=Kind.Empty||t.mapped||t.district.historic||t.district.Active||Bay.Protected(at)||t.publicPath||
                   t.metroMask!=0||t.metroStop||metro.Overhead(at)||rail.Overhead(at)||view.fair.Has(at)||!earth.Open(at))p.reason="Keep";
                else if(pads.Count==padGap)p.reason="Gap";
                else if(sim.TerraceFront(at)!=road)p.reason="Access";
                else if(!earth.grades.ContainsKey(at))p.reason="Level";
                else p.reason=Terrace(new Footprint(at%N,at/N,1,1),plan,out p.cut,true);
                if(p.reason==null&&padCount<padLimit){
                    var supply=new UtilityRoom(sim,sim.SiteGroup(new Footprint(road%N,road/N,1,1)));
                    if(supply.powerLeft<(padCount+1)*Catalog.PowerLoad(future))p.reason="Power";
                    else if(supply.waterLeft<(padCount+1)*Catalog.WaterLoad(future))p.reason="Water";
                }
                if(p.reason==null){
                    if(padCount<padLimit){
                        padCount++;padCost+=Catalog.Price(plan)+p.cut.cost;padVolume+=p.cut.volume;
                    }else p.reason="Later";
                }else if(plantBank&&p.reason!="Keep"&&t.groundPlants==0&&earth.Water(at)==0&&earth.PoolAt(at).flow==0){
                    p.plant=true;padCost+=24;
                }
                pads.Add(p);
            }
        }
        void PurchasePads(int expected){
            SurveyPads();
            if(padCost!=expected||padCost<=0||wallet.Money<padCost){Notify("Review site availability and cost");return;}
            var edit=new Edit{price=padCost};
            var grades=new List<Grade>();
            foreach(var p in pads){
                if(p.reason!=null&&!p.plant)continue;
                int id=p.id;
                edit.ids.Add(id);edit.before.Add(tiles[id]);
                if(p.plant){tiles[id].groundPlants=0x00282800;continue;}
                var grade=earth.GradeAt(id);grades.Add(grade);grade.shift=0;earth.Set(grade);
                new Footprint(id%N,id/N,1,1).Place(tiles,id,new Tile{kind=padUse,benchCut=(short)RoundToInt(p.cut.height*100)});
            }
            edit.oldGrades=grades.ToArray();view.Regrade(edit.ids);TrackBlock(edit);
            wallet.Money-=edit.price;Record(edit);ApplyEdit(edit);PlayBuild();
            Notify(padCount+" terraces   ·   $"+padCost+" paid");padGap=-1;
        }
        partial void TerraceSheet(float x,float y){
            SurveyPads();
            Txt(R(x,y,391,36),"Stepped row   /   Survey",19,White,true);
            if(LotTab(R(x,y+47,138,33),"Other side",false)){padSide=-padSide;padGap=-1;return;}
            if(LotTab(R(x+143,y+47,138,33),padUse==Kind.Homes?"Homes":"Shops",true)){padUse=padUse==Kind.Homes?Kind.Shops:Kind.Homes;return;}
            if(LotTab(R(x+286,y+47,146,33),plantBank?"Plant banks":"Keep banks",plantBank)){plantBank=!plantBank;return;}
            if(pads.Count==0){Txt(R(x,y+110,433,35),"Choose a straight section or a surveyed bend.",15,Gold);return;}
            float step=432f/pads.Count;
            for(int i=0;i<pads.Count;i++){
                var p=pads[i];float l=x+step*i;
                var zone=R(l,y+92,step-4,92);
                Fill(zone,p.reason==null?Selected:Soft,5);
                float dy=Clamp(earth.GradeAt(p.id).shift,-2,2)*12;
                Fill(R(l+4,y+123-dy,step-12,4),p.reason==null||p.plant?Mint:Gold,2);
                Txt(R(l,y+150,step-4,27),p.plant?"Bank":p.reason is {Length:>7}?"Blocked":p.reason??$"{p.cut.height:+0.0;-0.0;0}",12,Pearl,true,1);
                if(Action(zone,Location(p.id)+"   ·   "+(p.reason??("$"+p.cut.cost+" earthworks")))){padGap=padGap==i?-1:i;return;}

            }
            Txt(R(x,y+192,432,28),"Tap a plot to leave a gap. Occupied titles stay in place.",13,Muted);
            if(Button(R(x,y+226,49,34),"−")){padLimit=Max(1,padLimit-1);return;}
            if(Button(R(x+382,y+226,50,34),"+")){padLimit=Min(8,padLimit+1);return;}
            Txt(R(x+55,y+226,320,33),"Buy up to "+padLimit+" plots",16,White,true,1);
            Txt(R(x,y+269,433,25),padCount==0?"Sculpt adjacent plots within ±2 m of the street.":$"{padCount} terraces   ·   {padVolume} m³   ·   Level door access",14,Pearl);
            Txt(R(x,y+296,434,24),"Dry frontages only   ·   Shrubs $24 per bank",13,Muted);
            if(padCost>0&&PrimaryButton(R(x,y+330,433,35),"Purchase stage    $"+padCost))PurchasePads(padCost);
        }
    }
}
