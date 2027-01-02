using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using DispatchCall=Haven.ParisEmergency.Call;
using DispatchSite=Haven.ParisEmergency.Site;

namespace Haven
{
    public sealed partial class Mayor
    {
        // A selection belongs to a single session. Opening the inspector does
        // not start a new model, advance the clock or discard existing calls.
        ParisEmergency rescueView;
        DispatchCall emergencyCall;
        DispatchSite emergencySite;
        int emergencyTab,emergencyGroup;
        static readonly string[] rescueTabs={"Calls","Facilities","Impact","Sources"};
        static readonly string[] rescueGroups={"Pompiers","Hospitals","AEDs"};
        static readonly string[] practiceCalls={"Fire","Medical","Crash","Flood"};
        bool EmergencyVisible=>rescueView!=null&&rescueView==emergency&&DistrictToolsVisible;
        bool DistrictToolsVisible=>!LiveViewer&&
            panel==Panel.None&&!InteriorBar&&!Designing&&tool==0&&!SearchExpanded&&!RegionActive&&
            !RidingParis&&inspectArea<0&&!hideUI&&!frozen&&!(CityBarVisible&&(dockMenu>=0||demandPinned));
        void CloseEmergency(){localView=null;rescueView=null;emergencyCall=null;emergencySite=null;}
        void ToggleEmergency(ParisMobility p){
            if(EmergencyVisible){CloseEmergency();return;}
            CloseEmergency();
            if(emergency==null){Notify("Paris rescue data unavailable");return;}
            p.open=p.crimeOpen=false;
            rescueView=emergency;
            emergencyTab=emergencyGroup=0;
            RescueOverview();
            // Prefer a unit in motion near the centre of the opening view.
            float best=float.MaxValue;
            foreach(var c in emergency.calls){
                float score=(c.position-ParisGeo.Centre).sqrMagnitude+(c.path==null?5000000:0);
                if(score<best){best=score;emergencyCall=c;}
            }
        }
        // Offset the centre slightly to keep the denser districts clear of the inspector.
        void RescueOverview()=>LiveLook(ParisGeo.World(48.859,2.341),5450,0,74);
        List<DispatchSite> RescueSites=>emergencyGroup switch{
            1=>emergency.hospitals,2=>emergency.aeds,_=>emergency.stations
        };
        static Color32 RescueTint(string kind)=>kind switch{
            "Fire" or "fire"=>Rose,"Flood"=>AirBlue,"Crash" or "aed"=>Gold,_=>Mint
        };
        static string RescueName(DispatchSite site)=>string.IsNullOrWhiteSpace(site?.name)?"Unnamed site":site.name;
        void RescueText(Rect r,string text,Color tint,bool strong=false,int size=13){
            Txt(r,ParisShort(text??"—",Max(10,FloorToInt(r.width/(size*.58f)))),size,tint,strong);
            if(r.Contains(mouseUI)&&!string.IsNullOrEmpty(text))tip=text;
        }

