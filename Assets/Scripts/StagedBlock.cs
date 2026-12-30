using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    // An unpurchased plan is never registered in the parcel book. Keep
    // optional details normally written into the city's sparse site tables.
    [Serializable] public sealed class DeferredTitle {
        public int id;
        public bool grid,painted;
        [SerializeField] internal CurveParcel shape;
        public Tile plan;
        public byte finish,facade;
        public Unity.Mathematics.uint4x4 planting,species;
    }
    public sealed partial class Mayor {
        int resumedFrom;
        DeferredTitle[] DeferredLots(){
            if(skipped.Count==0)return null;
            var list=new List<DeferredTitle>();
            foreach(var (p,box,t,at) in skipped){
                int id=p?.address??box.Address;
                list.Insert(Math.Min(at,list.Count),new DeferredTitle{
                    id=id,grid=p==null,shape=p,plan=t,finish=t.finish,facade=t.facade,
                    painted=drawnSites.Contains(id),planting=t.wings.site.planting,species=t.wings.site.species
                });
            }
            list.Sort((a,b)=>a.id.CompareTo(b.id));
            return list.ToArray();
        }
        bool HasStage(BlockSale row)=>row.deferred?.Length>0&&!Array.Exists(wallet.rows,b=>b.parentBlock==row.number);
        bool ResumeStage(BlockSale row){
            if(!HasStage(row))return false;
            var lots=new List<CurveParcel>();var boxes=new List<Footprint>();var plans=new List<Tile>();
            string error=null;
            foreach(var entry in row.deferred){
                int id=entry.id;
                if((uint)id>=Count||tiles[id].kind!=Kind.Empty){error="Address already occupied";break;}
                Tile t=entry.plan;t.finish=entry.finish;t.facade=entry.facade;
                t.wings.site.planting=entry.planting;t.wings.site.species=entry.species;
                if(entry.grid){
                    var box=Footprint.At(id,t);
                    error=CheckSite(box);boxes.Add(box);
                }else{
                    var p=Curves.Restore(entry.shape,tiles);
                    if(p==null){error="Frontage has changed";break;}
                    error=ParcelConflict(tiles,ParcelBook.For(tiles),p);
                    if(lots.Exists(q=>p.Overlaps(q)))error="Draft boundaries overlap";
                    t.parcel=p.fit;lots.Add(p);
                }
                if(error!=null)break;
                plans.Add(t);
            }
            if(error!=null){Notify("Draft kept  ·  "+error);return false;}
            PickTool((int)row.kind);
            gridReview=lots.Count==0;reviewFollow=followRoad=!gridReview;
            paintLots=reviewFill=false;rowLots=holdNextRow=true;
            rowBase=plans[0];rowBase.parcel=default;
            resetSites.Clear();resetSites.AddRange(lots);resetBoxes.Clear();resetBoxes.AddRange(boxes);
            initialGaps.Clear();bendGaps.Clear();rowStop=null;
            reviewingRow=true;streetStudy=finishesOpen=choosingForm=false;
            ResetRow();resumedFrom=row.number;
            for(int i=0;i<plans.Count;i++){
                reviewTiles[i]=plans[i];
                if(row.deferred[i].painted)drawnSites.Add(RowId(i));
            }
            blockTab=6;ReviewQuote();initialBill=rowBill;initialCapacity=reviewCapacity;return true;
        }
        void LowerStage(){
            var t=reviewTiles[rowIndex];
            if(t.rules.minFloors<=1||FixedTitle(rowIndex)){Notify("Keep painted, pinned and minimum floors");return;}
            RememberStreet();t.rules.minFloors--;
            FitFloors(ref t,t.rules.minFloors);reviewTiles[rowIndex]=t;ReviewQuote();
            if(rowError!=null){undoStreet();Notify("This shape needs its existing floors");}
        }
        void StageSheet(float x,float y){
            int count=reviewSites.Count;
            Txt(R(x,y,300,24),resumedFrom==0?"Build in stages":"Continuing block "+resumedFrom,17,TypeInk,true);
            Txt(R(x,y+30,300,24),$"{count} now   ·   {skipped.Count} saved for later",15,AccentInk,true);
            Txt(R(x,y+56,300,24),$"{reviewCapacity} places   ·   {afterCount} eligible after works",14,TypeInk);
            Txt(R(x,y+83,300,24),$"Due now   {Money(rowBill+(works.active?orderQuote.price:0))}",15,TypeInk,true);
            if(PlannerButton(R(x,y+116,48,33),"‹")){rowIndex=(rowIndex+count-1)%count;ReviewQuote();}
            if(PlannerButton(R(x+252,y+116,48,33),"›")){rowIndex=(rowIndex+1)%count;ReviewQuote();}
            Txt(R(x+48,y+116,204,33),$"Lot {rowIndex+1}   ·   {afterPermit[rowIndex]}",14,TypeInk,true,1);
            var t=reviewTiles[rowIndex];
            Txt(R(x,y+154,300,24),rowDetail,13,TypeInk);
            Txt(R(x,y+181,300,24),$"Minimum {t.rules.minFloors} floors   ·   {CitySim.OpeningSize(t)} places",14,TypeInk);
            if(PlannerButton(R(x,y+213,148,33),"Defer lot"))SkipLot();
            if(PlannerButton(R(x+153,y+213,147,33),"Lower minimum"))LowerStage();
            if(PlannerButton(R(x,y+251,148,33),"Restore last")&&skipped.Count>0)ReturnLot(skipped.Count-1);
            if(PlannerButton(R(x+153,y+251,147,33),"Undo")&&undoStreet!=null)undoStreet();
            if(PlannerButton(R(x,y+291,146,33),"Land"))blockTab=5;
            if(PlannerButton(R(x+153,y+291,147,33),streetStudy?(showFuture?"Painted plan":"All stages"):"First stage")){
                if(streetStudy&&!showFuture)showFuture=true;
                else{streetStudy=!streetStudy;showFuture=false;}
                ReviewQuote();
            }
            Txt(R(x,y+330,300,23),"Deferred lots stay unreserved until bought.",13,SecondaryInk);
        }
    }
}
