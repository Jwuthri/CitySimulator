using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        bool reviewingRow,paintingRow,holdNextRow,reviewFollow,streetStudy;
        int rowIndex,rowBill;
        string rowDetail,rowStatus,rowError;
        Tile rowBase;
        readonly List<CurveParcel> reviewSites=new(),resetSites=new();
        readonly List<Tile> reviewTiles=new();
        readonly HashSet<int> drawnSites=new();
        void HoldRow(){
            reviewFollow=FollowRoad;rowBase=reviewFollow?FrontPlan():Choice();rowBase.level=0;
            resetSites.Clear();resetSites.AddRange(frontParcels);
            reviewingRow=true;streetStudy=false;anchor=-1;
            ResetRow();
        }
        void ResetRow(){
            rowIndex=0;drawnSites.Clear();reviewTiles.Clear();reviewSites.Clear();
            foreach(var p in resetSites){reviewSites.Add(p);reviewTiles.Add(p.DistrictModel(tiles,rowBase));}
            ReviewQuote();
        }
        void ReviewQuote(){
            surveyMarkets.Clear();rowError=null;rowBill=0;
            for(int i=0;i<reviewSites.Count;i++){
                var p=reviewSites[i];var t=reviewTiles[i];int id=p.address;
                string error=ParcelConflict(tiles,ParcelBook.For(tiles),p);
                if(tiles[id].kind!=Kind.Empty||tiles[p.street].kind!=Kind.Road)error="Site changed";
                var permit=sim.SurveyPermit(t,Footprint.At(id,t),out _,out _,out int available,surveyMarkets);
                int cost=Catalog.Price(t);rowBill+=cost;
                t.level=1;
                error??=PolicyIssue(id,p,t,p.street,p.fit.yaw);
                if(error!=null)rowError??=$"Lot {i+1} · {error}";
                if(i!=rowIndex)continue;
                var lot=new ParkingLot(id,t,p.street,p.fit.yaw,p);
                int area=p.Envelope(t) is BlockEnvelope shell?Mathf.RoundToInt(shell.area*t.wings.Tallest):t.wings.Area(t);
                rowDetail=$"{area} m²   ·   {lot.usable}/{lot.bays.Count} bays   ·   {Money(cost)}";
                rowStatus=$"{permit}   ·   {available} available   ·   "+(lot.fromStreet==null?"No walk":"Door linked");
            }
            if(rowBill>wallet.Money)rowError??="Insufficient funds";
            view.ShowPlan(default,reviewTiles[0],pinInk,parcels:reviewSites,models:reviewTiles,buildings:streetStudy);
        }
        bool MoveSeam(int metres){
            int i=rowIndex;if(i+1>=reviewSites.Count)return false;
            var a=reviewSites[i];var b=reviewSites[i+1];
            if(!a.RectangleShape||!b.RectangleShape||a.ring[1]!=b.ring[0]||a.ring[2]!=b.ring[3]||
                drawnSites.Contains(a.address)||drawnSites.Contains(b.address))return false;
            var delta=Vector2Int.RoundToInt(((Vector2)(a.ring[1]-a.ring[0])).normalized*(100*metres));
            CurveParcel Shift(CurveParcel old,int end){
                var p=new CurveParcel{free=true,streetLot=true,street=old.street,ring=(Vector2Int[])old.ring.Clone()};
                p.ring[end]+=delta;p.ring[3-end]+=delta;
                if((p.ring[1]-p.ring[0]).magnitude<1200||p.SurveyShape()!=null||!Curves.AttachShape(tiles,p)||
                   !p.cells.Contains(old.address)||ParcelConflict(tiles,ParcelBook.For(tiles),p)!=null)return null;
                foreach(int cell in p.cells)if(metro.Overhead(cell)||rail.Overhead(cell)||tiles[cell].metroStop)return null;
                foreach(var other in reviewSites)if(other!=a&&other!=b&&p.Overlaps(other))return null;
                p.Assign(old.address);return p;
            }
            var left=Shift(a,1);var right=Shift(b,0);
            if(left==null||right==null||left.Overlaps(right))return false;
            for(int j=i;j<=i+1;j++){
                var p=reviewSites[j]=j==i?left:right;
                var t=p.DistrictModel(tiles,rowBase);t.style=reviewTiles[j].style;reviewTiles[j]=t;
            }
            ReviewQuote();return true;
        }
        void PaintAddress(){paintingRow=true;BeginPlan(reviewSites[rowIndex]);}
        void StyleRow(bool all){
            for(int i=0;i<reviewSites.Count;i++){
                if(!all&&i!=rowIndex)continue;
                var t=reviewTiles[i];var style=t.style;
                style.wall=(byte)(1+(all?i%3:style.wall)%Lot.Masonry.Length);
                style.trim=(byte)(1+(all?1:style.trim)%Lot.Joinery.Length);
                style.ground=Facade.Piers;style.middle=Facade.Ribbon;style.top=Facade.Frames;
                style.roof=(all?i%2==0:style.roof!=RoofStyle.Garden)?RoofStyle.Garden:RoofStyle.Auto;
                t.style=style;
                reviewTiles[i]=t;
            }
            streetStudy=true;ReviewQuote();
        }
        void ApplyRow(){
            int expected=rowBill;ReviewQuote();
            if(rowError!=null||rowBill!=expected){Notify(rowError??"Review the new total");return;}
            var edit=new Edit{price=rowBill,added=reviewSites.ToArray()};
            for(int i=0;i<reviewSites.Count;i++){
                var p=reviewSites[i];int id=p.address;var before=tiles[id];var t=reviewTiles[i];
                edit.ids.Add(id);edit.before.Add(before);
                t.level=0;t.land=before.land;t.metroMask=before.metroMask;tiles[id]=t;
                ParcelBook.For(tiles).Add(tiles,p);
            }
            reviewingRow=false;wallet.Money-=rowBill;Record(edit);ApplyEdit(edit);PlayBuild();PickTool(0);
        }
        void RowSheet(){
            float x=W-350,y=98;
            int n=reviewSites.Count;
            for(int i=0;i<n;i++){
                var pos=Project(reviewSites[i].fit.Center);
                if(pos.x<x-20&&pos.y>92&&pos.y<H-95&&PlannerButton(R(pos.x-16,pos.y-16,32,32),(i+1).ToString(),rowIndex==i)){
                    rowIndex=i;ReviewQuote();
                }
            }
            PlannerSheet(R(x,y,328,435));x+=14;y+=12;
            Txt(R(x,y,198,32),$"Property  {rowIndex+1} / {n}",18,TypeInk,true);
            int step=PlannerButton(R(x+210,y,40,32),"‹")?-1:PlannerButton(R(x+258,y,40,32),"›")?1:0;
            if(step!=0){rowIndex=(rowIndex+n+step)%n;ReviewQuote();}
            Txt(R(x,y+40,300,24),rowDetail,14,TypeInk);
            Txt(R(x,y+65,300,24),rowStatus,13,SecondaryInk);
            bool Pair(int side,int line,string label,bool active=false)=>PlannerButton(R(x+side*152,y+line,146,32),label,active);
            int move=Pair(0,98,"Seam −1 m")?-1:Pair(1,98,"Seam +1 m")?1:0;
            if(move!=0&&!MoveSeam(move))Notify("Select two adjoining unpainted rectangles");
            if(Pair(0,138,"Paint site")){PaintAddress();return;}
            if(Pair(1,138,"Skip")&&n>1){
                reviewSites.RemoveAt(rowIndex);reviewTiles.RemoveAt(rowIndex);rowIndex%=n-1;ReviewQuote();
            }
            if(Pair(0,188,"Street palette"))StyleRow(true);
            if(Pair(1,188,"Vary this lot"))StyleRow(false);
            if(Pair(0,228,"Street view",streetStudy)){streetStudy=!streetStudy;ReviewQuote();}
            if(Pair(1,228,"Reset row"))ResetRow();
            var t=reviewTiles[rowIndex];
            Txt(R(x,y+268,300,23),$"Wall {t.style.wall}   ·   Trim {t.style.trim}   ·   Roof {t.style.roof}",13,SecondaryInk);
            Txt(R(x,y+291,300,23),reviewSites[rowIndex].Envelope(t)!=null?"Shaped façade · automatic bands":$"{t.style.ground} / {t.style.middle} / {t.style.top}",13,SecondaryInk);
            Txt(R(x,y+327,300,26),rowError??$"{reviewSites.Count} titles    ·    {Money(rowBill)}",14,rowError==null?AccentInk:ErrorInk,true);
            if(Pair(0,368,"Cancel"))PickTool(0);
            else if(Pair(1,368,"Buy row",rowError==null))ApplyRow();
        }
    }
}
