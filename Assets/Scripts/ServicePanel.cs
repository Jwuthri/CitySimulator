using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Kind[] ServiceKinds={Kind.Road,Kind.Power,Kind.Water,Kind.Park,Kind.School,Kind.Clinic};
        static readonly string[] LocalViews={"Road","Power","Water","Park","School","Clinic","Building details","Land value","Traffic","Pollution","Local mood"};
        static readonly Layer[] Coverage={Layer.Traffic,Layer.Power,Layer.Water,Layer.Parks,Layer.Education,Layer.Health,Layer.Zones,Layer.Value,Layer.Traffic,Layer.Pollution,Layer.Natural};
        static readonly string[] FixService={
            "Connect the lot to a nearby street.",
            "Extend the grid or add a power plant.",
            "Connect a water facility to this grid.",
            "Place a park closer to this lot.",
            "Connect a school near this address.",
            "Place a clinic on this street network."
        };
        bool fromSummary;
        int detail=-1,sourceLot=-1,serviceRevision=-1;
        bool showLotStats,settingBudget;
        int proposedFunding,pupilId=-1;
        Layer priorLayer;
        static bool Covered(Tile t,int n)=>n switch{
            0=>t.connected,1=>t.power,2=>t.water,3=>t.park,4=>t.education,5=>t.health,_=>false
        };
        void ExitDetail()
        {
            cardsOpen=false;dragCard=-1;ResetProfile();showLotStats=settingBudget=false;
            if(detail<0)return;
            detail=sourceLot=-1;layer=priorLayer;RefreshMap();
        }

        void LocalView(int index)
        {
            if(detail<0){
                fromSummary=profile==ProfilePage.Summary;
                priorLayer=layer;
            }
            layer=Coverage[index];detail=index;pupilId=-1;providerPage=0;
            serviceRevision=-1;
            ReadSource();
            RefreshMap();
            FrameService();
        }

        void ReadSource()
        {
            if(serviceRevision==sim.Revision)return;
            sourceLot=detail<6?sim.Provider(selected,ServiceKinds[detail]):-1;
            AssignProvider();serviceRevision=sim.Revision;
        }

        void FrameService()
        {
            Vector3 here=Footprint.At(selected,tiles[selected]).Center;
            Vector3 there=sourceLot<0?here:Footprint.At(sourceLot,tiles[sourceLot]).Center;
            goal=(here+there)*.5f+Vector3.up*Min(50,Max(5,view.heights[selected]*.58f));
            goalDistance=Clamp(Max(detail==6?112:280,view.heights[selected]*2.6f)+(here-there).magnitude*1.65f,105,13800);
            goalTilt=detail==6?35:66;
        }

        void BackToLot()
        {
            ExitDetail();
            if(fromSummary)profile=ProfilePage.Summary;
            GoToLot(selected,Max(158,view.heights[selected]*3));
        }

        void ServicePins()
        {
            if(detail<0||panel!=Panel.Inspect||Event.current.type!=EventType.Repaint)return;
            void Mark(int id,string label,Color color)
            {
                var at=Footprint.At(id,tiles[id]).Center+Vector3.up*(view.heights[id]+.6f);
                var v=cam.WorldToScreenPoint(at);
                float x=v.x/scale,y=(Screen.height-v.y)/scale;
                if(v.z<=0||x<55||x>W-386||y<130||y>H-88)return;
                int sign=id==selected?1:-1;
                Fill(R(x-1,y+(sign<0?-22:0),2,22),color);
                Fill(R(x-5,y-5,10,10),color,5);
                float cy=y+sign*34;
                Fill(R(x-50,cy-14,100,28),Ink,9);
                Txt(R(x-50,cy-14,100,28),label,13,color,true,1);
            }
            if(assigned&&sourceLot>=0&&sourceLot!=selected){
                var a=Footprint.At(selected,tiles[selected]).Center+Vector3.up*(view.heights[selected]+.6f);
                var b=Footprint.At(sourceLot,tiles[sourceLot]).Center+Vector3.up*(view.heights[sourceLot]+.6f);
                if(cam.WorldToScreenPoint(a).z>0&&cam.WorldToScreenPoint(b).z>0){
                    DesignLine(Project(a),Project(b),5,Ink);DesignLine(Project(a),Project(b),2,Mint);
                }
            }
            if(detail==1||detail==2){foreach(int id in providers)if(id!=selected)Mark(id,"+"+Catalog.Supply(tiles[id]),Gold);}
            else if(sourceLot>=0&&sourceLot!=selected)Mark(sourceLot,assigned?"Assigned":LocalViews[detail],Gold);
            Mark(selected,"This lot",Mint);
        }

        void ServiceButtons(float x,float y,Tile t)
        {
            for(int n=0;n<6;n++){
                Rect r=R(x+n%3*104,y+n/3*34,98,28);
                bool ok=Covered(t,n),on=detail==n;
                Color tone=on?Mint:ok?White:Gold;
                SelectionMark(r,on);
                Txt(R(r.x,r.y,85,28),LocalViews[n],13,tone,true,1);
                Txt(R(r.x+77,r.y-1,16,28),on?"✓":"›",16,tone,true,1);
                if(Action(r,LocalViews[n]+(ok?"   /   Check coverage":"   /   Find out what is missing"))){LocalView(n);return;}
            }
        }

        // A second site is a like-for-like estimate within the same catchment.
        // Never count unfilled jobs as seats that can be used this shift.
        bool compareSchoolSite;
        void CapacityOptions(Tile current,int served,int waiting,int ready){
            bool school=current.kind==Kind.School;
            bool online=current.connected&&current.power&&current.water;
            const float x=39,y=146;
            LotCard(R(22,y-12,354,411));
            Txt(R(x,y,320,27),school?"Classroom options":"Clinic options · current shift",18,White,true);
            Txt(R(x,y+31,320,23),online?$"{served} served   ·   {waiting} waiting   ·   {ready} staffed":"Restore roads, power and water first",14,online?Mint:Gold);
            var day=school?new SchoolDay(current,sim.Report(selected)):default;
            void Option(int row,string title,Tile candidate,int upfront,bool second=false){
                float top=y+66+row*89;
                Fill(R(x,top-4,318,1),Line);
                if(!school||row==0)candidate.serviceCut=0;
                int openCost=Catalog.Upkeep(candidate)-(second?0:Catalog.Upkeep(current));
                candidate.jobs=Catalog.JobCapacity(candidate);
                int capacity=school?candidate.jobs*Catalog.PupilsPerTeacher:Catalog.OnDuty(candidate,(int)(localTime*60));
                int hires=Max(0,candidate.jobs-(second?0:current.jobs));
                int gain=online?Min(waiting,Max(0,capacity-(second?0:served))):0;
                int expense=Catalog.Upkeep(candidate)-(second?0:Catalog.Upkeep(current));
                Txt(R(x,top,210,26),title,15,White,true);
                Txt(R(x+202,top,115,26),Money(upfront)+" once",13,Gold,true,2);
                if(school){
                    Txt(R(x,top+27,320,23),$"{hires} open posts · {Signed(openCost)} to {Signed(expense)} $/mo",13,Pearl);
                    string upper=second?"lessons unknown":$"+0–{Min(day.Short,hires*Catalog.PupilsPerTeacher)} lessons";
                    Txt(R(x,top+50,320,22),$"With hires · +0–{gain} in · {upper}",13,Muted);
                }else{
                    Txt(R(x,top+27,320,23),$"{capacity} at funded limit   ·   {hires} hires   ·   +{Money(expense)}/mo",13,Pearl);
                    Txt(R(x,top+50,320,22),$"Immediate gain 0   ·   Up to {gain} from queue",13,Muted);
                }
            }
            Option(0,school?"Restore local funds":"Fund and fill posts",current,0);
            var larger=current;
            if(current.quality<3){
                larger.quality++;Option(1,school?"Expand · no hires":"Expand and fill",larger,UpgradeCost(larger));
            }else Txt(R(x,y+170,318,26),"Expansion limit reached",15,Muted);
            var other=current;other.quality=0;other.jobs=0;other.serviceCut=0;
            if(!school||compareSchoolSite)Option(2,"Second site",other,Catalog.Price(other),true);
            else{
                int vacancies=sim.LocalVacancies(selected,sim.Report(selected));
                int gain=online&&vacancies>0?Min(waiting,Max(0,ready+Catalog.PupilsPerTeacher-served)):0;
                Txt(R(x,y+237,320,22),$"One teacher   ·   up to {gain} from this queue",14,Mint,true);
                Txt(R(x,y+260,320,22),$"Before intake · +0–{(vacancies>0?Min(day.Short,Catalog.PupilsPerTeacher):0)} lessons · $0 once",13,Pearl);
                if(vacancies>0){
                    for(int i=0;i<2;i++)if(Button(R(x+162*i,y+287,156,32),i==0?"Hire teacher":"Transfer staff")){
                        ListOccupants(true);hiring=choosing=true;transfers=i==1;candidateRevision=-1;candidatePage=candidateId=0;return;
                    }
                }else Txt(R(x,y+288,320,25),"No open posts at this budget",14,Muted);
            }
            if(school&&Button(R(x+162,y+331,158,28),compareSchoolSite?"Staff options":"Second site"))compareSchoolSite=!compareSchoolSite;
            if(Button(R(x,y+331,school?155:320,28),"Compare on map   ›")){CompareAt(selected);return;}
            if(school){
                Txt(R(x,y+362,200,25),$"{Money(Catalog.Upkeep(current))}/mo · {day.Delivered}/{day.present} lessons",13,Muted);
                if(Button(R(x+200,y+362,120,26),"Track waiting")){
                    sim.TrackQueue(selected,selected,current,current.group,0);
                    sim.ReadSchool();
                    Notify("Tracking current pupils · see service results");
                }
            }else Txt(R(x,y+359,320,23),"Same footprint and reach until placed on map.",13,Muted);
        }

        void ExpandService(){BeginRenovation();improve=true;ApplyRenovation();}
        void ServiceSheet(float x,float y,Tile t)
        {
            bool school=t.kind==Kind.School,clinic=t.kind==Kind.Clinic,park=t.kind==Kind.Park;
            var report=sim.Report(selected);
            var full=t;full.serviceCut=0;
            int served,capacity,queue=0;
            string label,summary;
            bool response=Catalog.Response(t.kind);
            if(response){
                label="Units served";
                served=t.coverage[t.kind-Kind.Waste];
                capacity=Catalog.ReadyCapacity(t);
                summary=Catalog.UnitsPerWorker(t.kind)+" units per worker   ·   "+Catalog.Reach(t,wallet.Outreach)+" tile reach";
            }else if(school){
                label="Pupils enrolled";
                served=report.Enrollment;
                capacity=t.jobs*Catalog.PupilsPerTeacher;
                summary=t.parcel.Active?$"{Catalog.Posts(t)*Catalog.PupilsPerTeacher} total seats   ·   {report.TurnedAway} waiting":
                    Catalog.PupilsPerTeacher+" seats per teacher   ·   "+report.TurnedAway+" waiting";
            }else if(clinic){
                ReadVisits();
                int waiting=0,now=(int)(localTime*60);
                served=0;
                foreach(var patient in visits){
                    var visit=patient.Visit;
                    if(visit.Arrival>now)continue;
                    if(visit.Start>now)waiting++;else if(visit.Finish>now)served++;
                }
                label="Patients in care";
                capacity=Min(Catalog.Rooms(t),report.Crew.OnDuty(now));
                queue=waiting;
                summary=capacity+" of "+Catalog.Rooms(t)+" rooms staffed   ·   "+waiting+" waiting";
            }else if(park){
                label="Park reach";
                served=t.connected?Catalog.Reach(t,false):0;capacity=Catalog.Radius(full);
                summary=t.gardenShut?"No public entrance connected":"Coverage in tiles at the current budget";
            }else{
                label="Network load";
                sim.CapacityAt(selected,t.kind,out served,out capacity);
                summary=t.build>0?"Under construction   ·   No output":!t.connected?"Street connection closed   ·   No output":
                    "This plant supplies "+Catalog.Supply(t).ToString("N0")+" units";
            }
            if(response && t.jobs==0)summary="Awaiting staff   ·   Check hiring and vacancies";
            if(t.kind==Kind.Waste)PickupReport(selected);
            if(school&&returnSchool==selected&&Button(R(39,649,320,30),"‹  Back to pupil")){BackToFamily();return;}
            if(school&&t.design!=5){
                LotCard(R(22,555,354,88));
                Txt(R(39,563,321,21),Catalog.Independent(t)?"Tuition paid by middle & high income families":"Public funding   ·   All income levels",13,Pearl);
                if(Button(R(39,592,320,34),Catalog.Independent(t)?"Make public":"Switch to private tuition")){EditSchool(selected,true);return;}
            }
            if(school||clinic){
                CapacityOptions(t,served,school?report.TurnedAway:queue,capacity);
                if(selected<0||panel==Panel.Occupants)return;
            }
            bool closed=Catalog.Funding(t)==0;
            if(closed)summary="Closed   ·   Raise the budget to reopen";
            else if(!t.connected)summary="Offline   ·   Connect a road within two lots";
            else if(Catalog.StaffLimited(t)&&(!t.water||!t.power))summary="Offline   ·   Restore "+(!t.power?"power":"water")+" to hire staff";
            Txt(R(x,y,156,28),label,16,White,true);
            Txt(R(x+145,y,161,28),served.ToString("N0")+" / "+capacity.ToString("N0"),18,served>capacity?Gold:Mint,true,2);
            var lot=t.wings.site.HasParking?traffic.Parking.Lot(selected):null;
            float barY=y+(lot==null?35:27);
            Fill(R(x,barY,306,7),Soft,4);
            if(capacity>0&&served>0)Fill(R(x,barY,306*Clamp01(served/(float)capacity),7),served>capacity?Gold:Mint,4);
            if(lot!=null){
                int taken=lot.Taken(localTime*60);
                if(Button(R(x,y+38,306,28),"Parking     "+taken+" / "+lot.bays.Count+" occupied    ›")){
                    ShowParking(selected);return;
                }
                y+=29;
            }
            Txt(R(x,y+48,306,23),summary,14,closed||!t.connected||report.TurnedAway>0?Gold:Muted);

            // Preview the cap while dragging. Changing jobs is a single edit on release.
            var track=R(x,y+162,306,28);
            if(!Catalog.Independent(t)&&Action(track,"Cutting funded posts releases staff. Zero closes the service."))settingBudget=true;
            if(settingBudget){
                if(Input.GetMouseButton(0)||Event.current.type==EventType.Used)
                    proposedFunding=10*RoundToInt(10*Clamp01((mouseUI.x-x-7)/292));
                else{
                    settingBudget=false;
                    if(proposedFunding!=100-t.serviceCut){
                        var next=t;next.serviceCut=(byte)(100-proposedFunding);
                        if(school)sim.TrackQueue(selected,selected,next,t.group,0);
                        tiles[selected]=next;
                        ApplyEdit(new Edit());return;
                    }
                }
            }
            var plan=t;
            if(settingBudget)plan.serviceCut=(byte)(100-proposedFunding);
            int limit=Catalog.JobCapacity(plan),funding=Catalog.Funding(plan);
            var staff=R(x,y+83,306,39);
            Fill(staff,staff.Contains(mouseUI)?Solid(0x365a6d):Soft,9);
            Txt(R(x+12,staff.y,185,39),school?"Teachers hired / limit":"Staff hired / limit",14,White,true);
            Txt(R(x+174,staff.y,118,39),t.jobs+" / "+limit+"     ›",16,t.jobs==limit?Mint:Gold,true,2);
            bool vacancies=t.jobs<limit;
            if(Action(staff,vacancies?"Find new hires or transfer workers here":"Manage staff, shifts and training")){
                ListOccupants(true);hiring=vacancies;return;
            }
            Txt(R(x,y+134,150,29),Catalog.StaffLimited(t)?"Staff budget":"Operating budget",15,White,true);
            Txt(R(x+128,y+134,178,29),Catalog.Independent(plan)?"Tuition funded":plan.departmentCut>0?$"{100-plan.serviceCut}% local · {100-plan.departmentCut}% cap":funding+"%",14,Mint,true,2);
            Fill(R(x+7,y+173,292,6),Soft,3);
            float portion=(Catalog.Independent(plan)?100:100-plan.serviceCut)*2.92f;
            if(portion>0)Fill(R(x+7,y+173,portion,6),Muted,3);
            if(funding>0)Fill(R(x+7,y+173,funding*2.92f,6),Mint,3);
            Fill(R(x+portion,y+168,15,16),White,8);
            string impact=t.jobs>limit?"Jobs cut   "+(t.jobs-limit):"Monthly cost";
            if(settingBudget&&school&&limit<t.jobs){
                int lost=Max(0,report.Enrollment-limit*Catalog.PupilsPerTeacher);
                impact=$"{lost} pupils at risk";
            }
            if(settingBudget&&(t.kind==Kind.Power||t.kind==Kind.Water)&&t.group!=0){
                sim.CapacityAt(selected,t.kind,out int demand,out int supply);
                int spare=supply-Catalog.Supply(t)+Catalog.Supply(plan)-demand;
                impact=$"Spare now {spare:+#;-#;0}";
            }
            Txt(R(x,y+190,170,24),impact,14,t.jobs>limit||settingBudget?Gold:Muted);
            Txt(R(x+166,y+190,140,24),Money(Catalog.Upkeep(plan)),15,White,true,2);
            if(Catalog.StaffLimited(t)&&R(x,y+190,306,24).Contains(mouseUI)){
                plan.jobs=limit;
                tip="20% base cost plus filled posts. At this limit, up to "+Money(Catalog.Upkeep(plan))+" per month.";
            }
            Fill(R(x,y+226,306,1),Line);

            if(t.garden!=0&&Gardens.For(tiles).Get(t.garden) is GardenPlan design){
                Txt(R(x,y+237,306,24),"Design score   "+design.score+"    ·    Benefit   "+t.gardenScore+" / 100",14,White,true);
                Txt(R(x,y+270,306,39),design.paths+" path cells     ·     "+design.gates+" gates     ·     "+design.trees+" trees",14,Muted);
                GardenReport(x,y,design);
            }else{
            var next=full;
            bool max=t.quality>=3;
            if(!max)next.quality++;
            int cost=UpgradeCost(next);
            int rooms=clinic?Catalog.Rooms(next)-Catalog.Rooms(full):0;
            string gain=response?(Catalog.Posts(next)-Catalog.Posts(full))*Catalog.UnitsPerWorker(t.kind)+" units":school?(Catalog.Posts(next)-Catalog.Posts(full))*Catalog.PupilsPerTeacher+" seats":
                clinic?rooms+(rooms==1?" room":" rooms"):park?"2 tiles":(Catalog.Supply(next)-Catalog.Supply(full))+" units";
            Txt(R(x,y+237,148,24),"Expansion   "+t.quality+" / 3",14,Muted,true);
            Txt(R(x+130,y+237,176,24),max?"At maximum":(school||response||funding<100?"Up to +":"+")+gain,14,White,true,2);
            var expand=R(x,y+270,306,39);
            if(max||cost>wallet.Money){
                Fill(expand,Soft,9);
                Txt(expand,max?"Fully expanded":"Expand   ·   Need "+Money(cost),14,Muted,true,1);
            }else if(PrimaryButton(expand,"Expand   ·   "+Money(cost))){
                ExpandService();return;
            }
            if(expand.Contains(mouseUI)&&!max)tip=(t.kind==Kind.Waste&&t.jobs==0?"No output until hired   ·   ":"")+"At full staffing   ·   "+Money(Catalog.FullUpkeep(next))+" per month";
            }
            y+=clinic?325:311;
            if(response){
                string label2=t.kind!=Kind.Waste?"Demand comes from residents and jobs":
                    Catalog.Landfill(t)?$"Stored   {t.refuse:N0} / {Catalog.Storage(t):N0}   ·   +{t.processed:N0} last day":
                    (t.design==2?"Recycled":t.design==3?"Recovered":"Collected")+$" last day    {t.processed:N0} units";
                Txt(R(x,y+9,306,23),label2,13,Muted);
                if(Button(R(x,y+36,306,34),"View "+Names[(int)t.kind].ToLowerInvariant()+" coverage   ›")){
                    ShowCoverage(t.kind);return;
                }
            }else ServiceButtons(x,y+8,t);
            if(Button(R(x,y+80,87,37),"Details"))showLotStats=true;
            if(Button(R(x+94,y+80,117,37),clinic?"Patient care":"Operations")){
                if(clinic)OpenCare();else OpenReports();
            }
            if(Button(R(x+218,y+80,88,37),"Copy lot")){CopyLot(t);return;}
            bool wings=!Architecture.Outdoor(t);
            if(park&&!view.fair.Has(selected)&&(t.garden!=0||Footprint.At(selected,t).Address==selected)){
                if(PrimaryButton(R(x,y+125,306,37),t.garden>0?"Edit park & plaza":"Design park & plaza"))StartGarden(Footprint.At(selected,t),selected);
            }else if(wings)DesignActions(x,y+125,t);
            else if(Button(R(x,y+125,306,37),"Remodel"))BeginRenovation();
        }

        void LocalSheet(float x,float y)
        {
            ReadSource();ProviderPanel();if(detail<0)return;
            var t=tiles[selected];
            Card(R(x,y,351,551));
            Icon(detail<6?(int)ServiceKinds[detail]:21,x+32,y+32,24,Mint);
            Txt(R(x+54,y+14,232,36),LocalViews[detail],20,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Back to this lot")){BackToLot();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=74;
            void Pair(string left,string right,Color? tone=null){
                Txt(R(x,y,162,25),left,14,Muted);
                Txt(R(x+135,y,171,25),right,14,tone??White,true,2);y+=30;
            }
            Pair("Selected lot",Location(selected),Mint);
            float start=y;
            if(detail<6){
                bool served=detail==4&&servicePerson.Id>0?assigned:Covered(t,detail);
                bool utility=detail==1||detail==2;
                var kind=ServiceKinds[detail];
                Pair("Coverage",served?"Connected":"No coverage",served?Mint:Gold);
                Pair(detail==0?"Street access":utility?"Nearest plant":assigned?"Assigned to":detail==4&&servicePerson.Id>0?"School place":"Catchment",sourceLot>=0?Location(sourceLot):served?(utility?"Regional grid":"Area coverage"):"None",Gold);
                if(utility){
                    sim.CapacityAt(selected,kind,out int used,out int supply);
                    Pair("Network load",used.ToString("N0")+" / "+supply.ToString("N0"),used>supply?Gold:Mint);
                    Pair("This lot",(detail==1?Catalog.PowerLoad(t):Catalog.WaterLoad(t)).ToString("N0")+" units");
                }else{
                    Pair("Distance",sourceLot>=0?RoundToInt((Footprint.At(selected,tiles[selected]).Center-Footprint.At(sourceLot,tiles[sourceLot]).Center).magnitude)+" m":"—");
                    if(detail==0)Pair("Street traffic",sourceLot>=0?tiles[sourceLot].traffic+"%":"—");
                    else {
                        Pair("Service radius",sourceLot>=0?Catalog.Reach(tiles[sourceLot],wallet.Outreach)*Size+" m":"—");
                    }
                }
                string info=assigned?servicePerson.Name+"   ·   Assigned":!served?FixService[detail]:detail==0?"Green streets have lighter traffic.":utility?"Suppliers share the same network.":"Green lots have access to this service.";
                Txt(R(x,y+5,306,30),info,14,served?Muted:Gold);
            }else{
                Pair("Use",t.kind==Kind.Empty?"Unoccupied":Names[(int)t.kind]);
                if(detail==6){
                    if(t.mapped)Pair("Mapped height",RoundToInt(view.heights[selected])+" m");
                    else Pair("Design",Catalog.Choice(t.kind,t.design),Gold);
                    if(Zoned(t.kind)){
                        Pair("Level / potential",t.level+" / "+t.potential,Mint);
                        Pair("Capacity",Catalog.Capacity(t).ToString("N0"));
                        Pair(t.kind==Kind.Homes?"Income":"Market",Catalog.AllowedTiers(t));
                    }else{
                        Pair("Monthly upkeep",Money(Catalog.Upkeep(t)));
                        Pair("Power load",Catalog.PowerLoad(t).ToString("N0"));
                        Pair("Water load",Catalog.WaterLoad(t).ToString("N0"));
                    }
                }else{
                    Pair("Land value",t.value+" / 100",detail==7?Mint:White);
                    Pair("Traffic",(t.kind==Kind.Road?sim.Congestion(selected,localTime*60):t.traffic)+"%",detail==8?Mint:White);
                    Pair("Pollution",t.pollution+"%",detail==9?Mint:White);
                    Pair(t.kind==Kind.Homes&&t.people>0?"Mean happiness":"Local mood",t.mood+"%",MoodColor(t.mood));
                    if(detail==10&&t.kind==Kind.Homes)NeighborhoodScore(Max(12,x-342),start,selected);
                }
            }
            y=start+169;
            Fill(R(x,y,306,1),Line);y+=15;
            Txt(R(x,y,306,25),"Explore local services",14,White,true);y+=32;
            ServiceButtons(x,y,t);y+=79;
            bool inspect=sourceLot>=0&&sourceLot!=selected;
            if(Button(R(x,y,148,38),"Back to lot")){BackToLot();return;}
            if(PrimaryButton(R(x+158,y,148,38),inspect?"Visit "+LocalViews[detail].ToLower():"Locate lot")){
                if(inspect){
                    int lot=sourceLot;InspectLot(lot);GoToLot(lot,Max(125,view.heights[lot]*3));
                }else GoToLot(selected,Max(119,view.heights[selected]*3));
                return;
            }
            y+=48;
            if(detail<6){
                int build=(int)ServiceKinds[detail];
                if(Button(R(x,y,306,36),detail==0?"Draw a road":"Build   ·   "+Names[build])){
                    GoToLot(selected,235);PickTool(build);
                }
            }else if(detail==6 && CanEdit(selected)){
                if(!Architecture.Outdoor(t))DesignActions(x,y,t);
                else if(PrimaryButton(R(x,y,306,36),t.mapped?"Redevelop lot":"Improve & expand"))BeginRenovation();
            }else if(Button(R(x,y,306,36),"Open map layers")){Open(Panel.Layers);}
        }
    }
}
