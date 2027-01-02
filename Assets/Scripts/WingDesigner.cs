using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        enum Grip { None, Body, Left, Right, Front, Back, Diagram, Floors, MapPaint, PlanPaint }
        struct DesignState
        {
            public WingPlan plan;
            public int active;
            public byte turns;
            public bool shell;
        }
        WingPlan draftWings;
        bool designMode;
        bool Designing=>Editing && designMode;
        int activeWing;
        readonly List<DesignState> designUndo=new List<DesignState>();
        readonly List<DesignState> designRedo=new List<DesignState>();
        DesignState originalDesign,dragStart;
        Grip dragPart;
        Vector2 dragOrigin;
        float dragPlane;
        Rect diagram,slider;
        string wingHint;
        float hintUntil;
        bool planView;
        DesignState Design=>new DesignState{plan=draftWings,active=activeWing,turns=draftTurns,shell=keepShell};
        Tile DraftFacingTile(){
            var t=draft.SizeTile(DesignTile,selected);
            t.turns=draftTurns;return t;
        }
        int DesignYaw=>DesignTile.parcel.Active?DesignTile.parcel.yaw:view.LotFacing(selected,DraftFacingTile());
        Quaternion DesignRotation=>Quaternion.Euler(0,DesignYaw,0);
        Vector2 DesignSize=>DesignTile.parcel.Active?new Vector2(DesignTile.parcel.Width,DesignTile.parcel.Depth):DesignYaw%180==0?new Vector2(draft.Width*16,draft.Depth*16):new Vector2(draft.Depth*16,draft.Width*16);
        float FloorPitch=>WingPlan.Pitch(DesignTile.kind);
        Vector2 UIPosition(Vector3 screen)=>new Vector2(screen.x,Screen.height-screen.y)/scale;
        static string WingName(int i)=>((char)('A'+i)).ToString();

        bool keepShell;
        void StartDesigner(bool? paint=null){
            originalView=false;pinnedBay=-1;
            if(!Editing || Architecture.Outdoor(DesignTile))return;
            keepShell=(!Placing||paintingRow)&&DraftParcel?.Envelope(DesignTile)!=null;
            var t=Proposal(draft,out _,out _);
            draftWings=WingPlan.From(t);
            if(Placing)draftWings.site=SiteBase(draftWings);
            designMode=true;activeWing=0;planView=Placing;
            paintSite=draftWings.HandDrawn||(paint ?? (Placing||DraftParcel?.painted==true));
            finePaint=draftWings.HandDrawn;rectanglePaint=!Placing;plantTool=PlantChoice.Auto;siteTool=SiteUse.Building;
            paintFloors=MinStoreys;RefreshPaintHeight();
            anchor=hover=-1;dragPart=Grip.None;wingHint=null;
            originalDesign=Design;
            scoredPlan=null;
            initialScore=Placing?DraftScore():tiles[selected].siteScore;
            designUndo.Clear();designRedo.Clear();
            Preview();FrameDesign();
        }
        void FrameDesign(){
            goalAngle=DesignYaw+(planView?0:-28);
            goalTilt=planView?83:43;
            FitDesign();
        }
        void FitDesign(){
            var size=DesignSize;
            float height=Placing && paintSite?0:draftWings.Tallest*FloorPitch;
            float span=Max(size.x,size.y);
            goalDistance=Max(49,planView?span*2.38f+height:span*2.64f+height*1.55f);
            goal=draft.Center+Vector3.up*(height*(planView?.14f:.43f))+
                 Quaternion.Euler(0,goalAngle,0)*Vector3.right*(goalDistance*(Placing&&paintSite?.18f:.135f));
        }
        void WingNote(string message){
            wingHint=message;hintUntil=Time.unscaledTime+2;
        }
        void DisplayDesign(){
            originalView=false;
            // Keep mesh changes independent of the large city overlay and of
            // billing. The full site validation is repeated when applying.
            var t=Proposal(draft,out price,out problem);
            if(Placing && paintSite){
                view.ShowDraft(selected,t,groundOnly:true,outline:pendingParcel);
                if(pendingParcel!=null&&(pendingParcel.painted||paintingRow))view.ShowPlan(draft,t,pinInk,true,parcels:new[]{pendingParcel},fine:BrushScale==2,editFootprint:!keepShell);
                else view.ShowPlan(draft,t,pinInk,true,fine:BrushScale==2);
                return;
            }
            view.HidePlan();
            view.ShowDraft(selected,t,outline:pendingParcel);
        }
        void SetDesign(DesignState state){
            draftWings=state.plan;activeWing=state.active;draftTurns=state.turns;keepShell=state.shell;
            if(draftWings.HandDrawn){paintSite=true;finePaint=true;}
            RefreshPaintHeight();
            DisplayDesign();
        }
        void RememberDesign(DesignState before){
            if(before.plan.Same(draftWings) && before.turns==draftTurns)return;
            if(designUndo.Count==80)designUndo.RemoveAt(0);
            designUndo.Add(before);designRedo.Clear();
            if(before.plan.Tallest!=draftWings.Tallest)FitDesign();
        }
        void RecallDesign(bool redo=false){
            if(dragPart!=Grip.None){EndGrip(true);return;}
            var source=redo?designRedo:designUndo;
            if(source.Count==0)return;
            (redo?designUndo:designRedo).Add(Design);
            var state=source[source.Count-1];source.RemoveAt(source.Count-1);
            SetDesign(state);FitDesign();
        }
        int MinStoreys=>Max(1,(int)DesignTile.rules.minFloors);
        int MaxStoreys=>DesignTile.rules.Planned?DesignTile.rules.maxFloors:BuildingWing.MaxFloors;
        void DrawWholeBuilding(bool blank){
            if(!Zoned(DesignTile.kind))return;
            EndGrip(true);
            var before=Design;
            int floors=Clamp(Max(paintFloors,draftWings.Tallest),MinStoreys,MaxStoreys);
            draftWings=draftWings.PaintBuilding(blank,floors);
            keepShell=false;activeWing=0;paintFloors=floors;paintSite=finePaint=true;
            plantTool=PlantChoice.Auto;siteTool=SiteUse.Building;hintUntil=0;
            if(ZonePainting)dockBrush=0;
            RememberDesign(before);DisplayDesign();
        }
        void WholeBuildingBar(float x,float y,bool compact){
            if(!paintSite||!Zoned(DesignTile.kind))return;
            JadePanel(R(x,y,compact?416:222,43),15);
            if(!draftWings.HandDrawn){
                if(LotTab(R(x+6,y+5,91,33),"Edit all",false,"Convert all wings to one paintable footprint at the tallest height")){
                    DrawWholeBuilding(false);return;
                }
            }else Txt(R(x+6,y+5,91,33),"All cells",13,Mint,true,1);
            if(LotTab(R(x+100,y+5,116,33),"Start blank",false,"Clear this draft, including parking and planting. Undo restores it.")){
                DrawWholeBuilding(true);return;
            }
            if(!compact)return;
            if(draftWings.HandDrawn){
                if(LotTab(R(x+227,y+5,36,33),"−"))PaintHeight(-1);
                Txt(R(x+264,y+5,108,33),paintFloors+(paintFloors==1?" floor":" floors"),14,White,true,1);
                if(LotTab(R(x+373,y+5,36,33),"+"))PaintHeight(1);
            }else Txt(R(x+221,y+5,188,33),"Main building locked",13,JadeLight,false,1);
        }
        void AddWing(){
            var before=Design;
            if(!draftWings.Add(activeWing)){WingNote("Shrink a wing to make more room.");return;}
            activeWing=draftWings.Count-1;
            var added=draftWings[activeWing];
            added.floors=Max(MinStoreys,added.floors);
            draftWings[activeWing]=added;
            if(draftWings.site.Active)draftWings.site.ClearUnder(draftWings[activeWing]);
            if(DraftParcel?.FitsPlan(draftWings)==false){SetDesign(before);WingNote("No clear space for this wing.");return;}
            RememberDesign(before);DisplayDesign();
        }
        void RemoveWing(){
            if(draftWings.Count<=1)return;
            var before=Design;
            draftWings.Remove(activeWing);activeWing=Min(activeWing,draftWings.Count-1);
            RememberDesign(before);DisplayDesign();
        }
        void SetWing(BuildingWing next){
            next.floors=Clamp(next.floors,MinStoreys,MaxStoreys);
            if(next.Code==draftWings[activeWing].Code)return;
            if(!draftWings.Allows(activeWing,next)){
                if(dragPart==Grip.None)WingNote("Move the wing or clear space first.");
                return;
            }
            var before=Design;
            draftWings[activeWing]=next;
            if(draftWings.site.Active){
                // A moving wing displaces only what is beneath the final drop.
                if(dragPart!=Grip.None)draftWings.site=dragStart.plan.site;
                draftWings.site.ClearUnder(next);
            }
            if(DraftParcel?.FitsPlan(draftWings)==false){draftWings=before.plan;WingNote("Keep the wing inside and the door clear.");return;}
            if(dragPart==Grip.None)RememberDesign(before);
            DisplayDesign();
        }
        void StepWing(int axis,int change){
            var r=draftWings[activeWing];
            if(axis==0)r.floors=Clamp(r.floors+change,1,BuildingWing.MaxFloors);
            else if(axis==1){
                r.w=Clamp(r.w+change,3,16);r.x=Min(r.x,16-r.w);
                if(!draftWings.Allows(activeWing,r) && change>0)r.x--;
            }else{
                r.d=Clamp(r.d+change,3,16);r.z=Min(r.z,16-r.d);
                if(!draftWings.Allows(activeWing,r) && change>0)r.z--;
            }
            SetWing(r);
        }
        void BeginGrip(Grip part,int index,Vector2 start,float height=0){
            activeWing=index;dragPart=part;dragStart=Design;dragOrigin=start;dragPlane=height;
        }
        void EndGrip(bool cancel){
            if(dragPart==Grip.None)return;
            dragPart=Grip.None;
            if(cancel)SetDesign(dragStart);else RememberDesign(dragStart);
        }
        Vector2 PlanPoint(Vector2 ui)=>new Vector2((ui.x-diagram.x)/diagram.width*16,(diagram.yMax-ui.y)/diagram.height*16);
        Vector2 LocalPoint(Ray ray,float height){
            var p=ray.GetPoint((height-ray.origin.y)/Min(-.001f,ray.direction.y));
            var local=Quaternion.Inverse(DesignRotation)*(p-draft.Center);
            var size=DesignSize;
            return new Vector2(local.x*16/(size.x-2),local.z*16/(size.y-2));
        }
        Vector3 RoofPoint(int index,Grip point){
            var size=DesignSize;
            var w=draftWings[index];var r=w.Rect(size.x,size.y);
            return draft.Center+DesignRotation*new Vector3(point==Grip.Left?r.xMin:point==Grip.Right?r.xMax:r.center.x,
                w.floors*FloorPitch+.32f,point==Grip.Front?r.yMin:point==Grip.Back?r.yMax:r.center.y);
        }
        Vector2 Project(Vector3 p)=>UIPosition(cam.WorldToScreenPoint(p));
        bool GrabBuilding(Ray ray,Vector2 ui){
            // Test the handles first, then each volume at its own height.
            for(Grip g=Grip.Left;g<=Grip.Back;g++){
                var p=RoofPoint(activeWing,g);
                if((Project(p)-ui).sqrMagnitude>12*12)continue;
                BeginGrip(g,activeWing,LocalPoint(ray,p.y),p.y);return true;
            }
            float best=float.PositiveInfinity;
            var size=DesignSize;
            var inv=Quaternion.Inverse(DesignRotation);
            var local=new Ray(inv*(ray.origin-draft.Center),inv*ray.direction);
            int picked=-1;
            for(int i=0;i<draftWings.Count;i++){
                var w=draftWings[i];var r=w.Rect(size.x,size.y);
                float h=w.floors*FloorPitch;
                var bounds=new Bounds(new Vector3(r.center.x,h*.5f,r.center.y),new Vector3(r.width,h+.8f,r.height));
                if(bounds.IntersectRay(local,out float hit) && hit<best){best=hit;picked=i;}
            }
            if(picked<0)return false;
            float y=ray.GetPoint(best).y;
            BeginGrip(Grip.Body,picked,LocalPoint(ray,y),y);
            return true;
        }
        void DragTo(Vector2 point){
            var r=dragStart.plan[activeWing];
            int dx=RoundToInt(point.x-dragOrigin.x),dz=RoundToInt(point.y-dragOrigin.y);
            switch(dragPart){
                case Grip.Left:dx=Clamp(dx,-r.x,r.w-3);r.x+=dx;r.w-=dx;break;
                case Grip.Right:r.w=Clamp(r.w+dx,3,16-r.x);break;
                case Grip.Front:dz=Clamp(dz,-r.z,r.d-3);r.z+=dz;r.d-=dz;break;
                case Grip.Back:r.d=Clamp(r.d+dz,3,16-r.z);break;
                default:
                    r.x=Clamp(r.x+dx,0,16-r.w);r.z=Clamp(r.z+dz,0,16-r.d);
                    break;
            }
            if(!draftWings.Allows(activeWing,r)){
                // Keep the nearest legal edge under the cursor, including
                // fast drags that skipped across several grid lines in a frame.
                var best=draftWings[activeWing];
                float dist=float.PositiveInfinity;
                bool moving=dragPart==Grip.Body || dragPart==Grip.Diagram;
                for(int i=0;i<=16;i++)for(int j=0;j<=(moving?16:0);j++){
                    var test=r;
                    if(moving){test.x=i;test.z=j;}
                    else if(dragPart==Grip.Left){test.w=r.Right-i;test.x=i;}
                    else if(dragPart==Grip.Right)test.w=i;
                    else if(dragPart==Grip.Front){test.d=r.Back-i;test.z=i;}
                    else test.d=i;
                    if(!draftWings.Allows(activeWing,test))continue;
                    float score=(test.x-r.x)*(test.x-r.x)+(test.z-r.z)*(test.z-r.z)+Abs(test.d-r.d)+Abs(test.w-r.w);
                    if(score<dist){best=test;dist=score;}
                }
                r=best;
            }
            SetWing(r);
        }
        void SlideFloors(float x){
            var r=draftWings[activeWing];
            r.floors=RoundToInt(Lerp(MinStoreys,MaxStoreys,InverseLerp(slider.x,slider.xMax,x)));
            int was=draftWings.Tallest;
            SetWing(r);
            // Keep a tall proposal in view during a slider sweep. A map drag
            // keeps its camera fixed so the roof cannot slide under the cursor.
            if(was!=draftWings.Tallest)FitDesign();
        }
        bool ControlDesigner(Vector3 mouse,bool over){
            if(dragPart!=Grip.None){
                if(Input.GetMouseButtonDown(1)){EndGrip(true);return true;}
                if(PaintingSite){
                    if(dragPart==Grip.PlanPaint)Stroke(DiagramCell(UIPosition(mouse)));
                    else if(!over)Stroke(MapCell(mouse));
                }
                else if(dragPart==Grip.Floors)SlideFloors(UIPosition(mouse).x);
                else DragTo(dragPart==Grip.Diagram?PlanPoint(UIPosition(mouse)):LocalPoint(cam.ScreenPointToRay(mouse),dragPlane));
                bool allowCamera=dragPart==Grip.Floors;
                if(Input.GetMouseButtonUp(0) || !Input.GetMouseButton(0))EndGrip(false);
                return !allowCamera;
            }
            if(!over && !orbit && !moving && Input.GetMouseButtonDown(0)){
                // Freeze camera interpolation for a stable drag plane.
                goal=focus;goalAngle=angle;goalTilt=tilt;goalDistance=distance;
                if(paintSite){
                    if(StartStroke(MapCell(mouse),false))return true;
                }else if(GrabBuilding(cam.ScreenPointToRay(mouse),UIPosition(mouse)))return true;
                moving=true; // pan from bare ground while the left button is held
                return true;
            }
            if(moving && !Input.GetMouseButton(0) && !Input.GetMouseButton(2))moving=false;
            return false;
        }
    }
}
