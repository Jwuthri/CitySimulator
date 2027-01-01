using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        bool paintingStage,stagePressed,includeStroke;
        readonly HashSet<int> stageStroke=new();
        Vector2 lastStagePoint;
        StageEstimate strokeEstimate;
        void BeginStageBrush(){
            ClearParcelTool();paintingStage=true;streetStudy=showFuture=stagePressed=false;
            stageStroke.Clear();ReviewQuote();
        }
        // Move titles between the two draft lists, then run the allocation once.
        // Never move a pinned title or bring back land occupied by a later edit.
        void PaintSelection(bool include){
            if(stageStroke.Count==0)return;
            if(!include){
                int remaining=0;
                for(int i=0;i<reviewSites.Count;i++)
                    if(!stageStroke.Contains(RowId(i))||pinnedLots.Contains(RowId(i)))remaining++;
                if(remaining==0){stageStroke.Clear();Notify("Keep at least one lot");return;}
            }
            RememberStreet();
            MoveTitles(include);
            ReviewQuote();
        }
        void MoveTitles(bool include){
            int focus=RowId(rowIndex);
            if(include){
                for(int i=skipped.Count-1;i>=0;i--){
                    var hole=skipped[i];var site=hole.site;
                    if(!stageStroke.Contains(site?.address??hole.box.Address))continue;
                    if(site!=null&&reviewSites.Exists(p=>p.address==site.address||p.Overlaps(site))){
                        Notify("Restore the original boundary first");continue;
                    }
                    RestoreTitle(i);
                }
            }else for(int i=reviewSites.Count-1;i>=0;i--){
                int id=RowId(i);
                if(!stageStroke.Contains(id)||pinnedLots.Contains(id))continue;
                rowIndex=i;DeferTitle();
            }
            for(int i=0;i<reviewSites.Count;i++)if(RowId(i)==focus)rowIndex=i;
            stageStroke.Clear();
        }
        // Use exactly the directed skim used in ZoneEconomyJob. A planned
        // connection must be built before it contributes real workers.
        void ReachKey(){
            if(Event.current.type!=EventType.Repaint||midnightPending||reviewTiles.Count==0)return;
            float y=BendVisible?BendBounds.yMax+6:82;
            var key=R(18,y,175,30);
            bool visible=key.Contains(mouseUI);
            Fill(key,visible?Mint:Ink,10);
            Txt(key,"Hover · local market",13,visible?Ink:White,true,1);
            if(!visible)return;
            int id=RowId(rowIndex);
            var t=reviewTiles[rowIndex];
            int group=DraftGroup(t,id),z=sim.ZoneNear(id,group);
            if(z<0){Txt(R(200,y,250,30),"No local market on this network",14,White,true);return;}
            bool home=t.kind==Kind.Homes;
            var origin=Project(reviewSites[rowIndex]?.fit.Center??reviewBoxes[rowIndex].Center);
            var e=sim.BidMarket(id,group);
            for(int k=0;k<sim.ZoneCount;k++){
                var other=sim.ZoneAt(k);
                var market=sim.EconomyAt(k);
                if(other.Group!=group||(home?market.Posts:market.Residents)==0)continue;
                int weight=ZoneEconomy.Reach(home?sim.ZoneMinutes(z,k):sim.ZoneMinutes(k,z));
                if(weight==0)continue;
                var at=Project(Pos(other.Anchor%N,other.Anchor/N));
                if(at.x<10||at.x>W-10||at.y<72||at.y>H-76)continue;
                DesignLine(origin,at,1+weight/96f,Mint);
                float r=4+weight/40f;Fill(R(at.x-r,at.y-r,2*r,2*r),Gold,r);
            }
            int need=CitySim.OpeningSize(t);
            string reach=home?$"{e.ReachJobs-e.ReachOpenings} filled  ·  {e.ReachOpenings-e.ReachComing} vacant  ·  {e.ReachComing} planned":
                $"{e.ReachSeekers} job seekers  ·  {need} proposed posts";
            string factor=home?$"Expected occupancy {e.Let(bidDemand)}% at {bidDemand}% demand":
                t.kind==Kind.Shops?$"{e.ReachOrders} customers  ·  {e.ReachShops} competing posts":
                $"Workforce supports {e.Useful(t.kind,need)}% of posts";
            var card=R(18,y+34,336,116);
            Fill(card,Ink,10);
            Txt(R(29,y+39,316,24),home?"Jobs in reach · weighted by travel time":"Local market · weighted by travel time",13,White,true);
            Txt(R(29,y+65,316,23),reach,14,Mint,true);
            Txt(R(29,y+90,316,23),factor,13,White);
            Txt(R(29,y+115,316,28),"Bid now · "+Short(permitList[rowIndex])+(IncludesWorks?"   With works · "+Short(QuotePermit(rowIndex)):""),13,Gold,true);
        }
        WorkOrder strokeOrder;
        void CompareDraft(){
            paintingStage=false;zoneAdvanced=true;foldBlock=false;BeginMix();blockTab=13;showYield=false;
        }
        bool DecisionStrip(float x,float y,StageEstimate cost,StreetYield income,WorkOrder order,bool stroke=false){
            int id=income.blocked;
            bool crew=order!=null&&order.wasteNeed>order.pickups;
            bool error=!stroke&&rowError!=null;
            if(error&&rowProblem>=0)id=RowId(rowProblem);
            else if(id<0&&crew)foreach(var m in order.marks)if(m.Value<0){id=m.Key;break;}
            string label=error?rowProblem>=0?$"Lot {rowProblem+1} · review":rowError=="Insufficient funds"?"No funds":"Check works":
                income.blocked>=0?Short(income.reason):crew?order.unreachable.Count>0?"Truck access":"Yard crew":"Clear";
            int monthly=cost.monthly+(order?.crewCost??0);
            Txt(R(x,y,189,30),$"{Money(cost.capital)} · {Dollars(monthly)}/mo",14,White,true,1);
            if(id>=0&&(!paintingStage||income.blocked<0)&&Event.current.type==EventType.Repaint){
                int i=0;while(i<reviewSites.Count&&RowId(i)!=id)i++;
                var center=i==reviewSites.Count?Pos(id%N,id/N):reviewSites[i]?.fit.Center??reviewBoxes[i].Center;
                var point=Project(center);
                var flag=R(point.x-48,point.y-51,96,23);
                if(point.y>136&&point.y<H-82&&!DockBounds.Overlaps(flag)){
                    DesignLine(point,point+Vector2.up*-28,2,Gold);
                    Fill(flag,Ink,6);Txt(flag,label,12,Gold,true,1);
                }
            }
            if(!PlannerButton(R(x+191,y,127,30),label+" ›")||stroke)return false;
            for(int i=0;i<reviewSites.Count;i++)if(RowId(i)==id){rowIndex=i;break;}
            paintingStage=false;OpenStage();
            if(error)blockTab=rowProblem>=0?0:rowError=="Insufficient funds"?13:
                rowError!=null&&rowError.Contains("gap on day")?14:4;
            else if(income.blocked>=0)blockTab=income.reason switch{
                Permit.Size=>8,Permit.Power or Permit.Water or Permit.Both or Permit.Road=>4,_=>11};
            else if(crew)blockTab=15;
            if(blockTab==14)MeasureUtilities();
            if(blockTab==13)CompareDraft();
            return true;
        }
        void StageBrush(){
            if(midnightPending)return;
            var e=Event.current;
            float x=DockX,y=DockY+98;
            var bar=R(x,y-28,DockWidth,155);
            bool dragging=stagePressed&&stageStroke.Count>0&&!strokeEstimate.unavailable;
            var income=dragging?strokeEstimate.revenue:SelectionYield;
            bool map=!bar.Contains(mouseUI)&&mouseUI.y>78&&mouseUI.y<H-76;
            if(stagePressed&&e.type==EventType.MouseUp){
                stagePressed=false;PaintSelection(includeStroke);e.Use();return;
            }
            if(map&&e.button==0&&(e.type==EventType.MouseDown||stagePressed&&e.type==EventType.MouseDrag)){
                bool start=e.type==EventType.MouseDown;
                if(start){stageStroke.Clear();lastStagePoint=mouseUI;stagePressed=false;}
                int count=stageStroke.Count;
                int steps=Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(lastStagePoint,mouseUI)/4),1,128);
                for(int j=1;j<=steps;j++){
                    var pt=Vector2.Lerp(lastStagePoint,mouseUI,j/(float)steps);
                    var mouse=new Vector3(pt.x*scale,Screen.height-pt.y*scale,0);
                    var point=Ground(mouse);int cell=gridReview?Under(mouse,false):-1;
                    void Hit(int id,bool add){
                        if(!stagePressed){includeStroke=add;stagePressed=true;}
                        if(add==includeStroke&&!pinnedLots.Contains(id))stageStroke.Add(id);
                    }
                    for(int i=0;i<reviewSites.Count;i++)
                        if(gridReview?reviewBoxes[i].Contains(cell):InsideTitle(reviewSites[i],point)){Hit(RowId(i),false);break;}
                    foreach(var h in skipped)
                        if(gridReview?h.box.Contains(cell):InsideTitle(h.site,point)){Hit(h.site?.address??h.box.Address,true);break;}
                }
                if(stageStroke.Count!=count)strokeEstimate=CompareSelection(true);
                lastStagePoint=mouseUI;e.Use();return;
            }
            if(e.type==EventType.Repaint){
                DrawCollection(W,dragging?strokeOrder:orderQuote);
                void Mark(int id,Vector3 center,bool active){
                    var pt=Project(center);
                    if(pt.y<82||pt.y>H-86||bar.Contains(pt))return;
                    bool on=stageStroke.Contains(id)?includeStroke:active;
                    var rect=R(pt.x-12,pt.y-12,24,24);
                    if(on&&income.blocked==id){
                        var marker=R(pt.x-42,pt.y-40,84,23);
                        Fill(marker,Ink,6);Txt(marker,Short(income.reason),12,Rose,true,1);
                    }
                    Fill(rect,on?Mint:Ink,12);
                    Txt(rect,pinnedLots.Contains(id)?"P":on?"✓":"+",14,on?Ink:Gold,true,1);
                }
                for(int i=0;i<reviewSites.Count;i++)Mark(RowId(i),reviewSites[i]?.fit.Center??reviewBoxes[i].Center,true);
                foreach(var h in skipped)Mark(h.site?.address??h.box.Address,h.site?.fit.Center??h.box.Center,false);
            }
            JadePanel(bar,16);
            var cost=dragging?strokeEstimate:EstimateStage(0);
            int quantity=reviewSites.Count+(dragging?(includeStroke?1:-1)*stageStroke.Count:0);
            if(DecisionStrip(x+10,y-24,cost,income,dragging?strokeOrder:orderQuote,dragging))return;
            Txt(R(x+12,y+10,495,32),$"{quantity} lots   ·   Drag ✓ to defer or + to include. P keeps a pin.",13,JadeLight);
            if(PlannerButton(R(x+10,y+56,125,30),"Ready only")){
                for(int i=0;i<reviewSites.Count;i++)if(QuotePermit(i)!=Permit.Ready)stageStroke.Add(RowId(i));
                PaintSelection(false);return;
            }
            if(PlannerButton(R(x+141,y+56,98,30),"Undo")&&undoStreet!=null){undoStreet();return;}
            if(PlannerButton(R(x+245,y+56,104,30),"Back")){paintingStage=false;return;}
            if(PlannerButton(R(x+355,y+56,156,30),"Buy selection",rowError==null)&&rowError==null){
                if(ZoneCompact)BuyBatch();else ApplyRow();
                return;
            }
            if(PlannerButton(R(x+10,y+91,150,28),"Draw service")){StartBlockSite();return;}
            if(works.active&&PlannerButton(R(x+169,y+91,157,28),"Remove works")){ClearWorks();return;}
            if(!works.active)Txt(R(x+169,y+92,157,24),"Land stays available",13,JadeLight);
            if(PlannerButton(R(x+333,y+91,178,28),"Compare plans")){
                CompareDraft();
            }
        }
    }
}
