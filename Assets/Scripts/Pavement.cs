using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void Furnish(int id,uint items){
            if(dayQueued)throw new System.InvalidOperationException("Finish the active day before editing the pavement");
            var road=map[id];road.furniture=items;map[id]=road;
            Tiles[id].furniture=items;
        }
    }

    // Store portable slot numbers rather than world coordinates. The same
    // curve evaluation feeds placement, district rendering and saved streets.
    internal static class Pavement
    {
        internal static byte Read(uint items,int slot)=>(byte)(items>>(slot*4)&15);
        internal static uint Write(uint items,int slot,byte item)=>(items&~(15u<<(slot*4)))|((uint)item<<(slot*4));
        internal static bool Valid(uint items){
            for(int k=0;k<8;k++){
                int f=Read(items,k);
                if(f!=0&&((f&7)==0||(f&7)==Streets.Parking))return false;
            }
            return true;
        }
        internal static int Blocked(in Tile t,int mask){
            int first=mask==5?2:4;
            return ((t.furniture&65535)!=0?first:0)|((t.furniture>>16)!=0?mask==5?8:1:0);
        }
        static int Bays(in Tile t)=>Curves.Curved(t)?Clamp(FloorToInt(Curves.Length(t)/4.25f),0,4):4;
        internal static bool Position(Tile[] map,int id,in Tile t,int slot,out Vector3 pos,out float yaw){
            pos=Vector3.zero;yaw=0;
            if(t.kind!=Kind.Road||t.land!=Land.Plain||t.mapped||Bay.Protected(id)||(uint)slot>=8)return false;
            int mask=Streets.Links(map,id%N,id/N);
            bool curve=Curves.Curved(t);
            int n=Bays(t);
            if((slot&3)>=n||(!curve&&mask!=5&&mask!=10))return false;
            float u=((slot&3)+.5f)/n;
            Vector3 dir;
            if(curve)Curves.PavementAxis(t,u,out pos,out dir);
            else{
                dir=mask==5?Vector3.forward:Vector3.right;
                pos=Pos(id%N,id/N)+dir*(Size*(u-.5f));
            }
            if(slot>=4)dir=-dir;
            yaw=Atan2(dir.x,dir.z)*Rad2Deg;
            pos+=Vector3.Cross(Vector3.up,dir)*(t.lanes!=0?t.RoadWidth*.5f-.69f:curve?6.48f:7.05f);
            return true;
        }
        internal static bool Free(Tile[] map,int id,in Tile t,int slot){
            if(t.busMask!=0||t.metroStop||t.Median!=0||t.metroWorks!=0)return false;
            int x=id%N,z=id/N,mask=Streets.Links(map,x,z);
            int drives=Streets.Driveways(map,x,z);
            if(Curves.Curved(t))return drives==0&&!Streets.Intersection(mask)&&(slot&3)<Bays(t);
            if(mask!=5&&mask!=10)return false;
            int bit=mask==5?(slot<4?2:8):(slot<4?4:1);
            return (drives&bit)==0;
        }
        internal static bool Fits(Tile[] map,int id,in Tile t){
            for(int j=0;j<8;j++)if(Read(t.furniture,j)!=0&&!Free(map,id,t,j))return false;
            return true;
        }
        internal static void Item(Geo g,Vector3 pos,float yaw,byte value,uint key){
            var origin=g.origin;float turn=g.yaw;
            g.origin=pos;g.yaw=yaw+((value&8)!=0?180:0);
            byte kind=(byte)(value&7);
            if(kind==Streets.Trees)MappedArt.TreeBed(g,new Vector3(0,.073f,0),4.82f,3.15f,key);
            else Streets.StreetItem(g,kind,new Vector3(0,.08f,0),key);
            g.origin=origin;g.yaw=turn;
        }
        internal static void Draw(Geo g,Tile[] map,int id){
            ref var t=ref map[id];
            for(int i=0;i<8;i++){
                byte item=Read(t.furniture,i);
                if(item==0||!Free(map,id,t,i)||!Position(map,id,t,i,out var p,out float yaw))continue;
                if(!g.low||(item&7)==Streets.Trees)Item(g,p,yaw,item,(uint)(id*8+i));
            }
        }
    }

    public sealed partial class HarborView
    {
        internal void PreviewItem(int id,int slot,byte item,bool remove){
            EnsurePlan();
            planRenderer.sharedMaterial=material;
            var g=studyGeo;
            g.Clear();g.low=false;g.origin=Vector3.zero;g.yaw=0;g.scale=Vector3.one;
            if(!Pavement.Position(map,id,map[id],slot,out var pos,out float yaw))return;
            g.origin=pos;g.yaw=yaw;
            g.Box(0,.145f,0,1.46f,.055f,3.14f,Geo.C(remove?0xf48063:0x54ecc3));
            if(!remove)Pavement.Item(g,pos+Vector3.up*.13f,yaw,item,(uint)(id*8+slot));
            g.Write(planMesh);planRenderer.enabled=true;
        }
    }

    public sealed partial class Mayor
    {
        bool singleItem,flipItem;
        bool PlacingItem=>singleItem&&tool==1;
        byte pickedItem=Streets.Benches;
        int itemSlot=-1;
        static readonly int[] ItemCosts={0,18,0,15,24,12,14,9};
        static readonly string[] ItemNames={"Remove","Tree","","Bench","Lamp","Planter","Bike rack","Bin"};
        byte ItemValue=>pickedItem==0?(byte)0:(byte)(pickedItem|(flipItem?8:0));
        string ItemHint=>pickedItem==0?"Remove this item":ItemNames[pickedItem]+"   ·   "+Money(price);
        bool AimItem(Vector3 point){
            if(!PlacingItem||hover<0)return false;
            int id=hover,slot=-1;
            float best=3.5f*3.5f;
            int x=id%N,z=id/N;
            for(int a=x-1;a<=x+1;a++)for(int b=z-1;b<=z+1;b++){
                if(!Inside(a,b))continue;
                int candidate=Index(a,b);
                if(tiles[candidate].kind!=Kind.Road)continue;
                for(int j=0;j<8;j++){
                    if(!Pavement.Position(tiles,candidate,tiles[candidate],j,out var p,out _))continue;
                    float dist=(p-point).sqrMagnitude;
                    if(dist>=best)continue;
                    best=dist;slot=j;id=candidate;
                }
            }
            hover=id;bool change=slot!=itemSlot;itemSlot=slot;return change;
        }
        void PreviewFurniture(){
            if(hover<0)return;
            ref var tile=ref tiles[hover];
            price=ItemCosts[pickedItem];
            if(itemSlot<0||!Pavement.Position(tiles,hover,tile,itemSlot,out _,out _))
                problem="Point at an open sidewalk";
            else{
                byte prior=Pavement.Read(tile.furniture,itemSlot);
                if(pickedItem==0&&prior==0)problem="Choose a placed item";
                else if(pickedItem!=0&&!Pavement.Free(tiles,hover,tile,itemSlot))problem="Keep crossings, stops and access clear";
                else if(pickedItem!=0&&prior!=0){
                    if((prior&7)!=pickedItem)problem="Remove the existing item first";
                    else if(prior==ItemValue)problem="Already placed here";
                    else price=0;
                }
                if(price>wallet.Money)problem="Insufficient funds";
                if(problem==null)view.PreviewItem(hover,itemSlot,ItemValue,pickedItem==0);
            }
            if(problem!=null)preview[hover]=Solid(0xff7866,100);
        }
        void PlaceFurniture(){
            Preview();
            if(hover<0||problem!=null){Notify(problem??"Choose a sidewalk");return;}
            ref var road=ref tiles[hover];
            var edit=new Edit{price=price,itemRoad=hover,priorItems=road.furniture};
            sim.Furnish(hover,Pavement.Write(road.furniture,itemSlot,ItemValue));
            wallet.Money-=price;Record(edit);view.Changed();view.HidePlan();PlayBuild();
        }
        void ItemInstructions(float x,float y){
            Txt(R(x,y+99,346,30),"INDIVIDUAL PLACEMENT",13,Gold,true);
            Fill(R(x,y+145,346,165),Recess,9);
            if(pickedItem!=0&&Event.current.type==EventType.Repaint)
                GUI.DrawTexture(R(x+5,y+154,148,148),cards.Furniture(pickedItem),ScaleMode.ScaleToFit,true);
            Txt(R(x+157,y+172,188,34),ItemNames[pickedItem],20,White,true);
            Txt(R(x+157,y+211,180,29),pickedItem==0?"Select a placed item":Money(ItemCosts[pickedItem])+" each",15,Mint,true);
            if(pickedItem!=0&&Button(R(x+157,y+252,156,35),flipItem?"Face street":"Face building",flipItem)){flipItem=!flipItem;Preview();}
            Txt(R(x,y+332,345,27),"Click on either sidewalk to place one item.",14,White,true);
            Txt(R(x,y+368,345,26),"Mint marks the exact position on the pavement.",13,Pearl);
            Txt(R(x,y+398,345,26),"Stops, crossings and driveways stay clear.",13,Pearl);
            Txt(R(x,y+428,345,26),"Select Remove to clear a single item.",13,Pearl);
            Txt(R(x,y+458,345,26),"Use Undo to recover the previous placement.",13,Pearl);
            if(Button(R(x,y+528,346,43),"Back to street design")){singleItem=streetPalette=false;Preview();}
        }
    }
}
