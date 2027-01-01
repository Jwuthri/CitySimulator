using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using Stopwatch=System.Diagnostics.Stopwatch;

namespace Haven
{
    public enum FirmMove : byte { None, Raised, Lowered, Eased, Trimmed, Reopened, Automatic, Paused }

    public partial struct Operations
    {
        // Pay the player set by hand. The firm never edits it.
        public bool ManualTerms;
        // Shoppers' preference in percent around the area's average of zero.
        public int Appeal;
        public int ReviewDay, ReviewCapital, ShortWeeks, LossWeeks, FullWeeks;
        public FirmMove Move;
        public int MoveDay, MoveSize, MoveWeeks, MoveHired;
        // A firm keeps the cash for sixty days of its costs. Owners take out the
        // rest over a few weeks.
        internal int Drawings=>(int)(math.max(0,Capital-60L*DailyCosts)/4);
        // Closed posts, filled in for saves only. A real city's save leaves
        // out the tiles of its surveyed shops and offices.
        public int Held;

        static readonly string[] Few={"no","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve"};
        string Weeks=>(MoveWeeks<Few.Length?Few[MoveWeeks]:MoveWeeks.ToString())+(MoveWeeks==1?" week":" weeks");
        string Posts=>MoveSize==1?"1 post":MoveSize+" posts";
        public string Decision=>Move switch{
            FirmMove.Raised=>$"Raised pay {MoveSize}% after {Weeks} short of staff",
            FirmMove.Lowered=>$"Lowered pay {MoveSize}% after {Weeks} of losses",
            FirmMove.Eased=>$"Lowered pay {MoveSize}% after {Weeks} fully staffed",
            FirmMove.Trimmed=>$"Closed {Posts} after {Weeks} of losses",
            FirmMove.Reopened=>$"Reopened {Posts} to meet demand",
            FirmMove.Automatic=>"Pay is back under company control",
            FirmMove.Paused=>$"Paused hiring for {Posts} while nearby firms also have vacancies",
            _=>""};

        // How much a shop puts shoppers off, in quarter blocks of walking.
        // Empty shelves or a short team, short opening hours, a small range.
        internal static int Flaws(in Operations r){
            int missed=math.max(0,r.Demand-r.Today.Customers);
            return math.max(0,28+(r.Demand>0?missed*25/r.Demand:0)+
                math.max(0,720-(r.ClosingMinute-r.OpeningMinute))/30-3*math.floorlog2(math.max(1,r.Crew.Positions)));
        }
        // Price bands run from budget to premium. Zero suits everyone.
        internal static int Mismatch(int market,int band)=>market==0?4:band==1?market*4:
            band==0?market==1?0:24:market==2?0:16;
    }

    internal partial struct Network
    {
        // Shared by the sum over all sellers and by each seller's own share,
        // so preferences move a fixed budget around. Posts a firm holds back
        // still leave it with its floor space and its customers.
        internal int SalesWeight(Tile t,int posts,int appeal){
            // Routine purchases follow floor space. Only the discretionary
            // half shifts between sellers with income and store preference.
            // Both the district total and each firm's share use this weight.
            // Discretionary purchases shift between existing sellers. A terrace
            // attracts diners only while the shop has working utilities.
            int frontage=t.power&&t.water&&t.connected&&t.studioTrade>0&&t.studioTrade<=3?
                (t.studioTrade==1?8:t.studioTrade==2?12:10):0;
            int preference=OrderWeight(t)*(100+appeal+frontage);
            return (int)((long)(posts+t.condition.suspended)*(10000+preference)/200);
        }
    }

    public sealed partial class CitySim
    {
        internal const int ReviewEvery=7;
        // Landlords ask for this part, in percent, of what the average firm in
        // the trade and neighborhood earns before rent, so a firm that sells less
        // than its rivals loses money. A lease moves a sixth of the way a month.
        const int RentShare=70,RentPace=6;
        // Company pay in percent around base. A firm goes below base only to stop
        // its losses. Staff who find better pay leave, and then it has to raise.
        internal const int LowestPay=-20;
        // Rebuilt by every census: a shop's flaws, or -1 when nobody can shop
        // there, and the spending of the households that prefer it.
        NativeArray<int> shelves,patrons;

        // Kept with the books the evening before a review, so a city that is
        // saved that night decides the same.
        void NotePatrons(int day){
            if((day+1)%ReviewEvery!=0)return;
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(!reports.TryGetValue(id,out var r)||r.Shelf==shelves[id]+1&&r.Patrons==patrons[id])continue;
                r.Shelf=shelves[id]+1;r.Patrons=patrons[id];reports[id]=r;
            }
        }

