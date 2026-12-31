using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] serviceTabs={"Network","30 days","On site","Local effects","Fire log","Deliveries"};
        int contributorPage,serviceTab=-1,deskLot=-1,deskRevision=-1,trendIssue=1,scenario;
        bool traceWater,lossPreview,oneAddress;
        float traceStart;
        bool movingDesk,placedDesk;
        Vector2 deskPosition,deskGrip;
        void DragServiceDesk(Vector3 pointer){
            if(!movingDesk)return;
            if(!HasServiceDesk||serviceTab<0||!Input.GetMouseButton(0)||hideUI||dockMenu>=0||demandPinned){
                movingDesk=false;return;
            }
            deskPosition=new Vector2(pointer.x,Screen.height-pointer.y)/scale-deskGrip;
            placedDesk=true;
        }
        CitySim deskCity;
        UtilityTrace trace;
        ExposureReading environment;
        ServiceSeries series;
        YardForecast yard;
        bool DepotDesk=>panel==Panel.Parking&&(uint)selected<Count&&Catalog.Depot(tiles[selected]);
        bool HasServiceDesk=>CityBarVisible&&!InsideView&&!Designing&&(StreetInspector||DepotDesk)&&
            liveParis==null;
        void StartDesk(int id){
            placedDesk=movingDesk=false;
            loadIndex=0;deskLot=id;deskRevision=-1;deskCity=sim;trace=null;series=null;environment=null;
            serviceTab=-1;lossPreview=oneAddress=false;scenario=contributorPage=0;traceStart=Time.unscaledTime;
            if((uint)id>=Count||liveParis!=null)return;
            var t=tiles[id];
            traceWater=t.kind==Kind.Water||t.kind!=Kind.Power&&t.power&&!t.water;
            trendIssue=traceWater?2:1;
            if(t.kind==Kind.Water||t.kind==Kind.Power)serviceTab=0;
            else if(t.kind!=Kind.School&&(Catalog.ServiceSite(t.kind)||Catalog.Depot(t)))serviceTab=2;
        }
        bool CloseDesk(){
            if(!HasServiceDesk||serviceTab<0||expandedLot==selected)return false;
            serviceTab=-1;return true;
        }
        void ReadDesk(){
            if(deskCity!=sim||deskLot!=selected)StartDesk(selected);
            if(deskRevision!=sim.Revision){
                trace=null;series=null;environment=null;
                contributorPage=0;
                if(tiles[selected].kind==Kind.Waste)yard=sim.ForecastYard(selected);
                deskRevision=sim.Revision;
            }
            if(serviceTab==0&&(trace==null||trace.water!=traceWater))trace=sim.TraceUtility(selected,traceWater);
            if(serviceTab==1)series??=sim.Continuity(selected,trendIssue,oneAddress);
            if(serviceTab==3)environment??=new ExposureReading(tiles,N,selected,wallet.Filters);
        }
        void TraceOverlay(){
            if(Event.current.type!=EventType.Repaint||!HasServiceDesk||dockMenu>=0||demandPinned||expandedLot==selected)return;
            ReadDesk();
            if(serviceTab!=0||trace==null||trace.group==0)return;
            Vector3 Project(int id)=>cam.WorldToScreenPoint(Curves.Center(tiles,id)+Vector3.up*.27f);
            Vector2 Ui(Vector3 p)=>new Vector2(p.x/scale,H-p.y/scale);
            float radius=motion?Clamp01((Time.unscaledTime-traceStart)/.85f):1;
            int limit=radius>=1?int.MaxValue:RoundToInt(radius*radius*10000);
            Color ink=traceWater?Solid(0x50d9ff,205):Solid(0xffc653,214);
            foreach(int at in trace.streets){
                int dx=at%N-selected%N,dz=at/N-selected/N;
                if(dx*dx+dz*dz>limit)continue;
                var v=Project(at);if(v.z<=0)continue;
                var p=Ui(v);
                if(p.x< -150||p.x>W+150||p.y< -150||p.y>H+150)continue;
                Fill(R(p.x-2,p.y-2,4,4),ink,2);
                for(int d=0;d<2;d++){
                    if(!Curves.Connected(tiles,at,d))continue;
                    int other=Junction.Neighbour(at,d);
                    if(sim.StreetGrid(other)!=trace.group)continue;
                    var next=Project(other);if(next.z>0)DesignLine(p,Ui(next),3,ink);
                }
            }
            foreach(var link in trace.links){
                var a=Project(link.first);var b=Project(link.last);
                if(a.z<=0||b.z<=0)continue;
                for(int j=0;j<20;j+=2)DesignLine(Ui(Vector3.Lerp(a,b,j/20f)),Ui(Vector3.Lerp(a,b,(j+1)/20f)),3,Mint);
                var middle=Ui((a+b)*.5f);
                Fill(R(middle.x-65,middle.y-15,130,30),Ink,7);
                Txt(R(middle.x-65,middle.y-15,130,30),$"M{link.line+1}   {link.flow:+0;-0;0} units",13,Mint,true,1);
            }
        }
        void ServiceDesk(){
            if(!HasServiceDesk||expandedLot==selected)return;
            ReadDesk();
            bool home=tiles[selected].kind==Kind.Homes;
            bool works=Catalog.ServiceSite(tiles[selected].kind)||DepotDesk;
            float x=W/2-310,y=BarTop-(DepotDesk?53:121)-(layer==Layer.Natural?0:99);
            Card(R(x,y,620,44));
            bool trade=tiles[selected].kind==Kind.Industry||tiles[selected].kind==Kind.Shops&&!Catalog.Office(tiles[selected]);
            int n=3+(works?1:0)+(home?1:0)+(trade?1:0);
            float step=608f/n,left=x+6;
            for(int i=0;i<serviceTabs.Length;i++){
                if(i==2&&!works||i==3&&!home||i==5&&!trade)continue;
                if(LotTab(R(left,y+5,step-3,34),serviceTabs[i],serviceTab==i)){
                    serviceTab=serviceTab==i?-1:i;traceStart=Time.unscaledTime;
                    if(serviceTab==1&&!Zoned(tiles[selected].kind)){oneAddress=false;series=null;}
                    return;
                }
                left+=step;
            }
            if(serviceTab<0)return;
            float floor=y-341;
            // Keep a clear line of sight to the selected building. Waste and
            // campus reports already occupy the left side of the screen.
            var kind=tiles[selected].kind;
            bool side=kind!=Kind.Waste&&kind!=Kind.School&&kind!=Kind.Clinic&&
                !ShowingCards&&layer==Layer.Natural;
            x=placedDesk?Clamp(deskPosition.x,12,W-632):side?22:x;
            y=placedDesk?Clamp(deskPosition.y,67,Max(67,floor)):side?Min(118,floor):floor;
            Card(R(x,y,620,335));
            if(Action(R(x+8,y+2,355,43),"Drag to move service details")){
                movingDesk=true;deskGrip=mouseUI-new Vector2(x,y);
            }
            x+=19;y+=11;
            if(Sym(R(x+550,y,32,30),24,"Close service details")){serviceTab=-1;return;}
            void Title(string s)=>Txt(R(x,y,538,32),s,19,White,true);
            void Row(int i,string title,string value,bool warn=false){
                float top=y+52+i*36;
                Fill(R(x,top+34,582,1),Line);
                Txt(R(x,top,196,33),title,14,Pearl);
                Txt(R(x+197,top,384,33),value,15,warn?Gold:White,true,2);
            }
            void Note(string s)=>Txt(R(x,y+248,582,27),s,13,Pearl);
            void Footer(string s)=>Txt(R(x,y+276,582,33),s,14,Mint,true);
            bool ChoiceAt(int pos,int count,string text,bool on){
                float w=582f/count;
                return LotTab(R(x+w*pos,y+276,w-4,34),text,on);
            }
            if(serviceTab==5){FreightDesk(x,y);return;}
            if(serviceTab==0){
                var r=trace;
                Title((traceWater?"Water":"Power")+"   /   "+r.status);
                Row(0,r.municipal>0?"Local + municipal":"Local output",r.municipal>0?
                    $"{r.local-r.municipal:N0} local   ·   {r.municipal:N0} municipal":$"{r.local:N0} units   ·   {r.contributors} plants");
                Row(1,"Leased mains",$"+{r.imports:N0} imported     −{r.exports:N0} exported");
                Row(2,"Available / demand",$"{r.available:N0} / {r.demand:N0}   ·   {r.committed:N0} in construction",r.Spare<0);
                Row(3,lossPreview?"Largest source offline":"Constraint",lossPreview?$"{r.Contributor}   −{r.largest:N0}":r.limit);
                int balance=(lossPreview?r.projected:r.available)-r.demand;
                Row(4,lossPreview?"Projected spare":"Current spare",$"{balance:+#,0;-#,0;0} units   ·   {r.streets.Count:N0} road tiles",balance<0);
                var quote=new UtilityRoom(sim,r.group);
                Txt(R(x,y+233,582,29),lossPreview?"Preview only   ·   All tunnel transfers recalculated in line order":
                    $"Shared supply   ·   {Max(0,quote.Residents):N0} more residents at full occupancy   ·   Four-day rotation",13,Muted);
                for(int i=0;i<2;i++)if(ChoiceAt(i,3,i==0?"Power":"Water",traceWater==(i==1))){
                    traceWater=i==1;trendIssue=i+1;series=null;lossPreview=false;traceStart=Time.unscaledTime;return;
                }
                if(ChoiceAt(2,3,lossPreview?"Restore preview":"Lose largest source",lossPreview))lossPreview=!lossPreview;
            }else if(serviceTab==1){
                var h=series;
                Title("Continuity   /   "+gapNames[trendIssue]+"   ·   "+(oneAddress?"This site":"Street network"));
                int max=1;
                foreach(int count in h.trend)max=Max(max,count);
                for(int i=0;i<30;i++){
                    int count=h.trend[i];float l=x+i*19.4f;
                    float height=count<=0?4:8+45f*count/max;
                    Fill(R(l,y+102-height,16,height),count<0?Muted:count==0?Mint:Gold,2);
                    if(R(l,y+44,19,62).Contains(mouseUI))tip=count<0?"No observation":$"Day {wallet.Day-29+i}   ·   {count} affected sites";
                }
                Txt(R(x,y+106,582,26),$"{h.observed} days observed    /    {h.affected} affected    /    {h.addressDays:N0} address-days",15,White,true);
                Txt(R(x,y+137,582,25),$"Longest run   {h.peak} days      ·      Last clear after outage   "+(h.restored>0?"Day "+h.restored:"—"),14,Pearl);
                Txt(R(x,y+165,582,25),$"{h.original.Count} distinct affected addresses   ·   {h.transferred} now outside the network",14,Pearl);
                for(int i=0;i<8;i++)if(LotTab(R(x+i*73,y+198,71,33),gapNames[i],trendIssue==i)){trendIssue=i;series=null;return;}
                Txt(R(x,y+235,582,27),"Daily readings   ·   Grey means unobserved   ·   Network follows this site on each day",13,Muted);
                if(!Zoned(tiles[selected].kind))Footer("Network totals cover developed addresses.");
                else for(int j=0;j<2;j++)if(ChoiceAt(j,2,j==0?"Network":"This site",oneAddress==(j==1))){oneAddress=j==1;series=null;return;}
            }else if(serviceTab==3){
                var e=environment;
                Title("Local effects   /   Game indices");
                if(e.contributors.Count>2&&LotTab(R(x+360,y,182,31),"More sources  "+(contributorPage+1)+" / "+((e.contributors.Count+1)/2),false)){
                    contributorPage=(contributorPage+1)%((e.contributors.Count+1)/2);
                }
                Row(0,"Air / noise",$"{e.air} / {e.Noise}    ·    Traffic {e.roads}   Works {e.factory}   Rail {e.rail}");
                Row(1,"Current value costs",$"Air −{e.air/2}     Traffic −{tiles[selected].traffic/6}");
                for(int i=0;i<2;i++){
                    var rank=contributorPage*2+i;
                    var c=e.contributors.Count>rank?e.contributors[rank]:default;
                    Row(2+i,"Contributor "+(rank+1),c.amount==0?"—":$"{c.source}   ·   {Location(c.address)}   +{c.amount}");
                }
                Row(4,"Trial index",$"{e.Scenario(0)} → {e.Scenario(scenario)}    ·    Traffic* {e.idling}   Waste* {e.refuse}");
                Txt(R(x,y+234,582,28),"* Trial only. No extra traffic penalty to value, mood or health. Diversion halves traffic impact.",13,Muted);
                for(int i=0;i<4;i++)if(ChoiceAt(i,4,i==0?"Current":i==1?"Filter industry":i==2?"Clear waste":"Divert traffic",scenario==i))scenario=i;
            }else if(serviceTab==4){
                var o=wallet.civic.order;
                Title(o.id>0?$"Incident {o.id}   /   {o.Stage}":"Fire dispatch");
                if(o.id==0){Row(0,"Report","No recorded incident");Footer("Orders are recorded from 10:00 on the day of a fire.");return;}
                string When(int time)=>time<=0?"—":ClockText(time);
                Row(0,"Destination",Location(o.destination)+"   ·   Route "+o.revision);
                Row(1,"Dispatched",o.station<0?"No available engine":Location(o.station)+"   ·   "+When(o.dispatch));
                Row(2,"Arrival",When(o.arrival)+"    /    Estimate "+When(o.eta));
                if(o.OnScene)Row(3,"Fire crew",wallet.civic.CrewStage(localTime*60));
                else Row(3,"Work complete",When(o.worked));
                Row(4,o.blocked>0?"Blocked":"Back at station",o.blocked>0?When(o.blocked):When(o.returned)+"    /    Estimate "+When(o.returnDue),o.blocked>0);
                Note("Times are simulation milestones. The vehicle may be out of view.");
                if(ChoiceAt(0,3,"Fire site",false)){OpenOrder(o.destination);return;}
                if(o.station>=0&&ChoiceAt(1,3,"Station",false)){OpenOrder(o.station);return;}
                if(ChoiceAt(2,3,o.OnScene?"Watch crew":"Follow engine",false))FollowOrder(o);
            }else{
                SiteOperations(x,y,Title,Row,Footer);
            }
        }
        void OpenOrder(int lot){
            Close();GoToLot(lot,74);
            if(CardLot(lot)){StreetCard(lot);serviceTab=4;}
        }
        void FollowOrder(FireOrder order){
            if(order.OnScene&&traffic.EngineOnSite(out var engine)){
                Close();Meet(engine);FollowStreet();return;
            }
            if(order.Active)traffic.PlanCalls(FastRouteRevision,localTime*60);
            for(int i=0;i<traffic.CallCount;i++){
                var a=traffic.CallAt(i);
                if(!a.FireRun||!traffic.ActiveCall(a,localTime*60)||a.orderId!=order.id||a.routeVersion!=order.revision)continue;
                Meet(a);FollowStreet();return;
            }
            GoToLot(order.Returning?order.station:order.destination,82);
            Notify(order.Stage+"   ·   No moving engine in view");
        }
    }
}