        void EmergencyCard(float x,float y){
            var e=emergency;
            if(emergencyCall==null||!e.calls.Contains(emergencyCall))
                emergencyCall=e.calls.Count==0?null:e.calls[^1];
            if(emergencySite==null||!RescueSites.Contains(emergencySite))
                emergencySite=RescueSites.Count==0?null:RescueSites[0];
            RescueMap(x);
            Card(R(x,y,355,451),12);
            x+=14;
            Txt(R(x,y+7,133,32),"Paris rescue",19,White,true);
            Fill(R(x+136,y+13,85,21),Soft,6);
            Txt(R(x+136,y+13,85,21),"SIMULATED",11,Gold,true,1);
            if(HudLink(R(x+227,y+7,100,32),"Overview",Mint))RescueOverview();

            int occupied=0,beds=0;
            foreach(var h in e.hospitals){occupied+=h.occupied;beds+=e.BedCount(h);}
            void Metric(int i,string title,string value,Color tint,string hint){
                float left=x+i*110;
                if(i>0)Fill(R(left-6,y+50,1,42),Line);
                Txt(R(left,y+43,103,21),title,12,Muted,false,1);
                Txt(R(left,y+64,103,31),value,19,tint,true,1);
                if(R(left,y+43,103,52).Contains(mouseUI))tip=hint;
            }
            Metric(0,"Active calls",e.calls.Count.ToString(),White,$"{e.waiting} waiting for a crew or bed · {e.missed} missed");
            Metric(1,"Avg. response",e.meanResponse>0?$"{e.meanResponse:0.#} min":"—",Mint,
                "Mean game minutes from call to arrival, including the dispatch queue.");
            Metric(2,"Bed load",beds>0?$"{100f*occupied/beds:0}%":"—",beds>0&&occupied>=beds*.85f?Gold:White,
                $"{occupied} of {beds} simulated beds occupied or reserved");
            for(int i=0;i<rescueTabs.Length;i++)
                if(Button(R(x+82*i,y+105,80,31),rescueTabs[i],emergencyTab==i))emergencyTab=i;

            if(emergencyTab==0)RescueCalls(x,y);
            else if(emergencyTab==1)RescueFacilities(x,y);
            else if(emergencyTab==2)RescueImpact(x,y);
            else RescueSources(x,y);

            Fill(R(x,y+384,327,1),Line);
            Txt(R(x,y+388,107,19),"Demand",12,Muted,false,1);
            Txt(R(x+110,y+388,107,19),Money(CitySim.ParisUnitDaily)+" / day",12,e.reinforce?Gold:Muted,false,1);
            Txt(R(x+220,y+388,107,19),Money(CitySim.ParisBedDaily)+" / day",12,e.extraBeds?Gold:Muted,false,1);
            if(!ParisPlaying)Txt(R(x,y+408,107,31),"Offline",13,Muted,true,1);
            else if(HudTab(R(x,y+408,107,31),e.live?"Live inputs":"Baseline",e.live,
                "Switch between recent public conditions and a historical baseline. All calls are simulated."))
                e.live=!e.live;
            if(HudTab(R(x+110,y+408,107,31),"+1 unit",e.reinforce,"Add a crew at every fire station. Costs accrue each game minute.")){
                wallet.rescueLedger.reinforce=e.reinforce=!e.reinforce;cityEdits++;
            }
            if(HudTab(R(x+220,y+408,107,31),"+25% beds",e.extraBeds,"Expand treatment space in every ED. Costs accrue each game minute.")){
                wallet.rescueLedger.extraBeds=e.extraBeds=!e.extraBeds;cityEdits++;
            }
        }
        int RescueStepper(float x,float y,int index,int count,string title){
            if(Button(R(x,y,34,29),"‹"))index=(index+count-1)%count;
            if(Button(R(x+293,y,34,29),"›"))index=(index+1)%count;
            Txt(R(x+39,y,249,29),$"{title}   {index+1} / {count}",14,White,true,1);
            return index;
        }
        void RescueCalls(float x,float y){
            var e=emergency;
            if(emergencyCall!=null){
                int index=RescueStepper(x,y+144,e.calls.IndexOf(emergencyCall),e.calls.Count,"Call");
                var q=emergencyCall=e.calls[index];
                int clockMinute=FloorToInt(Repeat(q.start,1440));
                var tint=RescueTint(q.kind);
                string label=q.rescue?"Rescue medic":q.kind;
                Txt(R(x,y+178,157,27),$"{clockMinute/60:00}:{clockMinute%60:00}    {label}",16,tint,true);
                Txt(R(x+159,y+178,168,27),q.stage,15,White,true,2);
                string response=q.arrival<0?$"{Max(0,e.now-q.start):0.#} min waiting":
                    q.arrival>e.now?$"ETA {q.arrival-e.now:0.#} min":$"Arrived in {Max(0,q.arrival-q.start):0.#} min";
                string flags=(q.aed?"  ·  AED":"")+(q.closure?"  ·  Road closed":"")+(q.pediatric?"  ·  Child":"");
                Txt(R(x,y+205,327,23),response+flags,13,Gold,true);
                RescueText(R(x,y+230,327,22),q.station==null?"Waiting for an available unit":(q.station.smur?"SMUR   ·   ":"From   ·   ")+RescueName(q.station),Pearl);
                RescueText(R(x,y+254,327,22),q.hospital==null?"No hospital assigned":"To   ·   "+RescueName(q.hospital),Pearl);
                if(Button(R(x,y+282,155,31),"View scene"))LiveLook(q.point,950,0,65);
                if(q.station!=null&&Button(R(x+162,y+282,165,31),"Locate unit"))LiveLook(q.position,750,0,63);
            }else{
                Txt(R(x,y+172,327,30),"No active calls",18,White,true,1);
                Txt(R(x,y+209,327,23),"Advance the clock or try a scenario below.",13,Muted,false,1);
                Txt(R(x,y+260,327,24),$"{e.served} served   ·   {e.missed} missed   ·   {e.admitted} admitted",13,Mint,true,1);
            }
            Txt(R(x,y+323,327,21),"Add a call here   ·   Affects the city",13,Pearl,true);
            for(int i=0;i<practiceCalls.Length;i++){
                var r=R(x+82*i,y+348,79,28);
                Fill(r,Soft,6);
                if(!HudLink(r,practiceCalls[i],RescueTint(practiceCalls[i])))continue;
                int n=e.calls.Count;
                e.Trigger(practiceCalls[i],focus);
                if(e.calls.Count>n){
                    emergencyCall=e.calls[^1];
                    LiveLook(emergencyCall.point,2700,0,67);
                }else Notify(n>=96?"Dispatch queue full":"No call added · try a connected central street");
            }
        }
        void RescueFacilities(float x,float y){
            var e=emergency;
            for(int i=0;i<3;i++){
                if(!Button(R(x+i*110,y+143,107,30),rescueGroups[i],emergencyGroup==i))continue;
                emergencyGroup=i;
                emergencySite=RescueSites.Count>0?RescueSites[0]:null;
            }
            var sites=RescueSites;
            if(sites.Count==0){
                Txt(R(x,y+215,327,36),"No mapped sites available",15,Muted,true,1);return;
            }
            int index=RescueStepper(x,y+180,Max(0,sites.IndexOf(emergencySite)),sites.Count,"Site");
            var s=emergencySite=sites[index];
            var tint=RescueTint(s.kind);
            RescueText(R(x,y+217,327,30),RescueName(s),tint,true,16);
            Txt(R(x,y+249,327,21),ParisGeo.Coordinates(s.point),13,Pearl);
            bool fire=emergencyGroup==0;
            if(emergencyGroup==2){
                Txt(R(x,y+274,327,23),"Automated external defibrillator",14,Gold,true);
                Txt(R(x,y+297,327,21),"Mapped location   ·   Availability unknown",12,Muted);
                Txt(R(x,y+317,327,19),s.id?.StartsWith("sncf-")==true?
                    "SNCF Gares & Connexions   ·   ODbL":"RATP   ·   Licence Ouverte",11,Muted);
            }else if(s.road<0){
                Txt(R(x,y+274,327,23),"Outside the dispatch network",13,Gold,true);
                Txt(R(x,y+297,327,21),"No connected road on the playable map.",12,Muted);
            }else{
                int used=fire?s.busy:s.occupied,capacity=fire?e.UnitCount(s):e.BedCount(s);
                string unit=fire?"units busy":"beds committed";
                Txt(R(x,y+273,327,21),$"{used} / {capacity} {unit}   ·   Simulated",13,White,true);
                float share=capacity>0?Clamp01((float)used/capacity):0;
                Fill(R(x,y+300,327,6),Soft,3);
                if(share>0)Fill(R(x,y+300,327*share,6),share>=.85f?Gold:tint,3);
                string service=s.pediatricOnly?"Children only":s.pediatric?"Adults and children":"Adults";
                if(s.samu)service+="   ·   SAMU";
                if(s.smur)service+=$"   ·   SMUR {s.busy}/{e.UnitCount(s)} busy";
                Txt(R(x,y+311,327,20),fire?"Brigade de sapeurs-pompiers de Paris":service,12,Muted);
            }
            if(Button(R(x,y+339,327,31),"Locate on map"))LiveLook(s.point,1050,0,66);
        }
        void RescueImpact(float x,float y){
            var b=wallet.rescueLedger;
            void Pair(float dy,string label,string value,Color tint){
                Txt(R(x,y+dy,156,22),label,13,Pearl);
                Txt(R(x+155,y+dy,172,22),value,13,tint,true,2);
            }
            Txt(R(x,y+143,327,22),"City totals   ·   Since Rescue began",13,Muted,true);
            Pair(167,"Resolved calls",$"{b.resolved:N0}   ·   {b.missed:N0} missed",White);
            Pair(190,"Residents affected",$"{b.patients:N0}   ·   {b.fatalities:N0} fatal",b.fatalities>0?Rose:Mint);
            Pair(213,"Last health change",b.patient==0?"—":b.fatal?"Fatal outcome":$"{b.before} → {b.after}  / 100",Gold);
            Fill(R(x,y+239,327,1),Line);
            Pair(244,"Damaged properties",$"{b.damaged:N0}   ·   {sim.ParisDamagedCount:N0} in repair",White);
            Pair(267,"Property loss",Dollars(b.loss),Gold);
            Pair(290,"Insurance paid",$"{Dollars(b.paid)}   ·   {b.claims:N0} claims",Mint);
            Pair(313,"City spending",Dollars(b.Spent),White);
            Txt(R(x,y+337,327,20),$"Calls {Dollars(b.operations)}   ·   Extra coverage {Dollars(b.coverage)}",12,Muted);
            if(b.lastLoss>0&&(uint)b.lastLot<tiles.Length){
                if(HudLink(R(x,y+357,327,23),$"Last damage   ·   {Money(b.lastLoss)}   ·   Locate property   ›",Mint))
                    LiveLook(Grid.Pos(b.lastLot%Grid.N,b.lastLot/Grid.N),560,0,62);
            }else Txt(R(x,y+357,327,23),"Health and repair outcomes follow the city clock.",12,Muted);
        }

