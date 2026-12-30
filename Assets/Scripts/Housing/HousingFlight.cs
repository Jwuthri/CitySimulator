using System;
using System.Collections;
using UnityEngine;

namespace Haven
{
    // Plays the housing market through the real HUD in several cities. Run it
    // with ./Tools/mac.sh housing. Every simulated day also proves the money.
    public sealed partial class Mayor
    {
        IEnumerator HousingFlight(Func<string,IEnumerator> photo){
            void Check(bool ok,string what){if(!ok)Debug.LogError("Housing failed "+what);}
            HousingBook.Proof=true;
            IEnumerator Live(int days){
                double quiet=0,worst=0,market=0;int weeks=0,calm=0;
                for(int d=0;d<days;d++){
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    try{sim.Step();}
                    catch(Exception e){Debug.LogException(e);Application.Quit(1);yield break;}
                    double ms=watch.Elapsed.TotalMilliseconds;worst=Math.Max(worst,ms);
                    if(wallet.Day%7==0){market+=ms;weeks++;}else{quiet+=ms;calm++;}
                    if(d%5==4)yield return null;
                }
                view.Changed();RefreshMap();
                Debug.Log($"Housing {city} day {wallet.Day}: {sim.Homes.Households:N0} households, {wallet.ParisListings?.Length??0} listings, "+
                    $"{wallet.ParisPurchases} purchases, {wallet.ParisHouseholdMoves} moves, {sim.Book.deeds.Count} deeds, {sim.Book.projects.Count} projects, "+
                    $"{wallet.HousingRenovated} renovated, {wallet.HousingEvictions} evictions, rate {sim.Book.FixedRate}, ordinary day {quiet/Math.Max(1,calm):F1} ms, "+
                    $"market day {market/Math.Max(1,weeks):F1} ms, slowest {worst:F1} ms with the audit on");
            }
            IEnumerator Page(int page,string name){
                yield return Press(W-373+22+152,100+74-60+17);
                Check(marketMenu,"page menu before "+name);
                yield return Press(W-373+22+150,100+74+page*PageRow+23);
                Check(MarketPage==page&&!marketMenu,"open "+name);
                yield return null;yield return null;
            }
            IEnumerator Tour(string prefix,bool full){
                Close();SetSpeed(0);noticeEnd=0;
                Open(Panel.Housing);ShowMarket(0);
                yield return photo(prefix+"Market");
                yield return Press(W-373+22+152,131);yield return photo(prefix+"Menu");yield return Press(W-373+22+152,131);
                findRent=false;advertVersion=-1;
                yield return Page(SearchPage,"search");
                // Port Azure can be full, with nothing for sale.
                bool open=!full||adverts.Exists(a=>a.sale);
                Check(homesFound.Count>0||!open,"homes for sale in "+city);
                int all=homesFound.Count;
                yield return photo(prefix+"Search");
                yield return Press(W-351+52,174+91);yield return Press(W-351+52,174+91);
                Check(homeType==2&&homesFound.Count<=all,"apartment filter");
                homeType=0;FilterHomes();
                if(open&&all>0){
                    string wanted=OwnerName(homesFound[0].owner).Split(' ')[0];
                    yield return Press(W-351+150,174+17);yield return null;
                    foreach(char letter in wanted){
                        testDirectoryKey=new Event{type=EventType.KeyDown,character=letter};
                        for(int n=0;n<5&&testDirectoryKey!=null;n++)yield return null;
                    }
                    Check(homeQuery==wanted&&homesFound.Count>0&&(homesFound.Count<all||all==1),"typing a search, got \""+homeQuery+"\" with "+homesFound.Count+" of "+all);
                    yield return photo(prefix+"Typed");
                    homeQuery="";GUIUtility.keyboardControl=GUIUtility.hotControl=0;marketFocus=false;FilterHomes();
                }
                yield return Press(W-351+232,174+57);
                Check(findRent&&(homesFound.Count>0||full),"homes to rent in "+city);
                yield return photo(prefix+"Rentals");
                if(homesFound.Count>0){
                    yield return Press(W-351+100,174+190);
                    Check(marketPage==FlatPage,"open a home record");
                    noticeEnd=0;yield return photo(prefix+"Vacant");
                }
                // A flat with a tenant and a private or company owner.
                long let=0,owned=0;
                for(int i=0;i<sim.Homes.Households&&(let==0||owned==0);i++){
                    var h=sim.Homes.At(i);
                    if(h.Unit==0)continue;
                    long flat=Flat.Key(sim.Homes.AddressOf(i),h.Unit-1);
                    if(!h.Owner&&!h.Homeless&&let==0&&sim.Homes.QuoteAt(sim.Homes.AddressOf(i)).Units>3)let=flat;
                    if(h.Owner&&h.Debt>0&&owned==0&&sim.Book.LastDeed(flat)>=0)owned=flat;
                }
                if(let!=0){OpenFlat(let);LocateHome(Flat.Address(let));for(int n=0;n<40;n++)yield return null;yield return photo(prefix+"Tenant");}
                if(owned!=0){OpenFlat(owned);yield return photo(prefix+"Owner");}
                Drill(BuildingPage,let,0);yield return photo(prefix+"Building");
                OpenOwner(sim.Book.PrivateLandlords().largest);yield return null;yield return null;yield return photo(prefix+"Landlord");
                OpenOwner(HousingBook.Lenders);yield return null;yield return null;yield return photo(prefix+"Bank");
                yield return Press(W-351+155,131);
                Check(marketPage!=OwnerPage||marketOwner!=HousingBook.Lenders,"back button");
                ShowMarket(0);
                yield return Page(SalesPage,"sales");yield return photo(prefix+"Sales");
                showListings=false;yield return photo(prefix+"Closed");showListings=true;
                yield return Page(TrendsPage,"trends");
                for(trendTab=0;trendTab<4;trendTab++)yield return photo(prefix+"Trend"+trendTab);
                trendTab=0;
                yield return Page(BanksPage,"banks");yield return photo(prefix+"Banks");
                yield return Page(OwnersPage,"owners");yield return photo(prefix+"Owners");
                yield return Page(BuildersPage,"builders");yield return photo(prefix+"Builders");
                yield return Page(PolicyPage,"policy");
                if(full){
                    yield return Press(W-351+291,174+70+14);
                    yield return Press(W-351+291,174+70+30*7+14);
                    yield return Press(W-351+291,174+70+30*8+14);
                    yield return Press(W-351+291,174+70+30*11+14);
                    var set=sim.Book.Policy;
                    Check(set.propertyTax==1&&set.firstBuyerAid==5&&set.renovationGrant==10&&set.publicHomes==5,"policy buttons");
                }
                yield return photo(prefix+"Policy");
                yield return Page(MapsPage,"maps");
                goal=focus=new Vector3(goal.x,0,goal.z);goalDistance=distance=620;goalTilt=tilt=58;PlaceCamera();
                for(int m=4;m<=8;m++){housingLayer=m;RefreshMap();yield return photo(prefix+"Map"+m);}
                EndHousingLayer();Close();
            }
            // Follow one buyer to a viewing through the ordinary day planner.
            IEnumerator Viewing(){
                int guest=0;
                for(int d=0;d<14&&guest==0;d++){
                    sim.Step();
                    for(int i=0;guest==0&&sim.TryScheduled(i,out var c,out _);i++)if(c.Viewing&&c.LeisureTrip.Valid&&!c.Duty.Valid)guest=c.Id;
                }
                Check(guest!=0,"a buyer on the way to a viewing");
                if(sim.TryCitizen(guest,out var buyer)){
                    var trip=buyer.LeisureTrip;
                    view.Changed();localTime=clock=(trip.Depart+trip.Walk*.5f)/60f;
                    Check(buyer.Activity(localTime)=="Walking to a home viewing","viewing activity");
                    OpenConnection(guest,false);
                    goal=focus=sim.Homes.Door(-1L-buyer.Home);goalDistance=distance=150;PlaceCamera();
                    for(int n=0;n<30;n++)yield return null;
                    yield return photo("HousingViewing");
                    localTime=clock=11.2f;Close();
                }
            }
            // Three plans for open land, answered with real clicks.
            IEnumerator Permits(){
                var plots=new System.Collections.Generic.List<int>();
                var plan=new Tile{kind=Kind.Homes,design=2,income=2,level=1};
                plan.build=Catalog.Duration(plan)+1;
                for(int i=0;i<tiles.Length&&plots.Count<3;i++)
                    if(tiles[i].kind==Kind.Empty&&tiles[i].land==Land.Plain&&tiles[i].lotParent==0&&!tiles[i].submergedRoad&&
                        sim.SurveyPermit(plan,Footprint.At(i,plan),out _,out _)!=Permit.Road)plots.Add(i);
                Check(plots.Count==3,"open land for new homes");
                foreach(int lot in plots){plan.land=tiles[lot].land;tiles[lot]=plan;}
                sim.Refresh();view.Changed();yield return Live(1);
                foreach(int lot in plots)Check(sim.Book.PlanAt(-1L-lot)>=0,"plans filed for lot "+lot);
                Check(WaitingPlans()>=3,"plans waiting");
                long Address(int k)=>-1L-plots[k];
                Open(Panel.Housing);ShowMarket(0);
                yield return Press(W-373+22+152,131);noticeEnd=0;yield return photo("HousingPermitMenu");yield return Press(W-373+22+152,131);
                yield return Page(PlansPage,"permits");noticeEnd=0;yield return photo("HousingPermits");
                yield return Press(W-351+100,174+70+68+30+20);
                Check(marketPage==PlanPage,"open the first plan");
                // Demand terms, approve them, and read the plan back.
                long first=marketFlat;
                for(int n=0;n<30;n++)yield return null;
                yield return Press(W-351+291,174+30+30+70+96+8+25+33+14);
                Check(planLevy==HousingBook.LevyStep,"ask for a payment");
                noticeEnd=0;yield return photo("HousingPlan");
                float buttons=174+30+30+70+96+8+25+66+24+32+30+19;
                yield return Press(W-351+74,buttons);
                var asked=sim.Book.projects[sim.Book.PlanAt(first)];
                Check(asked.plan==PlanState.Approved&&asked.levy==HousingBook.LevyStep,"approve with terms");
                yield return photo("HousingPlanApproved");
                long second=0;for(int k=0;k<3;k++)if(Address(k)!=first)second=Address(k);
                MarketBack();OpenPlan(second);yield return null;
                yield return Press(W-351+231,buttons);
                Check(sim.Book.projects[sim.Book.PlanAt(second)].plan==PlanState.Refused,"refuse a plan");
                long fees=wallet.housingFlows.permits;
                yield return photo("HousingPlanRefused");
                yield return Live(1);
                int cleared=(int)(-1-second),started=(int)(-1-first);
                Check(tiles[cleared].level==0&&sim.WaitingOn(cleared,out _)!=Permit.Ready,"the refused plot is open land");
                Check(sim.Book.PlanAt(first)<0&&tiles[started].build>0&&tiles[started].build<=Catalog.Duration(tiles[started]),"work starts after approval");
                Check(wallet.housingFlows.permits>fees,"the builder pays the city");
                Check(Issue(Permit.Review,0,cleared).StartsWith("Plans rejected"),"the plot says why it is empty");
                Close();
            }
            cycle=false;clock=11.2f;localTime=11.2f;
            yield return Live(100);
            Check(wallet.HousingPoints?.Length>=3&&wallet.ParisPurchases>0,"a market after 100 days in "+city);
            yield return Tour("Housing",true);
            long tax=wallet.HousingRevenue,spent=wallet.HousingSpending;
            yield return Live(31);
            Check(wallet.HousingRevenue>tax&&wallet.HousingSpending>spent,"policy money reaches the budget");
            Debug.Log("Housing scaffolds on "+HarborView.HomeWorks.Count+" buildings");
            // Repairs are rare in a young city, so stage one for the picture.
            int repaired=-1;
            for(int i=0;i<sim.BuildingCount&&repaired<0;i++){
                int lot=sim.BuildingId(i);var t=sim.Tiles[lot];
                if(t.kind==Kind.Homes&&t.level>=2&&t.build==0&&t.parcel.Active&&!Viability.Protected(t)&&sim.Frontage(lot)>=0)repaired=lot;
            }
            Check(repaired>=0,"a building to repair");HarborView.HomeWorks.Add(repaired);view.Changed();
            focus=goal=Footprint.At(repaired,tiles[repaired]).Center+Vector3.up*5;
            tilt=goalTilt=20;angle=goalAngle=view.LotFacing(repaired,tiles[repaired])-22;distance=goalDistance=48;
            PlaceCamera();view.Rebuild(true);noticeEnd=0;hideUI=true;
            yield return photo("HousingScaffold");hideUI=false;
            yield return Permits();
            // A failed developer adds 45 days to a site. The save must still open.
            var site=tiles[repaired];tiles[repaired].build=61;
            var path=System.IO.Path.Combine(Application.temporaryCachePath,"housing-delay.tide");
            WriteSave(path,SnapshotNow());
            var delayed=ReadSave(path);System.IO.File.Delete(path);tiles[repaired]=site;
            Check(System.Array.Exists(delayed.tiles,t=>t.build==61),"a delayed site survives a save");
            foreach(int world in new[]{9,1,2,3,4,6,7,8,10,11}){
                Begin(true,null,false,world);SetSpeed(0);Close();
                if(sim.Homes.Households==0){Debug.Log("Housing "+city+" has no residents yet");continue;}
                yield return Live(31);
                Check(sim.Book.titles.Count>0&&wallet.HousingPoints?.Length>=1,"ownership in "+city);
                if(world==9)yield return Viewing();
                if(world==9)yield return Tour("HousingTokyo",false);
            }
            Debug.Log("Housing finished");
        }
    }
}
