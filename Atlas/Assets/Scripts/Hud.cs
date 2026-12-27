using System;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        static Color32 Solid(int hex, byte alpha=255)=>Geo.C(hex,alpha);
        static readonly int[] Colors={0x74efde,0xdde9ef,0x78d69a,0x6bbaff,0xffc468,0x8ad78a,0xffd366,0x62d7fe,0xbbafff,0xff858a,0xff9374,0x8de2f2};
        static Color32 Palette(int index,byte alpha=255)=>Solid(Colors[index],alpha);
        static string Signed(int val)=>(val>0?"+":"")+val.ToString("N0");
        static readonly Color32 Ink=Solid(0x102335,247),Soft=Solid(0x21394b),Muted=Solid(0xadc0cc),White=Solid(0xf6fbff),Mint=Solid(0x6dead2),Line=Solid(0xffffff,32),Rose=Solid(0xff9187),Gold=Solid(0xffcf69);
        static readonly string[] Layers={"Natural","Land use","Traffic","Power","Water","Land value","Pollution","Health care","Education","Park access"};
        static readonly string[] speeds={"Pause  /  Space","Normal speed","3× speed","8× speed"};
        static readonly string[] Hints={
            "Select a lot to inspect it. Drag to pan.",
            "Drag a road. Hold Shift to flip the bend. Bridges cost $150 per tile.",
            "Drag to zone homes within two lots of a street.",
            "Drag to zone stores and offices where people live.",
            "Drag to zone workshops. Leave a buffer around homes.",
            "Place four City parks in a 2 × 2 square for a fairground.",
            "Connect a power plant to the street network.",
            "Connect a water facility to the street network.",
            "Provide schools near family housing.",
            "Provide local health care.",
            "Drag over lots to clear them. Undo with ⌘Z."
        };
        Font normal,bold;
        GUIStyle label;
        readonly Rect[] hits=new Rect[32];
        int hitCount;
        float scale,W,H;
        Vector2 mouseUI;
        string tip;
        void InitHud(){
            normal=Resources.Load<Font>("Inter-Regular");
            bold=Resources.Load<Font>("Inter-SemiBold");
        }
        void DisposeHud(){Glyphs.Dispose();}
        bool OverHud(Vector3 p){
            var m=new Vector2(p.x,Screen.height-p.y)/Max(.1f,scale);
            for(int i=0;i<hitCount;i++)if(hits[i].Contains(m))return true;
            return false;
        }
        static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);
        void Fill(Rect r,Color c,float radius=0){
            if(Event.current.type!=EventType.Repaint)return;
            GUI.DrawTexture(r,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        }
        void Card(Rect r,float round=16){
            if(hitCount<hits.Length)hits[hitCount++]=r;
            Fill(R(r.x-3,r.y+2,r.width+6,r.height+6),Solid(0x06151f,24),round+3);
            Fill(R(r.x-1,r.y+1,r.width+2,r.height+3),Solid(0x06151f,56),round+1);
            Fill(r,Solid(0xd6edf6,125),round);
            Fill(R(r.x+1,r.y+1,r.width-2,r.height-2),Ink,round-1);
        }
        void Txt(Rect r,string s,float size,Color c,bool heavy=false,int align=0){
            if(Event.current.type!=EventType.Repaint)return;
            label.font=heavy?bold:normal;label.fontSize=RoundToInt(size);
            label.alignment=align==1?TextAnchor.MiddleCenter:align==2?TextAnchor.MiddleRight:TextAnchor.MiddleLeft;
            label.normal.textColor=c;GUI.Label(r,s,label);
        }
        void Icon(int icon,float cx,float cy,float d,Color c){
            if(Event.current.type==EventType.Repaint)GUI.DrawTexture(R(cx-d/2,cy-d/2,d,d),Glyphs.Get(icon),ScaleMode.StretchToFill,true,0,c,0,0);
        }
        bool Action(Rect r,string hint=null){
            if(!r.Contains(mouseUI))return false;
            if(hint!=null)tip=hint;
            if(Event.current.type!=EventType.MouseDown||Event.current.button!=0)return false;
            Event.current.Use();Click();return true;
        }
        bool Button(Rect r,string s,bool active=false){
            Fill(r,active?Mint:r.Contains(mouseUI)?Solid(0x365668):Soft,9);
            Txt(r,s,14,active?Ink:White,true,1);
            return Action(r);
        }
        bool Sym(Rect r,int icon,string hint,bool active=false){
            if(active||r.Contains(mouseUI))Fill(r,active?Mint:Soft,9);
            Icon(icon,r.center.x,r.center.y,20,active?Ink:White);
            return Action(r,hint);
        }
        void OnGUI(){
            if(sim==null||hideUI)return;
            if(label==null)label=new GUIStyle{clipping=TextClipping.Clip,richText=false};
            scale=Min(Screen.width/1440f,Screen.height/840f);
            scale=Min(2.5f,scale);
            W=Screen.width/scale;H=Screen.height/scale;
            Event original=null;
            if(diagnostic && hudTestClick.HasValue && Event.current.type==EventType.Layout){
                original=new Event(Event.current);
                Event.current=new Event{type=EventType.MouseDown,button=0,mousePosition=hudTestClick.Value*scale};
                hudTestClick=null;
            }
            mouseUI=diagnostic&&original==null?new Vector2(-100,-100):Event.current.mousePosition/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            hitCount=0;tip=null;
            if(!frozen){
                Header();
                Dock();
                Navigation();
                Demand();
                ProjectButton();
                if(panel!=Panel.None)Sidebar();
                if(ChooseType&&panel!=Panel.Layers)Picker(tool);
                if((tool!=0||panel==Panel.Buses)&&hover>=0&&!OverHud(Input.mousePosition)){
                    string hint=problem??(panel==Panel.Buses?(Array.IndexOf(buses.Lines[busIndex].stops,hover)>=0?"Remove stop":"Add stop   $250"):tool==11&&bend<0?CurveHint:tool==10?(pointerBuilding.feature!=null || tiles[hover].infill?"Demolish building":"Clear "+brush.Count+(brush.Count==1?" lot":" lots")):("$"+price.ToString("N0")+(brush.Count>1?"   /   "+brush.Count+" lots":"")));
                    float tw=Max(92,hint.Length*8.1f+25);
                    Rect r=R(Clamp(mouseUI.x+20,12,W-tw-10),Clamp(mouseUI.y+22,90,H-156),tw,34);
                    Fill(r,Ink,9);Txt(r,hint,14,problem!=null?Rose:Mint,true,1);
                }
                if(tip!=null){
                    float w=Clamp(tip.Length*7.65f+32,88,575);
                    Rect r=R(Clamp(mouseUI.x-w*.5f,12,W-w-12),mouseUI.y<100?93:Min(H-153,mouseUI.y-53),w,36);
                    Fill(r,Ink,10);Txt(r,tip,13,White,true,1);
                }
                if(Time.unscaledTime<noticeEnd){
                    float w=Max(180,notice.Length*8+36);
                    Rect r=R((W-w)*.5f,99,w,40);
                    Fill(r,Ink,20);Txt(r,notice,14,White,true,1);
                }
            }else{
                Fill(R(0,0,W,H),Solid(0x051624,135));
                if(preparing!=0){
                    var box=R((W-412)/2,(H-114)/2,412,114);
                    Card(box);Txt(R(box.x,box.y+20,412,40),"Loading "+Regions[preparing-5],23,White,true,1);
                    Txt(R(box.x,box.y+60,412,28),"Building the city and its transit network…",14,Mint,true,1);
                }else Modal();
            }
            GUI.matrix=Matrix4x4.identity;
            if(original!=null)Event.current=original;
        }

        void Header(){
            Card(R(22,20,379,66));
            Icon(11,58,53,38,Mint);
            Txt(R(91,30,136,24),city,city.Length>11?16:20,White,true);
            int d=wallet.Day;
            Txt(R(92,53,121,21),$"{1+d%30:00} {Months[d/30%12]} {2026+d/360}",13,Muted,true);
            Icon(12,214,52,17,Muted);
            if(Action(R(24,21,208,64),"City menu  /  Esc"))Open(Panel.City);
            Fill(R(236,35,1,36),Line);

            for(int i=0;i<=3;i++){
                if(Sym(R(247+36*i,36,34,34),13+i,speeds[i],rate==i))SetSpeed(i);
            }
            QuickMenu();
            var s=sim.Stats;
            float x=W-530;
            Card(R(x,20,508,66));
            void Metric(float left,int icon,Color c,string top,string bottom,Color sub){
                Icon(icon,x+left+28,53,26,c);
                Txt(R(x+left+51,30,133,24),top,18,White,true);
                Txt(R(x+left+51,54,133,19),bottom,12,sub,true);
            }
            Metric(3,20,Mint,"$"+wallet.Money.ToString("N0"),(s.Net>=0?"+$":"−$")+Abs(s.Net).ToString("N0")+" / mo",s.Net>=0?Mint:Rose);
            Metric(184,19,Palette(3),s.Population.ToString("N0"),"Population",Muted);
            Metric(331,18,Gold,s.Happiness+"%","Happiness",Muted);
            Fill(R(x+183,35,1,36),Line);Fill(R(x+331,35,1,36),Line);
            if(Action(R(x,20,183,66),"Treasury & taxes  /  T"))Open(Panel.Budget);
            if(Action(R(x+184,20,265,66),"Open city statistics  /  C"))Open(Panel.Census);
            if(Sym(R(x+458,34,38,38),25,"How to play  /  F1"))Open(Panel.Help);
        }
        static readonly int[] ToolsInDock={0,1,11,2,3,4,5,6,7,8,9,10};
        void Dock(){
            float x=(W-886)*.5f,y=H-114;
            Card(R(x,y,886,92),21);
            float u=x+11;
            foreach(int i in ToolsInDock){
                if(i==2||i==5||i==10){Fill(R(u+5,y+21,1,50),Line);u+=12;}
                var r=R(u+2,y+9,65,74);
                bool active=(panel==Panel.Site?replacement:tool)==i;
                if(active||r.Contains(mouseUI))Fill(r,active?Solid(0x28515c):Soft,13);
                var c=Palette(i);
                Icon(i==11?32:i,u+34.5f,y+36,30,c);
                Txt(R(u,y+53,69,22),Names[i],12,active?Mint:White,true,1);
                if(active)Fill(R(u+22,y+79,25,3),Mint,2);
                string shortcut=i==10?"B":i==11?"R":i.ToString();
                int cost=i==0||i==10?0:i==11?30:Catalog.Price(new Tile{kind=(Kind)i,design=design[i],income=tier[i]});
                if(Action(r,Names[i]+"  ["+shortcut+"]"+(cost>0?"    $"+cost.ToString("N0")+" per lot":"")))PickTool(tool==i?0:i);
                u+=69;
            }
            if(tool!=0||layer!=Layer.Natural){
                string msg=tool==10 && RealRegion.Active?"Click one building to demolish it. Undo with ⌘Z.":tool==11?CurveHint+"     /     Right-click to restart":layer==Layer.Natural?Hints[tool]:Layers[(int)layer]+"   ·   "+(layer==Layer.Zones?"Colors show land use":"Green is good, red needs attention")+"   /   Esc to exit";
                float w=Min(680,msg.Length*7.5f+44);
                var r=R((W-w)/2,y-49,w,38);Fill(r,Ink,13);Txt(r,msg,13,White,true,1);
            }
        }
        void Demand(){
            float x=W-211,y=H-114;Card(R(x,y,189,92));
            Txt(R(x+17,y+10,120,20),"Demand",14,White,true);
            var s=sim.Stats;
            for(int i=0;i<3;i++){
                Color c=Palette(i+2);
                int v=i==0?s.ResidentialDemand:i==1?s.CommercialDemand:s.IndustrialDemand;
                Icon(i+2,x+24,y+41+i*17,15,c);
                float yy=y+38+i*17;
                Fill(R(x+40,yy,98,6),Solid(0x3b5361),3);
                Fill(R(x+40,yy,Max(2,v*.98f),6),c,3);
                Txt(R(x+139,yy-7,35,19),v+"%",11,c,true,2);
            }
            if(Action(R(x,y,189,92),"Higher demand encourages construction"))Open(Panel.Census);
        }
        void Navigation(){
            float x=22,y=H-181;
            if(RealRegion.Active){
                var info=R(22,H-268,418,25);
                Card(info,7);
                Txt(info,"OpenFreeMap    © OpenMapTiles    © OpenStreetMap contributors    ·    ODbL",11,White,true,1);
                if(Action(info,"View map sources and open data license"))Open(Panel.Sources);
            }
            Card(R(x,y,159,159),16);
            Rect map=R(x+8,y+8,143,143);
            GUI.DrawTexture(map,minimap,ScaleMode.StretchToFill,true,0,Color.white,0,9);
            var p=map.min+new Vector2(focus.x/(16*Grid.N),1-focus.z/(16*Grid.N))*map.width;
            p.x=Clamp(p.x,map.x+5,map.xMax-5);p.y=Clamp(p.y,map.y+5,map.yMax-5);
            Fill(R(p.x-6,p.y-6,12,12),White,6);Fill(R(p.x-3.7f,p.y-3.7f,7.4f,7.4f),Ink,4);
            if(Action(map,"Click to move the camera")){
                goal=new Vector3((mouseUI.x-map.x)/143*Grid.N*16,7,(map.yMax-mouseUI.y)/143*Grid.N*16);
                if(goalDistance>1750){goalDistance=480;goalTilt=42;}
            }
            x+=168;
            Card(R(x,H-114,45,92),13);
            if(Sym(R(x+4,H-110,37,40),21,"Map layers  /  Tab",panel==Panel.Layers||layer!=Layer.Natural))Open(Panel.Layers);
            if(Sym(R(x+4,H-68,37,40),26,"Undo construction  /  Ctrl or Cmd + Z"))UndoEdit();
            if(panel!=Panel.None && panel!=Panel.Layers)return;
            x=W-69;y=H-322;
            Card(R(x,y,47,191),17);
            var pivot=new Vector3(x+23.5f,y+28,0);
            GUI.matrix=GUI.matrix * Matrix4x4.Translate(pivot)*Matrix4x4.Rotate(Quaternion.Euler(0,0,-angle))*Matrix4x4.Translate(-pivot);
            Icon(27,x+23.5f,y+28,24,Mint);
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            if(Action(R(x,y,47,50),"Return downtown  /  H"))Home();
            Fill(R(x+9,y+52,29,1),Line);
            if(Sym(R(x+4,y+58,39,39),22,"Zoom in"))goalDistance=Max(33,goalDistance*.77f);
            if(Sym(R(x+4,y+98,39,39),23,"Zoom out"))goalDistance=Min(14000,goalDistance*1.3f);
            Fill(R(x+9,y+141,29,1),Line);
            Icon(clock>=8&&clock<16?17:clock>=16&&clock<19?31:29,x+23.5f,y+165,23,Gold);
            if(Action(R(x,y+142,47,47),"Change time of day  /  N"))LightMode();
        }

        void Sidebar(){
            float x=panel==Panel.Layers?22:W-373,y=100;
            if(panel==Panel.Site){SitePanel(x,y);return;}
            if(panel==Panel.ConfirmClear){ConfirmPanel(x,y);return;}
            if(panel==Panel.Projects){ProjectSheet(x,y);return;}
            if(panel==Panel.Study){StudySheet(x,y);return;}
            if(panel==Panel.Rail){RailPanel();return;}
            if(panel==Panel.Buses||panel==Panel.People||panel==Panel.Person){Community(x,y);return;}
            bool inspect=panel==Panel.Inspect;
            var active=panel;
            float ht=active==Panel.Layers?434:active==Panel.Budget?538:active==Panel.Census?557:active==Panel.Goals?551:inspect&&inspectedBuilding.monument?209:536;
            Card(R(x,y,351,ht));
            var t=tiles[Max(selected,0)];
            bool monument=inspect && inspectedBuilding.monument;
            var principal=inspect && RealRegion.Active && t.mapped && view.heights[selected]>0 && !monument
                ? RealRegion.Current.Principal(selected):null;
            var use=inspect && !monument ? inspectedBuilding.feature??principal:null;
            bool shared=use!=null && principal!=null && use!=principal && (use.parts==null || use.parts!=principal.parts);
            string heading=active==Panel.Goals?"City goals":active==Panel.Layers?"Map layers":active==Panel.Census?"City statistics":active==Panel.Budget?"City budget":monument?LandmarkName:use!=null?UseTitle(use):IsLandmark(selected)&&!RealRegion.Active?LandmarkName: view.fair.Has(Max(selected,0))?"Fairground":t.kind!=Kind.Empty?Names[(int)t.kind]:t.land==Land.Plain?"Vacant land":t.land==Land.Sea?"Waterfront":"Highlands";
            int icon=active==Panel.Goals?11:active==Panel.Layers?21:active==Panel.Census?28:active==Panel.Budget?20:(int)(use?.useKind??t.kind);
            Icon(icon,x+32,y+32,24,inspect?Palette((int)t.kind):Mint);
            Txt(R(x+54,y+15,233,34),heading,19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            Fill(R(x+21,y+61,309,1),Line);
            x+=22;y+=76;
            void Row(string k,string v,Color? color=null){
                Txt(R(x,y,190,24),k,14,Muted);
                Txt(R(x+139,y,166,24),v,14,color??White,true,2);y+=29;
            }
            void Rule(){Fill(R(x,y+6,306,1),Line);y+=20;}
            void Bar(string metric,int current,int cap,Color color){
                Row(metric,current.ToString("N0")+" / "+cap.ToString("N0"));
                Fill(R(x,y,306,6),Solid(0x395366),3);
                if(cap>0)Fill(R(x,y,306*Clamp01(current/(float)cap),6),current>cap?Rose:color,3);
                y+=17;
            }
            var s=sim.Stats;
            if(active==Panel.Layers){
                for(int i=0;i<Layers.Length;i++){
                    Rect r=R(x-6,y-3,319,32);
                    bool here=(int)layer==i;
                    if(here||r.Contains(mouseUI))Fill(r,here?Solid(0x245057):Soft,8);
                    Txt(R(x+9,y,256,26),Layers[i],14,here?Mint:White,here);
                    Fill(R(x+286,y+7,11,11),here?Mint:Line,6);
                    if(Action(r)){layer=(Layer)i;RefreshMap();}
                    y+=34;
                }
            }else if(active==Panel.Budget){
                Row("Treasury","$"+wallet.Money.ToString("N0"));
                Row("Taxes & transit fares","+$"+s.Income.ToString("N0"),Mint);
                Row("Networks & services","−$"+(s.Expenses-s.Policies).ToString("N0"),Rose);
                Row("Policy spending",s.Policies==0?"$0":"−$"+s.Policies.ToString("N0"),s.Policies==0?White:Rose);
                Rule();
                Row("Monthly balance",(s.Net>=0?"+$":"−$")+Abs(s.Net).ToString("N0"),s.Net>=0?Mint:Rose);
                Rule();
                Txt(R(x,y,140,34),"Tax rate",16,White,true);
                Txt(R(x+183,y,84,34),wallet.Tax+"%",18,Gold,true,1);
                if(Button(R(x+148,y,38,34),"−")){wallet.Tax=Max(0,wallet.Tax-1);sim.Refresh();RefreshMap();}
                if(Button(R(x+268,y,38,34),"+")){wallet.Tax=Min(20,wallet.Tax+1);sim.Refresh();RefreshMap();}
                y+=47;
                Fill(R(x,y,306,6),Soft,3);Fill(R(x,y,306*wallet.Tax/20f,6),Gold,3);
                y+=20;
                Txt(R(x,y,313,24),"High taxes reduce demand and happiness.",13,Muted);
                y+=29;
                Rule();
                void Policy(string name,string desc,int cost,ref bool funded){
                    var r=R(x-4,y,315,47);
                    if(r.Contains(mouseUI))Fill(r,Soft,9);
                    Txt(R(x+5,y,170,22),name,14,White,true);
                    Txt(R(x+160,y,89,22),"$"+cost.ToString("N0")+" / mo",12,Gold,true,2);
                    Txt(R(x+5,y+21,267,21),desc,12,Muted);
                    Fill(R(x+264,y+12,40,22),funded?Mint:Solid(0x4c6071),11);
                    Fill(R(x+(funded?285:267),y+15,16,16),funded?Ink:White,8);
                    if(Action(r)){funded=!funded;sim.Refresh();RefreshMap();}
                    y+=51;
                }
                var state=wallet;
                Policy("Transit passes","Free buses and fewer car trips.",s.TransitCost,ref state.TransitPass);
                Policy("Factory filters","Cut industrial emissions by about half.",s.FilterCost,ref state.Filters);
                Policy("Outreach","Extend clinics and schools by five lots.",s.OutreachCost,ref state.Outreach);
            }else if(active==Panel.Census){
                Row("Residents",s.Population.ToString("N0"));
                Row("Last month",Signed(s.PopulationChange),s.PopulationChange<0?Rose:Mint);
                Row("Jobs filled",s.Employed.ToString("N0")+" / "+s.Jobs.ToString("N0"));
                Row("Health coverage",s.HealthCoverage+"%");
                Row("Schools",s.EducationCoverage+"%");
                Row("Parks",s.ParkCoverage+"%");
                Row("Traffic",s.Traffic+"%");
                Row("Pollution",s.Pollution+"%");
                Rule();
                Bar("Electricity",s.PowerUsed,s.PowerCapacity,Gold);
                Bar("Water",s.WaterUsed,s.WaterCapacity,Palette(7));
                Row("No road access",s.Disconnected+" lots",s.Disconnected==0?Mint:Rose);
                Row("Missing utilities",s.Unserved+" lots",s.Unserved==0?Mint:Rose);
                y+=12;
                if(Button(R(x,y,306,38),"View city goals   /   G",true))Open(Panel.Goals);
            }else if(active==Panel.Goals){
                Goals(x,y);
            }else if(inspect){
                if(monument){
                    Row("Type","Protected landmark",Gold);
                    Row("City",city,Mint);
                    Rule();
                    Txt(R(x,y,309,28),"This landmark cannot be demolished.",14,Muted);
                    return;
                }
                if(RealRegion.Active&&t.mapped){
                    string street=RealRegion.Current.Street(selected);
                    Txt(R(x,y,306,24),street??"Mapped parcel   /   "+city,14,Mint,true);y+=29;
                }else Row("Lot",(selected%Grid.N+1)+"  /  "+(selected/Grid.N+1));
                if(t.mapped&&RealRegion.Active&&view.heights[selected]>0){
                    float height=inspectedBuilding.feature?.height??view.heights[selected];
                    if(inspectedBuilding.feature?.parts!=null)
                        foreach(var part in inspectedBuilding.feature.parts)
                            if(part.site==null && tiles[part.tile].mapped)height=Max(height,part.height);
                    Row("Mapped height",RoundToInt(height)+" m",Gold);
                }
                else if((int)t.kind>=2&&!IsLandmark(selected))Row("Design",Catalog.Choice(t.kind,t.design)+(Grid.Zoned(t.kind)?"  ·  "+Catalog.Tier(t.kind,t.income):""),Gold);
                if(t.build>0){
                    Row(Catalog.Phase(t),t.build+" days left",Gold);
                    Fill(R(x,y,306,6),Soft,3);Fill(R(x,y,Max(2,3.06f*Catalog.Progress(t)),6),Gold,3);y+=17;
                }
                if(use!=null){
                    Row("Use based on",UseSource(use),Mint);
                    if(shared)Row("Shared lot",UseTitle(principal),Gold);
                    else if(Grid.Zoned(t.kind))Row(t.kind==Kind.Homes?"Lot residents":"Lot jobs filled",t.people+" / "+Catalog.Capacity(t));
                    else Row("Service radius",Catalog.Radius(t)+" lots");
                }else if(Grid.Zoned(t.kind)){
                    Row("Level / potential",t.level+" / "+t.potential,Mint);
                    Row(t.kind==Kind.Homes?"Residents":"Filled jobs",t.people+" / "+Catalog.Capacity(t));
                }else if(t.kind==Kind.Power||t.kind==Kind.Water)Row("Output",t.connected&&t.build==0?Catalog.Supply(t).ToString("N0"):"Offline");
                else if(t.kind!=Kind.Empty)Row("Monthly upkeep","$"+Catalog.Upkeep(t));
                Row("Land value",t.value+" / 100");
                Row("Traffic",t.traffic+"%");
                Row("Pollution",t.pollution+"%");
                if(t.kind!=Kind.Empty)Row("Happiness",t.mood+"%");
                Rule();
                string[] names={"Road","Power","Water","Park","School","Clinic"};
                bool[] ok={t.connected,t.power,t.water,t.park,t.education,t.health};
                for(int j=0;j<6;j++){
                    Rect r=R(x+j%3*104,y+j/3*34,98,28);
                    Fill(r,ok[j]?Solid(0x214b49):Soft,7);
                    Txt(r,names[j],13,ok[j]?Mint:Muted,true,1);
                }
                string status=t.build>0?"Opens once construction is complete.":!t.connected?"Connect a road within two lots.":!t.power?"This road network needs power.":!t.water?"This road network needs water.":t.level==0&&Grid.Zoned(t.kind)?"Waiting for demand and construction.":"Connected to city services.";
                Txt(R(x,y+76,310,28),status,13,Muted);
                bool demolish=MayDemolish;
                float actionWidth=demolish?170:306;
                if(demolish && Danger(R(x+178,y+114,128,39),"Demolish")){panel=Panel.ConfirmClear;return;}
                if(!shared&&Grid.Zoned(t.kind)&&t.people>0&&Button(R(x,y+114,actionWidth,39),t.kind==Kind.Homes?"Meet residents":"Meet workers",true))ShowPerson(selected,0);
                if(!shared&&(t.build>0||Grid.Zoned(t.kind)&&t.level==0)&&Button(R(x,y+114,actionWidth,39),t.build>0?"Watch construction":"Check development",true))Watch(selected);
                if(t.kind==Kind.Road&&Button(R(x,y+114,306,39),"Plan bus lines",true))Open(Panel.Buses);
            }
        }
        void Modal(){
            bool menu=panel==Panel.City,help=panel==Panel.Help;
            if(panel==Panel.Sources){Sources();return;}
            if(panel==Panel.New){CityPicker();return;}
            bool legacy=menu&&HasLegacy;
            float width=help?555:429,height=help?641:menu?legacy?567:527:238;
            float x=(W-width)/2,y=(H-height)/2;
            Card(R(x,y,width,height),23);
            string title=menu?"Tidehaven":help?"How to play":panel==Panel.New?"Start a new city?":panel==Panel.Quit?"Leave the city?":"Load saved city?";
            Icon(menu?11:help?25:0,x+43,y+44,30,Mint);
            Txt(R(x+70,y+20,width-155,47),title,23,White,true);
            if(Sym(R(x+width-58,y+24,37,37),24,"Close")){Close();return;}
            Fill(R(x+27,y+83,width-54,1),Line);
            x+=28;y+=104;width-=56;
            if(menu){
                if(Button(R(x,y,width,44),"Resume "+city,true))Close();
                if(Button(R(x,y+54,width,42),"Save city"))Save();
                if(Button(R(x,y+106,width/2-5,42),"Load save"))Open(Panel.Load);
                if(Button(R(x+width/2+5,y+106,width/2-5,42),"Restore autosave"))Open(Panel.Restore);
                if(Button(R(x,y+158,width,42),"New city   /   World cities & empty maps"))Open(Panel.New);
                if(Button(R(x,y+210,width/2-5,42),"City goals"))Open(Panel.Goals);
                if(Button(R(x+width/2+5,y+210,width/2-5,42),"How to play"))Open(Panel.Help);
                if(Button(R(x,y+265,width/2-5,38),quick?"Detail  ·  Fast":"Detail  ·  High")){
                    quick=!quick;view.quality=!quick;QualitySettings.antiAliasing=quick?2:4;
                }
                if(Button(R(x+width/2+5,y+265,width/2-5,38),cycle?"Day cycle  ·  On":"Day cycle  ·  Off"))cycle=!cycle;
                if(Button(R(x,y+313,width/2-5,38),quiet?"Sound  ·  Off":"Sound  ·  On"))quiet=!quiet;
                if(Button(R(x+width/2+5,y+313,width/2-5,38),"Quit game"))Open(Panel.Quit);
                if(legacy&&Button(R(x,y+360,width,34),"Import earlier Tidehaven save"))Open(Panel.Legacy);
                Txt(R(x,y+(legacy?399:362),width,28),"Esc to return    /    Autosaves every 3 minutes",12,Muted,false,1);
            }else if(help){
                void Guide(int i,string name,string a,string b){
                    Icon(i,x+17,y+15,24,Palette(i));
                    Txt(R(x+42,y,448,28),name,16,White,true);
                    Txt(R(x+42,y+28,458,21),a,14,Muted);
                    Txt(R(x+42,y+49,458,21),b,14,Muted);y+=85;
                }
                Guide(1,"Lay out streets","Drag roads or press R and click start, bend, then end.","Roads carry power and water. Cross the bay to build a bridge.");
                Guide(6,"Add power and water","Choose a power plant and water supply. Wait for construction.","Every building must be within two lots of a road.");
                Guide(2,"Zone a neighborhood","Pick a building and income level. Drag to zone. Press Space","to run time. Keep factories away from homes to limit pollution.");
                Guide(3,"Run buses and meet residents","Press V and click two or more street tiles on the same line.","L opens rail. P shows resident trips. M reveals the full region.");
                Guide(0,"Explore and manage","Drag to pan, right-drag to orbit and scroll to zoom. Click a lot","to inspect it. Open the treasury to set taxes or Tab for maps.");
                Txt(R(x,y,width,24),"J  Projects     B  Bulldoze     H  Home     N  Light     F2  Hide HUD",13,Mint,true,1);
                if(Button(R(x,y+46,width,43),"Back to the city",true))Close();
            }else{
                bool can=panel==Panel.Quit||panel==Panel.Legacy&&HasLegacy||File.Exists(FileName(panel==Panel.Restore))||File.Exists(FileName(panel==Panel.Restore)+".bak");
                Txt(R(x,y,width,38),can?"Any unsaved progress will be lost.":"No saved city found in this slot.",15,Muted);
                if(Button(R(x,y+60,width/2-5,44),"Cancel")){Close();return;}
                if(can&&Button(R(x+width/2+5,y+60,width/2-5,44),panel==Panel.New?"Start city":panel==Panel.Quit?"Quit":"Load",true)){
                    if(panel==Panel.Quit)Application.Quit();
                    else LoadCity(panel==Panel.Restore,panel==Panel.Legacy);
                }
            }
        }
    }
}