        void RescueSources(float x,float y){
            var e=emergency;
            var h=e.health;
            RescueText(R(x,y+146,327,23),"Stations 2016   ·   BSPP activity "+e.fire.edition,White,true);
            RescueText(R(x,y+170,327,23),"EDs & AEDs   ·   "+e.medical.edition,White,true);
            RescueText(R(x,y+194,327,21),e.sourceNote,Muted);
            Fill(R(x,y+221,327,1),Line);
            RescueText(R(x,y+227,327,22),"Health bulletin   ·   "+(h?.Status??"Baseline demand"),h?.Fresh==true?Mint:Gold,true);
            Txt(R(x,y+250,327,22),h.Detail,12,Muted);
            string Stamp(long t)=>t>0&&t<4102444800?ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(t)).ToString("dd MMM yyyy"):"—";
            Txt(R(x,y+273,327,21),$"Week of {Stamp(h?.Observed??0)}   ·   Fetched {Stamp(h?.Received??0)}",12,Pearl);
            Txt(R(x,y+299,327,22),$"Demand ×{e.demand:0.00}   ·   {e.diverted} diversions   ·   {e.rescued} rescues",13,White,true);
            Txt(R(x,y+323,327,21),$"{e.served} served   ·   {e.waiting} waiting   ·   {e.missed} missed   ·   {e.assisted} AED assists",12,Pearl);
            Txt(R(x,y+350,327,22),"Fictional calls, crews and beds   ·   Game use only",12,Gold,true);
        }

