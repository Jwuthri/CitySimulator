using UnityEngine;
using static Haven.Grid;
namespace Haven {
    public sealed partial class Mayor {
        // Suspend the tools only. Titles, changes, common paths and undo stay
        // in the same draft lists. Nothing enters the parcel book here.
        System.Action<CurveParcel,Tile> returnBlockSite;
        WorkOrder hoverOrder;
        bool switchingBlockSite;
        void StartBlockSite(Kind initial=Kind.Waste){
            var camera=(goal,goalAngle,goalTilt,goalDistance);
            var mode=(tool,freeShape,brushNext,zoneAdvanced,rowLots,followRoad,paintLots);
            var palette=(rowPalette,rowForms,savedGround,copiedStyle,copiedPaint);
            var stage=(paintingStage,streetStudy,showFuture,blockTab,rowIndex);
            paintingStage=stagePressed=false;
            returnBlockSite=(site,model)=>{
                returnBlockSite=null;hoverOrder=null;pendingParcel=null;
                PickTool(mode.tool);
                (tool,freeShape,brushNext,zoneAdvanced,rowLots,followRoad,paintLots)=mode;
                (rowPalette,rowForms,savedGround,copiedStyle,copiedPaint)=palette;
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
            Txt(R(x+12,y+78,355,35),"Draw a new outline. Close it to paint the site.",13,Pearl);
            if(heldServices.TryGetValue((Kind)tool,out var held)&&PlannerButton(R(x+372,y+79,138,32),"Edit held site")){
                BeginPlan(held.plot);return;
            }
            if(hoverOrder!=null)DrawCollection(W,hoverOrder);
        }
        void StudyBlockSite(CurveParcel p,Tile t){
            if(returnBlockSite==null||t.kind!=Kind.Waste)return;
            var box=Footprint.At(p.address,t);
            int group=ServiceGroup(t,box);
            if(!orderQuote.groups.Contains(group))return;
            var o=new WorkOrder();
            o.groups.UnionWith(orderQuote.groups);
            o.alignment.AddRange(orderQuote.alignment);o.road.AddRange(orderQuote.road);
            o.services.Add((box,p.address,t,Catalog.Price(t)));
            var prior=orderQuote.services.Find(s=>s.model.kind==Kind.Waste);
            int power=-Catalog.PowerLoad(t),water=-Catalog.WaterLoad(t);
            if(prior.model.kind==Kind.Waste){
                power+=Catalog.PowerLoad(prior.model);water+=Catalog.WaterLoad(prior.model);
                if(tiles[prior.id].kind==Kind.Waste){
                    power-=Catalog.PowerLoad(tiles[prior.id]);water-=Catalog.WaterLoad(tiles[prior.id]);
                }
            }
            QuoteWaste(o,power,water);
            hoverOrder=o;
        }
    }
}
