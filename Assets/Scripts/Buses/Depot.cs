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
        internal bool AccessibleDepot(int id){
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
            Card(R(x-16,y,395,384));
            Txt(R(x,y+9,282,38),"Bus depot",21,White,true);
            if(Sym(R(x+322,y+12,34,34),24,"Close")){PickTool(0);return;}
            y+=56;
            if(place)FootprintPicker(x,ref y,354);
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
                Stat("Street access",buses.AccessibleDepot(id)?"Connected":"Missing",buses.AccessibleDepot(id)?Mint:Rose);
                if(Button(R(x,y+6,354,37),wallet.MunicipalFleet?"Municipal fleet   ·   Switch to contracted":"Contracted fleet   ·   Use depots",wallet.MunicipalFleet)){
                    wallet.MunicipalFleet=!wallet.MunicipalFleet;
                    buses.Refresh();InvalidateDailyRoutes();sim.Refresh();traffic.Refresh();RefreshMap();
                }
                Txt(R(x,y+46,354,24),"One contracted bus per active line. Extra vehicles",13,Muted);
                Txt(R(x,y+67,354,24),"use available depot space in line order.",13,Muted);
                if(Button(R(x,y+96,354,34),"Manage lines"))Open(Panel.Buses);
            }
        }
    }
}
