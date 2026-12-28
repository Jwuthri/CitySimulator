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
            int kit=0,regional=0,survey=0,mixed=0,civic=0,other=0,houses=0;
            for(int i=0;i<sim.BuildingCount;i++){
                var t=tiles[sim.BuildingId(i)];
                if(t.level<1||t.build>0||t.lotParent!=0)continue;
                if(t.mapped)survey++;
                else if(Architecture.RegionalHome(t,Bay.World))regional++;
                else if(Architecture.CanFinish(t)){
                    kit++;
                    if(t.kind==Kind.Homes&&!Architecture.CustomModel(t)&&Architecture.InteriorModelLevel(t)<=2)houses++;
                }else if(Catalog.Mixed(t))mixed++;
                else if(t.kind==Kind.School||t.kind==Kind.Clinic)civic++;
                else other++;
            }
            Debug.Log($"Model coverage | {city} | {kit} | {houses} | {mixed} | {civic} | {other} | {regional} | {survey}");
        }

        // Isolated diagnostic saves. Tests use the same buttons, cost and mesh
        // builders as the player. No real-time simulation during comparison shots.
        IEnumerator MetropolisFlight(Func<string,IEnumerator> photo){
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
            yield return Press(W-102,73);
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
            yield return PressMenu(ZoneMenu,0);
            yield return Press(ShelfX+149,ShelfY+131);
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
                    var lot=new ParkingLot(id,t,p.street,view.LotFacing(id,t));
                    parking+=lot.usable;
                    var point=sim.Geometry.Doorstep(id,p.street);
                    Require((point-lot.entrance).sqrMagnitude<.1f,"walk and parking entrance "+id);
                    var floors=FloorPlan.Create(default,id,t,p.fit.yaw,20,t.kind==Kind.Homes);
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
                Require(Architecture.CanFinish(tiles[box.Address]),"collection routing "+use);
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
            Debug.Log("Metropolis finished");
        }
    }
}
