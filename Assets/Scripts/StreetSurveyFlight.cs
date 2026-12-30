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
        bool paintStudy;
        // A private Port Azure run, including actual IMGUI interactions. All
        // mutations below belong to this diagnostic process and its temp save.
        IEnumerator StreetSurveyFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string title){
                if(ok)Debug.Log("Survey passed "+title);
                else Debug.LogError("Survey failed "+title);
            }
            void Look(int id,float range,float pitch=38,float yaw=-23){
                focus=goal=Pos(id%N,id/N)+Vector3.up*5;
                tilt=goalTilt=pitch;angle=goalAngle=yaw;distance=goalDistance=range;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }
            SetSpeed(0);cycle=hideUI=false;clock=10.5f;localTime=7.92f;
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-streetProfile")>=0){
                bool original=Array.IndexOf(Environment.GetCommandLineArgs(),"-originalBays")>=0;
                hideUI=true;skyMode=1;
                int id=Index(55,50);
                foreach(int range in new[]{33,125,376}){
                    Look(id,range,range==33?15:38,-23);
                    for(int j=0;j<3;j++)yield return SurveyTiming((original?"original":"fitted")+" range "+range+" pass "+j,300);
                }
                Debug.Log("Survey finished");yield break;
            }
            int a=-1,b=-1,school=-1,curved=-1;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);var t=tiles[id];
                if(!CardLot(id)||t.build>0)continue;
                if(t.kind==Kind.School)school=id;
                if(t.kind==Kind.Shops&&!Catalog.Office(t)){
                    if(t.parcel.Active&&(curved<0||t.parcel.Width>tiles[curved].parcel.Width))curved=id;
                    if(a<0)a=id;
                    else if(b<0||(SearchPosition(id)-SearchPosition(a)).sqrMagnitude<(SearchPosition(b)-SearchPosition(a)).sqrMagnitude)b=id;
                }
            }
            Check(a>=0&&b>=0&&school>=0,"two open shops and a school");
            if(a<0||b<0||school<0)yield break;
            Look(a,155);yield return null;
            StreetCard(a);
            var box=AddressRect(0,a);
            yield return Press(box.x+145,box.y+68);
            yield return Press(box.x+240,box.y+25);
            Check(ShowingCards&&compareLot==a&&addressTab==1,"pin retains the Activity tab");
            StreetCard(b);
            var prior=focus;
            yield return photo("SurveyCards");
            Check(ShowingCards&&compareLot==a&&selected==b&&addressTab==1,"two persistent addresses");
            yield return Press(W/2+197,BarTop-41);
            Check(RoadPreview&&CanRetrace,"street to road preview");
            hover=Index(54,56);Preview();
            yield return photo("StreetRoadPreview");
            Cancel();Check(RetraceStreet()&&ShowingCards&&selected==b&&compareLot==a&&addressTab==1&&focus==prior,"cancel restores pin, tab and view");
            var rhs=AddressRect(0,b);var lhs=AddressRect(1,a);
            Check(StackCards||!rhs.Overlaps(lhs)&&rhs.y==lhs.y,"pinned and selected cards align");
            yield return Press(rhs.x+155,rhs.y+283);
            Check(panel==Panel.Layers&&layer==Layer.Employment,"employment button opens the map");
            yield return photo("SurveyJobs");
            Check(observations.Count>0&&observations.TrueForAll(o=>insights[o.id].Score(layer)==o.value),"employed adults and workplace columns match records");
            yield return Press(343,129);
            Check(ShowingCards&&selected==b&&compareLot==a&&addressTab==1&&focus==prior,"map returns to both addresses and camera");
            var access=StackCards?rhs:lhs;
            yield return Press(access.x+205,access.y+68);
            var near=NearbyTransit(b);
            Check(addressTab==2&&near.line>=0&&near.stop>=0&&near.metres>0,"shared Access tab shows scheduled service");
            yield return photo("SurveyAccess");
            if(near.line>=0){
                yield return Press(rhs.x+145,rhs.y+176);
                Check(panel==Panel.Buses||panel==Panel.Metro||panel==Panel.Rail,"open the nearest scheduled line");
            }
            Close();compareLot=-1;noticeEnd=0;
            var balance=new ConstructionDemand();
            var openHome=new Tile{kind=Kind.Homes,level=1,connected=true,power=true,water=true};
            var newOffice=new Tile{kind=Kind.Offices,level=5,build=10};
            var unfunded=new Tile{kind=Kind.Shops,level=0};
            balance.AddSupply(openHome);balance.AddSupply(unfunded);balance.AddSupply(newOffice);balance.Balance(0);
            Check(balance.supply.x==Catalog.Capacity(openHome)&&balance.supply.z==0&&balance.building.z==Catalog.JobCapacity(newOffice)&&
                balance.building.y==0,"funded construction separated from vacancies and vacant land");
            Check(balance.Gap.z==-16&&balance.PlannedGap.z==Catalog.JobCapacity(newOffice)-16&&balance.plannedTarget.x>balance.target.x,
                "signed supply gaps and housing target respond to planned jobs");
            yield return Press(DialKey(0));yield return Press(220,BarTop-457);
            Check(demandPinned&&supplyTab,"open supply comparison");
            yield return Press(126,BarTop-292);
            Check(demandFocus==2,"compare office vacancies");
            yield return photo("SurveySupply");
            yield return Press(126,BarTop-102);
            Check(panel==Panel.Layers&&layer==Layer.Power,"supply comparison opens utility map");
            DismissLayers();Close();supplyTab=false;
            Look(Index(54,56),376);
            yield return null;
            Check(AuditFrontages(),"model audit reached supplied and generated geometry");
            Check(nearBays>0&&nearBays==farBays,"matched apartment bays at both distances");
            Check(windowBays>0&&doorRejects>0,$"retail {windowBays} clear displays, {doorRejects} reserved thresholds");
            int home=surveyHome;
            Check(home>=0,"perimeter home selected");
            if(home>=0){
                var plot=ParcelBook.For(tiles).sites[home];
                var direction=Quaternion.Euler(0,plot.fit.yaw,0)*Vector3.forward;
                focus=goal=plot.Portal+direction*3+Vector3.up*6;
                tilt=goalTilt=10;angle=goalAngle=plot.fit.yaw-18;distance=goalDistance=22;
                PlaceCamera();view.Rebuild(true);hideUI=true;clock=12;
                yield return photo("StreetApartment");
                skyMode=3;clock=17.5f;yield return photo("StreetRain");
                skyMode=1;clock=22;yield return photo("StreetNight");
                skyMode=0;clock=10.5f;hideUI=false;
                Look(home,126);StreetCard(home);
                var homeBox=AddressRect(0,home);
                yield return Press(homeBox.x+275,homeBox.y+71);
                Check(addressTab==3,"open Why from the street");
                yield return Press(homeBox.x+48,homeBox.y+283);
                Check(Watched(home)==0,"track through the card");
                TrackStreet(a);TrackStreet(b);
                compareLot=home;StreetCard(b);
                yield return photo("StreetWhy");
                bool large=largerText;largerText=true;
                yield return photo("StreetLarge");
                var savedLetter=wallet.letter;
                wallet.letter=new ResidentLetter{home=home,author=1,opened=wallet.Day,issue=LetterTopic.Power};
                StreetCard(home);compareLot=b;expandedLot=home;yield return photo("StreetLetter");
                RetraceStreet();PickTool(1);Cancel();
                Check(RetraceStreet()&&ShowingCards&&compareLot==b&&selected==home&&largerText,"large text road return");
                wallet.letter=savedLetter;StreetCard(b);compareLot=home;
                Check(ShowingCards&&compareLot==home,"large text retains pinned home");
                var shortBox=AddressRect(0,b);
                yield return Press(shortBox.x+219,shortBox.y-22);
                Check(showPinned,"compact pair switches to pin");
                shortBox=AddressRect(1,home);
                yield return Press(shortBox.x+64,shortBox.y-22);
                Check(!showPinned,"compact pair returns to selection");
                largerText=large;
                var origin=focus;
                yield return Press(AddressRect(0,b).x+165,AddressRect(0,b).y+284);
                Check(WatchOpen&&streetReadings.Count==3&&watchMode==1,"open street changes");
                yield return photo("StreetChange");
                yield return Press(231,181);
                Check(watchMode==2&&layer==Layer.Zones&&!LayerArt,"physical building heights");
                yield return Press(246,219);
                Check(formSchool&&layer==Layer.Education&&!LayerArt,"education by building form");
                yield return photo("StreetForm");
                GoToLot(school);yield return null;
                yield return Press(343,129);
                Check(ShowingCards&&compareLot==home&&selected==b&&focus==origin&&addressTab==3,"restore pair and camera after pan");
                Close();compareLot=-1;addressTab=0;
                var previous=tiles[home];var change=new Edit();change.ids.Add(home);
                tiles[home]=default;StreetEdit(change,false);tiles[home]=previous;
                Check(!SameSite(streetReadings[0]),"same-use replacement excluded");
                StreetEdit(change,true);
                Check(SameSite(streetReadings[0]),"undo restores tracked identity");
                tiles[home].level=0;StreetEdit(change,false);tiles[home]=previous;
                Check(!SameSite(streetReadings[0]),"site offered for sale cannot transfer a baseline");
                StreetEdit(change,true);
                var original=tiles[home];tiles[home].distress=0;tiles[home].value=0;
                Check(!CardReason(home,tiles[home],sim.Report(home)).title.Contains("Decline"),"value limit is not a decline warning");
                tiles[home]=original;
            }
            int palette=0,masks=0;
            for(int index=0;index<13;index++){
                if(CityKits.Pigment(CityKits.Find("vehicle/"+ImportedFleet.Names[index]).slice)>0)masks++;
                if(index>=7)Check(ImportedFleet.Paint(48,index)==0,"protected livery "+ImportedFleet.Names[index]);
            }
            for(int i=0;i<180;i++)palette|=1<<ImportedFleet.Paint(i,2);
            Check(palette==127&&masks==9,"nine paint channels and six alternate pigments");
            Look(school,238);CardLayer(Layer.Education);
            yield return photo("SurveySchool");
            Check(observations.Exists(o=>o.id==school&&o.value==100*tiles[school].jobs/Max(1,Catalog.Posts(tiles[school]))),"school staff ratio");
            var at=cam.WorldToScreenPoint(SearchPosition(school));
            int hit=PickObservation(at);
            Check(hit>=0&&observations[hit].id==school,"school pick resolves the right address");
            Look(school,1100);yield return null;yield return null;
            Check(observations.Count==0&&Shader.GetGlobalFloat("_ColumnActive")==0,"city scale keeps the lot colors");
            Look(school,238);yield return null;yield return null;
            Check(observations.Count>0,"returning to the street restores columns");
            Look(Index(54,56),376);
            layer=Layer.Noise;extraLayers=true;RefreshMap();yield return photo("SurveyNoise");
            Check(fieldCount>0&&fieldCount==insights.Count&&Shader.GetGlobalFloat("_FieldActive")==1,"noise field address count");
            layer=Layer.Pollution;extraLayers=false;RefreshMap();yield return photo("SurveyAir");
            Check(fieldCount>0&&fieldTexture.filterMode==FilterMode.Bilinear,"continuous pollution field");
            yield return Press(W*.5f-195,BarTop-126);
            Check(!LayerArt,"lot-only toggle");
            yield return Press(W*.5f-195,BarTop-126);
            Check(LayerArt,"restore field");
            FleetAudit.current=new FleetAudit();
            Look(Index(54,56),170);layer=Layer.Traffic;RefreshMap();SetSpeed(1);
            for(int j=0;j<36;j++)yield return null;
            yield return photo("SurveyFlow");
            Check(observations.Count>0&&observations.Count<=traffic.LaneSamples&&observations.TrueForAll(o=>o.value>=0&&o.value<=100),"flow from sampled drivers");
            bool picked=false;
            for(int i=0;i<observations.Count&&!picked;i++){
                var o=observations[i];var pixel=cam.WorldToScreenPoint((o.from+o.to)*.5f);
                if(pixel.z<=0||pixel.x<0||pixel.x>Screen.width||pixel.y<0||pixel.y>Screen.height)continue;
                int index=PickObservation(pixel);
                picked=index>=0&&observations[index].id==o.id&&observations[index].value==o.value;
            }
            Check(picked,"lane hover resolves a measured vehicle");
            motion=false;yield return photo("SurveyArrows");
            Check(observations.Count==directionBins.Count,"reduced motion one arrow per approach");
            motion=true;SetSpeed(0);DismissLayers();
            int subjects=FleetAudit.current.Save();FleetAudit.current=null;
            Check(subjects>0,"fleet render queue subjects "+subjects);
            Check(Shader.GetGlobalFloat("_FieldActive")==0,"ordinary map has no field");
            for(int i=0;i<4;i++){
                var n=Quaternion.Euler(0,i*90,0)*Vector3.left;
                Check(Vector3.Dot(n,Lot.SocketNormal(n*3,i*90))>.999f,"stored orientation "+i);
            }
            Check(Lot.SocketNormal(Vector3.right*3,0).x>.99f,"inward socket is corrected");
            var clinic=new Tile{kind=Kind.Clinic,level=1,power=true,jobs=3};
            var staff=new Operations{Crew=new Workforce{Day=1,Night=1,Evening=1}};
            var lit=HarborView.WindowLight(clinic,staff);
            Check(lit.r==7&&lit.a>161,"three clinic shifts reach the renderer");
            clinic.power=false;
            Check(HarborView.WindowLight(clinic,staff).a==161,"unpowered clinic has zero lit fraction");
            clinic.mapped=true;
            Check(HarborView.WindowLight(clinic,staff).a==0&&!CanStyle(clinic),"mapped architecture bypasses managed windows");
            int house=Array.FindIndex(tiles,t=>t.kind==Kind.Homes&&t.level==3&&t.lotParent==0&&t.power&&t.people>0&&!Catalog.Mixed(t)&&t.Area>1);
            Check(house>=0&&HarborView.WindowLight(tiles[house],default).a>1,"multi-lot homes participate in lighting");
            hideUI=true;
            int street=curved>=0?curved:a;
            var sign=Lot.TradeName(tiles[street],StyleSeed(street%N,street/N));
            var frontage=tiles[street].parcel;
            if(curved>=0){
                var site=ParcelBook.For(tiles).sites[street];
                var forward=Quaternion.Euler(0,site.fit.yaw,0)*Vector3.forward;
                focus=goal=site.Portal+forward*3+Vector3.up*3.4f;
                tilt=goalTilt=9;angle=goalAngle=site.fit.yaw-18;distance=goalDistance=18;
                PlaceCamera();view.Rebuild(true);noticeEnd=0;
            }else Look(street,34,15,view.LotFacing(street,tiles[street])-21);
            Debug.Log($"Survey retail {street} {sign} width {frontage.Width} yaw {frontage.yaw} shifts {sim.Report(street).firstShift} to {sim.Report(street).lastShift}");
            var shift=sim.Report(street);
            Check(shift.firstShift<shift.lastShift&&Transit.Shutter(tiles[street],shift,shift.firstShift*.25f)==0&&
                  Transit.Shutter(tiles[street],shift,shift.lastShift*.25f)==1,"retail lights and shutters share staffed hours");
            yield return photo("SurveyRetail");
            clock=17.5f;yield return photo("SurveyDusk");
            yield return SurveyTiming("retail at dusk");
            clock=22;yield return photo("SurveyNight");
            if(house>=0){Look(house,48,20,view.LotFacing(house,tiles[house])-24);yield return photo("SurveyHomes");}
            clock=10.5f;hideUI=false;Look(Index(54,56),295);
            hideUI=true;clock=17.5f;yield return SurveyTiming("district at dusk");
            clock=10.5f;hideUI=false;
            ReadAlerts();SelectBulletin();
            yield return photo("SurveyNews");
            if(bulletin>=0){
                int topic=(int)problems[bulletin].issue;
                yield return Press(MetricKey(1).center.x+171,BarTop-29);
                Check(quietUntil[topic]==wallet.Day+7&&(bulletin<0||(int)problems[bulletin].issue!=topic),"mute duplicate stories");
            }
            int fire=problems.FindIndex(p=>p.issue==BuildingIssue.Fire&&sim.VehicleGroup(sim.Frontage(p.lot))!=0);
            Check(fire>=0,"fire coverage gap");
            if(fire>=0){
                int id=problems[fire].lot;TrackStreet(id);
                int trackedCount=streetReadings.Count;
                var warning=new ProblemPin();warning.members.Add(problems[fire]);
                VisitIssue(warning,0);Look(id,124);compareLot=home;
                var position=focus;
                yield return Press(W/2+28,BarTop-41);
                yield return photo("StreetSources");
                Check(expandedLot==id&&OverHud(new Vector3(Screen.width*.5f,scale*(H-BarTop+41))),"reason strip captures input");
                Check(RetraceStreet()&&selected==id,"first escape closes only reasons");
                int station=ClosestStation(id,Kind.Fire);
                if(station>=0){
                    yield return Press(W/2+108,BarTop-41);
                    Check(selected==station&&CanRetrace,"visit fire station from alert");
                    PickTool(CurveTool);firstPoint=Index(54,56);Cancel();
                    bool back=RetraceStreet()&&selected==station&&RetraceStreet();
                    Check(back&&selected==id&&compareLot==home&&openIssues==warning&&focus==position&&rate==0,"preview to provider to fire alert");
                }
                compareLot=-1;
                CompareResponse(id,Kind.Fire);
                yield return null;
                var first=journal[0];int before=first.initial;
                FollowAlert(id,BuildingIssue.Fire);
                Check(journal.Count==1&&before>0&&first==journal[0]&&!first.closed,"forecast keeps the live case open");
                ReturnToIssue();Close();
                var path=System.IO.Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".tide");
                Snapshot restored,control;
                int hold=(int)BuildingIssue.Power;
                quietUntil[hold]=wallet.Day+7;
                try{WriteSave(path,SnapshotNow());restored=ReadSave(path);control=ReadSave(path);}
                finally{if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
                Begin(false,control);SetSpeed(0);Close();
                for(int j=0;j<30;j++)AdvanceCityDay();
                int untreated=Shortfall(tiles[id],Kind.Fire);
                Debug.Log($"Survey control day {wallet.Day} lot {id} missing fire {untreated}, gaps {StreetGaps(tiles[id])}");
                Begin(false,restored);SetSpeed(0);Close();
                Check(streetReadings.Count==trackedCount&&streetReadings[0].id==home&&SameSite(streetReadings[0]),"watched street restored with original baseline");
                Check(journal.Count==1&&journal[0].initial==before&&journal[0].lots.Length==first.lots.Length,"saved alert cohort");
                Check(quietUntil[hold]==wallet.Day+7,"muted topic expires on the saved day");
                var loaded=tiles[street].parcel;
                Check(sign==Lot.TradeName(tiles[street],StyleSeed(street%N,street/N))&&loaded.yaw==frontage.yaw&&
                      loaded.span==frontage.span&&loaded.Center==frontage.Center,"saved shop identity and footprint");
                var outcome=journal[0];MeasureCase(outcome);
                Check(!outcome.closed,"missing coverage after reload");
                // Keep the controlled check distinct from the 30-day run.
                // A change of use during the latter is a real outcome.
                var recovered=first.Copy();
                var original=Array.ConvertAll(first.lots,lot=>tiles[lot].coverage[2]);
                foreach(int lot in first.lots)tiles[lot].coverage[2]=Catalog.ServiceDemand(tiles[lot],Kind.Fire);
                MeasureCase(recovered);
                Check(recovered.closed&&recovered.current==0&&recovered.removed==0,"recovery requires coverage at tracked addresses");
                var removed=first.Copy();var priorKind=tiles[id].kind;tiles[id].kind=Kind.Empty;
                MeasureCase(removed);tiles[id].kind=priorKind;
                Check(removed.removed>0,"removed site distinguished from recovery");
                for(int k=0;k<first.lots.Length;k++)tiles[first.lots[k]].coverage[2]=original[k];
                CompareResponse(id,Kind.Fire);
                yield return Press(180,428);
                int place=SuggestedStation(id,Kind.Fire,design[tool]);
                Debug.Log($"Survey station suggestion {place} for {id} design {design[tool]} vehicle network {sim.VehicleGroup(sim.Frontage(id))}");
                Check(place>=0&&tool==(int)Kind.Fire,"connected fire station site");
                if(place>=0&&tool==(int)Kind.Fire){
                    hover=place;Preview();Check(hasCoverage&&coverageAtLot>tiles[id].coverage[2],"station forecast improves target");Commit();Close();
                    Check(tiles[place].kind==Kind.Fire&&outcome.station==place&&outcome.projected>=0&&!outcome.closed,"order records forecast and keeps unmet demand open");
                    PickTool(0);StreetCard(id);compareLot=home;
                    var here=focus;
                    int serving=LocalSource(id,7);
                    Check(serving==place,"new station candidate for affected address");
                    if(serving==place){
                        yield return Press(W/2+106,BarTop-41);
                        Check(CanRetrace&&selected==place,"follow actual station from fire warning");
                        PickTool(1);hover=Index(54,56);Preview();Cancel();
                        Check(RetraceStreet()&&selected==place&&RetraceStreet()&&selected==id&&compareLot==home&&here==focus&&rate==0,
                            "street preview to station to original shop");
                    }
                    Close();compareLot=-1;
                    for(int j=0;j<15;j++)AdvanceCityDay();
                    Snapshot recruiting;
                    try{WriteSave(path,SnapshotNow());restored=ReadSave(path);recruiting=ReadSave(path);}
                    finally{if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
                    Begin(false,restored);SetSpeed(0);Close();outcome=journal[0];
                    Check(watchIndex>=0&&Watched(id)>=0&&streetReadings.Count==trackedCount&&
                        wallet.Day-streetReadings[Watched(id)].day==15&&outcome.station==place,"day 15 reload preserves baseline and station");
                    for(int j=0;j<15;j++)AdvanceCityDay();
                    Debug.Log($"Survey station {place} route {sim.ServiceRoute(place,id)} jobs {tiles[place].jobs} limit {StationLimit(place,id)} forecast gap {outcome.projected}");
                    Debug.Log($"Survey with station day {wallet.Day} lot {id} missing fire {Shortfall(tiles[id],Kind.Fire)}, gaps {StreetGaps(tiles[id])}");
                    bool MatchesReview(){
                        var review=decisions.Find(d=>d.lot==id&&d.provider==place+1);
                        return review!=null&&review.week.date==8&&review.month.date==31&&
                            review.month.crew==$"{tiles[place].jobs}/{Catalog.JobCapacity(tiles[place])} staff"&&
                            review.month.gaps==MissingServices(tiles[id]);
                    }
                    Check(MatchesReview()&&(Shortfall(tiles[id],Kind.Fire)==0||!outcome.closed&&outcome.current>0),
                        "automatic hiring follow-up reflects actual staff and gaps, independent of forecast");

                    // Same day-15 save with the player's Hire and Transfer actions.
                    // Avoid pulling staff from services or the addresses being measured.
                    Begin(false,recruiting);SetSpeed(0);Close();outcome=journal[0];
                    var people=new List<Citizen>();
                    for(int k=0;k<Catalog.JobCapacity(tiles[place]);k++){
                        sim.Candidates(place,false,people);
                        if(people.Count==0){
                            sim.Candidates(place,true,people);
                            people.RemoveAll(c=>!Catalog.Business(tiles[c.Work].kind)||Array.IndexOf(outcome.lots,c.Work)>=0);
                        }
                        if(people.Count==0||!sim.Recruit(place,people[0].Id,people[0].Work))break;
                    }
                    Debug.Log($"Survey recruited day {wallet.Day} fire staff {tiles[place].jobs} of {Catalog.JobCapacity(tiles[place])}");
                    for(int j=0;j<15;j++)AdvanceCityDay();
                    Debug.Log($"Survey staffed day {wallet.Day} fire staff {tiles[place].jobs}, missing fire {Shortfall(tiles[id],Kind.Fire)}");
                    Check(MatchesReview()&&tiles[place].jobs>0,"staffed follow-up matches roster and actual coverage");
                    Check(SameSite(streetReadings[Watched(id)])&&Shortfall(tiles[id],Kind.Fire)<untreated,"same address improves against untouched city");
                    int total=0;
                    foreach(int lot in outcome.lots)
                        if(tiles[lot].kind!=Kind.Empty)total+=Shortfall(tiles[lot],Kind.Fire);
                    Debug.Log($"Survey day {wallet.Day} fire {before} to {outcome.current} missing on {outcome.remaining} addresses, removed {outcome.removed}, live {total}");
                    Check(tiles[place].build==0&&outcome.initial==before&&outcome.current<before&&
                        (outcome.closed?outcome.current==0:outcome.current==total),"completed station changes coverage over 30 days");
                    Open(Panel.Goals);reportTab=1;showJournal=true;
                    yield return photo("SurveyHistory");Close();
                    watchMetric=3;OpenWatch(id);Look(id,184);yield return photo("StreetMonth");
                    Check(StreetDelta(streetReadings[Watched(id)])==StreetGaps(tiles[id])-streetReadings[Watched(id)].gaps,"service gap change matches saved and live counts");
                    Check(streetReadings.Count==trackedCount&&wallet.Day-streetReadings[0].day>=30,"same addresses after a month");
                    DismissLayers();Close();
                }

            }
            // Dedicated, unoccupied bend beyond the starter neighborhoods.
            PickTool(CurveTool);wallet.Money=500000;
            foreach(int id in new[]{Index(99,58),Index(107,62),Index(116,58)}){hover=id;ClickCurve();}
            PickTool(2);rowLots=followRoad=true;paintLots=false;preferredSize[2]=Vector2Int.one;
            lotSettings[2]=LotRules.Preset(2);design[2]=2;
            anchor=Index(104,61);hover=Index(112,61);Preview();
            var sites=frontParcels.ToArray();
            Debug.Log($"Survey bend quote {sites.Length} sites {problem} {frontageStop}");
            if(sites.Length>0&&problem==null){
                Commit();PickTool(0);Close();int curvedBays=0,matched=0;
                var sequences=new HashSet<string>();
                string previousFront=null;
                int accents=0,planters=0,repeats=0;
                foreach(var site in sites){
                    int id=site.address;
                    var t=tiles[id];t.level=3;t.build=0;
                    t.rules.SetHeight(ref t.wings,t.level);
                    tiles[id]=t;
                    var mesh=new Geo{survey=new FrontageAudit(),origin=site.fit.Center,yaw=site.fit.yaw};
                    Architecture.Draw(mesh,t,StyleSeed(id%N,id/N),tiles);
                    var distant=new Geo{survey=new FrontageAudit(),origin=site.fit.Center,yaw=site.fit.yaw,low=true};
                    Architecture.Draw(distant,t,StyleSeed(id%N,id/N),tiles);
                    if(mesh.survey.bays>0&&distant.survey.bays==mesh.survey.bays&&distant.buildingKit==mesh.buildingKit)matched++;
                    var sequence=string.Join(",",mesh.survey.sequence);
                    sequences.Add(sequence);
                    if(sequence==previousFront)repeats++;
                    previousFront=sequence;
                    accents+=mesh.survey.installed.GetValueOrDefault("Facade");
                    planters+=mesh.survey.installed.GetValueOrDefault("Planter");
                    Check(sequence==string.Join(",",distant.survey.sequence),"same near and far sequence "+id+" "+sequence);
                    var shell=site.Envelope(t);
                    string spans="";
                    if(shell!=null)foreach(var edge in shell.walls)if(edge.front)spans+=$" {(edge.b-edge.a).magnitude:F2}";
                    Debug.Log($"Survey bend fit eligible {Lot.AzureHome(t)} spans {spans}");
                    Debug.Log($"Survey bend {id} yaw {site.fit.yaw} height {t.wings.Tallest} bays {mesh.survey.bays}");
                    if(Abs(site.fit.yaw%90)>.1f)curvedBays+=mesh.survey.bays;
                }
                Check(sequences.Count>=3&&repeats==0,$"bend compositions {sequences.Count} adjacent repeats {repeats}");
                Check(accents>0&&planters>0,$"bend details {accents} facade and {planters} planters");
                sim.Refresh();view.Changed();hideUI=true;clock=12;
                int sample=sites[sites.Length/2].address;
                var pristine=tiles[sample];int funds=wallet.Money,entryRoad=sim.Frontage(sample);
                Look(sample,96,29,-19);
                OpenStyles();int pier=catalog.FindIndex(p=>p.id=="pier");
                if(pier>0){
                    oneStyleBlock=true;PreviewStyle(pier);
                    var paidStyle=pristine;paidStyle.style=new BuildingStyle{wall=4};
                    Check(view.Dressed(paidStyle,sample).style.wall==4,"purchased finish keeps priority on bend");
                    for(int pass=0;pass<3;pass++){
                        if(pass==1)FinishStyle(true);
                        if(pass==2){OpenStyles();PreviewStyle(0);FinishStyle(true);}
                        var copy=view.Dressed(tiles[sample],sample);
                        Debug.Log($"Survey bend style {pass} key {copy.style.Key} pack {copy.style.fromPack} district {copy.district.style} eligible {LocalStyle.Eligible(tiles[sample],tiles)}");
                        var probe=new Geo{survey=new FrontageAudit()};
                        Architecture.Draw(probe,copy,StyleSeed(sample%N,sample/N),tiles);
                        Check((copy.style.fromPack!=0)==(pass!=2)&&probe.survey.bays>0&&
                            sequences.Contains(string.Join(",",probe.survey.sequence))&&wallet.Money==funds&&entryRoad==sim.Frontage(sample)&&
                            tiles[sample].wings.Same(pristine.wings)&&tiles[sample].style.Key==pristine.style.Key,"same bend preview / applied / original "+pass);
                        view.Rebuild(true);yield return photo("StreetFinish"+pass);
                    }
                }else Check(false,"pier style installed");
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-azureViews")>=0){
                    // This isolated QA neighborhood has its own mains, employers and residents.
                    // Require the simulation roster, connected power and the fitted mesh together.
                    int high=Index(93,59);
                    for(int u=87;u<=98;u++){
                        tiles[Index(u,58)]=new Tile{kind=Kind.Road,level=1};
                        tiles[Index(u,59)]=new Tile{kind=Kind.Offices,design=2,level=4+u%2};
                    }
                    tiles[Index(97,57)]=new Tile{kind=Kind.Power,level=1};
                    tiles[Index(96,57)]=new Tile{kind=Kind.Water,level=1};
                    foreach(var houseSite in sites)tiles[houseSite.address].people=Min(14,Catalog.Capacity(tiles[houseSite.address]));
                    sim.Refresh();view.Changed(true);
                    Look(sample,110);yield return null;
                    int leased=sample;
                    Check(sim.TryResident(leased,0,out var tenant)&&tenant.Home==leased&&tiles[leased].power&&
                        tiles[leased].water&&tiles[leased].people>0&&tiles[high].kind==Kind.Offices,"occupied fitted apartment and office district");
                    hideUI=true;
                    foreach(int target in new[]{leased,high}){
                        if(target<0)continue;
                        var parcel=tiles[target];
                        string label=target==high?"Tower":"Lease";
                        Debug.Log($"Survey view {label} lot {target} residents {parcel.people} height {view.heights[target]} power {parcel.power} angle {parcel.parcel.yaw}");
                        if(target!=high){
                            var vacant=parcel;vacant.people=0;
                            Check(HarborView.WindowLight(parcel,sim.Report(target)).a>1&&HarborView.WindowLight(vacant,default).a%32==1,"lit occupancy and vacant control");
                        }
                        for(int side=0;side<2;side++)foreach(int metres in new[]{33,125,376}){
                            Look(target,metres,metres==33?14:metres==125?27:39,(target==leased?parcel.parcel.yaw:view.LotFacing(target,parcel))-19+side*180);
                            if(target!=high&&ParcelBook.For(tiles).sites.TryGetValue(target,out var plotAt))
                                focus=goal=plotAt.Portal+Vector3.up*6;
                            else focus=goal=Pos(target%N,target/N)+Vector3.up*Max(6,view.heights[target]*.42f);
                            PlaceCamera();view.Rebuild(true);
                            foreach(int mode in new[]{0,3,1}){
                                skyMode=mode;clock=mode==0?12:mode==3?17.5f:22;
                                yield return photo("Azure9"+label+side+"x"+metres+(mode==0?"Day":mode==3?"Rain":"Night"));
                            }
                        }
                    }
                    skyMode=0;clock=10.5f;hideUI=false;
                }
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-azureViews")>=0){
                    string replay=System.IO.Path.Combine(Application.temporaryCachePath,"Bend-"+Guid.NewGuid().ToString("N")+".tide");
                    try{
                        WriteSave(replay,SnapshotNow());
                        var roundTrip=ReadSave(replay);Begin(false,roundTrip);SetSpeed(0);Close();
                        var rebuilt=new HashSet<string>();
                        foreach(var site in sites){
                            int address=site.address;
                            var measured=new Geo{survey=new FrontageAudit()};
                            Architecture.Draw(measured,view.Dressed(tiles[address],address),StyleSeed(address%N,address/N),tiles);
                            rebuilt.Add(string.Join(",",measured.survey.sequence));
                        }
                        Check(rebuilt.SetEquals(sequences)&&sim.Frontage(sample)==entryRoad,"bend composition and access survive save and reload");
                    }finally{if(System.IO.File.Exists(replay))System.IO.File.Delete(replay);}
                }
                hideUI=true;clock=12;skyMode=0;
                Look(Index(107,61),115,29,-19);
                yield return photo("StreetBend");
                Look(Index(107,60),52,14,24);yield return photo("StreetCurveClose");
                Check(curvedBays>0&&matched==sites.Length,"supplied modules along an actual bend with stable distance variants");
                skyMode=3;clock=17.5f;yield return photo("StreetBendRain");
                skyMode=1;clock=21;yield return photo("StreetBendNight");
                clock=12;
                // Hold the same body, wheels and pose across seven owners.
                var group=new GameObject("Paint study");
                try{
                    paintStudy=true;const int fleet=1;
                    var model=view.streetLibrary.Fleet(fleet);
                    var center=Pos(107,60);
                    for(int j=0;j<7;j++){
                        int owner=1;while(owner<1000&&ImportedFleet.Paint(owner,fleet)!=j)owner++;
                        var go=new GameObject("Paint "+j);go.transform.SetParent(group.transform);
                        go.transform.SetPositionAndRotation(center+new Vector3((j-3)*3.08f,.09f,0),Quaternion.Euler(0,157,0));
                        go.AddComponent<MeshFilter>().sharedMesh=model.near;
                        var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=model.material;
                        var props=new MaterialPropertyBlock();
                        props.SetVector("_ActorMotion",new Vector4(1,0,2*ImportedFleet.Paint(owner,fleet),-1));
                        renderer.SetPropertyBlock(props);
                    }
                    focus=goal=center+Vector3.up*.82f;tilt=goalTilt=56;angle=goalAngle=0;
                    distance=goalDistance=21;PlaceCamera();yield return photo("StreetPaint");
                }finally{paintStudy=false;Destroy(group);}
            }else Check(false,"curved apartment fixture");
            if(Array.IndexOf(Environment.GetCommandLineArgs(),"-otherStreets")>=0){
                foreach(int range in new[]{33,125,376}){
                    Look(home,range);yield return null;AuditFrontages("SurveyAzure"+range);
                }
                var land=new Landscape{version=1,layout=3,seed=3278,water=25,forest=25,ridges=10};
                var map=new GeneratedMap(land);
                for(int j=-4;j<=4;j++){
                    map.tiles[map.center+j]=new Tile{kind=Kind.Homes,level=2,people=18,design=2};
                    map.tiles[map.center+j-N]=new Tile{kind=Kind.Road};
                }
                Begin(false,new Snapshot{generated=map,landscape=land,tiles=map.tiles,city="Plain test",
                    focus=Pos(map.center%N,map.center/N),distance=300,angle=-15,tilt=55,clock=10.5f,localTime=7.92f});
                SetSpeed(0);
                Check(Bay.AzureStreets&&streetReadings.Count==0&&Lot.AzureHome(new Tile{kind=Kind.Homes}),
                    "generated map shares street tools and fits eligible apartments");
                foreach(int range in new[]{33,125,376}){
                    Look(map.center,range);yield return null;AuditFrontages("SurveyPlain"+range);
                    Check(nearBays==0&&farBays==0,"generated city protected at "+range+" m");
                }
                Begin(true,null,false,1);SetSpeed(0);
                Check(Bay.AzureStreets&&streetReadings.Count==0&&!Lot.AzureHome(new Tile{kind=Kind.Homes}),"Paris original intact");
                foreach(int range in new[]{33,125,376}){
                    Look(WorldCities.Landmark(1),range);
                    yield return null;
                    AuditFrontages("SurveyParis"+range);
                    Check(nearBays==0&&farBays==0,"Paris protected near and far at "+range+" m");
                }
                Begin(true,null,false,5);SetSpeed(0);
                yield return SurveyMapped("Mapped");
                Check(Bay.AzureStreets&&nearBays==0&&farBays==0,"mapped Paris preserved");
            }
            Debug.Log("Survey finished");
        }
    }
}
