using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CityState
    {
        public float parkingThrough;
        public int parkingIncome;
    }

    public sealed partial class Mayor
    {
        int parkFloors=1,parkPrice=2,parkDeck;
        static string Fee(int n)=>n==0?"Free":"$"+n;
        bool ParkingRoad(Footprint box){
            for(int i=0;i<4;i++)if(Deck.Front(tiles,box,i*90)>=0)return true;
            return false;
        }

        // A saved clock watermark handles fast-forward, pauses and reloading
        // without charging the same time interval twice.
        void CollectParking(float end){
            if(traffic==null || end<=wallet.parkingThrough)return;
            int paid=0;
            foreach(var site in traffic.Parking.facilities)
                foreach(var stay in site.stays)
                    if(stay.arrival>=wallet.parkingThrough && stay.arrival<end)paid+=site.fee;
            int receipt=wallet.ApplyCash(paid);wallet.parkingIncome+=receipt;wallet.civicReceipts+=receipt;
            wallet.parkingThrough=end;
        }

        int ParkStep(float x,float y,float w,string label,int n,int low,int high,string text){
            Txt(R(x,y,w-139,34),label,15,White,true);
            if(Button(R(x+w-136,y,34,34),"−"))n=Max(low,n-1);
            Txt(R(x+w-103,y,71,34),text,16,Mint,true,1);
            if(Button(R(x+w-34,y,34,34),"+"))n=Min(high,n+1);
            return n;
        }
        void ParkPicker(){
            if(placeDepot){DepotPanel(-1);return;}
            float x=42,y=100;
            Card(R(22,y,394,386));
            Txt(R(x,y+12,290,34),"Public parking",21,White,true);
            if(Sym(R(x+322,y+11,34,34),24,"Cancel")){PickTool(0);return;}
            int old=parkFloors;
            void Preset(int slot,string label,int decks){
                if(Button(R(x+slot*90,y+57,84,38),label,parkFloors==decks))parkFloors=decks;
            }
            Preset(0,"Surface",1);Preset(1,"2 decks",2);Preset(2,"4 decks",4);Preset(3,"8 decks",8);
            parkFloors=ParkStep(x,y+107,354,"Floors",parkFloors,1,8,parkFloors.ToString());
            parkPrice=ParkStep(x,y+151,354,"Price per visit",parkPrice,0,30,Fee(parkPrice));
            if(old!=parkFloors)Preview();
            y+=200;FootprintPicker(x,ref y,354);
            var t=Choice();
            Txt(R(x,y,190,30),"$"+Catalog.Price(t).ToString("N0")+" to build",17,Gold,true);
            Txt(R(x+188,y,166,30),t.Area*(t.decks==1?6:3)*t.decks+" spaces",16,Mint,true,2);
            Txt(R(x,y+31,354,20),"$"+Catalog.Upkeep(t)+" monthly upkeep   ·   10 road tiles of reach",13,Muted);
            Txt(R(x,y+54,354,20),"Drag beside a road to size the site.",13,White);
        }

        void ParkManager(float x,float y){
            if(Catalog.Depot(tiles[selected])){DepotPanel(selected);return;}
            var site=traffic.Parking.Lot(selected);
            if(site==null||!site.Public)return;
            Tile t=tiles[selected];
            float now=localTime*60;
            int floors=t.decks,used=site.Taken(now);
            parkDeck=Clamp(parkDeck,0,floors-1);
            Card(R(x,y,351,618));x+=22;
            Txt(R(x,y+12,270,36),floors==1?"Public parking lot":"Parking garage",20,White,true);
            if(Sym(R(x+273,y+11,36,36),24,"Close")){Close();return;}
            Txt(R(x,y+57,216,30),used+" / "+site.bays.Count+" occupied",18,Mint,true);
            Txt(R(x+210,y+57,96,30),ClockText((int)now),15,White,true,2);
            Fill(R(x,y+94,306,6),Soft,3);
            if(used>0)Fill(R(x,y+94,306f*used/site.bays.Count,6),Gold,3);
            int onFloor=site.Visitors(now,parkDeck);
            foreach(var v in site.stays)if(v.bay.floor==parkDeck&&v.Here(now))onFloor++;
            parkDeck=ParkStep(x,y+112,306,"Level  ·  "+onFloor+" / "+(site.bays.Count/floors),parkDeck,0,floors-1,(parkDeck+1)+" / "+floors);
            ParkingDiagram(site,R(x,y+156,306,172),now);
            int fans=site.Visitors(now);
            Txt(R(x,y+334,306,24),!site.open?"Connect a road along the site":fans>0?fans+" event visitors   ·   Mint   Free":"Gold   Occupied          Mint   Free",13,site.open?Muted:Rose,true,1);
            int fee=ParkStep(x,y+368,306,"Price per visit",t.parkingFee,0,30,Fee(t.parkingFee));
            int decks=ParkStep(x,y+411,306,"Floors",floors,1,8,floors.ToString());
            if(fee!=t.parkingFee || decks!=floors){
                var next=t;next.parkingFee=(byte)fee;next.decks=(byte)decks;next.design=decks==1?1:2;
                int cost=Max(0,Catalog.Price(next)-Catalog.Price(t));
                if(cost>wallet.Money && cost>0){Notify("Insufficient funds");return;}
                if(decks<floors && OccupiedDeck(site,floors-1,now)){Notify("Wait for the top floor to empty");return;}
                if(decks!=floors)parkDeck=decks-1;
                ChargeSite(Footprint.At(selected,t),selected,next,cost);
                traffic.EnsureDay(FastRouteRevision);
                return;
            }
            Txt(R(x,y+454,306,24),site.stays.Count+" visits today   ·   $"+(site.stays.Count*fee)+" projected",14,Gold,true);
            Txt(R(x,y+480,306,24),"$"+Catalog.Upkeep(t)+" / month   ·   "+(floors==8?"Max floors":"Next floor $"+(t.Area*(floors==1?1380:850)).ToString("N0")),13,Muted);
            if(site.stays.Count>0){
                var arrival=site.Next(now,true,parkDeck);
                var departure=site.Next(now,false,parkDeck);
                if(PrimaryButton(R(x,y+516,148,36),"Watch arrival")){WatchParking(arrival??site.Next(now,true),true);return;}
                if(Button(R(x+158,y+516,148,36),"Watch departure")){WatchParking(departure??site.Next(now,false),false);return;}
            }else Txt(R(x,y+516,306,36),"No resident visits booked",14,Muted,true,1);
            Txt(R(x,y+563,306,30),"City parking receipts   $"+wallet.parkingIncome.ToString("N0"),14,Mint,true);
            static bool OccupiedDeck(ParkingLot lot,int floor,float time)=>lot.Visitors(time,floor)>0||lot.stays.Exists(v=>v.bay.floor==floor&&v.Here(time));
        }
    }
}
