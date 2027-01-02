using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Keep the existing detail sheet, including the service budget and floor shortcuts.
        enum ProfilePage { Facts, Summary, Architecture, Studio }
        ProfilePage profile;
        BuildingStyle draftStyle,copiedStyle;
        byte draftFinish{get=>draftStyle.finish;set=>draftStyle.finish=value;}
        bool compareStyle;
        static bool CanStyle(Tile t)=>Architecture.StreetKit&&!t.mapped && t.build==0 && !Catalog.ForSale(t) &&
            !Architecture.RegionalHome(t,Bay.World) && (Zoned(t.kind)||t.kind==Kind.School||t.kind==Kind.Clinic);
        int finishLot=-1,compareLot=-1;
        int finishTurns;
        bool Styling=>panel==Panel.Inspect&&profile==ProfilePage.Architecture&&
            selected>=0&&selected==finishLot&&detail<0&&CanEdit(selected)&&CanStyle(tiles[selected]);
        static readonly string[] WallNames={"Auto","Limestone","Clay","Ash","Sand","Umber","Chalk"};
        static readonly string[] FrameNames={"Auto","Pine","Oxide","Slate","Bronze","Marine"};
        static readonly string[] RoofNames={"Auto","Solar","Gravel","Garden","Hip"};
        static readonly string[] FloorNames={"Auto","Ribbon","Piers","Frames"};
        static readonly int[] WallColors={0x30504b,0xe1d5bf,0xab7058,0xbbb9aa,0xd6b88f,0x95897f,0xd6dbd6};
        static readonly int[] FrameColors={0x30504b,0x28534e,0x824a39,0x354252,0x746049,0x476873};

        void ResetProfile(){
            EndPhoto();
            finishBrush=null;finishDrag=false;
            profile=ProfilePage.Facts;
            finishTurns=0;
            finishLot=-1;compareStyle=false;draftStyle=default;
        }
        void RefreshFinish(){
            if(photoPart!=null&&(panel!=Panel.Inspect||(profile!=ProfilePage.Architecture&&profile!=ProfilePage.Studio)||detail>=0||selected!=photoPart.tile))EndPhoto();
            if(Editing)return;
            if(Styling&&finishBrush!=null&&!compareStyle){view.ShowFinishes(finishBrush);return;}
            if(!Styling||compareStyle||tiles[selected].style.Key==draftStyle.Key){view.ClearDraft();return;}
            view.ShowStyle(selected,draftStyle);
        }
        void ApplyFinish(){
            if(!Styling)return;
            byte before=tiles[selected].finish;
            if(tiles[selected].style.Key==draftStyle.Key)return;
            // Undo of paint must never restore old tenants, jobs or service levels.
            Record(new Edit{paintLot=selected,paintFront=tiles[selected].keepFront,paintBefore=before,bandsBefore=tiles[selected].facade});
            sim.Restyle(selected,draftStyle);
            view.ClearDraft();view.Changed();ResetProfile();Preview();Notify("Building appearance updated");
        }
        void Swatches(float x,float y,int shift,int mask,string label,string[] names,int[] colors){
            int index=(draftFinish>>shift)&mask;
            Txt(R(x,y,130,26),label,14,White,true);
            Txt(R(x+124,y,178,26),names[index],14,Pearl,true,2);
            for(int i=0;i<names.Length;i++){
                var r=R(x+44*i,y+31,39,39);
                bool active=index==i;
                Fill(r,Solid(colors[i]),6);
                if(i==0)Txt(r,"Auto",11,White,true,1);
                if(active||r.Contains(mouseUI))Outline(r,active?Gold:White,6);
                if(active)Fill(R(r.x+5,r.yMax+4,29,3),Gold,1);
                if(Action(r,names[i]))draftFinish=(byte)((draftFinish&~(mask<<shift))|(i<<shift));
            }
        }
        void SiteMetric(float x,float y,string name,string value,Color color){
            Txt(R(x,y,149,31),name,14,Pearl);
            Txt(R(x+145,y,161,31),value,14,color,true,2);
        }
        string ShellName(int id,Tile t){
            if(IsLandmark(id))return LandmarkName;
            if(t.mapped)return city+"   ·   Surveyed outline";
            if(Architecture.RegionalHome(t,Bay.World))return city+"   ·   Regional housing";
            if(Catalog.Mixed(t))return "Shophouse   ·   Two uses";
            if(t.parcel.Active)return "Parcel   ·   "+t.LandSize;
            if(t.wings.HandDrawn)return "Hand-drawn building";
            if(t.wings.Custom)return "Site plan   ·   "+t.wings.Count+" wings";
            if(Architecture.CanFinish(t)&&Architecture.Civic(t))return t.kind==Kind.School?"School campus":"Medical centre";
            if(t.kind==Kind.Homes&&Architecture.CanFinish(t)&&!Architecture.CustomModel(t)&&Architecture.InteriorModelLevel(t)<=2)return "Garden house";
            if(Architecture.CanFinish(t))return t.kind==Kind.Industry?"Loading bays":Catalog.Office(t)?"Office frontage":t.kind==Kind.Homes?"Apartment bays":"Street frontage";
            return LotTitle(id);
        }
        string DevelopmentText(int id,Tile t){
            var growth=sim.NextLevel(id,out int local);
            return growth switch{
                Growth.Renewal=>StageLabel(t),
                Growth.Limit=>GrowthReason(id,t),
                Growth.Access=>"Restore road and utility connections",
                Growth.Reserve=>"Add spare power or water capacity",
                Growth.Mood=>"Mood "+t.mood+"%   ·   Needs 60%",
                Growth.Demand=>"Local demand "+local+"%   ·   Needs 30%",
                Growth.Occupancy=>"Needs 70% occupancy to grow",
                Growth.Return=>$"Another level would earn {Max(0,sim.UpgradeFor(id,local).Return)}% of its cost",
                _=>$"Another level would earn {sim.UpgradeFor(id,local).Return}% of its cost"
            };
        }
        void SummaryBody(float x,float y,Tile t){
            var box=Footprint.At(selected,t);
            SiteMetric(x,y,"Address",Location(selected),White);
            SiteMetric(x,y+32,"Height",RoundToInt(view.heights[selected])+" m",Gold);
            SiteMetric(x,y+64,"Use",Names[(int)t.kind],White);
            bool zoned=Zoned(t.kind);
            bool home=t.kind==Kind.Homes;
            if(zoned)SiteMetric(x,y+96,home?"Residents":"Filled jobs",t.people+" / "+Catalog.Capacity(t),White);
            else SiteMetric(x,y+96,"Monthly upkeep","$"+Catalog.Upkeep(t),White);
            if(Catalog.Mixed(t))SiteMetric(x,y+128,"Shop employees",t.jobs+" / "+Catalog.JobCapacity(t),White);
            else if(!t.mapped)SiteMetric(x,y+128,"Land",t.parcel.Active?t.LandSize:box.Width*16+" × "+box.Depth*16+" m",White);
            else SiteMetric(x,y+128,"Land value",t.value+" / 100",White);
            Fill(R(x,y+168,306,1),Line);
            for(int i=0;i<3;i++){
                bool ok=Covered(t,i);
                if(LotTab(R(x+i*104,y+183,97,35),LocalViews[i]+(ok?"  ✓":"  !"),!ok,"Inspect local "+LocalViews[i].ToLowerInvariant())){
                    LocalView(i);return;
                }
            }
            string status=t.build>0&&!NeedsStreet(t)?t.build+" construction days remaining":!t.connected?(t.parcel.Active?"Restore the frontage road":t.kind==Kind.Homes?"Build a street along the property edge":"Connect to a road within two lots"):
                !t.power?"Local power supply is short":!t.water?"Local water supply is short":zoned&&!t.mapped?DevelopmentText(selected,t):"Connected to local services";
            if(zoned&&!t.mapped)status=CardReason(selected,t,sim.Report(selected)).title;
            if(zoned&&t.distress>0){
                bool easing=t.connected&&t.water&&t.power&&t.mood>=22&&t.declineCause!=Viability.NoTenant;
                string cause=t.declineCause==1?"Access":t.declineCause==2?"Power":t.declineCause==3?"Water":t.declineCause==Viability.NoTenant?"No tenant":"Mood";
                status=easing?$"Recovering   ·   {(t.distress+1)/2} good days to clear":$"{cause}   ·   {Max(1,wallet.Day-t.declineSince+1)} days   ·   Risk {t.distress}/75";
                if(R(x,y+228,306,32).Contains(mouseUI))tip="Reconnect utilities and keep mood at 22 or higher to lower risk by 2 per day.";
            }
            Txt(R(x,y+228,306,32),status,14,t.connected&&t.power&&t.water&&t.distress==0?Mint:Gold,true);
            if(Button(R(x,y+269,148,36),"Locate"))GoToLot(selected,Max(96,view.heights[selected]*2));
            if(Button(R(x+158,y+269,148,36),compareLot==selected?"Unpin":"Pin to compare",compareLot==selected))
                compareLot=compareLot==selected?-1:selected;
            if(compareLot>=0&&compareLot!=selected&&tiles[compareLot].kind>=Kind.Homes){
                var other=tiles[compareLot];
                SiteMetric(x,y+316,"Pinned "+Location(compareLot),Names[(int)other.kind],Gold);
                string constraints=LotConstraints(other,compareLot);
                if(constraints=="")SiteMetric(x,y+347,"Height  /  Value",RoundToInt(view.heights[compareLot])+" m  /  "+other.value,White);
                else Txt(R(x,y+347,306,30),constraints,14,Gold,true);
                if(Button(R(x,y+388,306,36),"Go to pinned building")){
                    int prior=selected;InspectLot(compareLot);compareLot=prior;
                    if(panel==Panel.Inspect){profile=ProfilePage.Summary;GoToLot(selected);}
                }
            }else if(CanOpenFloor())FloorShortcut(x-22,y+320);
        }

        void FloorStyles(float x,float y,Tile t){
            int seed=StyleSeed(selected%N,selected/N);
            int levels=Architecture.CustomModel(t)?Architecture.Storeys(t):FloorPlan.CompactPlate(t,seed).floors;
            Txt(R(x,y,120,23),"Roof",14,White,true);
            Txt(R(x+130,y,173,23),levels+(levels==1?" floor":" floors"),13,Pearl,true,2);
            y+=27;
            Fill(R(x,y,306,33),Recess,7);
            for(int i=0;i<RoofNames.Length;i++){
                if(LotTab(R(x+2+i*60.4f,y+2,60,29),RoofNames[i],draftStyle.roof==(RoofStyle)i))
                    draftStyle.roof=(RoofStyle)i;
            }
            y+=40;
            Facade Band(string name,Facade value,int minimum){
                Txt(R(x,y,64,32),name,13,Pearl,true);
                Fill(R(x+61,y,245,32),Recess,7);
                if(levels<minimum)Txt(R(x+66,y,235,32),"Available from "+minimum+" floors",12,Muted,false,1);
                else for(int i=0;i<FloorNames.Length;i++){
                    if(LotTab(R(x+63+i*60.3f,y+2,60,28),FloorNames[i],value==(Facade)i))value=(Facade)i;
                }
                y+=36;
                return value;
            }
            draftStyle.top=Band("Top",draftStyle.top,2);
            draftStyle.middle=Band("Middle",draftStyle.middle,3);
            draftStyle.ground=Band("Ground",draftStyle.ground,1);
        }

        void FinishPreview(float x,float y,Tile t){
            if(!compareStyle)t=t.Finished(draftStyle);
            LotCard(R(x,y,351,148));
            Fill(R(x+12,y+11,133,126),Recess,8);
            if(Event.current.type==EventType.Repaint){
                var picture=cards.Study(t,finishTurns,StyleSeed(selected%N,selected/N),map:tiles);
                GUI.DrawTexture(R(x+16,y+14,125,120),picture,ScaleMode.ScaleToFit,true);
            }
            string kit=cards.StudyKit;
            Txt(R(x+159,y+11,180,22),kit!=null?"MODULAR MODEL":"LOCAL MODEL",11,Gold,true);
            Txt(R(x+159,y+38,187,24),kit??(t.wings.Custom?"Custom wings":"Custom geometry"),14,White,true);
            string info=(t.style.bands&63)!=0?(t.style.roof!=RoofStyle.Auto?"Roof and windows":"Custom window layout"):
                t.style.roof!=RoofStyle.Auto?"Custom roof profile":kit!=null?"Wall and trim finishes":"Original architecture";
            Txt(R(x+159,y+63,184,18),cards.StudyReason??info,12,Pearl);
            if((t.style.bands&63)!=0||t.style.roof!=RoofStyle.Auto)Txt(R(x+159,y+80,184,17),info,11,Muted);
            if(Sym(R(x+158,y+99,42,32),26,"Turn left"))finishTurns=(finishTurns+7)%8;
            if(Sym(R(x+207,y+99,42,32),36,"Turn right"))finishTurns=(finishTurns+1)%8;
            if(LotTab(R(x+256,y+99,80,32),"Front"))finishTurns=0;
        }

        bool ProfileSheet(float x,float y){
            if(selected<0||tiles[selected].kind<Kind.Homes)return false;
            var part=photoPart??view.StudioPart(selected);
            if(!CityBarVisible){
                if(part==null&&(!CanStyle(tiles[selected]) || !CanEdit(selected)))return false;
                if(profile!=ProfilePage.Facts)y+=46;
            }
            var t=tiles[selected];
            float top=!CityBarVisible&&profile==ProfilePage.Facts ? y+568+(t.wings.site.HasParking?29:0)+(t.kind==Kind.Clinic?17:0) : y-49;
            LotCard(R(x,top,351,44));
            void Tab(ProfilePage mode,string name,float offset,float width){
                if(!LotTab(R(x+offset,top+6,width,32),name,profile==mode))return;
                ResetProfile();profile=mode;
                if(mode==ProfilePage.Architecture){
                    finishLot=selected;draftStyle=t.style;
                    if(Styling){
                        float h=view.heights[selected];
                        GoToLot(selected,Max(65,h*2.8f));
                        goal.y=Max(3,h*.42f);goalTilt=32;
                    }
                }
                Preview();
                RefreshFinish();
            }
            if(part?.generated==true&&CanStyle(t)&&CanEdit(selected)){
                Tab(ProfilePage.Summary,"Summary",6,94);
                Tab(ProfilePage.Facts,"Facts",103,64);
                Tab(ProfilePage.Architecture,"Style",170,69);
                Tab(ProfilePage.Studio,"Studio",242,103);
            }else{
                Tab(ProfilePage.Summary,"Summary",6,103);
                Tab(ProfilePage.Facts,"Facts",113,86);
                Tab(part!=null?ProfilePage.Studio:ProfilePage.Architecture,part!=null?"Studio":"Architecture",203,142);
            }
            if(profile==ProfilePage.Facts)return false;
            if(profile==ProfilePage.Studio&&part!=null){PhotoSheet(x,y,part);return true;}
            bool summary=profile==ProfilePage.Summary;
            LotCard(R(x,y,351,summary?548:Styling?finishBrush==null?477:318:230));
            if(Styling){
                Txt(R(x+21,y+10,117,41),"Style editor",17,White,true);
                Fill(R(x+134,y+13,157,34),Recess,7);
                if(LotTab(R(x+136,y+15,76,30),"Current",compareStyle,"View the saved building"))compareStyle=true;
                if(LotTab(R(x+213,y+15,76,30),"Preview",!compareStyle,"View changes on the map"))compareStyle=false;
            }else Txt(R(x+21,y+10,280,41),ShellName(selected,t),17,White,true);
            if(Sym(R(x+299,y+12,38,37),24,"Close")){Close();return true;}
            Fill(R(x+20,y+59,309,1),Line);x+=22;y+=72;
            if(summary){
                SummaryBody(x,y,t);
                if(CanEdit(selected)&&!Architecture.Outdoor(t)&&
                    !(compareLot>=0&&compareLot!=selected&&tiles[compareLot].kind>=Kind.Homes)&&
                    DesignActions(x,y+383,t))return true;
                bool comparing=CityBarVisible&&(remedyLot>=0||openIssues!=null);
                if(!comparing&&Grid.Zoned(t.kind)&&!t.mapped&&t.build==0&&CanEdit(selected))PropertyActions(selected,t);
                if(CityBarVisible&&CardLot(selected)&&Button(R(x+158,y+433,148,34),"Float card")){openIssues=null;LeaveResponse();cardsOpen=true;}
                if(!comparing)ScoreCard(140,t.siteScore,false,t.build>0||Grid.Zoned(t.kind)&&t.level==0);
            }
            else if(!Styling){
                bool protectedArt=t.mapped||IsLandmark(selected)||Architecture.RegionalHome(t,Bay.World);
                Txt(R(x,y,306,27),protectedArt?"Local architecture preserved":"Dedicated building model",16,Gold,true);
                Txt(R(x,y+34,306,27),t.build>0?"Complete construction to edit the finish.":protectedArt?"Keeps its original shape and materials.":"This design uses its own materials.",13,Pearl);
                if(Button(R(x,y+93,306,37),"Back to building"))ResetProfile();
            }else{
                if(finishBrush!=null){BrushSheet(x,y);return true;}
                int previous=draftStyle.Key;
                Swatches(x,y,0,7,"Walls",WallNames,WallColors);
                Swatches(x,y+86,3,7,"Trim",FrameNames,FrameColors);
                FloorStyles(x,y+171,t);
                if(CityBarVisible)FinishPreview(x-22,y+416,t);
                if(Button(R(x,y+355,79,36),"Apply",draftStyle.Key!=t.style.Key)){ApplyFinish();return true;}
                if(Button(R(x+85,y+355,71,36),"Brush")){BeginFinishBrush();return true;}
                if(Button(R(x+162,y+355,63,36),"Reset"))draftStyle=default;
                if(Button(R(x+232,y+355,74,36),"Cancel")){ResetProfile();view.ClearDraft();Preview();return true;}
                if(draftStyle.Key!=previous)compareStyle=false;
            }
            return true;
        }
    }
}
