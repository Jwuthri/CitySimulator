using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CityState
    {
        public bool MunicipalFleet;
    }
    public sealed partial class BusNetwork
    {
        public int DepotCapacity { get; private set; }
        int spareCoaches;
        internal bool YardAccess(int street){
            if(!ValidRoad(street)||tiles[street].roundabout)return false;
            for(int dir=0;dir<4;dir++){
                int other=street+(dir==0?1:dir==1?N:dir==2?-1:-N);
                if(Abs(street%N-other%N)<=1&&ValidRoad(other)&&TraceLoop(new[]{street,other},2))return true;
            }
            return false;
        }
        internal bool AccessibleDepot(int id){
            if(tiles[id].parcel.Active)return YardAccess(tiles[id].parcel.street);
            var box=Footprint.At(id,tiles[id]);
            for(int side=0;side<4;side++)if(Deck.Front(tiles,box,side*90)>=0)return true;
            return false;
        }
    }
    internal readonly partial struct Lot
    {
        internal void BusDepot(Tile t,float w,float d){
            Top(0,.071f,0,w-.15f,d-.15f,Lead);
            float h=d>.1f?Min(6,d*.36f):4;
            if(!Modules(t,0,d*.18f,w*.9f,d*.53f,1,h,true))
                B(0,h/2,d*.18f,w*.9f,h,d*.53f,Stone);
            float front=-d*.085f;
            B(0,h*.71f,front-.17f,6.84f,1.26f,.42f,Pine);
            if(Fine)StoreSign(0,h*.71f,front-.41f,"BUS DEPOT",.16f);
            for(int i=0;i<t.Depth;i++){
                float z=front-3.45f-i*5;
                if(z<-d*.5f+1.8f)break;
                ParkService(12,-w*.5f+6,z,90);
                if(w>26)ParkService(11,w*.5f-6,z,90);
                Top(0,.105f,z-1.74f,w-.8f,.12f,Gold);
            }
        }
    }
    public sealed partial class Mayor
    {
        bool placeDepot;
        void DepotPanel(int id){
            bool place=id<0;
            float x=place?40:W-412,y=102;
            Card(R(x-16,y,395,place?438:404));
            Txt(R(x,y+9,282,38),"Bus depot",21,White,true);
            if(Sym(R(x+322,y+12,34,34),24,"Close")){PickTool(0);return;}
            y+=56;
            if(place){
                if(LotTab(R(x,y,171,33),"Rectangle",!freeShape)&&freeShape)ToggleServiceShape();
                if(LotTab(R(x+179,y,175,33),"Draw yard",freeShape)&&!freeShape)ToggleServiceShape();
                y+=39;
                if(!freeShape)FootprintPicker(x,ref y,354);
                else{
                    Txt(R(x,y,354,26),"Trace the street edge first, then close the yard.",14,Pearl);
                    Txt(R(x,y+29,354,26),"Allow 28 m of paving in front of the office.",14,Muted);
                    if(frontParcels.Count==1){
                        var yard=frontParcels[0].YardPlan(Choice());
                        Txt(R(x,y+76,354,28),Output(yard)+"   ·   "+Money(Catalog.Price(yard)),16,Mint,true);
                    }
                    return;
                }
            }
            var t=place?Choice():tiles[id];
            int provided=0,needed=0;
            foreach(var line in buses.Lines){provided+=line.Fleet;needed+=line.Requested;}
            void Stat(string label,string value,Color tone){
                Txt(R(x,y,224,29),label,14,Pearl);Txt(R(x+168,y,186,29),value,15,tone,true,2);y+=31;
            }
            Stat("This site",Catalog.DepotSlots(t)+" spaces",Mint);
            Stat("All connected depots",buses.DepotCapacity+" spaces",White);
            Stat("Dispatched / requested",provided+" / "+needed,provided<needed?Rose:Mint);
            Stat("Monthly upkeep",Money(Catalog.Upkeep(t)),Gold);
            if(place){
                Stat("Construction",Money(Catalog.Price(t)),Gold);
                Txt(R(x,y+7,355,30),"Place next to a road, then inspect to assign buses.",14,White,true);
            }else{
                if(Event.current.type==EventType.Repaint&&buses.yardRoutes.TryGetValue(id,out var path)){
                    var yard=new DepotYard(t);
                    var gate=t.parcel.Center+Quaternion.Euler(0,t.parcel.yaw,0)*new Vector3(yard.gate,0,-t.parcel.Depth*.5f+6);
                    var last=cam.WorldToScreenPoint(gate);
                    for(int j=0;j<=path.Length;j++){
                        int cell=path[j%path.Length];
                        var next=cam.WorldToScreenPoint(Pos(cell%N,cell/N)+Vector3.up*.5f);
                        if(last.z>0&&next.z>0)DesignLine(UIPosition(last),UIPosition(next),3,Mint);
                        last=next;
                    }
                }
                bool linked=buses.AccessibleDepot(id);
                Stat("Street access",linked?t.parcel.Active?$"{buses.AssignedAt(id)} dispatched":"Connected":"Missing",linked?Mint:Rose);
                if(Button(R(x,y+6,354,37),wallet.MunicipalFleet?"Municipal fleet   ·   Switch to contracted":"Contracted fleet   ·   Use depots",wallet.MunicipalFleet)){
                    wallet.MunicipalFleet=!wallet.MunicipalFleet;
                    buses.Refresh();InvalidateDailyRoutes();sim.Refresh();traffic.Refresh();RefreshMap();
                }
                Txt(R(x,y+46,354,24),"One contracted bus per line. Surveyed depots",13,Muted);
                Txt(R(x,y+67,354,24),"need a return route to the first stop.",13,Muted);
                if(t.parcel.Active&&Button(R(x,y+138,354,34),"Remodel yard")){BeginRenovation();StartDesigner();return;}
                if(Button(R(x,y+96,354,34),"Manage lines"))Open(Panel.Buses);
            }
        }
    }
}