        // Companies decide once a week from finished days only, before the next
        // census opens. The map, payroll and hiring then all see one decision.
        void ReviewFirms(){
            if((State.Day+1)%ReviewEvery!=0)return;
            using var review=WeeklyReview(false);
            while(review.MoveNext()){}
        }

        struct ReviewBudget
        {
            readonly bool streamed;
            int checkedCount;
            long deadline;
            public ReviewBudget(bool streamed){
                this.streamed=streamed;checkedCount=0;deadline=0;Restart();
            }
            public void Restart()=>deadline=Stopwatch.GetTimestamp()+Stopwatch.Frequency/500;
            public bool Due()=>streamed&&(checkedCount++&127)==0&&Stopwatch.GetTimestamp()>=deadline;
            public bool Expired=>streamed&&Stopwatch.GetTimestamp()>=deadline;
        }

        // A default handle yields to rendering between batches of firms. A
        // real handle lets PollDay wait for the roster scan without blocking.
        IEnumerator<JobHandle> WeeklyReview(bool streamed){
            int day=State.Day+1;
            var budget=new ReviewBudget(streamed);
            var areas=new Dictionary<int,(long spent,long size)>();
            // Posts each district can close before its job seekers run short
            // of openings. Keep two vacancies for each of them, and one post
            // in a hundred open. Beyond that, layoffs only cut spending.
            var spare=new Dictionary<int,int>();
            // Hiring is network-wide, but an open post across town may be
            // unreachable. Use the last completed local roster for expansion.
            var localGap=new int[ZoneCount];
            // Higher pay can draw distant applicants only where people
            // actually rejected openings for the trip on this network.
            var stranded=new HashSet<int>();
            for(int z=0;z<ZoneCount;z++)
                if(ZoneLabor(z).OutOfReach>0)stranded.Add(ZoneAt(z).Group);
            var hiring=new Dictionary<int,(int posts,int recruiting)>();
            var orders=new long[Homes.Zones*3];
            // Rents follow the last full month, once a month.
            bool leases=day%30<ReviewEvery;
            var trade=new (long earned,long floor)[Homes.Zones*3];
            // Orders filled and received by the factories and offices of an area.
            var filled=new Dictionary<int,(long sold,long asked)>();
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return default;budget.Restart();}
                int id=BuildingId(i),group=map[id].group;
                var r=Report(id);
                if(Catalog.Business(r.Kind)){
                    int sector=ZoneEconomy.Sector(r.Kind),k=NeighborhoodOf(id)*3+sector;
                    orders[k]+=r.Demand;
                    if(!r.Bankrupt&&r.LastMonth.Days>=20){
                        trade[k].earned+=r.LastMonth.Profit/r.LastMonth.Days+r.Rent;trade[k].floor+=Floor(id);
                        if(sector>0){
                            filled.TryGetValue(group*3+sector,out var f);
                            filled[group*3+sector]=(f.sold+r.LastMonth.Customers,f.asked+r.LastMonth.Customers+r.LastMonth.Missed);
                        }
                    }
                }
                spare.TryGetValue(group,out int open);
                if(Catalog.Business(r.Kind)&&!r.Bankrupt&&!r.ManualHiring){
                    open+=r.Crew.Vacancies*100-r.Crew.Positions;
                    hiring.TryGetValue(group,out var total);
                    hiring[group]=(total.posts+r.Crew.Positions,total.recruiting+(r.Crew.Vacancies>0?1:0));
                }
                spare[group]=open-dailyStaff[i].SeekingWork*200;
                int zone=ZoneFor(id);
                if(zone>=0)localGap[zone]+=dailyStaff[i].SeekingWork-
                    (Catalog.Business(r.Kind)&&!r.Bankrupt&&!r.ManualHiring?r.Crew.Vacancies:0);
                if(r.Shelf==0)continue;
                areas.TryGetValue(group,out var a);
                areas[group]=(a.spent+r.Patrons,a.size+Pull(id));
            }
            foreach(int group in new List<int>(spare.Keys))spare[group]/=100;
            bool downturn=State.economy.phase==2||State.frozenJobs>0;
            // Start elsewhere each week, so the same firms don't always go first.
            int start=BuildingCount==0?0:(int)(math.hash(new int2(day,911))%(uint)BuildingCount);
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return default;budget.Restart();}
                int id=BuildingId((i+start)%BuildingCount);
                if(!Catalog.Business(map[id].kind)&&!Catalog.Mixed(map[id]))continue;
                if(!reports.TryGetValue(id,out var r)||!Catalog.Business(r.Kind)||r.Bankrupt||
                    r.Today.Days==0||r.Capital+r.Today.Profit<0)continue;
                bool steady=r.ReviewDay==day-ReviewEvery;
                long earned=(long)r.Capital-r.ReviewCapital;
                if(r.Shelf>0&&areas.TryGetValue(map[id].group,out var area)&&area.spent>0){
                    double fair=r.Patrons*(double)area.size/(area.spent*(double)Pull(id));
                    // Half of this reaches a shop's sales, and many shops keep
                    // only a tenth of those. A wider swing sinks whole streets
                    // while the favorites are sold out.
                    int target=Math.Clamp((int)(200*fair/(1+fair))-100,-20,30);
                    // Close to break-even a shop discounts to keep its
                    // customers. The margin is a tenth of the week's wages,
                    // before rent, which is due from its rivals as well.
                    if(steady&&(earned+r.Rent*(long)ReviewEvery)*300<r.Payroll*(long)ReviewEvery)target=Math.Max(0,target);
                    int gap=target-r.Appeal;
                    r.Appeal+=gap/4+Math.Sign(gap%4);
                }
                // Clients drift from a firm that turns orders away to one that fills them.
                else if(r.Kind!=Kind.Shops&&r.LastMonth.Days>=20&&filled.TryGetValue(map[id].group*3+ZoneEconomy.Sector(r.Kind),out var all)&&all.sold>0){
                    long asked=r.LastMonth.Customers+r.LastMonth.Missed;
                    double fair=asked==0?1:r.LastMonth.Customers*(double)all.asked/(asked*(double)all.sold);
                    int gap=Math.Clamp((int)(200*fair/(1+fair))-100,-20,30)-r.Appeal;
                    r.Appeal+=gap/4+Math.Sign(gap%4);
                }
                if(leases&&r.LastMonth.Days>=20){
                    var m=trade[NeighborhoodOf(id)*3+ZoneEconomy.Sector(r.Kind)];
                    int asking=m.floor==0?0:(int)(Math.Max(0,m.earned)*RentShare*Floor(id)/(m.floor*100));
                    r.Rent=RenewShopLease(r,asking);
                }
                r.Capital-=r.Drawings;
                r.ReviewDay=day;r.ReviewCapital=r.Capital;
                r.Weekly=steady?(int)Math.Clamp(earned,int.MinValue,int.MaxValue):0;
                r.Share=(int)(r.Demand*100000L/Math.Max(1,orders[NeighborhoodOf(id)*3+ZoneEconomy.Sector(r.Kind)]));
                if(day%28==0){r.ShareBefore=r.ShareMark;r.ShareMark=r.Share;}
                if(steady){
                    int room=spare[map[id].group];
                    int zone=ZoneFor(id);
                    int gap=zone<0?0:localGap[zone],before=room;
                    hiring.TryGetValue(map[id].group,out var market);
                    // Two employers bidding for one crew is wage competition.
                    // Require at least two other recruiters before inferring
                    // a network-wide shortage from unfilled positions.
                    int excess=market.recruiting>=3?room-market.posts/10:0;
                    Decide(id,day,earned,downturn,gap,excess,stranded.Contains(map[id].group),ref room,ref r);
                    if(zone>=0)localGap[zone]-=room-before;
                    spare[map[id].group]=room;
                }
                else r.ShortWeeks=r.LossWeeks=r.FullWeeks=0;
                reports[id]=r;
            }
            if(!downturn&&living>0){
                using var promotions=Promote(streamed);
                while(promotions.MoveNext())yield return promotions.Current;
                budget.Restart();
            }
            if(day>=56&&!downturn){
                using var exits=GiveUp(day,budget);
                while(exits.MoveNext())yield return default;
            }
            if(budget.Expired){yield return default;budget.Restart();}
            using var chains=ReviewChains(day,budget,localGap);
            while(chains.MoveNext())yield return default;
        }

        // A staffed shop can negotiate a turnover lease before a loss
        // forces layoffs. The owner wants at least half the neighborhood
        // asking rent. Past losses stay on the tenant's books.
        internal static int RenewShopLease(in Operations firm,int asking){
            int rent=firm.Rent;
            int next=asking<rent||firm.LastMonth.Profit>0?rent+(asking-rent)/RentPace:rent;
            int days=firm.LastMonth.Days;
            if(firm.Kind!=Kind.Shops||firm.Bankrupt||days<20||firm.LastMonth.Customers==0||
               firm.Crew.Positions<=0||firm.Crew.Hired*5L<firm.Crew.Positions*4L)return next;
            long trading=firm.LastMonth.Profit+(long)days*rent;
            if(trading<=0)return next;
            long offer=Math.Max(asking/2,85*trading/(100L*days));
            return (int)Math.Min(next,offer);
        }

        int Floor(int id)=>Catalog.JobCapacity(map[id])+map[id].condition.suspended;
        // A bigger shop is expected to draw more, but not in proportion.
        long Pull(int id)=>(long)Math.Round(100*Math.Sqrt(Catalog.JobCapacity(map[id])+map[id].condition.suspended));

        // An empty shift cannot show a payroll saving or a successful prior
        // raise. Bid weekly while orders go unfilled and the factory can fund
        // eight more weeks at the new rate. Further raises use normal reviews.
        internal static bool FactoryBid(in Operations r,long earned,bool downturn){
            if(downturn||r.Kind!=Kind.Industry||r.Bankrupt||r.ManualTerms||r.ManualHiring||
               r.WagePremium>=20||r.Crew.Hired*2>=r.Crew.Positions||
               r.Today.Missed<=0||r.Demand<=r.ServiceLimit||r.Today.Customers<r.ServiceLimit)return false;
            long bill=(r.Payroll*5L*ReviewEvery+2999)/3000;
            return r.Capital>8L*Math.Max(0L,bill-earned);
        }

        void Decide(int id,int day,long earned,bool downturn,int gap,int excess,bool distantApplicants,ref int room,ref Operations r){
            var crew=r.Crew;
            int held=map[id].condition.suspended,posts=crew.Positions,full=posts+held;
            // Missing staff only matter when they cost the firm orders.
            bool busy=r.Demand*10L>r.ServiceLimit*9L;
            // Even a nearly staffed firm can lose orders at its service
            // limit. A stock shortage alone should not trigger a pay race.
            bool vacant=crew.Vacancies>0&&(crew.Vacancies*10>=posts||
                r.Today.Missed>0&&r.Today.Customers>=r.ServiceLimit&&r.Demand>r.ServiceLimit);
            r.ShortWeeks=busy&&!r.ManualHiring&&(vacant||held>0)?r.ShortWeeks+1:0;
            r.LossWeeks=earned<0?r.LossWeeks+1:0;
            r.FullWeeks=crew.Vacancies==0&&earned>=0?r.FullWeeks+1:0;
            // Wait eight weeks before turning the last decision around.
            bool settled=r.Move==FirmMove.None||r.Move==FirmMove.Automatic||day-r.MoveDay>=56;
            // With under eight weeks of cash left, act on the first bad week
            // and take more than one step.
            bool urgent=r.Capital<=-earned*8;
            bool losing=r.LossWeeks>=2||r.LossWeeks>0&&urgent;
            bool reserves=r.Capital>-earned*12;

            // The player runs this team, or new owners took over. Give back
            // any post held earlier.
            if((r.ManualHiring||r.Move==FirmMove.None)&&held>0&&!downturn)Hold(id,0,day,false);

            // Even a busy firm cannot fill a whole shift when the network
            // has an excess of openings after reserving two per applicant.
            // Retain a recruiting slot and every filled post. Reassess after
            // eight weeks, or reopen sooner if local workers become available.
            if(!downturn&&!losing&&!r.ManualHiring&&!r.ManualTerms&&
                day-r.Opened>=56&&excess>0&&gap<=0&&crew.Vacancies>1&&crew.Vacancies*5L>=posts&&
                (settled||r.Move==FirmMove.Raised&&r.ShortWeeks>=3)){
                int pause=Math.Min(excess,Math.Min(crew.Vacancies-1,Math.Max(1,posts/5)));
                pause=Math.Min(pause,posts-(full+1)/2);
                if(pause>0){
                    Hold(id,held+pause,day,false);room-=pause;
                    Record(ref r,FirmMove.Paused,day,pause,0);
                    return;
                }
            }
            bool bid=distantApplicants&&(settled||r.Move==FirmMove.Raised)&&FactoryBid(r,earned,downturn);
            if(vacant&&(bid||r.ShortWeeks>=3)&&!r.ManualTerms&&r.WagePremium<30){
                // Afford the raise twice over from the week's profit. A firm
                // losing money on empty posts may spend its reserves instead.
                long bill=r.Payroll*5L*ReviewEvery/3000;
                bool empty=crew.Hired*2<posts;
                bool afford=earned>2*bill||earned<0&&empty&&r.Capital>(bill-earned)*12;
                // Give up after two raises that brought nobody in, unless most
                // posts stand empty. A district without spare labor gets no pay race.
                bool worked=r.WagePremium<10||crew.Hired>r.MoveHired||empty&&settled;
                if(bid||afford&&(r.Move==FirmMove.Raised?worked:settled)){
                    r.WagePremium+=5;
                    Record(ref r,FirmMove.Raised,day,5,r.ShortWeeks);
                    return;
                }
            }
            // Lower pay saves nothing when empty posts cause the loss. Factories
            // draw few applicants as it is, so they never go below base pay.
            if(losing&&!r.ManualTerms&&crew.Hired>0&&
                r.WagePremium>(r.Kind!=Kind.Industry&&crew.Vacancies==0?LowestPay:0)&&!(busy&&vacant&&reserves)){
                r.WagePremium-=5;
                Record(ref r,FirmMove.Lowered,day,5,r.LossWeeks);
                if(!urgent)return;
            }
            if(losing){
                if(downturn||r.ManualHiring)return;
                // Close empty posts first. When cash runs short, let go of at
                // most a tenth of the team a week. Keep half the floor and
                // enough hands for the orders.
                int staff=crew.Hired;
                if(urgent&&!vacant&&crew.Contracts==0&&staff>crew.Absent){
                    int perWorker=Math.Max(1,r.ServiceLimit/staff);
                    int needed=busy?0:(int)Math.Min(full,(r.Demand*115L/100+perWorker-1)/perWorker);
                    staff=Math.Max(needed,staff-Math.Max(1,posts/10));
                }
                // An empty post costs the district one opening. A layoff also
                // adds a seeker, who needs two more.
                int empty=Math.Min(crew.Vacancies,Math.Max(0,room));
                int cut=staff<crew.Hired?Math.Min(crew.Hired-staff,Math.Max(0,room-crew.Vacancies)/2):0;
                int keep=Math.Max((full+1)/2,posts-empty-cut);
                if(keep>=posts)return;
                room-=posts-keep+Math.Max(0,crew.Hired-keep);
                Hold(id,full-keep,day,keep<crew.Hired);
                Record(ref r,FirmMove.Trimmed,day,posts-keep,r.LossWeeks);
            }else if(earned>0&&!vacant&&held>0&&!downturn&&!r.ManualHiring&&
                     (r.Move!=FirmMove.Paused||gap>0||settled&&excess<=0)&&
                     (r.ShortWeeks>=2&&(settled||r.Move!=FirmMove.Trimmed)||settled&&r.FullWeeks>=4)){
                // A fully staffed team can trial a few extra posts once the
                // weekly margin pays for them. A service queue is stronger
                // evidence and still warrants the faster expansion rate.
                int pace=r.ShortWeeks>=2?10:20;
                int affordable=(int)Math.Min(int.MaxValue,earned/Math.Max(1,r.DailyCosts*7L/Math.Max(1,posts)));
                int open=Math.Min(held,Math.Max(1,full/pace));
                if(pace==20){
                    // Trial posts only when the profit covers them. Expand
                    // faster where a local hire could fill the next shift.
                    if(gap>0)open=Math.Min(held,Math.Min(affordable,Math.Max(open,Math.Min(gap,full/10))));
                    if(open<=0||affordable<open)return;
                }
                Hold(id,held-open,day,false);room+=open;
                Record(ref r,FirmMove.Reopened,day,open,r.ShortWeeks);
            }else if(r.FullWeeks>=12&&!r.ManualTerms&&r.WagePremium>0&&settled){
                r.WagePremium-=5;
                Record(ref r,FirmMove.Eased,day,5,r.FullWeeks);
            }
        }

        static void Record(ref Operations r,FirmMove move,int day,int size,int weeks){
            r.Move=move;r.MoveDay=day;r.MoveSize=size;r.MoveWeeks=weeks;r.MoveHired=r.Crew.Hired;
            r.Remember((FirmEvent)(7+(int)move),day,size);
            r.ShortWeeks=r.FullWeeks=0;
        }

        // Same held-back posts and redundancy round as the monthly downturn.
        void Hold(int id,int posts,int day,bool layoffs){
            var t=Tiles[id];
            t.condition.suspended=posts;
            t.condition.review=layoffs?day:0;
            Tiles[id]=map[id]=t;
            // Traffic forecasts use effective job capacity. Invalidate the
            // network before the census, just as reloading the map would.
            counts[3]=1;
            stableParcels=false;
        }

        // Hand pay back to the company. It keeps today's level as its start.
        public bool SetAutomaticPay(int lot){
            if(!reports.TryGetValue(lot,out var r)||r.Bankrupt||!Catalog.Business(r.Kind))return false;
            r.ManualTerms=false;
            r.Move=FirmMove.Automatic;r.MoveDay=State.Day;
            r.ShortWeeks=r.LossWeeks=r.FullWeeks=0;
            reports[lot]=r;
            return true;
        }
    }
}
