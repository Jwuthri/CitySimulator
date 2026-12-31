using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A second stroke is surveyed against the current proposal. Its sites
        // stay outside the city and the parcel book until the single purchase.
        bool addingLots,zoneAdvanced,batchAll;
        bool ZoneCompact=>Zoned((Kind)tool)&&!zoneAdvanced&&!districtBrush&&!showCodes&&!brushNext&&
            panel==Panel.None&&(!reviewingRow||resumedFrom==0);
        bool HasBatch=>addingLots||reviewingRow;
        readonly List<CurveParcel> batchSites=new();
        readonly List<Tile> batchModels=new();
        bool ReservedAddress(int id)=>addingLots&&(reviewSites.Exists(p=>p.address==id)||skipped.Exists(s=>s.site?.address==id));
        bool ReservedGround(CurveParcel p)=>reviewSites.Exists(p.Overlaps)||skipped.Exists(s=>s.site!=null&&p.Overlaps(s.site));
        bool HasStroke=>(singleBend||FollowRoad||FreeLot)&&frontParcels.Count>0&&brush.Count>0&&!studyingFront;
        bool CanExtend=>!gridReview&&crossing==null&&!works.active&&!paired&&resumedFrom==0;

        void NextStroke(){
            if(!reviewingRow||!CanExtend)return;
            ClearParcelTool();
            addingLots=true;reviewingRow=false;anchor=hover=-1;
            frontCursor=frontPress=null;frontParcels.Clear();Preview();
        }
        void PreviewBatch(){
            batchSites.Clear();batchModels.Clear();
            batchSites.AddRange(reviewSites);batchModels.AddRange(reviewTiles);
            if(HasStroke){
                var plan=FollowRoad?FrontPlan():Choice();plan.level=0;
                foreach(var site in frontParcels){
                    batchSites.Add(site);batchModels.Add(site.DistrictModel(tiles,plan));
                }
            }else if(FreeLot&&corners.Count>0){
                view.ShowPlan(default,reviewTiles[0],pinInk,parcels:batchSites,models:batchModels,study:outline);
                return;
            }else if(studyingFront)return;
            else if(brush.Count>0)problem="Choose a street edge";
            view.ShowPlan(default,reviewTiles[0],pinInk,parcels:batchSites,models:batchModels,buildings:streetStudy);
        }
        void ResumeBatch(){
            addingLots=false;reviewingRow=true;anchor=hover=-1;corners.Clear();
            frontPress=frontCursor=null;ReviewQuote();
        }
        void AppendStroke(){
            if(!HasStroke){Notify(problem??"Choose a street edge");ResumeBatch();return;}
            if(reviewSites.Count+frontParcels.Count>128){Notify("128 lots per purchase");ResumeBatch();return;}
            foreach(var p in frontParcels)if(ReservedAddress(p.address)||ReservedGround(p)){
                Notify("That space is already in the plan");ResumeBatch();return;
            }
            RememberStreet();
            var plan=FollowRoad?FrontPlan():Choice();plan.level=0;
            rowIndex=reviewSites.Count;
            foreach(var p in frontParcels){reviewSites.Add(p);reviewTiles.Add(p.DistrictModel(tiles,plan));}
            heldGaps.AddRange(stripGaps);heldBends.AddRange(bendGaps);
            ResumeBatch();
            if(queuedBrush>=0)BeginBrush(queuedBrush);
        }
        void BuyBatch(){
            if(addingLots)ResumeBatch();
            if(!reviewingRow)return;
            int kind=tool;var style=copiedStyle;bool manual=FreeLot;
            ApplyRow();
            if(reviewingRow)return;
            PickTool(kind);freeShape=manual;copiedStyle=style;Preview();
        }
        void UndoBatch(){
            if(addingLots)ResumeBatch();
            if(undoStreet!=null){undoStreet();return;}
            // Removing the first stroke leaves the active brush ready to draw.
            reviewingRow=false;anchor=hover=-1;corners.Clear();Preview();
        }
        void ZoneMode(int mode){
            if(reviewingRow&&!CanExtend)return;
            corners.Clear();anchor=hover=-1;frontCursor=frontPress=null;snappedNode=null;dotPress=brushNext=false;
            if(!lotSettings[tool].Planned)lotSettings[tool]=LotRules.Preset(1);
            rowLots=followRoad=mode==0;paintLots=mode==2;freeShape=mode==3;
            if(reviewingRow)NextStroke();else Preview();
        }
        void SelectZone(int id){
            if(reviewingRow&&!CanExtend)return;
            if(reviewingRow)NextStroke();
            if(!lotSettings[id].Planned)lotSettings[id]=LotRules.Preset(1);
            tool=lastTool[ZoneMenu]=id;copiedStyle=default;activeCode=default;rowPalette=null;rowForms=null;
            corners.Clear();anchor=hover=-1;Preview();
        }

        static bool InsideTitle(CurveParcel site,Vector3 point){
            bool inside=false;
            for(int a=0,b=site.ring.Length-1;a<site.ring.Length;b=a++){
                var u=site.Point(a);var v=site.Point(b);
                if((u.z>point.z)!=(v.z>point.z)&&point.x<(v.x-u.x)*(point.z-u.z)/(v.z-u.z)+u.x)inside=!inside;
            }
            return inside;
        }
        void BatchMap(){
            var e=Event.current;
            badgePoints.Clear();
            if(ParcelToolbar())return;
            if(zoneSlider==0)ParcelPointer(W);
            if(parcelDrag!=null&&e.type==EventType.Used)batchAll=false;
            if(e.type==EventType.MouseDown&&e.button==0&&GripArea(W,mouseUI)&&!OverHud(Input.mousePosition)){
                var mouse=new Vector3(mouseUI.x*scale,Screen.height-mouseUI.y*scale,0);
                var point=Ground(mouse);
                int id=Under(mouse,false);
                for(int i=0;i<reviewSites.Count;i++){
                    if(gridReview?!reviewBoxes[i].Contains(id):!InsideTitle(reviewSites[i],point))continue;
                    rowIndex=i;batchAll=false;ReviewQuote();e.Use();return;
                }
                if(CanExtend&&id>=0){
                    var start=SurveyPointer(mouseUI,point,true);
                    NextStroke();
                    anchor=hover=id;clickPosition=mouse;dragged=false;lastHover=-2;
                    frontPress=frontCursor=start;Preview();
                    e.Use();return;
                }
            }
            if(e.type!=EventType.Repaint)return;
            if(reviewingRow&&!streetStudy){
                var p=reviewSites[rowIndex];var t=reviewTiles[rowIndex];t.level=1;
                int id=RowId(rowIndex),road=p?.street??sim.SiteFront(Footprint.At(id,t));
                if(road>=0){
                    var lot=SurveyAccessForRow(id,t,road,p?.fit.yaw??view.LotFacing(id,t),p);
                    var path=lot.fromStreet?.points;
                    if(path!=null)for(int i=1;i<path.Count;i++)if(GripArea(W,Project(path[i])))DesignLine(Project(path[i-1]),Project(path[i]),3,Mint);
                    var door=Project(lot.entrance);
                    if(GripArea(W,door))Fill(R(door.x-5,door.y-5,10,10),path==null?Rose:Gold,5);
                    var q=Quaternion.Euler(0,lot.yaw,0);
                    foreach(var bay in lot.bays){
                        var b=Project(lot.center+q*new Vector3(bay.local.x,.2f,bay.local.y));
                        if(GripArea(W,b))Fill(R(b.x-2,b.y-2,4,4),bay.Accessible?Mint:Rose,2);
                    }
                }
            }
            ParcelGrips(W);
        }

        // Regenerate footprints from the lot's own survey and retain its use,
        // finishes and district. Reject the entire change if a plan won't fit.
        void BatchRules(LotRules rule,int wall=-1){
            if(!reviewingRow){
                if(wall>=0)copiedStyle.wall=(byte)wall;else lotSettings[tool]=rule;
                Preview();return;
            }
            var plans=reviewTiles.ToArray();
            for(int i=0;i<plans.Length;i++){
                if(!batchAll&&i!=rowIndex)continue;
                var t=plans[i];var p=reviewSites[i];
                if(FixedTitle(i)){Notify($"Lot {i+1} is locked");return;}
                if(wall>=0){
                    var style=t.style;style.wall=(byte)wall;t.style=style;
                }else{
                    rule.bands=t.rules.bands;t.rules=rule;
                    if(p!=null){t.parcel=default;t=p.Measure(p.Plan(t));}
                    else t.wings=rule.Layout(rule.minFloors,t.design);
                    string issue=UseIssue(RowId(i),t,p);
                    if(issue!=null){Notify($"Lot {i+1} · {issue}");return;}
                }
                plans[i]=t;
            }
            if(!zoneSliding)RememberStreet();
            reviewTiles.Clear();reviewTiles.AddRange(plans);ReviewQuote();
        }
    }
}