        void RescueMap(float inspector){
            Rect map=R(16,88,inspector-46,H-248);
            bool Project(Vector3 point,out Vector2 screen){
                point.y+=CityGrade.Rise(point);
                var p=cam.WorldToScreenPoint(point+Vector3.up*3);
                screen=new Vector2(p.x/scale,H-p.y/scale);
                return p.z>=cam.nearClipPlane;
            }
            // Give selected objects first choice of screen space. The stepper
            // still reaches every site at zoom levels where pins overlap.
            bool Pin(Vector3 point,string kind,bool selected,string hint,bool unit=false){
                if(!Project(point,out Vector2 p))return false;
                float d=selected?31:kind=="aed"?18:23;
                Rect r=R(p.x-d/2,p.y-d/2,d,d);
                if(!map.Contains(r.min)||!map.Contains(r.max))return false;
                for(int i=0;i<hitCount;i++)if(r.Overlaps(hits[i]))return false;
                BlockInput(r);
                Color tint=RescueTint(kind);
                if(unit){
                    Fill(r,Ink,8);
                    Outline(r,White,8);
                    Fill(R(p.x-11,p.y-9,22,19),White,4);
                    Fill(R(p.x-8,p.y-12,8,4),AirBlue,2);
                    Fill(R(p.x,p.y-12,8,4),Rose,2);
                    Fill(R(p.x-8,p.y-6,16,5),Ink,1);
                    Fill(R(p.x-5,p.y+3,10,3),Ink);
                    Fill(R(p.x-1.5f,p.y,3,9),Ink);
                }else{
                    bool bright=selected||r.Contains(mouseUI);
                    int glyph=kind switch{"Fire" or "fire"=>51,"Flood"=>7,"Crash"=>1,"aed"=>6,_=>9};
                    Fill(r,bright?tint:Ink,d/2);
                    Outline(r,bright?Ink:tint,d/2);
                    Icon(glyph,p.x,p.y,d*.7f,bright?Ink:tint);
                }
                return Action(r,hint);
            }
            if(emergencyTab==2){
                // Repair markers identify simulated property damage only.
                // Medical outcomes stay aggregated, without patient addresses.
                if(wallet.parisRepairs==null)return;
                for(int i=wallet.parisRepairs.Length-1;i>=0;i--){
                    var t=wallet.parisRepairs[i];
                    var target=Grid.Pos(t.lot%Grid.N,t.lot/Grid.N);
                    if(!Project(target,out var p))continue;
                    var r=R(p.x-79,p.y-55,158,42);
                    if(!map.Contains(r.min)||!map.Contains(r.max))continue;
                    bool overlap=false;
                    for(int k=0;k<hitCount;k++)if(r.Overlaps(hits[k])){overlap=true;break;}
                    if(overlap)continue;
                    int days=t.Remaining(wallet.Day);
                    var tint=t.damage>=40?Rose:Gold;
                    BlockInput(r);
                    Fill(R(p.x-2,r.yMax-1,4,14),Ink);
                    Fill(R(p.x-6,p.y-6,12,12),Ink,6);
                    Fill(R(p.x-4,p.y-4,8,8),tint,4);
                    Fill(r,Ink,8);Outline(r,r.Contains(mouseUI)?White:tint,8);
                    Txt(R(r.x+7,r.y+2,144,19),$"{t.use}   ·   {t.damage}% damage",12,tint,true,1);
                    Txt(R(r.x+7,r.y+20,144,19),days==1?"1 repair day left":$"{days} repair days left",12,White,false,1);
                    if(Action(r,"Inspect this simulated repair"))LiveLook(target,560,0,62);
                }
                return;
            }
            if(emergencyTab==1){
                bool SitePin(DispatchSite s)=>Pin(s.point,s.kind,s==emergencySite,RescueName(s));
                if(emergencySite!=null)SitePin(emergencySite);
                foreach(var s in RescueSites)if(s!=emergencySite&&SitePin(s))emergencySite=s;
                return;
            }
            var current=emergencyCall;
            if(current==null)return;
            // Use the dispatcher's road geometry for the current leg only.
            if(current.path is {Length:>1} path&&Event.current.type==EventType.Repaint){
                // The rotated stroke helper uses screen coordinates. Clip
                // each short street segment in the same space as the pins.
                for(int pass=0;pass<2;pass++){
                    bool visible=Project(path[0],out var a);
                    for(int i=1;i<path.Length;i++){
                        bool next=Project(path[i],out var b);
                        if(visible&&next&&map.Contains(a)&&map.Contains(b))
                            AtlasStroke(a,b,pass==0?7:4,pass==0?Ink:RescueTint(current.kind));
                        a=b;visible=next;
                    }
                }
            }
            if(current.station!=null&&Pin(current.position,current.kind,true,"Simulated unit · "+current.stage,true))
                LiveLook(current.position,750,0,63);
            bool Scene(DispatchCall q)=>Pin(q.point,q.kind,q==current,q.kind+" · "+q.stage);
            if(Scene(current))emergencyTab=0;
            foreach(var q in emergency.calls)if(q!=current&&Scene(q)){emergencyCall=q;emergencyTab=0;}
            void Endpoint(DispatchSite s,int group){
                if(s==null||!Pin(s.point,s.kind,false,RescueName(s)))return;
                emergencyTab=1;emergencyGroup=group;emergencySite=s;
            }
            Endpoint(current.station,current.station?.smur==true?1:0);
            Endpoint(current.hospital,1);
        }
    }
}
