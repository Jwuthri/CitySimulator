using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly Color32 QSea=Solid(0x102932),QFog=Solid(0xb9cfcf),QPaper=Solid(0xfbf6e7),
            QTeal=Solid(0x82efd0),QAmber=Solid(0xffcf76),QSlate=Solid(0x23424b);
        static readonly string[] QuayDescriptions={
            "Grow Willow Bay from a village into a city.",
            "Bring jobs to Port Azure and win the vote.",
            "Build freely with all designs unlocked."
        };
        static readonly string[] QuayContents={
            "3 homes  ·  1 shop","2 shops  ·  1 office  ·  1 home","3 parks  ·  1 home",
            "Clinic  ·  park  ·  home  ·  shop","School  ·  park  ·  2 homes","Fire station  ·  police  ·  2 parks"
        };
        static readonly string[] QuayNotes={
            "My neighbors are looking for a place nearby.",
            "I'd like to do more of my shopping on foot.",
            "A shaded route home would change my day.",
            "Can we open the clinic before winter?",
            "Where will the new families send their kids?",
            "Let's give the neighborhood a place to meet."
        };
        bool QuayKeys(){
            if(!QuaySimple||quayKit<0)return false;
            if(Input.GetKeyDown(KeyCode.Escape))QuayCancel();
            else if(Input.GetKeyDown(KeyCode.R))QuayRotate();
            else if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.KeypadEnter))QuayBuild();
            else if(Input.GetKeyDown(KeyCode.Space))SetSpeed(rate==0?resume:0);
            else if(Input.GetKeyDown(KeyCode.Z)&&(Input.GetKey(KeyCode.LeftCommand)||Input.GetKey(KeyCode.LeftControl))){QuayCancel();UndoEdit();}
            return true;
        }
        void QCard(Rect r){
            BlockInput(r);Fill(R(r.x,r.y+4,r.width,r.height),Solid(0x00101a,65),17);
            Fill(r,highContrast?Ink:QSea,16);Outline(r,Solid(0xcceee7,50),16);
        }
        bool QButton(Rect r,string title,bool hot=false,int icon=-1,bool enabled=true){
            bool over=enabled&&r.Contains(mouseUI);
            Color c=enabled?(hot?QSea:QPaper):QFog;
            Fill(r,hot&&enabled?(over?QPaper:QTeal):over?Solid(0x38616b):QSlate,10);
            if(over)Outline(r,QTeal,10);
            if(icon>=0)Icon(icon,r.x+20,r.center.y,19,c);
            Txt(R(r.x+(icon<0?6:35),r.y,r.width-(icon<0?12:44),r.height),title,16,c,true,icon<0?1:0);
            return enabled&&Action(r);
        }
        void QuayReturn(){
            if(!QuayActive||onFoot||panel!=Panel.None||dockMenu>=0||Designing||InsideView||following||SearchExpanded||
                anchor>=0||reviewingRow||!quayFull&&tool==0&&layer==Layer.Natural)return;
            Rect r=R(W/2-83,94,166,40);
            BlockInput(r);
            if(QButton(r,"District view",true,34)){PickTool(0);layer=Layer.Natural;housingLayer=0;quayFull=false;RefreshMap();}
        }
        bool QuayHud(){
            if(leaveAction!=null||loadStage!=null)return false;
            if(quayLobby){QuayTitle();return true;}
            if(!QuaySimple||wallet.Insolvent)return false;
            if(wallet.quay.council){QuayCouncil();return true;}
            if(quayHelp){QuayGuide();return true;}
            QuayTop();
            QuayBriefing();
            QuayDock();
            if(quayKit>=0)QuayPlacement();
            else QuayNeighborhood();
            float remaining=quaySpark-Time.unscaledTime;
            bool alert=noticeEnd>Time.unscaledTime;
            if(quayKit<0&&(alert||remaining>0)){
                float y=H-160+Max(0,remaining-3.75f)*50;
                Rect toast=R(W/2-224,y,448,41);
                Fill(toast,remaining>0?QAmber:QSea,19);
                Txt(toast,remaining>0?quayToast:notice,16,remaining>0?QSea:QPaper,true,1);
            }
            return true;
        }
        void QuayTitle(){
            Fill(R(0,0,W,H),Solid(0x061720,42));
            float x=Max(56,W*.065f),y=(H-642)/2;
            QCard(R(x,y,492,642));
            x+=30;
            Icon(46,x+14,y+44,30,QTeal);
            Txt(R(x+42,y+30,380,26),"THE COASTAL EDITION",15,QTeal,true);
            Txt(R(x,y+57,443,84),"Tidehaven",69,QPaper,true);
            Txt(R(x+1,y+144,420,30),"How will you shape the bay?",22,QFog);
            for(int j=0;j<3;j++){
                float top=y+198+j*90;
                Rect r=R(x,top,432,80);
                bool over=r.Contains(mouseUI);
                Fill(r,over?QTeal:j==0?Solid(0x2a5056):QSlate,12);
                Icon(j==0?2:j==1?46:34,x+33,top+40,30,over?QSea:QTeal);
                Txt(R(x+66,top+8,330,28),QuayNames[j],22,over?QSea:QPaper,true);
                Txt(R(x+66,top+35,330,33),QuayDescriptions[j],16,over?QSea:QFog);
                Txt(R(x+399,top+15,22,46),"›",30,over?QSea:QTeal,true,1);
                if(Action(r)){QuayStart(j+1);return;}
            }
            Txt(R(x,y+477,420,22),"CAMPAIGN BUDGET   ·   "+Money(QuayBudget(quayDifficulty))+" in Willow Bay",14,QAmber,true);
            for(int j=0;j<3;j++)if(QButton(R(x+j*146,y+509,140,39),QuayLevels[j],quayDifficulty==j))quayDifficulty=j;
            Fill(R(x,y+566,432,1),Solid(0xffffff,40));
            if(QButton(R(x,y+585,209,37),"Load saved city",false,34)){quayLobby=false;OpenBranches();}
            if(QButton(R(x+220,y+585,212,37),"Classic city menu",false,48)){quayLobby=false;Open(Panel.City);}
        }
        void QuayTop(){
            var t=wallet.quay;var s=sim.Stats;
            QCard(R(22,20,626,68));
            Icon(46,56,54,32,QTeal);
            Txt(R(84,28,159,27),city,21,QPaper,true);
            Txt(R(84,53,157,24),(wallet.Day==0?"Opening":("Day "+wallet.Day))+"   ·   "+(t.mode==3?"Sandbox":QuayLevels[t.difficulty]),14,QFog);
            void Value(float x,float width,string label,string value,Color color){
                Fill(R(x-14,34,1,40),Solid(0xffffff,40));
                Txt(R(x,28,width,21),label,13,QFog,true);
                Txt(R(x,48,width,30),value,20,color,true);
            }
            Value(260,111,"TREASURY",t.mode==3?"Unlimited":Money(wallet.Money),QTeal);
            Value(393,115,"RESIDENTS",s.Population.ToString("N0"),QPaper);
            Value(522,110,"EMPLOYED",s.Employed.ToString("N0"),QPaper);
            QCard(R(W-425,20,403,68));
            float r=W-412;
            if(QButton(R(r,33,86,42),"Guide")){quayHelp=true;return;}
            if(QButton(R(r+94,33,74,42),"Save"))RequestCitySave();
            if(QButton(R(r+176,33,94,42),"City")){QuayCancel();Open(Panel.City);}
            if(QButton(R(r+278,33,99,42),"New city")){QuayCancel();LeaveCity("New city",QuayWelcome);}
        }
        void QuayBriefing(){
            var t=wallet.quay;
            if(t.mode==3||t.chapter>=6){
                QCard(R(22,102,328,t.mode==3?91:148));
                Txt(R(41,114,284,28),t.mode==3?"Open city":t.result>=50?"Re-elected":"Term finished",21,QPaper,true);
                Txt(R(41,148,284,27),t.mode==3?"All six designs are available.":t.result+"% of the vote   ·   Continue building",16,QTeal);
                if(t.mode!=3){
                    string title=wallet.charter.Running?"Continue the city charter":wallet.charter.signed?"Charter report":"Next   ·   Seven city challenges";
                    if(QButton(R(40,187,292,45),title,true,46)){QuayCancel();OpenCharter();}
                }
                return;
            }
            int plan=QuayPlan(t),j=QuayFind(plan,false);
            bool waiting=j>=0;
            QCard(R(22,102,348,194));
            Txt(R(42,116,155,20),$"PROJECT  {t.chapter+1} / 6",14,QTeal,true);
            Txt(R(195,116,155,20),QuayVotes(t)+"% support",14,QAmber,true,2);
            for(int n=0;n<6;n++)Fill(R(42+n*52,146,47,4),n<t.chapter?QTeal:n==t.chapter?QAmber:QSlate,2);
            Txt(R(41,158,305,35),QuayLeads[plan],23,QPaper,true);
            string subject=plan==3?(t.missed?"Relief crews are here. Open the clinic.":"Clinic deadline in "+(t.deadline-wallet.Day)+" days   ·   $2,500 at risk"):QuayBrief[plan];
            Txt(R(42,194,308,30),subject,16,QFog);
            if(!waiting){
                string cta=quayKit==plan?"Find another site":"Plan "+QuayPlans[plan].ToLowerInvariant();
                if(QButton(R(41,235,309,43),cta,true,QuayIcons[plan]))QuayChoose(plan);
                return;
            }
            var w=t.wards[j];
            if(QButton(R(41,235,120,43),"Find site",false,34)){
                QuayCancel();QuayLook(w);quayWard=j;
            }
            if(QButton(R(169,235,181,43),quayRestoreSpeed<0?"Watch opening":"Normal speed",true)){
                if(quayRestoreSpeed>=0)QuayStopWatching();
                else{
                    QuayCancel();QuayLook(w);quayWard=j;
                    quayRestoreSpeed=rate==0?1:rate;SetSpeed(3);
                }
            }
            if(quayKit>=0||Event.current.type!=EventType.Repaint)return;
            int days=QuayRemaining(w);
            var point=cam.WorldToScreenPoint(QuayPoint(QuayCell(w,1))+Vector3.up*24);
            float u=point.x/scale,v=H-point.y/scale;
            if(point.z<=0||u<460||u>W-420||v<140||v>H-200)return;
            Fill(R(u-104,v-20,208,44),QSea,12);
            Txt(R(u-98,v-19,196,28),QuayName(w,j)+"   ·   "+days+(days==1?" day":" days"),15,QPaper,true,1);
            float progress=Clamp01((wallet.Day-w.day+localTime/24)/Max(1,wallet.Day-w.day+days));
            Fill(R(u-86,v+12,172,4),QSlate,2);
            Fill(R(u-86,v+12,Max(4,172*progress),4),QAmber,2);
        }
        void QuayNeighborhood(){
            var t=wallet.quay;float x=W-331;
            if(!midnightPending&&sim.ScheduledById(t.resident,out var c,out int slot)){
                QCard(R(x,102,309,224));
                Txt(R(x+18,114,270,22),"NEIGHBOR   /   "+c.Name,15,QTeal,true);
                string detail=t.chapter<6&&t.mode!=3?QuayNotes[QuayPlan(t)]:
                    c.Work>=0?"My commute takes "+c.Commute+" minutes.":"This is my corner of the bay.";
                Txt(R(x+18,141,273,29),detail,16,QPaper);
                var home=tiles[c.Home];
                int need=(~t.lastAccess&~t.wishes)&7;
                string service=(need&1)!=0?"park":(need&2)!=0?"clinic":"school";
                string status=need!=0&&t.mode!=3&&t.chapter<6?"Bring a "+service+" within reach   ·   +$600":
                    (home.park?"Near a park":"No park nearby")+(home.health?"   ·   Clinic access":"   ·   No clinic access");
                Txt(R(x+18,170,273,22),status,14,QFog);
                Fill(R(x+18,202,272,1),Solid(0xffffff,36));
                Txt(R(x+18,208,273,27),(t.storyDay==0?"Arrival":"Day "+t.storyDay)+"   ·   "+t.story,15,QAmber);
                Txt(R(x+18,236,273,22),"Happiness "+c.Happiness+"%    ·    "+c.Need,14,QFog);
                if(QButton(R(x+17,272,129,38),"Find home",false,2))GoToLot(c.Home,248);
                if(QButton(R(x+153,272,139,38),"Meet resident"))ShowPerson(c.Home,slot);
            }
            var list=t.wards;
            if(list==null||list.Length==0)return;
            quayWard=Clamp(quayWard<0?list.Length-1:quayWard,0,list.Length-1);
            var w=list[quayWard];
            float y=H-227;
            QCard(R(W-345,y,323,110));
            if(QButton(R(W-332,y+13,41,38),"‹"))quayWard=(quayWard+list.Length-1)%list.Length;
            if(QButton(R(W-76,y+13,41,38),"›"))quayWard=(quayWard+1)%list.Length;
            if(QButton(R(W-285,y+13,203,38),QuayName(w,quayWard),true))QuayLook(w);
            int days=QuayRemaining(w),people=0,jobs=0;
            for(int n=4;n<8;n++){
                var lot=tiles[QuayCell(w,n)];
                if(lot.kind==Kind.Homes)people+=lot.people;
                jobs+=Catalog.FilledJobs(lot);
            }
            Txt(R(W-330,y+62,294,30),days<0?"Block changed   ·   Check street access":days>0?"Under construction   ·   "+days+" days left":
                QuayStyles[w.style]+"   ·   "+people+" residents   ·   "+jobs+" employed",16,QFog,false,1);
        }
        void QuayDock(){
            float y=H-93,x=W/2-445;
            QCard(R(22,y,204,72));
            for(int j=0;j<4;j++)if(QButton(R(32+j*47,y+13,43,46),j==0?"II":Rates[j]+"×",rate==j)){
                quayRestoreSpeed=-1;SetSpeed(j);
            }
            QCard(R(x,y,890,72));
            for(int j=0;j<6;j++){
                Rect r=R(x+10+j*99,y+8,94,56);
                bool ready=QuayAvailable(j),chosen=quayKit==j,over=r.Contains(mouseUI);
                Color col=chosen?QSea:ready?QPaper:QFog;
                Fill(r,chosen?QTeal:ready&&over?Solid(0x3a5961):QSlate,10);
                if(ready)Icon(QuayIcons[j],r.center.x,y+25,21,chosen?QSea:QTeal);
                else Txt(R(r.x,y+12,94,23),"Step "+(j+1),13,QFog,true,1);
                Txt(R(r.x+2,y+36,90,24),QuayPlans[j],15,col,true,1);
                if(Action(r)){if(chosen)QuayCancel();else QuayChoose(j);}
            }
            Fill(R(x+608,y+12,1,48),Solid(0xffffff,45));
            for(int j=0;j<QuayTools.Length;j++){
                Rect r=R(x+617+j*67,y+8,63,56);
                if(r.Contains(mouseUI))Fill(r,QSlate,9);
                Icon(j==1?21:QuayTools[j],r.center.x,y+25,20,j==3?QAmber:QPaper);
                Txt(R(r.x,y+36,r.width,24),QuayToolNames[j],14,QPaper,true,1);
                if(Action(r))PickTool(QuayTools[j]);
            }
            QCard(R(W-247,y,225,72));
            if(QButton(R(W-236,y+13,74,46),"Undo",false,-1,history.Count>0)){QuayCancel();UndoEdit();}
            if(QButton(R(W-154,y+13,119,46),"All tools",false,48)){QuayCancel();quayFull=true;}
        }
        void QuayPlacement(){
            var w=QuayDraft;
            if(quaySpot>=0&&Event.current.type==EventType.Repaint)for(int n=4;n<8;n++){
                var p=cam.WorldToScreenPoint(QuayPoint(QuayCell(w,n)));
                if(p.z<=0)continue;
                float u=p.x/scale,v=H-p.y/scale;
                if(u<380&&v<310||v<95||v>H-290)continue;
                float size=Clamp(5800/p.z,16,25);
                Fill(R(u-size/2,v-size/2,size,size),quayIssue==null?QSea:Rose,size/2);
                var kind=quayLots[n].kind;
                Icon(kind==Kind.Fire||kind==Kind.Police?46:(int)kind,u,v,size*.69f,QPaper);
            }
            float x=W/2-380,y=H-224;
            QCard(R(x,y-54,760,171));
            for(int n=0;n<3;n++){
                bool ready=n==0||wallet.quay.mode==3||wallet.quay.chapter>=n;
                string title=QuayStyles[n]+(ready?"":"  ·  "+(n+1));
                if(QButton(R(x+14+n*121,y-42,115,36),title,quayStyle==n,-1,ready)){
                    quayStyle=n;QuayQuote();
                }
            }
            if(QButton(R(x+379,y-42,84,36),"Flip")){quayFlip=!quayFlip;QuayQuote();}
            Txt(R(x+473,y-43,267,20),quayCapacity+" resident spaces   ·   "+quayPosts+" jobs",15,QTeal,true,2);
            Txt(R(x+473,y-23,267,19),Catalog.RoadSpeed(quayLots[0].design)+" km/h   ·   "+Money(quayUpkeep)+" full upkeep / mo",14,QFog,false,2);
            Txt(R(x+17,y+9,410,30),QuayPlans[quayKit]+"   ·   "+QuayContents[quayKit],18,QPaper,true);
            Txt(R(x+445,y+9,295,30),"4 road tiles   ·   "+quayLots[4].build+" days   ·   "+QuayCompass[quayTurn],16,QFog,false,2);
            string hint=quayIssue??(wallet.Money<quayCost?"Insufficient funds. Open City to review your budget.":
                "Click by a road to move   ·   R  rotate   ·   Enter  build   ·   Esc  cancel");
            Txt(R(x+18,y+42,458,22),hint,15,quayIssue==null?QFog:QAmber);
            int works=QuayWorks(wallet.quay);
            Txt(R(x+489,y+42,251,22),works==0?"Free in Sandbox":"Includes "+Money(works)+" for fast construction",14,QAmber,false,2);
            if(QButton(R(x+14,y+70,90,36),"Cancel")){QuayCancel();return;}
            if(QButton(R(x+112,y+70,94,36),"Rotate"))QuayRotate();
            if(QButton(R(x+214,y+70,100,36),quayCorner?"Corner":"Straight",quayCorner)){
                quayCorner=!quayCorner;QuayQuote();
            }
            if(QButton(R(x+322,y+70,126,36),"Suggest site"))QuayChoose(quayKit);
            if(QButton(R(x+457,y+70,288,36),"Build   ·   "+Money(quayCost),true,-1,quayIssue==null&&wallet.Money>=quayCost))QuayBuild();
        }
        void QuayCouncil(){
            var t=wallet.quay;int j=t.chapter;
            float x=W/2-330,y=H/2-213;
            Fill(R(0,0,W,H),Solid(0x03141d,114));QCard(R(x,y,660,426));
            x+=28;
            Txt(R(x,y+23,600,30),"COUNCIL   /   "+city.ToUpperInvariant()+"     ·     PROJECT "+(j+1)+" COMPLETE",16,QTeal,true);
            Txt(R(x,y+61,603,49),j==5?(QuayVotes(t)>=50?"Re-elected":"A change of leadership"):QuayDebate[j],35,QPaper,true);
            Txt(R(x,y+112,600,28),j==5?$"{QuayVotes(t)}% of the vote   ·   {wallet.Day-t.firstDay} days   ·   {sim.Stats.Population-t.baseline:+#,0;-#,0;0} residents":
                QuayPlans[QuayPlan(t)]+" open   ·   "+Money(QuayGrant(t))+" received   ·   "+Money(wallet.Money)+" available",18,QAmber,true);
            for(int k=0;k<2;k++){
                Rect r=R(x,y+164+105*k,604,92);
                bool funded=k!=0||j!=2&&j!=4||wallet.Money>=(j==2?1800:2000);
                bool over=r.Contains(mouseUI)&&funded;
                Fill(r,over?QTeal:QSlate,11);
                Txt(R(x+18,r.y+11,565,33),(k==0?QuayA[j]:QuayB[j])+(funded?"":"   ·   unavailable"),21,over?QSea:QPaper,true);
                Txt(R(x+18,r.y+43,565,36),k==0?QuayEffects[j]:QuaySavings[j],16,over?QSea:QFog);
                if(funded&&Action(r)){QuayVote(k==0);return;}
            }
            string footer=j==5?"The election is decided at 50% support.":j==2?
                $"Clinic due in {QuayLimit(t)} days   ·   Supplies extend the deadline to {QuayLimit(t)+6} days":
                "Next   ·   "+QuayPlans[QuayPlan(new QuayTerm{mode=t.mode,chapter=j+1})]+"      /      Time paused";
            Txt(R(x,y+377,603,27),footer,15,QFog,true,1);
        }
        void QuayGuide(){
            Fill(R(0,0,W,H),Solid(0x03141d,114));
            float x=W/2-315,y=H/2-221;
            QCard(R(x,y,630,442));x+=27;
            Txt(R(x,y+20,570,48),"Your first district",33,QPaper,true);
            string[] lines={
                "Choose a project. Click near a road to reposition the street.",
                "Rotate with R. Press Enter to build or Esc to cancel.",
                "Drag with the middle button to pan, right to orbit. Scroll to zoom.",
                "Space pauses. Zoom out to speed up time at street level.",
                "Each finished district earns a grant and a council decision.",
                "Win 50% support through jobs, population, happiness and policy.",
                "All tools opens detailed zoning, demolition, landscaping and transit.",
                "For a different map or Live Paris, open City."
            };
            for(int i=0;i<lines.Length;i++)Txt(R(x,y+78+i*34,572,32),lines[i],17,QFog);
            if(QButton(R(x,y+370,575,47),"Return to the bay",true))quayHelp=false;
        }
    }
}
