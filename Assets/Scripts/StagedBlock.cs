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
        int resumedFrom,conflictIndex;
        readonly List<string> stageConflicts=new();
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
        bool HasStage(BlockSale row)=>row.deferred?.Length>0&&!Array.Exists(wallet.rows,b=>b.parentBlock==row.number&&!b.replacement);
        bool ResumeStage(BlockSale row){
            if(!HasStage(row))return false;
            var lots=new List<CurveParcel>();var boxes=new List<Footprint>();var plans=new List<Tile>();var kept=new List<DeferredTitle>();
            stageConflicts.Clear();conflictIndex=0;
            foreach(var entry in row.deferred){
                int id=entry.id;
                if((uint)id>=Count||tiles[id].kind!=Kind.Empty){stageConflicts.Add((id>=0&&id<Count?Location(id):"Missing")+" · Occupied");continue;}
                Tile t=entry.plan;t.finish=entry.finish;t.facade=entry.facade;
                t.wings.site.planting=entry.planting;t.wings.site.species=entry.species;
                if(entry.grid){
                    var box=Footprint.At(id,t);
                    string issue=CheckSite(box);
                    if(issue!=null){stageConflicts.Add(Location(id)+" · "+issue);continue;}
                    boxes.Add(box);
                }else{
                    var p=Curves.Restore(entry.shape,tiles);
                    if(p==null){stageConflicts.Add(Location(id)+" · Frontage changed");continue;}
                    string issue=ParcelConflict(tiles,ParcelBook.For(tiles),p);
                    if(lots.Exists(q=>p.Overlaps(q)))issue="Draft boundaries overlap";
                    if(issue!=null){stageConflicts.Add(Location(id)+" · "+issue);continue;}
                    t.parcel=p.fit;lots.Add(p);
                }
                plans.Add(t);kept.Add(entry);
            }
            string blocked=stageConflicts.Count>0?stageConflicts[0]:null;
            if(plans.Count==0){Notify("Draft kept  ·  "+blocked);return false;}
            PickTool((int)plans[0].kind);
            gridReview=lots.Count==0;reviewFollow=followRoad=!gridReview;
            paintLots=reviewFill=false;rowLots=holdNextRow=true;
            rowBase=plans[0];rowBase.parcel=default;
            resetSites.Clear();resetSites.AddRange(lots);resetBoxes.Clear();resetBoxes.AddRange(boxes);
            initialGaps.Clear();bendGaps.Clear();rowStop=null;
            reviewingRow=true;streetStudy=finishesOpen=choosingForm=false;
            ResetRow();frontageEdit=null;resumedFrom=row.number;
            for(int i=0;i<plans.Count;i++){
                reviewTiles[i]=plans[i];
                if(kept[i].painted)drawnSites.Add(RowId(i));
            }
            blockTab=6;ReviewQuote();initialBill=rowBill;initialCapacity=reviewCapacity;
            if(blocked!=null)Notify(blocked+"  ·  Reviewing "+kept.Count+" available lots");
            return true;
        }
        void LowerStage(){
            var t=reviewTiles[rowIndex];
            if(t.rules.minFloors<=Math.Max(1,(int)t.district.min)||FixedTitle(rowIndex)){Notify("Keep painted, pinned and minimum floors");return;}
            RememberStreet();t.rules.minFloors--;
            FitFloors(ref t,t.rules.minFloors);reviewTiles[rowIndex]=t;ReviewQuote();
            if(rowError!=null){undoStreet();Notify("This shape needs its existing floors");}
        }
        void StageSheet(float x,float y){
            int count=reviewSites.Count;
            Txt(R(x,y,300,24),resumedFrom==0?"Build in stages":"Continuing block "+resumedFrom,17,TypeInk,true);
            var prior=RecentFrontage();
            int later=0;foreach(var d in skipped)later+=Catalog.Price(d.plan);
            int paid=resumedFrom>0?Summarize(resumedFrom).paid:frontageEdit?.price??0;
            int ready=0,review=0;
            for(int i=0;i<count;i++){
                if(QuotePermit(i)==Permit.Ready)ready++;
                if(QuotePermit(i)==Permit.Review)review++;
            }
            Txt(R(x,y+30,300,24),$"{ready} ready  ·  {review} under review  ·  {count-ready-review} blocked",14,AccentInk,true);
            Txt(R(x,y+56,300,24),$"{skipped.Count} deferred  {Money(later)}   ·   Paid {Money(paid)}",13,TypeInk);
            Txt(R(x,y+83,300,24),$"Walk {Money(crossing?.Price??0)}   ·   Works {Money(works.active?orderQuote.price:0)}",14,TypeInk,true);
            if(PlannerButton(R(x,y+116,48,33),"‹")){rowIndex=(rowIndex+count-1)%count;ReviewQuote();}
            if(PlannerButton(R(x+252,y+116,48,33),"›")){rowIndex=(rowIndex+1)%count;ReviewQuote();}
            Txt(R(x+48,y+116,204,33),$"{rowIndex+1}  {Names[(int)reviewTiles[rowIndex].kind]}  ·  {QuotePermit(rowIndex)}",14,TypeInk,true,1);
            var t=reviewTiles[rowIndex];
            Txt(R(x,y+154,300,24),rowDetail,13,TypeInk);
            Txt(R(x,y+181,300,24),$"{Catalog.AllowedTiers(t)} · {CitySim.OpeningSize(t)} need / {selectedRoom} open",14,TypeInk);
            if(PlannerButton(R(x,y+213,148,33),"Defer lot"))SkipLot();
            if(PlannerButton(R(x+153,y+213,147,33),QuotePermit(rowIndex)==Permit.Size?"Try smaller":"Lower minimum")){if(QuotePermit(rowIndex)==Permit.Size)blockTab=8;else LowerStage();}
            if(PlannerButton(R(x,y+251,148,33),"Stage options"))blockTab=8;
            if(PlannerButton(R(x+153,y+251,147,33),"Undo")&&undoStreet!=null)undoStreet();
            if(PlannerButton(R(x,y+291,146,33),"Compare uses"))blockTab=7;
            if(PlannerButton(R(x+153,y+291,147,33),streetStudy?(showFuture?"Painted plan":"Full build-out"):"First openings")){
                if(streetStudy&&!showFuture)showFuture=true;
                else{streetStudy=!streetStudy;showFuture=false;}
                ReviewQuote();
            }
            if(resumedFrom!=0&&stageConflicts.Count>0){
                if(PlannerButton(R(x,y+330,300,30),$"{conflictIndex+1}/{stageConflicts.Count} blocked · {stageConflicts[conflictIndex]}  ›"))
                    conflictIndex=(conflictIndex+1)%stageConflicts.Count;
            }else if(prior!=null){
                if(PlannerButton(R(x,y+330,300,30),frontageEdit==prior?"Detach paid frontage":"Link paid frontage   "+Money(prior.price)))frontageEdit=frontageEdit==prior?null:prior;
            }else Txt(R(x,y+330,300,23),"Deferred lots stay unreserved until bought.",13,SecondaryInk);
        }
    }
}
