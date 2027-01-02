using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        void UpdateParisEvents(){
            var plan=sim.mobility;
            if(midnightPending||midnightRequested||preparing!=0)return;
            plan.Read(ParisPlaying?liveParis.pulse.calendar:null);
            if(ParisPlaying)plan.Reports(liveParis.data);
            if(plan.dirty){
                DrainResponses();
                // The regular refresh republishes mode choice, regional residents
                // and the ticket inventory as a unit, including missed trips.
                sim.Refresh();InvalidateDailyRoutes();
                passengers.Dispatch(localTime*60,FastRouteRevision);
                view.Changed(false,sim);RefreshMap(false);
            }
            plan.ReadTravel(ParisPlaying?liveParis.data:null,liveParis?.transit?.mainline,liveParis?.velib);
            if(sim.localParis!=null)TickDistricts();
            plan.Update(localTime*60,traffic.Conditions,ParisPlaying?liveParis.data:null);
        }

        static readonly string[] scenarios={"football","stadium","strike","march","riot","concert","festival"};
        static readonly string[] scenarioLabels={"PSG","Stade","Grève","March","Émeute","Bercy","Festival"};
        void ParisEventHud(ParisMobility p){
            float x=W-378,y=(CityBarVisible?16:88)+(ParisPlaying?50:0);
            if(!RidingParis&&inspectArea<0){
                if(sim.localParis!=null)DistrictButton(p,x-110,y);
                if(ParisPlaying||emergency!=null){
                    Card(R(x,y,98,32),10);
                    if(HudTab(R(x,y,98,32),"Rescue",EmergencyVisible,"Emergency services and simulated dispatch"))
                        ToggleEmergency(p);
                }
                Card(R(x+103,y,94,32),10);
                if(Button(R(x+103,y,94,32),"Crime",p.crimeOpen)){CloseEmergency();CrimeToggle(p);}
            }
            Card(R(x+202,y,153,32),10);
            if(Button(R(x+207,y,148,32),p.scenario!=null?"Scenario active":p.off?"Events off":$"Events   ·   {p.active} active",p.open)){
                CloseEmergency();p.open=!p.open;p.crimeOpen=false;
            }
            if(LocalVisible){DistrictCard(x,y+37);return;}
            if(EmergencyVisible){EmergencyCard(x,y+37);return;}
            if(CrimeVisible){CrimeCard(x,y+37);return;}
            if(!p.open)return;
            // Trace only the current city event, never a speculative route
            // for an announcement with no published itinerary.
            foreach(var w in p.today){
                if(w.row.area||w.Wave(localTime*60)<=0||!w.Major)continue;
                Vector2 Project(Vector3 point){
                    var pt=cam.WorldToScreenPoint(point+Vector3.up*2);
                    return pt.z<0?new Vector2(-1,-1):new Vector2(pt.x/scale,H-pt.y/scale);
                }
                if(w.row.path!=null)for(int i=1;i<w.row.path.Length;i++){
                    var a=Project(w.row.path[i-1]);var b=Project(w.row.path[i]);
                    if(a.y>0&&b.y>0)AtlasStroke(a,b,3,Gold);
                }
                Vector2 v=Project(w.Point(localTime*60));
                if(v.x<18||v.x>x-12||v.y<80||v.y>H-55)continue;
                Fill(R(v.x-11,v.y-11,22,22),Ink,11);
                Fill(R(v.x-6,v.y-6,12,12),w.row.kind=="riot"?Rose:Gold,6);
                if(R(v.x-13,v.y-13,26,26).Contains(mouseUI))tip=w.row.text+" · "+w.row.source;
            }
            y+=37;
            Card(R(x,y,355,359),12);
            x+=14;
            Txt(R(x,y+8,126,24),p.date.ToString("ddd d MMM"),15,White,true);
            if(Button(R(x+118,y+6,94,27),p.all?"All listings":"Highlights",p.all)){
                p.all=!p.all;p.selected=0;p.Choices();
            }
            if(Button(R(x+217,y+6,110,27),p.off?"Calendar off":"Calendar on",!p.off)){
                p.off=!p.off;p.dirty=true;
            }
            Txt(R(x,y+36,327,22),$"Road pressure  +{Min(100,p.wide+p.peak)} max    ·    {p.closed.Count} blocked cells",13,Pearl);
            Txt(R(x,y+58,327,22),$"{passengers.VisitorLoad:N0} event riders aboard    ·    {passengers.Unassigned:N0} unfilled legs",13,Mint,true);
            var effects=R(x,y+80,327,22);
            bool detours=p.BikeSwitches+p.AffectedTrains>0;
            Txt(effects,detours?$"Model   ·   SNCF disruptions {p.AffectedTrains}   ·   Vélib’ riders {p.BikeSwitches}":
                $"{passengers.EventLines} services affected today    ·    model estimates",12,Muted);
            if(detours&&effects.Contains(mouseUI))
                tip="Game estimates · delayed and cancelled departures add station traffic. Available bikes replace some taxi trips.";
            int n=p.choices.Count;
            if(n>0){
                p.selected=(p.selected+n)%n;
                var q=p.choices[p.selected];
                if(Button(R(x,y+109,32,29),"‹"))p.selected=(p.selected+n-1)%n;
                if(Button(R(x+295,y+109,32,29),"›"))p.selected=(p.selected+1)%n;
                var title=R(x+40,y+109,253,29);
                Txt(title,ParisShort(q.text,29),14,White,true,1);
                if(title.Contains(mouseUI))tip=q.text+" · "+q.source;
                var start=ParisGeo.Local(DateTimeOffset.FromUnixTimeSeconds(q.at));
                Txt(R(x,y+140,327,21),start.ToString(q.historical?"dd MMM yyyy":"dd MMM  HH:mm")+"   ·   "+ParisShort(q.source,29),12,Pearl);
                if(Button(R(x,y+166,100,29),q.area?"Citywide":"Locate"))LiveLook(q.point,q.area?3200:440,12,57);
                if(Button(R(x+105,y+166,108,29),"Try now"))Preview(q);
                if(!string.IsNullOrEmpty(q.link)&&Uri.TryCreate(q.link,UriKind.Absolute,out var uri)&&uri.Scheme=="https"){
                    if(Button(R(x+218,y+166,109,29),"Source ↗"))Application.OpenURL(uri.AbsoluteUri);
                }else Txt(R(x+219,y+166,108,29),ParisShort(q.kind,13),12,Muted,false,1);
            }else Txt(R(x,y+123,327,47),"No cached listings. Scenarios work offline.",13,Pearl,false,1);
            Txt(R(x,y+204,328,21),"Simulate now   /   city clock",13,White,true);
            for(int i=0;i<scenarios.Length;i++){
                if(Button(R(x+i%4*83,y+231+i/4*33,78,29),scenarioLabels[i],p.scenario?.row.kind==scenarios[i])){
                    Preview(ParisMobility.Sample(scenarios[i]));
                }
            }
            if(Button(R(x+249,y+264,78,29),"Clear")){p.scenario=null;p.dirty=true;}
            var current=p.scenario;
            if(current==null)foreach(var w in p.today)if(w.Wave(localTime*60)>0&&(current==null||w.Major))current=w;
            if(current!=null&&p.scenario!=null)current=p.today.Find(w=>w.row==p.scenario.row)??current;
            string note=current==null?"No active event":(current.row==p.scenario?.row?"Scenario · ":"Calendar · ")+current.row.text;
            if(Button(R(x,y+302,327,29),ParisShort(note,39))&&current!=null)
                LiveLook(current.Gateway(localTime*60),235,15,55);
            if(R(x,y+302,327,29).Contains(mouseUI))tip=note;
            var counts=R(x,y+332,327,21);
            Txt(counts,$"Boardings / h    Bus {p.busHour:N0}    Tram {p.tramHour:N0}",12,Muted);
            if(counts.Contains(mouseUI))tip=$"{p.busAboard:N0} aboard {p.busVehicles:N0} buses · {p.busLeft:N0} missed boardings today · {p.busTransfers:N0} rail to bus transfers";
            void Preview(CityPulse.Row row){
                p.TryNow(row,localTime*60);
                LiveLook(p.scenario.Gateway(localTime*60),row.area?2650:250,6,57);
            }
        }
    }
}
