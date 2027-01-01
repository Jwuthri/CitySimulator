using System;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Value state travels with the city, including before/after midnight copies.
    // Replace the district array on write. Background saves may still own it.
    [Serializable] public struct QuayWard {
        public int anchor,heading,plan,day,style;
        public bool flipped,corner;
    }
    [Serializable] public struct QuayTerm {
        public int mode, difficulty, chapter, deadline, resident, baseline, firstDay, openingJobs;
        public int resolutions, support, result, lastHome, lastJob, lastMood, lastAccess, storyDay;
        public string story;
        public int wishes;
        public bool council, missed;
        public QuayWard[] wards;
    }
    public sealed partial class CityState { public QuayTerm quay; }

    public sealed partial class Mayor
    {
        bool quayLobby,quayFull,quayHelp;
        int quayDifficulty=1,quayWard=-1,quayDay=-1,quayRestoreSpeed=-1;
        float quaySpark;
        string quayToast;
        bool QuayActive=>sim!=null&&wallet.quay.mode is >=1 and <=3&&!LiveViewer&&!ParisPlaying&&!RealRegion.Active;
        bool QuaySimple=>QuayActive&&!quayFull&&panel==Panel.None&&tool==0&&!onFoot&&!following&&
            !findingPlace&&rewind==null&&!returning&&leaveAction==null&&!hideUI&&layer==Layer.Natural&&
            !InsideView&&tourPlan==null&&dockMenu<0&&!SearchExpanded&&!mayorEditing&&!demandPinned;
        bool QuayBlocking=>quayLobby||QuaySimple&&(wallet.quay.council||quayHelp);
        static readonly string[] QuayNames={"Build a City","Become Mayor","Sandbox"};
        static readonly string[] QuayLevels={"Relaxed","Standard","Tight budget"};
        static readonly string[] QuayPlans={"Row houses","Market","Greenway","Clinic","Campus","Civic square"};
        static readonly int[] QuayIcons={2,3,5,9,8,46};
        static readonly int[] QuayTools={1,2,5,10};
        static readonly string[] QuayToolNames={"Road","Zone","Park","Clear"};
        static readonly string[] QuayAreas={"Row","Market","Gardens","Heights","College","Square"};
        static readonly string[] QuayStems={"Willow","Beacon","Harbor","Orchard","Juniper","Bell","Rose","Cedar"};
        static readonly string[] QuayLeads={
            "Room for families","A street for work","A place to breathe",
            "A winter emergency","School doors open","A home for city hall"
        };
        static readonly string[] QuayBrief={
            "Extend a street with homes and a corner shop.",
            "Bring shops and offices to a new block.",
            "Connect a chain of parks to the street grid.",
            "Open a clinic before the relief fund runs out.",
            "Build a school and homes for the next generation.",
            "Open a public square with fire and police services."
        };
        static int QuayPlan(QuayTerm t)=>t.mode==2&&t.chapter<2?1-t.chapter:t.chapter;
        static string QuayName(QuayWard w,int n)=>QuayStems[(n+w.heading)%QuayStems.Length]+" "+QuayAreas[w.plan]+(n>=8?" "+(n+1):"");
        static int QuayLimit(QuayTerm t)=>t.difficulty==0?20:t.difficulty==1?10:6;
        static int QuayBudget(int d)=>d==0?80000:d==1?42000:24500;
        // Four lots opening together need a crew and serviced frontage.
        // Port Azure also has to tie into the existing urban network.
        static int QuayWorks(QuayTerm t)=>t.mode==3?0:4*((t.difficulty==0?500:t.difficulty==1?1500:1750)+(t.mode==2?1250:0));

        void QuayReset(){
            quayLobby=quayFull=quayHelp=false;quayDay=quayWard=quayKit=quayRestoreSpeed=-1;quaySpot=-1;
            quayToast=null;quaySpark=0;quayStyle=quayTurn=0;quayFlip=quayCorner=false;
        }
        void QuayWelcome(){
            PickTool(0);layer=Layer.Natural;RefreshMap();quayLobby=true;quayHelp=false;
        }
        static Tile[] QuayTown(){
            var map=Bay.Generate(false);
            void Put(int x,int z,Kind k,int level=1){
                int i=Index(x,z);
                if(map[i].land==Land.Plain)map[i]=new Tile{kind=k,level=level};
            }
            for(int x=43;x<=54;x++){Put(x,58,Kind.Road);Put(x,62,Kind.Road);}
            for(int z=59;z<62;z++){Put(43,z,Kind.Road);Put(54,z,Kind.Road);}
            for(int x=44;x<=53;x++){
                Put(x,59,x%4==0?Kind.Shops:Kind.Homes,2);
                Put(x,61,x==48?Kind.Park:Kind.Homes);
            }
            Put(43,57,Kind.Power);Put(44,57,Kind.Water);Put(45,57,Kind.Waste);
            Put(46,57,Kind.Industry,2);Put(47,57,Kind.Industry,2);Put(48,57,Kind.Offices);
            return map;
        }
        void QuayStart(int mode){
            if(loadStage!=null)return;
            int d=quayDifficulty;
            string name=mode==1?"Willow Bay":mode==2?"Port Azure":"Open Shores";
            Snapshot Town()=>new Snapshot{foundQuay=true,city=name,
                focus=Pos(49,60),angle=-32,tilt=44,distance=344,localTime=8,clock=11};
            void Ready(){
                city=name;branch=UnusedBranch(name);cityEdits++;
                var t=new QuayTerm{mode=mode,difficulty=d,firstDay=wallet.Day,baseline=sim.Stats.Population,
                    openingJobs=sim.Stats.Employed,wards=Array.Empty<QuayWard>()};
                wallet.Money=mode==3?10000000:QuayBudget(d)+(mode==2?25000:0);
                wallet.accountStart=CashBasis.At(wallet);wallet.quay=t;
                QuayResident();SetSpeed(1);noticeEnd=0;
            }
            StartCoroutine(StageCity(name,mode==2,mode==2?null:Town,done:Ready));
        }
        void QuayResident(){
            ref var t=ref wallet.quay;
            bool newcomer=!sim.TryCitizen(t.resident,out var person)||person.Home<0;
            if(newcomer){
                if(!sim.TryScheduled(0,out person,out _))return;
                t.resident=person.Id;
            }
            if((uint)person.Home>=Count)return;
            var home=tiles[person.Home];
            int access=(home.park?1:0)|(home.health?2:0)|(home.education?4:0);
            string news=null;
            if(newcomer)news=person.Stage+"   ·   "+(person.Need=="Content"?"Settled in":person.Need);
            else if(t.lastHome!=person.Home)news="Moved to a new home on day "+wallet.Day;
            else if(t.lastJob!=person.Work)news=person.Work<0?"Left a job on day "+wallet.Day:
                "Started work as a "+person.Occupation.ToLowerInvariant();
            else if((access&~t.lastAccess&2)!=0)news="A clinic now serves my street.";
            else if((access&~t.lastAccess&1)!=0)news="There's a park near my door now.";
            else if((access&~t.lastAccess&4)!=0)news="My street now has school access.";
            else if(Abs(person.Happiness-t.lastMood)>=10)news=person.Happiness>t.lastMood?
                "Life here is looking up.":"Things have been harder lately.";
            // Credit each new service once. Moving to a different address (or
            // replacing a resident) cannot satisfy a neighborhood promise.
            int gained=access&~t.lastAccess&~t.wishes;
            if(!newcomer&&t.lastHome==person.Home&&gained!=0&&t.mode!=3&&t.chapter<6){
                int count=(gained&1)+((gained>>1)&1)+((gained>>2)&1);
                t.support+=2*count;t.wishes|=gained;QuayCash(600*count);
                QuayCelebrate(person.Name+"   ·   Local services improved   +"+(2*count)+" support");
            }
            if(news!=null&&news!=t.story){
                t.story=news;t.storyDay=wallet.Day;
                if(!newcomer)CivicLife.Add(ref wallet.civic.paper,wallet.Day,person.Name+" writes from home",
                    news+"   ·   Happiness "+person.Happiness+"%",person.Home);
            }
            t.lastHome=person.Home;t.lastJob=person.Work;t.lastAccess=access;t.lastMood=person.Happiness;
        }
        void QuayStopWatching(){
            if(quayRestoreSpeed>=0&&rate==3)SetSpeed(quayRestoreSpeed);
            quayRestoreSpeed=-1;
        }
        void QuayCelebrate(string message){
            quayToast=message;quaySpark=Time.unscaledTime+4;
            if(!quiet&&feedback&&quayOpen)feedback.PlayOneShot(quayOpen,.46f*levels[1]/100);
        }

        void QuayTick(){
            if(!QuayActive||quayLobby||midnightPending||quayDay==wallet.Day)return;
            quayDay=wallet.Day;
            ref var t=ref wallet.quay;
            QuayResident();
            if(t.mode==3){
                if(wallet.Money<10000000)QuayCash(10000000-wallet.Money);
                return;
            }
            if(t.chapter>=6||t.council)return;
            int plan=QuayPlan(t);
            if(plan==3&&!t.missed&&wallet.Day>t.deadline){
                t.missed=true;t.support-=8;QuayCash(-2500);cityEdits++;
                CivicLife.Add(ref wallet.civic.paper,wallet.Day,"Winter relief crews arrive",
                    "The clinic missed its deadline. The council has spent $2,500 on emergency coverage.");
                QuayCelebrate("Relief crews hired   ·   −$2,500   ·   Finish the clinic");
            }
            int site=QuayFind(plan,true);
            if(site<0){
                if(quayRestoreSpeed>=0&&QuayFind(plan,false)<0)QuayStopWatching();
                return;
            }
            QuayStopWatching();
            var completed=t.wards[site];
            CivicLife.Add(ref wallet.civic.paper,wallet.Day,QuayName(completed,site)+" opens",
                QuayStyles[completed.style]+"   ·   "+QuayContents[plan]+"   ·   Construction started on day "+completed.day,
                QuayCell(completed,4));
            QuayCancel();
            int grant=QuayGrant(t);
            QuayCash(grant);t.council=true;cityEdits++;
            QuayCelebrate(QuayPlans[plan]+" open   ·   "+Money(grant)+" grant");
        }
        static int QuayGrant(QuayTerm t)=>t.difficulty==0?6000:t.difficulty==1?3500:1800;
        static readonly string[] QuayDebate={
            "Who pays for the commute?","Jobs or cleaner air?","Winter is coming",
            "Who gets a home visit?","What should the class inherit?","The city votes"
        };
        static readonly string[] QuayA={
            "Fund transit passes","Require filters","Buy medical supplies","Fund outreach","Plant a school grove","Start another term"
        };
        static readonly string[] QuayB={
            "Keep normal fares","Keep factory costs low","Rely on the reserve","Keep clinic visits","Take the education grant","Keep building"
        };
        static readonly string[] QuayEffects={
            "Lower fares for riders. The city covers the cost.  +4 support",
            "Cut pollution at an operating cost.  +4 support",
            "Spend $1,800 now for six extra days to open the clinic.",
            "Extend care beyond the clinic at a daily cost.  +5 support",
            "Invest $2,000 in parks on campus.  +5 support",
            "Restart in a new city. Your current save stays separate."
        };
        static readonly string[] QuaySavings={
            "Collect regular fares and keep $1,200 in the transit fund.",
            "Accept $1,500 in industrial investment. No new filters.",
            "Miss the deadline and pay $2,500 for emergency crews.  −8 support",
            "Keep $1,200 in the general fund. No extra outreach.",
            "Accept $2,500 for the final public square.",
            "Stay in this city with all six designs available."
        };
        void QuayCash(int amount){
            wallet.civicReceipts+=wallet.ApplyCash(amount);
        }
        int QuayVotes(QuayTerm t){
            int growth=Math.Sign(sim.Stats.Employed-t.openingJobs)+Math.Sign(sim.Stats.Population-t.baseline);
            return Clamp(22+sim.Stats.Happiness/3+t.support+4*growth-t.difficulty*7,5,95);
        }
        void QuayVote(bool a){
            ref var t=ref wallet.quay;
            if(!t.council)return;
            int stage=t.chapter;
            if(a&&stage==2&&wallet.Money<1800||a&&stage==4&&wallet.Money<2000){Notify("Not enough in the treasury");return;}
            if(a)t.resolutions|=1<<stage;
            switch(stage){
                case 0:wallet.TransitPass=a;if(a)t.support+=4;else QuayCash(1200);break;
                case 1:wallet.Filters=a;if(a)t.support+=4;else QuayCash(1500);break;
                case 2:
                    if(a)QuayCash(-1800);
                    t.deadline=wallet.Day+QuayLimit(t)+(a?6:0);break;
                case 3:wallet.Outreach=a;if(a)t.support+=5;else QuayCash(1200);break;
                case 4:
                    if(a){QuayCash(-2000);t.support+=5;QuayPlant();}
                    else QuayCash(2500);break;
                case 5:t.result=QuayVotes(t);break;
            }
            if(stage<5)CivicLife.Add(ref wallet.civic.paper,wallet.Day,"Council decision",
                (a?QuayA[stage]:QuayB[stage])+"   ·   Local support "+QuayVotes(t)+"%");
            else CivicLife.Add(ref wallet.civic.paper,wallet.Day,t.result>=50?"Voters renew the district mandate":"District mandate lost",
                t.result+"% support after six projects. "+sim.Stats.Employed.ToString("N0")+" residents employed.");
            t.council=false;t.chapter++;cityEdits++;quayDay=-1;
            if(stage<5){
                sim.Refresh();RefreshMap();
                QuayCelebrate("Next project   ·   "+QuayPlans[QuayPlan(t)]);
            }else if(a)LeaveCity("New term",QuayWelcome);
        }
    }
}
