using System.Collections;
using System.IO;
using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        Vector2? hudTestClick;
        IEnumerator Press(Rect r)=>Press(r.center.x,r.center.y);
        IEnumerator PressMenu(int menu,int option){
            yield return Press(BarKey(menu));
            yield return Press(MenuCell(menu,option));
        }
        IEnumerator Press(float x,float y){
            hudTestClick=new Vector2(x,y);
            for(int j=0;j<4&&hudTestClick.HasValue;j++)yield return null;
            yield return null;
        }
        IEnumerator Capture()
        {
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-rainGameQA")>=0){
                yield return RainGameFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-showcaseQA")>=0){
                yield return StreetShowcase();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-showerQA")>=0){
                yield return ShowerFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-turnoverQA")>=0){
                yield return TurnoverFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-neighbourhoodQA")>=0){
                yield return NeighbourhoodFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-cleaningQA")>=0){
                yield return CleaningFlight();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-havenStreetLoad")>=0){
                // Run the same measured orbit as Eastbank over the starter district.
                focus=goal=Grid.Pos(55,55);
                rate=0;localTime=7.92f;distance=300;tilt=48;angle=-24;PlaceCamera();
                for(int j=0;j<55;j++)yield return null;
                yield return MixedCommute();
                yield return StreetLoadFlight(localTime);yield break;
            }
            rate=1;
            string dir=Path.GetDirectoryName(Application.dataPath)+"/../";
            Debug.Log("QA writing to "+dir);
            IEnumerator Photo(string name){
                for(int j=0;j<5;j++)yield return null;
                AuditStart(name);
                yield return new WaitForEndOfFrame();
                auditPage=null;
                var img=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
                CaptureFrame(img);img.Apply();
                File.WriteAllBytes(dir+name+".png",img.EncodeToPNG());Destroy(img);
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-constructionQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return ConstructionFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-atelierQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return AtelierFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-studioQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return StudioFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-azure16QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Azure16/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return AzureMarketFlight(Photo,dir);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-azure15QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Azure15/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return AzureNeighbourhoodFlight(Photo,dir);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-azure14QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Azure14/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return AzureBendFlight(Photo,dir);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-azure13QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Azure13/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return AzureReviewFlight(Photo,dir);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-worksDeskQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Azure11-12/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return WorksDeskFlight(Photo);Application.Quit();yield break;
            }
            bool hoseQA=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-hoseQA")>=0;
            if(hoseQA||System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-serviceDeskQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,hoseQA?"../Response/":"../Azure10/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return ServiceDeskFlight(Photo,hoseQA);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-charterQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Charter/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return CharterFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-responseQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Response/"))+"/";
                Directory.CreateDirectory(dir);
                yield return ResponseFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gazetteQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Gazette/"))+"/";
                Directory.CreateDirectory(dir);
                rate=0;cycle=false;clock=12;localTime=10.15f;
                AdvanceCityDay();
                if(sim.TryScheduled(0,out var founder,out _))sim.TrackLine(founder);
                wallet.civic.Campaign(1,sim.Stats);
                var f=wallet.civic;
                if(f.fireDay!=wallet.Day||f.album==null)Debug.LogError("Gazette missing opening events");
                focus=goal=Grid.Pos(f.fireLot%Grid.N,f.fireLot/Grid.N)+Vector3.up*4;
                distance=goalDistance=68;tilt=goalTilt=39;angle=goalAngle=35;PlaceCamera();
                yield return Photo("Fire");
                utilitySection=true;Open(Panel.Metro);yield return Photo("Section");Close();
                if(!trench||trench.vertexCount==0)Debug.LogError("Gazette missing utility section");
                AdvanceCityDay();
                noticeEnd=0;view.Rebuild(true);yield return Photo("Damage");
                if(tiles[f.fireLot].condition.damage==0||wallet.civic.worst==0)Debug.LogError("Gazette fire damage absent");
                TourMarket();focus=goal;distance=goalDistance;tilt=goalTilt;angle=goalAngle;PlaceCamera();
                yield return Photo("Market");
                for(int i=0;i<6;i++){Gazette(i);yield return Photo("Page"+i);}
                var copy=JsonUtility.FromJson<CityState>(JsonUtility.ToJson(sim.CaptureState())).civic;
                if(copy.tracked!=f.tracked||copy.pledge!=2||copy.paper.Length==0||copy.album.Length==0)
                    Debug.LogError("Gazette persistence failed");
                Close();
                localTime=8.01f;
                if(FindAudience(true)){
                    focus=goal;distance=goalDistance;tilt=goalTilt;angle=goalAngle;PlaceCamera();
                    for(int frame=0;frame<20;frame++)yield return null;
                    yield return Photo("Performance");
                    int viewers=0;
                    for(int j=0;j<traffic.Street.Count;j++){
                        var actor=traffic.Street.Items[j];
                        if(actor.Activity==StreetActivity.Listening||actor.Activity==StreetActivity.Applauding)viewers++;
                    }
                    Debug.Log($"Gazette audience {viewers} on screen, {sim.Stats.Listeners} planned at {localTime}");
                    if(viewers==0)Debug.LogError("Gazette missing visible listener");
                    if(sim.ScheduledById(performanceGuest,out var guest,out _)){
                        Debug.Log($"Gazette visit {guest.Id} lot {guest.ShowLot} at {guest.Destination(localTime)} start {guest.ShowStart} end {guest.ListenEnd} activity {guest.Activity(localTime)}");
                        localTime=(guest.ListenEnd-.5f)/60;
                        yield return Photo("Applause");
                        bool responded=false;
                        for(int j=0;j<traffic.Street.Count;j++)
                            if(traffic.Street.Items[j].Id==guest.Id&&traffic.Street.Items[j].Activity==StreetActivity.Applauding)responded=true;
                        if(!responded)Debug.LogError("Gazette missing applause");
                        else Debug.Log($"Gazette applause from listener {guest.Id}");
                    }else Debug.LogError("Gazette missing guest");
                }else Debug.LogError("Gazette missing planned listener");
                noticeEnd=0;
                int address=f.fireLot;
                var quote=PriceWork(address,Intervention.Repair);
                InspectDamage(address);
                focus=goal;distance=goalDistance;tilt=goalTilt;angle=goalAngle;PlaceCamera();
                yield return Photo("Repair");
                Close();
                int cash=wallet.Money;
                if(!OrderWork(address,Intervention.Repair)||wallet.Money!=cash-quote.cost)Debug.LogError("Gazette repair order "+quote.error);
                else{
                    yield return Photo("Scaffold");
                    for(int i=0;i<quote.days;i++){
                        AdvanceCityDay();
                        if(i%5==0)yield return null;
                    }
                    if(tiles[address].condition.damage!=0||!tiles[address].condition.repaired)Debug.LogError("Gazette restoration failed");
                    Debug.Log($"Gazette repair cost {quote.cost} in {quote.days} days, capacity now {Catalog.Capacity(tiles[address])}");
                    noticeEnd=0;yield return Photo("Restored");
                }
                for(int j=wallet.Day;j<31;j++)AdvanceCityDay();
                if(wallet.economy.applied!=30)Debug.LogError("Gazette monthly quote not applied");
                Debug.Log($"Gazette day {wallet.Day} orders {wallet.economy.activeOrders}% and speculation {wallet.economy.activePremium}");
                Gazette(1);yield return Photo("WardPoll");
                Gazette(2);yield return Photo("Economy");
                Debug.Log("Gazette QA finished");
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-directoryQA")>=0){
                yield return DirectoryFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-submenuQA")>=0){
                yield return SubmenuFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-hudQA")>=0){
                rate=0;noticeEnd=0;
                yield return Photo("HudBar");
                yield return Press(MetricKey(1));
                yield return Photo("HudCity");
                float top=(H-CityMenuHeight)/2;
                yield return Press(W/2+92,top+108);
                if(!citySettings)Debug.LogError("HUD settings tab failed");
                yield return Photo("HudSettings");
                yield return Press(W/2+30,top+154);
                if(dayMinutes!=DayLengths[1])Debug.LogError("HUD day length failed");
                yield return Press(W/2-92,top+108);
                yield return Press(W/2,top+159);
                if(panel!=Panel.None)Debug.LogError("HUD resume failed");
                foreach(var page in new[]{Panel.People,Panel.Housing,Panel.Layers,Panel.Budget,Panel.Census,Panel.Goals,Panel.Buses,Panel.Metro,Panel.Projects,Panel.Overview}){
                    if(page==Panel.Projects)OpenProjects();
                    else if(page==Panel.Overview)ShowOverview();
                    else Open(page);
                    if(page==Panel.Metro)railExpanded=true;
                    yield return Photo("Hud"+page);
                    if(page==Panel.People){
                        yield return Press(W-145,466);
                        if(panel!=Panel.Person)Debug.LogError("HUD bus commuter row failed");
                        yield return Photo("HudResident");
                    }
                    Close();
                }
                foreach(int kind in new[]{1,2,5,8}){
                    PickTool(kind);yield return Photo("HudTool"+kind);
                }
                PickTool(0);
                highContrast=largerText=true;
                Open(Panel.City);citySettings=true;yield return Photo("HudContrast");
                Close();compactHud=false;Open(Panel.People);yield return Photo("HudClassic");
                Debug.Log("QA HUD finished");
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-block21QA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/"+Screen.width+"/";
                Directory.CreateDirectory(dir);
                var args21=System.Environment.GetCommandLineArgs();
                if(System.Array.IndexOf(args21,"-yearsOnly")<0&&System.Array.IndexOf(args21,"-schoolOnly")<0){
                    yield return BlockTrial(Photo,dir);Application.Quit();yield break;
                }
                yield return StreetTrial(Photo,dir,true);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase20QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Phase20/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return StreetTrial(Photo,dir,true);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase19QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Phase19/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return StreetTrial(Photo,dir);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase18QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Phase18/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return CornerFlight(Photo,true);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase17QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Phase17/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return CornerFlight(Photo);Application.Quit();yield break;
            }
            if(SixteenQA){
                dir=Path.GetFullPath(Path.Combine(dir,(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-openingReplay")>=0?"../Phase18/Replay/":System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-cornerReplay")>=0?"../Phase17/Replay/":"../Phase16/")+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return PhaseFourteenFlight(Photo,true);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase15QA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Phase15/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return PhaseFourteenFlight(Photo,true);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase14QA")>=0){
                yield return PhaseFourteenFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase13QA")>=0){
                yield return PhaseThirteenFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase12QA")>=0){
                yield return PhaseTwelveFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase11QA")>=0){
                yield return PhaseElevenFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase10QA")>=0){
                yield return PhaseTenFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase9QA")>=0){
                yield return PhaseNineFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase8QA")>=0){
                yield return PhaseEightFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-exploreQA")>=0){
                var suite=ExploreFlight(Photo);
                while(true){
                    try{if(!suite.MoveNext())break;}
                    catch(System.Exception e){Debug.LogException(e);break;}
                    yield return suite.Current;
                }
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-connectionsQA")>=0){
                var suite=ConnectionsFlight(Photo);
                while(true){
                    try{if(!suite.MoveNext())break;}
                    catch(System.Exception e){Debug.LogException(e);break;}
                    yield return suite.Current;
                }
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-decisionsQA")>=0){
                yield return PhaseTwoFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-annualQA")>=0){
                var suite=ReviewFlight(Photo);
                while(true){
                    try{if(!suite.MoveNext())break;}
                    catch(System.Exception e){Debug.LogException(e);break;}
                    yield return suite.Current;
                }
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-waterfrontQA")>=0){
                yield return WaterfrontFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-growthQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../Growth/"+Screen.width))+"/";
                Directory.CreateDirectory(dir);
                yield return GrowthFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-renewalQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return RenewalFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-pavementQA")>=0){
                dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return PavementFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-surveyQA")>=0){
                yield return StreetSurveyFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-worksQA")>=0){
                yield return WorksFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-gardenQA")>=0){
                yield return GardenFlight(Photo);Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-planningQA")>=0){
                yield return PlanningFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-talkQA")>=0){
                yield return TalkFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-housingQA")>=0){
                yield return HousingFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-businessQA")>=0){
                yield return BusinessFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-neighborhoodsQA")>=0){
                yield return NeighborhoodFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-developerQA")>=0){
                yield return DeveloperFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-historyQA")>=0){
                dir=Path.GetFullPath(Path.Combine(dir,"../history"))+"/";Directory.CreateDirectory(dir);
                yield return HistoryFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-metropolisQA")>=0){
                yield return MetropolisFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-phase2QA")>=0){
                yield return CityLifeFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-metroQA")>=0){
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-azure13Metro")>=0){
                    dir=Path.GetFullPath(Path.Combine(dir,"../Azure13/metro"))+"/";Directory.CreateDirectory(dir);
                }
                if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-winterRouteQA")>=0)
                    dir=Path.GetDirectoryName(Application.consoleLogPath)+"/";
                yield return MetroFlight(Photo);
                Application.Quit();yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-streetModels")>=0){
                yield return StreetModelFlight(dir);yield break;
            }
            if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-venuesOnly")>=0){
                yield return VenueFlight(Photo);
                Debug.Log("QA venues finished");
                Application.Quit();yield break;
            }
            yield return Photo("Arrival");
            if(showSearch||SearchExpanded)Debug.LogError("Search should start hidden");
            yield return Press(MetricKey(1));
            yield return Press(W/2+92,(H-CityMenuHeight)*.5f+108);
            yield return Press(W/2-90,(H-CityMenuHeight)*.5f+368);
            if(!showSearch)Debug.LogError("Show search setting failed");
            Close();
            yield return Press(SearchBar.center.x,SearchBar.center.y);
            if(!typing||!SearchExpanded)Debug.LogError("Search shortcut failed");
            yield return Press(AssistantTab.center.x,AssistantTab.center.y);
            if(!assistantOpen)Debug.LogError("Search assistant tab failed");
            yield return Photo("Search");
            ResetSearch();
            yield return Press(MetricKey(1));
            yield return Press(W/2+92,(H-CityMenuHeight)*.5f+108);
            yield return Press(W/2-90,(H-CityMenuHeight)*.5f+368);
            if(showSearch||SearchExpanded)Debug.LogError("Hide search setting failed");
            Close();
            // Exercise the live clock and its menu without changing user preferences.
            float startHour=localTime;
            int startDay=wallet.Day;
            yield return Press(RateKey(0));
            bool timeOk=rate==0 && dayMinutes==24;
            localTime=8.5f;TickClock(.1f);
            timeOk &= localTime==8.5f;
            yield return Press(MetricKey(1));
            timeOk &= panel==Panel.City;
            yield return Photo("CityMenu");
            yield return Press(W/2+92,(H-CityMenuHeight)*.5f+108);
            yield return Photo("DayLength");
            for(int i=0;i<DayLengths.Length;i++){
                yield return Press(W/2-186.5f+155+63*i,(H-CityMenuHeight)*.5f+154);
                timeOk &= dayMinutes==DayLengths[i] && !fastDays;
                SetSpeed(1);TickClock(.1f);
                timeOk &= localTime==8.5f;
                SetSpeed(0);
            }
            Close();
            foreach(int minutes in DayLengths){
                SetDayLength(minutes);
                for(int speed=1;speed<=3;speed++){
                    SetSpeed(speed);
                    localTime=8.5f;
                    for(int frame=0;frame<900;frame++)TickClock(1f/90);
                    timeOk &= Mathf.Abs((localTime-8.5f)*60-240f*Rates[speed]/minutes)<.001f;
                }
            }
            SetDayLength(24);SetSpeed(1);localTime=8.5f;
            for(int frame=0;frame<600;frame++)TickClock(1f/60);
            timeOk &= ClockText((int)(localTime*60))=="08:40" && wallet.Day==startDay;
            SetSpeed(0);yield return Press(FastKey);
            timeOk &= fastDays;
            SetSpeed(1);localTime=0;
            for(int frame=0;frame<5;frame++)TickClock(.1f);
            timeOk &= Mathf.Abs(localTime-12)<.0001f;
            SetSpeed(0);yield return Press(FastKey);
            timeOk &= !fastDays;
            localTime=startHour;SetSpeed(1);
            if(!timeOk)Debug.LogError("QA city clock failed");
            else Debug.Log("QA clock passed: 08:30 to 08:40 in 10s, pause, menu freeze, four day lengths, 1x/3x/8x and fast days");
            quick=true;yield return Photo("Fast"); quick=false;rate=1;
            float before=Time.realtimeSinceStartup;
            for(int i=0;i<90;i++)yield return null;
            Debug.Log("QA average fps "+90/(Time.realtimeSinceStartup-before)+" at "+Screen.width+" by "+Screen.height);
            float[] times=new float[450];
            rate=3;
            before=Time.realtimeSinceStartup;
            for(int j=0;j<times.Length;j++){
                angle+=.8f;distance=357+167*Mathf.Sin(j*.022f);PlaceCamera();
                yield return null;times[j]=Time.unscaledDeltaTime;
            }
            System.Array.Sort(times);
            Debug.Log("QA flyover (8x sim) fps "+times.Length/(Time.realtimeSinceStartup-before)+", p99 frame ms "+times[445]*1000);
            rate=0;
            localTime=7.92f;noticeEnd=0;angle=-24;tilt=27;distance=142;focus=Grid.Pos(55,53)+Vector3.up*7;PlaceCamera();
            yield return Photo("Center");
            focus=Grid.Pos(54,55)+Vector3.up*2;
            angle=-9;tilt=51;distance=27;PlaceCamera();view.Rebuild(true);
            yield return Photo("Garden");
            angle=0;tilt=15;distance=12;PlaceCamera();
            yield return Photo("GardenWalk");
            focus=Grid.Pos(55,53)+Vector3.up*7;angle=-24;tilt=27;distance=142;PlaceCamera();
            // Use the same world-space picking and popup actions as Inspect.
            void SyncStreet(){
                angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
            }
            var models=new Geo();
            int humanVerts=0,carVerts=0;
            for(int style=0;style<8;style++){
                models.Clear();StreetVehicles.Build(models,style);
                if(models.Count<300||models.Count>6000)Debug.LogError("Vehicle geometry failed "+style+" "+models.Count);
                carVerts=Mathf.Max(carVerts,models.Count);
                for(int g=0;g<=StreetPeople.Standing;g++){
                    models.Clear();StreetPeople.Build(models,style,g);
                    if(models.Count<200||models.Count>3600)Debug.LogError("Walker geometry failed "+style+" "+models.Count);
                    humanVerts=Mathf.Max(humanVerts,models.Count);
                }
            }
            Debug.Log($"QA mesh peaks {humanVerts} human and {carVerts} car vertices");
            foreach(var kind in new[]{StreetKind.Walker,StreetKind.Driver,StreetKind.Bus}){
                Close();
                angle=-24;tilt=38;distance=252;focus=Grid.Pos(55,55);PlaceCamera();
                for(int wait=0;wait<4;wait++)yield return null;
                if(!StreetTour(kind)){Debug.LogError("Street tour failed "+kind);continue;}
                SyncStreet();yield return null;yield return null;
                var chosen=subject;
                var pixel=cam.WorldToScreenPoint(chosen.Center);
                PickStreet(pixel);
                if(pressed.Kind!=kind||pressed.Key!=chosen.Key)Debug.LogError($"Street pick failed {kind} {chosen.Key} vs {pressed.Kind} {pressed.Key}, lot {pressedLot}, position {chosen.Position}");
                else{
                    ReleaseStreet();
                    if(panel!=Panel.Street||personId!=chosen.Id)Debug.LogError("Street selection failed");
                    if(kind!=StreetKind.Bus&&(!sim.TryCitizen(personId,out var who)||!sim.TryResident(subject.Home,subject.Slot,out var living)||who.Id!=living.Id||living.Happiness!=who.Happiness))Debug.LogError("Street identity failed");
                    Debug.Log($"QA clicked {kind} {chosen.Key} on lot {chosen.Tile}, person {chosen.Id} style {chosen.Style}, model {chosen.Model}");
                }
                if(kind!=StreetKind.Bus){
                    yield return Press(W-204,562);
                    if(!following)Debug.LogError("Follow button failed");
                }else FollowStreet();
                yield return Photo(kind==StreetKind.Bus?"Coach":kind==StreetKind.Walker?"Sidewalk":"Driver");
                if(kind==StreetKind.Walker){
                    // The right side opens Happiness in both layouts, including
                    // when Watch boarding or Skip wait occupies the left side.
                    yield return Press(W-118,648);
                    if(!explainMood||!sim.TryCitizen(personId,out var profile)||profile.MoodScore!=profile.Happiness)Debug.LogError("Mood detail failed");
                    yield return Photo("Happiness");
                    yield return Press(W-280,600);
                    if(explainMood)Debug.LogError("Return to profile failed");
                    yield return Press(W-119,605);
                    if(panel!=Panel.Family||!sim.TryCitizen(personId,out var walker)||!sim.TryHousehold(walker,out _))
                        Debug.LogError("Street to household failed");
                }
                Close();following=false;
            }
            int villa=-1,shop=-1,apart=-1;
            for(int lot=0;lot<tiles.Length;lot++){
                if(tiles[lot].people<1||lot<Grid.N||tiles[lot-Grid.N].kind!=Kind.Road)continue;
                if(villa<0 && Architecture.HasDrivewayCar(tiles[lot],Grid.StyleSeed(lot%Grid.N,lot/Grid.N)))villa=lot;
                if(shop<0&&tiles[lot].kind==Kind.Shops&&tiles[lot].level<=2)shop=lot;
                if(tiles[lot].kind==Kind.Homes&&Catalog.Mixed(tiles[lot])&&tiles[lot].people>=7)apart=lot;
            }
            if(villa<0||shop<0||apart<0)Debug.LogError("Building sample failed");
            else{
                foreach(int lot in new[]{villa,shop,apart}){
                    angle=-16;tilt=lot==shop?27:35;distance=lot==apart?69:lot==villa?38:32;
                    focus=Grid.Pos(lot%Grid.N,lot/Grid.N)+Vector3.up*(lot==apart?9:3);
                    PlaceCamera();view.Rebuild(true);yield return null;
                    PickStreet(cam.WorldToScreenPoint(focus));
                    if(pressed.Kind!=StreetKind.None||pressedLot!=lot)Debug.LogError($"Building pick failed {lot} vs {pressedLot}");
                    else ReleaseStreet();
                    if(lot==apart){
                        // Exercise the action the player can actually see.
                        if(ShowingCards)yield return Photo("AddressRoster");
                        else yield return null;
                        yield return Press(ShowingCards?addressRosterKey:residentsKey);
                        if(panel!=Panel.Occupants||selected!=lot||occupants.Count!=tiles[lot].people){
                            Debug.LogError($"Building roster failed {panel}");
                            Application.Quit(1);yield break;
                        }
                        yield return Photo("Neighbors");
                        yield return Press(W-110,182);
                        if(!rosterJobs||occupants.Count!=tiles[lot].jobs)Debug.LogError("Shop staff roster failed");
                        ListOccupants(false);
                        if(panel!=Panel.Occupants||selected!=lot||occupants.Count==0){
                            Debug.LogError("Residents roster failed to reopen");
                            Application.Quit(1);yield break;
                        }
                        int chosenMember=occupants[0].Id;
                        yield return Press(W-237,270);
                        if(panel!=Panel.Person||personId!=chosenMember)Debug.LogError("Roster profile failed");
                        else Debug.Log("QA building residents, staff and profile passed");
                        yield return Photo("Neighbor");
                    }
                    if(lot==shop){
                        yield return Photo("Storefront");
                        if(ShowingCards){
                            yield return Press(addressRosterKey);
                            if(panel!=Panel.Occupants||selected!=lot||!rosterJobs||occupants.Count!=tiles[lot].people)
                                Debug.LogError("Street card staff roster failed");
                            else Debug.Log("QA street card staff roster passed");
                        }
                    }
                    Close();
                    if(lot==villa){
                        yield return Photo("Villa");
                        var at=Grid.Pos(lot%Grid.N,lot/Grid.N)+new Vector3(5.87f,.76f,-5.64f);
                        PickStreet(cam.WorldToScreenPoint(at));
                        if(pressed.Kind!=StreetKind.Parked)Debug.LogError("Driveway picking failed");
                        else {ReleaseStreet();yield return Photo("Parked");Close();}
                    }
                }
                Debug.Log("QA building and roster sequence finished");
            }

            yield return ExerciseInspector(Photo);
            yield return ExerciseRoutine(Photo);
            yield return RideFlight(Photo,false);
            yield return CheckRideButtons();
            FollowVessel();
            if(vessel<0)Debug.LogError("Harbor tour failed");
            angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;noticeEnd=0;PlaceCamera();
            yield return Photo("Waterfront");
            vessel=-1;Home();
            clock=17.25f;angle=-24;tilt=26;distance=188;focus=Grid.Pos(57,49)+Vector3.up*12;PlaceCamera();
            yield return Photo("Fair");
            clock=22;angle=34;tilt=37;distance=296;focus=Grid.Pos(54,55)+Vector3.up*8;PlaceCamera();
            yield return Photo("Moonlight");
            clock=10.5f;angle=-12;tilt=55;distance=658;focus=Grid.Pos(61,58);PlaceCamera();
            noticeEnd=0;
            Open(Panel.Budget);
            yield return Photo("Ledger");
            Close();
            Open(Panel.Goals);
            yield return Photo("Goals");Close();
            Open(Panel.Census);
            yield return Photo("Stats");Close();
            Open(Panel.New);mappedPicker=false;citySelection=7;yield return Photo("Cities");mappedPicker=true;citySelection=12;Close();
            PickTool(2);zoneAdvanced=true;rowLots=paintLots=followRoad=false;
            yield return null;
            yield return Press(ShelfX+175,ShelfY+75);
            yield return Press(ShelfX+412,ShelfY+202);
            if(design[2]!=2||tier[2]!=3)Debug.LogError("Design picker failed");
            yield return Photo("Housing");
            int moneyBefore=wallet.Money;
            yield return Press(ShelfX+292,ShelfY+24);
            yield return Press(W-198,514);
            Tile sample=Choice();sample.build=Catalog.Duration(sample)-modelDay;
            if(panel!=Panel.Study || Catalog.Stage(sample)!=2 || modelPlaying)
                Debug.LogError("Build preview stage failed");
            yield return Photo("Preview");
            yield return Press(W-198,514);
            yield return Press(W-67,426);
            if(modelTurns!=1||wallet.Money!=moneyBefore)Debug.LogError("Build preview rotation or cost failed");
            yield return Press(W-72,514);
            if(modelDay!=Catalog.Duration(sample))Debug.LogError("Build preview completion failed");
            yield return Photo("PreviewComplete");
            yield return Press(ShelfX+300,ShelfY+75);
            yield return Press(W-72,514);
            if(design[2]!=4||modelDay!=Catalog.Duration(Choice()))Debug.LogError("Mixed picker failed");
            yield return Photo("MixedPicker");
            for(int k=3;k<=9;k++){PickTool(k);yield return null;yield return null;}
            PickTool(0);
            Open(Panel.Buses);
            angle=-12;tilt=57;distance=142;focus=Grid.Pos(54,54)+Vector3.up*4;PlaceCamera();
            yield return Photo("Buses");
            busIndex=2;
            ChangeStop(Grid.Index(54,54));ChangeStop(Grid.Index(56,54));
            if(!buses.Lines[2].Active)Debug.LogError("New bus line failed");
            ChangeStop(-1);UndoEdit();
            if(!buses.Lines[2].Active)Debug.LogError("Bus undo failed");
            UndoEdit();UndoEdit();busIndex=0;
            noticeEnd=0;Open(Panel.People);yield return Photo("People");Browse(true);
            if(!sim.TryCitizen(personId,out var rider))Debug.LogError("Bus rider lookup failed");
            else {
                localTime=(rider.StartMinute-rider.Outbound*.72f)/60;
                focus=PersonPosition();angle=14;distance=260;tilt=50;PlaceCamera();
                yield return Photo("Resident");
            }
            int identity=personId;
            Close();
            distance=49;tilt=28;angle=-22;focus=Grid.Pos(54,58)+new Vector3(0,1.9f,-5.88f);PlaceCamera();
            var eye=cam.transform.position;
            int roof=Grid.Index(Mathf.RoundToInt(eye.x/16),Mathf.RoundToInt(eye.z/16));
            if(eye.y<view.heights[roof])Debug.LogError("Camera clearance failed");
            distance=37;tilt=27;angle=89;focus=Grid.Pos(47,58)+new Vector3(0,1.8f,-3.2f);PlaceCamera();
            yield return Photo("Station");
            yield return PressMenu(TransitMenu,1);
            if(panel!=Panel.Metro||sim.Stats.MetroRiders<1)Debug.LogError("Metro planner failed");
            angle=-20;tilt=61;distance=560;focus=Grid.Pos(56,58);PlaceCamera();
            yield return Photo("MetroStrip");
            yield return Press(W-310,123);
            if(!railExpanded)Debug.LogError("Metro expansion failed");
            yield return Photo("Metro");
            tilt=38;distance=121;focus=Grid.Pos(54,58)+Vector3.up*3;PlaceCamera();
            yield return Photo("Platforms");
            bool trainHit=false;
            int metroFunds=wallet.Money;
            for(int car=0;car<metro.RollingStock.Count;car++){
                var carPos=cam.WorldToScreenPoint(metro.RollingStock.Items[car].Center);
                if(carPos.z<0||carPos.x<0||carPos.x>Screen.width||carPos.y<0||carPos.y>Screen.height)continue;
                if(!metro.RollingStock.Pick(cam.ScreenPointToRay(carPos),out var picked,out _))continue;
                SelectTrain(picked.Line);trainHit=railIndex==picked.Line&&wallet.Money==metroFunds;break;
            }
            if(!trainHit)Debug.LogError("Train selection failed");
            railIndex=0;noticeEnd=0;
            int funds=wallet.Money;
            railIndex=4;
            ChangeRail(Grid.Index(54,54));ChangeRail(Grid.Index(54,66));
            if(!metro.Lines[4].Active||wallet.Money>=funds)Debug.LogError("New metro line failed");
            ChangeRail(-1);UndoEdit();
            if(!metro.Lines[4].Active)Debug.LogError("Metro line undo failed");
            UndoEdit();UndoEdit();railIndex=0;
            if(wallet.Money!=funds)Debug.LogError("Metro refund failed");
            FindRider(-1);
            if(panel!=Panel.Person||!sim.TryCitizen(personId,out var metroRider)||!UsesMode(metroRider,TravelMode.Metro))
                Debug.LogError("Metro rider lookup failed");
            else{
                localTime=(metroRider.StartMinute-metroRider.Outbound*.44f)/60;
                focus=PersonPosition();angle=7;distance=453;tilt=60;PlaceCamera();
                noticeEnd=0;
                yield return Photo("MetroRider");
            }
            Close();
            yield return PressMenu(MoreMenu,3);
            if(panel!=Panel.Housing||sim.Market.Households==0)Debug.LogError("Market button failed");
            bool aid=wallet.HousingAid;
            yield return Press(W-208,464);
            if(aid==wallet.HousingAid)Debug.LogError("Housing assistance button failed");
            yield return Press(W-209,517);
            if(housingLayer!=2)Debug.LogError("Rental overlay failed");
            yield return Photo("Market");
            yield return Press(W-208,464);
            int mixed=-1;
            for(int i=0;i<tiles.Length;i++)
                if(Catalog.Mixed(tiles[i])&&tiles[i].people>0&&tiles[i].jobs>0&&tiles[i-Grid.N].kind==Kind.Road){
                    mixed=i;if(i/Grid.N==55)break;
                }
            if(mixed<0)Debug.LogError("No occupied mixed building found");
            else{
                ShowProperty(mixed);
                focus=Grid.Pos(mixed%Grid.N,mixed/Grid.N)+Vector3.up*7;angle=-21;tilt=26;distance=73;PlaceCamera();
                yield return Photo("MixedUse");
                ShowPerson(mixed,0,true);
                if(!sim.TryCitizen(personId,out var employee)||employee.Work!=mixed)Debug.LogError("Mixed employee failed");
                yield return Photo("Shopkeeper");
                OpenAccount(mixed,0);
                yield return Photo("Family");
                yield return Press(W-277,634);
                if(!householdDetails)Debug.LogError("Members button failed");
                yield return Photo("Members");
                if(!sim.TryCitizen(personId,out var lead)||!sim.TryHousehold(lead,out var group)||group.Home!=mixed)
                    Debug.LogError("Household lookup failed");
                Close();
                clock=18.2f;distance=57;tilt=19;focus.y=5;PlaceCamera();
                yield return Photo("Promenade");
                clock=10.5f;
                bool ownerFound=false;
                for(int home=0;home<tiles.Length;home++){
                    if(tiles[home].kind!=Kind.Homes||tiles[home].people==0||!sim.TryResident(home,0,out var owner)
                        ||!sim.TryHousehold(owner,out var budget)||!budget.Owner||budget.Debt<=0)continue;
                    OpenAccount(home,0);
                    focus=Grid.Pos(home%Grid.N,home/Grid.N)+Vector3.up*7;tilt=47;distance=132;angle=-26;PlaceCamera();
                    yield return Press(W-277,634);
                    if(!householdDetails||budget.Principal+budget.Interest!=budget.Mortgage)
                        Debug.LogError("Mortgage payment breakdown failed");
                    yield return Photo("Mortgage");
                    ownerFound=true;Close();break;
                }
                if(!ownerFound)Debug.LogError("Owner lookup failed");
            }
            Debug.Log($"QA metro {sim.Stats.MetroRiders} riders, {sim.Market.Households} households, avg rent {sim.Market.AverageRent}, avg sale {sim.Market.AveragePrice}, {sim.Market.Burdened} over 30%");
            Close();Region();angle=goalAngle;tilt=goalTilt;distance=goalDistance;focus=goal;PlaceCamera();
            yield return Photo("Region");
            focus=Grid.Pos(41,49);distance=214;tilt=49;angle=15;PlaceCamera();
            yield return Photo("Boulevard");
            angle=-12;tilt=55;distance=658;focus=Grid.Pos(61,58);PlaceCamera();
            tool=1;anchor=Grid.Index(40,73);hover=Grid.Index(51,77);Preview();
            yield return Photo("Road");
            Commit();
            if(tiles[Grid.Index(40,73)].kind!=Kind.Road)Debug.LogError("Construction failed");
            UndoEdit();
            if(tiles[Grid.Index(40,73)].kind!=Kind.Empty)Debug.LogError("Undo failed");
            PickTool(0);Open(Panel.Help);yield return Photo("Guide");Close();
            Open(Panel.Inspect);selected=Grid.Index(55,57);yield return Photo("Info");Close();
            int priorAccounts=sim.Market.Households, priorValue=sim.Market.AveragePrice;
            Save();Save();Save();
            int saved=sim.Stats.Population,day=wallet.Day;
            Begin(false);yield return null;
            if(sim.Stats.Population!=0)Debug.LogError("Empty city failed");
            Close();PickTool(CurveTool);
            int a=Grid.Index(43,63),b=Grid.Index(41,50),end=Grid.Index(56,55);
            hover=a;ClickCurve();hover=b;ClickCurve();hover=end;Preview();
            angle=-8;tilt=58;distance=412;focus=Grid.Pos(48,56);PlaceCamera();
            yield return Photo("Curve");
            ClickCurve();
            if(tiles[a].kind!=Kind.Road||tiles[end].kind!=Kind.Road)Debug.LogError("Curve construction failed");
            UndoEdit();
            if(tiles[a].kind!=Kind.Empty)Debug.LogError("Curve undo failed");
            // Automatic subdivision can combine several grid cells into a
            // single property. Compare the project list with the exact preview.
            var expectedProjects=new System.Collections.Generic.HashSet<int>();
            void Place(int kind,int x,int z,int length=1){
                PickTool(kind);anchor=Grid.Index(x,z);hover=Grid.Index(x+length-1,z);
                Preview();
                if(kind==2||kind==3){
                    if(brush.Count==0||problem!=null)Debug.LogError("Project preview failed "+kind+" "+problem);
                    expectedProjects.UnionWith(brush);
                }
                Commit();anchor=-1;
            }
            Place(1,46,58,14);Place(6,46,59);Place(7,47,59);
            // An empty district cannot initially fill the standard eight-floor
            // condo. Use a smaller first phase with the same design and tier.
            paintLots=true;design[2]=3;tier[2]=3;
            var previousRules=lotSettings[2];
            lotSettings[2]=LotRules.Preset(2);lotSettings[2].minFloors=2;
            Place(2,50,59,4);
            int condo=int.MaxValue;
            foreach(int id in expectedProjects)condo=Mathf.Min(condo,id);
            if(condo==int.MaxValue){Debug.LogError("Condo placement failed");Application.Quit(1);yield break;}
            lotSettings[2]=previousRules;
            design[3]=2;Place(3,55,59,3);paintLots=false;
            PickTool(0);
            noticeEnd=0;
            yield return Press(ProjectKey);
            if(panel!=Panel.Projects||building.Count!=2||!building.Contains(Grid.Index(46,59))||
               !building.Contains(Grid.Index(47,59))||waiting.Count!=expectedProjects.Count||!expectedProjects.SetEquals(waiting))
                Debug.LogError($"Project index failed, building {building.Count}, waiting {waiting.Count}, expected {expectedProjects.Count}");
            yield return Press(W-125,190);
            yield return Photo("Waiting");
            yield return Press(W-230,252);
            if(watchLot<0||sim.WaitingOn(watchLot,out _)!=Permit.Both)Debug.LogError("Waiting site status failed");
            yield return Photo("Utilities");
            int priorDay=wallet.Day;
            yield return Press(W-270,626);
            if(wallet.Day!=priorDay+1||rate!=0)Debug.LogError("Construction single day failed");
            Close();
            Open(Panel.Inspect);selected=condo;Preview();
            int levels=0;
            angle=-24;tilt=28;distance=84;focus=Grid.Pos(51,59)+Vector3.up*6;PlaceCamera();
            noticeEnd=0;
            for(int t=0;t<72;t++){
                sim.Step();view.Changed();view.Rebuild(true);
                var project=tiles[selected];
                if(project.level==0){
                    if(t==10||t==71)Debug.Log($"QA condo permit {sim.WaitingOn(selected,out _)}   needs {CitySim.OpeningSize(project)}, available {sim.Openings(selected)}");
                    continue;
                }
                int stage=Catalog.Progress(project);
                int m=stage<20?0:stage<40?1:stage<77?2:stage<100?3:4;
                if(m==levels && (m!=2||stage>=62)){
                    yield return Photo("Stage"+m);
                    if(m==2){
                        int inspected=selected;
                        OpenProjects();
                        yield return Photo("Projects");
                        Watch(inspected);
                        yield return Photo("Watch");
                        int remaining=tiles[inspected].build;
                        Save(true);FinishSave();
                        Snapshot progress=ReadSave(FileName(true));
                        if(progress.tiles[inspected].build!=remaining || progress.tiles[inspected].income!=3)
                            Debug.LogError("Mid-build persistence failed");
                        yield return Press(W-270,626);
                        if(tiles[inspected].build!=remaining-1||rate!=0)Debug.LogError("Watching project failed");
                        Close();
                        Open(Panel.Inspect);selected=inspected;Preview();
                    }
                    levels++;
                    if(levels==5)break;
                }
            }
            if(levels!=5||tiles[selected].design!=3||tiles[selected].income!=3)Debug.LogError("Building stages failed at "+levels);
            else Debug.Log("QA three-click road, undo, bus editor, income and all construction stages passed");
            Debug.Log("QA construction list, permit, day control, staged preview and mid-build save checks finished");
            Save(true);FinishSave();
            LoadCity(false);
            if(sim.Stats.Population!=saved||wallet.Day!=day||!sim.TryCitizen(identity,out _)||!buses.Lines[0].Active)Debug.LogError("Save and load failed");
            else Debug.Log("QA save round trip passed");
            if(sim.Market.Households!=priorAccounts||sim.Market.AveragePrice!=priorValue||!metro.Lines[0].Active)
                Debug.LogError($"Financial or metro reload failed {priorAccounts} / {sim.Market.Households} households, {priorValue} / {sim.Market.AveragePrice} price");
            yield return null;
            yield return Press(RateKey(0));
            bool ok=rate==0;
            yield return Press(MetricKey(2));
            ok &= panel==Panel.Budget;
            yield return Press(W-65,100+394);
            ok &= wallet.TransitPass && sim.Stats.Policies>0;
            yield return Press(MetricKey(2));
            ok &= panel==Panel.None;
            yield return PressMenu(MoreMenu,0);
            ok &= panel==Panel.Overview;
            focus=goal;distance=goalDistance;tilt=goalTilt;angle=goalAngle;PlaceCamera();
            noticeEnd=0;
            yield return Photo("CityOverview");
            yield return Press(W-78,464);
            ok &= tool==5&&design[5]==4&&Preferred(5)==new Vector2Int(5,4);
            yield return Photo("Venues");
            PickTool(0);
            yield return Press(BarKey(ZoneMenu));
            ok &= ZoneCompact&&FollowRoad;
            yield return Photo("Zoning");
            yield return Press(DockX+122,DockY+190);
            ok &= tool==2 && dockMenu<0;
            yield return Press(BarKey(ServicesMenu));
            yield return Press(MenuCell(ServicesMenu,2));
            ok &= tool==8 && dockMenu<0;
            yield return Press(BarKey(RoadsMenu));
            yield return Press(MenuCell(RoadsMenu,2));
            ok &= tool==12 && dockMenu<0;
            yield return Press(BarKey(RoadsMenu));
            yield return Press(MenuCell(RoadsMenu,0));
            ok &= tool==1;
            yield return Press(MetricKey(1));
            ok &= panel==Panel.City;
            float height=CityMenuHeight;
            yield return Press(W/2-90,(H-height)*.5f+316);
            ok &= panel==Panel.New;
            if(!ok)Debug.LogError("QA failed HUD controls, rate "+rate+", panel "+panel+", tool "+tool+", transit "+wallet.TransitPass);
            else Debug.Log("QA toolbar, budget, transit and menu clicks passed");
            Close();
            rate=0;
            for(int j=0;j<360;j++)sim.Step();
            view.Changed();view.Rebuild(true);
            if(sim.HousingTrend(11).Households<=0)Debug.LogError("Housing history failed");
            else Debug.Log($"QA housing year passed, 11 months ago {sim.HousingTrend(11).AveragePrice}, now {sim.Market.AveragePrice}, {sim.Market.Households} households");
            angle=-16;tilt=43;distance=455;focus=Grid.Pos(54,57);PlaceCamera();
            Open(Panel.Housing);housingLayer=1;RefreshMap();noticeEnd=0;
            yield return Photo("PriceHistory");Close();
            TestImports();
            var args=System.Environment.GetCommandLineArgs();
            if(File.Exists(WorkshopPath(false))){
                var oldCity=ReadSave(WorkshopPath(false));
                Begin(false,oldCity);rate=0;
                if(sim.Stats.Population>0&&sim.Market.Households==0)Debug.LogError("Workshop migration failed");
                Debug.Log("QA Workshop imported "+city+" with "+sim.Market.Households+" households");
            }
            int file=System.Array.IndexOf(args,"-havenLegacyTest");
            if(file>=0&&file+1<args.Length){
                var old=ReadSave(args[file+1]);
                Begin(false,old);rate=0;
                Debug.Log("QA imported v1 copy, population "+sim.Stats.Population+" at day "+wallet.Day);
                yield return null;
            }
            for(int id=1;id<=4;id++){
                float start=Time.realtimeSinceStartup;
                Begin(true,null,false,id);rate=1;
                float init=Time.realtimeSinceStartup-start;
                yield return Photo("City"+id);
                start=Time.realtimeSinceStartup;
                for(int f=0;f<75;f++)yield return null;
                float fps=75/(Time.realtimeSinceStartup-start);
                Debug.Log("QA "+city+" "+sim.Stats.Population+" residents, "+sim.Stats.BusRiders+" bus commuters, init "+init.ToString("F2")+"s, fps "+fps.ToString("F1")+", unserved "+sim.Stats.Unserved+" / isolated "+sim.Stats.Disconnected);
                if(!buses.Lines[0].Active||!buses.Lines[1].Active||sim.Stats.Population<=0||view.heights[WorldCities.Landmark(id)]<22)Debug.LogError("City check failed for "+city);
                int at=WorldCities.Landmark(id);
                focus=Grid.Pos(at%Grid.N,at/Grid.N)+Vector3.up*(id==2?15:43);distance=id==2?294:228;tilt=23;PlaceCamera();
                noticeEnd=0;yield return Photo("Landmark"+id);
                if(id==4){
                    rate=0;Save();LoadCity(false);
                    if(Bay.World!=id||!buses.Lines[0].Active)Debug.LogError("World reload failed");
                }
            }
            Begin(false,null,true);Close();rate=0;yield return Photo("Delta");
            if(!Bay.Delta||Bay.World!=0||sim.Stats.Population!=0)Debug.LogError("Delta start failed");
            Open(Panel.New);
            yield return Press(W/2+234,H/2-251);
            yield return Press(W/2+270,H/2+105);
            if(citySelection!=7)Debug.LogError("Eastbank selection failed");
            yield return Press(W/2+252,H/2+245);
            while(loadStage!=null||preparing!=0)yield return null;
            rate=0;
            if(city!=DenseName||sim.Stats.Population!=100000)Debug.LogError("Eastbank startup failed");
            yield return Photo("Eastbank");
            int resident=-1;
            for(int i=0;i<tiles.Length;i++)if(sim.TryResident(i,0,out var occupant)){resident=occupant.Id;break;}
            int savedPopulation=sim.Stats.Population;
            int familyCount=sim.Market.Households;
            var beforeSave=sim.CaptureState();
            int trains=sim.Stats.MetroRiders;
            if(trains==0)Debug.LogError("Eastbank has no train commuters");
            Open(Panel.Housing);yield return Photo("EastbankHousing");Close();
            Open(Panel.Metro);yield return Photo("EastbankMetro");Close();
            float saveStart=Time.realtimeSinceStartup;
            Save(true);FinishSave();
            float seconds=Time.realtimeSinceStartup-saveStart;
            LoadCity(true);
            bool restored=city==DenseName&&sim.Stats.Population==savedPopulation&&sim.TryCitizen(resident,out _);
            foreach(var line in buses.Lines)restored&=line.Active;
            for(int j=0;j<4;j++)restored&=metro.Lines[j].Active;
            var afterSave=sim.CaptureState();
            restored&=sim.Stats.MetroRiders>0&&sim.Market.Households==familyCount&&beforeSave.Accounts.Length==afterSave.Accounts.Length;
            for(int k=0;restored&&k<beforeSave.Accounts.Length;k++){
                var a0=beforeSave.Accounts[k];var b0=afterSave.Accounts[k];
                restored&=a0.Id==b0.Id&&a0.Savings==b0.Savings&&a0.Debt==b0.Debt;
            }
            Debug.Log($"QA Eastbank {familyCount} households, {trains} metro riders, {sim.Stats.BusRiders} bus commuters");
            if(!restored)Debug.LogError("Eastbank round trip failed");
            else Debug.Log($"QA Eastbank menu, 100k save, resident lookup, eight buses and four metro lines passed. Save incl IO {seconds:F2}s");
            // Exercise the public Street life shortcut from regional zoom, then
            // follow a moving subject for a normal-speed street-level pass.
            Close();rate=0;Region();SyncStreet();yield return null;yield return null;
            streetCycle=0;
            yield return PressMenu(MoreMenu,40);
            if(panel!=Panel.Street||!following||subject.Kind!=StreetKind.Walker)
                Debug.LogError("Street life shortcut failed");
            else{
                SyncStreet();yield return null;yield return null;
                int firstId=subject.Id;
                var original=subject.Position;
                rate=1;
                float flightStart=Time.realtimeSinceStartup;
                for(int k=0;k<135;k++){
                    UpdateStreetCamera(Time.unscaledDeltaTime);SyncStreet();yield return null;
                }
                float fps=135/(Time.realtimeSinceStartup-flightStart);
                float travel=Vector3.Distance(original,subject.Position);
                if(personId!=firstId||!following||travel<.1f)Debug.LogError($"Moving identity failed {firstId} {personId} {following}, {travel}");
                Debug.Log($"QA Eastbank street view {fps:F1} FPS over 135 frames, resident {personId} moved {travel:F2}m");
                rate=0;
                yield return Photo("StreetLevel");
            }
            Close();Open(Panel.New);
            yield return Press(W/2+234,H/2-251);
            yield return Press(W/2+214,H/2+184);
            if(citySelection!=15||mappedPicker)Debug.LogError("Crossbay selection failed");
            yield return Press(W/2+252,H/2+245);
            // Following a walker advances the test city past its saved clock.
            // Exercise the discard button on the test save's confirmation sheet.
            if(leaveAction!=null&&leaveLabel=="Start")yield return Press(W/2-32,H/2+72);
            while(loadStage!=null||preparing!=0)yield return null;
            SetSpeed(0);noticeEnd=0;
            if(city!="Crossbay"||sim.Stats.MultiTransferRiders==0)Debug.LogError($"Crossbay startup failed, city={city} confirmation={leaveAction!=null}, {sim.Stats.Population} people, {sim.Stats.TransferRiders} transfers, {sim.Stats.MultiTransferRiders} double");
            else{
                Debug.Log($"QA Crossbay {sim.Stats.Population} residents, {sim.Stats.MultiTransferRiders} double transfers");
                yield return Photo("Crossbay");
                CheckRideSeats();CheckWalks(false);
                yield return TransferFlight(Photo,false);
            }
            yield return VenueFlight(Photo);
            Debug.Log("QA finished");
            Application.Quit();
        }
        IEnumerator VenueFlight(System.Func<string,IEnumerator> photo){
            // Use the populated starter city so match-day demand is representative.
            Begin(true);Close();rate=0;
            int venueLot=-1;
            for(int z=40;z<120&&venueLot<0;z++)for(int x=40;x<120;x++){
                if(CheckSite(new Footprint(x-2,z-1,5,4))==null && CheckSite(new Footprint(x-2,z-4,5,4))==null){venueLot=Grid.Index(x,z);break;}
            }
            if(venueLot<0)Debug.LogError("Venue site search failed");
            else for(int d=4;d<=Catalog.LastParkDesign;d++){
                // Place the entry on a street with a surface car park opposite.
                int street=venueLot-Grid.N*(d==4?2:1);
                if(d<=5)ConnectTestArena(street);
                PickTool(1);anchor=street-2;hover=street+2;Commit();anchor=-1;
                PickTool(12);parkFloors=1;anchor=street-2*Grid.N-2;hover=street-Grid.N+2;Commit();anchor=-1;
                PickTool(5);design[5]=d;preferredSize[5]=default;
                anchor=hover=venueLot;
                int money=wallet.Money;
                Commit();anchor=-1;
                var site=tiles[venueLot];
                if(!Catalog.Venue(site)||site.design!=d||wallet.Money!=money-Catalog.Price(site)){
                    Debug.LogError("Venue placement failed "+d+" "+problem);break;
                }
                Save(true);FinishSave();
                if(ReadSave(FileName(true)).tiles[venueLot].design!=d)Debug.LogError("Venue save failed "+d);
                for(int dayIndex=0;dayIndex<Catalog.Duration(site);dayIndex++)sim.Step();
                view.Changed();view.Rebuild(true);PickTool(0);IndexOverview();
                if(destinationCounts[d-3]!=1||destinations[d-3]!=venueLot)Debug.LogError("Venue highlight failed "+d);
                hideUI=true;noticeEnd=0;
                var center=Footprint.At(venueLot,site).Center;
                string venueName=Catalog.Choice(Kind.Park,d);
                focus=center+Vector3.up*(d==4?4:d==7?13:8);
                distance=d==4?120:d==6?58:77;angle=-24;tilt=d==4?52:33;PlaceCamera();
                yield return photo(venueName);
                distance=d==4?74:d==6?44:54;angle=11;
                float oldFov=cam.fieldOfView;cam.fieldOfView=d==4?58:49;
                // Aim the camera above the entry while keeping the eye low.
                cam.transform.position=center+Vector3.up*4-Quaternion.Euler(0,angle,0)*Vector3.forward*distance;
                cam.transform.LookAt(focus);
                yield return photo(venueName+"Facade");
                cam.fieldOfView=oldFov;
                hideUI=false;
                yield return CheckEvent(venueLot,photo);
                UndoEdit();
                if(tiles[venueLot].kind!=Kind.Empty)Debug.LogError("Venue undo failed "+d);
                UndoEdit();UndoEdit();
            }
        }
    }
}
