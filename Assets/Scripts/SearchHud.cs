using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        struct SearchHit
        {
            public int id,lot,slot;
            public Vector3 position;
            public PlaceIndex.Place place;
        }

        const int ResultsPerPage=5;
        readonly List<SearchHit> results=new List<SearchHit>();
        readonly List<SearchHit> lotResults=new List<SearchHit>();
        readonly List<SearchHit> placeResults=new();
        CityQuery indexedQuery;
        bool waitingForPlaces;
        readonly List<int> residentCandidates=new List<int>();
        readonly HashSet<int> marked=new HashSet<int>();
        CityQuery query;
        CitySim searchedCity;
        int searchRevision,searchMinute,highlight;
        float nextSearch;
        string searchText="";
        bool typing,focusSearch;
        GUIStyle searchStyle;
        bool SearchAvailable=>rewind==null&&!returning&&!hideUI&&!frozen&&!InsideView&&!Designing&&tourPlan==null&&tool==0&&
            (panel==Panel.None||panel==Panel.Person||panel==Panel.Inspect||panel==Panel.People||panel==Panel.Parking);
        const string SearchShortcutKey="HUD.ShowSearch";
        bool showSearch;
        bool SearchExpanded=>typing||searchText.Length>0||assistantOpen;
        Rect SearchBar=>SearchExpanded?R(22,136,354,44):CityBarVisible?R(18,16,106,38):R(30+ClockWidth,88,106,38);

        internal static string SearchTitle(int lot,Tile t){
            var region=t.mapped&&RealRegion.Active?RealRegion.Current:null;
            bool replaced=t.brand>=FirmNames.Fresh&&(BuildingNames.Retail(t)||t.kind==Kind.Industry);
            // A named building keeps its name when the shop inside changes.
            if(region!=null&&region.named.TryGetValue(lot,out var place)&&(place.name!=null||!replaced))return region.Title(lot,t);
            if(CityPlaces.DiningLot(lot,t))return CityPlaces.Restaurant;
            return region!=null&&!replaced?region.Title(lot,t):BuildingNames.Title(t,Grid.StyleSeed(lot%Grid.N,lot/Grid.N));
        }
        string LotTitle(int lot)=>IsLandmark(lot)?LandmarkName:view.fair.Has(lot)?"Fairground":SearchTitle(lot,tiles[lot]);

        void ResetSearch(){
            ClosePhotoKey();
            CloseAssistant();
            typing=focusSearch=waitingForPlaces=false;searchText="";query=indexedQuery=null;
            results.Clear();lotResults.Clear();placeResults.Clear();residentCandidates.Clear();highlight=0;
        }

        Vector3 SearchPosition(int lot)=>Footprint.At(lot,tiles[lot]).Center+Vector3.up*(view.heights[lot]+1);

        // Place names stay fixed while residents move and lots change.
        void RefreshPlaces(){
            placeResults.Clear();
            indexedQuery=query;
            waitingForPlaces=false;
            if(!RealRegion.Active||!query.SearchLots)return;
            LoadPlaceIndex();
            waitingForPlaces=!placeIndex.IsCompleted;
            if(!placeIndex.IsCompletedSuccessfully)return;
            foreach(var place in placeIndex.Result.Find(searchText,Bay.World,localOnly:true)){
                placeResults.Add(new SearchHit{place=place,lot=MappedStreets.TileAt(place.point),position=place.point});
            }
        }

        void RefreshSearch(bool force=false){
            if(searchedCity!=sim){ResetSearch();searchedCity=sim;}
            if(query==null)return;
            bool updatePlaces=query!=indexedQuery||waitingForPlaces&&placeIndex.IsCompleted;
            if(updatePlaces)RefreshPlaces();
            int minute=(int)(localTime*60);
            bool rebuild=force||searchRevision!=sim.Revision;
            if(!updatePlaces&&!force&&(Time.unscaledTime<nextSearch||!rebuild&&minute==searchMinute))return;
            nextSearch=Time.unscaledTime+.35f;
            searchMinute=minute;searchRevision=sim.Revision;
            if(rebuild){
                residentCandidates.Clear();
                if(query.SearchPeople){
                    for(int i=0;sim.TryScheduled(i,out var c,out _);i++){
                        if(!query.Person(c))continue;
                        if(query.ExactName(c))residentCandidates.Insert(0,i);
                        else residentCandidates.Add(i);
                    }
                }
                lotResults.Clear();
                if(query.SearchLots){
                    for(int lot=0;lot<tiles.Length;lot++){
                        var t=tiles[lot];
                        if(t.kind<Kind.Homes||t.lotParent!=0||Grid.Zoned(t.kind)&&t.level==0)continue;
                        if(query.Lot(lot,LotTitle(lot),BuildingNames.Category(t)))
                            lotResults.Add(new SearchHit{lot=lot,position=SearchPosition(lot)});
                    }
                }
            }
            results.Clear();
            results.AddRange(placeResults);
            foreach(int i in residentCandidates){
                if(!sim.TryScheduled(i,out var c,out int slot))continue;
                bool traveling=c.OutingTrip(localTime,out int from,out int to,out float progress)||
                    c.Trip(localTime,out from,out to,out progress);
                int lot=c.Destination(localTime);
                if(!query.Present(c,localTime,tiles,lot,traveling))continue;
                var position=traveling?Vector3.Lerp(SearchPosition(from),SearchPosition(to),progress):SearchPosition(lot);
                if(traveling&&residentCandidates.Count<=8&&traffic.AtTime(c,localTime,FastRouteRevision,out var actor))
                    position=actor.Position;
                results.Add(new SearchHit{id=c.Id,slot=slot,lot=lot,position=position});
            }
            results.AddRange(lotResults);
            highlight=Clamp(highlight,0,Max(0,results.Count-1));
        }

        void ChooseSearchHit(int index){
            if(index<0||index>=results.Count)return;
            var hit=results[index];
            if(hit.place!=null){
                placeRequest=hit.place;
                ResetSearch();GUI.FocusControl(null);return;
            }else if(hit.id==0){
                InspectLot(hit.lot);GoToLot(hit.lot,125);
            }else{
                if(!sim.TryCitizen(hit.id,out var c)||!sim.TryResident(c.Home,hit.slot,out var current)||current.Id!=hit.id){
                    RefreshSearch(true);return;
                }
                ShowPerson(c.Home,hit.slot);
                GoToLot(hit.lot,135);
                if(traffic.AtTime(c,localTime,FastRouteRevision,out var actor))goal=actor.Position;
                else goal=hit.position;
            }
            highlight=index;typing=false;GUI.FocusControl(null);
        }

        bool SearchKeys(){
            if(!SearchAvailable){if(typing||query!=null)ResetSearch();return false;}
            if(writingBrief){
                if(Input.GetKeyDown(KeyCode.Escape))EndBrief();
                return true;
            }
            if(typing&&RealRegion.Active)LoadPlaceIndex();
            if(photoKeyDraft!=null){
                if(Input.GetKeyDown(KeyCode.Escape))ClosePhotoKey();
                return true;
            }
            RefreshSearch();
            PollTranslation();
            if((Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl)||
                Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand))&&Input.GetKeyDown(KeyCode.F)){
                if(Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift))OpenAssistant();
                typing=focusSearch=true;return true;
            }
            if(Input.GetKeyDown(KeyCode.Escape)&&(typing||query!=null)){ResetSearch();return true;}
            return typing;
        }

        void DrawSearch(){
            if(writingBrief)return;
            if(photoKeyDraft!=null){DrawPhotoKey();return;}
            var e=Event.current;
            if(!showSearch&&!SearchExpanded)return;
            var bar=SearchBar;
            int start=highlight/ResultsPerPage*ResultsPerPage;
            var list=R(22,196,354,results.Count==0?65:43+49*Min(ResultsPerPage,results.Count-start));
            bool expanded=typing&&searchText.Length>0;
            if(e.type==EventType.Repaint||e.type==EventType.MouseDown){
                if(!SearchExpanded){
                    Card(bar,11);
                    Icon(47,bar.x+20,bar.center.y,17,Muted);
                    Txt(R(bar.x+36,bar.y,69,38),"Search",13,White);
                    if(Action(bar,"Find people, buildings and places  /  Ctrl F"))typing=focusSearch=true;
                    return;
                }
                Card(AssistantTab,11);
                if(Button(AssistantTab,"AI",assistantOpen)){
                    if(assistantOpen)CloseAssistant();else OpenAssistant();
                    return;
                }
            }
            if(e.type==EventType.MouseDown&&!(assistantOpen&&AssistantBox.Contains(mouseUI))){
                if(bar.Contains(mouseUI)){
                    if(mouseUI.x>335&&searchText.Length>0){ResetSearch();GUI.FocusControl(null);e.Use();return;}
                    focusSearch=!typing;typing=true;
                }else if(assistantOpen||!expanded||!list.Contains(mouseUI)){CloseAssistant();typing=false;GUI.FocusControl(null);expanded=false;}
            }
            if(typing&&e.type==EventType.KeyDown){
                if(assistantOpen&&translation==null&&(e.keyCode==KeyCode.UpArrow||e.keyCode==KeyCode.DownArrow)){
                    int count=SearchProvider.Labels.Length;
                    SelectProvider((provider+count+(e.keyCode==KeyCode.UpArrow?-1:1))%count);
                    focusSearch=true;e.Use();return;
                }
                if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){
                    if(assistantOpen)AskProvider();else ChooseSearchHit(highlight);
                    e.Use();return;
                }
                if(!assistantOpen&&(e.keyCode==KeyCode.UpArrow||e.keyCode==KeyCode.DownArrow)){
                    highlight=Clamp(highlight+(e.keyCode==KeyCode.UpArrow?-1:1),0,Max(0,results.Count-1));e.Use();
                }
            }
            bool draw=e.type==EventType.Repaint||e.type==EventType.MouseDown;
            if(draw){
                Card(bar,11);
                if(typing)Outline(bar,Gold,6);
                Icon(47,44,bar.center.y,19,Muted);
                if(searchText.Length==0)Txt(R(66,bar.y,296,44),assistantOpen?"Ask about the city…":RealRegion.Active?"Person, job, building or place":"Name, job, ID or building",14,Muted);
                else Icon(24,354,bar.center.y,17,Muted);
            }
            if(!typing){
                if(draw&&query!=null){
                    Txt(R(62,bar.y,210,44),searchText,15,White);
                    Txt(R(274,bar.y,59,44),results.Count.ToString("N0"),14,Mint,true,2);
                }
                return;
            }
            if(searchStyle==null){
                searchStyle=new GUIStyle{font=normal,fontSize=15,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
                searchStyle.normal.textColor=searchStyle.focused.textColor=White;
            }
            GUI.SetNextControlName("city-search");
            string value=GUI.TextField(R(62,bar.y+4,269,36),searchText,256,searchStyle);
            if(focusSearch){GUI.FocusControl("city-search");focusSearch=false;}
            if(value!=searchText){
                StopTranslation();
                searchText=value;highlight=0;results.Clear();
                query=value.Length==0?null:new CityQuery(value);
                RefreshSearch(true);return;
            }
            if(assistantOpen){DrawAssistant();return;}
            if(!expanded||!draw)return;
            Card(list,13);
            Txt(R(38,202,200,26),waitingForPlaces?"Loading places…":results.Count==1?"1 match":results.Count.ToString("N0")+" matches",14,Mint,true);
            if(results.Count==0){
                string hint=RealRegion.Active?"Try a landmark, street, building or surname":"Try a surname, #1, clinic or engineers at work";
                if(RealRegion.Active&&placeIndex?.IsFaulted==true)hint="Couldn’t load map names.";
                Txt(R(38,227,325,24),hint,13,Muted);return;
            }
            if(start>0&&Button(R(247,201,53,27),"Prev"))highlight=start-ResultsPerPage;
            if(start+ResultsPerPage<results.Count&&Button(R(305,201,59,27),"Next"))highlight=start+ResultsPerPage;
            for(int j=start;j<Min(start+ResultsPerPage,results.Count);j++){
                var hit=results[j];
                var row=R(30,232+(j-start)*49,338,48);
                if(row.Contains(mouseUI)||highlight==j)Fill(row,Soft,8);
                string title,detail;
                if(hit.place!=null){
                    title=hit.place.name;
                    detail=hit.place.Category+"   ·   "+hit.place.city.name;
                }else if(hit.id!=0&&sim.TryCitizen(hit.id,out var person)){
                    title=person.Name+"   #"+hit.id;
                    detail=person.Occupation+"   ·   "+ActivityAt(person);
                }else{
                    title=LotTitle(hit.lot);detail="Lot "+hit.lot+"   ·   "+tiles[hit.lot].kind;
                }
                Txt(R(40,row.y+2,316,23),title,15,White,true);
                Txt(R(40,row.y+24,316,20),detail,13,Muted);
                if(Action(row)){ChooseSearchHit(j);return;}
            }
        }

        void SearchOverview(Rect map){
            if(Event.current.type!=EventType.Repaint)return;
            marked.Clear();
            foreach(var hit in results){
                float x=map.x+hit.position.x/(Grid.Size*Grid.N)*map.width;
                float y=map.yMax-hit.position.z/(Grid.Size*Grid.N)*map.height;
                if(marked.Add((int)(x/3)+256*(int)(y/3)))Fill(R(x-2,y-2,4,4),Gold,2);
            }
        }

        void SearchPins(){
            if(Event.current.type!=EventType.Repaint||results.Count==0)return;
            marked.Clear();
            for(int i=-1;i<results.Count;i++){
                if(i==highlight)continue;
                var v=cam.WorldToScreenPoint(results[i<0?highlight:i].position);
                float x=v.x/scale,y=(Screen.height-v.y)/scale;
                if(v.z<=0||x<0||x>W||y<0||y>H||!marked.Add((int)(x/14)+8192*(int)(y/14)))continue;
                float radius=i<0?10:6;
                Fill(R(x-radius,y-radius,2*radius,2*radius),Ink,radius);
                radius-=2;
                Fill(R(x-radius,y-radius,2*radius,2*radius),i<0?Gold:Mint,radius);
            }
        }
    }
}
