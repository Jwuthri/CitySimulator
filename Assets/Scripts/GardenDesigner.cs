using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool designGarden,gardenRotate,gardenFlip,gardenStroke,gardenDrag;
        int gardenEdit=-1,gardenHot=-1,gardenTool=2,gardenGroup,gardenPage;
        Footprint gardenBox;
        GardenPlan garden,priorGarden,copiedGarden;
        Tile gardenTile;
        readonly List<GardenPlan> gardenUndo=new();
        static readonly string[] GardenGroups={"Ground","Furniture","Fountains","Flowers","Planters","Sculpture","Shrubs","Terrain"};
        static readonly int[] GardenStarts={0,9,18,25,33,44,51,65,71};
        string gardenNote;
        int gardenVisitors,gardenHere;
        int GardenPrice{
            get{
                if(priorGarden==null)return (gardenEdit<0?Catalog.Price(gardenTile)*(garden.traced?garden.UsedLots:gardenBox.Area)/gardenBox.Area:0)+garden.price;
                int charge=priorGarden.border!=garden.border?garden.perimeter*3:Max(0,garden.perimeter-priorGarden.perimeter)*3;
                if(garden.traced){
                    int added=0;
                    for(int i=0;i<gardenBox.Area;i++){
                        int id=gardenBox.Cell(i);
                        if(garden.Includes(id)&&!priorGarden.Includes(id))added++;
                    }
                    charge+=Catalog.Price(gardenTile)*added/gardenBox.Area;
                }
                for(int i=0;i<garden.cells.Length;i++){
                    int key=garden.Item(i);
                    if(GardenPlan.IsTree(key)&&key==priorGarden.Item(i)){
                        if(garden.cells[i]>=128&&priorGarden.cells[i]<128)charge+=12;
                    }else if(key!=priorGarden.Item(i))
                        charge+=GardenPlan.Cost(key)*(GardenPlan.IsTree(key)&&garden.cells[i]>=128?3:1);
                }
                return charge;
            }
        }

        void StartGarden(Footprint box,int edit,GardenPlan outline=null){
            if(!box.Fits||edit>=0&&(box.Address!=edit&&tiles[edit].garden==0||tiles[edit].kind!=Kind.Park||tiles[edit].mapped||
                tiles[edit].build!=0||Catalog.Venue(tiles[edit])||!CanEdit(edit)||view.fair.Has(edit)))return;
            gardenTile=edit<0?new Tile{kind=Kind.Park,level=1,design=9}:tiles[edit];
            gardenTile.design=9;gardenTile.wings=default;gardenTile.rules=default;
            gardenTile=box.SizeTile(gardenTile,edit>=0?edit:outline?.address??box.Address);
            priorGarden=Gardens.For(tiles).Get(gardenTile.garden);
            gardenPan=Vector3.zero;gardenEdit=edit;gardenBox=box;
            garden=outline??(priorGarden==null?GardenPlan.Make(box,0,tiles):CopyGarden(priorGarden));
            if(outline==null&&edit<0&&copiedGarden!=null&&garden.width==copiedGarden.width&&garden.depth==copiedGarden.depth){
                garden=RelocateGarden(copiedGarden,box);
                gardenTile=box.SizeTile(gardenTile,garden.address);
            }
            gardenMode=0;gardenUndo.Clear();gardenHot=-1;gardenStroke=gardenDrag=false;gardenNote=null;
            gardenVisitors=gardenHere=0;
            if(edit>=0)traffic.GardenCount(edit,localTime*60,out gardenVisitors,out gardenHere);
            PickTool(0);panel=Panel.Garden;
            layer=Layer.Natural;RefreshMap();
            goalTilt=tilt=66;goalAngle=angle=0;
            goalDistance=distance=Max(38,Max(box.Width,box.Depth)*29f);
            goal=focus=box.Center-Vector3.right*distance*.142f;
            PlaceCamera();RepaintGarden();
        }
        static GardenPlan RelocateGarden(GardenPlan plan,Footprint box){
            var copy=CopyGarden(plan);
            copy.address=plan.traced?box.Cell(0)+plan.address-plan.origin:box.Address;
            copy.origin=box.Cell(0);
            return copy;
        }
        static GardenPlan CopyGarden(GardenPlan plan){
            var p=new GardenPlan{seed=plan.seed,flags=(byte[])plan.flags?.Clone(),privateGate=plan.privateGate,origin=plan.origin,traced=plan.traced,width=plan.width,depth=plan.depth,address=plan.address,border=plan.border,reversed=(byte[])plan.reversed?.Clone(),cells=(byte[])plan.cells.Clone()};
            p.Analyse();return p;
        }
        void GardenStep(){
            if(gardenUndo.Count>=32)gardenUndo.RemoveAt(0);
            gardenUndo.Add(CopyGarden(garden));
        }
        void GardenBack(){
            if(gardenUndo.Count==0)return;
            garden=gardenUndo[gardenUndo.Count-1];gardenUndo.RemoveAt(gardenUndo.Count-1);
            gardenNote=null;RepaintGarden();
        }
        void RepaintGarden(){
            view.GardenPreview(gardenBox,gardenTile,garden,gardenHot,gardenTool);
        }
        void FinishGarden(bool purchase){
            int cost=GardenPrice;
            if(purchase){
                string error=garden.Error;
                if(garden.traced)error??=ParkClear(garden,gardenEdit);
                else if(gardenEdit<0)error??=CheckSite(gardenBox);
                if(cost>wallet.Money)error="Insufficient funds";
                if(error!=null){gardenNote=error;return;}
            }
            view.HidePlan();view.ClearDraft();
            panel=Panel.None;
            if(purchase){
                garden.Assign(ref gardenTile,Gardens.For(tiles).Add(garden));
                if(gardenEdit<0)gardenTile.build=Catalog.Duration(gardenTile);
                if(garden.traced)ChargeOutline(garden,gardenTile,cost);
                else ChargeSite(gardenBox,garden.address,gardenTile,cost);
                RetireLesson(ParkLesson);
                Notify(gardenEdit<0?"Park commissioned":"Park layout updated");
            }
            garden=null;priorGarden=null;gardenUndo.Clear();
            if(gardenEdit>=0)InspectLot(gardenEdit);
            else PickTool(purchase?0:(int)Kind.Park);
        }
        void RotateGarden(){
            if(gardenRotate&&!GardenPlan.IsTree(gardenTool))gardenFlip=!gardenFlip;
            gardenRotate=!gardenRotate;RepaintGarden();
        }
        void GardenKeys(){
            if(Input.GetKeyDown(KeyCode.Escape)){FinishGarden(false);return;}
            if(Input.GetKeyDown(KeyCode.Z)&&(Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.LeftCommand)))GardenBack();
            if(Input.GetKeyDown(KeyCode.R))RotateGarden();
        }
        void PaintGarden(int cell,int key,bool rotate,int previous=-1){
            if(key==GardenPlan.Gate&&garden.Edge(cell)<0){gardenNote="Place entrances on the outer edge";return;}
            byte packed=(byte)(key+(rotate&&(key>=GardenPlan.First||key==GardenPlan.Tree)?128:0));
            byte reverse=(byte)(gardenFlip&&key>=GardenPlan.First&&key<GardenPlan.Fir?1:0);
            if(garden.cells[cell]==packed&&garden.reversed[cell]==reverse&&previous<0)return;
            if(!gardenStroke)GardenStep();
            gardenStroke=true;gardenNote=null;
            // A swept stroke on a low frame rate must leave connected paths,
            // including when the cursor crosses a corner in a single frame.
            if(previous>=0&&key!=GardenPlan.Gate){
                int from=previous;
                while(from!=cell){
                    int dx=cell%garden.width-from%garden.width,dz=cell/garden.width-from/garden.width;
                    from+=Abs(dx)>Abs(dz)?(dx>0?1:-1):(dz>0?garden.width:-garden.width);
                    garden.cells[from]=packed;garden.reversed[from]=reverse;
                }
            }
            garden.cells[cell]=packed;garden.reversed[cell]=reverse;
            garden.Analyse();RepaintGarden();
        }
        void ControlGarden(Vector3 mouse){
            if(!Input.GetMouseButton(0)&&!Input.GetMouseButton(1))gardenStroke=gardenDrag=false;
            var ui=new Vector2(mouse.x,Screen.height-mouse.y)/Max(scale,.1f);
            if(ui.x<405||ui.y>H-80||ui.y<48||GardenControls.Contains(ui)){gardenStroke=gardenDrag=false;gardenHot=-1;view.MoveBrush(garden,-1,gardenTool);return;}
            if(Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))gardenDrag=true;
            float zoom=Input.mouseScrollDelta.y;
            if(zoom!=0)distance=goalDistance=Clamp(distance*Exp(-zoom*.09f),14,230);
            float delta=(Input.GetKey(KeyCode.E)?1:0)-(Input.GetKey(KeyCode.Q)?1:0);
            angle=goalAngle=angle+delta*Time.unscaledDeltaTime*55;
            var spin=Quaternion.Euler(0,angle,0);
            if(Input.GetKeyDown(KeyCode.Home))gardenPan=Vector3.zero;
            var motion=new Vector3((Input.GetKey(KeyCode.D)?1:0)-(Input.GetKey(KeyCode.A)?1:0),0,
                (Input.GetKey(KeyCode.W)?1:0)-(Input.GetKey(KeyCode.S)?1:0));
            gardenPan=Vector3.ClampMagnitude(gardenPan+spin*motion*distance*Time.unscaledDeltaTime*.48f,Max(gardenBox.Width,gardenBox.Depth)*10);
            goal=focus=gardenBox.Center+gardenPan-spin*Vector3.right*distance*.142f;
            PlaceCamera();
            var ray=cam.ScreenPointToRay(mouse);
            Vector3 p=ray.GetPoint((.11f-ray.origin.y)/ray.direction.y)-gardenBox.Center;
            int x=FloorToInt(p.x/4+garden.width*.5f),z=FloorToInt(p.z/4+garden.depth*.5f);
            int cell=(uint)x<garden.width&&(uint)z<garden.depth?x+z*garden.width:-1;
            int last=gardenHot;
            if(cell!=last){gardenHot=cell;view.MoveBrush(garden,cell,gardenTool);}
            if(gardenMode!=0){
                if(cell>=0&&Input.GetMouseButtonDown(0))FlagGarden(cell);
                return;
            }
            if(gardenDrag&&cell>=0&&(!gardenStroke||last!=cell))
                PaintGarden(cell,Input.GetMouseButton(1)?0:gardenTool,gardenRotate,gardenStroke?last:-1);
        }
        Vector3 gardenPan;
        void GardenHud(){
            const float x=36;
            float y=34;
            GardenAccessPanel();
            Card(R(18,18,369,741));
            Txt(R(x,y,291,34),"Parks & plazas",22,White,true);
            if(Sym(R(x+298,y,34,34),24,"Cancel")){FinishGarden(false);return;}
            Txt(R(x,y+37,326,24),gardenBox.Width*16+" × "+gardenBox.Depth*16+" m    /    "+(garden.active*16).ToString("N0")+" m² landscaped",14,Muted);
            for(int j=0;j<3;j++)if(Button(R(x+j*112,y+74,106,32),j==0?"Garden":j==1?"Plaza":"Paths only")){
                GardenStep();if(garden.traced)garden.SeedTrail(tiles,j);else garden=GardenPlan.Make(gardenBox,j,tiles);gardenNote=null;RepaintGarden();
            }
            y+=123;
            Txt(R(x,y,329,21),"BOUNDARY    /    EDIT GATES ON THE RIGHT",12,Gold,true);
            for(int n=0;n<2;n++)if(Button(R(x+n*291,y+29,39,34),n==0?"‹":"›")){
                GardenStep();garden.border=(garden.border+GardenPlan.Edges.Length+(n==0?-1:1))%GardenPlan.Edges.Length;
                garden.Analyse();RepaintGarden();
            }
            Txt(R(x+44,y+29,239,34),GardenPlan.EdgeLabels[garden.border],16,Mint,true,1);
            y+=81;
            for(int j=0;j<GardenGroups.Length;j++){
                float span=84;
                if(Button(R(x+(j<4?j:j-4)*span,y+(j<4?0:36),span-5,31),GardenGroups[j],gardenGroup==j)){
                    gardenMode=0;gardenGroup=j;gardenPage=0;gardenTool=GardenStarts[j];gardenFlip=gardenRotate=false;RepaintGarden();
                }
            }
            y+=80;
            int first=GardenStarts[gardenGroup],limit=GardenStarts[gardenGroup+1];
            for(int j=0;j<9;j++){
                int k=first+gardenPage*9+j;
                if(k>=limit)break;
                Rect r=R(x+j%3*112,y+j/3*44,106,39);
                bool active=k==gardenTool;
                SelectionMark(r,active);
                Txt(r,GardenPlan.Names[k],13,active?Mint:White,true,1);
                if(Action(r)){gardenMode=0;gardenTool=k;gardenFlip=gardenRotate=false;RepaintGarden();}
            }
            y+=137;
            if(limit-first>9&&Button(R(x+258,y,72,30),gardenPage==0?"More ›":"‹ Back"))gardenPage=1-gardenPage;
            Txt(R(x,y,252,30),GardenPlan.Names[gardenTool]+"   ·   $"+GardenPlan.Cost(gardenTool)*(GardenPlan.IsTree(gardenTool)&&gardenRotate?3:1),15,Gold,true);
            y+=40;
            if(Button(R(x,y,161,33),GardenPlan.IsTree(gardenTool)?gardenRotate?"Grove of 3   R":"One tree   R":"Rotate   "+((gardenFlip?180:0)+(gardenRotate?90:0))+"°   R",gardenRotate||gardenFlip))RotateGarden();
            if(Button(R(x+169,y,161,33),"Undo stroke"))GardenBack();
            y+=52;
            Txt(R(x,y,215,26),"Park quality",16,White,true);
            Txt(R(x+220,y,110,26),garden.score+" / 100",17,Mint,true,2);
            Fill(R(x,y+32,330,5),Soft,3);
            if(garden.score>0)Fill(R(x,y+32,3.3f*garden.score,5),Mint,3);
            int streetGates=0;
            for(int i=0;i<garden.cells.Length;i++)if(garden.Item(i)==GardenPlan.Gate){
                int street=garden.Road(i);
                if(street>=0&&tiles[street].kind==Kind.Road)streetGates++;
            }
            Txt(R(x,y+44,332,23),streetGates+"/"+garden.gates+" street gates    ·    "+garden.dead+" ends    ·    "+garden.seats+" seat sites",14,streetGates==0?Gold:Pearl);
            Txt(R(x,y+69,332,23),gardenEdit>=0?gardenVisitors+" visits today    ·    "+gardenHere+" here now":
                garden.trees+" trees    ·    "+garden.paths+" path cells    ·    "+(3+garden.score/15)+" tile reach",14,Pearl);
            int total=GardenPrice;
            Txt(R(x,y+101,333,25),gardenNote??garden.Error??(total>wallet.Money?"Insufficient funds":"$"+(2+garden.Upkeep)+" / month    ·    "+Money(wallet.Money-total)+" left"),14,
                gardenNote!=null||garden.Error!=null||total>wallet.Money?Rose:Gold,true);
            if(Button(R(x,y+136,330,43),(gardenEdit<0?"Build park":"Apply changes")+"   ·   "+Money(total),garden.Error==null&&wallet.Money>=total)){
                FinishGarden(true);return;
            }
            float left=416;
            Card(R(left,H-65,W-left-24,45));
            Txt(R(left+8,H-63,W-left-40,41),"Drag to paint    ·    Right-click to erase    ·    WASD move    ·    Q/E orbit    ·    Scroll to zoom    ·    Esc cancel",15,White,true,1);
        }
    }
}
