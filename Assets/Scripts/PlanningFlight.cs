using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Runs in the isolated diagnostic city. Use the actual placement,
        // inspection and undo paths, including synthetic IMGUI clicks.
        IEnumerator PlanningFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string name){
                if(!ok)Debug.LogError("Planning failed "+name);
                else Debug.Log("Planning passed "+name);
            }
            void Pose(int address,float pitch,float range){
                focus=goal=Pos(address%N,address/N)+Vector3.up*4;
                tilt=goalTilt=pitch;angle=goalAngle=-21;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            Close();SetSpeed(0);cycle=false;clock=10.5f;localTime=7.92f;
            // Sample real addresses at several times without advancing a city day.
            int peakActivity=0,peakPeople=0,observed=0;
            bool tied=true;
            hideUI=true;skyMode=1;
            foreach(float visitHour in new[]{10.95f,12.25f,18.7f}){
                localTime=clock=visitHour;
                Pose(Index(54,56),36,137);
                for(int tick=0;tick<9;tick++)yield return null;
                var index=traffic.Street;
                int people=0,count=0;
                var ids=new System.Collections.Generic.HashSet<int>();
                for(int j=0;j<index.Count;j++){
                    var person=index.Items[j];
                    if(person.Person)people++;
                    if(person.Activity==StreetActivity.None||person.Activity==StreetActivity.WalkingDog)continue;
                    count++;
                    if(!ids.Add(person.Id)||!sim.TravelerAt(person.Home,person.Slot,out var c)||c.Id!=person.Id)tied=false;
                    else if(person.Activity==StreetActivity.Construction||person.Activity==StreetActivity.Sanitation){
                        if(!c.Working((int)(localTime*60)))tied=false;
                    }else if(c.Destination(localTime)!=person.VisitLot)tied=false;
                    for(int k=0;k<index.Count;k++)if(k!=j&&index.Items[k].Person&&index.Items[k].Id==person.Id)tied=false;
                }
                Debug.Log($"Public life {visitHour:F2}  {people} people, {count} at destinations");
                peakActivity=Mathf.Max(peakActivity,count);peakPeople=Mathf.Max(peakPeople,people);observed+=count;
                if(visitHour==12.25f){
                    yield return photo("AzureLunch");
                    for(int j=0;j<index.Count;j++){
                        var guest=index.Items[j];
                        if(guest.Activity!=StreetActivity.Cafe&&guest.Activity!=StreetActivity.Conversation)continue;
                        var street=AccessStreet(guest.Tile);
                        if(street<0)continue;
                        var direction=guest.Position-Curves.Center(tiles,street);
                        if(direction.sqrMagnitude<1)continue;
                        focus=goal=guest.Position+Vector3.up*1.35f;
                        angle=goalAngle=Mathf.Atan2(direction.x,direction.z)*Mathf.Rad2Deg;
                        tilt=goalTilt=13;distance=goalDistance=12;
                        PlaceCamera();view.Rebuild(true);
                        for(int tick=0;tick<10;tick++)yield return null;
                        yield return photo("AzureLunchStreet");
                        break;
                    }
                }
                if(visitHour>18)yield return photo("AzureEveningCrowd");
            }
            Check(tied&&observed>0&&peakActivity<=peakPeople,"unique activity roster and destinations");
            hideUI=false;skyMode=0;clock=10.5f;localTime=7.92f;
            int merged=0;
            foreach(var building in tiles)if(building.lotParent==0&&(building.Area>1||building.parcel.Active&&building.parcel.area>256)&&Zoned(building.kind))merged++;
            Check(merged>20&&Footprint.ValidMap(tiles),"starter block ownership");
            Debug.Log("Port Azure multi-cell addresses "+merged);
            int starterTitles=ParcelBook.For(tiles).sites.Count;
            Check(starterTitles>0,"measured starter properties");
            int envelopes=0,courts=0,corners=0,example=-1;
            bool open=true;
            foreach(var plot in ParcelBook.For(tiles).sites.Values){
                var form=plot.Envelope(tiles[plot.address]);
                if(form==null)continue;
                envelopes++;
                if(plot.free&&plot.ring.Length>4)corners++;
                if(!form.court)continue;
                courts++;
                open&=!form.Inside(form.garden);
                if(example<0||plot.ring.Length>4)example=plot.address;
            }
            Debug.Log($"Street buildings {envelopes}, corners {corners}, courts {courts}");
            Check(open&&courts>0&&corners>0,"open courtyards and clipped corners");
            if(example>=0){hideUI=true;Pose(example,52,102);yield return photo("Courtyard");
                Pose(example,22,84);skyMode=3;clock=15.8f;
                yield return photo("AzureRain");
                skyMode=4;clock=18.55f;
                yield return photo("AzureBlueHour");
                skyMode=1;clock=10.5f;Pose(example,52,102);hideUI=false;
                InspectLot(example);OpenPlan();
                Check(tourPlan?.Surveyed!=null&&tourPlan.Check()==null,"courtyard cutaway");
                if(tourPlan!=null){
                    yield return photo("CourtInterior");
                    VisitRoom(tourPlan,tourPlan.Floors-1,tourPlan.Rooms.Length-1,true);
                    yield return photo("CourtUpper");
                    EndPreview();
                }
                Close();}
            Debug.Log("Port Azure measured addresses "+starterTitles);
            Pose(Index(54,56),42,251);
            yield return photo("Harbor");
            int cash=wallet.Money;
            yield return Press(BarKey(TransitMenu));
            var busiest=PeakQueue();
            Check(busiest.count>0,"live queue");
            yield return photo("Queue");
            if(busiest.count>0){
                VisitQueue(busiest.line,busiest.stop);
                Check(panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail,"visit busiest stop");
            }
            Close();noticeEnd=0;Open(Panel.Budget);
            Check(CashOutlook(wallet,sim.Stats.Net,1,0)==(long)cash+sim.Stats.Net,"first month ledger");
            Check(CashOutlook(wallet,sim.Stats.Net,3,100)==CashOutlook(wallet,sim.Stats.Net,3,0)-300,"staffing scenario");
            yield return photo("Outlook");
            Close();
            ReadAlerts();
            int alert=problems.FindIndex(e=>e.issue==BuildingIssue.Fire);
            Check(alert>=0,"fire alert");
            if(alert>=0){
                int id=problems[alert].lot;
                var pin=new ProblemPin();pin.members.Add(problems[alert]);VisitIssue(pin,0);
                yield return Press(109,287);
                Check(panel==Panel.Layers&&layer==Layer.Fire,"coverage shortcut");
                DismissLayers();
                Check(selected==id&&openIssues!=null&&layer==Layer.Natural,"map returns to issue");
                yield return Press(300,287);
                Check(remedyLot==id&&layer==Layer.Fire,"issue opens response options");
                Pose(id,48,280);
                yield return photo("Compare");
                yield return Press(180,428);
                Check(tool==(int)Kind.Fire&&design[tool]==2,"station selection");
                int place=-1;
                for(int r=1;r<=10&&place<0;r++)
                for(int z=-r;z<=r&&place<0;z++)
                for(int x=-r;x<=r;x++){
                    if(Math.Max(Math.Abs(x),Math.Abs(z))!=r)continue;
                    var box=new Footprint(id%N+x,id/N+z,1,1);
                    if(CheckSite(box)!=null||sim.SiteGroup(box)!=tiles[id].group)continue;
                    place=box.Address;break;
                }
                Check(place>=0,"connected station site");
                if(place>=0){
                    int before=tiles[id].coverage[2];hover=place;Preview();
                    Check(hasCoverage&&coverageGains>0&&coverageAtLot>=before&&price==4400,"station forecast");
                    int projected=coverageAtLot;
                    yield return photo("Protection");
                    Check(cash==wallet.Money&&tiles[place].kind==Kind.Empty&&tiles[id].coverage[2]==before,"forecast read only");
                    ReturnToIssue();
                    Check(tool==0&&layer==Layer.Natural&&selected==id&&cash==wallet.Money,"cancel and restore");
                    CompareResponse(id,Kind.Fire);
                    yield return Press(180,428);
                    hover=place;Preview();Commit();
                    Check(wallet.Money==cash-4400&&tiles[place].kind==Kind.Fire&&watchResponse==id,"station purchase");
                    UndoEdit();CheckResponse();
                    Check(wallet.Money==cash&&tiles[place].kind==Kind.Empty&&watchResponse<0,"station refund");
                    Debug.Log("Planning target coverage "+before+" to "+projected);
                }
            }
            // Replaying the current provider in its original slot must reproduce
            // the actual district totals, including oversubscribed households.
            const int n=16,home=7*n+4,first=home+1;
            var lots=new Tile[n*n];var scratch=new int[n*n];
            for(int x=2;x<13;x++)lots[8*n+x].kind=Kind.Road;
            lots[home]=new Tile{kind=Kind.Homes,level=4,people=80};
            lots[home+2*n].kind=Kind.Power;lots[first+2*n].kind=Kind.Water;
            for(int j=0;j<3;j++)lots[first+j]=new Tile{kind=(Kind)((int)Kind.Waste+j),level=1,design=1};
            using(var test=new CitySim(lots,n)){
                for(int j=0;j<3;j++){
                    int id=first+j;
                    test.ProjectCoverage(id,lots[id],scratch,false);
                    Check(scratch[home]==80&&scratch[home]==lots[home].coverage[j],lots[id].kind+" replay matches allocation");
                    var outage=lots[id];outage.power=false;
                    test.ProjectCoverage(id,outage,scratch,false);
                    Check(scratch[home]==0&&lots[home].coverage[j]==80,"unpowered draft and live data");
                }
                lots[first+3]=lots[first];test.Refresh();
                test.ProjectCoverage(first+3,lots[first+3],scratch,false);
                Check(scratch[home]==80&&lots[first].coverage.x+lots[first+3].coverage.x==80,"no double coverage");
                lots[8*n+5]=lots[8*n+6]=default;test.Refresh();
                test.ProjectCoverage(first+2,lots[first+2],scratch,false);
                Check(scratch[home]==0&&lots[home].coverage.z==0,"unconnected fire station");
            }
            int model=-1;
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var t=tiles[id];
                if(t.kind!=Kind.Homes||Architecture.CustomModel(t)||!Architecture.CanFinish(t)||t.level<3)continue;
                int level=Architecture.InteriorModelLevel(t);
                var lot=new Lot(null,StyleSeed(id%N,id/N),level,t.design,t.income);
                string name=lot.KitName(t,level);
                if(name==null)continue;
                t.style=new BuildingStyle{wall=2,trim=1};
                Check(lot.KitName(t,level)==name,"wall and trim retain "+name);model=id;break;
            }
            Check(model>=0,"loaded modular housing");
            if(model>=0){
                PickTool(0);InspectLot(model);profile=ProfilePage.Architecture;finishLot=model;
                draftStyle=new BuildingStyle{wall=2,trim=1};RefreshFinish();
                Pose(model,21,56);yield return photo("Finishes");
                Check(cards.StudyKit!=null,"selected preview uses actual modules");
                string original=cards.StudyKit;
                draftStyle=new BuildingStyle{wall=3,trim=2,roof=RoofStyle.Garden,ground=Facade.Piers,middle=Facade.Ribbon,top=Facade.Frames};
                RefreshFinish();Pose(model,31,64);yield return photo("WindowBands");
                Check(original!=null&&cards.StudyKit==original,"roof and glazing retain the same kit");
                int key=draftStyle.Key;ApplyFinish();
                Check(tiles[model].style.Key==key,"apply combined finish");UndoEdit();Close();
                var testHome=new Tile{kind=Kind.Homes,level=1,design=1,income=2};
                var geometry=new Geo();int cottages=0;
                for(int seed=0;seed<40&&cottages==0;seed++){
                    var lot=new Lot(geometry,seed,1,1,2);string kit=lot.KitName(testHome,1);
                    if(kit==null)continue;
                    foreach(bool low in new[]{true,false})foreach(RoofStyle kind in new[]{RoofStyle.Hip,RoofStyle.Garden,RoofStyle.Solar,RoofStyle.Gravel}){
                        geometry.Clear();geometry.low=low;
                        testHome.style=new BuildingStyle{roof=kind,ground=Facade.Frames};
                        if(lot.Modules(testHome,0,0,12,10,1,3.15f,true)&&geometry.buildingKit==kit&&geometry.Count>80)cottages++;
                    }
                }
                Check(cottages==8,"house roof and windows at both detail levels");
            }
            Open(Panel.City);highContrast=largerText=true;yield return photo("Accessibility");Close();
            PickTool((int)Kind.Water);preferredSize[tool]=Vector2Int.one;design[tool]=1;
            for(int i=0;i<Count;i++){
                if(tiles[i].kind!=Kind.Empty)continue;
                var box=new Footprint(i%N,i/N,1,1);
                if(sim.SiteGroup(box)==0||CheckSite(box)!=null)continue;
                hover=i;Preview();Pose(i,48,271);yield return photo("WaterSupply");break;
            }
            highContrast=largerText=false;
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            lotSettings[2]=LotRules.Preset(1);lotSettings[2].parking=10;design[2]=1;preferredSize[2]=new Vector2Int(1,2);
            StoreLayout();design[2]=3;lotSettings[2]=default;RestoreLayout();
            Check(design[2]==1&&lotSettings[2].parking==10&&FollowRoad,"layout restore");
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Check(quote.sites>1&&quote.sites==frontParcels.Count&&quote.area==frontArea&&quote.initial>0&&quote.limit>=quote.initial,"measured parcel quote");
            Pose(Index(43,48),59,232);yield return photo("ParcelReview");
            int current=price,amount=quote.sites;
            var details=R(ShelfX+16,ShelfBounds.yMax-201,156,32);
            yield return Press(details);
            Check(lotDetails&&quote.sites==amount&&price==current,"expanded controls preserve estimate");
            yield return photo("LotDetails");
            yield return Press(details);
            Check(!lotDetails&&price==current,"collapse lot controls");
            contextVisible=false;Preview();
            Check(quote.sites==amount&&price==current,"zoning layer off preserves quote");
            contextVisible=true;Preview();
            Commit();PickTool(0);
            Check(current>0&&wallet.Money==cash-current&&ParcelBook.For(tiles).sites.Count>=amount+starterTitles,"measured purchase");
            UndoEdit();Check(wallet.Money==cash,"row refund");

            PickTool(2);rowLots=followRoad=true;preferredSize[2]=default;
            anchor=Index(44,47);hover=Index(37,48);Preview();
            Check(problem==null&&frontParcels.Count>=2&&frontParcels.Exists(p=>p.fit.area!=frontParcels[0].fit.area),"variable measured frontage");
            Pose(Index(43,48),59,232);yield return photo("MixedBend");
            if(busiest.line>=0)yield return CheckLineHistory(photo,busiest.line,Check);
            Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);rowLots=followRoad=paintLots=false;preferredSize[2]=default;
            design[2]=1;lotSettings[2]=LotRules.Preset(1);hover=Index(50,59);Preview();
            int balance=wallet.Money;
            Check(problem==null&&frontParcels.Count==1&&frontArea>0,"fit measured house to curb");
            if(frontParcels.Count!=1)yield break;
            var housePlot=frontParcels[0];int one=housePlot.address,onePrice=price;
            Commit();
            Check(tiles[one].parcel.Active&&wallet.Money==balance-onePrice&&AutoSize,"auto size survives purchase");
            hover=one;Preview();Check(problem!=null&&brush.Count==0,"protect occupied house");
            UndoEdit();
            anchor=Index(48,59);hover=Index(49,60);
            frontPress=Pos(48,59);frontCursor=frontPress.Value+new Vector3(19,0,19);Preview();
            Check(frontParcels.Count==1&&frontArea==19*27&&problem==null,"exact 19 by 27 metre drag");
            PickTool(2);FixMetres(new Vector2Int(21,29));hover=Index(50,59);Preview();
            Check(frontParcels.Count==1&&frontArea==609&&frontParcels[0].fit.span==1900,"fixed 21 by 29 metre site");
            Pose(Index(51,59),60,114);yield return photo("FixedMetres");
            brushNext=true;Preview();Commit();
            Check(Placing&&DesignSize==new Vector2(19,27)&&wallet.Money==balance,"metric brush size");
            if(Placing){
                FinishPlan(true);
                Check(!Placing&&ParcelBook.For(tiles).sites.Count==1&&wallet.Money<balance,"metric brush purchase");
                if(!Placing)UndoEdit();else FinishPlan(false);
            }
            preferredSize[2]=default;fixedMetres[2]=default;
            PickTool(2);rowLots=followRoad=true;
            anchor=Index(45,59);hover=Index(58,59);Preview();
            Check(frontParcels.Count>=4&&frontParcels.Exists(p=>p.FrontMetres%16!=0)&&quote.area==frontArea,"measured straight frontage");
            Pose(Index(54,59),61,302);yield return photo("MixedFrontage");
            Commit();Check(wallet.Money<balance&&Footprint.ValidMap(tiles),"purchase frontage");UndoEdit();
            PickTool(2);rowLots=true;followRoad=false;
            anchor=Index(57,59);hover=Index(46,59);Preview();
            Check(problem==null&&frontParcels.Count>2&&frontParcels[0].ring[1]==frontParcels[1].ring[0],"reverse row shared seam");
            PickTool(2);paintLots=true;rowLots=false;
            anchor=Index(45,57);hover=Index(57,60);Preview();
            int invoice=0;
            var blocks=frontParcels.ToArray();
            foreach(var block in blocks)invoice+=Catalog.Price(block.Plan(Choice()));
            Check(price==invoice&&invoice>0&&quote.sites==blocks.Length&&quote.area==frontArea&&blocks.Length>5,"fill invoice and area");
            Debug.Log($"Measured block {blocks.Length} addresses {frontArea} m2 ${price}");
            Pose(Index(53,58),66,329);yield return photo("MixedBlock");
            Commit();
            bool same=wallet.Money==balance-invoice&&Footprint.ValidMap(tiles);
            foreach(var block in blocks){
                same&=tiles[block.address].parcel.area==block.fit.area&&tiles[block.street].kind==Kind.Road;
                foreach(var other in blocks)if(other!=block)same&=!block.Overlaps(other);
            }
            Check(same&&tiles[Index(48,58)].kind==Kind.Road,"individual titles and preserved road");
            UndoEdit();Check(wallet.Money==balance&&ParcelBook.For(tiles).sites.Count==0,"block refund");
            paintLots=false;
            PickTool(4);design[4]=3;hover=Index(53,59);Preview();
            Check(frontArea>=1000&&problem==null,"factory site");
            PickTool(2);preferredSize[2]=Vector2Int.one;hover=Index(53,59);Preview();
            Check(previewLot.Area==1&&problem==null,"legacy compact lot");preferredSize[2]=default;
            PickTool(1);resurface=true;design[1]=5;anchor=Index(45,58);hover=Index(59,58);Preview();
            Check(streetQuote.count==15&&streetQuote.metres==240&&streetQuote.upkeep==15&&streetQuote.lost==15&&price==720,"cycle track quote");
            Pose(Index(51,58),49,262);yield return photo("StreetDesigner");
            Commit();anchor=-1;
            Check(tiles[Index(50,58)].design==5,"cycle tracks applied");UndoEdit();
            Check(tiles[Index(50,58)].design==0,"street undo");
            PickTool(1);resurface=true;design[1]=0;edgeChoice=Streets.Benches;
            anchor=Index(47,58);hover=Index(54,58);Preview();
            streetPalette=true;Pose(Index(51,58),36,117);yield return photo("Furniture");
            Commit();anchor=-1;streetPalette=false;
            Check(tiles[Index(50,58)].layout==Streets.Benches&&Footprint.ValidMap(tiles),"benches on upgraded street");
            PickTool(2);rowLots=followRoad=true;paintLots=false;
            preferredSize[2]=default;lotSettings[2]=default;design[2]=0;
            StoreLayout();preferredSize[2]=Vector2Int.one;RestoreLayout();
            Check(AutoSize&&FollowRoad,"restore adaptive mode");
            anchor=Index(45,59);hover=Index(56,59);Preview();
            var savedBlocks=frontParcels.ToArray();
            Pose(Index(53,59),54,284);yield return photo("AutoHomes");
            Commit();PickTool(0);Save();FinishSave();Open(Panel.Load);
            Check(slot!=null&&slot.money==wallet.Money&&saveThumbnail!=null,"thumbnail and save balance");
            yield return photo("SavedCity");
            Close();LoadCity(false);SetSpeed(0);
            Check(tiles[Index(50,58)].layout==Streets.Benches,"furniture save and reload");
            bool titles=savedBlocks.Length>1&&Footprint.ValidMap(tiles);
            foreach(var block in savedBlocks){
                var actual=tiles[block.address];
                titles&=actual.kind==Kind.Homes&&actual.parcel.span==block.fit.span&&actual.parcel.run==block.fit.run&&
                    ParcelBook.For(tiles).sites.TryGetValue(block.address,out var restored)&&restored.SameQuote(block);
            }
            Check(titles,"mixed metric titles after reload");
            if(titles){
                bool inside=true;
                foreach(var p in savedBlocks){
                    var t=tiles[p.address];t.level=1;t.power=t.water=true;
                    tiles[p.address]=t;
                    foreach(bool far in new[]{false,true}){
                        var geo=new Geo{low=far};
                        new Lot(geo,StyleSeed(p.address%N,p.address/N),1,t.design,t.income).ParcelBuilding(t,p.fit.Width,p.fit.Depth,p);
                        var mesh=geo.Bake();var bounds=mesh.bounds;Destroy(mesh);
                        inside&=geo.Count>0&&bounds.max.y>2&&
                            Mathf.Max(Mathf.Abs(bounds.min.x),Mathf.Abs(bounds.max.x))<=p.FrontMetres*.5f+.05f&&
                            Mathf.Max(Mathf.Abs(bounds.min.z),Mathf.Abs(bounds.max.z))<=p.RearMetres*.5f+.05f;
                        Debug.Log($"Measured shell {p.FrontMetres}x{p.RearMetres}m {bounds} {geo.buildingKit}");
                    }
                }
                Check(inside,"near and distant buildings inside measured lots");
                view.Changed(true);hideUI=true;Pose(Index(51,59),35,158);yield return photo("MetricHomes");hideUI=false;
                LoadCity(false);SetSpeed(0);
            }
            yield return CheckStreetTools(photo,Check);
            Begin(false);Close();SetSpeed(0);PickTool(CurveTool);design[1]=0;edgeChoice=Streets.Trees;
            foreach(int tile in new[]{Index(43,58),Index(51,62),Index(60,58)}){hover=tile;ClickCurve();}
            int bendId=Index(51,60);
            Check(Curves.Curved(tiles[bendId])&&tiles[bendId].layout==Streets.Trees,"curved edges applied");
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[bendId].layout==Streets.Trees,"curved edge reload");
            PickTool(1);resurface=editLanes=true;draftLanes=0x4326;hover=bendId;Preview();
            Check(problem==null&&upgrades.Count>4,"editable lane curve quote");
            Pose(bendId,50,161);yield return photo("LanePreview");
            Commit();anchor=-1;
            Check(tiles[bendId].lanes==draftLanes&&Footprint.ValidMap(tiles),"section upgrade on a bend");
            PickTool(0);Pose(bendId,54,148);yield return photo("LaneBend");
            PickTool(1);singleItem=streetPalette=true;pickedItem=Streets.Racks;hover=bendId;itemSlot=0;
            Commit();Check(tiles[bendId].furniture!=0,"cycle rack on a bend");
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[bendId].furniture!=0&&tiles[bendId].lanes==0x4326,"custom curve reload");
            Begin(false);Close();SetSpeed(0);PickTool(1);design[1]=0;
            anchor=Index(43,58);hover=Index(61,58);Commit();anchor=-1;
            PickTool(2);rowLots=followRoad=paintLots=false;lotSettings[2]=LotRules.Preset(2);
            policy=new DistrictPlan{style=1,min=5,max=7,shops=40,bays=1,setback=3,basement=true,continuous=true};
            districtBrush=true;eraseDistrict=false;anchor=Index(46,59);hover=Index(56,62);Preview();
            Pose(Index(51,59),51,184);yield return photo("DistrictBrush");
            PaintDistrict();anchor=-1;
            Check(tiles[Index(50,59)].district.Equals(policy),"paint district");
            UndoEdit();Check(!tiles[Index(50,59)].district.Active,"district undo");
            anchor=Index(46,59);hover=Index(56,62);PaintDistrict();anchor=-1;
            PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
            Check(tiles[Index(50,59)].district.Equals(policy),"district reload");
            PickTool(2);design[2]=2;FixMetres(new Vector2Int(36,40));hover=Index(50,59);Preview();
            Debug.Log($"District permit {problem} {frontParcels.Count} lots, {frontBays} spaces");
            Check(problem==null&&frontParcels.Count==1,"district permit");
            if(problem==null&&frontParcels.Count==1){
                var p=frontParcels[0];int id=p.address;Commit();
                var test=tiles[id];test.level=1;test.power=test.water=true;tiles[id]=test;
                var park=new ParkingLot(id,test,p.street,p.fit.yaw,p);
                Check(Catalog.Mixed(test)&&test.wings.Tallest==5&&DistrictPlan.BusinessFloors(test)==2,"district mixed floors");
                Check(park.belowStreet&&park.usable>=1&&park.bays.Exists(b=>b.Accessible&&b.position.y< -3),"district basement");
                Check(p.Envelope(test)?.hasCafe==true,"district cafe");
                PickTool(0);view.Changed(true);hideUI=true;Pose(id,27,76);yield return photo("DistrictFront");hideUI=false;
                var buildingPlan=PlanAt(default,id,true);
                Check(buildingPlan.TargetFloor==2&&buildingPlan.Use(1,0)==IndoorUse.Retail&&buildingPlan.Check()==null,"district interior");
                PickTool(2);districtBrush=true;policy.historic=true;hover=id;PaintDistrict();
                Check(tiles[id].district.historic,"preserve block");
                PickTool(10);hover=id;Preview();Check(problem!=null&&brush.Count==0,"preserved demolition rejected");
                PickTool(0);Save();FinishSave();LoadCity(false);SetSpeed(0);
                Check(tiles[id].district.historic&&tiles[id].parcel.Active,"preserved title reload");
            }
            skyMode=3;clock=17.55f;hideUI=true;
            Pose(Index(50,59),18,54);yield return photo("StreetShower");
            Check(Shader.GetGlobalVector("_CityWeather").x>.99f,"rain reaches shader");
            skyMode=4;clock=19.12f;yield return photo("WetDusk");
            var clearing=Shader.GetGlobalVector("_CityWeather");
            Check(clearing.x==0&&clearing.z==1,"wet pavement after rain");
            hideUI=false;skyMode=0;
            int worn=Index(50,58);
            Check(tiles[worn].kind==Kind.Road,"street wear test road");
            int wearStart=tiles[worn].age;
            sim.Step();
            Check(tiles[worn].age>wearStart,"daily road wear");
            tiles[worn].age=243;
            PickTool(1);design[1]=tiles[worn].design;resurface=true;roadStroke.Clear();roadStroke.Add(worn);
            brush.Clear();price=0;problem=null;UpgradePreview(design[1]);
            Check(upgrades.TryGetValue(worn,out var patched)&&patched.age==0&&price>0,"funded road repair");
            var loading=new ParkingBay();
            loading.calendar.Add(new ParkingVisit{bay=loading,arrival=726,driveIn=3,departure=735,driveOut=1});
            Check(!ParkingBook.Available(loading,720,724)&&ParkingBook.Available(loading,736,740),
                "loading respects reserved curb manoeuvres");
            Debug.Log("Planning finished");
        }
    }
}
