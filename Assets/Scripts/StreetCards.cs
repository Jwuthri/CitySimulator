using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        const float AddressWidth=332,AddressHeight=323;
        bool cardsOpen,returnToCards;
        int addressTab,dragCard=-1;
        Vector2 dragOffset;
        Rect addressRosterKey;
        readonly Vector2[] cardPos=new Vector2[2];
        readonly bool[] placedCard=new bool[2];
        static readonly string[] addressTabs={"Today","Activity","Access"};
        bool CardLot(int id)=>(uint)id<Count&&tiles[id].kind>=Kind.Homes&&tiles[id].kind!=Kind.Parking&&tiles[id].lotParent==0&&!Catalog.ForSale(tiles[id]);
        bool ShowingCards=>cardsOpen&&CityBarVisible&&panel==Panel.Inspect&&detail<0&&CardLot(selected);
        void StreetCard(int id){
            InspectLot(id);
            cardsOpen=CityBarVisible&&panel==Panel.Inspect&&CardLot(selected);
            openIssues=null;
        }
        void ResetCards(){
            cardsOpen=returnToCards=placedCard[0]=placedCard[1]=false;
            addressTab=0;dragCard=-1;
        }
        void CardLayer(Layer mode){
            Open(Panel.Layers);
            extraLayers=mode>=Layer.Employment;
            layer=mode;RefreshMap();
        }
        void DragAddress(Vector3 mouse){
            if(dragCard<0)return;
            if(!ShowingCards||!Input.GetMouseButton(0)||hideUI||dockMenu>=0||demandPinned){dragCard=-1;return;}
            cardPos[dragCard]=new Vector2(mouse.x,Screen.height-mouse.y)/scale-dragOffset;
            placedCard[dragCard]=true;
        }
        Rect AddressRect(int slot,int lot){
            var p=cam.WorldToScreenPoint(SearchPosition(lot));
            float px=p.x/scale,py=H-p.y/scale;
            bool pair=compareLot>=0&&compareLot!=selected;
            var at=placedCard[slot]?cardPos[slot]:pair?new Vector2(slot==1?22:W-AddressWidth-22,H*.24f):
                p.z<=0?new Vector2(W-AddressWidth-22,91):
                new Vector2(px+AddressWidth+54<W?px+35:px-AddressWidth-35,py-48);
            float low=BarTop-AddressHeight-(layer==Layer.Natural?14:108);
            at.x=Clamp(at.x,15,W-AddressWidth-15);
            at.y=Clamp(at.y,80,low);
            if(placedCard[slot])cardPos[slot]=at;
            return R(at.x,at.y,AddressWidth,AddressHeight);
        }
        void AddressAnchor(Rect box,int id,Color ink){
            if(Event.current.type!=EventType.Repaint)return;
            var p=cam.WorldToScreenPoint(SearchPosition(id));
            var end=new Vector2(p.x/scale,H-p.y/scale);
            if(p.z<=0||box.Contains(end)||end.x<5||end.x>W-5||end.y<55||end.y>BarTop-7)return;
            var start=new Vector2(Clamp(end.x,box.xMin+5,box.xMax-5),Clamp(end.y,box.yMin+6,box.yMax-6));
            var edge=Solid(0x0f2b37,176);
            DesignLine(start,end,3.8f,edge);DesignLine(start,end,1.65f,ink);
            Fill(R(end.x-7,end.y-7,14,14),edge,7);
            Fill(R(end.x-4.5f,end.y-4.5f,9,9),ink,5);
        }
        void AddressCards(){
            if(!CardLot(compareLot))compareLot=-1;
            bool pair=compareLot>=0&&compareLot!=selected;
            var main=AddressRect(0,selected);
            if(pair){
                var other=AddressRect(1,compareLot);
                if(other.Overlaps(main)){
                    // Keep both toolbars reachable even on the smallest canvas.
                    if(dragCard==1||dragCard<0&&placedCard[1]&&!placedCard[0]){
                        main.x=other.center.x<W/2?W-AddressWidth-15:15;
                        if(placedCard[0])cardPos[0]=main.position;
                    }else{
                        other.x=main.center.x<W/2?W-AddressWidth-15:15;
                        if(placedCard[1])cardPos[1]=other.position;
                    }
                }
                AddressAnchor(other,compareLot,Gold);
                AddressAnchor(main,selected,Mint);
                AddressCard(other,1,compareLot);
                if(!ShowingCards)return;
            }
            else AddressAnchor(main,selected,compareLot==selected?Gold:Mint);
            AddressCard(main,0,selected);
        }

        // A straight-line comparison from the building to a scheduled
        // stop. A route on the opposite shore can still be a long walk.
        (int line,int stop,int metres) NearbyTransit(int id){
            var center=Footprint.At(id,tiles[id]).Center;
            int line=-1,stop=-1;float best=float.PositiveInfinity;
            for(int i=0;i<Passengers.Services;i++){
                var service=passengers.lines[i];
                if(service==null||service.fleet<=0||service.stops.Length!=StopCount(i))continue;
                for(int k=0;k<service.stops.Length;k++){
                    int cell=service.stops[k];if((uint)cell>=Count)continue;
                    var delta=Pos(cell%N,cell/N)-center;delta.y=0;
                    float d=delta.sqrMagnitude;
                    if(d>=best)continue;
                    line=i;stop=k;best=d;
                }
            }
            return (line,stop,line<0?0:RoundToInt(Sqrt(best)));
        }
        (string title,string hint,Layer map) CardReason(int id,Tile t,Operations r){
            if(t.build>0)return ($"Opens in {t.build} construction days","Check the construction pipeline",Layer.Zones);
            if(!t.connected)return ("No street access","Connect the entrance to a public street",Layer.Traffic);
            if(!t.power)return ("No power at this address","Check local generation and connections",Layer.Power);
            if(!t.water)return ("No water at this address","Check supply on this network",Layer.Water);
            if(r.Bankrupt)return ("Business closed","New management on day "+r.ClosedUntil,Layer.Employment);
            if(r.Kind==Kind.Shops&&r.ClosingMinute<=r.OpeningMinute)
                return ("Shop closed today",r.Crew.Hired>0?"All staff are absent":"Hire staff to open the shop",Layer.Employment);
            if(r.TurnedAway>0)return ($"{r.TurnedAway} pupils without seats","Check teacher cover or add places",Layer.Education);
            if(r.Crew.Vacancies>0)return ($"{r.Crew.Hired} of {r.Crew.Positions} jobs filled",r.ManualHiring?"Review manual hiring in the staff roster":"Check local labor supply and pay",Layer.Employment);
            if(r.Shortfall>0&&r.Kind==Kind.Shops)return ($"{r.Delivered} of {r.Requested} goods supplied","Check sourcing and delivery routes",Layer.Duration);
            if(Zoned(t.kind)&&!t.mapped){
                switch(sim.NextLevel(id,out int demand)){
                    case Growth.Mood:return ($"Mood {t.mood}%   /   60% to grow","Check noise and nearby industrial sites",Layer.Noise);
                    case Growth.Demand:return ($"Demand {demand}%   /   30% to grow","Review competing sites before zoning",Layer.Zones);
                    case Growth.Occupancy:return ($"Occupancy {100*t.people/Max(1,Catalog.Capacity(t))}%   /   70% to grow","Review jobs and street connections",Layer.Employment);
                    case Growth.Limit:return (GrowthReason(id,t),"Check nearby sites and zoning limits",Layer.Zones);
                    case Growth.Age:return ($"Age {t.age} days   /   {40+25*t.level} to grow","Review the next development check",Layer.Zones);
                    case Growth.Reserve:
                        sim.SiteSupply(t.group,out int power,out int water);
                        return power<=0?($"Power reserve {power}   /   needs 1","Add generation to this network",Layer.Power):
                            ($"Water reserve {water}   /   needs 1","Increase supply on this network",Layer.Water);
                }
            }
            return ("Road, water and power connected","Compare nearby sites on the map",Layer.Value);
        }
        void AddressCard(Rect box,int slot,int lot){
            bool pinned=compareLot==lot;
            var t=tiles[lot];var report=sim.Report(lot);
            float x=box.x+15,y=box.y;
            var ink=pinned?Gold:Mint;
            LotCard(box);
            Fill(R(x,y+17,7,7),ink,4);
            bool retail=t.kind==Kind.Shops&&t.level>0&&t.build==0&&!t.mapped&&!CityPlaces.DiningLot(lot,t)&&
                !Catalog.Office(t)&&(t.parcel.Active||t.design==0&&!Architecture.CustomModel(t));
            string title=retail?Lot.TradeName(t,StyleSeed(lot%N,lot/N))+"   /   Shops":LotTitle(lot);
            Txt(R(x+15,y+4,197,28),title,16,White,true);
            Txt(R(x,y+29,208,20),(pinned?"PINNED":"SELECTED")+"    /    "+Location(lot),11,ink,true);
            if(Action(R(x-8,y,211,51),"Drag to move this card")){
                dragCard=slot;dragOffset=mouseUI-box.position;
            }
            if(Button(R(x+205,y+10,60,33),pinned?"Unpin":"Pin",pinned)){
                compareLot=pinned?-1:lot;
                if(!pinned){cardPos[1]=box.position;placedCard[1]=placedCard[0];placedCard[0]=false;}
                return;
            }
            if(Sym(R(x+269,y+10,33,33),24,"Close")){
                if(slot==1)compareLot=-1;else Close();
                return;
            }
            for(int j=0;j<3;j++)if(LotTab(R(x+j*102,y+56,98,30),addressTabs[j],addressTab==j))addressTab=j;
            void Row(int n,string title,string value,bool warn=false){
                float top=y+90+n*25;
                Txt(R(x,top,146,25),title,13,Pearl);
                Txt(R(x+146,top,156,25),value,13,warn?Gold:White,true,2);
            }
            bool RosterRow(bool jobs,string title){
                string count=jobs?$"{report.Crew.Hired} / {report.Crew.Positions}":$"{t.people} / {Catalog.Capacity(t)}";
                bool vacant=jobs&&report.Crew.Vacancies>0;
                if(jobs?report.Crew.Positions==0:t.people==0){
                    Row(0,title,count,vacant);
                    return false;
                }
                var row=R(x-3,y+88,308,27);
                if(slot==0)addressRosterKey=row;
                Fill(row,row.Contains(mouseUI)?HoverHarbor:Recess,5);
                Txt(R(x+6,y+89,146,25),title,13,Pearl);
                Txt(R(x+146,y+89,132,25),count,13,vacant?Gold:White,true,2);
                Txt(R(x+282,y+88,16,26),"›",18,Mint,true);
                if(!Action(row,jobs?"View staff roster":"View residents"))return false;
                if(lot!=selected)InspectLot(lot);
                ListOccupants(jobs);
                return true;
            }
            bool home=t.kind==Kind.Homes,shop=report.Kind==Kind.Shops;
            if(addressTab==0){
                if(RosterRow(!home,home?"Residents":"Staff"))return;
                Row(1,"Land value",t.value+" / 100");
                Row(2,"Height",RoundToInt(view.heights[lot])+" m");
                Row(3,"Building",t.mapped?"Surveyed":Architecture.RegionalHome(t,Bay.World)?"Regional":t.parcel.Active?"Parcel":"Level "+t.level);
            }else if(addressTab==1){
                if(home&&!Catalog.Mixed(t)){
                    Row(0,"Homes occupied",sim.Property(lot).Households.ToString()+" households");
                    Row(1,"Mood",t.mood+"%");Row(2,"Park access",t.park?"Yes":"No",!t.park);
                    Row(3,"School access",t.education?"Yes":"No",!t.education);
                }else{
                    if(RosterRow(true,shop&&report.Today.Absent>0?$"Staff · {report.Today.Absent} absent":"Staff hired"))return;
                    if(shop){
                        bool trading=t.connected&&t.power&&t.water&&!report.Bankrupt&&report.ClosingMinute>report.OpeningMinute;
                        Row(1,"Shop hours",trading?ClockText(report.OpeningMinute)+" – "+ClockText(report.ClosingMinute):"Closed today",!trading);
                    }else Row(1,"Absent today",report.Today.Absent.ToString());
                    Row(2,t.kind==Kind.School?"Enrolled":t.kind==Kind.Clinic?"Cases":"Customers", (t.kind==Kind.School?report.Enrollment:t.kind==Kind.Clinic?report.Today.Cases:report.Today.Customers).ToString("N0"));
                    Row(3,shop?"Items supplied":"Daily revenue",shop?$"{report.Delivered} / {report.Requested}":"$"+report.Today.Revenue.ToString("N0"),shop&&report.Shortfall>0);
                }
            }else{
                Row(0,"Road",t.connected?"Connected":"No access",!t.connected);
                Row(1,"Power",t.power?"Supplied":"Outage",!t.power);
                Row(2,"Water",t.water?"Supplied":"Outage",!t.water);
                var transit=NearbyTransit(lot);
                if(transit.line<0)Row(3,"Nearest stop","No service",true);
                else{
                    var stop=R(x-3,y+165,308,25);
                    Fill(stop,stop.Contains(mouseUI)?HoverHarbor:Recess,5);
                    Txt(R(x+6,y+165,130,25),"Nearest stop",13,Pearl);
                    Txt(R(x+120,y+165,162,25),LineCode(transit.line)+" · "+transit.metres.ToString("N0")+" m",13,White,true,2);
                    Txt(R(x+285,y+163,16,26),"›",18,Mint,true);
                    if(Action(stop,"Straight-line distance   ·   Open line at stop "+(transit.stop+1))){
                        VisitQueue(transit.line,transit.stop);return;
                    }
                }
            }
            var reason=CardReason(lot,t,report);
            var note=R(x-3,y+196,308,58);
            Fill(note,note.Contains(mouseUI)?HoverHarbor:Recess,7);
            Txt(R(x+7,y+199,269,26),reason.title,14,ink,true);
            Txt(R(x+7,y+223,278,25),reason.hint,12,Pearl);
            Txt(R(x+282,y+208,16,28),"›",20,Mint,true);
            if(Action(note,"Show "+Layers[(int)reason.map])){CardLayer(reason.map);return;}
            if(Button(R(x,y+268,87,37),"Locate"))GoToLot(lot,Max(96,view.heights[lot]*3));
            if(Button(R(x+93,y+268,120,37),"Employment")){CardLayer(Layer.Employment);return;}
            if(Button(R(x+219,y+268,83,37),"Details")){
                if(lot!=selected)InspectLot(lot);
                cardsOpen=false;profile=ProfilePage.Summary;
            }
        }
    }
}
