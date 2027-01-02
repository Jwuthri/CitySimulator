using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Color32 Jade=Solid(0x173e3b,247),SeaGlass=Solid(0x34615a),Brass=Solid(0xe7cb96),
            JadeDark=Solid(0x0c2929),JadeLight=Solid(0xadd2c6),Rim=Solid(0xc0ded1,87);
        const float DockWidth=522;
        float DockX=>W-DockWidth-16;
        float DockY=>H-(CityBarVisible?69:135)-226;
        Rect DockBounds=>R(DockX-4,DockY-109,DockWidth+8,339);
        int zoneSlider,sliderOrigin;
        bool zoneSliding=>zoneSlider!=0;
        System.Action preSliderUndo;
        Vector2Int priorSize,priorFixed;
        LotRules priorRules;
        static readonly string[] dockModes={"Multi","Single","Fill","Draw"};
        static readonly string[] dockHints={"Drag from a curb dot along the street to divide a row","Click beside a street for one lot","Click inside or drag to fill it","Draw along a street. Enter or click the first dot to close. Alt releases snapping"};
        static readonly int[] modeGlyph={55,56,58,57};
        static readonly int[] brushGlyph={35,62,42,24,5,63};
        static readonly string[] brushName={"Building","Paving","Parking","Erase","Trees","Shrubs"};
        static readonly Color32[] brushTone={Solid(0xf4ead0),Solid(0xc3b8a4),Solid(0xa6bcc1),Solid(0xd88e7d),Solid(0x7bc199),Solid(0xe4c684)};
        static readonly string[] densityName={"Low","Medium","High"};
        static readonly string[] zoneNames={"Homes","Shops","Offices","Industry"};

        void JadePanel(Rect r,float radius){
            BlockInput(r);
            Fill(R(r.x-1,r.y+3,r.width+2,r.height+1),Solid(0x041512,105),radius+1);
            Fill(r,Jade,radius);Outline(r,Rim,radius);
        }
        bool DockReturn(float x,float y){
            var r=R(x,y,103,34);JadePanel(r,15);
            Icon(21,x+18,y+17,17,Brass);Txt(R(x+33,y,65,34),"Zoning",14,White,true);
            if(!Action(r,"Back to the zoning menu"))return false;
            zoneAdvanced=brushNext=quickZone=false;blockTab=0;choosingForm=pickingFront=showFuture=false;
            if(reviewingRow)seamUnlocked=true;
            Preview();return true;
        }
        bool DockButton(Rect r,int glyph,string hint,bool active=false,bool enabled=true){
            float radius=r.height/2;
            bool hot=enabled&&r.Contains(mouseUI);
            Fill(r,!enabled?JadeDark:active?Mint:hot?SeaGlass:JadeDark,radius);
            Outline(r,hot||active?Brass:Rim,radius);
            Icon(glyph,r.center.x,r.center.y,r.height*.58f,!enabled?Solid(0x607a73):active?JadeDark:White);
            return enabled&&Action(r,hint);
        }
        void LandWheel(Vector2 c){
            var r=R(c.x-43,c.y-43,86,86);
            BlockInput(r);Fill(r,JadeDark,43);Outline(r,Brass,43);
            var delta=mouseUI-c;
            int hoverSlice=delta.sqrMagnitude>9*9&&delta.sqrMagnitude<42*42?
                FloorToInt(Repeat(Atan2(delta.y,delta.x)*Rad2Deg+120,360)/60):-1;
            for(int i=0;i<6;i++){
                bool hot=i==hoverSlice;
                if(Event.current.type==EventType.Repaint){
                    var old=GUI.matrix;
                    GUI.matrix=old*Matrix4x4.TRS(c,Quaternion.Euler(0,0,i*60),Vector3.one);
                    Icon(64,0,0,80,hot||(ZonePainting?dockBrush:queuedBrush)==i?White:brushTone[i]);GUI.matrix=old;
                    float a=(i*60-90)*Deg2Rad;
                    Icon(brushGlyph[i],c.x+Cos(a)*26,c.y+Sin(a)*26,16,JadeDark);
                }
            }
            Fill(R(c.x-6,c.y-6,12,12),JadeDark,6);Outline(R(c.x-6,c.y-6,12,12),Brass,6);
            if(hoverSlice<0||!Action(r,brushName[hoverSlice]))return;
            if(ZonePainting){ChooseBrush(hoverSlice);return;}
            if(!reviewingRow){queuedBrush=queuedBrush==hoverSlice?-1:hoverSlice;return;}
            BeginBrush(hoverSlice);
        }

        int dockBrush=-1,queuedBrush=-1;
        bool ZonePainting=>paintingRow&&dockBrush>=0&&paintSite&&Placing;
        (bool row,bool follow,bool fill,bool draw,int kind) beforeBrush;
        void BeginBrush(int brush){
            if(!reviewingRow)return;
            if(pinnedLots.Contains(RowId(rowIndex))){Notify("Unpin this lot first");return;}
            beforeBrush=(rowLots,followRoad,paintLots,freeShape,tool);
            queuedBrush=-1;PaintAddress();finePaint=true;ChooseBrush(brush);
        }
        void ChooseBrush(int brush){
            dockBrush=brush;paintDiagram=default;
            siteTool=brush==0?SiteUse.Building:brush==1?SiteUse.Paving:brush==2?SiteUse.Parking:SiteUse.Grass;
            plantTool=brush==4?PlantChoice.Tree:brush==5?PlantChoice.Shrub:PlantChoice.Auto;
            plantVariety=0;hintUntil=0;
            if(brush==0)keepShell=false;
            DisplayDesign();
        }
        void ZonePaintDock(){
            var t=Proposal(draft,out int cost,out string error);
            float x=DockX,y=H-157;
            WholeBuildingBar(x+100,y-48,true);
            JadePanel(R(x,y,DockWidth,64),30);
            LandWheel(new Vector2(x+51,y+32));
            Txt(R(x+101,y+4,188,27),brushName[dockBrush]+"   ·   "+Money(rowBill-Catalog.Price(reviewTiles[rowIndex])+cost),15,White,true);
            if(DetailBrush&&error==null&&Time.unscaledTime>=hintUntil){
                var size=DesignSize;
                var toggle=R(x+100,y+30,193,27);
                Fill(toggle,finePaint?SeaGlass:JadeDark,10);Outline(toggle,Rim,10);
                Txt(toggle,$"{PaintSize}×{PaintSize}   ·   {(size.x-2)/PaintSize:0.##} × {(size.y-2)/PaintSize:0.##} m",12,Mint,true,1);
                if(Action(toggle,"Switch between fine and full building tiles"))ToggleDetail();
            }else Txt(R(x+101,y+31,195,24),error??(Time.unscaledTime<hintUntil?wingHint:"Drag on the lot"),13,error==null?JadeLight:Rose);
            if(DockButton(R(x+303,y+14,36,36),56,"Rectangle brush",rectanglePaint))rectanglePaint=!rectanglePaint;
            if(DockButton(R(x+344,y+14,36,36),54,"Undo stroke",false,designUndo.Count>0))RecallDesign();
            if(DockButton(R(x+385,y+14,36,36),24,"Discard paint")){FinishPlan(false);return;}
            var keep=R(x+428,y+12,80,40);
            Fill(keep,error==null?Mint:JadeDark,20);Icon(53,keep.x+18,keep.center.y,18,error==null?JadeDark:Muted);
            Txt(R(keep.x+30,keep.y,43,40),"Keep",14,error==null?JadeDark:Muted,true);
            if(error==null&&Action(keep,"Keep changes in this plan"))FinishPlan(true);
        }

        void FinishZoneSlider(bool cancel){
            if(parcelDrag!=null)EndParcelDrag(cancel);
            else if(cancel){
                if(reviewingRow){undoStreet?.Invoke();undoStreet=preSliderUndo;}
                else{lotSettings[tool]=priorRules;preferredSize[tool]=priorSize;fixedMetres[tool]=priorFixed;Preview();}
            }
            zoneSlider=0;preSliderUndo=null;
        }
        void ZoneRail(Rect r,int id,int glyph,string caption,int value,int min,int max,string unit,LotRules rule,bool editable=true){
            bool dim=id>=4;
            var e=Event.current;
            var track=R(r.x+77,r.y+3,r.width-77,26);
            float start=track.x+21,span=track.width-42;
            bool hot=editable&&track.Contains(mouseUI);
            Color ink=editable?White:JadeLight;
            Icon(glyph,r.x+9,r.y+16,17,editable?Brass:JadeLight);
            Txt(R(r.x+22,r.y,55,32),caption,12,ink,true);
            Fill(track,JadeDark,13);Outline(track,Rim,13);
            float pos=start+span*InverseLerp(min,max,value);
            Fill(R(track.x+2,track.y+2,pos-track.x+1,22),SeaGlass,11);
            var thumb=id==1?R(Clamp(pos-36,track.x,track.xMax-72),track.y,72,26):R(pos-21,track.y,42,26);
            Fill(thumb,zoneSlider==id||hot?Brass:Solid(0x416e63),13);
            Outline(thumb,zoneSlider==id||hot?White:Brass,13);
            Txt(thumb,id==3&&CompactHomeFrontage&&SmallPlots&&!reviewingRow&&rule.AutoTerrace?"Auto":id==1?(rule.minFloors==value?$"Exact {value}":$"{rule.minFloors} – {value}"):value+unit,13,zoneSlider==id||hot?JadeDark:White,true,1);
            if(!editable)return;
            if(hot&&e.type==EventType.MouseDown&&e.button==0){
                sliderOrigin=value;zoneSlider=id;preSliderUndo=undoStreet;
                if(reviewingRow){
                    if(dim){
                        StartBoundary(rowIndex,id==4?1:2,Vector3.zero);
                        if(parcelDrag==null){zoneSlider=0;e.Use();return;}
                    }else RememberStreet();
                }else{priorRules=lotSettings[tool];priorFixed=fixedMetres[tool];priorSize=preferredSize[tool];}
            }
            if(zoneSlider!=id||e.button!=0||(e.type!=EventType.MouseDown&&e.type!=EventType.MouseDrag&&e.type!=EventType.MouseUp))return;
            int step=id==2||id==3?5:1;
            int next=Clamp(min+step*RoundToInt(Clamp01((mouseUI.x-start)/span)*(max-min)/step),min,max);
            if(dim&&reviewingRow)UpdateParcelDrag(parcelDrag.axis*(next-sliderOrigin));
            else if(next!=value){
                if(dim){
                    var size=StreetSize(0);
                    if(id==4)size.x=next;else size.y=next;
                    FixMetres(size);Preview();
                }else{
                    if(id==1){rule.maxFloors=(byte)next;rule.minFloors=(byte)Min(next,rule.minFloors);}
                    if(id==2){rule.building=(byte)next;rule.parking=(byte)Min(rule.parking,90-next);}
                    if(id==3){rule.parkingSpecified=true;rule.parking=(byte)next;rule.building=(byte)Min(rule.building,90-next);}
                    BatchRules(rule);
                }
            }
            if(e.type==EventType.MouseUp)FinishZoneSlider(false);
            e.Use();
        }

        void ZoneDock(){
            float x=DockX,y=DockY;
            bool held=HasBatch;
            int count=held?reviewSites.Count:quote.sites;
            int cash=held?rowBill+(works.active?orderQuote.price:0):price;
            if(addingLots&&HasStroke){count+=frontParcels.Count;cash+=price;}
            bool preview=reviewingRow?streetStudy:view.zoneBuildings;
            var model=reviewingRow?reviewTiles[rowIndex]:Choice();
            var rule=model.rules.Planned?model.rules:LotRules.Preset(model.design==3?3:model.design==2?2:1);
            var p=reviewingRow?reviewSites[rowIndex]:null;
            var size=p!=null?new Vector2Int(StreetWidth(p),StreetDepth(p)):
                reviewingRow?new Vector2Int(reviewBoxes[rowIndex].Width*Size,reviewBoxes[rowIndex].Depth*Size):StreetSize(0);
            JadePanel(R(x,y,DockWidth,226),22);
            JadePanel(R(x+4,y-61,DockWidth-8,56),26);
            // Purchase, undo and dismissal stay under the same pointer as the
            // proposal grows. No transaction takes place on a slider release.
            float top=y-51;
            if(DockButton(R(x+14,top,36,36),22,"Add another run of lots",addingLots,held&&CanExtend)){
                if(addingLots)ResumeBatch();else NextStroke();return;
            }
            bool drawing=DrawingZone&&corners.Count>0;
            bool confirm=drawing?corners.Count>=4:held&&rowError==null;
            if(DockButton(R(x+55,top-3,42,42),53,drawing?"Close outline · Enter":"Buy all lots · Enter",confirm,confirm)){
                if(drawing)FinishOutline();else BuyBatch();return;
            }
            if(held){
                var badge=R(x+84,top-9,22,20);
                Fill(badge,Brass,10);Outline(badge,JadeDark,10);
                Txt(badge,reviewSites.Count.ToString(),12,JadeDark,true,1);
            }
            if(DockButton(R(x+102,top,36,36),54,"Undo last change",false,held||corners.Count>0)){
                if(corners.Count>0)UndoCorner();else UndoBatch();return;
            }
            if(DockButton(R(x+143,top,36,36),24,held?"Discard batch":"Close zoning")){
                if(held){addingLots=reviewingRow=false;corners.Clear();Cancel();}else PickTool(0);return;
            }
            LandWheel(new Vector2(x+229,y-39));
            if(Designing)return;
            string summary=held||count>0?count+(count==1?" lot":" lots"):Names[tool];
            if(reviewingRow){
                var stage=R(x+276,y-56,99,24);
                Fill(stage,SeaGlass,9);
                Txt(stage,"Stage  ›",14,White,true,1);
                var counts=R(x+4,y-104,DockWidth-8,38);
                JadePanel(counts,15);
                if(!midnightPending&&DecisionStrip(counts.x+2,counts.y+4,EstimateStage(0),SelectionYield,orderQuote))return;
                if(PlannerButton(R(counts.x+324,counts.y+3,83,32),"Service")){StartBlockSite();return;}
                if(PlannerButton(R(counts.x+411,counts.y+3,99,32),"Paint lots")){BeginStageBrush();return;}
                if(PlannerButton(R(x+377,y-55,86,24),"Compare")){CompareDraft();return;}
                if(Action(stage,"Review eligible lots and defer the rest")){OpenStage();return;}
            }else Txt(R(x+282,y-58,100,26),summary,16,White,true);
            if(!reviewingRow)Txt(R(x+377,y-58,84,26),count>0?Money(cash):"",16,Brass,true,2);
            string note=parcelDrag?.issue??(held?rowError:null)??(!reviewingRow&&hover>=0?problem:null);
            if(!held&&Painting&&faceBreak!=default&&note=="Open curb · drag area"){
                var at=Project(faceBreak);
                Fill(R(at.x-8,at.y-8,16,16),Rose,8);
                Fill(R(at.x-51,at.y-36,102,24),Ink,8);
                Txt(R(at.x-51,at.y-36,102,24),"Open curb",13,White,true,1);
            }
            if(drawing)note=corners.Count<4?null:problem;
            int mode=FreeLot?3:Painting?2:SingleLot?1:0;
            string guide=reviewingRow?p!=null?$"Lot {rowIndex+1}    {size.x} × {size.y} m    {p.fit.area} m²":$"Lot {rowIndex+1}    {size.x} × {size.y} m":
                FreeLot&&corners.Count>0?corners.Count<2?"Pick second curb dot":corners.Count<4?"Add a corner":"Enter to review":mode==0?"Drag along curb dots":mode==1?"Drag from a curb dot":mode==2?"Click inside or drag":"Pick first curb dot";
            if(queuedBrush>=0&&!reviewingRow)guide=brushName[queuedBrush]+" · draw a lot";
            if(reviewingRow){
                var permit=QuotePermit(rowIndex);
                guide=permit==Permit.Both?"Needs power and water":$"Lot {rowIndex+1}  ·  "+(permit==Permit.Review?"Under review":Short(permit));
            }
            Txt(R(x+282,y-34,180,24),note??guide,12,note!=null?Rose:JadeLight,true);
            if(DockButton(R(x+470,top,36,36),48,"More zoning tools")){
                if(addingLots)ResumeBatch();
                zoneAdvanced=true;return;
            }
            float body=x+76;
            Fill(R(x+63,y+12,1,202),Rim);
            for(int i=0;i<4;i++){
                var r=R(x+8,y+9+i*52,49,48);
                bool selected=mode==i;
                if(selected||r.Contains(mouseUI))Fill(r,selected?SeaGlass:JadeDark,10);
                if(selected)Outline(r,Brass,10);
                Icon(modeGlyph[i],r.center.x,r.y+15,22,selected?Brass:White);
                Txt(R(r.x,r.y+26,49,19),dockModes[i],11,selected?White:JadeLight,true,1);
                if(Action(r,dockHints[i])){ZoneMode(i);return;}
            }
            for(int i=0;i<3;i++){
                var r=R(body+i*53,y+8,49,47);
                bool active=(rule.minFloors>=8?2:rule.minFloors>=3?1:0)==i;
                Fill(r,active?SeaGlass:JadeDark,10);Outline(r,active?Brass:r.Contains(mouseUI)?White:Rim,10);
                Icon(65+i,r.center.x,r.y+15,28,active?Brass:JadeLight);
                Txt(R(r.x,r.y+27,49,19),densityName[i],11,active?White:JadeLight,true,1);
                if(Action(r,densityName[i]+" density")){
                    var preset=LotRules.Preset(i+1);preset.bands=rule.bands;BatchRules(preset);return;
                }
            }
            for(int i=0;i<=Lot.Masonry.Length;i++){
                float cx=body+177+i*18;
                var hit=R(cx-9,y+14,18,34);
                var dot=R(cx-11,y+20,22,22);
                var swatch=i==0?JadeDark:Lot.Masonry[i-1];
                swatch.a=255; // World materials use alpha for night lighting.
                Fill(dot,swatch,11);
                Outline(dot,JadeDark,11);
                if(i==0)Icon(21,cx,y+31,14,White);
                if(model.style.wall==i||hit.Contains(mouseUI))Outline(R(cx-12,y+19,24,24),White,12);
                if(Action(hit,i==0?"Automatic materials":"Wall color")){BatchRules(rule,i);return;}
            }
            if(DockButton(R(x+389,y+14,34,34),61,reviewingRow&&streetStudy&&!showFuture?"Show full permitted plan":preview?"Show floor plans":"Preview first openings",preview)){
                if(reviewingRow){
                    if(streetStudy&&!showFuture)showFuture=true;
                    else{streetStudy=!streetStudy;showFuture=false;}
                    ReviewQuote();
                }else{view.zoneBuildings=!preview;Preview();}
                return;
            }
            if(reviewingRow){
                var target=R(x+429,y+14,43,34);Fill(target,batchAll?SeaGlass:JadeDark,14);Outline(target,Rim,14);
                Txt(target,batchAll?"All":"#"+(rowIndex+1),12,White,true,1);
                if(Action(target,"Apply density, color and floor settings to "+(batchAll?"selected lot":"all lots")))batchAll=!batchAll;
                if(DockButton(R(x+478,y+14,34,34),49,"Remove selected lot")){
                    if(count>1)SkipLot();else{reviewingRow=false;Cancel();}return;
                }
            }else{
                if(DockButton(R(x+430,y+14,34,34),34,"Zoning map",zoneMap)){zoneMap=!zoneMap;Preview();return;}
                if(DockButton(R(x+471,y+14,34,34),21,"Automatic lot sizes",AutoSize)){
                    preferredSize[tool]=fixedMetres[tool]=default;largePlots[tool]=false;Preview();return;
                }
            }
            bool canSize=reviewingRow?p!=null&&CanResize(rowIndex)&&seamUnlocked:!Painting&&!FreeLot;
            ZoneRail(R(body,y+58,432,32),1,21,"Floors",rule.maxFloors,1,BuildingWing.MaxFloors,"",rule);
            ZoneRail(R(body,y+92,211,32),2,35,"Building",rule.building,15,80,"%",rule);
            ZoneRail(R(body+221,y+92,211,32),3,42,"Parking",rule.parking,0,75,"%",rule);
            ZoneRail(R(body,y+126,211,32),4,59,"Width",size.x,model.kind==Kind.Homes?8:12,96," m",rule,canSize);
            ZoneRail(R(body+221,y+126,211,32),5,60,"Depth",size.y,12,96," m",rule,canSize);
            for(int i=0;i<4;i++){
                int id=BarGroups[ZoneMenu][i];
                var r=R(body+i*110,y+166,103,50);
                bool active=id==tool;
                Fill(r,active?SeaGlass:JadeDark,10);Outline(r,active?Brass:r.Contains(mouseUI)?White:Rim,10);
                if(Event.current.type==EventType.Repaint){
                    var img=cards.Preview((Kind)id,i==0?2:1,tier[id]);
                    if(img)GUI.DrawTexture(R(r.x+1,r.y+1,48,48),img,ScaleMode.ScaleToFit,true);
                }
                Txt(R(r.x+48,r.y,53,50),zoneNames[i],12,active?White:JadeLight,true,1);
                Fill(R(r.center.x-17,r.yMax-3,34,3),ZoneTints[i],1);
                if(Action(r,held?"Add "+zoneNames[i].ToLowerInvariant():zoneNames[i])){SelectZone(id);return;}
            }
        }
    }
}
