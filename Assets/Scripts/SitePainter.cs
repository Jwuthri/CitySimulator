using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool paintSite,rectanglePaint;
        SiteUse siteTool;
        PlantChoice plantTool;
        int plantVariety;
        static readonly string[] canopy={"Local","Fir","Column","Copper"};
        static readonly string[] bushes={"Local","Box","Sage","Rose"};

        BlockEnvelope PlantingShell(){
            if(DraftParcel==null||plantTool==PlantChoice.Auto&&!keepShell)return null;
            var t=DesignTile;t.wings=draftWings;
            if(!Placing&&keepShell)t.shellSetback=t.ExistingSetback;
            t.retainShell=keepShell||t.retainShell;
            return DraftParcel.Envelope(t);
        }
        bool OpenGarden(BlockEnvelope shell,int x,int z){
            var size=DesignSize;
            if(plantTool==PlantChoice.Auto){
                if(siteTool==SiteUse.Building||draftWings.Owner(x,z)>=0)return false;
                float dx=(size.x-2)/16,dz=(size.y-2)/16;
                var pos=new Vector2((x-7.5f)*dx,(z-7.5f)*dz);
                if(siteTool==SiteUse.Grass)return true;
                return !shell.Inside(pos)&&shell.Clearance(pos)>.5f*Sqrt(dx*dx+dz*dz)&&
                    (shell.gardenRadius<1.8f||(pos-shell.garden).magnitude>Min(6,shell.gardenRadius))&&
                    (siteTool!=SiteUse.Parking||pos.y>shell.doorZ||Abs(pos.x-shell.doorX)>1.3f+dx/2);
            }
            var center=new Vector2((x-7.5f)*(size.x-2)/16,(z-7.5f)*(size.y-2)/16);
            if(draftWings.site[x,z]!=SiteUse.Grass||!shell.Plantable(center))return false;
            if(plantTool!=PlantChoice.Tree||plantVariety==0)return true;
            float canopyRadius=Clamp(Min(size.x-2,size.y-2)/32,.6f,1.4f);
            return shell.Clearance(center)>=canopyRadius&&
                (center.y>shell.doorZ||Abs(center.x-shell.doorX)>1.25f+canopyRadius);
        }
        void PaintCell(ref SiteGrid grid,int x,int z){
            if(DraftParcel?.Editable(x,z)==false)return;
            if(PlantingShell() is BlockEnvelope garden){
                if(OpenGarden(garden,x,z)){
                    if(plantTool==PlantChoice.Auto)grid[x,z]=siteTool;
                    else grid.PlantAt(x,z,plantTool,plantVariety);
                }
                return;
            }
            if(draftWings.Owner(x,z)>=0)return;
            if(plantTool==PlantChoice.Auto){
                grid[x,z]=siteTool;
                if(siteTool==SiteUse.Grass)grid.PlantAt(x,z,PlantChoice.Auto);
                return;
            }
            if(grid[x,z]!=SiteUse.Grass)return;
            if(!EntranceWalk(x,z))grid.PlantAt(x,z,plantTool,plantVariety);
        }
        bool EntranceWalk(int x,int z){
            if(plantTool==PlantChoice.Clear)return false;
            var size=DesignSize;
            var door=draftWings.Entrance(size.x,size.y);
            float dx=(size.x-2)/16,dz=(size.y-2)/16;
            return (z-7.5f)*dz<door.yMin&&Abs((x-7.5f)*dx-door.center.x)<Min(2.15f,door.width*.35f)+.5f;
        }
        bool BlockedCell(Vector2Int cell){
            if(PlantingShell() is BlockEnvelope garden)return !OpenGarden(garden,cell.x,cell.y);
            return DraftParcel?.Editable(cell.x,cell.y)==false||draftWings.Owner(cell.x,cell.y)>=0||
                plantTool!=PlantChoice.Auto&&(SiteBase(draftWings)[cell.x,cell.y]!=SiteUse.Grass||EntranceWalk(cell.x,cell.y));
        }
        int paintFloors;
        Rect paintDiagram;
        Vector2Int startCell,lastCell;
        bool PaintingSite=>dragPart==Grip.MapPaint || dragPart==Grip.PlanPaint;
        SiteGrid SiteBase(WingPlan plan){
            var size=DesignSize;
            return SiteGrid.Start(plan,size.x,size.y);
        }
        void ToggleSite(){
            EndGrip(true);
            paintSite=!paintSite;
            hintUntil=0;
            if(paintSite && draftWings.site.Active)paintFloors=draftWings.site.floors;
            if(Placing){planView=paintSite;Preview();FrameDesign();}
        }
        bool finePaint;
        bool DetailBrush=>plantTool==PlantChoice.Auto&&(siteTool==SiteUse.Building||siteTool==SiteUse.Grass)&&!keepShell;
        int BrushScale=>finePaint&&DetailBrush?2:1;
        int PaintSize=>16*BrushScale;
        void ToggleDetail(){
            finePaint=!finePaint;hintUntil=0;DisplayDesign();
        }
        bool OnSite(Vector2Int cell)=>(uint)cell.x<PaintSize && (uint)cell.y<PaintSize;
        Vector2Int MapCell(Vector3 mouse){
            var p=LocalPoint(cam.ScreenPointToRay(mouse),Placing?.32f:.08f);
            return new Vector2Int(FloorToInt((p.x+8)*BrushScale),FloorToInt((p.y+8)*BrushScale));
        }
        Vector2Int DiagramCell(Vector2 p){
            return new Vector2Int(FloorToInt((p.x-paintDiagram.x)*PaintSize/paintDiagram.width),
                PaintSize-1-FloorToInt((p.y-paintDiagram.y)*PaintSize/paintDiagram.height));
        }
        bool StartStroke(Vector2Int cell,bool onPlan){
            if(!OnSite(cell))return false;
            var parent=cell/BrushScale;
            if(DraftParcel?.Editable(parent.x,parent.y)==false){WingNote("Start inside the lot boundary.");return false;}
            BeginGrip(onPlan?Grip.PlanPaint:Grip.MapPaint,activeWing,Vector2.zero);
            startCell=lastCell=cell;
            if(PlantingShell()==null&&draftWings.Owner(parent.x,parent.y)>=0)WingNote(Grid.Zoned(DesignTile.kind)?"Edit all unlocks the building":"Move or shrink this wing in Edit wings.");
            else hintUntil=0;
            Stroke(cell,true);
            return true;
        }
        void Stroke(Vector2Int cell,bool first=false){
            if(!OnSite(cell) || !first && cell==lastCell)return;
            var grid=SiteBase(rectanglePaint?dragStart.plan:draftWings);
            void ColorCell(int x,int z){
                if(BrushScale==1){PaintCell(ref grid,x,z);return;}
                int u=x/2,v=z/2;
                if(DraftParcel?.Editable(u,v)==false||draftWings.Owner(u,v)>=0)return;
                if(siteTool==SiteUse.Grass&&grid[u,v]!=SiteUse.Building)PaintCell(ref grid,u,v);
                else grid.PaintQuarter(x,z,siteTool==SiteUse.Building);
            }
            if(rectanglePaint){
                for(int z=Min(cell.y,startCell.y);z<=Max(cell.y,startCell.y);z++)
                for(int x=Min(cell.x,startCell.x);x<=Max(cell.x,startCell.x);x++)ColorCell(x,z);
            }else{
                int steps=Max(1,Max(Abs(cell.x-lastCell.x),Abs(cell.y-lastCell.y)));
                for(int n=1;n<=steps;n++){
                    float f=(float)n/steps;
                    ColorCell(RoundToInt(Lerp(lastCell.x,cell.x,f)),RoundToInt(Lerp(lastCell.y,cell.y,f)));
                }
            }
            lastCell=cell;
            grid.floors=(byte)paintFloors;
            if(!dragStart.plan.site.Active && grid.Same(SiteBase(dragStart.plan)))grid=default;
            if(draftWings.site.Same(grid))return;
            draftWings.site=grid;DisplayDesign();
        }
        // Local coordinates face the gate even when the parcel rotates.
        string plantingPattern;
        const string PlantKey="Haven.GatePlanting";
        int GateColumn(){
            var s=DesignSize;
            return RoundToInt(7.5f+16*draftWings.Entrance(s.x,s.y).center.x/(s.x-2));
        }
        void SaveGarden(){
            var grid=SiteBase(draftWings);
            var data=new System.Text.StringBuilder();data.Append((char)('A'+GateColumn()));
            for(int j=0;j<256;j++){
                int x=j%16,z=j/16;
                data.Append((char)('A'+(int)grid.At(x,z)+4*grid.Variety(x,z)));
            }
            plantingPattern=data.ToString();
            if(!diagnostic)PlayerPrefs.SetString(PlantKey,plantingPattern);
            WingNote("Saved planting relative to the gate");
        }
        int StampGarden(bool mirror,bool apply,out int skipped){
            skipped=0;
            plantingPattern??=diagnostic?"":PlayerPrefs.GetString(PlantKey,"");
            if(plantingPattern.Length!=257)return 0;
            int offset=plantingPattern[0]-'A',gate=GateColumn(),added=0;
            var before=Design;var grid=SiteBase(draftWings);
            var previous=plantTool;int variety=plantVariety;
            for(int j=0;j<256;j++){
                int mark=plantingPattern[j+1]-'A';
                if((mark&3)!=1&&(mark&3)!=2)continue;
                int x=gate+(j%16-offset)*(mirror?-1:1),z=j/16;
                if((uint)x>=16||grid.At(x,z)!=PlantChoice.Auto||grid[x,z]!=SiteUse.Grass){skipped++;continue;}
                plantTool=(PlantChoice)(mark&3);plantVariety=mark>>2;
                PaintCell(ref grid,x,z);
                bool fit=grid.At(x,z)==plantTool;
                if(fit)added++;else skipped++;
                if(!apply&&Event.current.type==EventType.Repaint){
                    float u=paintDiagram.x+(x+.5f)*paintDiagram.width/16;
                    float v=paintDiagram.yMax-(z+.5f)*paintDiagram.height/16;
                    Fill(R(u-3,v-3,6,6),fit?Mint:Rose,3);
                }
            }
            plantTool=previous;plantVariety=variety;
            if(apply&&added>0){
                grid.floors=(byte)paintFloors;draftWings.site=grid;
                RememberDesign(before);DisplayDesign();
            }
            return added;
        }
        // Search only on request. Keep the winning layout in the normal
        // editable draft, so undo and cancel use the existing designer history.
        bool TryDriveway(){
            var prior=DraftAccess();
            if(prior==null||prior.front<0||prior.bays.Count==0)return false;
            var original=Design;
            var model=Proposal(draft,out int oldCost,out _);
            var grid=SiteBase(draftWings);
            int best=prior.usable,loss=int.MaxValue,quote=oldCost,number=-1;
            WingPlan winner=default;
            void Test(SiteGrid next){
                var plan=original.plan;plan.site=next;
                if(DraftParcel?.FitsPlan(plan)==false)return;
                draftWings=plan;
                var lot=DraftAccess();
                if(lot.fromStreet==null||lot.usable<=prior.usable||lot.usable<best)return;
                int lost=Max(0,prior.bays.Count-lot.bays.Count);
                if(lot.usable==best&&lost>=loss)return;
                var proposed=Proposal(draft,out int cost,out string error);
                if(error!=null||Catalog.Capacity(proposed)!=Catalog.Capacity(model)||
                    Catalog.JobCapacity(proposed)!=Catalog.JobCapacity(model))return;
                best=lot.usable;loss=lost;winner=plan;quote=cost;
                number=lot.bays.FindIndex(b=>b.Accessible);
            }
            try{
                int lane=Clamp(CeilToInt(4.4f*16/(DesignSize.x-2)),1,16);
                for(int a=-1;a<=16-lane;a++){
                    var next=grid;
                    int clearDepth=0,end=-1;
                    if(a>=0){
                        for(int z=0;z<16;z++){
                            bool clear=true,parking=false;
                            for(int x=a;x<a+lane;x++){
                                if(DraftParcel?.Editable(x,z)==false||original.plan.Owner(x,z)>=0||
                                   grid[x,z]==SiteUse.Building||grid.At(x,z)!=PlantChoice.Auto)clear=false;
                                parking|=grid[x,z]==SiteUse.Parking;
                            }
                            if(!clear)break;
                            clearDepth=z+1;
                            if(parking)end=z;
                        }
                        if(clearDepth==0)continue;
                        for(int z=0;z<=end;z++)for(int x=a;x<a+lane;x++)next[x,z]=SiteUse.Paving;
                    }
                    if(a<0||end>=0)for(byte angle=0;angle<3;angle++){next.parkingAngle=angle;Test(next);}
                    if(best>=prior.bays.Count&&loss==0)break;
                    if(a<0)continue;
                    // One cross aisle, stopping at the first protected cell.
                    int band=Clamp(CeilToInt(4.4f*16/(DesignSize.y-2)),1,16);
                    var approach=grid;
                    for(int z=0;z+band<=clearDepth;z++){
                        for(int v=z;v<z+band;v++)for(int x=a;x<a+lane;x++)approach[x,v]=SiteUse.Paving;
                        foreach(int step in new[]{-1,1}){
                            var turn=approach;
                            for(int x=step<0?a-1:a+lane;x>=0&&x<16;x+=step){
                                bool clear=true,near=false;
                                for(int v=z;v<z+band;v++){
                                    if(DraftParcel?.Editable(x,v)==false||original.plan.Owner(x,v)>=0||
                                        grid[x,v]==SiteUse.Building||grid.At(x,v)!=PlantChoice.Auto)clear=false;
                                    near|=grid[x,v]==SiteUse.Parking;
                                    turn[x,v]=SiteUse.Paving;
                                }
                                if(!clear)break;
                                if(!near)continue;
                                for(byte angle=0;angle<3;angle++){turn.parkingAngle=angle;Test(turn);}
                                break;
                            }
                        }
                    }
                }
            }finally{draftWings=original.plan;previewParking=null;}
            if(number<0)return false;
            draftWings=winner;RememberDesign(original);DisplayDesign();pinnedBay=number;
            WingNote($"Usable {prior.usable} → {best} · {loss} bays lost · Cost {quote-oldCost:+0;-0;0} · Staff, capacity and painted trees kept");
            return true;
        }
        void GardenTools(){
            float x=W-485,y=H-526;
            if(!Placing){x=(W-369)*.5f-224;y=H-192;}
            var access=DraftAccess();
            if(access!=null&&access.bays.Count>access.usable){
                LotCard(R(x,y-39,454,39));
                Txt(R(x+10,y-36,270,31),$"{access.usable} of {access.bays.Count} bays connected · Undo to revert",13,Gold);
                if(LotTab(R(x+287,y-35,160,31),"Try a driveway")&&!TryDriveway())
                    WingNote("No clear aisle fits. Move a row or free grass at the curb.");
            }
            LotCard(R(x,y,454,42));
            if(LotTab(R(x+6,y+5,134,32),"Save planting"))SaveGarden();
            for(int j=0;j<2;j++){
                var r=R(x+145+153*j,y+5,149,32);
                string name=j==0?"Stamp":"Mirror";
                if(r.Contains(mouseUI)){
                    int count=StampGarden(j==1,false,out int blocked);
                    name=$"{count} fit · {blocked} skipped";
                }
                if(LotTab(r,name)&&StampGarden(j==1,true,out _)==0)WingNote("No open matching grass or no saved planting");
            }
        }
        void FillOpen(){
            var before=Design;
            var grid=SiteBase(draftWings);
            for(int z=0;z<16;z++)for(int x=0;x<16;x++)
                if(grid[x,z]!=SiteUse.Building)PaintCell(ref grid,x,z);
            grid.floors=(byte)paintFloors;
            if(grid.Same(SiteBase(draftWings)))return;
            draftWings.site=grid;
            RememberDesign(before);DisplayDesign();
        }
        void OrientParking(byte direction){
            var before=Design;
            var grid=SiteBase(draftWings);
            if(grid.parkingAngle==direction)return;
            grid.parkingAngle=direction;
            draftWings.site=grid;
            RememberDesign(before);DisplayDesign();
        }
        void PaintHeight(int change){
            paintFloors=Clamp(paintFloors+change,MinStoreys,MaxStoreys);
            if(!draftWings.HandDrawn&&draftWings.site.Units==0)return;
            var before=Design;draftWings.site.floors=(byte)paintFloors;
            RememberDesign(before);DisplayDesign();
        }
        void RefreshPaintHeight(){
            if(draftWings.site.Active)paintFloors=draftWings.site.floors;
        }
        static Color32 SurfaceTint(SiteUse use){
            switch(use){
                case SiteUse.Building:return Solid(0xfffcf1);
                case SiteUse.Parking:return Solid(0x566774);
                case SiteUse.Grass:return Solid(0x8ebf6b);
                default:return Solid(0xe8c496);
            }
        }
        void CursorBox(Vector2Int cell,out Vector2Int lo,out Vector2Int hi){
            lo=hi=cell;
            if(rectanglePaint && PaintingSite){
                lo=Vector2Int.Min(startCell,cell);
                hi=Vector2Int.Max(startCell,cell);
            }
            hi+=Vector2Int.one;
        }
        void DrawSiteCursor(){
            if(Event.current.type!=EventType.Repaint || cam.WorldToScreenPoint(draft.Center).z<=0)return;
            if(Placing&&plantTool!=PlantChoice.Auto){
                var grid=draftWings.site;var rotation=DesignRotation;var extent=DesignSize;
                for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                    var plant=grid.At(x,z);
                    if(plant!=PlantChoice.Tree&&plant!=PlantChoice.Shrub)continue;
                    var root=draft.Center+rotation*new Vector3((x-7.5f)*(extent.x-2)/16,.36f,(z-7.5f)*(extent.y-2)/16);
                    var pos=Project(root);
                    float radius=Clamp((Project(root+cam.transform.right*Min(extent.x-2,extent.y-2)/32)-pos).magnitude,3,12);
                    if(plant==PlantChoice.Shrub)radius*=.65f;
                    int v=grid.Variety(x,z);
                    Fill(R(pos.x-radius,pos.y-radius,radius*2,radius*2),Ink,radius);
                    radius-=1;
                    Fill(R(pos.x-radius,pos.y-radius,radius*2,radius*2),Solid(v==1?0x338869:v==2?0x96bd58:v==3?0xd68651:0x58ac80),radius);
                }
            }
            if(diagnostic&&!PaintingSite)return;
            var cell=PaintingSite?lastCell:paintDiagram.Contains(mouseUI)?DiagramCell(mouseUI):MapCell(Input.mousePosition);
            if(!OnSite(cell))return;
            CursorBox(cell,out var lo,out var hi);
            var q=DesignRotation;var size=DesignSize;
            var center=draft.Center;
            var parent=cell/BrushScale;
            int n=PaintSize;
            float y=Placing?.32f:draftWings.site.Units>0 && draftWings.site[parent.x,parent.y]==SiteUse.Building?draftWings.site.floors*FloorPitch+.25f:.15f;
            Vector2 Point(int x,int z)=>Project(center+q*new Vector3((x-n/2)*(size.x-2)/n,y,(z-n/2)*(size.y-2)/n));
            var a=Point(lo.x,lo.y);var b=Point(lo.x,hi.y);var c=Point(hi.x,hi.y);var d=Point(hi.x,lo.y);
            bool blocked=BlockedCell(cell/BrushScale);
            void Segment(Vector2 p,Vector2 end){
                DesignLine(p,end,5,Ink);DesignLine(p,end,2.7f,blocked?Rose:Mint);
            }
            Segment(a,b);Segment(b,c);Segment(c,d);Segment(d,a);
        }
        void DrawGroundDiagram(Rect box,SiteGrid grid,bool showWings){
            var garden=PlantingShell();
            float dx=box.width/16,dz=box.height/16;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(DraftParcel?.Editable(x,z)==false)continue;
                int part=garden!=null?(OpenGarden(garden,x,z)?-1:0):draftWings.Owner(x,z);
                if(part>=0 && !showWings)continue;
                var r=R(box.x+x*dx,box.yMax-(z+1)*dz,dx,dz);
                if(part>=0){
                    Fill(r,Soft);continue;
                }
                var use=grid[x,z];
                if(use==SiteUse.Building&&grid.FootprintMask(x,z)!=15){
                    Fill(r,SurfaceTint(SiteUse.Grass));
                    for(int v=0;v<2;v++)for(int u=0;u<2;u++)if(grid.BuiltAt(2*x+u,2*z+v))
                        Fill(R(r.x+u*dx/2,r.y+(1-v)*dz/2,dx/2,dz/2),SurfaceTint(use));
                }else Fill(r,SurfaceTint(use));
                var plant=grid.At(x,z);
                if(plant==PlantChoice.Tree||plant==PlantChoice.Shrub){
                    float radius=Min(dx,dz)*(plant==PlantChoice.Tree?.38f:.28f);
                    Fill(R(r.center.x-radius,r.center.y-radius,2*radius,2*radius),plant==PlantChoice.Tree?Solid(0x195644):Solid(0x56732f),radius);
                }
                if(use==SiteUse.Parking && dx>8 && dz>8)
                    Fill(R(r.x+2,r.y+2,1.3f,r.height-4),Solid(0xcfe9ff,185));
            }
            if(!showWings)return;
            if(BrushScale==2)for(int k=1;k<32;k+=2){
                var subline=Solid(0x0c2835,44);
                Fill(R(box.x+k*dx*.5f-.5f,box.y,1,box.height),subline);
                Fill(R(box.x,box.y+k*dz*.5f-.5f,box.width,1),subline);
            }
            for(int k=1;k<16;k++){
                var line=Solid(0x0c2835,k%4==0?(byte)102:(byte)65);
                Fill(R(box.x+k*dx-.5f,box.y,1,box.height),line);
                Fill(R(box.x,box.y+k*dz-.5f,box.width,1),line);
            }
            for(int i=0;i<draftWings.Count;i++){
                var w=draftWings[i];
                var bounds=R(box.x+w.x*dx+1,box.yMax-w.Back*dz+1,w.w*dx-2,w.d*dz-2);
                Fill(bounds,Soft,3);
                Fill(R(bounds.x+1.5f,bounds.y+1.5f,bounds.width-3,bounds.height-3),White,2);
                Txt(bounds,WingName(i)+(bounds.width>63?" · "+w.floors+"F":""),13,Ink,true,1);
            }
            var cell=PaintingSite?lastCell:DiagramCell(mouseUI);
            if(!OnSite(cell) && !diagnostic && !OverHud(Input.mousePosition))cell=MapCell(Input.mousePosition);
            if(!OnSite(cell))return;
            CursorBox(cell,out var lo,out var hi);
            dx/=BrushScale;dz/=BrushScale;
            float x0=box.x+lo.x*dx,z0=box.yMax-hi.y*dz;
            float span=(hi.x-lo.x)*dx,run=(hi.y-lo.y)*dz;
            var tint=BlockedCell(cell/BrushScale)?Rose:White;
            Fill(R(x0,z0,span,2),tint);Fill(R(x0,z0+run-2,span,2),tint);
            Fill(R(x0,z0,2,run),tint);Fill(R(x0+span-2,z0,2,run),tint);
        }
        ParkingLot previewParking;
        ParkingLot DraftAccess(){
            if(PaintingSite)return null;
            var t=DraftFacingTile();t.wings=draftWings;
            if(!Placing)t.shellSetback=keepShell?t.ExistingSetback:(byte)0;
            if(!Placing||paintingRow)t.retainShell=keepShell;
            int front=Placing?pendingParcel?.street??(t.kind==Kind.Homes?
                HomeFronts.Street(tiles,selected,draft):sim.SiteFront(draft)):sim.Frontage(selected);
            var shape=DraftParcel;
            int yaw=DesignYaw;
            if(previewParking==null || previewParking.id!=selected || !previewParking.Matches(front,yaw,t,shape))
                previewParking=new ParkingLot(selected,t,front,yaw,shape);
            return previewParking;
        }
        static string AccessHint(ParkingLot lot){
            if(lot==null)return null;
            if(lot.front<0)return "Connect the lot to a street.";
            if(lot.fromStreet==null)return "Clear the path from curb to door.";
            if(lot.noDrive>0&&!lot.driveway)return "Pave a driveway to the curb.";
            if(lot.noDrive>0)return "Widen or reconnect the marked aisles.";
            if(lot.noWalk>0)return "Clear a path from parking to the door.";
            return null;
        }
        int pinnedBay=-1;
        void BaySection(ParkingLot prior,ParkingLot revised){
            int n=revised.bays.Count;
            if(n==0){Txt(R(35,518,275,26),"Paint parking to inspect a bay",13,Gold);return;}
            if(pinnedBay>=n)pinnedBay=-1;
            int step=LotTab(R(35,517,38,28),"‹",false)?-1:LotTab(R(270,517,38,28),"›",false)?1:0;
            if(step!=0)pinnedBay=(pinnedBay<0?(step<0?n-1:0):(pinnedBay+n+step)%n);
            if(LotTab(R(79,517,185,28),pinnedBay<0?"Pin first bay":$"Bay {pinnedBay+1} / {n}  ·  Unpin",pinnedBay>=0))pinnedBay=pinnedBay<0?0:-1;
            if(pinnedBay<0){Txt(R(35,551,275,26),AccessHint(revised)??"Gold drive   ·   Mint walk to door",13,Gold);return;}
            var bay=revised.bays[pinnedBay];
            string status=bay.drive==null?"Drive blocked":bay.walk==null?"Walk blocked":"Connected";
            if(prior!=null)foreach(var visit in prior.stays)
                if(visit.bay?.number==bay.number&&visit.Here(localTime*60)){status+="  ·  occupied now";break;}
            Txt(R(35,547,275,23),status,13,bay.Accessible?Mint:Rose,true);
            Fill(R(36,573,270,1),Muted);
            void Profile(ParkingPath path,float start,Color color){
                if(path==null)return;
                Vector2 Pt(int i)=>new(start+132f*i/Max(1,path.points.Count-1),575-Clamp(path.points[i].y,-4,0)*6);
                for(int i=1;i<path.points.Count;i++)DesignLine(Pt(i-1),Pt(i),3,color);
            }
            Profile(bay.drive,37,Gold);Profile(bay.walk,169,Mint);
            string line=bay.drive!=null&&bay.drive.Last.y<0?"Drive below grade   ·   Lift to door":"Drive   ·   Walk to door";
            if(prior!=null)foreach(var visit in prior.searches)if(!visit.Missed){
                line=$"Overflow   ·   #{visit.lot.id}   ·   {Money(visit.lot.fee)}";break;
            }
            ParkingVisit next=null;
            if(prior!=null&&bay.Accessible&&prior.Matches(revised.front,revised.yaw,DesignTile,DraftParcel)&&DesignTile.wings.Same(draftWings))
                foreach(var visit in prior.stays)
                    if(visit.bay?.number==bay.number&&visit.arrival>localTime*60&&(next==null||visit.arrival<next.arrival))next=visit;
            Txt(R(35,606,next==null?275:184,24),line,12,White);
            if(next!=null&&LotTab(R(222,604,87,27),"Watch"))WatchParking(next,true);
        }
        void AccessMarkers(){
            var lot=DraftAccess();
            if(lot==null)return;
            void Mark(Vector3 world,bool clear){
                if(cam.WorldToScreenPoint(world).z<=0)return;
                var p=Project(world+Vector3.up*.32f);
                Fill(R(p.x-7,p.y-7,14,14),Ink,7);
                if(clear)Fill(R(p.x-4,p.y-4,8,8),Mint,4);
                else for(int k=-1;k<=1;k+=2){
                    var d=new Vector2(3.4f,k*3.4f);
                    DesignLine(p-d,p+d,2.4f,Rose);
                }
            }
            int nearest=-1;float gap=float.MaxValue;
            for(int i=0;i<lot.bays.Count;i++){
                var bay=lot.bays[i];
                if(!bay.Accessible)Mark(bay.position,false);
                float d=(Project(bay.position)-mouseUI).sqrMagnitude;
                if(d<gap){gap=d;nearest=i;}
            }
            if(pinnedBay>=0&&pinnedBay<lot.bays.Count)nearest=pinnedBay;
            if(nearest>=0&&siteTool==SiteUse.Parking){
                var bay=lot.bays[nearest];
                void Trace(ParkingPath path,Color color){
                    if(path==null)return;
                    Vector2 At(Vector3 p)=>Project(new Vector3(p.x,.6f,p.z));
                    for(int i=1;i<path.points.Count;i++)DesignLine(At(path.points[i-1]),At(path.points[i]),3,color);
                }
                Trace(bay.drive,Gold);Trace(bay.walk,Mint);Mark(bay.position,bay.Accessible);
            }
            Mark(lot.entrance,lot.fromStreet!=null);
        }
        void AccessStrip(float x,float y){
            var lot=DraftAccess();
            Fill(R(x,y,440,60),Recess,8);
            if(lot==null){Txt(R(x,y,440,60),"Release to check access",14,Muted,true,1);return;}
            bool door=lot.fromStreet!=null;
            int blocked=lot.bays.Count-lot.usable;
            Txt(R(x+12,y+3,208,27),door?"Entrance connected":"Entrance blocked",15,door?Mint:Rose,true);
            Txt(R(x+213,y+3,215,27),$"{lot.usable} usable  /  {lot.bays.Count} bays",15,blocked>0?Gold:Mint,true,2);
            string drive=lot.driveway?"aisle blocked":"no curb access";
            string reason=lot.noDrive>0?$"{drive} ({lot.noDrive})":"";
            if(lot.noWalk>0)reason+=(reason.Length>0?"  ·  ":"")+$"no path to door ({lot.noWalk})";
            Txt(R(x+12,y+29,416,25),blocked>0?$"Bay access   ·   {reason}":"Physical access only   ·   Availability depends on demand.",13,Muted);
        }
        void PaintSheet(float x,float y){
            var grid=SiteBase(draftWings);
            var size=DesignSize;
            int count=ParkingRows.Count(grid,size.x,size.y);
            var access=DraftAccess();
            int blocked=access==null?0:access.bays.Count-access.usable;
            string status=blocked==0?count+(count==1?" parking space":" parking spaces"):count+" bays  ·  "+blocked+" blocked";
            if(!Placing){
                Txt(R(x,y,143,26),DesignTile.parcel.Active?DesignTile.LandSize:draft.Dimensions+" lot",14,Muted,true);
                Txt(R(x+115,y,196,26),status,14,blocked>0?Gold:White,true,2);
            }
            var board=Placing?R(x,y,202,202):R(x,y+31,311,250);
            Fill(board,Recess,9);
            float factor=Min((board.width-14)/size.x,(board.height-14)/size.y);
            float w=Max(112,size.x*factor),d=Max(112,size.y*factor);
            paintDiagram=R(board.center.x-w/2,board.center.y-d/2,w,d);
            if(Event.current.type==EventType.Repaint){
                DrawGroundDiagram(paintDiagram,grid,true);
                if(blocked>0)foreach(var b in access.bays)if(!b.Accessible){
                    float u=paintDiagram.center.x+b.local.x*w/(size.x-2);
                    float v=paintDiagram.center.y-b.local.y*d/(size.y-2);
                    Fill(R(u-2.5f,v-2.5f,5,5),Rose,3);
                }
            }
            if(Action(paintDiagram))StartStroke(DiagramCell(mouseUI),true);
            if(Placing)x+=216;
            else y+=291;
            float width=Placing?224:311;
            void Swatch(float left,float top,SiteUse use){
                var r=R(left,top,(width-8)/2,36);
                bool active=plantTool==PlantChoice.Auto&&siteTool==use;
                SelectionMark(r,active);
                Fill(R(left+10,top+10,16,16),SurfaceTint(use),4);
                Txt(R(left+33,top,r.width-33,36),use.ToString(),14,active?Mint:White,true);
                if(Action(r,use==SiteUse.Grass?"Restore automatic planting on grass":use.ToString())){plantTool=PlantChoice.Auto;siteTool=use;hintUntil=0;if(use==SiteUse.Building)keepShell=false;DisplayDesign();}
            }
            float right=x+(width+8)/2;
            Swatch(x,y,SiteUse.Building);Swatch(right,y,SiteUse.Parking);
            Swatch(x,y+42,SiteUse.Grass);Swatch(right,y+42,SiteUse.Paving);
            y+=90;
            float brushWidth=Placing?59:81,rectWidth=Placing?86:112;
            float fillLeft=brushWidth+rectWidth+8;
            if(LotTab(R(x,y,brushWidth,33),"Brush",!rectanglePaint))rectanglePaint=false;
            if(LotTab(R(x+brushWidth+4,y,rectWidth,33),"Rectangle",rectanglePaint))rectanglePaint=true;
            if(LotTab(R(x+fillLeft,y,width-fillLeft,33),"Fill open",false,"Fill all ground outside buildings"))FillOpen();
            y+=37;
            float spanPlant=(width-8)/3;
            for(int i=0;i<3;i++){
                var item=(PlantChoice)(i+1);
                if(LotTab(R(x+i*(spanPlant+4),y+38,spanPlant,29),i==0?"Trees":i==1?"Shrubs":"Erase",plantTool==item,
                    i==2?"Clear planting and keep the lawn":"Paint on open grass")){
                    plantTool=item;hintUntil=0;DisplayDesign();
                }
            }
            if(plantTool==PlantChoice.Tree||plantTool==PlantChoice.Shrub){
                var options=plantTool==PlantChoice.Tree?canopy:bushes;
                for(int i=0;i<4;i++)if(LotTab(R(x+i*width/4,y+3,width/4-3,30),options[i],plantVariety==i))plantVariety=i;
            }else if(plantTool==PlantChoice.Clear)Txt(R(x,y,width,36),"Remove plants from grass.",13,Mint);
            else if(siteTool==SiteUse.Building){
                if(LotTab(R(x,y,width-114,34),finePaint?"Fine · 32×32":"Grid · 16×16",finePaint,"Switch building grid"))ToggleDetail();
                if(Button(R(x+width-110,y+1,34,34),"−"))PaintHeight(-1);
                Txt(R(x+width-76,y,42,34),paintFloors.ToString(),17,Mint,true,1);
                if(Button(R(x+width-34,y+1,34,34),"+"))PaintHeight(1);
            }else if(siteTool==SiteUse.Parking){
                Txt(R(x,y,50,37),"Rows",13,White,true);
                float span=(width-47)/3;
                for(byte i=0;i<3;i++)
                    if(LotTab(R(x+47+i*span,y+1,span-2,34),i==0?"Auto":i==1?"Across":"Along",grid.parkingAngle==i))OrientParking(i);
            }else if(DetailBrush){
                if(LotTab(R(x,y,width,34),finePaint?"Fine erase · 32×32":"Erase · 16×16",finePaint))ToggleDetail();
            }else Txt(R(x,y,width,37),"Fill open keeps buildings in place.",13,Muted);
        }
    }
}
