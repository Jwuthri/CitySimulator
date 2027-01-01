using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        // Suspend the tools only. Titles, changes, common paths and undo stay
        // in the same draft lists. Nothing enters the parcel book here.
        System.Action<CurveParcel,Tile> returnBlockSite;
        WorkOrder hoverOrder;
        bool switchingBlockSite;
        string ServiceDecision(WorkOrder o){
            if(o.error!=null)return o.error;
            if((long)rowBill+o.price+PlannedPayment>wallet.Money)return "No funds";
            if(pAfter+o.p-orderQuote.p<0)return "Power gap";
            if(wAfter+o.w-orderQuote.w<0)return "Water gap";
            return o.unreachable.Count>0?"Truck access":o.wasteNeed>o.pickups?"Yard crew":"Ready";
        }
        string PlanStrip(Tile model,string message){
            if(returnBlockSite==null||pendingParcel==null||midnightPending)return message;
            if(Event.current.type==EventType.Repaint)StudyBlockSite(pendingParcel,model);
            var o=hoverOrder;
            if(o==null)return message;
            return $"{Money(rowBill+o.price)} · {Dollars(reviewUpkeep+o.monthly+o.crewCost)}/mo · {ServiceDecision(o)}";
        }
        void StartBlockSite(Kind initial=Kind.Waste){
            var camera=(goal,goalAngle,goalTilt,goalDistance);
            var mode=(tool,freeShape,brushNext,zoneAdvanced,rowLots,followRoad,paintLots);
            var palette=(rowPalette,rowForms,savedGround,copiedStyle,copiedPaint,dockBrush,queuedBrush);
            var stage=(paintingStage,streetStudy,showFuture,blockTab,rowIndex);
            paintingStage=stagePressed=false;
            returnBlockSite=(site,model)=>{
                returnBlockSite=null;hoverOrder=null;pendingParcel=null;
                PickTool(mode.tool);
                (tool,freeShape,brushNext,zoneAdvanced,rowLots,followRoad,paintLots)=mode;
                (rowPalette,rowForms,savedGround,copiedStyle,copiedPaint,dockBrush,queuedBrush)=palette;
                (paintingStage,streetStudy,showFuture,blockTab,rowIndex)=stage;
                (goal,goalAngle,goalTilt,goalDistance)=camera;
                reviewingRow=true;
                if(site==null){ReviewQuote();return;}
                heldServices[model.kind]=(site,model);
                works.active=true;
                works.pick=model.kind==Kind.Waste?6:model.kind==Kind.Power?3:4;
                PickWork(site.address,true);
                if(blockTab==9&&originalMix!=null)RefreshMix();
                Notify(rowError??"Service included · review the total before buying");
            };
            DrawBlockSite(initial);
        }
        void DrawBlockSite(Kind kind){
            hoverOrder=null;switchingBlockSite=true;
            try{
                PickTool((int)kind);
                freeShape=brushNext=true;
                if(heldServices.TryGetValue(kind,out var previous))copiedPaint=previous.model.wings;
                Preview();
            }finally{switchingBlockSite=false;}
        }
        void BlockSiteToolbar(){
            float x=DockX,y=DockY+99;
            JadePanel(R(x,y,DockWidth,125),16);
            for(int i=0;i<3;i++){
                var kind=i==0?Kind.Waste:i==1?Kind.Power:Kind.Water;
                if(PlannerButton(R(x+10+i*100,y+9,95,31),kind.ToString(),tool==(int)kind)){DrawBlockSite(kind);return;}
            }
            if(PlannerButton(R(x+317,y+9,194,31),"Cancel · return to street")){returnBlockSite(null,default);return;}
            Txt(R(x+12,y+46,495,25),problem??ShapeHint(),14,White,true);
            if(hoverOrder==null)Txt(R(x+12,y+78,355,35),"Draw an outline. Close it to paint the site.",13,Pearl);
            else{
                var o=hoverOrder;
                string issue=ServiceDecision(o);
                Txt(R(x+12,y+78,350,35),$"{Money(rowBill+o.price)} · {Dollars(reviewUpkeep+o.monthly+o.crewCost)}/mo · {issue}",13,Gold,true);
            }
            if(heldServices.TryGetValue((Kind)tool,out var held)&&PlannerButton(R(x+372,y+79,138,32),"Edit held site")){
                BeginPlan(held.plot);return;
            }
            if(hoverOrder!=null)DrawCollection(W,hoverOrder);
        }
        void StudyBlockSite(CurveParcel p,Tile t){
            if(returnBlockSite==null||!Linkable(t.kind)||midnightPending)return;
            var old=works;
            bool prior=heldServices.TryGetValue(t.kind,out var saved);
            try{
                works=old.Copy();works.active=true;
                works.custom.Add(t.kind);heldServices[t.kind]=(p,t);
                if(t.kind==Kind.Power){works.power=p.address;works.powerOnly=false;works.powerBudget=0;}
                else if(t.kind==Kind.Water){works.water=p.address;works.waterOnly=false;works.waterBudget=0;}
                else{works.waste=p.address;works.yardOnly=false;works.crew=0;}
                var o=SurveyWorks();
                QuoteWaste(o,o.p-orderQuote.p,o.w-orderQuote.w);
                hoverOrder=o;
            }finally{
                works=old;
                if(prior)heldServices[t.kind]=saved;else heldServices.Remove(t.kind);
            }
        }
    }
}
