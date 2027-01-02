using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Color32[] wingColors={Solid(0x8cc3f6),Solid(0xffc27c),Solid(0xd0b2fc),
            Solid(0xf7a8ba),Solid(0xd6df8b),Solid(0x94d6ee)};
        void DesignLine(Vector2 start,Vector2 end,float width,Color color){
            Vector2 delta=end-start;
            Matrix4x4 old=GUI.matrix;
            GUI.matrix=old*Matrix4x4.TRS(start,Quaternion.Euler(0,0,Atan2(delta.y,delta.x)*Rad2Deg),Vector3.one);
            Fill(R(0,-width*.5f,delta.magnitude,width),color);
            GUI.matrix=old;
        }
        void DrawHandles(){
            if(Event.current.type!=EventType.Repaint)return;
            if(originalView&&!Placing)return;
            if(paintSite){AccessMarkers();DrawSiteCursor();return;}
            if(cam.WorldToScreenPoint(draft.Center).z<=0)return;
            var size=DesignSize;
            var q=DesignRotation;var center=draft.Center;
            var w=draftWings[activeWing];
            var r=w.Rect(size.x,size.y);
            Vector2 Roof(float u,float v)=>Project(center+q*new Vector3(u,w.floors*FloorPitch+.32f,v));
            var a=Roof(r.xMin,r.yMin);var b=Roof(r.xMin,r.yMax);
            var c=Roof(r.xMax,r.yMax);var d=Roof(r.xMax,r.yMin);
            void LineAt(Vector2 p,Vector2 end){
                DesignLine(p,end,5,Solid(0x0a333f,190));DesignLine(p,end,2.4f,Mint);
            }
            LineAt(a,b);LineAt(b,c);LineAt(c,d);LineAt(d,a);
            for(int i=0;i<draftWings.Count;i++){
                var point=Project(RoofPoint(i,Grip.Body));
                bool picked=i==activeWing;
                float width=picked?61:25;
                var rect=R(point.x-width/2,point.y-13,width,26);
                Fill(R(rect.x-1.5f,rect.y-1.5f,width+3,29),Solid(0x0e2333,230),10);
                Fill(rect,picked?Mint:wingColors[i],8);
                Txt(rect,WingName(i)+(picked?" · "+w.floors+"F":""),13,Ink,true,1);
            }
            for(Grip g=Grip.Left;g<=Grip.Back;g++){
                var p=Project(RoofPoint(activeWing,g));
                float s=(mouseUI-p).sqrMagnitude<144 || dragPart==g?10:8;
                Fill(R(p.x-s-1,p.y-s-1,s*2+2,s*2+2),Ink,5);
                Fill(R(p.x-s+1,p.y-s+1,s*2-2,s*2-2),White,4);
                Fill(R(p.x-3,p.y-3,6,6),Solid(0x158c81),2);
            }
        }
        void PlanDiagram(float x,float y){
            Fill(R(x,y,311,199),Solid(0x0b1c2c),11);
            var size=DesignSize;
            float factor=Min(283/size.x,171/size.y);
            float width=Max(75,size.x*factor),depth=Max(66,size.y*factor);
            diagram=R(x+155.5f-width*.5f,y+99.5f-depth*.5f,width,depth);
            Fill(diagram,Solid(0x1c3748),3);
            if(draftWings.site.Active && Event.current.type==EventType.Repaint)DrawGroundDiagram(diagram,draftWings.site,false);
            for(int k=0;k<=16;k++){
                var ink=k%4==0?Solid(0x557385):Solid(0x2e495a);
                Fill(R(diagram.x+width*k/16,diagram.y,1,depth),ink);
                Fill(R(diagram.x,diagram.y+depth*k/16,width,1),ink);
            }
            for(int i=0;i<draftWings.Count;i++){
                var w=draftWings[i];
                var r=R(diagram.x+w.x*width/16,diagram.yMax-w.Back*depth/16,w.w*width/16,w.d*depth/16);
                var active=i==activeWing;
                var tint=active?Mint:wingColors[i];
                Fill(R(r.x+1,r.y+1,r.width-2,r.height-2),tint,4);
                if(!active)Fill(R(r.x+3,r.y+3,r.width-6,r.height-6),Color.Lerp(Ink,tint,.20f),3);
                string label=WingName(i)+(r.width>57?" · "+w.floors+"F":"");
                Txt(r,label,13,active?Ink:tint,true,1);
                if(Action(r))BeginGrip(Grip.Diagram,i,PlanPoint(mouseUI));
            }
        }
        void DesignerToolbar(){
            float cx=(W-369)*.5f;
            float y=H-83;
            var note="Drag a wing to move it. Pull the white handles to resize.";
            if(paintSite)note=PaintingSite?"Release to keep this edit. Right-click to cancel.":
                rectanglePaint?"Drag opposite corners on the map or the plan.":"Drag on the map or plan to paint a line.";
            else if(dragPart==Grip.Floors)note="Release to set the floor count.";
            else if(dragPart!=Grip.None)note="Release to keep the change. Right-click to cancel.";
            bool compact=Placing&&paintSite;
            if(compact){
                cx=W-258;y=H-160;
            }else{
                if(!Placing&&dragPart==Grip.None&&DraftAccess() is ParkingLot next){
                    var prior=tiles[selected];var plan=Proposal(draft,out _,out _);
                    int bays=traffic.Parking.Lot(selected)?.usable??0;
                    var trees=initialScore.Rated?$"{initialScore.trees} → {DraftScore().trees}":"—";
                    string path=next.front<0||next.fromStreet==null?"No path":"Path clear";
                    var box=R(cx-238,y-61,476,56);
                    BlockInput(box);Fill(box,Ink,10);
                    if(LotTab(R(cx-230,y-53,108,40),originalView?"Show draft":"Show saved",originalView)){
                        originalView=!originalView;
                        if(originalView)view.ClearDraft();else DisplayDesign();
                    }
                    Txt(R(cx-110,y-57,340,23),$"Bays {bays} → {next.usable}    Trees {trees}    {path}",13,White,true);
                    Txt(R(cx-110,y-35,340,23),$"Capacity {Catalog.Capacity(prior)} → {Catalog.Capacity(plan)}    Jobs {Catalog.JobCapacity(prior)} → {Catalog.JobCapacity(plan)}",13,Mint);
                }else{
                    var msg=R(cx-214,y-42,428,32);
                    Fill(msg,Ink,10);Txt(msg,note,13,White,true,1);
                }
                Card(R(cx-238,y,476,59),14);
            }
            float x=cx-228;
            void History(float left,bool redo,bool enabled){
                var box=R(left,y+10,73,39);
                if(enabled){
                    if(LotTab(box,redo?"Redo":"Undo"))RecallDesign(redo);
                }else Txt(box,redo?"Redo":"Undo",14,Muted,true,1);
            }
            History(x,false,designUndo.Count>0);History(x+79,true,designRedo.Count>0);
            if(LotTab(R(x+161,y+10,90,39),"Center"))FrameDesign();
            if(LotTab(R(x+258,y+10,109,39),"Top view",planView)){planView=!planView;FrameDesign();}
            if(LotTab(R(x+374,y+10,82,39),"Reset")){
                var before=Design;SetDesign(originalDesign);RememberDesign(before);FrameDesign();
            }
        }
        void PlacementSheet(){
            float x=W-494,y=H-482;
            LotCard(R(x,y,472,460));
            var model=Proposal(draft,out int cost,out string error);
            Icon((int)model.kind,x+27,y+24,20,Palette((int)model.kind));
            Txt(R(x+48,y+5,255,38),(Catalog.Depot(model)?"Bus depot":Names[(int)model.kind])+"   ·   "+(model.parcel.Active?model.LandSize:$"{draft.Width*16} × {draft.Depth*16} m"),17,White,true);
            WholeBuildingBar(x+250,y-48,false);
            if(!draftWings.HandDrawn&&LotTab(R(x+300,y+8,122,33),paintingRow&&keepShell?"Redesign":"Edit wings",false,"Move and resize the building in 3D")){if(paintingRow)keepShell=false;ToggleSite();return;}
            if(Sym(R(x+430,y+8,34,32),24,"Discard plan")){FinishPlan(false);return;}
            x+=16;

            AccessStrip(x,y+48);y+=68;
            PaintSheet(x,y+49);GardenTools();
            if(paintingRow){
                LotCard(R(22,160,300,64));
                Txt(R(34,165,276,24),$"Lot {rowIndex+1} of {reviewTiles.Count}  ·  {likelyStarts} starts before edits",14,White,true);
                int sum=rowBill-Catalog.Price(reviewTiles[rowIndex])+cost;
                Txt(R(34,190,276,26),$"Draft {Money(sum)}  ·  Capacity {reviewCapacity-CitySim.OpeningSize(reviewTiles[rowIndex])+CitySim.OpeningSize(model)}",14,Mint);
            }
            Fill(R(x,y+257,440,1),Line);
            DesignerToolbar();
            string hint=Time.unscaledTime<hintUntil && wingHint!=null?wingHint:
                PaintingSite?"Release to keep the stroke. Right-click to undo it.":
                AccessHint(DraftAccess())??
                "Drag on the map or diagram to paint open cells.";
            if(returnBlockSite==null&&error==null&&pendingParcel!=null&&!paintingRow&&Linkable(model.kind)){
                if(LotTab(R(x,y+302,440,30),"Hold for a block purchase · no charge")){
                    heldServices[model.kind]=(pendingParcel,model);
                    pendingParcel=null;PickTool(2);
                    (goal,goalAngle,goalTilt,goalDistance)=prePaintView;
                    Notify("Plan held · choose Costs → Utility sites to include it");return;
                }
            }else Txt(R(x,y+307,440,24),error??PlanStrip(model,hint),13,error!=null?Rose:Muted,false,1);
            Txt(R(x,y+337,199,39),Output(model),14,Mint,true);
            if(LotTab(R(x+200,y+337,80,39),"Cancel")){FinishPlan(false);return;}
            var apply=R(x+286,y+337,154,39);
            Fill(apply,error==null?Gold:Soft,7);
            Txt(apply,(returnBlockSite!=null?"Include":paintingRow?"Keep":Grid.Zoned(model.kind)?"Zone":"Build")+"   ·   $"+cost.ToString("N0"),14,error==null?Ink:Muted,true,1);
            if(error==null && Action(apply))FinishPlan(true);
        }
        void WingSheet(float x,float y){
            if(ZonePainting){ZonePaintDock();return;}
            if(Placing&&pendingParcel!=null&&Catalog.ServiceSite(placement.kind))
                ServiceForecast(Proposal(draft,out _,out _));
            if(draftWings.site.Active){
                bool service=Placing&&pendingParcel!=null&&Catalog.ServiceSite(placement.kind);
                ScoreCard(service?390:140,DraftScore(),true,true);
            }
            if(Placing && Grid.Zoned(placement.kind)){
                var candidate=Proposal(draft,out _,out _);
                var state=sim.SurveyPermit(candidate,draft,out _,out _,out int available,null);
                LotCard(R(22,353,300,62));
                bool market=state==Permit.Size||state==Permit.Review;
                Txt(R(36,360,272,23),market?MarketLine(candidate.kind,CitySim.OpeningSize(candidate),available):PermitHint(state),14,state==Permit.Review?Mint:Gold,true);
                Txt(R(36,384,272,22),Remedy(state,candidate.kind),13,White);
            }
            if(Placing && paintSite){PlacementSheet();return;}
            if(paintSite&&siteTool==SiteUse.Parking&&DraftAccess() is ParkingLot revised){
                var prior=traffic.Parking.Lot(selected);
                LotCard(R(22,425,300,216));
                Txt(R(35,434,275,24),$"Usable bays   {prior?.usable??0} → {revised.usable}",16,Mint,true);
                int found=0;
                if(prior!=null)foreach(var visit in prior.searches)if(!visit.Missed)found++;
                Txt(R(35,462,275,23),$"{prior?.overflow??0} overflow today   ·   {found} parked nearby",13,White);
                int free=prior!=null&&prior.open?Max(0,prior.usable-prior.Taken(localTime*60)):0;
                Txt(R(35,488,275,23),$"{free} free now   ·   {prior?.stays.Count??0} scheduled stays",13,White);
                BaySection(prior,revised);
            }
            if(!Placing && !CanEdit(selected)){Close();return;}
            if(!Placing && !draftWings.HandDrawn && DraftParcel?.Envelope(DesignTile)!=null){
                LotCard(R(22,353,300,66));
                if(LotTab(R(33,358,134,28),"Keep walls",keepShell))keepShell=true;
                if(LotTab(R(171,358,140,28),"Redesign",!keepShell))keepShell=false;
                Txt(R(35,387,275,24),keepShell?"Surface edits keep the roof and door.":"Applying can replace the building form.",13,Gold);
            }
            DesignerToolbar();
            if(Placing)LotCard(R(x,y,351,687));else Card(R(x,y,351,687));
            Icon((int)DesignTile.kind,x+32,y+30,23,Palette((int)DesignTile.kind));
            bool copy=!Placing&&tiles[selected].wings.site.Active;
            if(copy&&LotTab(R(x+44,y+13,83,33),"Copy plan",false,"Copy the saved wings, surfaces and planting")){
                CopyLot(tiles[selected],true);return;
            }
            float tabX=x+(copy?130:48),tabWidth=copy?83:124;
            if(paintSite)WholeBuildingBar(x-230,y+4,false);
            if(!draftWings.HandDrawn&&LotTab(R(tabX,y+13,tabWidth,33),"Edit wings",!paintSite,"Resize buildings and change floors")&&paintSite){ToggleSite();return;}
            if(LotTab(R(tabX+tabWidth,y+13,tabWidth,33),"Paint site",paintSite,"Edit parking, surfaces and planting")&&!paintSite){ToggleSite();return;}
            if(Sym(R(x+299,y+10,38,38),24,"Discard changes")){
                if(Placing)FinishPlan(false);else DiscardRenovation();
                return;
            }
            x+=20;y+=58;
            if(paintSite){PaintSheet(x,y);GardenTools();}else WingControls(x,y);
            DesignFooter(x,y+483);
        }
        void WingControls(float x,float y){
            Txt(R(x,y,110,30),"Site plan",15,White,true);
            Txt(R(x+91,y,125,30),DesignTile.parcel.Active?DesignTile.LandSize:draft.Dimensions+" tiles",14,Muted);
            void Turn(int direction){
                var before=Design;
                draftTurns=(byte)((draftTurns+direction+4)%4);
                RememberDesign(before);DisplayDesign();FitDesign();
            }
            if(!DesignTile.parcel.Active&&Sym(R(x+230,y-3,36,34),26,"Rotate building left"))Turn(-1);
            if(!DesignTile.parcel.Active&&Sym(R(x+275,y-3,36,34),36,"Rotate building right"))Turn(1);
            PlanDiagram(x,y+36);
            y+=245;
            for(int i=0;i<draftWings.Count;i++){
                var tab=R(x+i*37,y,32,32);
                SelectionMark(tab,i==activeWing);
                Txt(tab,WingName(i),14,i==activeWing?Mint:wingColors[i],true,1);
                if(Action(tab))activeWing=i;
            }
            if(draftWings.Count<WingPlan.Limit){
                if(Button(R(x+204,y,107,32),"+ Add wing"))AddWing();
            }else Txt(R(x+219,y,92,32),"6 of 6",13,Muted,true,2);
            y+=46;
            Fill(R(x,y,311,1),Line);
            y+=10;
            Txt(R(x,y,126,30),"Wing "+WingName(activeWing),17,White,true);
            if(draftWings.Count>1){
                var del=R(x+216,y,95,30);
                Txt(del,"Remove",14,Rose,true,2);
                if(Action(del))RemoveWing();
            }
            var r=draftWings[activeWing];
            y+=38;
            void Stepper(float left,float top,int axis,string name,string value){
                Txt(R(left,top,157,22),name,13,Muted,true);
                if(Button(R(left,top+25,34,33),"−"))StepWing(axis,-1);
                Txt(R(left+34,top+25,80,33),value,15,White,true,1);
                if(Button(R(left+114,top+25,34,33),"+"))StepWing(axis,1);
            }
            Txt(R(x,y,161,34),!DesignTile.rules.Planned?"Floors":MinStoreys==MaxStoreys?"Floors   ·   Fixed":$"Floors   ·   {MinStoreys}–{MaxStoreys}",15,White,true);
            if(Button(R(x+164,y,34,34),"−"))StepWing(0,-1);
            Txt(R(x+198,y,79,34),r.floors.ToString(),19,Mint,true,1);
            if(Button(R(x+277,y,34,34),"+"))StepWing(0,1);
            slider=R(x+9,y+42,293,24);
            float travel=slider.width*InverseLerp(MinStoreys,MaxStoreys,r.floors);
            Fill(R(slider.x,slider.y+9,slider.width,6),Soft,3);
            Fill(R(slider.x,slider.y+9,travel,6),Mint,3);
            Fill(R(slider.x+travel-8,slider.y+4,16,16),Mint,8);
            if(Action(R(x,slider.y,311,24))){BeginGrip(Grip.Floors,activeWing,mouseUI);SlideFloors(mouseUI.x);}
            var size=DesignSize;
            var rect=r.Rect(size.x,size.y);
            Stepper(x,y+72,1,"Width",rect.width.ToString("0.#")+" m");
            Stepper(x+163,y+72,2,"Depth",rect.height.ToString("0.#")+" m");
        }
        void DesignFooter(float x,float y){
            Fill(R(x,y,311,1),Line);
            var model=Proposal(draft,out int cost,out string error);
            Txt(R(x,y+7,126,24),"Floor area",14,Muted);
            Txt(R(x+100,y+7,211,24),draftWings.Area(model).ToString("N0")+" m²",15,White,true,2);
            Txt(R(x,y+31,95,24),"Planned",14,Muted);
            Txt(R(x+73,y+31,238,24),Output(model),14,Mint,true,2);
            bool mapped=tiles[selected].mapped;
            bool waiting=model.build>0 || Grid.Zoned(model.kind) && model.level==0;
            var message=error??(Time.unscaledTime<hintUntil && wingHint!=null?wingHint:
                mapped?"Replaces all mapped parts at this address.":
                AccessHint(DraftAccess()) is string warning?warning:
                waiting?"Preview of the finished building.":
                paintSite && plantTool!=PlantChoice.Auto?"Grass restores automatic planting.":
                paintSite && siteTool==SiteUse.Building?"Painted buildings share this floor count.":
                paintSite && siteTool==SiteUse.Parking?"Keep an aisle clear to the street.":
                cost>0?"Changes take effect when you apply.":paintSite?"Drag to paint open cells.":"Select a wing to make a change.");
            Txt(R(x,y+56,311,24),error??PlanStrip(model,message),13,error!=null?Rose:mapped?Gold:Muted);
            var apply=R(x+110,y+88,201,39);
            if(Placing){
                if(Button(R(x,y+88,100,39),"Cancel")){FinishPlan(false);return;}
                string place=(returnBlockSite!=null?"Include":paintingRow?"Keep":Grid.Zoned(model.kind)?"Zone":"Build")+"   ·   $"+cost.ToString("N0");
                if(error!=null){Fill(apply,Soft,9);Txt(apply,place,14,Muted,true,1);}
                else if(PrimaryButton(apply,place))FinishPlan(true);
                return;
            }
            if(Button(R(x,y+88,100,39),"Lot options")){designMode=false;dragPart=Grip.None;Preview();return;}
            string title=(mapped?"Replace":"Apply")+(cost>0?"   ·   $"+cost.ToString("N0"):" changes");
            if(originalView){if(Button(apply,"Show draft"))DisplayDesign();return;}
            if(cost>0 && error==null){
                if(PrimaryButton(apply,title))ApplyRenovation();
            }else{Fill(apply,Soft,9);Txt(apply,title,14,Muted,true,1);}
        }
    }
}
