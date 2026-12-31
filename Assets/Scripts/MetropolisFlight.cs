using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Count one completed primary address, not one mesh or facade slot.
        // Keep preserved designs separate from generic designs awaiting work.
        void ModelCoverage(){
            int eligible=0,imported=0,kit=0,regional=0,survey=0,mixed=0,civic=0,other=0,houses=0;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=tiles[id];
                if(t.level<1||t.build>0||t.lotParent!=0)continue;
                if(t.mapped)survey++;
                else if(Architecture.RegionalHome(t,Bay.World))regional++;
                else if(Architecture.CanFinish(t)){
                    kit++;
                    if(t.kind==Kind.Homes&&t.style.Key==0&&!Architecture.CustomModel(t)){
                        eligible++;
                        int level=Architecture.InteriorModelLevel(t);
                        var lot=new Lot(null,StyleSeed(id%N,id/N),level,t.design,t.income);
                        if(lot.KitName(t,level)!=null)imported++;
                    }
                    if(t.kind==Kind.Homes&&!Architecture.CustomModel(t)&&Architecture.InteriorModelLevel(t)<=2)houses++;
                }else if(Catalog.Mixed(t))mixed++;
                else if(t.kind==Kind.School||t.kind==Kind.Clinic)civic++;
                else other++;
            }
            if(eligible>0)Debug.Log($"Supplied home kits in {city}: {imported} of {eligible} eligible standard homes");
            Debug.Log($"Model coverage | {city} | {kit} | {houses} | {mixed} | {civic} | {other} | {regional} | {survey}");
        }

        // Isolated diagnostic saves. Tests use the same buttons, cost and mesh
        // builders as the player. No real-time simulation during comparison shots.
        IEnumerator MetropolisFlight(Func<string,IEnumerator> photo){
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-parisWorldQA")>=0){
                yield return ParisWorldFlight(photo);yield break;
            }
            void Require(bool ok,string what){
                if(!ok)Debug.LogError("Metropolis failed "+what);
            }
            void Pose(int id,float yaw,float pitch,float zoom,float lift){
                focus=goal=Pos(id%N,id/N)+Vector3.up*lift;
                tilt=goalTilt=pitch;angle=goalAngle=yaw;distance=goalDistance=zoom;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            SetSpeed(0);cycle=false;clock=10.5f;localTime=7.92f;
            int sample=-1;
            for(int id=0;id<Count;id++){
                var t=tiles[id];
                if(t.kind==Kind.Homes&&t.level==3&&!Catalog.Mixed(t)&&Architecture.CanFinish(t)&&
                    At(tiles,id%N,id/N-1)==Kind.Road){sample=id;break;}
            }
            if(sample<0){Require(false,"starter sample");yield break;}
            bool light=Architecture.CoastalLight,kit=Architecture.StreetKit;
            hideUI=true;
            for(int test=0;test<4;test++){
                Architecture.CoastalLight=(test&1)!=0;
                Architecture.StreetKit=(test&2)!=0;
                view.Changed(true);
                Pose(sample,-23,18,46,5);
                yield return photo(new[]{"ReferenceStreet","LightStreet","GeometryStreet","AzureStreet"}[test]);
            }
            clock=17.5f;yield return photo("AzureDusk");
            clock=20.5f;yield return photo("AzureEvening");
            clock=22;yield return photo("AzureNight");
            clock=10.5f;
            foreach(Kind use in new[]{Kind.Shops,Kind.Industry}){
                int id=Array.FindIndex(tiles,t=>t.kind==use&&t.design==0&&t.level<=2&&Architecture.CanFinish(t)&&!Architecture.CustomModel(t));
                Require(id>=0,"starter "+use);
                if(id<0)continue;
                Pose(id,view.LotFacing(id,tiles[id])-24,19,36,3);
                yield return photo(use==Kind.Shops?"AzureMarket":"AzureWorks");
            }
            int garden=Array.FindIndex(tiles,t=>t.kind==Kind.Homes&&t.level==2&&Architecture.CanFinish(t)&&!Architecture.CustomModel(t));
            if(garden>=0){
                Pose(garden,view.LotFacing(garden,tiles[garden])-26,21,33,3);
                yield return photo("AzureGardenHome");
            }
            int sideMask=Architecture.SideStreets(tiles,sample,view.LotFacing(sample,tiles[sample]));
            Debug.Log($"Metropolis Port Azure building {sample}, kit {ShellName(sample,tiles[sample])}, seed {StyleSeed(sample%N,sample/N)}, sides {sideMask}");
            Architecture.StreetKit=kit;Architecture.CoastalLight=light;hideUI=false;
            Pose(Index(54,56),-25,32,318,10);
            yield return photo("AzureBar");
            Require(pins.Count>0,"no test alerts");
            if(pins.Count>0){
                var pos=pins[0].point;
                int before=wallet.Money;
                yield return Press(pos.x,pos.y);
                Require(openIssues!=null&&selected>=0&&profile==ProfilePage.Summary&&wallet.Money==before,"alert navigation");
                if(openIssues!=null)yield return photo("AzureAlerts");
                Close();Pose(Index(54,56),-25,32,318,10);
            }
            yield return Press(BarKey(TransitMenu));
            yield return photo("AzureTransit");
            int routes=0;
            for(int i=0;i<Passengers.Services;i++)if(StopCount(i)>0)routes++;
            Require(routes>0,"starter transit");
            if(routes>0){
                var rect=MenuCell(TransitMenu,0);
                int before=wallet.Money;
                yield return Press(rect.x+10,rect.y-106-Min(7,routes)*37+84);
                Require(panel==Panel.Buses&&dockMenu<0&&wallet.Money==before,"transit stops from board");
            }
            Close();
            yield return Press(DialKey(2));
            Require(demandPinned&&demandFocus==2,"demand selection");
            yield return photo("AzureDemand");
            yield return Press(144,BarTop-482+69+5*30+14);
            Require(tool==(int)Kind.Offices&&lotSettings[tool].bands==3&&!demandPinned,"basic offices shortcut");
            PickTool(0);InspectLot(sample);
            Pose(sample,-29,23,48,5);
            yield return Press(W-310,73);
            Require(profile==ProfilePage.Summary,"summary tab");
            yield return photo("AzureSummary");
            yield return Press(DialKey(0));
            yield return Press(158,BarTop-482+69+270+63+15);
            Require(panel==Panel.Layers&&layer==Layer.Water,"utility drawer to water map");
            yield return Press(341,129);
            Require(panel==Panel.Inspect&&selected==sample&&profile==ProfilePage.Summary&&layer==Layer.Natural,"map to selected lot");
            LocalView(2);Open(Panel.Layers);layer=Layer.Power;DismissLayers();
            Require(detail==2&&layer==Layer.Water&&selected==sample,"service overlay restored");
            BackToLot();
            Open(Panel.Housing);housingLayer=2;Open(Panel.Layers);DismissLayers();
            Require(panel==Panel.Housing&&housingLayer==2,"housing overlay restored");
            InspectLot(sample);profile=ProfilePage.Summary;
            Pose(sample,-29,23,48,5);
            // Generated lots expose Style and Studio side by side. This
            // point falls inside Style and the wider Architecture tab.
            yield return Press(W-373+220,73);
            Require(Styling,"architecture tab");
            int old=tiles[sample].style.Key;
            int cash=wallet.Money,people=tiles[sample].people;
            yield return Press(W-351+44*2+19,222);
            yield return Press(W-351+44*3+19,313);
            yield return Press(W-351+60*3+31,386);
            yield return Press(W-351+63+60*1+28,423);
            var paint=draftStyle;
            Require(paint.top==Facade.Ribbon&&paint.roof==RoofStyle.Garden,"floor and roof selection");
            Require(paint.Key!=old&&view.ShowingDraft&&tiles[sample].style.Key==old,"non-destructive preview");
            Open(Panel.Layers);DismissLayers();
            Require(Styling&&paint.Key==draftStyle.Key&&tiles[sample].style.Key==old,"preview survived coverage check");
            yield return photo("AzureArchitecture");
            yield return Press(W-209,545);
            Require(tiles[sample].style.Key==paint.Key&&wallet.Money==cash,"appearance operation");
            UndoEdit();
            Require(tiles[sample].style.Key==old&&tiles[sample].people==people&&wallet.Money==cash,"appearance undo");
            InspectLot(sample);profile=ProfilePage.Architecture;finishLot=sample;draftStyle=paint;ApplyFinish();
            Save();FinishSave();LoadCity(false);SetSpeed(0);
            Require(tiles[sample].style.Key==paint.Key&&wallet.Money==cash&&tiles[sample].people==people,"appearance save round trip");
            Architecture.StreetKit=false;
            LoadCity(false);SetSpeed(0);
            Require(tiles[sample].style.Key==paint.Key&&wallet.Money==cash&&tiles[sample].people==people,"style-independent city load");
            Architecture.StreetKit=kit;
            Debug.Log("Metropolis appearance and demand checked");
            // Exercise the starter's actual waterfront, including the survey
            // beneath a second approach to the neighboring road.
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            lotSettings[2]=LotRules.Preset(1);lotSettings[2].parking=10;design[2]=1;preferredSize[2]=new Vector2Int(1,2);
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Debug.Log($"Metropolis waterfront {frontParcels.Count} lots, {frontArea} m2, {problem} {frontageStop}");
            Require(frontParcels.Count>1&&problem==null,"Port Azure waterfront");
            if(frontParcels.Count>1&&problem==null){
                Pose(Index(43,48),-14,60,228,1);
                yield return photo("AzureWaterfrontPlan");
                var waterfront=frontParcels.ToArray();
                Commit();PickTool(0);
                foreach(var p in waterfront)Require(tiles[p.address].parcel.Active&&tiles[p.address].connected,"Port Azure parcel");
                for(int day=0;day<24;day++)sim.Step();
                view.Changed();hideUI=true;
                Pose(Index(41,48),12,35,164,4);
                yield return photo("AzureWaterfront");
                hideUI=false;
            }
            Begin(false);Close();SetSpeed(0);
            PickTool(1);anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            yield return Press(BarKey(ZoneMenu));
            if(tool!=2)yield return Press(DockX+122,DockY+190);
            yield return Press(DockX+30,DockY+31);
            Require(FollowRoad,"follow button");
            preferredSize[2]=new Vector2Int(2,2);
            lotSettings[2]=LotRules.Preset(2);design[2]=2;tier[2]=2;
            anchor=Index(45,59);hover=Index(52,59);Preview();
            Require(problem==null&&brush.Count==4&&price==4*Catalog.Price(Choice()),"four-site quote "+problem+" count "+brush.Count);
            int balance=wallet.Money,cost=price;
            var ids=brush.ToArray();
            Pose(Index(51,59),-9,51,241,2);
            yield return photo("AzureFrontage");
            Commit();anchor=-1;
            Require(wallet.Money==balance-cost&&Footprint.ValidMap(tiles),"frontage purchase");
            foreach(int id in ids)Require(tiles[id].kind==Kind.Homes&&tiles[id].Area==4,"address ownership");
            UndoEdit();
            Require(wallet.Money==balance&&Footprint.ValidMap(tiles),"complete row undo");
            foreach(int id in ids)Require(tiles[id].kind==Kind.Empty,"undo cleared cells");
            anchor=Index(45,59);hover=Index(52,59);Preview();
            int block=Index(48,59);
            tiles[block].land=Land.Ridge;Commit();tiles[block].land=Land.Plain;
            Require(wallet.Money==balance,"changed preview cannot buy a shorter row");
            var originalJunction=tiles[block];
            tiles[block].kind=Kind.Road;Preview();
            Require(problem==null&&brush.Count==1&&frontageStop!=null,"row stops at a crossing street");
            tiles[block]=originalJunction;
            anchor=-1;PickTool(0);
            var corner=new FrontageStudy();
            corner.ring.AddRange(new[]{new Vector2Int(0,0),new Vector2Int(1600,0),new Vector2Int(1600,800),
                new Vector2Int(800,800),new Vector2Int(800,1600),new Vector2Int(0,1600)});
            Require(corner.Simple()&&corner.Area()==192,"L-shaped corner");
            // The concave elbow must leave the inner square available, including
            // when another lot uses both its edges in the opposite direction.
            CurveParcel Polygon(params Vector2Int[] ring)=>new CurveParcel{free=true,ring=ring};
            var elbow=Polygon(new(0,0),new(4800,0),new(4800,2400),new(2400,2400),new(2400,4800),new(0,4800));
            var infill=Polygon(new(4800,2400),new(2400,2400),new(2400,4800),new(4800,4800));
            Require(elbow.SurveyShape()==null&&infill.SurveyShape()==null&&elbow.fit.area==1728&&
                !elbow.Overlaps(infill)&&!infill.Overlaps(elbow),"shared free boundary and area");
            var overlap=Polygon(new(2300,2400),new(4800,2400),new(4800,4800),new(2300,4800));
            Require(overlap.SurveyShape()==null&&elbow.Overlaps(overlap),"partly overlapping free sites");
            var crossed=Polygon(new(0,0),new(4800,0),new(0,4800),new(4800,4800));
            Require(crossed.SurveyShape()!=null,"crossed free boundary");
            var folded=new List<Curves.Front>{
                new(Vector3.zero,Vector3.forward,block),
                new(Vector3.right*6,new Vector3(-.8f,0,.6f),block+1)};
            Require(!corner.Measure(block,folded,1,16),"narrow inside bend");
            Begin(false);SetSpeed(0);PickTool(CurveTool);
            foreach(int tile in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=tile;ClickCurve();}
            Require(tiles[Index(51,60)].curveTo>0,"bend creation");
            PickTool(2);rowLots=followRoad=true;paintLots=false;preferredSize[2]=Vector2Int.one;
            // Start on the convex side where a complete square fits.
            anchor=Index(48,61);hover=Index(56,61);Preview();
            Pose(Index(54,59),-7,60,238,0);
            Debug.Log($"Metropolis bend {frontage.Count} curb samples, {brush.Count} sites, {price} total, {problem} {frontageStop}");
            Require(frontage.Count>3&&brush.Count>=2&&problem==null,"curved street quote");
            yield return photo("AzureBend");
            int unspent=wallet.Money;
            measureReplay=true;Preview();
            Require(studyingFront&&problem==null&&brush.Count==0&&price==0&&frontStudy.Area()>150,"curb measurement");
            var copy=JsonUtility.FromJson<FrontageStudy>(JsonUtility.ToJson(frontStudy));
            Require(copy.Simple()&&copy.Linked(tiles)&&copy.anchor==anchor&&copy.Area()==frontStudy.Area(),"parcel outline round trip");
            var road=tiles[copy.road];
            tiles[copy.road]=default;Require(!copy.Linked(tiles),"detached address");tiles[copy.road]=road;
            yield return photo("AzureMeasure");
            Commit();Require(wallet.Money==unspent,"no purchase while measuring");
            measureReplay=false;Preview();
            Require(brush.Count>=2&&problem==null,"restore bend after measurement");
            if(brush.Count>0&&problem==null){
                int before=wallet.Money,quoted=price;
                var booked=frontParcels.ToArray();
                int total=frontArea;
                Commit();Require(wallet.Money==before-quoted&&Footprint.ValidMap(tiles),"bend commit");
                var book=ParcelBook.For(tiles);
                Require(booked.Length>=4&&book.sites.Count==booked.Length&&total!=booked.Length*256,"curved ownership");
                bool shared=false,angled=false;
                foreach(var p in booked){
                    int id=p.address;
                    Require(tiles[id].parcel.Active&&tiles[id].connected&&sim.Frontage(id)==p.street,"designated frontage "+id);
                    if(p.fit.yaw%90!=0)angled=true;
                    foreach(int i in p.cells){
                        if(book.At(i,out var near)&&near.Count>1)shared=true;
                        if(tiles[i].kind==Kind.Empty)Require(CheckSite(new Footprint(i%N,i/N,1,1))!=null,"reserved wedge");
                    }
                }
                Require(shared&&angled,"shared support cells with distinct titles");
                UndoEdit();Require(wallet.Money==before&&book.sites.Count==0,"bend undo");
                if(booked.Length<2)yield break;
                // Remove a street cell after the quote. Releasing must not
                // silently buy a shorter row or charge for stale geometry.
                int gap=booked[1].street;
                var interval=tiles[gap];tiles[gap]=default;
                Commit();
                Require(wallet.Money==before&&book.sites.Count==0,"stale parcel quote");
                tiles[gap]=interval;
                // A click followed by another gesture can share the seam.
                hover=anchor;Preview();
                Require(frontParcels.Count==1,"one click, one parcel");
                Commit();
                int bought=booked[0].address;
                Require(book.sites.ContainsKey(bought),"single site purchase");
                if(book.sites.TryGetValue(bought,out var firstPlot)){
                    var end=firstPlot.Point(firstPlot.Last);
                    var tangent=(end-firstPlot.Point(firstPlot.Last-1)).normalized;
                    frontCursor=frontPress=end+tangent*8+Quaternion.Euler(0,firstPlot.fit.yaw,0)*Vector3.forward*8;
                    var grab=frontPress.Value;
                    anchor=hover=Index(RoundToInt(grab.x/16),RoundToInt(grab.z/16));
                    Preview();
                    Require(frontParcels.Count==1&&frontParcels[0].ring[0]==firstPlot.ring[firstPlot.Last],"shared seam snap "+problem);
                    frontCursor=frontPress=null;
                }
                UndoEdit();
                anchor=Index(48,61);hover=Index(56,61);Preview();Commit();
                anchor=-1;PickTool(0);
                int first=booked[0].address;
                Pose(Index(51,60),-19,45,181,4);
                hideUI=true;
                yield return photo("CurveSale");
                // Verify an actual ray over a different cell still resolves to
                // this polygon, including the thin rear wedge.
                bool outside=false;
                foreach(var p in booked){
                    for(int i=0;i<p.ring.Length;i++){
                        var world=Vector3.Lerp(p.Point(i),p.fit.Center,.09f);
                        int at=Index(RoundToInt(world.x/16),RoundToInt(world.z/16));
                        if(at==p.address)continue;
                        var actor=default(StreetActor);
                        int found=view.PickSurface(new Ray(world+Vector3.up*92,Vector3.down),at,ref actor,float.PositiveInfinity);
                        Require(found==p.address,$"polygon pick {p.address} from {at} got {found}");
                        outside=true;
                    }
                }
                Require(outside,"off-address picking coverage");
                PickTool(10);hover=first;Commit();
                Require(tiles[first].kind==Kind.Empty&&!book.sites.ContainsKey(first)&&book.sites.Count==booked.Length-1,"individual clear");
                UndoEdit();Require(book.sites.ContainsKey(first)&&tiles[first].parcel.Active,"clear undo");
                PickTool(10);hover=booked[0].street;Commit();
                Require(sim.Frontage(first)<0&&!tiles[first].connected&&book.sites.ContainsKey(first),"lost road access");
                UndoEdit();Require(sim.Frontage(first)==booked[0].street&&tiles[first].connected,"road access restored");
                PickTool(10);hover=booked[0].street;Commit();
                PickTool(CurveTool);
                foreach(int i in new[]{booked[0].a,booked[0].c,booked[0].b}){hover=i;ClickCurve();}
                Require(sim.Frontage(first)==booked[0].street&&tiles[first].connected,"rebuild street "+problem);
                PickTool(2);rowLots=followRoad=true;anchor=Index(48,61);hover=Index(56,61);Preview();
                Require(brush.Count==0&&problem!=null,"double purchase rejected");
                // Reverse drag down the inside and include shops on a wider plate.
                PickTool(3);rowLots=followRoad=true;paintLots=false;preferredSize[3]=new Vector2Int(2,1);
                lotSettings[3]=LotRules.Preset(1);design[3]=1;
                anchor=Index(56,58);hover=Index(47,58);Preview();
                var inner=frontParcels.ToArray();
                Require(inner.Length>=3&&problem==null,"inside curve "+problem+" count "+inner.Length);
                if(inner.Length>0&&problem==null)Commit();
                anchor=-1;PickTool(0);
                hideUI=true;
                // Supply from the end of the road and let normal daily permit
                // and construction jobs populate the district.
                tiles[Index(42,58)]=new Tile{kind=Kind.Power,level=1};
                tiles[Index(43,57)]=new Tile{kind=Kind.Water,level=1};
                sim.Refresh();
                Require(tiles[first].power&&tiles[first].water,"street utilities");
                for(int day=0;day<34;day++){
                    sim.Step();
                    if(day==6){view.Changed();Pose(Index(51,60),-19,45,181,4);yield return photo("CurveConstruction");}
                }
                var parcels=book.Capture();
                int built=0,residents=0,parking=0;
                foreach(var p in parcels){
                    int id=p.address;var t=tiles[id];
                    Require(sim.Frontage(id)==p.street&&t.connected&&t.water&&t.power,"district utilities "+id);
                    if(t.level<1||t.build>0)continue;
                    built++;if(t.kind==Kind.Homes)residents+=t.people;
                    var lot=new ParkingLot(id,t,p.street,view.LotFacing(id,t),p);
                    parking+=lot.usable;
                    var point=sim.Geometry.Doorstep(id,p.street);
                    Require((point-lot.entrance).sqrMagnitude<.1f,"walk and parking entrance "+id);
                    var floors=FloorPlan.Create(default,id,t,p.fit.yaw,20,t.kind==Kind.Homes,map:tiles);
                    Require(p.Envelope(t)==null||floors.Surveyed!=null&&floors.Check()==null,"surveyed interior "+id);
                    Require(floors!=null&&Abs(floors.Yaw-p.fit.yaw)<.1f,"floor orientation "+id);
                }
                Debug.Log($"Metropolis irregular {booked.Length} outside, {inner.Length} inside, {total} m2 outside, {built} completed, {residents} residents, {parking} usable bays");
                Require(built>0&&residents>0,"daily development");
                view.Changed();Pose(Index(51,60),-19,45,181,4);
                yield return photo("CurveDistrict");
                Pose(Index(51,60),-61,16,72,5);
                yield return photo("CurveStreet");
                Pose(Index(51,60),99,9,42,3);
                yield return photo("CurveShops");
                clock=17.5f;yield return photo("CurveDusk");
                clock=22;yield return photo("CurveClosed");
                clock=10.5f;
                int store=-1,neighbor=-1;
                foreach(var plot in parcels){
                    var t=tiles[plot.address];
                    if(t.kind!=Kind.Shops||!CardLot(plot.address)||t.build>0)continue;
                    if(store<0)store=plot.address;
                    else{neighbor=plot.address;break;}
                }
                if(store>=0&&neighbor>=0){
                    hideUI=false;
                    var savedTab=addressTab;
                    compareLot=store;StreetCard(neighbor);addressTab=1;
                    var left=SearchPosition(store);var right=SearchPosition(neighbor);
                    var along=right-left;
                    focus=goal=(left+right)*.5f;tilt=goalTilt=36;
                    angle=goalAngle=Atan2(-along.z,along.x)*Rad2Deg;
                    distance=goalDistance=Max(103,along.magnitude*2.65f);
                    PlaceCamera();view.Rebuild(true);noticeEnd=0;
                    yield return photo("CurveComparison");
                    Require(ShowingCards&&compareLot==store&&selected==neighbor,"curved shop pair");
                    Close();compareLot=-1;addressTab=savedTab;hideUI=true;
                }
                foreach(var lot in booked){
                    var model=tiles[lot.address];
                    if(model.level<1||model.build>0||lot.Envelope(model)==null)continue;
                    InspectLot(lot.address);OpenPlan();
                    if(tourPlan!=null){
                        if(tourPlan.Floors>1)VisitRoom(tourPlan,1,tourPlan.Rooms.Length-1,false);
                        yield return photo("BendInterior");EndPreview();
                    }
                    Close();break;
                }
                clock=20.3f;
                Pose(Index(51,60),-23,18,106,5);
                yield return photo("CurveEvening");
                clock=10.5f;layer=Layer.Zones;RefreshMap();
                Pose(Index(51,60),-17,54,209,4);
                yield return photo("CurveZones");
                layer=Layer.Natural;RefreshMap();
                hideUI=false;
                tiles[first].style=paint;
                int funds=wallet.Money,occupants=tiles[first].people;
                Save();FinishSave();LoadCity(false);SetSpeed(0);
                var restored=ParcelBook.For(tiles);
                Require(restored!=book&&restored.sites.Count==parcels.Length&&wallet.Money==funds&&
                    tiles[first].style.Key==paint.Key&&tiles[first].people==occupants,"v9 save with finishes and residents");
                foreach(var p in parcels)Require(restored.sites.TryGetValue(p.address,out var actual)&&actual.SameQuote(p)&&
                    sim.Frontage(p.address)==p.street,"centimetre boundary round trip "+p.address);
                var malformed=JsonUtility.FromJson<CurveParcel>(JsonUtility.ToJson(parcels[0]));
                malformed.ring[0]+=Vector2Int.right*23;
                Require(Curves.Restore(malformed,tiles)==null,"reject corrupted survey");
                InspectLot(first);BeginRenovation();
                Require(Editing&&draft.Center==tiles[first].parcel.Center,"renovation uses surveyed centre");
                var expansion=draft.Include(first+1);
                Proposal(expansion,out _,out var blocked);
                Require(blocked!=null,"fixed boundary during expansion");
                InspectLot(first);profile=ProfilePage.Summary;
                Pose(first,-14,31,97,5);
                yield return photo("CurveInspector");
                Close();
            }
            anchor=-1;PickTool(0);rowLots=followRoad=false;
            // A steeper, shorter road and a deep lot on the inside. Validate
            // every centimetre edge, both orientations and detached saves.
            Begin(false);SetSpeed(0);PickTool(CurveTool);
            foreach(int tile in new[]{Index(44,55),Index(54,55),Index(54,67)}){hover=tile;ClickCurve();}
            PickTool(11);rowLots=followRoad=true;paintLots=false;
            preferredSize[11]=new Vector2Int(1,3);lotSettings[11]=LotRules.Preset(2);
            anchor=Index(46,57);hover=Index(53,64);Preview();
            // Fixed-depth orders must stop before the rear edges converge.
            Require(problem==null&&frontParcels.Count>=3&&frontParcels.TrueForAll(p=>p.depth==4800),
                "diagonal fixed depth preserved");
            Debug.Log($"Metropolis fixed diagonal {frontParcels.Count} lots, {frontageStop}");
            preferredSize[11]=Vector2Int.zero;
            Preview();
            Debug.Log($"Metropolis diagonal {frontParcels.Count} lots, {frontArea} m2, {problem} {frontageStop}");
            Require(problem==null&&frontParcels.Count>=3,"diagonal row");
            if(frontParcels.Count>=3&&problem==null){
                Pose(Index(50,60),-22,62,242,1);
                yield return photo("CurveDiagonal");
                var row=frontParcels.ToArray();
                int startMoney=wallet.Money;
                wallet.Money=price-1;Commit();
                Require(ParcelBook.For(tiles).sites.Count==0,"insufficient funds atomic");
                wallet.Money=startMoney;Preview();Commit();
                PickTool(10);hover=row[0].street;Commit();
                Require(!tiles[row[0].address].connected,"partial bend removed");
                Save();FinishSave();var original=tiles;
                LoadCity(false);SetSpeed(0);
                Require(original!=tiles&&tiles[row[0].address].parcel.Active&&!tiles[row[0].address].connected&&
                    ParcelBook.For(tiles).sites.Count==row.Length,"detached site reload without style");
            }
            Begin(true,null,false,1);SetSpeed(0);
            Require(Bay.AzureStreets&&ImportedFleet.Paint(7,9)==0&&!Lot.AzureHome(new Tile{kind=Kind.Homes,level=3}),
                "Paris keeps regional street and paint rules");
            int paris=Array.FindIndex(tiles,t=>Architecture.RegionalHome(t,1));
            Require(paris>=0,"Paris housing");
            if(paris>=0){
                var t=tiles[paris];
                Require(!Architecture.CanFinish(t),"preserved regional art");
                foreach(bool low in new[]{false,true}){
                    var probe=new Geo{low=low,streetLibrary=low?null:view.streetLibrary,placements=new List<StreetPlacement>()};
                    Architecture.Draw(probe,t,StyleSeed(paris%N,paris/N));
                    Require(probe.placements.Count==0&&probe.Count>0,"Paris zoom routing");
                    int original=probe.Count;
                    var grown=t;grown.style=paint;
                    probe.Clear();probe.low=low;
                    Architecture.Draw(probe,grown,StyleSeed(paris%N,paris/N));
                    Require(probe.Count==original,"Paris block protected after growth");
                }
            }
            Pose(WorldCities.Landmark(1),-15,27,218,35);
            yield return photo("AzureParis");
            // Render through the real district cache. This temporary street is
            // never saved and uses the same parcels and models as normal play.
            Begin(false);Close();SetSpeed(0);cycle=false;clock=10.5f;hideUI=true;
            PickTool(1);anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;PickTool(0);
            void Address(int x,Kind use,int design,int level,int width=1,int depth=1){
                var box=new Footprint(x,59,width,depth);
                var t=new Tile{kind=use,level=level,design=design,power=true,water=true};
                box.Place(tiles,box.Address,t);
                Require(Architecture.CanFinish(tiles[box.Address])||Catalog.Response(use),"collection routing "+use);
                foreach(bool far in new[]{false,true}){
                    var geo=new Geo{low=far};
                    Architecture.Draw(geo,tiles[box.Address],StyleSeed(x,59),tiles);
                    Require(geo.Count>0,"collection geometry "+use);
                }
            }
            Address(44,Kind.School,1,1);
            Address(45,Kind.Clinic,1,1);
            Address(46,Kind.School,0,1);
            Address(47,Kind.Clinic,0,1);
            Address(48,Kind.School,3,1,2,2);
            Address(50,Kind.Clinic,3,1,2,2);
            Address(52,Kind.Homes,3,5);
            Address(53,Kind.Offices,2,5);
            Address(54,Kind.Offices,2,4);
            Address(55,Kind.Homes,3,5);
            Address(56,Kind.Offices,2,5,2,2);
            Address(58,Kind.Shops,2,5);
            Address(59,Kind.Police,2,1);
            Address(60,Kind.Waste,2,1);
            Address(61,Kind.Fire,2,1);
            Address(62,Kind.Waste,1,1);
            tiles[Index(42,58)]=new Tile{kind=Kind.Power,level=1};
            tiles[Index(43,57)]=new Tile{kind=Kind.Water,level=1};
            hideUI=true;sim.Refresh();view.Changed(true);
            Pose(Index(46,59),-22,19,39,4);
            yield return photo("CivicRow");
            Pose(Index(49,59),-27,24,78,8);
            yield return photo("CampusRow");
            Pose(Index(54,59),-29,24,187,52);
            yield return photo("TowerRow");
            Pose(Index(53,59),-27,27,81,87);
            yield return photo("TowerTops");
            Pose(Index(60,59),-21,24,55,4);yield return photo("ResponseRow");
            // Park the eight actual near meshes together for an inspection
            // of roof equipment and contact with the road, off the live clock.
            var group=new GameObject("Fleet inspection");
            try{
                int[] order={1,0,5,4,2,3,7,6};
                for(int i=0;i<order.Length;i++){
                    int id=order[i];
                    var model=view.streetLibrary[id];
                    var item=new GameObject(StreetVehicles.Name(id));
                    item.transform.parent=group.transform;
                    item.transform.SetPositionAndRotation(Pos(47,58)+new Vector3((i-3.5f)*3.21f,.073f,0),Quaternion.Euler(0,155,0));
                    item.AddComponent<MeshFilter>().sharedMesh=model.near;
                    item.AddComponent<MeshRenderer>().sharedMaterial=model.material;
                    Require(TransitModels.ProxyShape(id)==id&&model.near.vertexCount>model.far.vertexCount,"fleet "+id);
                }
                Pose(Index(47,58),-12,38,29,1);
                yield return photo("FleetRow");
                focus=goal=Pos(47,58)+new Vector3(7.05f,1.15f,0);
                angle=goalAngle=-12;tilt=goalTilt=27;distance=goalDistance=14;
                PlaceCamera();view.Rebuild(true);
                yield return photo("FleetDetail");
            }finally{Destroy(group);}
            var bikes=new GameObject("Cycle inspection");
            var frames=new List<Mesh>();
            try{
                for(int i=0;i<3;i++){
                    int phase=3+i*7;
                    var geo=new Geo();RoadBicycle.Build(geo,phase);
                    frames.Add(geo.Bake());
                    var pair=new GameObject("Bike");
                    pair.transform.parent=bikes.transform;
                    pair.transform.SetPositionAndRotation(Pos(47,58)+new Vector3((i-1)*1.97f,.074f,0),Quaternion.Euler(0,136,0));
                    pair.AddComponent<MeshFilter>().sharedMesh=frames[i];
                    pair.AddComponent<MeshRenderer>().sharedMaterial=view.material;
                    var rider=new GameObject("Rider");rider.transform.SetParent(pair.transform,false);
                    var model=view.streetLibrary[i==1?10:8];
                    rider.AddComponent<MeshFilter>().sharedMesh=model.near;
                    var renderer=rider.AddComponent<MeshRenderer>();
                    renderer.sharedMaterial=model.material;
                    var props=new MaterialPropertyBlock();
                    props.SetVector("_Stride",StreetModels.Stride(48+phase));
                    renderer.SetPropertyBlock(props);
                }
                Pose(Index(47,58),-7,14,6,1.05f);yield return photo("Bicycles");
                if(CityKits.Active){
                    bikes.SetActive(false);
                    var row=new GameObject("Extra fleet");row.transform.parent=bikes.transform;
                    for(int i=0;i<ImportedFleet.Count;i++){
                        var model=view.streetLibrary.Fleet(i);
                        Require(model.near.vertexCount>0&&model.far.vertexCount>0,"additional fleet "+i);
                        var car=new GameObject(ImportedFleet.Names[i]);car.transform.parent=row.transform;
                        car.transform.SetPositionAndRotation(Pos(47,58)+new Vector3((i%7-3)*3.7f,.074f,i/7*9),Quaternion.Euler(0,161,0));
                        car.AddComponent<MeshFilter>().sharedMesh=model.near;
                        car.AddComponent<MeshRenderer>().sharedMaterial=model.material;
                    }
                    for(int i=0;i<3;i++)bikes.transform.GetChild(i).gameObject.SetActive(false);
                    bikes.SetActive(true);Pose(Index(47,58),-6,34,28,2);yield return photo("ImportedFleet");
                }
            }finally{Destroy(bikes);foreach(var m in frames)Destroy(m);}
            Begin(true,null,false,5);SetSpeed(0);Close();hideUI=false;
            Require(Bay.AzureStreets&&!Lot.AzureHome(new Tile{kind=Kind.Homes,level=3,mapped=true})&&streetReadings.Count==0,
                "mapped Paris protected from Port Azure watches and shells");
            int sections=0,stations=0,regulars=0;
            foreach(var route in metro.paris.routes)foreach(var run in route.runs){
                var line=metro.Lines[run.line];
                Require(line.Active&&line.stops.Length==run.indices.Length,"Paris service "+route.name);
                sections++;stations+=line.stops.Length;regulars+=sim.MetroRiders[run.line];
            }
            Debug.Log($"Metropolis Paris {sections} sections, {stations} calls, {regulars} riders, {metro.paris.board.Length} TER departures");
            Require(sections==24&&regulars>0&&metro.paris.board.Length>0,"Paris commuter service");
            Open(Panel.Metro);
            Require(ParisOpen&&railExpanded&&railIndex==MetroNetwork.Editable,"Paris network opens on U");
            Require(metro.Capture().Length==MetroNetwork.Editable,"Paris presets kept separate from editable lines");
            var firstLine=metro.Lines[railIndex];
            Require(firstLine.alignment.Length==firstLine.stops.Length-1&&firstLine.Metres>7000,"Paris surveyed geometry");
            Require(metro.Remove(railIndex,firstLine.stops[0])!=null,"Paris preset edit guard");
            ParisChoose(0);
            Pose(metro.Lines[railIndex].stops[9],-13,61,1040,0);
            yield return photo("ParisLines");
            ParisChoose(19);Pose(metro.Lines[railIndex].stops[4],16,50,640,0);
            yield return photo("ParisRER");
            ParisChoose(metro.paris.routes.Length);
            Debug.Log("Metropolis TER platforms "+metro.paris.terminals.Count);
            Require(metro.paris.terminals.Count==7,"Paris TER platforms");
            var berth=metro.paris.Platform(0).train.Berth;
            localTime=(metro.paris.board[0].minute-1)/60f;
            focus=goal=berth+Vector3.up*2;distance=goalDistance=149;
            angle=goalAngle=28;tilt=goalTilt=48;PlaceCamera();view.Rebuild(true);
            yield return photo("ParisTER");
            var region=sim.Region;
            Debug.Log($"Metropolis Greater Paris {region.hubs.Length} hubs, {region.trains.Length} trains, {region.inbound} inbound, {region.outbound} outbound, {region.outer} outer, {region.changes} changes");
            Require(region.inbound>0&&region.outbound>0&&region.outer>0&&region.changes>0,"regional flow");
            for(int i=0;i<32;i++)Require(region.lines[i].boardings>0,"regional passengers "+RegionCode(i));
            bool valid=true;
            int transfersAtHall=0;
            foreach(var t in region.trains){
                int start=ParisRegion.ServiceTime(t.calls[0].arr%86400);
                valid&=t.At(start)>=0&&t.At(ParisRegion.ServiceTime(t.calls[t.calls.Length-1].dep%86400))>=0;
                int aboard=0;
                foreach(var stop in t.calls){
                    aboard+=stop.board-stop.exit;
                    if(aboard!=stop.load||aboard<0||aboard>t.Capacity)valid=false;
                }
                if(aboard!=0)valid=false;
            }
            foreach(var b in region.bookings)if(b.count>0){
                int prev=b.home,arrival=-300;
                foreach(var leg in b.legs){
                    bool walk=prev!=region.Origin(leg);
                    if(walk)transfersAtHall+=b.count;
                    valid&=(!walk||(region.hubs[prev].point-region.hubs[region.Origin(leg)].point).magnitude<=230)
                        &&arrival+(walk?600:300)<=region.Start(leg);
                    prev=region.Destination(leg);arrival=region.End(leg);
                }
                valid&=prev==b.home;
            }
            Require(valid&&transfersAtHall>0,"regional seat and transfer conservation");
            Debug.Log("Metropolis TER concourse crossings "+transfersAtHall);
            foreach(var d in metro.paris.board){
                ShowDeparture(d);
                valid&=express>=0;
            }
            Require(valid,"TER board timetable links");
            regionShown=false;localTime=7.92f;
            yield return Press(W-215,131);
            Require(RegionActive&&parisPage==31,"open regional map");
            yield return Press(W-257,42);
            Require(RegionActive&&parisPage==17,"regional RER tab");
            if(!RegionActive||parisPage!=17)ShowRegion(17);
            yield return photo("GreaterParis");
            int districtId=hubId;
            int jobsBefore=region.hubs[hubId].jobs,cashBefore=wallet.Money;
            Require(region.Build(districtId,true)&&region.hubs[districtId].jobs==jobsBefore+200&&wallet.Money==cashBefore-1600,"regional development");
            var suburbSave=sim.CaptureState();
            Require(region.Build(districtId,false)&&suburbSave.Suburbs[districtId]==10&&wallet.Suburbs[districtId]==11,"regional save isolation");
            string tempRegion=System.IO.Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
            try{
                WriteSave(tempRegion,SnapshotNow());
                var loaded=ReadSave(tempRegion);
                Require(loaded.state.Suburbs[districtId]==11,"regional save round trip");
            }finally{System.IO.File.Delete(tempRegion);}
            int peak=0,service=-1;
            foreach(int i in region.lines[17].trains){
                var t=region.trains[i];
                int j=t.At(ParisRegion.Seconds(localTime));
                if(j>=0&&t.calls[j].load>peak){peak=t.calls[j].load;service=i;}
            }
            Require(peak>0,"RER morning service");
            if(service>=0){
                InspectTrain(service);regionTrack=true;atlasScale=.066f;
                yield return photo("ParisExpress");
                var train=region.trains[service];
                int busiest=0;
                for(int k=1;k<train.calls.Length;k++)if(train.calls[k].board>train.calls[busiest].board)busiest=k;
                SelectDistrict(train.calls[busiest].hub,true);
                localTime=(train.calls[busiest].dep-6)/3600f;
                showDistrict=true;nearPlatform=false;
                yield return photo("RegionalDistrict");
                nearPlatform=true;
                yield return photo("RegionalPlatform");
                localTime=7.92f;
            }
            ShowRegion(31);
            yield return photo("RegionalTER");
            ShowRegion(16);
            yield return photo("RegionalMetro");
            localTime=.25f;
            ShowRegion(17);
            yield return photo("ParisNightService");
            localTime=7.92f;
            ShowRegion(22);
            showConnections=true;
            yield return photo("RegionalTransilien");
            showConnections=false;regionShown=false;
            int regionTotal=sim.Stats.RegionalCommuters;
            Require(regionTotal>0&&wallet.RailIncome==sim.Stats.RailRevenue&&wallet.RailIncome>0,"regional fare accounting");
            wallet.TransitPass=true;
            sim.Refresh();
            Require(sim.Stats.RegionalCommuters==regionTotal&&wallet.RailIncome==0,"regional transit pass");
            sim.Step();
            Require(sim.Stats.RegionalCommuters>0&&wallet.RailIncome==0,"regional service next day");
            Debug.Log("Metropolis finished");
        }
    }
}
