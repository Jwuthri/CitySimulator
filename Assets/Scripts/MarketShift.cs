using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        int loadIndex,streetTask=-1,curbStart=6,curbEnd=13;
        int selectedStreet=-1;
        bool otherCurb;
        CitySim streetWorld;
        void FreightDesk(float x,float y){
            var r=sim.Report(selected);
            bool factory=r.Kind==Kind.Industry;
            int minute=FloorToInt(localTime*60);
            int count=0,unloaded=0,late=0,first=1440;
            Delivery d=default;
            for(int k=r.FreightHead;k>0;){
                var l=sim.DeliveryAt(k-1);k=factory?l.NextFactory:l.NextShop;
                if(count==loadIndex)d=l;
                count++;first=Min(first,l.Arrival);
                if(l.Arrival<=minute)unloaded+=l.Items;
                if(l.Arrival>=sim.Report(l.Shop).ClosingMinute)late+=l.Items;
            }
            if(loadIndex>=count&&loadIndex>0){loadIndex=0;return;}
            int lost=Max(0,r.Demand-r.Today.Customers);
            void LineAt(int i,string name,string data,bool warn=false){
                float top=y+43+30*i;
                Txt(R(x,top,190,28),name,14,Muted);
                Txt(R(x+190,top,392,28),data,15,warn?Gold:White,true,2);
            }
            Txt(R(x,y,540,32),factory?"Factory   /   Outgoing freight":"Shop   /   Stock and sales",19,White,true);
            if(factory){
                LineAt(0,"Output",r.Delivered+" cases   ·   "+r.LocalCases+" sold locally");
                LineAt(1,"Deliveries",unloaded+" items handed over by "+ClockText(minute));
                LineAt(2,"Trading partners",r.Partners+" shops   ·   "+count+" loads");
            }else{
                LineAt(0,"Opening / imports",$"{r.OpeningStock} on hand   +   {r.Imported} at {ClockText(r.OpeningMinute)}");
                LineAt(1,"Local deliveries",$"{unloaded} / {r.LocalCases*5} items   ·   {late} after hours",late>0);
                LineAt(2,"Shelves at "+ClockText(minute),sim.ShopStock(selected,minute)+" items   ·   Close "+ClockText(r.ClosingMinute));
            }
            LineAt(3,"Day settlement",factory?r.ClosingStock+" cases left":$"{r.Today.Customers} served   ·   {lost} missed   ·   {r.ClosingStock} left",!factory&&lost>0);
            if(count>0){
                if(LotTab(R(x,y+168,55,30),"‹",false))loadIndex=(loadIndex+count-1)%count;
                if(LotTab(R(x+526,y+168,55,30),"›",false))loadIndex=(loadIndex+1)%count;
                Txt(R(x+55,y+168,470,30),$"Load {loadIndex+1}/{count}    {Location(d.Factory)} → {Location(d.Shop)}    {d.Cases} cases · {d.Items} items",14,Mint,true,1);
                Txt(R(x,y+199,582,26),$"{ClockText(d.Departure)} depart   ·   {ClockText(d.Unload)} unload   ·   {ClockText(d.Arrival)} on shelf   ·   {d.Wait} min held",14,Pearl);
            }
            bool empty=r.Crew.Hired==0||r.ClosingMinute<=r.OpeningMinute;
            bool timing=!factory&&lost>0&&(late>0||r.ClosingStock>0&&first>r.OpeningMinute);
            string issue=empty?"No staffed shift":timing?"Late stock cannot recover lost sales":
                r.Shortfall>0?"Insufficient supply":lost>0?"Check shift capacity":"Trading plan";
            int shop=count>0?d.Shop:selected;
            int road=d.Bay>0?d.Bay-1:sim.LoadingPoint(sim.Frontage(shop),out _);
            Txt(R(x,y+230,582,29),issue+(road>=0?"   ·   "+(d.Bay>0?"Reserved curb ":"Receiving street ")+Location(road):"   ·   No truck access"),14,Gold,true);
            bool Link(int n,string value)=>LotTab(R(x+146*n,y+276,143,34),value,false);
            if(count>0&&Link(0,factory?"Receiving door":"Factory")){
                int target=factory?d.Shop:d.Factory;VisitSource(target);serviceTab=5;return;
            }
            if(count>0&&Link(1,minute<d.Unload?"Follow load":"Receiving door")){
                if(minute<d.Unload)WatchFreight(d.Factory,d.Serial);
                else GoToLot(d.Shop,42);
                return;
            }
            if(road>=0&&Link(2,"Curb hours")){OpenStreetTask(road,0);return;}
            if(Link(3,empty?"Staff":timing?"Reschedule":"Supply terms")){
                if(!empty&&timing&&road>=0)OpenStreetTask(road,0);
                else if(empty)ListOccupants(true);else OpenReports();
            }
        }
        bool StreetTools=>panel==Panel.Inspect&&detail<0&&(uint)selected<Count&&tiles[selected].kind==Kind.Road&&liveParis==null&&!InsideView;
        void OpenStreetTask(int id,int tab){
            InspectLot(id);GoToLot(id,110);ResetStreetTask();streetTask=tab;
        }
        void ResetStreetTask(){
            selectedStreet=selected;streetWorld=sim;streetTask=-1;otherCurb=false;ResetSpan();
            var t=tiles[selected];curbStart=t.loadingMate>0?t.loadingStart:6;curbEnd=t.loadingMate>0?t.loadingEnd:13;
        }
        partial void CivilSheet(float x,float y);
        void StreetWorkOutlines(){
            if(streetTask<0||Event.current.type!=EventType.Repaint||selectedStreet!=selected||streetWorld!=sim||!StreetTools)return;
            void Draw(Vector3 a,Vector3 b,Color color,float width=2){
                var p=cam.WorldToScreenPoint(a);var q=cam.WorldToScreenPoint(b);
                if(p.z>0&&q.z>0)DesignLine(new Vector2(p.x/scale,H-p.y/scale),new Vector2(q.x/scale,H-q.y/scale),width,color);
            }
            if(streetTask==2){
                SurveyPads();
                foreach(var pad in pads){
                    var center=Pos(pad.id%N,pad.id/N)+Vector3.up*(earth.Bed(pad.id)+.4f);
                    Vector3 Corner(int k)=>center+new Vector3(k==1||k==2?7:-7,0,k%4>1?7:-7);
                    for(int j=0;j<4;j++)Draw(Corner(j),Corner((j+1)%4),pad.reason==null?Mint:Gold);
                }
            }else if(streetTask==1&&tiles[selected].spanRoot>0){
                int root=tiles[selected].spanRoot-1;
                if((uint)root>=Count)return;
                bool valid=RampPlan(root,tiles[root].raised,rampLots)==null;
                foreach(int id in rampLots){
                    var center=Pos(id%N,id/N)+Vector3.up*.4f;
                    Vector3 Corner(int k)=>center+new Vector3(k==1||k==2?7:-7,0,k>1?7:-7);
                    for(int j=0;j<4;j++)Draw(Corner(j),Corner((j+1)%4),valid?Mint:Gold);
                }
            }else if(streetTask==1&&tiles[selected].spanRoot==0&&spanDraft.Fits(selected)){
                var p=spanDraft;
                string issue=SpanIssue(selected,p,out int conflict);
                Vector3 Guide(int j,int side){
                    var at=p.Position(selected,j,side);
                    if(p.tunnel)at.y=.5f;
                    return at;
                }
                for(int j=-p.radius;j<p.radius;j++){
                    for(int side=-1;side<=1;side+=2)Draw(Guide(j,side*2),Guide(j+1,side*2),Mint);
                    if(issue!=null&&j==conflict)Draw(Guide(j,-2),Guide(j,2),Gold,5);
                }
                if(issue!=null&&conflict==p.radius)Draw(p.Position(selected,p.radius,-2),p.Position(selected,p.radius,2),Gold,5);
            }else if(streetTask==0&&CurbQuote(selected,out int mate,out int heading)==null){
                var q=Quaternion.Euler(0,90*heading,0);
                void BayMark(int id){
                    var p=Pos(id%N,id/N)+q*new Vector3(4.8f,.4f,0);
                    Draw(p+q*Vector3.back*5,p+q*Vector3.forward*5,Gold,5);
                }
                BayMark(selected);BayMark(mate);
            }
        }
        void StreetTasks(){
            if(!StreetTools){selectedStreet=-1;return;}
            if(selectedStreet!=selected||streetWorld!=sim)ResetStreetTask();
            float x=22,y=BarTop-64;
            Card(R(x,y,466,48));
            for(int i=0;i<3;i++)if(LotTab(R(x+7+151*i,y+6,148,35),i==0?"Loading hours":i==1?"Span / tunnel":"Terraced row",streetTask==i)){
                streetTask=streetTask==i?-1:i;return;
            }
            if(streetTask<0)return;
            y-=398;Card(R(x,y,466,390));x+=16;y+=11;
            if(Sym(R(x+400,y,33,32),24,"Cancel preview")){streetTask=-1;return;}
            if(streetTask==0)CurbSheet(x,y);
            else CivilSheet(x,y);
        }
        string CurbQuote(int id,out int mate,out int dir){
            mate=-1;dir=Streets.CurbDirection(tiles,id);
            bool Legal(int at)=> (uint)at<Count&&CurbWindow.Ordinary(tiles[at])&&!Bay.Protected(at)&&
                !rail.BlocksCurb(at)&&!rail.Overhead(at)&&!metro.Overhead(at)&&tiles[at].furniture==0&&
                Streets.CurbDirection(tiles,at)>=0;
            if(dir<0||!Legal(id))return "Choose a straight road with legal curb parking";
            if(otherCurb)dir^=2;
            int heading=dir;
            if((tiles[id].lanes!=0&&LaneLayout.Bay(tiles[id])!=heading)||
               (Streets.Driveways(tiles,id%N,id/N)&(1<<((heading+1)&3)))!=0)return "Keep this side clear for through access";
            bool Compatible(int at){
                if(!Legal(at)||tiles[at].loadingMate!=0&&tiles[at].loadingMate!=id+1)return false;
                if(tiles[at].lanes!=0&&LaneLayout.Bay(tiles[at])!=heading)return false;
                int drives=Streets.Driveways(tiles,at%N,at/N);
                return (drives&(1<<((heading+1)&3)))==0;
            }
            int step=(dir&1)==0?N:1;
            mate=tiles[id].loadingMate-1;
            if(mate<0)mate=Compatible(id+step)?id+step:id-step;
            if(!Compatible(mate)||Journey.Blocks(id,mate,N)!=1)return "Keep two bays clear of stops, paths and driveways";
            if(sim.VehicleGroup(id)==0||sim.VehicleGroup(id)!=sim.VehicleGroup(mate))return "Restore two-way vehicle access first";
            return null;
        }
        void ApplyCurb(bool remove,int shop=-1){
            int mate=tiles[selected].loadingMate-1,side=0;
            if(!remove){
                var error=CurbQuote(selected,out mate,out side);
                if(error!=null||curbStart<0||curbEnd>24||curbStart>=curbEnd){Notify(error??"Invalid hours");return;}
            }
            bool link=shop>=0&&tiles[selected].loadingMate>0;
            int cost=remove||link?0:tiles[selected].loadingMate>0?35:CurbWindow.Price;
            if(cost>wallet.Money){Notify("Insufficient funds");return;}
            var edit=new Edit{street=true,price=cost};
            if(!link){
                edit.priorSample=wallet.receivingSample;
                if(!remove){
                    LoadingImpact(mate,side);
                    if(sampledLoad.minutes>0)wallet.receivingSample=sampledLoad;
                }else if(wallet.receivingSample.bay==selected||wallet.receivingSample.bay==mate)
                    wallet.receivingSample=default;
            }
            if(shop>=0){
                edit.ids.Add(shop);edit.before.Add(tiles[shop]);
                tiles[shop].serviceCurb=selected+1;
            }
            if(!link)foreach(int at in new[]{selected,mate}){
                if((uint)at>=Count||remove&&at!=selected&&tiles[at].loadingMate!=selected+1)continue;
                edit.ids.Add(at);edit.before.Add(tiles[at]);
                tiles[at].loadingMate=remove?0:1+(at==selected?mate:selected);
                tiles[at].loadingSide=(byte)side;tiles[at].loadingStart=(byte)(remove?0:curbStart);tiles[at].loadingEnd=(byte)(remove?0:curbEnd);
            }
            wallet.Money-=cost;Record(edit);ApplyEdit(edit);streetTask=-1;
            Notify(remove?"Parking restored":"Loading hours applied");
        }
        (CitySim world,int revision,int road,int mate,int side,int start,int end,int tick) impactKey;
        string parkingImpact,truckImpact,nextImpact;
        bool parkingLoss;
        FreightSample sampledLoad;
        void LoadingImpact(int mate,int dir){
            var key=(sim,sim.Revision,selected,mate,dir,curbStart,curbEnd,FloorToInt(localTime*60));
            if(key==impactKey)return;
            impactKey=key;sampledLoad=default;
            int from=curbStart*60,to=curbEnd*60;
            var p=traffic.Parking.PreviewLoading(selected,mate,from,to);
            parkingLoss=p.lost>0;
            parkingImpact=p.moved==0?"No current stays displaced":$"{p.moved} displaced   ·   {p.lost} unplaced"+
                (p.moved>p.lost?$"   ·   Walk {p.prior:0.#} → {p.next:0.#} min":"");
            int free=0,count=0;
            truckImpact="No matching loads on today’s manifest";
            nextImpact="4 min per truck   ·   Early trucks wait at source";
            // Replay in the manifest's allocation order, with a private
            // two-space calendar. Never rewrite today's completed sales.
            for(int i=0;i<sim.DeliveryCount&&count<2;i++){
                var d=sim.DeliveryAt(i);
                int at=sim.ReceivingPoint(d.Shop,out _);
                if(at!=selected&&at!=mate||!CurbWindow.Serves(at,dir,d.Shop,N))continue;
                int source=AccessStreet(d.Factory);
                var path=source<0?null:DailyRoads(source,at);
                bool blocked=path==null||path.Count==0;
                float seconds=0;
                if(path!=null)foreach(int cell in path){
                    if(tiles[cell].submergedRoad||traffic.Conditions.Avoid(cell)){blocked=true;break;}
                    seconds+=5+sim.QueueSeconds(cell,d.Departure+seconds/60);
                }
                int travel=Clamp(CeilToInt(seconds/60),1,180);
                if(!blocked&&count==0)sampledLoad=new FreightSample{factory=d.Factory,shop=d.Shop,bay=at,
                    mate=at==selected?mate:selected,minutes=travel,day=wallet.Day+(localTime*60>=d.Departure-d.Wait?1:0)};
                int eta=d.Departure-d.Wait+travel;
                int shelf=FreightLedger.Appointment(eta,free,from,to,out bool booked);
                string result=blocked?"Route blocked   ·   Check alternate access":
                    $"{ClockText(eta)} ETA   ·   "+(booked?$"Shelf {ClockText(shelf)}   ·   {shelf-4-eta} min hold":$"Ordinary access {ClockText(shelf)}");
                if(count++==0)truckImpact=(sampledLoad.day>wallet.Day?"Next day   ":"Est.   ")+result;else nextImpact="Next   "+result;
                if(booked&&!blocked)free=shelf;
            }
        }
        void CurbSheet(float x,float y){
            var problem=CurbQuote(selected,out int mate,out int dir);
            bool installed=tiles[selected].loadingMate!=0;
            Txt(R(x,y,390,32),"Loading window   /   Daily",19,White,true);
            if(!installed&&tiles[selected].lanes==0&&Button(R(x+266,y+1,124,31),"Other side")){otherCurb=!otherCurb;return;}
            if(problem!=null)Txt(R(x,y+68,436,38),problem,15,Gold,true);
            else{
                Txt(R(x,y+41,434,31),Location(selected)+"   +   "+Location(mate)+"    ·    "+new[]{"East","South","West","North"}[dir]+" curb",15,Mint,true);
                for(int i=0;i<2;i++){
                    float left=x+220*i;
                    Txt(R(left,y+83,207,24),i==0?"Starts":"Parking returns",13,Muted,true,1);
                    for(int j=0;j<2;j++)if(Button(R(left+156*j,y+109,50,33),j==0?"−":"+")){
                        if(i==0)curbStart=Clamp(curbStart+2*j-1,0,curbEnd-1);
                        else curbEnd=Clamp(curbEnd+2*j-1,curbStart+1,24);
                    }
                    Txt(R(left+52,y+109,102,33),(i==0?curbStart:curbEnd).ToString("00")+":00",18,White,true,1);
                }
                LoadingImpact(mate,dir);
                int shops=0;
                for(int i=0;i<sim.BuildingCount;i++){
                    int lot=sim.BuildingId(i);if(tiles[lot].kind!=Kind.Shops)continue;
                    int at=sim.Frontage(lot);
                    if((at==selected||at==mate)&&CurbWindow.Serves(at,dir,lot,N))shops++;
                }
                Txt(R(x,y+161,434,29),$"2 spaces    ·    {shops} "+(shops==1?"shop":"shops")+"    ·    4 min per load",15,White,true);
                Txt(R(x,y+192,434,29),parkingImpact,14,parkingLoss?Gold:Pearl);
                bool cycle=LaneLayout.BikeFor(tiles[selected],dir)||LaneLayout.BikeFor(tiles[mate],dir);
                Txt(R(x,y+222,434,29),cycle?"Bike crossing   ·   Keep the cycle lane clear":"No cycle crossing on the loading side",14,cycle?Gold:Pearl);
                Txt(R(x,y+253,434,29),truckImpact,14,Pearl);
                Txt(R(x,y+282,434,29),nextImpact,14,Pearl);
                if(PrimaryButton(R(x,y+327,254,36),installed?"Change hours    $35":"Reserve curb    $"+CurbWindow.Price))ApplyCurb(false);
            }
            if(installed&&Button(R(x+265,y+327,169,36),"Restore parking"))ApplyCurb(true);
        }
    }
}
