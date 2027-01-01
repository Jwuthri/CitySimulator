using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    // What builders ask of a bare lot before they put up its first floor. The
    // same answer decides permits, openings, forecasts and the inspector.
    internal struct Builders
    {
        // The book pays these percents of a new home's price for the works and
        // the land.
        internal const int WorksShare=62,LandShare=14;
        internal int Rate,Aid,Social,Day;
        internal long Credit; // What the banks can still lend.
        internal static long Works(int posts)=>(long)posts*UpgradeCase.PostArea*UpgradeCase.FloorCost(1);
        // Developers make up what a bank cannot lend them for homes. Firms borrow
        // their full share.
        internal static long Loan(long cost)=>cost*65/100;

        // Everything a developer pays for new homes, with half a year of interest.
        internal static long Spend(long cost,long land,int levy,int aid,int rate){
            long spend=cost+land+cost*(1+levy-math.min(10,aid))/100;
            return spend+spend*65/100*(rate+150)/20000;
        }
        // Percent of its cost that the building earns.
        internal Permit Ask(Tile t,int demand,in ZoneEconomy zone,in Network net,in Operations past,out int earns){
            if(t.kind==Kind.Homes){
                // Homes sell at the local price. Those without residents stay
                // unsold, and the housing office takes its share.
                const long Price=1000000;
                earns=(int)(Price*zone.Let(demand)*(100-Social)/100/Spend(Price*WorksShare/100,Price*LandShare/100,0,Aid,Rate));
                return earns<100?Permit.Costs:Credit<=0?Permit.Credit:Permit.Ready;
            }
            earns=0;
            bool failed=past.Kind==t.kind&&past.Failed(Day);
            if(failed&&past.Barred(1,Day))return Permit.Failures;
            int posts=CitySim.OpeningSize(t),useful=100;
            // Orders from outside carry the first firms of a new town.
            if(failed||!net.Outside(t.kind)){
                if(!zone.Manned(posts))return Permit.Staff;
                if(t.kind==Kind.Shops&&!zone.Visited(posts))return Permit.Customers;
                useful=zone.Useful(t.kind,posts);
            }
            earns=(int)(useful*360L*Operations.Overhead/UpgradeCase.Yearly(UpgradeCase.PostArea*UpgradeCase.FloorCost(1),Rate));
            return earns<100?Permit.Costs:Loan(Works(posts))>Credit?Permit.Credit:Permit.Ready;
        }
    }

    // Work that started this morning. The book pays for it in the evening.
    internal struct Commission
    {
        internal int Lot,First,Homes,Posts;
        internal long Cost;
    }

    internal partial struct Network
    {
        internal bool Outside(Kind trade)=>trade==Kind.Shops?Shops<OutsideRetail:
            trade==Kind.Offices?Offices<OutsideOffices:Industry<OutsideIndustry;
    }

    public partial struct Operations
    {
        // Failures count against a lot for a year. While no firm is open there,
        // the record keeps only them.
        internal const int Memory=360;
        const int NoFirm=int.MaxValue;
        internal bool Cleared=>ClosedUntil==NoFirm;
        internal bool Failed(int day)=>FailedLevel>0&&day-FailedDay<Memory;
        internal bool Barred(int level,int day)=>FailedAgain&&level>=FailedLevel&&day-FailedDay<Memory;
        internal Operations After(in Operations past){
            var r=this;
            r.Former=past.Home==0?past.Former:past.Brand;
            if(past.Kind==Kind){r.Lease=past.Lease;r.Failures=past.Failures;r.FailedDay=past.FailedDay;r.FailedLevel=past.FailedLevel;r.FailedAgain=past.FailedAgain;}
            return r;
        }
        internal static void Clear(NativeHashMap<int,Operations> reports,int lot,Kind kind,int day){
            if(!reports.TryGetValue(lot,out var r))return;
            if(r.Kind==kind&&Catalog.Business(kind)&&(r.Failed(day)||r.Lease!=0))
                reports[lot]=new Operations{Kind=kind,Lot=lot,ClosedUntil=NoFirm}.After(r);
            else reports.Remove(lot);
        }
    }

    public sealed partial class CitySim
    {
        NativeList<Commission> commissions;
        internal NativeArray<Commission> Commissions=>commissions.IsCreated?commissions.AsArray():default;
        internal bool RecentFailure(int id,out Operations past)=>reports.TryGetValue(id,out past)&&past.Failed(State.Day);
        internal void RestoreFailure(Operations past){
            if(Tiles[past.Lot].kind==past.Kind&&past.Failed(State.Day))reports[past.Lot]=past;
        }
        internal void Commissioned()=>commissions.Clear();

        Builders Trade=>new Builders{Rate=State.HousingRate>0?State.HousingRate:Loan.Legacy,
            Aid=State.HousingRules.developerAid,Social=State.HousingRules.affordableShare,Day=State.Day,Credit=Book.Lendable};
        internal Permit Offer(int lot,Tile plan,int group,in Network net,int demand){
            if(plan.kind==Kind.Homes&&propertyQuotes[lot].Frozen)return Permit.Costs;
            reports.TryGetValue(lot,out var past);
            return Trade.Ask(plan,demand,BidMarket(lot,group),net,past,out _);
        }
        internal ZoneEconomy BidMarket(int lot,int group){
            int z=ZoneNear(lot,group);
            return z<0||z>=economies.Length?default:economies[z];
        }
        // Quote a policy change on a local copy. No credit or openings are booked.
        internal bool BidFrozen(int id)=>propertyQuotes[id].Frozen;
        internal string HousingBidTest(int id,Tile t,int group,int demand){
            if(BidFrozen(id))return "Local rent freeze · wait for release";
            reports.TryGetValue(id,out var past);
            return GrantQuote(Trade,t,demand,BidMarket(id,group),networks[group],past);
        }
        internal static string GrantQuote(Builders b,Tile t,int demand,in ZoneEconomy market,in Network net,in Operations past){
            for(int aid=b.Aid;aid<=10;aid++){
                b.Aid=aid;
                var p=b.Ask(t,demand,market,net,past,out int earnings);
                if(p==Permit.Costs)continue;
                return $"{aid}% grant  ·  {earnings}% covered  ·  "+(p==Permit.Credit?"credit needed":"costs met");
            }
            return "Even a 10% grant falls short";
        }
        // Keep the same integer rounding as the allocator, including the demand ceiling.
        internal (string line,string hint,string inputs) BidDetails(int id,Tile t,int group,int demand){
            if(t.kind==Kind.Homes&&BidFrozen(id))return ("Local rent freeze","Wait until the rent freeze ends","Policy hold");
            var b=Trade;var n=networks[group];
            reports.TryGetValue(id,out var past);
            var market=BidMarket(id,group);
            var state=b.Ask(t,demand,market,n,past,out int coverage);
            if(state!=Permit.Costs&&state!=Permit.Credit&&state!=Permit.Ready)
                return ("Cost not assessed",state.ToString(),"");
            string line=$"{coverage}% of cost · "+(state==Permit.Credit?"needs credit":$"{demand}% demand");
            string rate=$"{b.Rate/100f:0.##}% rate";
            if(t.kind!=Kind.Homes){
                bool outside=n.Outside(t.kind)&&!(past.Kind==t.kind&&past.Failed(b.Day));
                return (line,state==Permit.Credit?"Wait for bank funds":outside?"Outside orders":t.kind==Kind.Shops?"Local staff and shoppers":"Local workforce",rate);
            }
            int minimum=0;
            while(minimum<=50&&b.Ask(t,minimum,market,n,past,out _)==Permit.Costs)minimum++;
            return (line,minimum>50?"Demand alone cannot cover costs":
                state==Permit.Credit?"Costs covered · wait for bank funds":$"Break-even at {minimum}% demand",
                $"{b.Social}% affordable · {b.Aid}% aid · {rate}");
        }
        Permit OfferFor(int lot,Tile plan,int group,in Network net)=>
            plan.build>0?Permit.Ready:Offer(lot,plan,group,net,net.DemandFor(plan,ShareAt(lot,group)));
        // The player's bulldozer does not wipe the lot's record either.
        void Clear(int lot,int day){
            if(reports.TryGetValue(lot,out var past)&&past.Lease!=0){past.Lease=0;reports[lot]=past;}
            Operations.Clear(reports,lot,Tiles[lot].kind==Kind.Empty&&Tiles[lot].lotParent==0?past.Kind:Kind.Empty,day);
        }
    }
}
