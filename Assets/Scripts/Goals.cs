using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] AwardNames={
            "A place to live","Payday","Town center","Garden city",
            "Clean commute","A growing city","Open doors","Metropolis"
        };
        static readonly string[] Targets={
            "Welcome 100 residents.",
            "Fill 300 jobs and balance the budget.",
            "Reach 2,000 residents with 75% happiness.",
            "Give 95% of 2,000 residents access to parks.",
            "At 3,000 residents, stay below 28% traffic",
            "House 6,000 people with full utilities.",
            "Reach 98% health and school coverage",
            "Reach 12,000 residents with 80% happiness."
        };
        static readonly int[] Awards={1200,2000,3000,4000,5000,7500,10000,25000};
        bool Achieved(int i){
            var s=sim.Stats;
            return i switch{
                0=>s.Population>=100,
                1=>s.Employed>=300&&s.Net>=0,
                2=>s.Population>=2000&&s.Happiness>=75,
                3=>s.Population>=2000&&s.ParkCoverage>=95,
                4=>s.Population>=3000&&s.Traffic<28&&s.Pollution<10,
                5=>s.Population>=6000&&s.Unserved==0,
                6=>s.Population>=4500&&s.HealthCoverage>=98&&s.EducationCoverage>=98,
                7=>s.Population>=12000&&s.Happiness>=80,
                _=>false
            };
        }
        void CheckAwards(){
            var s=sim.Stats;
            if(wallet.Stars<5 && s.Scores.Qualifies(wallet.Stars+1,s.Population,wallet.Debt,s.Gdp)){
                wallet.Stars++;
                celebrationEnd=Time.unscaledTime+3;
                celebrationSite=focus;
                Notify(city+" earned star "+wallet.Stars+" of 5    /    G");
                return;
            }
            for(int i=0;i<Awards.Length;i++){
                if((wallet.Awards&(1<<i))!=0||!Achieved(i))continue;
                wallet.Awards|=1<<i;
                int granted=wallet.ApplyCash(Awards[i]);wallet.civicReceipts+=granted;
                Notify(AwardNames[i]+"    +$"+granted.ToString("N0")+" grant   /   G");
                return;
            }
        }
        void Grants(float x,float y){
            for(int i=0;i<Awards.Length;i++){
                bool won=(wallet.Awards&(1<<i))!=0;
                Txt(R(x,y,196,24),AwardNames[i],15,won?Mint:White,true);
                Txt(R(x+200,y,106,24),won?"Achieved":"$"+Awards[i].ToString("N0"),13,won?Mint:Gold,true,2);
                Txt(R(x,y+23,316,20),Targets[i],13,Muted);
                if(i==4||i==6){
                    y+=18;
                    Txt(R(x,y+23,316,20),i==4?"and below 10% pollution.":"with at least 4,500 residents.",13,Muted);
                }
                y+=52;
            }
        }
        int reportTab,scoreIndex,newsRevision=-1,story=-1,newsPage;
        float celebrationEnd;
        Vector3 celebrationSite;
        static readonly string[] ReportTabs={"Milestones","Headlines","Scores","Census","Year","Gazette"};
        static readonly string[] ScoreNames={"Education","Cost of living","Quality of life","Business conditions","Environment","Infrastructure","Productivity"};
        static readonly int[] ScoreIcons={8,2,9,3,5,1,28};
        static readonly string[] Headlines={
            "Buildings cut off from streets","Utility failures hit local blocks","Power demand outstrips supply",
            "Water runs short","Schools turn pupils away","Clinic queues delay care","Drivers struggle to park",
            "Residents look for work","Employers struggle to hire","Waste collection falls behind",
            "Patrols leave gaps","Fire crews stretched thin"
        };
        readonly int[] storyCount=new int[Headlines.Length],lead=new int[Headlines.Length];

        void StarCelebration(){
            if(Time.unscaledTime>=celebrationEnd || Event.current.type!=EventType.Repaint)return;
            var point=cam.WorldToScreenPoint(celebrationSite);
            if(point.z<=0)return;
            for(int burst=0;burst<3;burst++){
                float age=3-(celebrationEnd-Time.unscaledTime)-burst*.55f;
                if(age<0||age>1.8f)continue;
                Color color=burst==1?Mint:Gold;color.a=1-age/1.8f;
                for(int i=0;i<16;i++){
                    float a=i*PI/8+burst;
                    float r=(1-Exp(-2*age))*(i%2==0?92:57);
                    Icon(52,point.x/scale+(burst-1)*112+Cos(a)*r,H-point.y/scale-96-burst*25+Sin(a)*r+47*age*age,13,color);
                }
            }
        }

        // Census keeps the original utility bars and network details in the left column.
        bool CityReport(float x,float y){
            Card(R(x,y,716,610));
            Icon(52,x+34,y+32,25,Gold);
            Txt(R(x+58,y+12,202,38),reportTab==7?"City Hall":city,20,White,true);
            if(Button(R(x+268,y+14,106,34),reportTab==7?"Report":"City Hall",reportTab==7)){
                if(reportTab==7)reportTab=0;else OpenHall();
            }
            if(Button(R(x+382,y+14,118,34),"Charter",reportTab==6))OpenCharter();
            for(int i=0;i<5;i++)Icon(52,x+521+i*27,y+31,22,i<wallet.Stars?Gold:Muted);
            if(Sym(R(x+661,y+13,37,36),24,"Close")){Close();return true;}
            if(reportTab==7){Hall(x,y);return true;}
            for(int i=0;i<ReportTabs.Length;i++)
                if(LotTab(R(x+22+112*i,y+64,108,36),ReportTabs[i],reportTab==i)){reportTab=i;reviewBack=0;}
            if(reportTab==6){CharterSheet(x+24,y+113);return true;}
            if(reportTab==5){GazetteSheet(x+24,y+113);return true;}
            if(reportTab==4){AnnualSheet(x+24,y+121);return true;}
            Fill(R(x+351,y+121,1,462),Line);
            x+=24;y+=124;
            if(reportTab==1){News(x,y);return true;}
            if(reportTab==2){Scorecard(x,y);return true;}
            if(reportTab==0){
                StarGoals(x,y);
                Txt(R(x+349,y,315,24),"CITY GRANTS",12,Gold,true);
                Grants(x+349,y+29);
                return true;
            }
            var s=sim.Stats;
            float right=x+350,step=34;
            void Entry(string title,string value){
                Txt(R(right,y,160,30),title,14,Muted);
                Txt(R(right+131,y,181,30),value,15,White,true,2);
                y+=step;
            }
            if(sim.Region is ParisRegion region){
                Entry("Greater Paris",(s.Population+region.population).ToString("N0"));
                Entry("Suburban residents",region.population.ToString("N0"));
                Entry("Suburban workers",region.employed.ToString("N0"));
                Entry("Suburban jobs",region.positions.ToString("N0"));
                Entry("Enrolled pupils",region.pupils.ToString("N0"));
                Entry("Local drivers",region.drivers.ToString("N0"));
                Entry("Local walkers",region.walkers.ToString("N0"));
                Entry("Regional rail",s.RegionalCommuters.ToString("N0"));
                Entry("Into Paris",region.inbound.ToString("N0"));
                Entry("Out of Paris",region.outbound.ToString("N0"));
                Entry("Suburban taxes",Money(region.receipts));
                Entry("Suburban upkeep",Money(region.maintenance));
                if(Button(R(right,y+12,312,38),"Open budget"))Open(Panel.Budget);
                return false;
            }
            step=27;
            var labor=s.Labor;
            Entry("Annual GDP","$"+s.Gdp.ToString("N0"));
            Entry("GDP per resident",s.Population>0?"$"+(s.Gdp/s.Population).ToString("N0"):"—");
            Entry("Debt",Money(wallet.Debt));
            Entry("Monthly balance",Signed(s.Net));
            Entry("Households",sim.Market.Households.ToString("N0"));
            Entry("Children",s.Children.ToString("N0"));
            Entry("Working age",s.Adults.ToString("N0"));
            Entry("Looking for work",s.seekingToday.ToString("N0"));
            Entry("Open jobs",labor.Open.ToString("N0"));
            Entry("Average pay",labor.Employed>0?Money((int)(labor.Wages/labor.Employed)):"—");
            Entry("Seniors",s.Seniors.ToString("N0"));
            Entry("Students",s.Students.ToString("N0"));
            Entry("Mean commute",s.AverageCommute+" min");
            Entry("Transit riders",s.TransitRiders.ToString("N0"));
            Entry("Cyclists",s.Cyclists.ToString("N0"));
            if(Button(R(right,y+12,312,38),"Open budget"))Open(Panel.Budget);
            return false;
        }

        void StarGoals(float x,float y){
            var s=sim.Stats;
            int next=Min(wallet.Stars+1,5);
            var goal=CityScores.Target(next);
            Txt(R(x,y,308,24),wallet.Stars==5?"ALL FIVE STARS EARNED":"NEXT MILESTONE    /    STAR "+next,12,Gold,true);
            y+=39;
            void Goal(string name,string value,float fraction,bool ready,string advice){
                Txt(R(x,y,147,26),name,16,White,true);
                Txt(R(x+124,y,184,26),value,15,ready?Mint:Gold,true,2);
                Fill(R(x,y+35,308,5),Soft,3);
                Fill(R(x,y+35,308*Clamp01(fraction),5),ready?Mint:Gold,3);
                Txt(R(x,y+46,310,22),advice,13,Muted);
                y+=85;
            }
            Goal("Residents",$"{s.Population:N0} / {goal.people:N0}",(float)s.Population/goal.people,s.Population>=goal.people,"Build homes near jobs and utilities.");
            if(next>1){
                Goal("Education",$"{s.Scores.Education} / {goal.school}",(float)s.Scores.Education/goal.school,s.Scores.Education>=goal.school,"Add school access and staff classrooms.");
                Goal("Health",$"{s.Scores.Health} / {goal.health}",(float)s.Scores.Health/goal.health,s.Scores.Health>=goal.health,"Extend clinic access and reduce pollution.");
                bool safe=CityScores.DebtWithin(wallet.Debt,s.Gdp,goal.ceiling);
                double ratio=s.Gdp>0?100d*wallet.Debt/s.Gdp:0;
                Goal("Debt / GDP",s.Gdp==0?$"Need GDP   ·   < {goal.ceiling}%":$"{ratio:0.##}%   /   < {goal.ceiling}%",s.Gdp==0?0:safe?1:goal.ceiling/(float)ratio,safe,"Repay loans or grow local employment.");
            }else{
                Txt(R(x,y,305,26),"Star two also needs healthy finances,",14,Muted);
                Txt(R(x,y+23,305,26),"access to schools and good health.",14,Muted);
                y+=255;
            }
            Txt(R(x,y,312,25),wallet.Stars==5?"Top rating earned. Your stars are permanent.":"Meet every target on the same day.",14,White,true);
            if(Button(R(x,y+39,150,36),"View scores"))reportTab=2;
            if(Button(R(x+158,y+39,150,36),"Budget"))Open(Panel.Budget);
        }

        void News(float x,float y){
            if(Button(R(x+293,y-110,182,35),showJournal?"Back to headlines":$"Alert history   ·   {journal.Count}",showJournal))showJournal=!showJournal;
            if(showJournal){UpdateBulletin();Journal(x,y);return;}
            if(responseNews==null&&wallet.MonthlyAccounts?.Length>0){
                var m=wallet.MonthlyAccounts[^1];
                if(OpeningLink(x+349,y+402,315,m,false))return;
            }
            if(responseNews!=null&&newsAddress>=0&&Grid.Zoned(tiles[newsAddress].kind)){
                var update=R(x+349,y+403,315,53);
                Fill(update,Selected,7);
                Txt(R(update.x+10,update.y+3,296,22),"SERVICE UPDATE   ·   "+Location(newsAddress),12,Mint,true);
                Txt(R(update.x+10,update.y+25,295,23),responseNews,13,White);
                if(Action(update,responseNews)){InspectLot(newsAddress);GoToLot(newsAddress);return;}
            }
            if(!midnightPending){
                IndexProjects();
                if(problemsDirty||newsRevision!=sim.Revision){
                    ReadAlerts();
                    newsRevision=sim.Revision;
                    System.Array.Clear(storyCount,0,storyCount.Length);
                    for(int i=0;i<problems.Count;i++){
                        int k=(int)problems[i].issue;
                        if(storyCount[k]++==0 || problems[i].amount>problems[lead[k]].amount)lead[k]=i;
                    }
                }
            }
            int total=0,first=-1;
            for(int i=0;i<storyCount.Length;i++)if(storyCount[i]>0){if(first<0)first=i;total++;}
            if(total==0){Txt(R(x,y,308,36),"No active building alerts",17,Mint,true);return;}
            if(story<0||storyCount[story]==0)story=first;
            newsPage=Clamp(newsPage,0,(total-1)/7);
            Txt(R(x,y,306,26),"LOCAL NEWS    /    "+total+(total==1?" STORY":" STORIES"),12,Gold,true);
            int row=-newsPage*7;
            for(int i=0;i<storyCount.Length;i++){
                if(storyCount[i]==0)continue;
                if(row++<0)continue;
                if(row>7)break;
                var r=R(x,y+35+(row-1)*53,308,47);
                ListRow(r,story==i);
                Icon(IssueIcons[i],r.x+20,r.center.y,19,story==i?Mint:Gold);
                Txt(R(r.x+40,r.y,265,47),Headlines[i],14,White,true);
                if(Action(r))story=i;
            }
            if(total>7 && Button(R(x,y+421,308,34),newsPage==0?"More stories   ›":"‹   First page")){
                newsPage=1-newsPage;
                int skip=newsPage*7;
                for(int i=0;i<storyCount.Length;i++)if(storyCount[i]>0&&skip--==0){story=i;break;}
            }
            if(midnightPending || lead[story]>=problems.Count)return;
            var item=problems[lead[story]];
            var advice=ProblemAdvice(item.issue,item.lot,item.amount);
            x+=349;
            Txt(R(x,y,315,26),storyCount[story]==1?"1 ACTIVE ALERT":storyCount[story].ToString("N0")+" ACTIVE ALERTS",12,Gold,true);
            Txt(R(x,y+41,321,35),Headlines[story],17,White,true);
            Txt(R(x,y+84,318,26),"At "+Location(item.lot)+"    /    "+IssueTitles[story],14,Muted);
            Fill(R(x,y+133,315,1),Line);
            Txt(R(x,y+157,315,24),"WHAT HAPPENED",12,Muted,true);
            Txt(R(x,y+186,318,28),advice.cause,13,White,true);
            Txt(R(x,y+244,315,24),"WHAT YOU CAN DO",12,Muted,true);
            Txt(R(x,y+274,318,28),advice.fix,13,Mint,true);
            if((item.issue==BuildingIssue.Jobs||item.issue==BuildingIssue.Staff)&&sim.State.WorkHistory!=null&&
               HudLink(R(x,y+301,315,32),"Compare neighborhood jobs  ›",Mint)){
                OpenWorkHistory(item.lot,item.issue==BuildingIssue.Jobs);return;
            }
            bool response=CityBarVisible&&item.issue>=BuildingIssue.Waste;
            if(response&&PrimaryButton(R(x+157,y+338,158,39),"Compare fixes")){
                CompareResponse(item.lot,(Kind)((int)Kind.Waste+(item.issue-BuildingIssue.Waste)));return;
            }
            if(Button(R(x,y+338,response?149:315,39),"Visit building   ›",!response)){
                InspectLot(item.lot);GoToLot(item.lot);
            }
        }

        void Scorecard(float x,float y){
            var s=sim.Stats;
            var scores=s.Scores;
            Txt(R(x,y,307,24),"SIX FACTORS    /    OUT OF 100",12,Gold,true);
            for(int i=0;i<=6;i++){
                var r=R(x,y+35+i*59+(i==6?11:0),308,53);
                int value=scores[i];
                bool selectedScore=scoreIndex==i;
                ListRow(r,selectedScore);
                var tone=i==6?Gold:Mint;
                Icon(ScoreIcons[i],r.x+22,r.center.y,20,tone);
                Txt(R(r.x+44,r.y+4,210,25),ScoreNames[i],15,White,true);
                Txt(R(r.x+236,r.y+4,55,25),value.ToString(),16,tone,true,2);
                Fill(R(r.x+44,r.y+36,246,4),Line,2);
                Fill(R(r.x+44,r.y+36,2.46f*value,4),tone,2);
                if(Action(r))scoreIndex=i;
            }
            x+=350;
            Txt(R(x,y,315,24),"SCORE BREAKDOWN",12,Gold,true);
            Txt(R(x,y+34,315,36),ScoreNames[scoreIndex],21,White,true);
            void Factor(int row,string name,string value){
                Txt(R(x,y+79+row*28,218,26),name,14,Muted);
                Txt(R(x+173,y+79+row*28,140,26),value,14,White,true,2);
            }
            int P(int a,int b)=>CityScores.Percent(a,b);
            switch(scoreIndex){
                case 0:
                    Factor(0,"School access",s.EducationCoverage+"%");
                    Factor(1,"Pupils enrolled",s.SchoolAge==0?"No pupils":$"{s.Students:N0} / {s.SchoolAge:N0}");
                    var p=sim.CityLessons();
                    Factor(2,"Lessons / present",p.present==0?"—":$"{p.delivered:N0} / {p.present:N0}");
                    Factor(3,"No school in reach",p.outside.ToString("N0"));break;
                case 1:
                    Factor(0,"Households",sim.Market.Households.ToString("N0"));
                    Factor(1,"Paying over 30% for housing",sim.Market.Burdened.ToString("N0"));break;
                case 2:
                    Factor(0,"Happiness",s.Happiness+"%");
                    Factor(1,"Health score",scores.Health.ToString());
                    Factor(2,"Resident health",s.MeanHealth+"%");
                    Factor(3,"Clinic access",s.HealthCoverage+"%");break;
                case 3:
                    Factor(0,"Working adults",P(s.Employed,s.Adults)+"%");
                    Factor(1,"Positions filled",P(s.Employed,s.Jobs)+"%");break;
                case 4:
                    Factor(0,"Park access",s.ParkCoverage+"%");
                    Factor(1,"Pollution",s.Pollution+"%");break;
                case 5:
                    Factor(0,"Power demand met",P(s.PowerCapacity,s.PowerUsed)+"%");
                    Factor(1,"Water demand met",P(s.WaterCapacity,s.WaterUsed)+"%");
                    Factor(2,"Traffic",s.Traffic+"%");break;
                default:
                    Factor(0,"Mean of six scores",scores.Productivity.ToString());
                    Factor(1,"GDP adjustment",((scores.Productivity-50)/5f).ToString("+0.#;-0.#;0")+"%");
                    Factor(2,"Annual GDP","$"+s.Gdp.ToString("N0"));break;
            }
            var history=wallet.ScoreHistory;
            int n=history?.Length??0;
            Txt(R(x,y+210,314,24),"MONTHLY HISTORY",12,Muted,true);
            Txt(R(x+157,y+207,156,27),scores[scoreIndex]+" now",15,Mint,true,2);
            int low=scores[scoreIndex],high=low;
            for(int i=0;i<n;i++){
                int v=history[i][scoreIndex];
                low=Min(low,v);high=Max(high,v);
            }
            // Keep at least 20 points visible so a one-point change stays small.
            int bottom=Clamp((low+high)/2-10,0,80);
            int top=Max(high,bottom+20);
            bottom=Min(bottom,low);
            if((top-bottom)%2!=0 && bottom>0)bottom--;
            for(int i=0;i<3;i++){
                Txt(R(x,y+235+55*i,28,24),(top-(top-bottom)*i/2).ToString(),12,Muted);
                Fill(R(x+31,y+247+55*i,282,1),Line);
            }
            Vector2 prev=default;
            for(int i=0;i<=n;i++){
                int v=i==n?scores[scoreIndex]:history[i][scoreIndex];
                var p=new Vector2(x+31+282f*(n==0?1:i/(float)n),y+357-110f*(v-bottom)/(top-bottom));
                if(i>0 && Event.current.type==EventType.Repaint)DesignLine(prev,p,2,Mint);
                if(n<=24 && i<n)Fill(R(p.x-2,p.y-2,4,4),Mint,2);
                prev=p;
            }
            Fill(R(prev.x-4,prev.y-4,8,8),Mint,4);
            string period=n==0?"First reading at month end":n==1?"1 completed month":n+" completed months";
            if(n>0 && R(x+31,y+241,283,123).Contains(mouseUI)){
                int i=Clamp(RoundToInt((mouseUI.x-x-31)*n/282),0,n);
                Fill(R(x+31+282f*i/n,y+247,1,111),Gold);
                int month=Max(0,wallet.Day/30-n+i);
                period=i==n?"Today   ·   "+scores[scoreIndex]:Months[month%12]+" "+(2026+month/12)+"   ·   "+history[i][scoreIndex];
            }
            Txt(R(x,y+363,314,24),period,13,Muted);
            Fill(R(x,y+402,314,53),Selected,7);
            Txt(R(x+13,y+403,219,50),"Annual GDP per resident",14,White,true);
            Txt(R(x+217,y+403,83,50),s.Population>0?"$"+(s.Gdp/s.Population).ToString("N0"):"—",15,Mint,true,2);
            if(Action(R(x,y+402,314,53),"See the budget and debt payments"))Open(Panel.Budget);
        }
    }
}
