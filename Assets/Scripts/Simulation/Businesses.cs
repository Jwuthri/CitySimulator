using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    // What a firm remembers. The pay and staffing moves follow FirmMove.
    public enum FirmEvent : byte { None, Opened, OpenedBranch, ClosedBranch, Failed, GaveUp, Raised=8, Lowered, Eased, Trimmed, Reopened, Paused=14 }
    public enum FirmState : byte { None, New, Steady, Growing, Struggling, ToLet }

    // A business as the rest of the game sees it. Empty premises carry the
    // name of the firm that left.
    public struct Business
    {
        public int Lot;
        public string Name,Trade;
        public int Age; // Days at this address, or -1 for a firm older than its records.
        public FirmState State;
    }

    [Serializable]
    public struct ClosedFirm {
        public int Lot,Opened,Day,Jobs,Reoccupied;
        public string Name,Trade;
        public bool Branch,Tracked;
        public int[] Workers;
        public FirmEvent Reason;
    }

    public sealed partial class CityState
    {
        // Latest first. Replaced on every change, never edited.
        public ClosedFirm[] ClosedFirms;
        public int FirmStory; // Day of the last business story in the Gazette.
    }

    public partial struct Operations
    {
        // A firm is known by its first address, plus one, and a number from the
        // day it started there if another firm came before. Branches share both.
        public int Home,Since;
        public int Opened; // First day at this address.
        public int Former; // Brand of the firm that was here before.
        public int Lease;  // Firm that will open a branch here, as address + 1.
        public int Expanded; // Day it last signed for a branch.
        public int Weekly; // What the last full week earned.
        // Part of the neighborhood's orders in its trade, in 100,000ths: this
        // week, and four to eight weeks ago.
        public int Share,ShareMark,ShareBefore;
        public long RevenueBefore; // The month before last.
        public int Shelf,Patrons; // A shop's flaws plus one and its regulars' spending, for the review.
        public int4 Past,Older; // Latest first: day, event and size.

        internal int Brand=>Home==0?0:FirmNames.Brand(Home-1,Since);
        internal bool Branch=>Home!=0&&Home-1!=Lot;
        internal long Chain=>(long)Since<<32|(uint)Home;
        internal bool SameFirm(in Operations other)=>Home!=0&&Home==other.Home&&Since==other.Since;
        internal bool Losing=>LossWeeks>=2||Weekly<0&&Capital<-8L*Weekly;
        // A smaller market share can still pay the bills. Weekly capital
        // also includes investments, so corroborate it with operating results.
        internal bool LosingMarket=>ShareBefore>0&&Share<ShareBefore&&
            Weekly<0&&LossWeeks>=2&&LastMonth.Days>=20&&LastMonth.Profit<0;

        internal void Remember(FirmEvent what,int day,int size=0){
            Older=new int4(Past.w,Older.xyz);
            Past=new int4(day<<12|(int)what<<8|math.clamp(size,0,255),Past.xyz);
        }
        internal readonly (int day,FirmEvent what,int size) Recall(int i){
            int note=i<4?Past[i]:Older[i-4];
            return (note>>12,(FirmEvent)(note>>8&15),note&255);
        }

        // The firm is gone. Its team loses their jobs in the morning, and the
        // premises are to let.
        internal void Fail(int day,int level){
            ClosedUntil=day+14;Failures++;OpeningStock=ClosingStock=0;
            FailedAgain=level<=FailedLevel&&day-FailedDay<Memory;
            FailedDay=day;FailedLevel=level;
            LastLayoffs=Crew.Hired;
        }
    }

    internal partial struct OperationsJob
    {
        // Lots where a firm opened or failed.
        public NativeList<int> News;

        // Somebody opens here, with a new name or as a branch. A branch brings
        // its cash from the shop that signed for it. If that shop can no longer
        // pay, a newcomer takes the premises.
        void Found(ref Operations r,Tile t){
            // The first firm at an address is named by it, unless the place
            // needs a trade that can fill it.
            r.Home=r.Lot+1;r.Opened=Day;r.Since=0;
            bool large=FirmNames.Large(t,Catalog.JobCapacity(t));
            // A newcomer never takes the name that just left.
            for(int k=0;k<8&&(large||r.Former!=0);k++){
                r.Since=large?-(Day*8+k+1):Day*8+k;
                if(r.Former==0||!FirmNames.Alike(r.Brand,r.Former))break;
            }
            int payer=r.Lease-1;r.Lease=0;
            if(payer>=0&&payer!=r.Lot&&Reports.TryGetValue(payer,out var parent)&&parent.Kind==r.Kind&&
                !parent.Bankrupt&&parent.Home!=0&&parent.Capital>=r.Capital*(long)CitySim.BranchReserve/100){
                parent.Capital-=r.Capital;
                parent.Remember(FirmEvent.OpenedBranch,Day);
                Reports[payer]=parent;
                r.Home=parent.Home;r.Since=parent.Since;
            }
            r.Remember(FirmEvent.Opened,Day);
            News.Add(r.Lot);
        }
    }

    // One row of the directory. A chain counts once.
    internal struct FirmRow
    {
        internal int Lot,Sites,Staff,Opened;
        internal long Revenue,Profit,Growth; // Last month. Growth is against the month before.
        internal bool Losing;
        long before;
        internal void Include(in Operations r){
            if(Sites++==0||!r.Branch){Lot=r.Lot;Opened=r.Opened;}
            Staff+=r.Crew.Hired;Losing|=r.Losing;
            Revenue+=r.LastMonth.Revenue;Profit+=r.LastMonth.Profit;
            // A site with one full month so far says nothing about growth.
            if(r.RevenueBefore>0)before+=r.RevenueBefore;
            Growth=before==0?0:(Revenue-before)*100/before;
        }
    }

    public sealed partial class CitySim
    {
        // Cash a firm needs before it opens a branch, in percent of the
        // branch's own starting cash.
        internal const int BranchReserve=200;
        const int BranchReach=48,BranchWait=90,MostSites=12,Recent=100,GiveUpShare=80;
        NativeList<int> firmNews;
        NativeList<int2> discharged;

        public Business Business(int lot){
            var r=Report(lot);
            if(!Catalog.Business(r.Kind))return default;
            var t=Tiles[lot];
            return new Business{Lot=lot,Name=FirmNames.Name(lot,t,r.Brand),Trade=FirmNames.Trade(lot,t,r.Brand),
                Age=r.Opened==0?-1:State.Day-r.Opened,State=StateOf(r)};
        }
        internal FirmState StateOf(in Operations r)=>r.Bankrupt?FirmState.ToLet:r.Losing?FirmState.Struggling:
            r.Opened>0&&State.Day-r.Opened<60?FirmState.New:r.ShareBefore>0&&r.Share*100L>=r.ShareBefore*105L?FirmState.Growing:FirmState.Steady;

        // Other firms that sell to the same neighborhood, those in the same
        // trade first and then the largest. The firm's own branches don't count.
        internal void Rivals(int lot,List<int> into,int most=3){
            into.Clear();
            var r=Report(lot);
            if(!Catalog.Business(r.Kind))return;
            int zone=NeighborhoodOf(lot);
            string trade=FirmNames.Trade(lot,Tiles[lot],r.Brand);
            var found=new List<(bool same,int demand,int lot)>();
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(id==lot||!reports.TryGetValue(id,out var other)||other.Kind!=r.Kind||other.Bankrupt||
                    other.SameFirm(r)||NeighborhoodOf(id)!=zone)continue;
                found.Add((FirmNames.Trade(id,Tiles[id],other.Brand)==trade,other.Demand,id));
            }
            found.Sort((a,b)=>a.same!=b.same?b.same.CompareTo(a.same):a.demand!=b.demand?b.demand.CompareTo(a.demand):a.lot.CompareTo(b.lot));
            for(int i=0;i<found.Count&&i<most;i++)into.Add(found[i].lot);
        }
        // Open addresses of the firm, including this one.
        internal void Branches(int lot,List<int> into){
            into.Clear();
            var r=Report(lot);
            if(r.Home==0)return;
            for(int i=0;i<BuildingCount;i++){
                int id=BuildingId(i);
                if(reports.TryGetValue(id,out var other)&&!other.Bankrupt&&other.SameFirm(r))into.Add(id);
            }
            into.Sort();
        }
        internal List<FirmRow> Firms(){
            var rows=new List<FirmRow>();
            var chains=new Dictionary<long,int>();
            for(int i=0;i<BuildingCount;i++){
                if(!reports.TryGetValue(BuildingId(i),out var r)||!Catalog.Business(r.Kind)||r.Bankrupt||r.Home==0)continue;
                if(!chains.TryGetValue(r.Chain,out int k)){chains[r.Chain]=k=rows.Count;rows.Add(default);}
                var row=rows[k];row.Include(r);rows[k]=row;
            }
            return rows;
        }

        // Signs, titles and search read the brand from the tile.
        void MirrorBrand(int lot){
            int brand=reports.TryGetValue(lot,out var r)&&!r.Cleared?r.Brand:0;
            if(Tiles[lot].brand==brand)return;
            Tiles[lot].brand=brand;
            var t=map[lot];t.brand=brand;map[lot]=t;
        }

        void PublishFirms(int day){
            if(firmNews.Length==0)return;
            List<ClosedFirm> closed=null;
            ClosedFirm[] updated=null;
            // Link the release recorded by employment, before anyone signs a
            // new contract. Older saves only know the size of the former team.
            Dictionary<int,List<int>> released=null;
            if(Region==null&&discharged.Length>0){
                released=new();
                foreach(var pair in discharged){
                    if(!released.TryGetValue(pair.x,out var ids))released[pair.x]=ids=new();
                    ids.Add(pair.y);
                }
            }
            int story=-1,weight=9;
            foreach(int lot in firmNews){
                MirrorBrand(lot);
                if(day==0||!reports.TryGetValue(lot,out var r)||r.Cleared)continue;
                if(r.Bankrupt){
                    var firm=Business(lot);
                    (closed??=new()).Add(new ClosedFirm{Lot=lot,Opened=r.Opened,Day=day,Jobs=r.LastLayoffs,
                        Name=firm.Name,Trade=firm.Trade,Branch=r.Branch,Reason=r.Recall(0).what,
                        Tracked=Region==null,Workers=released!=null&&released.TryGetValue(lot,out var ids)?ids.ToArray():Array.Empty<int>()});
                    if(r.LastLayoffs>weight){weight=r.LastLayoffs;story=lot;}
                }else{
                    if(Region==null&&r.Opened==day&&State.ClosedFirms!=null){
                        var history=updated??State.ClosedFirms;
                        for(int i=0;i<history.Length;i++){
                            if(history[i].Lot!=lot)continue;
                            if(history[i].Reoccupied==0&&history[i].Tracked&&day>history[i].Day){
                                updated??=(ClosedFirm[])history.Clone();
                                updated[i].Reoccupied=day;
                            }
                            break;
                        }
                    }
                    if((r.Branch||r.Former!=0)&&r.Crew.Positions>weight){weight=r.Crew.Positions;story=lot;}
                }
            }
            firmNews.Clear();
            if(updated!=null)State.ClosedFirms=updated;
            if(closed!=null){
                closed.Reverse();
                var past=State.ClosedFirms??Array.Empty<ClosedFirm>();
                foreach(var firm in past)if(closed.Count<Recent)closed.Add(firm);
                State.ClosedFirms=closed.ToArray();
            }
            // One story in ten days, about the most jobs.
            if(story<0||day-State.FirmStory<10&&State.FirmStory>0)return;
            State.FirmStory=day;
            var news=Report(story);var about=Business(story);
            string place=about.Trade+" in "+NeighborhoodName(NeighborhoodOf(story));
            if(news.Bankrupt)CivicLife.Add(ref State.civic.paper,day,about.Name+" closes",place+"   ·   "+news.LastLayoffs+" jobs lost",story);
            else if(news.Branch){
                var sites=new List<int>();Branches(story,sites);
                CivicLife.Add(ref State.civic.paper,day,about.Name+" opens a branch",place+"   ·   "+sites.Count+" addresses",story);
            }else CivicLife.Add(ref State.civic.paper,day,about.Name+" opens",place+"   ·   Formerly "+FirmNames.Name(story,Tiles[story],news.Former),story);
        }

        int competitiveExits,competitiveLayoffs;
        // Every eight weeks owners with persistent losses in a profitable
        // market may leave. Keep the vacancy cap and player protections.
        // Spread competitive reviews over eight weekly cohorts. Insolvency
        // still closes immediately and the full-cycle exit cap is unchanged.
        internal static bool ReviewDue(int lot,int day)=>
            (math.hash(new int2(lot,9117))&7u)==(uint)((day/ReviewEvery)&7);
        internal static int ExitBudget(int firms,int day){
            int count=firms/GiveUpShare,week=day/ReviewEvery&7;
            if(count<8)return week==0?count:0;
            return count*(week+1)/8-count*week/8;
        }

        IEnumerator<int> GiveUp(int day,ReviewBudget budget){
            var trade=new (long week,long posts,int firms)[Homes.Zones*3];
            var weak=new List<(long rate,int lot)>();
            int firms=0,shut=0;
            int Market(int id,in Operations r)=>NeighborhoodOf(id)*3+ZoneEconomy.Sector(r.Kind);
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return 0;budget.Restart();}
                int id=BuildingId(i);
                if(!reports.TryGetValue(id,out var r)||!Catalog.Business(r.Kind)||r.Cleared)continue;
                if(r.Bankrupt){shut++;continue;}
                firms++;
                int k=Market(id,r);
                trade[k].week+=r.Weekly;trade[k].posts+=r.Crew.Positions;trade[k].firms++;
            }
            int most=ExitBudget(firms,day);
            if(shut*25>firms||most==0)yield break;
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return 0;budget.Restart();}
                int id=BuildingId(i);
                if(!reports.TryGetValue(id,out var r)||!Catalog.Business(r.Kind)||r.Cleared||r.Bankrupt||r.ManualTerms||r.ManualHiring||
                    day-r.Opened<Operations.Memory/2||r.Failures>0&&day-r.FailedDay<Operations.Memory||
                    !r.LosingMarket||firms>=8*GiveUpShare&&!ReviewDue(id,day))continue;
                var m=trade[Market(id,r)];
                int posts=math.max(1,r.Crew.Positions);
                if(m.firms<4||m.week<=0)continue;
                // Profit per post, in thousandths of the local average.
                weak.Add(((long)(r.Weekly*1000.0*m.posts/((double)m.week*posts)),id));
            }
            weak.Sort();
            for(int i=0;i<weak.Count&&i<most;i++){
                if(budget.Due()){yield return 0;budget.Restart();}
                int id=weak[i].lot;var r=reports[id];
                competitiveExits++;competitiveLayoffs+=r.Crew.Hired;
                r.Remember(FirmEvent.GaveUp,day,r.Crew.Hired);
                r.Fail(day,map[id].level);
                r.Capital=0;
                reports[id]=r;firmNews.Add(id);
            }
        }

        // Addresses are sorted, so each row in the reachable diamond is a
        // contiguous range. Preserve address order for ties between firms.
        internal static IEnumerable<int> BranchCandidates(List<int> rich,int lot,int width){
            if(rich.Count==0)yield break;
            int x=lot%width,y=lot/width;
            int last=math.min(width-1,y+BranchReach);
            for(int row=math.max(0,y-BranchReach);row<=last;row++){
                int radius=BranchReach-math.abs(row-y);
                int start=row*width+math.max(0,x-radius);
                int end=row*width+math.min(width-1,x+radius);
                int at=rich.BinarySearch(start);
                if(at<0)at=~at;
                for(;at<rich.Count&&rich[at]<=end;at++)yield return rich[at];
            }
        }

        // Once a week, after firms have reviewed their own books.
        IEnumerator<int> ReviewChains(int day,ReviewBudget budget,int[] localGap){
            var chains=new Dictionary<long,List<int>>();
            var vacant=new List<int>();var rich=new List<int>();
            var signed=new HashSet<long>();
            for(int i=0;i<BuildingCount;i++){
                if(budget.Due()){yield return 0;budget.Restart();}
                int id=BuildingId(i);
                var t=map[id];
                bool known=reports.TryGetValue(id,out var r);
                if(t.build>0){
                    if(t.level>1||!Catalog.Business(t.kind)&&!Catalog.Mixed(t))continue;
                    if(known&&r.Lease!=0)Signed(r.Lease-1);else vacant.Add(id);
                    continue;
                }
                if(!known||!Catalog.Business(r.Kind)||r.Cleared||r.Home==0)continue;
                if(r.Bankrupt){
                    if(r.Lease!=0)Signed(r.Lease-1);
                    else if(r.ClosedUntil-day<=(LocalDemand(id)?2:1)*ReviewEvery&&
                        !r.Barred(t.level,day)&&t.connected&&t.power&&t.water)vacant.Add(id);
                    continue;
                }
                if(r.Branch){
                    if(!chains.TryGetValue(r.Chain,out var sites))chains[r.Chain]=sites=new List<int>();
                    sites.Add(id);
                }
                if(day>=BranchWait&&day-r.Opened>=BranchWait&&day-r.Expanded>=BranchWait&&r.LossWeeks==0&&r.Weekly>0&&
                    r.LastMonth.Profit>0&&!CityPlaces.DiningLot(id,t))rich.Add(id);
            }
            bool LocalDemand(int id){
                int zone=ZoneFor(id);
                return zone>=0&&localGap[zone]>0;
            }
            void Signed(int payer){if(reports.TryGetValue(payer,out var p))signed.Add(p.Chain);}

            // The first address still trades unless it failed or was cleared.
            var order=new List<long>(chains.Keys);order.Sort();
            foreach(long chain in order){
                if(budget.Due()){yield return 0;budget.Restart();}
                var sites=chains[chain];
                int first=(int)(uint)chain-1;
                if(reports.TryGetValue(first,out var home)&&home.Chain==chain&&!home.Bankrupt)sites.Add(first);
                sites.Sort();
                if(sites.Count>1)Retreat(sites,day);
            }

            // Newcomers get the other half of the empty premises.
            vacant.Sort();rich.Sort();
            foreach(int id in vacant){
                reports.TryGetValue(id,out var site);
                if((math.hash(new int3(id,site.FailedDay,4177))&1)==0)continue;
                var t=map[id];
                var kind=Catalog.Mixed(t)?Kind.Shops:t.kind;
                int cost=math.max(1,Catalog.JobCapacity(t))*1700,best=-1;long most=0;
                string left=t.build>0?null:FirmNames.Name(id,t,site.Brand);
                foreach(int payer in BranchCandidates(rich,id,size)){
                    if(budget.Due()){yield return 0;budget.Restart();}
                    var r=reports[payer];
                    if(r.Kind!=kind||r.Since<0!=FirmNames.Large(t,Catalog.JobCapacity(t))||r.Bankrupt||r.Expanded==day||r.Capital<cost*(long)BranchReserve/100+math.max(0,r.DailyCosts*30L)||
                        FirmNames.Premises(map[payer])!=FirmNames.Premises(t)||
                        signed.Contains(r.Chain)||
                        chains.TryGetValue(r.Chain,out var sites)&&sites.Count>=MostSites)continue;
                    // The best week per post goes first. The list is in address order.
                    long week=r.Weekly*1000L/math.max(1,r.Crew.Positions);
                    if(week>most&&(left==null||FirmNames.Name(payer,map[payer],r.Brand)!=left)){most=week;best=payer;}
                }
                if(best<0)continue;
                var parent=reports[best];
                parent.Expanded=day;reports[best]=parent;
                signed.Add(parent.Chain);
                if(site.Kind!=kind)site=new Operations{Kind=kind,Lot=id,ClosedUntil=int.MaxValue};
                // A financed branch with local candidates can recruit a
                // week earlier. Keep the initial closure and normal cash test.
                if(site.Bankrupt&&site.ClosedUntil!=int.MaxValue&&t.build==0&&LocalDemand(id)){
                    site.ClosedUntil=math.min(site.ClosedUntil,day+ReviewEvery);
                    localGap[ZoneFor(id)]-=Catalog.JobCapacity(t);
                }
                site.Lease=best+1;reports[id]=site;
            }
        }

        // When one address is about to run dry, the chain closes its weakest one
        // and moves what cash that has to the one in need.
        internal void Retreat(List<int> sites,int day){
            int weakest=-1,poorest=-1;long low=long.MaxValue,cash=long.MaxValue;bool trouble=false;
            foreach(int id in sites){
                var r=reports[id];
                trouble|=r.LossWeeks>=2&&r.Capital<-4L*r.Weekly;
                long week=r.Weekly*1000L/math.max(1,r.Crew.Positions);
                if(week<low){low=week;weakest=id;}
            }
            if(!trouble||low>=0)return;
            foreach(int id in sites)if(id!=weakest&&reports[id].Capital<cash){cash=reports[id].Capital;poorest=id;}
            var shut=reports[weakest];var kept=reports[poorest];
            kept.Capital=(int)math.min(1000000000L,(long)kept.Capital+math.max(0,shut.Capital));
            kept.Remember(FirmEvent.ClosedBranch,day);
            reports[poorest]=kept;
            shut.Capital=math.min(0,shut.Capital);
            shut.Fail(day,map[weakest].level);
            shut.Remember(FirmEvent.Failed,day,shut.LastLayoffs);
            reports[weakest]=shut;
            firmNews.Add(weakest);
        }
    }
}
