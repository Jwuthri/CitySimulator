using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Each command keeps its original key as a stable identifier. Modifiers
        // for related actions (weather, traffic, offices) follow the new key.
        static readonly KeyCode[] defaults={
            KeyCode.Alpha0,KeyCode.Alpha1,KeyCode.R,KeyCode.Alpha2,KeyCode.Alpha3,
            KeyCode.Alpha4,KeyCode.Alpha5,KeyCode.Alpha6,KeyCode.Alpha7,KeyCode.Alpha8,
            KeyCode.Alpha9,KeyCode.B,KeyCode.H,KeyCode.Space,
            KeyCode.Tab,KeyCode.V,KeyCode.U,KeyCode.Y,KeyCode.T,KeyCode.F,KeyCode.P,
            KeyCode.G,KeyCode.C,KeyCode.J,KeyCode.L,KeyCode.K,KeyCode.M,KeyCode.N
        };
        static readonly string[] commands={
            "Inspect","Draw street","Curved street","Homes","Shops   /   Shift for offices",
            "Industry","Parks & plazas","Electricity","Water","Education","Health care",
            "Demolish","Downtown","Pause or resume",
            "Map layers","Bus lines","Metro","Regional rail","Budget   /   Shift for traffic",
            "Housing","Residents","Goals","City scores","Projects","Street life   /   Shift for junction",
            "Boats","Region","Light   /   Shift for sky"
        };
        readonly KeyCode[] bindings=(KeyCode[])defaults.Clone();
        readonly Dictionary<string,int> testSettings=new();
        int preferenceTab,bindingIndex=-1,lessonMask;
        bool lessonsEnabled,showTestLessons;
        string bindingNote;
        int SettingValue(string key,int fallback)=>diagnostic?
            (testSettings.TryGetValue(key,out int n)?n:fallback):PlayerPrefs.GetInt("Azure."+key,fallback);
        void StoreSetting(string key,int value){
            if(diagnostic)testSettings[key]=value;
            else PlayerPrefs.SetInt("Azure."+key,value);
        }
        void FlushSettings(){if(!diagnostic)PlayerPrefs.Save();}
        static bool Assignable(KeyCode code)=>Array.IndexOf(defaults,code)>=0||
            code==KeyCode.Minus||code==KeyCode.Equals||code==KeyCode.Comma||code==KeyCode.Period||
            code==KeyCode.LeftBracket||code==KeyCode.RightBracket||code==KeyCode.Slash;
        void LoadControls(){
            lessonMask=SettingValue("Lessons",0);
            lessonsEnabled=SettingValue("ShowLessons",1)!=0;
            for(int i=0;i<bindings.Length;i++){
                var value=(KeyCode)SettingValue("Key."+defaults[i],(int)defaults[i]);
                if(!Assignable(value)||Array.IndexOf(bindings,value,0,i)>=0){
                    Array.Copy(defaults,bindings,defaults.Length);break;
                }
                bindings[i]=value;
            }
        }
        void StoreBindings(){
            for(int i=0;i<bindings.Length;i++)StoreSetting("Key."+defaults[i],(int)bindings[i]);
            FlushSettings();
        }
        static string KeyLabel(KeyCode code)=>code switch{
            >=KeyCode.Alpha0 and <=KeyCode.Alpha9=>((int)code-(int)KeyCode.Alpha0).ToString(),
            KeyCode.Minus=>"−",KeyCode.Equals=>"=",KeyCode.Comma=>",",KeyCode.Period=>".",
            KeyCode.LeftBracket=>"[",KeyCode.RightBracket=>"]",KeyCode.Slash=>"/",_=>code.ToString()
        };
        string Shortcut(string original){
            if(original.StartsWith("Shift "))return "Shift "+Shortcut(original.Substring(6));
            if(original.StartsWith("Shift+"))return "Shift+"+Shortcut(original.Substring(6));
            for(int i=0;i<defaults.Length;i++)if(KeyLabel(defaults[i])==original)return KeyLabel(bindings[i]);
            return original;
        }
        string ShortcutHint(string text){
            int start=text.IndexOf('[');
            if(start<0)return text;
            int end=text.IndexOf(']',start+1);
            if(end<0)return text;
            return text.Substring(0,start+1)+Shortcut(text.Substring(start+1,end-start-1))+"]"+ShortcutHint(text.Substring(end+1));
        }
        bool Pressed(KeyCode action)=>Input.GetKeyDown(bindings[Array.IndexOf(defaults,action)]);
        void AssignKey(KeyCode code){
            if(bindingIndex<0)return;
            if(code==KeyCode.Escape){bindingIndex=-1;bindingNote=null;return;}
            if(!Assignable(code)){bindingNote="Reserved key. Choose a tool key, number or punctuation.";return;}
            int other=Array.IndexOf(bindings,code);
            var prior=bindings[bindingIndex];
            if(other>=0)bindings[other]=prior;
            bindings[bindingIndex]=code;
            bindingNote=other<0||other==bindingIndex?"Shortcut saved":commands[other]+" moved to "+KeyLabel(prior);
            bindingIndex=-1;
            StoreBindings();
        }
        void PreferenceKeys(){
            if(bindingIndex<0){if(Input.GetKeyDown(KeyCode.Escape))BackToSettings();return;}
            if(Input.GetKeyDown(KeyCode.Escape)){AssignKey(KeyCode.Escape);return;}
            if(!Input.anyKeyDown||Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1))return;
            foreach(KeyCode code in Enum.GetValues(typeof(KeyCode)))
                if(code>KeyCode.None&&code<KeyCode.Mouse0&&Input.GetKeyDown(code)){AssignKey(code);return;}
        }
        void OpenPreferences(){
            Open(Panel.Preferences);bindingIndex=-1;bindingNote=null;preferenceTab=0;
        }
        void BackToSettings(){bindingIndex=-1;Open(Panel.City);citySettings=true;}
        void PreferenceSheet(){
            float x=W/2-384,y=H/2-365;
            Card(R(x,y,768,730),22);
            x+=28;
            Txt(R(x,y+13,549,52),"Player settings",23,White,true);
            if(Sym(R(x+674,y+23,35,35),24,"Back to settings")){BackToSettings();return;}
            for(int i=0;i<3;i++){
                if(!HudTab(R(x+i*238,y+72,234,38),i==0?"Shortcuts":i==1?"Guided lessons":"Audio",preferenceTab==i))continue;
                preferenceTab=i;bindingNote=null;bindingIndex=-1;
                if(i==2)FindTracks();
            }
            y+=123;
            if(preferenceTab==1){LessonSettings(x,y);return;}
            if(preferenceTab==2){MixerSheet(x,y);return;}
            Txt(R(x,y,710,28),bindingNote??(bindingIndex<0?"Choose an action, then press a key. Assigning a used key swaps the two actions.":
                "Press a new key or Esc to cancel. Movement and system keys stay reserved."),14,bindingIndex<0?Muted:Gold);
            for(int i=0;i<bindings.Length;i++){
                var r=R(x+364*(i/14),y+39+35*(i%14),348,33);
                bool listening=i==bindingIndex;
                if(listening||r.Contains(mouseUI))Fill(r,Soft,6);
                Txt(R(r.x+8,r.y,261,33),commands[i],14,White);
                Fill(R(r.x+268,r.y+2,74,29),listening?Mint:Recess,6);
                Txt(R(r.x+268,r.y+2,74,29),listening?"…":KeyLabel(bindings[i]),14,listening?Ink:Mint,true,1);
                if(Action(r)){bindingIndex=listening?-1:i;bindingNote=null;}
            }
            if(Button(R(x,y+540,168,39),"Reset shortcuts")){
                Array.Copy(defaults,bindings,bindings.Length);bindingIndex=-1;bindingNote="Original shortcuts restored.";StoreBindings();
            }
            if(PrimaryButton(R(x+548,y+540,164,39),"Done"))BackToSettings();
        }

        const int BendLesson=0,ParkLesson=1,StreetLesson=2,ZoneLesson=3;
        static readonly string[] lessonTitle={"Draw a curved street","Create a park","Lay a straight street","Zone a building"};
        void RetireLesson(int index){
            if(diagnostic&&!showTestLessons||(lessonMask&(1<<index))!=0)return;
            lessonMask|=1<<index;StoreSetting("Lessons",lessonMask);FlushSettings();
        }
        void LessonSettings(float x,float y){
            Txt(R(x,y+3,480,35),"First use tips",18,White,true);
            if(Button(R(x+516,y,195,38),lessonsEnabled?"Lessons on":"Lessons off",lessonsEnabled)){
                lessonsEnabled=!lessonsEnabled;StoreSetting("ShowLessons",lessonsEnabled?1:0);FlushSettings();
            }
            Txt(R(x,y+49,710,28),"Tips retire when you finish the task or dismiss them. Replay one here at any time.",14,Muted);
            for(int i=0;i<lessonTitle.Length;i++){
                float top=y+104+i*82;
                bool done=(lessonMask&(1<<i))!=0;
                Fill(R(x,top,712,72),Recess,9);
                Txt(R(x+16,top+6,345,33),lessonTitle[i],16,White,true);
                Txt(R(x+16,top+35,336,26),done?"Retired":lessonsEnabled?"Ready":"Hidden",14,done?Muted:Mint);
                if(Button(R(x+533,top+16,160,40),done?"Replay":"Try on map")){
                    lessonMask&=~(1<<i);lessonsEnabled=true;
                    StoreSetting("Lessons",lessonMask);StoreSetting("ShowLessons",1);FlushSettings();
                    if(i==BendLesson)PickTool(CurveTool);
                    else if(i==ParkLesson)TracePark();
                    else if(i==StreetLesson)StartStreetTool(0);
                    else{PickTool(2);paintLots=rowLots=followRoad=false;}
                    return;
                }
            }
            if(Button(R(x,y+540,174,39),"Reset lessons")){lessonMask=0;StoreSetting("Lessons",0);FlushSettings();}
            if(PrimaryButton(R(x+548,y+540,164,39),"Done"))BackToSettings();
        }
        int CurrentLesson=>!lessonsEnabled||diagnostic&&!showTestLessons||sculpt||pathMode||GroundBrush||streetPalette||editLanes||
            districtBrush||brushNext||resurface||Designing?-1:tool==CurveTool?BendLesson:tool==(int)Kind.Park?ParkLesson:tool==1?StreetLesson:
            Grid.Zoned((Kind)tool)&&SingleLot?ZoneLesson:-1;
        void DrawLesson(){
            int id=CurrentLesson;
            if(id<0||(lessonMask&(1<<id))!=0)return;
            if(id==StreetLesson&&anchor>=0)return;
            string text,detail;
            int step=0;
            if(id==BendLesson){
                step=firstPoint<0?0:bend<0?1:2;
                text=step==0?"Click clear ground to set the start.":step==1?"Click to one side to pull the curve.":"Click the far end to build the street.";
                detail=step==0?"Leave room on both sides for the bend.":step==1?"The street bends toward this point.":"Check the cost first. Right-click restarts.";
            }else if(id==ParkLesson){
                step=tracingPark?Min(2,outlinePoints.Count/2):anchor>=0?1:0;
                text=tracingPark?"Drag around open land, or click corners.":"Drag across empty lots to size the park.";
                detail=tracingPark?"Press Enter to close and design the park.":designGarden?"Release to design paths, gates and planting.":"Release to buy. Try Trace for a custom edge.";
            }else{
                text=id==StreetLesson?(straightOnly?"Drag a straight line from start to end.":"Hold and drag to draw roads around corners."):"Drag out a site along an existing street.";
                detail=id==StreetLesson?(straightOnly?"Hold Shift for a right angle. Release to build.":"Trace back to shorten. Release to build."):"Release to zone. Water and power help it grow.";
                step=anchor>=0?1:0;
            }
            float x=W*.5f-220,y=compactHud?98:147;
            Card(R(x,y,440,110),15);
            Txt(R(x+18,y+8,368,27),lessonTitle[id],14,Mint,true);
            if(Sym(R(x+396,y+7,33,33),24,"Dismiss this lesson"))RetireLesson(id);
            Txt(R(x+18,y+37,410,26),text,16,White,true);
            Txt(R(x+18,y+64,410,25),detail,14,Pearl);
            int count=id==BendLesson||tracingPark?3:2;
            for(int i=0;i<count;i++)Fill(R(x+18+405f*i/count,y+96,405f/count-4,3),i<=step?Mint:Line,1);
        }
    }
}
