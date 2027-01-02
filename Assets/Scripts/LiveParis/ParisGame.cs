using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // The feeds browser borrows the camera and lighting. The city clock,
        // simulation, save branch and undo stack stay with the playable city.
        void BrowseParis(LiveParisSession s){
            FinishMidnight();FinishSave();CloseEmergency();
            s.gameHours=cityHours;s.gameLight=clock;
            s.browse=s.playing=false;s.layers?.Clear();
            PickTool(0);layer=Layer.Natural;RefreshMap();
            Shader.SetGlobalFloat("_TransitPlan",0);
            Shader.SetGlobalFloat("_FieldActive",0);
            Shader.SetGlobalFloat("_ColumnActive",0);
            s.traffic.ResetTime();
            s.collapsed=false;s.pan=false;
            previousMouse=s.mouseLast=Input.mousePosition;
        }
        void ResumeParis(LiveParisSession s){
            if(s.map||s.tracking)LiveHome();
            s.health.open=false;
            s.resumeGame=s.pan=s.conditions=s.riverPreview=false;
            s.playing=true;s.tab=s.page=0;
            s.incident=s.flight=null;s.road=null;
            s.transit?.Clear();s.seine?.Clear();s.velib?.Clear();s.layers?.Clear();
            if(s.history.Replay)s.history.Seek(0,s.data.now);
            displayedDistrict=null;localSite=null;detailCard=indoorPlan=streetInfo=false;
            cityHours=s.gameHours;clock=s.gameLight;
            cam.cullingMask=worldMask;cam.farClipPlane=18200;
            hideUI=moving=orbit=false;previousMouse=Input.mousePosition;
            s.pulse.Terrain(0);
            PlaceCamera();RefreshMap();
        }
        void ReturnFromParis(){
            var s=liveParis;
            LeaveCity("Return",()=>s.exit=true);
        }
        bool ParisCounters=>layer==Layer.Traffic&&liveParis.counters&&!WatchOpen&&housingLayer==0&&tool==0&&
            (panel==Panel.Layers||panel==Panel.None)&&!InsideView&&!RegionActive&&!hideUI;

        void ParisGameLayer(Layer mode){
            if(panel!=Panel.Layers)Open(Panel.Layers);
            if(Utility(mode)&&liveParis.utilities!=null)liveParis.utilities.coverage=false;
            watchMap=extraLayers=false;layer=mode;RefreshMap();
        }
        void ParisGameBar(LiveParisSession s){
            if(tool!=0||SearchExpanded||RidingParis||inspectArea>=0||demandPinned||
               panel!=Panel.None&&panel!=Panel.Layers&&panel!=Panel.Metro)return;
            float x=W-764,y=CityBarVisible?16:88;
            var box=R(x,y,742,44);Card(box,12);
            Fill(R(x+14,y+18,8,8),Mint,4);
            if(HudTab(R(x+26,y+5,113,34),"Paris   "+s.data.local.ToString("HH:mm")+"   ›",false,"Open data health")){
                s.health.Toggle();s.browse=true;
            }
            if(Button(R(x+143,y+5,82,34),"Métro",panel==Panel.Metro))Open(Panel.Metro);
            void LayerKey(int left,int w,Layer mode,string label){
                if(Button(R(x+left,y+5,w,34),label,layer==mode))ParisGameLayer(mode);
            }
            LayerKey(230,86,Layer.Pollution,"Pollution");
            LayerKey(321,70,Layer.Water,"Water");
            LayerKey(396,70,Layer.Power,"Power");
            LayerKey(471,72,Layer.Traffic,"Traffic");
            if(Button(R(x+548,y+5,81,34),"All feeds"))s.browse=true;
            if(Button(R(x+634,y+5,102,34),"My city"))ReturnFromParis();
            float top=y+52;
            if(panel==Panel.Metro&&ParisOpen){
                ParisServiceCard(s,W-746,Max(100,top));return;
            }
            if(panel!=Panel.Layers||WatchOpen||layer!=Layer.Pollution&&!Utility(layer)&&layer!=Layer.Traffic)return;
            float left=W-377;
            if(ParisNetworkLayer){
                top=Max(100,top);
                ParisNetworkCard(s,left,top);
                top+=214;
            }
            top=Max(top,Utility(layer)?314:100);
            var catalog=s.layers;
            var active=catalog?.active;
            bool pins=active!=null&&layer==s.pinLayer;
            float tools=ParisNetworkLayer?38:0;
            Card(R(left,top,355,(pins?211:120)+tools),13);
            left+=14;
            string title,value,note;
            if(layer==Layer.Pollution){
                var air=s.pulse.air;
                title="Paris   /   CAMS air model";
                value=air==null?"No recent PM2.5 estimate":$"PM2.5   {air.value:0.#} µg/m³   ·   {ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(air.at)):HH:mm}";
                note="Map colours show simulated exposure by lot.";
            }else if(layer==Layer.Water){
                title="Seine   /   Hub’Eau river gauge";
                value=s.seine?.GaugeText(s.data.now)??"River gauge unavailable";
                note=ParisNetworkLayer?"River flow is separate from drinking water.":"Game coverage and pipes are simulated.";
            }else if(layer==Layer.Power){
                title="Île-de-France   /   RTE éCO2mix";
                value=s.power.Reading(s.data.now);
                note=ParisNetworkLayer?$"Cable estimate includes {sim.localParis?.Charging?.PowerKW??0:N0} kW of modeled EV load.":"Game coverage and loads are simulated.";
            }else{
                title="Paris   /   Road counters";
                value=s.data.CounterLabel;
                note="Street arrows and congestion are simulated.";
            }
            Txt(R(left,top+7,327,22),title,15,White,true);
            Txt(R(left,top+31,327,23),value,14,Mint,true);
            if(Utility(layer)&&s.utilities!=null&&s.utilities.coverage){
                if(Button(R(left,top+53,327,24),"Show Paris network flows")){
                    s.utilities.coverage=false;RefreshMap();return;
                }
            }else Txt(R(left,top+55,327,20),note,13,Pearl);
            if(Utility(layer)){
                if(Button(R(left,top+80,152,31),"Pipes and cables")){ParisConduits();return;}
            }else if(layer==Layer.Traffic){
                if(Button(R(left,top+80,327,31),s.counters?"Counter lines on":"Show counter lines",s.counters))s.counters=!s.counters;
                return;
            }else Txt(R(left,top+80,152,31),"Via Open-Meteo",13,Muted);
            if(tools>0){
                bool drains=layer==Layer.Water&&s.drains!=null;
                if(drains&&Button(R(left+86,top+116,66,31),"Drains")){OpenDrainage(s);return;}
                if(Button(R(left,top+116,drains?81:152,31),"Overview")){
                    LiveLook(ParisGeo.Centre,7520,0,80);return;
                }
                bool water=layer==Layer.Water;
                if(Button(R(left+159,top+116,168,31),water?"Ceinture intérieure":"Local transformer")){
                    if(water)LiveLook(s.utilities.Nearby(focus,true,ParisUtilities.Route.Ring),875,0,74);
                    else{
                        s.utilities.powerSite=s.utilities.Transformer(focus);
                        LiveLook(s.utilities.sites[s.utilities.powerSite].p,220,angle,69);
                    }
                    return;
                }
            }
            if(catalog==null)return;
            string label=layer==Layer.Pollution?"Station air ratings":layer==Layer.Water?"Fountains":"EV chargers";
            if(Button(R(left+159,top+80,168,31),pins?"Hide pins":label,pins)){
                if(pins)catalog.Clear();
                else{
                    string dataset=layer==Layer.Pollution?"qualite-de-l-air-dans-le-reseau-de-transport-francilien":
                        layer==Layer.Water?"fontaines-a-boire":"belib-points-de-recharge-pour-vehicules-electriques-disponibilite-temps-reel";
                    string host=layer==Layer.Pollution?"opendata.iledefrance.fr":"opendata.paris.fr";
                    var source=Array.Find(catalog.catalog,item=>item.host==host&&item.id==dataset&&item.Mapped);
                    if(source!=null){s.pinLayer=layer;catalog.Load(source,focus,0,s.data.now);}
                    else Notify("Dataset unavailable in this catalogue");
                }
                return;
            }
            if(!pins)return;
            top+=tools;
            string status=catalog.feed.Busy?"Loading…":catalog.feed.issue??$"{catalog.places.Count} sites";
            Txt(R(left,top+117,227,23),label+"   ·   "+status,14,White,true);
            if(!catalog.feed.Busy&&Button(R(left+236,top+115,91,28),"Search here")){
                catalog.Load(active,focus,0,s.data.now);return;
            }
            var selectedPin=catalog.selected;
            string detail=selectedPin==null?layer==Layer.Pollution?"IDFM survey   ·   Low, medium, high or unknown":
                layer==Layer.Water?"Eau de Paris   ·   Drinking fountains":"Bélib’   ·   Listed EV connectors":selectedPin.title;
            Txt(R(left,top+149,327,23),detail,14,Mint,true);
            Txt(R(left,top+174,327,23),selectedPin==null?"Select a pin   ·   Up to 100 nearby records":PinReading(selectedPin),13,Pearl);
            s.pins.Clear();
            s.pins.Add(R(0,0,380,H));
            s.pins.Add(R(0,H-233,W,233));
            LayerPins(s);
        }

        static string StationRating(ParisLayers.Place pin)=>pin.facts.Find(f=>f.label=="Niveau de pollution aux particules").value switch{
            "pollution faible"=>"Low","pollution moyenne"=>"Medium","pollution élevée"=>"High",
            "station aérienne"=>"Open air",_=>"Unrated"
        };
        string PinReading(ParisLayers.Place pin)=>layer==Layer.Pollution?
            pin.facts.Find(f=>f.label=="Nom de la ligne").value+"   ·   Particles   "+StationRating(pin):pin.summary;

        void ParisConduits(){
            if(panel!=Panel.Metro)Open(Panel.Metro);
            utilitySection=true;
            if(ParisPlaying&&liveParis.utilities!=null){
                var section=liveParis.utilities.Section(focus);
                LiveLook(section.center,section.range,angle,71);return;
            }
            // The initial landmark or a river can be hundreds of metres
            // above or away from the closest street with a connected main.
            float best=float.MaxValue;
            Vector3 at=new(focus.x,0,focus.z);
            Vector3 center=at;
            for(int i=0;i<Grid.Count;i++){
                if(tiles[i].kind!=Kind.Road||tiles[i].land!=Land.Plain)continue;
                var p=Grid.Pos(i%Grid.N,i/Grid.N);
                float gap=(p-at).sqrMagnitude;
                if(gap>=best||(sim.Conduits(i)&3)==0)continue;
                bool Linked(int j)=>tiles[j].kind==Kind.Road&&tiles[j].land==Land.Plain&&tiles[j].group==tiles[i].group;
                if(!(i%Grid.N<Grid.N-1&&Linked(i+1)||i<Grid.Count-Grid.N&&Linked(i+Grid.N)))continue;
                best=gap;center=p;
            }
            LiveLook(center,137,angle,62);
        }

        bool BoardParisTrain(){
            // Use a booked rider and the game's existing saloon camera. Select
            // the next occupied coach on any local run of this Paris line.
            var route=metro.paris.routes[parisPage];
            passengers.Plan(FastRouteRevision);
            float soonest=1440;
            Ticket seat=default;
            for(int i=0;i<passengers.Count;i++){
                var ticket=passengers.Get(i);
                if(ticket.seat<0||ticket.id>=CitySim.GuestBase||ticket.network<Passengers.M||ticket.network>=Passengers.S)continue;
                float minute=Max(localTime*60,ticket.aboard+.08f);
                if(minute>=soonest||minute+.12f>=ticket.exit)continue;
                foreach(var run in route.runs){
                    if(ticket.network!=Passengers.M+run.line)continue;
                    if(!sim.TravelerAt(ticket.home,ticket.member,out var rider)||rider.Id!=ticket.id||
                       !rider.Trip(minute/60,out _,out var dest,out _)||
                       !passengers.FindAt(rider,dest==rider.Home,minute,out var ride)||ride.network!=ticket.network||
                       ride.Phase(minute)!=RidePhase.Riding)continue;
                    soonest=minute;seat=ticket;
                }
            }
            if(soonest>=1440||!sim.TravelerAt(seat.home,seat.member,out var person)){
                Notify("No more booked seats today. Try another line or the morning rush.");return false;
            }
            fastDays=false;localTime=soonest/60;
            if(!StartFollowing(person,seat.back))return false;
            preferCabin=true;return true;
        }

        void ParisServiceCard(LiveParisSession s,float x,float y){
            var network=s.transit?.localNetwork;
            var routes=metro.paris.routes;
            if(utilitySection&&s.utilities!=null)ParisSectionReadout(y);
            else if(utilitySection){
                var stats=sim.Stats;
                Card(R(22,y,300,108),12);
                Txt(R(38,y+8,270,24),"Simulated mains   /   Load and capacity",14,White,true);
                Txt(R(38,y+37,270,24),$"Power    {stats.PowerUsed:N0} / {stats.PowerCapacity:N0}",15,Gold,true);
                Txt(R(38,y+68,270,24),$"Water    {stats.WaterUsed:N0} / {stats.WaterCapacity:N0}",15,AirBlue,true);
            }
            if((uint)parisPage>=routes.Length)return;
            var name=routes[parisPage].name;
            int split=name.IndexOf(' ');
            if(split<0)return;
            int mode=name.StartsWith("METRO ")?ParisTransit.Metro:name.StartsWith("RER ")?ParisTransit.Rer:ParisTransit.Transilien;
            string code=name[(split+1)..];
            ParisTransit.Ride nearest=null;
            float gap=float.MaxValue;
            if(network!=null)foreach(var r in network.active){
                if(r.Line.mode!=mode||!string.Equals(code,r.Line.name,StringComparison.OrdinalIgnoreCase))continue;
                float d=(focus-r.position).sqrMagnitude;
                if(d<gap){gap=d;nearest=r;}
            }
            Card(R(x,y,358,166),13);
            string kind=network==null?"No timetable":network.archive?"Archive "+network.serviceDate.ToString("d MMM"):"Timetable";
            Txt(R(x+14,y+8,330,23),$"{routes[parisPage].Code}   ·   {kind}   ·   {s.data.local:HH:mm}",15,White,true);
            string next=nearest==null?"No matching service at this hour":
                $"{ParisTransit.Ride.Clock(nearest.NextTime)}   {(nearest.stopped?"at":"to")} {ParisShort(nearest.Stop,29)}";
            Txt(R(x+14,y+32,330,24),next,14,Mint,true);
            Txt(R(x+14,y+57,330,21),"Estimated stop   ·   Boarding uses game time",13,Pearl);
            if(routes[parisPage].runs.Length>0){
                if(PrimaryButton(R(x+14,y+124,155,32),"View train now")){
                    if(!ViewParisCoach(railIndex,focus))Notify("No train in service.");
                    return;
                }
                if(Button(R(x+176,y+124,168,32),"Ride with resident")){
                    BoardParisTrain();return;
                }
            }
            if(nearest!=null&&Button(R(x+14,y+85,155,31),"Locate service")){
                goal=nearest.position;goalDistance=175;goalTilt=55;
            }
            if(Button(R(x+176,y+85,168,31),utilitySection?"Hide mains":"Show mains",utilitySection)){
                if(utilitySection)utilitySection=false;else ParisConduits();
            }
        }
    }
}
