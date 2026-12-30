using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        readonly bool auditLayout=Array.IndexOf(Environment.GetCommandLineArgs(),"-auditLayout")>=0;
        string auditPage;
        readonly List<(Rect bounds,string text)> auditLabels=new();
        readonly List<Rect> auditControls=new();
        readonly List<Rect> auditCards=new();
        void AuditCard(Rect r){
            AuditRect(r,"card");
            foreach(var b in auditCards){
                if(Min(r.xMax,b.xMax)-Max(r.x,b.x)>4&&Min(r.yMax,b.yMax)-Max(r.y,b.y)>4)
                    Debug.Log($"Layout panels {auditPage} {b} {r}");
            }
            auditCards.Add(r);
        }
        void AuditStart(string name){
            if(!auditLayout)return;
            auditLabels.Clear();auditControls.Clear();auditCards.Clear();
            auditPage=name;
            Debug.Log($"Layout page {name} {W}x{H}");
        }
        void AuditRect(Rect r,string what){
            if(r.x< -1||r.y< -1||r.xMax>W+1||r.yMax>H+1)
                Debug.Log($"Layout edge {auditPage} {r} {what}");
        }
        void AuditText(Rect r,string text,int align){
            if(string.IsNullOrWhiteSpace(text))return;
            measuredLabel.text=text;
            var ext=label.CalcSize(measuredLabel);
            if(label.wordWrap&&ext.x>r.width)ext=new Vector2(r.width,label.CalcHeight(measuredLabel,r.width));
            if(ext.x>r.width+0.5f||ext.y>r.height+1)
                Debug.Log($"Layout clip {auditPage} {r} need {ext} {text}");
            float width=Min(ext.x,r.width),height=Min(ext.y,r.height);
            Rect box=R(r.x+align*(r.width-width)/2,r.center.y-height/2,width,height);
            // World labels may temporarily rotate the GUI around a map point.
            var matrix=GUI.matrix;
            if(matrix.m03!=0||matrix.m13!=0){
                Vector2 center=(Vector2)matrix.MultiplyPoint3x4(box.center)/scale;
                box.size=new Vector2(Abs(matrix.m00)*width+Abs(matrix.m01)*height,Abs(matrix.m10)*width+Abs(matrix.m11)*height)/scale;
                box.center=center;
            }
            AuditRect(box,text);
            foreach(var b in auditCards){
                if(b.Contains(box.center)&&(box.x<b.x-1||box.y<b.y-1||box.xMax>b.xMax+1||box.yMax>b.yMax+1))
                    Debug.Log($"Layout boundary {auditPage} {box} {b} {text}");
            }
            foreach(var item in auditLabels){
                Rect b=item.bounds;
                if(Min(b.xMax,box.xMax)-Max(b.x,box.x)>2&&Min(b.yMax,box.yMax)-Max(b.y,box.y)>3)
                    Debug.Log($"Layout overlap {auditPage} {b} {item.text} | {box} {text}");
            }
            auditLabels.Add((box,text));
        }
        void AuditControl(Rect r,string hint){
            AuditRect(r,hint);
            foreach(var b in auditControls){
                if(Min(b.xMax,r.xMax)-Max(b.x,r.x)>3&&Min(b.yMax,r.yMax)-Max(b.y,r.y)>3)
                    Debug.Log($"Layout hit {auditPage} {b} {r} {hint}");
            }
            auditControls.Add(r);
        }
        Event testDirectoryKey;
        IEnumerator DirectoryFlight(Func<string,IEnumerator> photo){
            rate=0;noticeEnd=0;PickTool(0);compactHud=true;
            void Check(bool ok,string test){if(!ok)Debug.LogError("Directory failed "+test);}
            yield return photo("DirectoryBase");
            yield return Press(BarKey(MoreMenu));
            Check(dockMenu==MoreMenu,"open");
            yield return photo("AllTools");
            foreach(char letter in "taxes"){
                testDirectoryKey=new Event{type=EventType.KeyDown,character=letter};
                for(int n=0;n<5&&testDirectoryKey!=null;n++)yield return null;
            }
            Check(toolQuery=="taxes","type into search, received "+toolQuery);
            testDirectoryKey=Event.KeyboardEvent("return");
            yield return null;yield return null;
            Check(panel==Panel.Budget,"taxes");
            yield return PressMenu(MoreMenu,20);
            Check(panel==Panel.Budget&&showDepartments,"departments from budget");
            yield return photo("DirectoryDepartments");
            yield return Press(W-205,138);
            Check(showAccounts&&!showDepartments,"department to trends");
            yield return photo("DirectoryTrends");
            PickTool(0);
            yield return Press(BarKey(MoreMenu));
            toolQuery="parking";FilterDirectory();
            yield return photo("ToolSearch");
            yield return Press(DirectoryCell(0));
            Check(tool==12&&!placeDepot,"parking");
            yield return Press(BarKey(RoadsMenu));
            yield return photo("RoadLinks");
            var r=MenuCell(RoadsMenu,0);
            yield return Press(r.x+41,r.y-22);
            Check(tool==1&&editLanes,"edit lanes");
            yield return Press(BarKey(ZoneMenu));
            Check(ZoneCompact&&FollowRoad,"open zoning directly");
            yield return Press(BarKey(ZoneMenu));
            yield return photo("ZoneLinks");
            r=MenuCell(ZoneMenu,0);
            yield return Press(r.x+46,r.y-24);
            Check(brushNext&&SingleLot,"paint site");
            yield return Press(BarKey(ServicesMenu));
            yield return photo("ServiceLinks");
            r=MenuCell(ServicesMenu,0);
            yield return Press(r.x+54,r.y-22);
            Check(panel==Panel.Budget&&showDepartments,"departments");
            yield return PressMenu(MoreMenu,35);
            Check(panel==Panel.Buses,"buses");
            if(buses.Lines[busIndex].Active&&buses.Lines[busIndex].pattern!=null){
                yield return Press(W-96,297);
                Check(timetableLine==busIndex,"timetable");
                yield return photo("DirectoryTimetable");
                yield return Press(W-210,238);
                Check(busSettings&&timetableLine==-1,"service");
                yield return Press(W-301,297);
                Check(!busSettings,"live");
            }
            yield return PressMenu(MoreMenu,37);
            Check(panel==Panel.Metro&&railExpanded,"metro");
            yield return Press(BarKey(MoreMenu));
            toolQuery="traffic map";FilterDirectory();
            yield return Press(DirectoryCell(0));
            Check(panel==Panel.Layers&&layer==Layer.Traffic,"traffic map");
            yield return photo("DirectoryMaps");
            PickTool(0);compactHud=false;largerText=highContrast=true;
            yield return photo("ClassicTools");
            yield return Press((W-611)*.5f+443,48);
            Check(dockMenu==MoreMenu,"classic");
            yield return photo("LargeTools");
            yield return Press(DirectoryCell(3));
            Check(panel==Panel.Housing,"housing");
            Debug.Log("Directory QA finished");
        }
        IEnumerator SubmenuFlight(Func<string,IEnumerator> photo){
            rate=0;noticeEnd=0;
            bool classic=Array.IndexOf(Environment.GetCommandLineArgs(),"-classicHud")>=0;
            compactHud=!classic;
            largerText=highContrast=Array.IndexOf(Environment.GetCommandLineArgs(),"-largeQA")>=0;
            yield return photo("Base");
            foreach(var page in new[]{Panel.City,Panel.Help,Panel.Quit,Panel.Load,Panel.Restore,Panel.Sources,Panel.Generate,Panel.New,
                Panel.Overview,Panel.Housing,Panel.Budget,Panel.Goals,Panel.Projects,Panel.Layers,Panel.People,Panel.Buses,Panel.Metro,Panel.Rail}){
                if(page==Panel.Projects)OpenProjects();else if(page==Panel.Overview)ShowOverview();else Open(page);
                yield return photo(page.ToString());
                switch(page){
                    case Panel.City:citySettings=true;yield return photo("Settings");break;
                    case Panel.New:mappedPicker=false;citySelection=7;yield return photo("Atlas");mappedPicker=true;citySelection=12;break;
                    case Panel.Budget:
                        showAccounts=true;yield return photo("Accounts");
                        showDepartments=true;yield return photo("Departments");break;
                    case Panel.Goals:
                        for(reportTab=1;reportTab<=3;reportTab++)yield return photo("Report"+reportTab);
                        reportTab=0;break;
                    case Panel.Layers:
                        extraLayers=true;yield return photo("Insights");extraLayers=false;
                        foreach(var mode in new[]{Layer.Power,Layer.Health,Layer.Traffic,Layer.Mobility}){
                            layer=mode;RefreshMap();yield return photo("Map"+mode);
                        }
                        layer=Layer.Natural;RefreshMap();break;
                    case Panel.Buses:
                        compareBuses=true;yield return photo("Comparison");compareBuses=false;
                        busSettings=true;yield return photo("Service");busSettings=false;
                        timetableLine=busIndex;yield return photo("Timetable");timetableLine=-1;
                        DraftRoute();yield return photo("RouteEdit");editLine=-1;
                        busIndex=7;yield return photo("EmptyLine");busIndex=0;break;
                    case Panel.Metro:case Panel.Rail:
                        railExpanded=true;yield return photo(page+"Detail");break;
                }
                Close();
            }
            OpenBranches();yield return photo("Branches");Close();
            foreach(int menu in new[]{RoadsMenu,ZoneMenu,ServicesMenu,TransitMenu,MoreMenu}){
                if(classic&&menu>=DockGroups.Length-1)continue;
                ToggleMenu(menu);yield return photo("Menu"+menu);
                if(!classic&&menu==TransitMenu){
                    historyLine=0;yield return photo("TransitHistory");historyLine=-1;
                }
                dockMenu=-1;
            }
            demandPinned=true;yield return photo("Demand");supplyTab=true;yield return photo("Supply");demandPinned=supplyTab=false;
            typing=focusSearch=true;yield return photo("Search");OpenAssistant();yield return photo("Assistant");ResetSearch();
            VisitNextHome(false);int home=propertyId;
            if(home>=0){
                yield return photo("Property");OpenAccount(home,0);yield return photo("Family");
                householdDetails=true;viewTerms=false;yield return photo("Members");viewTerms=true;yield return photo("Terms");
                householdDetails=viewTerms=false;SearchHomes(personId,true);yield return photo("Move");movingResident=0;
                ShowPerson(home,0);yield return photo("Resident");explainMood=true;yield return photo("Happiness");explainMood=false;
                Close();InspectLot(home);yield return photo("HomeFacts");
                profile=ProfilePage.Summary;yield return photo("Summary");
                profile=ProfilePage.Architecture;finishLot=home;draftStyle=tiles[home].style;yield return photo("Style");
                ResetProfile();
                for(int i=0;i<LocalViews.Length;i++){LocalView(i);yield return photo("Local"+i);ExitDetail();}
                ListOccupants(false);yield return photo("Occupants");Close();
            }
            foreach(var kind in new[]{Kind.Road,Kind.Park,Kind.Shops,Kind.Industry,Kind.Offices,Kind.School,Kind.Clinic,Kind.Power,Kind.Water,Kind.Parking,Kind.Police,Kind.Fire,Kind.Waste}){
                for(int i=0;i<tiles.Length;i++){
                    if(tiles[i].kind!=kind||tiles[i].build>0||Footprint.Owner(tiles,i)!=i||Bay.Protected(i))continue;
                    int mask=kind==Kind.Road?Junction.Approaches(tiles,i):0;
                    if(kind==Kind.Road&&mask==0)continue;
                    InspectLot(i);yield return photo("Inspect"+kind);
                    if(kind==Kind.Road){
                        OpenGeometry(mask);yield return photo("Signals");signalEditor=false;
                        OpenLanePanel(mask);yield return photo("Links");editingLinks=false;
                    }
                    if(kind==Kind.Clinic){OpenCare();yield return photo("Care");OpenCare(1);yield return photo("Patients");}
                    if(kind==Kind.Shops||kind==Kind.School||kind==Kind.Clinic){
                        OpenReports();yield return photo("Reports"+kind);
                        ListOccupants(true);yield return photo("Staff"+kind);
                    }
                    Close();break;
                }
            }
            for(int k=1;k<=16;k++){
                PickTool(k);yield return photo("Tool"+k);
                if(k==1){streetPalette=true;yield return photo("Furniture");streetPalette=false;}
                if(k==2){
                    lotDetails=true;yield return photo("LotDetails");lotDetails=false;
                    districtBrush=true;yield return photo("District");OpenCodes();yield return photo("Codes");
                    showCodes=districtBrush=false;ToggleStudy();yield return photo("Study");Close();
                }
            }
            PickTool(12);placeDepot=true;preferredSize[12]=new Vector2Int(2,2);Preview();yield return photo("Depot");
            PickTool(5);groundTool=PlantChoice.Tree;yield return photo("Ground");
            TracePark();yield return photo("Trace");
            PickTool(0);yield return photo("MayorDesk");
            foreach(var e in sim.Events){OpenEvent(e.lot);yield return photo("Event");Close();break;}
            PickTool(0);StartEarth();yield return photo("Terrain");PickTool(0);
            Debug.Log("QA submenus finished");
        }
    }
}
