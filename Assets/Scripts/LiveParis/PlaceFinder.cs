using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        Task<PlaceIndex> placeIndex;
        PlaceIndex.Place destination,placeRequest;
        List<PlaceIndex.Place> suggestions=new();
        bool findingPlace,submitPlace;
        string placeText="",lastPlaceText;
        int placeRow;
        GUIStyle placeStyle;
        bool PlaceButtonVisible=>SearchAvailable&&!SearchExpanded&&panel==Panel.None&&dockMenu<0&&
            !demandPinned&&!showCodes&&!mayorEditing&&!reviewingRow;
        Rect PlaceButton=>LiveViewer?R(365,90,178,46):
            R((CityBarVisible?18:30+ClockWidth)+(showSearch?114:0),CityBarVisible?16:88,178,38);

        void LoadPlaceIndex(){
            if(placeIndex!=null)return;
            string folder=Path.Combine(Application.streamingAssetsPath,"Regions");
            placeIndex=Task.Run(()=>new PlaceIndex(folder));
        }

        void OpenFinder(){
            LoadPlaceIndex();
            findingPlace=true;
            moving=orbit=submitPlace=false;
            if(liveParis!=null)liveParis.pan=false;
            placeText="";lastPlaceText=null;placeRow=0;suggestions.Clear();
        }

        bool FinderKeys(){
            if(findingPlace){
                if(Input.GetKeyDown(KeyCode.Escape))findingPlace=false;
                return true;
            }
            if(hideUI||preparing!=0)return false;
            if(!LiveViewer&&!PlaceButtonVisible&&panel!=Panel.New)return false;
            if(Input.GetKeyDown(KeyCode.G)&&(Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.RightCommand)||
               Input.GetKey(KeyCode.LeftControl)||Input.GetKey(KeyCode.RightControl))){
                OpenFinder();return true;
            }
            if(destination!=null&&panel==Panel.None&&Input.GetKeyDown(KeyCode.Escape)){
                destination=null;return true;
            }
            return false;
        }

        // Change worlds from Update, never in the middle of an IMGUI pass.
        void VisitRequestedPlace(){
            var p=placeRequest;placeRequest=null;
            if(liveParis?.playable==true&&liveParis.place!=p.city){
                if(LiveViewer)ResumeParis(liveParis);
                Notify("Return to your city before changing maps");return;
            }
            if(liveParis!=null&&liveParis.place!=p.city)ExitLiveParis();
            if(RealRegion.Active&&Bay.World==p.city.id){
                if(!LiveViewer){PickTool(0);vessel=-1;trackedCitizen=0;}
                else{LiveHome();liveParis.tab=0;}
                CenterPlace(p);
            }else StartCoroutine(LaunchLiveParis(p.city.id,p));
        }

        void CenterPlace(PlaceIndex.Place p){
            destination=p;
            if(AtDeweyMonument(p)){
                LiveLook(p.point,215,17,50);
                return;
            }
            float range=p.kind switch{11=>2000,9=>920,8=>540,10 or 5 or 13=>490,_=>295};
            LiveLook(p.point,range,12,65);
        }

        static bool AtDeweyMonument(PlaceIndex.Place p)=>RealRegion.Current?.unionSquare==true && p.city.id==6 &&
            (p.point-new Vector3(4446.8f,0,4425.6f)).sqrMagnitude<2;

        void PlaceControls(){
            var r=PlaceButton;
            Card(r,12);Icon(47,r.x+22,r.center.y,18,Mint);
            Txt(R(r.x+42,r.y,97,r.height),"Find a place",14,White,true);
            Txt(R(r.x+134,r.y,35,r.height),"⌘G",13,Muted,true,1);
            if(Action(r,"Find a place   /   ⌘G"))OpenFinder();
            if(destination==null)return;
            var detail=R(r.xMax+8,r.y,318,r.height);
            Card(detail,12);
            Fill(R(detail.x+12,detail.center.y-5,10,10),Rose,5);
            Txt(R(detail.x+33,detail.center.y-19,239,21),destination.name,14,White,true);
            Txt(R(detail.x+33,detail.center.y+1,239,17),destination.city.Coordinates(destination.point)+"    ·    Recenter",12,Mint);
            if(Sym(R(detail.xMax-38,detail.center.y-16,32,32),24,"Clear pin"))destination=null;
            else if(Action(detail,"Recenter on this place"))placeRequest=destination;
        }

        void PlacePin(){
            if(destination==null||Event.current.type!=EventType.Repaint||liveParis?.tracking==true)return;
            var at=destination.point;
            Vector2 p;
            if(liveParis?.map==true)p=AtlasPoint(new Vector2(at.x,at.z));
            else{
                if(AtDeweyMonument(destination))at.y=33;
                var screen=cam.WorldToScreenPoint(liveParis?.pulse?.atlas?.life?.Raised(at)??at);
                if(screen.z<=0||screen.z>cam.farClipPlane)return;
                p=new Vector2(screen.x/scale,H-screen.y/scale);
            }
            if(p.x<25||p.y<160||p.x>W-25||p.y>H-72)return;
            float w=Clamp(destination.name.Length*8.5f+32,120,286);
            float x=Clamp(p.x-w/2,12,W-w-12);
            Fill(R(p.x-12,p.y-5,24,10),Solid(0x101622,130),5);
            Fill(R(p.x-2,p.y-30,4,30),White,2);
            Fill(R(p.x-14,p.y-42,28,28),White,14);
            Fill(R(p.x-11,p.y-39,22,22),Solid(0xe14c43),11);
            Fill(R(p.x-4,p.y-32,8,8),White,4);
            var plate=R(x,p.y-80,w,32);
            Fill(plate,Ink,8);Outline(plate,Rose,8);
            Txt(R(x+9,plate.y,w-18,32),destination.name,14,White,true,1);
        }

        void UpdateSuggestions(){
            if(!placeIndex.IsCompletedSuccessfully||lastPlaceText==placeText)return;
            suggestions=placeIndex.Result.Find(placeText,Bay.World);
            placeRow=0;lastPlaceText=placeText;
            if(submitPlace)ChoosePlace();
        }

        void ChoosePlace(){
            submitPlace=!placeIndex.IsCompleted;
            if(suggestions.Count==0)return;
            placeRequest=suggestions[placeRow];
            findingPlace=false;
            GUI.FocusControl(null);
        }

        void PlaceDialog(){
            var e=Event.current;
            float x=(W-550)/2,y=Max(85,(H-490)*.34f);
            UpdateSuggestions();
            if(!findingPlace)return;
            int count=suggestions.Count;
            var box=R(x,y,550,156+Max(1,count)*52);
            if(e.type==EventType.MouseDown&&!box.Contains(mouseUI)){
                findingPlace=false;GUI.FocusControl(null);e.Use();return;
            }
            if(e.type==EventType.KeyDown){
                if(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter){ChoosePlace();e.Use();return;}
                if(count>0&&(e.keyCode==KeyCode.DownArrow||e.keyCode==KeyCode.UpArrow)){
                    placeRow=(placeRow+(e.keyCode==KeyCode.DownArrow?1:count-1))%count;e.Use();return;
                }
            }
            Fill(R(0,0,W,H),Solid(0x07151f,123));Card(box);
            var field=R(x+18,y+55,514,46);
            Fill(field,Soft,9);Outline(field,Mint,9);Icon(47,x+41,y+78,19,Mint);
            placeStyle??=new GUIStyle{font=normal,fontSize=16,alignment=TextAnchor.MiddleLeft,clipping=TextClipping.Clip};
            placeStyle.normal.textColor=placeStyle.focused.textColor=White;
            GUI.SetNextControlName("place-finder");
            string value=GUI.TextField(R(x+60,y+58,455,40),placeText,100,placeStyle);
            GUI.FocusControl("place-finder");
            Txt(R(x+22,y+10,340,38),"Find a place",21,White,true);
            if(Sym(R(x+501,y+10,34,34),24,"Close")){findingPlace=false;GUI.FocusControl(null);return;}
            if(placeText.Length==0)Txt(R(x+62,y+55,451,46),"Try “sf union square” or latitude, longitude",16,Muted);
            if(value!=placeText){placeText=value;submitPlace=false;UpdateSuggestions();return;}
            if(count==0){
                string hint=placeIndex.IsFaulted?"Couldn’t load the place index.":!placeIndex.IsCompleted?"Loading places…":
                    placeText.Trim().Length<2?"Search seven city centers by landmark, street or neighborhood.":
                    "No match in the mapped areas. Try a shorter name or another city.";
                Txt(R(x+23,y+107,504,52),hint,14,White);
            }
            for(int i=0;i<count;i++){
                var p=suggestions[i];
                var row=R(x+16,y+109+i*52,518,51);
                bool here=p.city.id==Bay.World&&RealRegion.Active;
                ListRow(row,i==placeRow);
                Txt(R(x+32,row.y+3,409,24),p.name,16,White,true);
                Txt(R(x+32,row.y+26,409,21),p.city.name+"    ·    "+p.Category,13,Muted);
                Txt(R(x+435,row.y,84,51),here?"Show  ›":"Live  ›",14,Mint,true,2);
                if(Action(row)){placeRow=i;ChoosePlace();return;}
            }
            Txt(R(x+22,box.yMax-40,507,32),count==0?"Paris   ·   SF   ·   NYC   ·   London   ·   Tokyo   ·   Barcelona   ·   Dubai":
                "↑ ↓   Select      Return   Show place      Esc   Close",13,Muted);
        }
    }
}
