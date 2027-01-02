using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        const float AddressWidth=332,AddressHeight=323;
        (CityState city,int lot,int day,int visits,int missed,Kind kind) parkingFollow;
        bool cardsOpen,returnToCards,showReports;
        bool SimpleCard=>ShowingCards&&addressTab==0&&openIssues==null&&!showReports&&serviceTab<0&&expandedLot<0&&!CanRetrace;
        int addressTab,dragCard=-1;
        Vector2 dragOffset;
        Rect addressRosterKey;
        readonly Vector2[] cardPos=new Vector2[2];
        readonly bool[] placedCard=new bool[2];
        static readonly string[] addressTabs={"Today","Activity","Access","Why"};
        bool CardLot(int id)=>(uint)id<Count&&tiles[id].kind>=Kind.Homes&&tiles[id].kind!=Kind.Parking&&tiles[id].lotParent==0&&!Catalog.ForSale(tiles[id]);
        bool ShowingCards=>cardsOpen&&CityBarVisible&&panel==Panel.Inspect&&detail<0&&CardLot(selected);
        void StreetCard(int id){
            streetPageLot=-1;showReports=false;if(!CardLot(compareLot))addressTab=0;
            showPinned=false;
            InspectLot(id);
            permitCard=CityBarVisible&&panel==Panel.Projects&&watchLot>=0&&Catalog.ForSale(tiles[watchLot]);
            cardsOpen=CityBarVisible&&panel==Panel.Inspect&&CardLot(selected);
            if(cardsOpen){
                serviceTab=-1;
                // Keep the provider and Back shortcuts visible on a monitored warning.
                foreach(var c in journal)if(!c.closed&&System.Array.IndexOf(c.lots,selected)>=0){showReports=true;break;}
            }
            openIssues=null;
        }
        void ResetCards(){
            showReports=false;trail.Clear();sourceRevision=expandedLot=-1;
            placedDesk=movingDesk=false;serviceTab=deskLot=-1;deskCity=null;trace=null;environment=null;series=null;
            streetPageLot=traceRevision=-1;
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
        bool StackCards=>(Screen.width<=1280||Screen.height<=720||largerText);
        Rect AddressRect(int slot,int lot){
            var p=cam.WorldToScreenPoint(SearchPosition(lot));
            float px=p.x/scale,py=H-p.y/scale;
            bool pair=compareLot>=0&&compareLot!=selected;
            if(StackCards)pair=false;
            var at=placedCard[slot]?cardPos[slot]:pair?new Vector2(slot==1?22:W-AddressWidth-22,H*.24f):
                p.z<=0?new Vector2(W-AddressWidth-22,91):
                new Vector2(px+AddressWidth+54<W?px+35:px-AddressWidth-35,py-48);
            if(StackCards&&compareLot>=0&&compareLot!=selected&&!placedCard[slot]){
                at.x=px>W/2?15:W-AddressWidth-15;
                at.y=H*.24f;
            }
            float low=BarTop-AddressHeight-(layer==Layer.Natural?78:108);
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
            if(StackCards&&pair){
                int at=showPinned?compareLot:selected;
                var single=AddressRect(showPinned?1:0,at);
                single.y=Max(118,single.y);
                Card(R(single.x,single.y-39,single.width,37),8);
                if(LotTab(R(single.x+4,single.y-36,159,31),"Selected",!showPinned)){showPinned=false;return;}
                if(LotTab(R(single.x+169,single.y-36,159,31),"Pinned",showPinned)){showPinned=true;return;}
                AddressAnchor(single,at,showPinned?Gold:Mint);
                AddressCard(single,showPinned?1:0,at);return;
            }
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
        string MoreConstraints(int lot,Tile t){
            var first=sim.NextLevel(lot,out _);
            if(first==Growth.Eligible)return "Waiting for builders";
            var next=sim.NextConstraint(lot,out int demand,first);
            if(next==Growth.Eligible)return "Other growth checks pass";
            string Name(Growth gate)=>gate switch{
                Growth.Return=>"Return",Growth.Access=>"Access",Growth.Reserve=>"Reserves",
                Growth.Mood=>$"Mood {t.mood}%",Growth.Demand=>$"Demand {demand}%",
                Growth.Occupancy=>"Occupancy",_=>"Limit"};
            var last=sim.NextConstraint(lot,out _,next);
            return "Also   ·   "+Name(next)+(last==Growth.Eligible?"":"   /   "+Name(last));
        }

        (string title,string hint,Layer map) CardReason(int id,Tile t,Operations r){
            if(Zoned(t.kind)&&!t.mapped&&t.build==0){
                if(t.level==0){
                    var wait=sim.WaitingOn(id,out int local);
                    return (Issue(wait,local,id),Advice(id,wait,local),wait==Permit.Power||wait==Permit.Both?Layer.Power:
                        wait==Permit.Water?Layer.Water:wait==Permit.Road?Layer.Traffic:Layer.Zones);
                }
                if(t.distress>0){
                    bool vacant=t.declineCause==Viability.NoTenant,easing=t.connected&&t.power&&t.water&&t.mood>=22&&!vacant;
                    string source=!t.connected?"Road":!t.power?"Power":!t.water?"Water":t.mood<22?"Mood":"No tenant";
                    return (easing?"Recovering   ·   "+((t.distress+1)/2)+" good days left":source+"   ·   Decline risk "+t.distress+" / 75",
                        easing?"Services restored and mood stable":vacant?"Too few workers or customers, or two failures in a year":"Check access, utilities and mood",
                        !t.connected?Layer.Traffic:!t.power?Layer.Power:!t.water?Layer.Water:Layer.Noise);
                }
            }
            if(t.build>0)return ($"Opens in {t.build} construction days","Check the construction pipeline",Layer.Zones);
            if(!t.connected)return ("No street access","Connect the entrance to a public street",Layer.Traffic);
            if(!t.power)return ("No power at this address","Check local generation and connections",Layer.Power);
            if(!t.water)return ("No water at this address","Check supply on this network",Layer.Water);
            var state=t.condition;
            if(state.daysLeft>0)return (StageLabel(t),"Open during work   ·   No moves",Layer.Zones);
            if(state.damage>0)return (StageLabel(t),"Unsafe spaces "+state.unsafeSpace+"   ·   Why → Rescue",Layer.Value);
            if(state.closed>0)return (state.closed+" spaces closed",state.goodDays+" / 30 healthy days   ·   Why → Rescue",Layer.Value);
            if(state.Warning){
                bool value=state.valueDays>=state.demandDays;
                return (value?"Low value   ·   "+state.valueDays+" days":"Weak demand   ·   "+state.demandDays+" days",
                    "Review at 90 days   ·   Why → Rescue",value?Layer.Value:Layer.Employment);
            }
            if(r.Kind==Kind.Shops&&r.Shortfall>0){
                int front=sim.Frontage(id);
                if((uint)front<Count&&tiles[front].submergedRoad)
                    return ("Loading road flooded","Wait for drainage or restore access",Layer.Traffic);
                if(sim.LoadingPoint(front,out _)<0)
                    return ("No loading route","Restore a two-way truck connection",Layer.Traffic);
            }
            if(r.Bankrupt)return ("Premises to let",t.declineCause==Viability.NoTenant?r.ViewingNote:
                (r.Lease!=0?"Branch viewing on day ":"Next viewing on day ")+r.ClosedUntil,Layer.Productivity);
            if(Catalog.Business(r.Kind)&&r.Troubled)
                return (r.TradingState+"   ·   "+Money(r.Capital)+" cash","Review sales, costs and pay",Layer.Productivity);
            if(r.Kind==Kind.Shops&&r.ClosingMinute<=r.OpeningMinute)
                return ("Shop closed today",r.Crew.Hired>0?"All staff are absent":"Hire staff to open the shop",Layer.Employment);
            if(r.TurnedAway>0)return ($"{r.TurnedAway} pupils without seats","Check teacher cover or add places",Layer.Education);
            if(t.condition.suspended>0&&r.Move==FirmMove.Paused&&sim.State.frozenJobs==0)return ($"{t.condition.suspended} vacancies on hold","Recruitment resumes when more workers are available",Layer.Employment);
            if(t.condition.suspended>0&&r.Move==FirmMove.Trimmed&&sim.State.frozenJobs==0)return ($"{t.condition.suspended} posts closed to stop losses","Posts reopen as orders recover",Layer.Employment);
            if(t.condition.suspended>0)return ($"{t.condition.suspended} jobs frozen in downturn","Posts reopen as business demand recovers",Layer.Employment);
            if(r.Crew.Vacancies>0)return ($"{r.Crew.Hired} of {r.Crew.Positions} jobs filled",r.ManualHiring?"Review manual hiring in the staff roster":"Check local labor supply and pay",Layer.Employment);
            if(r.Shortfall>0&&r.Kind==Kind.Shops)return ($"{r.Delivered} of {r.Requested} goods supplied","Check sourcing and delivery routes",Layer.Duration);
            if(Zoned(t.kind)&&!t.mapped){
                var gate=sim.NextLevel(id,out int demand);
                var map=gate switch{
                    Growth.Mood=>Layer.Noise,Growth.Occupancy=>Layer.Employment,
                    Growth.Limit when ValueBinds(id,t)=>Layer.Value,_=>Layer.Zones};
                if(gate==Growth.Reserve){
                    sim.SiteSupply(t.group,out int spare,out _);map=spare<=0?Layer.Power:Layer.Water;
                }
                if(addressTab==3)return (DevelopmentText(id,t),MoreConstraints(id,t),map);
                return (DevelopmentText(id,t),gate==Growth.Eligible?"Builders take the best returns first":
                    "Show "+Layers[(int)map]+"   ·   Day "+wallet.Day,map);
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
            string title=LotTitle(lot);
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
            if(streetPageLot==lot){
                if(addressTab==3)RescueCard(x,y,lot,t);
                else TraceCard(x,y,lot,t,report);
                return;
            }
            int tabWidth=76;
            for(int j=0;j<addressTabs.Length;j++)if(LotTab(R(x+j*tabWidth,y+56,tabWidth-4,30),addressTabs[j],addressTab==j)){addressTab=j;serviceTab=-1;expandedLot=-1;}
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
            if(addressTab==3){
                if(lot==doorLot&&returnFromClose!=null){
                    Txt(R(x,y+90,302,25),doorEvent+"   ·   Now ↓",13,Gold,true);
                }else{
                    string era=t.constructionEra switch{1=>"Founding",2=>"Expansion",3=>"Modern",_=>"Day "+wallet.Day};
                    string plan=t.rules.Planned?$"{t.rules.minFloors}–{t.rules.maxFloors} floors":"Standard zoning";
                    if(wallet.WorkHistory==null)Row(0,era+"  ·  Level "+t.level,plan);
                    else{
                        var row=R(x,y+90,302,25);
                        Txt(row,era+"  ·  Level "+t.level+"  ›",13,Mint,true);
                        Txt(row,plan,13,White,true,2);
                        if(Action(row,"Compare neighborhood jobs and wages")){
                            OpenWorkHistory(lot,home&&!Catalog.Mixed(t));return;
                        }
                    }
                }
                if(home&&Catalog.Mixed(t)){
                    if(LotTab(R(x,y+115,302,25),$"Shop staff   {report.Crew.Hired} / {report.Crew.Positions}   ·   Find staff ›")){
                        BeginJobs(lot,false);return;
                    }
                    Row(2,"Residents   /   space",$"{t.people} / {Catalog.Capacity(t)}");
                }else if(home){
                    Row(1,"Residents   /   space",$"{t.people} / {Catalog.Capacity(t)}");
                    var stress=sim.Property(lot).Stress;
                    Row(2,"Housing stress",stress.ToString(),stress>0);
                }else{
                    Row(1,"Staff   /   posts",$"{report.Crew.Hired} / {report.Crew.Positions}",report.Crew.Vacancies>0);
                    Row(2,shop?"Goods delivered":"Daily absences",shop?$"{report.Delivered} / {report.Requested}":report.Today.Absent.ToString(),shop&&report.Shortfall>0);
                }
                int gaps=StreetGaps(t);
                var p=parkingFollow;
                if(p.city==wallet&&p.lot==lot&&t.kind==p.kind){
                    var now=traffic.Parking.AtDoor(lot);
                    string after=wallet.Day<=p.day||midnightPending?"next day":now.visits==0?"no trips":$"{now.missed}/{now.visits}";
                    Row(3,"Misses / trips per day",$"{p.missed}/{p.visits} → {after}",now.missed>0);
                }else Row(3,"Service gaps",gaps+"   ·   "+StageLabel(t),gaps>0||t.distress>0||t.condition.Warning);
            }else if(addressTab==0){
                if(RosterRow(!home,home?"Residents":"Staff"))return;
                if(LatestTitle(lot,out int page,out int titleIndex,out var stamp)){
                    if(LotTab(R(x,y+115,302,24),stamp+"   ·   History ›")){TitleHistory(page,titleIndex);return;}
                }else Row(1,"Day "+wallet.Day,home?sim.Property(lot).Households+" households":report.Today.Absent+" absent today");
                Fill(R(x,y+141,302,1),Line);
                if(shop&&!Catalog.Office(t)&&!home){
                    int minute=FloorToInt(localTime*60),stock=sim.ShopStock(lot,minute);
                    Row(2,"Stock · "+ClockText(minute),stock+" items",stock==0);
                    Row(3,"Supply today",report.Delivered+" / "+report.Requested+" items",report.Shortfall>0);
                }else if(home){
                    Row(2,"Services today",StreetGaps(t)+" gaps",StreetGaps(t)>0);
                    Row(3,"Land value",t.value+" / 100"+(t.blockWeeks!=0?"   ("+Signed(t.BlockValue)+" local)":""),t.blockWeeks<0);
                }else{
                    Row(2,"Services today",StreetGaps(t)+" gaps",StreetGaps(t)>0);
                    Row(3,"Available capacity",Catalog.ReadyCapacity(t)+" today");
                }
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
                int street=sim.Frontage(lot);
                bool flooded=(uint)street<Count&&tiles[street].submergedRoad;
                bool lost=t.connected&&sim.LoadingPoint(street,out _)<0;
                Row(0,"Road",!t.connected?"No street":flooded?"Flooded":lost?"No vehicle route":"Connected",!t.connected||lost||flooded);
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
            if(home&&addressTab==0&&t.blockCause!=0&&t.level>0&&t.build==0&&t.connected&&t.water&&t.power&&t.condition.damage==0){
                reason=($"Block · {t.BlockStage}   {Signed(t.BlockMood)} mood",t.BlockAdvice,Layer.Value);
            }
            var note=R(x-3,y+196,308,58);
            Fill(note,note.Contains(mouseUI)?HoverHarbor:Recess,7);
            Txt(R(x+7,y+199,269,26),reason.title,14,ink,true);
            Txt(R(x+7,y+223,278,25),reason.hint,12,Pearl);
            Txt(R(x+282,y+208,16,28),"›",20,Mint,true);
            if(reason.map==Layer.Productivity&&Catalog.Business(report.Kind)){
                if(Action(note,"Review this address")){
                    ShowBusiness(lot);
                    if(!report.Bankrupt&&firmLot==lot)StartReview();
                    return;
                }
            }else if(Action(note,"Show "+Layers[(int)reason.map])){CardLayer(reason.map);return;}
            if(addressTab==3){
                int at=Watched(lot);
                bool active=at>=0&&SameSite(streetReadings[at]);
                if(Button(R(x,y+268,87,37),active?"Tracked":"Track",active)){
                    if(!active)TrackStreet(lot);else OpenWatch(lot);return;
                }
                bool watchedJob=active&&streetReadings[at].job!=null;
                bool employment=home||report.Crew.Positions>0||watchedJob;
                string action=watchedJob?"Follow hire":home?"Find work":employment?"Find staff":"Street map";
                if(Button(R(x+93,y+268,120,37),action)){
                    if(employment)BeginJobs(lot,home);else OpenWatch(lot);
                    return;
                }
                if(Zoned(t.kind)&&!t.mapped){
                    if(Button(R(x+219,y+268,83,37),"Rescue")){chosenWork=Intervention.Wait;streetPageLot=lot;}
                }else if(Button(R(x+219,y+268,83,37),"Details")){
                    if(lot!=selected)InspectLot(lot);cardsOpen=false;profile=ProfilePage.Summary;
                }
                return;
            }
            if(addressTab==1){
                if(Button(R(x,y+268,87,37),"Trace")){streetPageLot=lot;traceSlot=traceMode=0;return;}
            }else if(addressTab==0&&lot==selected){
                if(Button(R(x,y+268,87,37),showReports?"Hide":"Reports",showReports)){
                    showReports=!showReports;serviceTab=-1;expandedLot=-1;return;
                }
            }else if(Button(R(x,y+268,87,37),"Locate"))GoToLot(lot,Max(96,view.heights[lot]*3));
            if(addressTab==0&&decisions.Exists(d=>d.lot==lot&&d.retired<0)){
                if(Button(R(x+93,y+268,120,37),"Follow-up")){
                    decisionIndex=decisions.FindIndex(d=>d.lot==lot&&d.retired<0);Gazette(6);return;
                }
            }else if(addressTab==1&&(t.kind==Kind.Homes||t.kind==Kind.Clinic||t.kind==Kind.Shops)){
                if(Button(R(x+93,y+268,120,37),t.kind==Kind.Clinic?"Catchment":t.kind==Kind.Homes?"Residents":"Shift report")){
                    Neighbourhood(id:lot,tab:t.kind==Kind.Clinic?1:t.kind==Kind.Homes?2:0);return;
                }
            }else if(Button(R(x+93,y+268,120,37),"Employment")){CardLayer(Layer.Employment);return;}
            if(Button(R(x+219,y+268,83,37),"Details")){
                if(lot!=selected)InspectLot(lot);
                cardsOpen=false;profile=ProfilePage.Summary;
            }
        }
    }
}
