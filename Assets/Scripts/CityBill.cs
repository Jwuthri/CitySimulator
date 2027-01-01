using System;
using System.Collections.Generic;
using UnityEngine;

namespace Haven {
    // Same units as CityStats. A completed month keeps the closing rates
    // separately from the actual operating settlement.
    [Serializable] public struct CityBill {
        public bool known,landKnown;
        public int land;
        public int roads,power,water,waste,schools,health,safety,transit,other,policies;
        public TaxBands taxes;
        internal static int Group(Kind k)=>k switch{
            Kind.Road=>0,Kind.Power=>1,Kind.Water=>2,Kind.Waste=>3,Kind.School=>4,
            Kind.Clinic=>5,Kind.Police or Kind.Fire=>6,_=>8
        };
        internal void Add(Kind k,int amount){
            switch(Group(k)){
                case 1:power+=amount;break;
                case 2:water+=amount;break;
                case 3:waste+=amount;break;
                case 4:schools+=amount;break;
                case 5:health+=amount;break;
                case 6:safety+=amount;break;
            }
        }
        internal int Cost(int i)=>i switch{
            0=>roads,1=>power,2=>water,3=>waste,4=>schools,5=>health,6=>safety,
            7=>transit,8=>other,_=>policies
        };
        internal int Total=>roads+power+water+waste+schools+health+safety+transit+other+policies;
        // Signed impact on the closing monthly rate. Codes 0–9 are costs,
        // 10–18 are tax bands, 19 is debt service and 20 is the city levy.
        internal (int code,int impact) LargestChange(CityBill actual,int debtChange){
            int code=19,impact=-debtChange;
            for(int i=0;i<19;i++){
                int delta=i<10?Cost(i)-actual.Cost(i):actual.taxes[i-10]-taxes[i-10];
                if(Math.Abs(delta)>Math.Abs(impact)){code=i;impact=delta;}
            }
            if(landKnown&&actual.landKnown&&Math.Abs(actual.land-land)>Math.Abs(impact))return (20,actual.land-land);
            return (code,impact);
        }
        internal static CityBill Read(CityStats rates,int roadCost){
            var bill=rates.bills;
            bill.landKnown=true;bill.land=rates.LandTax;
            bill.known=true;bill.roads=roadCost;
            bill.transit=rates.BusExpense+rates.MetroExpense+rates.RailExpense;
            bill.policies=rates.Policies;bill.taxes=rates.Taxes;
            bill.other+=rates.Expenses-bill.Total;
            return bill;
        }
    }
    public partial struct CityStats { internal CityBill bills; }
    [Serializable] public struct BillSite { public int id,amount;public Kind kind; }
    public sealed partial class CityState { public BillSite[] closingSites; }
    public partial struct CityMonth { public CityBill bill; }
    public sealed partial class CitySim {
        internal CityBill CurrentBill=>CityBill.Read(operating,MonthlyRoadCost);
        // Only keep one immutable set of addresses, even for a 20-year history.
        internal BillSite[] BillSites(){
            var sites=new List<BillSite>();
            void Add(int id){
                ref var t=ref Tiles[id];
                if(t.mapped||Grid.Zoned(t.kind))return;
                int cost=Catalog.Upkeep(t);
                if(cost!=0)sites.Add(new BillSite{id=id,kind=t.kind,amount=cost});
            }
            for(int j=0;j<counts[1];j++)Add(roads[j]);
            for(int j=0;j<BuildingCount;j++)Add(BuildingId(j));
            return sites.ToArray();
        }
    }
    public sealed partial class Mayor {
        static readonly string[] BillNames={"Roads","Power","Water","Waste","Schools","Health","Police & fire","Transit","Other services","Policies"};
        bool showBill;
        int billFocus=-1,billRevision=-1;
        readonly List<(BillSite site,int delta)> billChanges=new();
        void ExplainCosts(int category){
            billFocus=category;billRevision=sim.Revision;
            billChanges.Clear();
            var old=new Dictionary<int,BillSite>();
            foreach(var site in wallet.closingSites??Array.Empty<BillSite>())
                if(CityBill.Group(site.kind)==category)old[site.id]=site;
            foreach(var site in sim.BillSites()){
                if(CityBill.Group(site.kind)!=category)continue;
                old.Remove(site.id,out var prior);
                billChanges.Add((site,site.amount-prior.amount));
            }
            foreach(var site in old.Values)billChanges.Add((new BillSite{id=site.id,kind=site.kind},-site.amount));
            billChanges.Sort((a,b)=>Math.Abs(b.delta).CompareTo(Math.Abs(a.delta)));
        }
        void MonthlyBill(){
            float x=W-806,y=Mathf.Clamp(H-656,60,100);
            Card(R(x,y,784,582));x+=22;y+=16;
            if(Button(R(x,y,132,34),"‹ City budget")){showBill=false;return;}
            Txt(R(x+151,y,430,34),"Monthly bill   ·   Cash "+Money(wallet.Money),18,White,true);
            if(Button(R(x+584,y,153,34),"Cash movements")){showBill=false;showCash=true;return;}
            var live=sim.CurrentBill;
            var m=wallet.MonthlyAccounts is {Length:>0}?wallet.MonthlyAccounts[^1]:default;
            var last=m.bill;
            int biggest=0;
            for(int i=1;i<10;i++)if(Math.Abs(live.Cost(i)-last.Cost(i))>Math.Abs(live.Cost(biggest)-last.Cost(biggest)))biggest=i;
            if(!midnightPending&&(billRevision!=sim.Revision||billFocus<0))ExplainCosts(billFocus<0?biggest:billFocus);
            Txt(R(x,y+48,380,26),"Cost / month",15,White,true);
            Txt(R(x+146,y+48,100,26),last.known?"Day "+m.day:"Prior",13,Muted,true,2);
            Txt(R(x+247,y+48,98,26),"Now",13,Mint,true,2);
            for(int i=0;i<10;i++){
                float top=y+78+32*i;var rect=R(x,top,352,31);
                Highlight(rect,i==billFocus);
                Txt(R(x+6,top,146,30),BillNames[i]+" ›",14,i==biggest&&last.known?Gold:White,true);
                Txt(R(x+146,top,100,30),last.known?Money(last.Cost(i)):"—",14,Pearl,false,2);
                Txt(R(x+247,top,98,30),Money(live.Cost(i)),14,Mint,true,2);
                if(!midnightPending&&Action(rect))ExplainCosts(i);
            }
            float b=x+380;
            Txt(R(b,y+48,358,26),last.known?"Change since last close":"Current costs · no prior breakdown",15,White,true);
            if(billFocus>=0){
                int k=billFocus;
                Txt(R(b,y+78,356,30),BillNames[k]+"   "+(last.known?Dollars(live.Cost(k)-last.Cost(k)):Money(live.Cost(k))),16,Gold,true);
                if(k==7||k==9){
                    var s=sim.Stats;
                    string info=k==7?$"Bus {Money(s.BusExpense)}   Metro {Money(s.MetroExpense)}   Rail {Money(s.RailExpense)}":
                        "Review outreach, transit passes and filters.";
                    Txt(R(b,y+119,360,31),info,14,Pearl);
                    if(Button(R(b,y+162,180,33),k==7?"Transit ›":"Policies ›")){
                        showBill=false;if(k==7)Open(Panel.Buses);return;
                    }
                }else{
                    if(billChanges.Count==0)Txt(R(b,y+119,352,27),"No local sites charged.",14,Muted);
                    for(int i=0;i<Math.Min(8,billChanges.Count);i++){
                        var (site,delta)=billChanges[i];float top=y+116+i*34;
                        if((uint)site.id>=tiles.Length)continue;
                        string place=Location(site.id)+(site.amount==0?" · removed":"");
                        if(Button(R(b,top,222,31),place+"  ›")){
                            showBill=false;Close();GoToLot(site.id);
                            if(tiles[site.id].kind==site.kind)InspectLot(site.id);
                            return;
                        }
                        Txt(R(b+222,top,130,31),last.known&&delta!=0?Dollars(delta)+" change":Money(site.amount)+"/mo",13,delta>0?Gold:Pearl,true,2);
                    }
                }
            }
            Fill(R(x,y+403,738,1),Line);
            Txt(R(x,y+411,356,26),"Current expenses   "+Money(live.Total)+"/mo",15,White,true);
            Txt(R(x,y+440,356,25),"Interest "+Money(wallet.Interest)+"   ·   Principal "+Money(wallet.Principal),14,Pearl);
            Txt(R(x,y+468,356,25),"After debt   "+Dollars(sim.Stats.Net)+"/mo",15,sim.Stats.Net<0?Rose:Mint,true);
            string levy=last.landKnown?Money(last.land):"—";
            string average=m.opening.known?Money((int)(m.opening.landRates/30)):"—";
            Txt(R(x,y+503,740,23),$"City levy / mo   ·   Now {Money(live.land)}   ·   Last close {levy}   ·   Month average {average}",13,Gold,true);
            string settled=m.opening.known?$"Permits, transfers and sales {Dollars(m.opening.oneOff)} · Old waste cleared {m.opening.oldCleared:N0}":"Earlier service history unavailable";
            Txt(R(x,y+527,740,22),settled,13,Muted);
            if(m.settled.known&&wallet.previousClose.known&&wallet.previousClose.day==m.day-30){
                long tax=m.settled.sources.property-wallet.previousClose.sources.property;
                long interest=m.settled.interest-wallet.previousClose.interest;
                Txt(R(b,y+410,360,24),$"Settled operations {Dollars(m.paid)} · Property {Dollars(tax)}",14,Pearl);
                Txt(R(b,y+438,360,24),$"Interest {Dollars(interest)} · Principal {Dollars(m.service-interest)}",14,Pearl);
                Txt(R(b,y+466,360,28),$"Day {m.day} recurring   {Dollars(m.Recurring(tax))}",15,m.Recurring(tax)<0?Rose:Mint,true);
            }else Txt(R(b,y+415,360,25),"Full settlement history unavailable",14,Muted);
        }
    }
}
