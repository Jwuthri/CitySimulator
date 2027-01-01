using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    [Serializable] public struct HousingWork {
        public long flat;
        public int start,end,cost,payer,builder,grant;
        // An empty flat is off the market until the builders leave.
        public bool closed;
        // Where the family lives during heavy work.
        public long stay;
    }
    // One new building, from the first loan to the last sale.
    [Serializable] public struct HousingProject {
        public long address;
        public int developer,units,cost,paid,loan,debt,start,done;
        public bool finished,failed;
        public int land;
        // What the city decides about the plans. Old saves read as settled.
        public PlanState plan;
        // Homes the builder must hand to the housing office, and the share of
        // the works, in percent, that the builder pays to the city.
        public int social,levy;
        public int filed,price;
        // Floors added to a finished building, or a building for work. The owner
        // borrows for them, and firms rent the posts.
        public bool addition;
        public int posts;
        // A site that a company bought. The rest describes its plan for it, what
        // stood there before, and who lives there.
        public SiteStage stage;
        public Kind kind,was;
        public byte design,tier,level,top,width,depth,tries;
        public int flats,families,moving,offerSocial,offerLevy;
        public int due; // Later than this is late.
        // Construction starts once the city approves the plans.
        internal bool Planning(int day)=>!finished&&day<start;
    }
    // The player's answer takes effect when the next day starts.
    public enum PlanState { Settled, Waiting, Approved, Refused }
    // A flat reserved before it is built. The builder already holds the deposit.
    [Serializable] public struct HousingPresale { public long flat; public int buyer,price,deposit,day; }
    // One point of every chart. Counts are running totals.
    [Serializable] public struct HousingPoint {
        public int day,price,rent,income,vacant,units,rate,listings,sales,built,foreclosures,evictions,burdened,households,waiting;
    }
    public sealed partial class CityState {
        public HousingPoint[] HousingPoints;
        public HousingWork[] HousingWorks;
        public HousingProject[] HousingProjects;
        public HousingPresale[] HousingPresales;
        public int HousingPresold,HousingLapsed;
        public int HousingApproved,HousingRefused,HousingWithdrawn;
        // Recent decisions and how much they put builders off. Both fade.
        public int HousingDecided,HousingDoubt;
        public int HousingRenovated,HousingBuilt,HousingBankruptcies,HousingClaims,HousingStays;
    }

    internal sealed partial class HousingBook
    {
        internal readonly List<HousingWork> works=new();
        internal readonly List<HousingProject> projects=new();
        internal readonly List<HousingPresale> presales=new();
        readonly HashSet<long> closedFlats=new();
        internal bool Closed(long flat)=>closedFlats.Contains(flat);
        // Nobody moves into a flat that is shut.
        void Shut(long flat){closedFlats.Add(flat);promised.Add(flat);}
        // A reopened flat may still be under contract.
        void Reopen(long flat){if(closedFlats.Remove(flat)){promised.Remove(flat);Market.Unindex();}}
        internal void Hold(){foreach(long flat in closedFlats)promised.Add(flat);}

        // Public homes go to those who cannot pay for the market, at a
        // quarter of their income.
        internal static int SocialRent(int rent,int net)=>Clamp(net/4/5*5,rent*2/5,rent);
        internal static bool Eligible(Household h,Household budget,int rent)=>
            h.Homeless||budget.NetIncome*30L<rent*100L;

        // Rent, interest, repairs, insurance and taxes change hands once a
        // month. Every debit below has a matching credit.
        void SettleMonth(int day){
            int month=day/30;
            Market.Relist(); // Search the city as it is now, also right after a reload.
            var net=new Dictionary<int,long>();
            var gone=new List<long>();
            int waiting=0;
            void Owe(int owner,long amount){
                if(owner<0)Org(owner).cash+=amount;
                else{net.TryGetValue(owner,out long sum);net[owner]=sum+amount;}
            }
            foreach(long address in Market.Addresses(0)){
                var q=Occupancy(address,out int units);
                if(q.Households==0&&q.Units==0)continue;
                // These building terms stay fixed while the individual flats settle.
                buildings.TryGetValue(address,out var building);
                bool authority=PublicBuilding(address);
                int freeholder=HousingMarket.Freeholder(address);
                for(int u=0;u<units;u++){
                    long flat=Flat.Key(address,u);
                    uint draw=Flat.Hash(flat);
                    int i=occupants[u];
                    var h=i<0?default:Market.At(i);
                    if(i>=0&&h.Unit-1!=u&&u<units)continue; // Part of a joined flat.
                    int width=1+h.ExtraUnits;
                    if(!renovated.TryGetValue(flat,out int since))since=building.built;
                    int condition=Flat.Wear(since!=0?since:Flat.OriginalDate(draw),day);
                    int value=i<0?Flat.Worth(q.Price,Flat.QualityAt(condition,draw)):h.Price;
                    int upkeep=value/1500,insurance=value/6000;
                    if(i>=0&&(h.Owner||h.Event==HousingEvent.Foreclosed||h.Event==HousingEvent.Restructured)){
                        ref var bank=ref banks[BankOf(h.Loan)];
                        if(h.Event==HousingEvent.Foreclosed){external+=h.Paid-h.Payout;Repossess(ref h,i,flat,width,day);continue;}
                        external+=h.Paid+h.Fees;
                        bank.cash+=h.Paid;bank.loans-=h.Reduced;bank.interest+=h.Paid-h.Reduced;
                        if(h.Event==HousingEvent.Restructured){bank.loans+=h.Cleared;bank.restructured++;}
                        int due=(int)((long)value*(Policy.propertyTax+Policy.landTax/2)/12000);
                        Org(Insurer).cash+=insurance;Org(BuilderFor(flat)).cash+=h.Fees-insurance;
                        if(due>0){Tax(flat,due);h.Savings-=due;if(h.Savings<0){h.Arrears-=h.Savings;h.Savings=0;}}
                        bool changed=due>0|Reprice(ref h,draw,month);
                        if(changed)Touch(i,h);
                        if(condition<50&&draw%12==month%12)Renovate(flat,width,value,h.Lead,h.Savings/3,day,false,condition<45?h.Members:0);
                        else Mishap(flat,width,value,day,month);
                        continue;
                    }
                    int owner=titles.TryGetValue(flat,out var title)?title.owner:
                        DefaultOwner(building.owner,authority,draw,freeholder);
                    long income=0;
                    if(i>=0&&!h.Homeless){
                        income=h.Paid;
                        if(h.Burden>40&&owner!=Authority)waiting++;
                        if(owner==Authority&&h.Event==HousingEvent.Renewed){
                            int rent=SocialRent(h.AgreedRent,h.NetIncome);
                            if(rent!=h.AgreedRent){h.AgreedRent=h.Rent=rent;Touch(i,h);}
                        }
                    }else if(i>=0){waiting++;income=h.Paid;}
                    if(h.Event==HousingEvent.Evicted){State.HousingEvictions++;if(h.Homeless)sim.Displaced(Market.MarketZone(address),evicted:1);}
                    // Emergency lodging is paid to the shelter, not the owner.
                    int host=i>=0&&h.Homeless&&h.Event!=HousingEvent.Evicted?Authority:owner;
                    external+=income;Owe(host,income);
                    if(host<0)Org(host).rents+=income;
                    long tax=(long)value*(Policy.propertyTax+Policy.landTax/2)/12000;
                    if(i<0)tax+=(long)value*Policy.vacancyTax/12000;
                    if(owner>0)tax+=(long)value*Policy.secondHomeTax/12000;
                    if(owner==Authority)tax=0;
                    Tax(flat,tax);
                    Org(BuilderFor(flat)).cash+=upkeep;Org(Insurer).cash+=insurance;
                    long cost=upkeep+insurance+tax;
                    if(owner<0){ref var org=ref Org(owner);org.costs+=upkeep+insurance;org.taxes+=tax;}
                    if(title.debt>0){
                        int interest=Loan.Interest(title.debt,title.loan),principal=Clamp(title.payment-interest,0,title.debt);
                        ref var bank=ref banks[BankOf(title.loan)];
                        bank.cash+=interest+principal;bank.loans-=principal;bank.interest+=interest;
                        title.debt-=principal;titles[flat]=title;
                        cost+=interest+principal;
                        if(owner<0)Org(owner).interest+=interest;
                    }
                    Owe(owner,-cost);
                    // Empty flats are cheap to repair and worth more afterwards.
                    // A sitting tenant only sees work once the flat is failing.
                    if(condition<(i<0?48:42)&&draw%6==month%6)Renovate(flat,width,value,owner,Wealth(owner)/4,day,i<0,i>=0&&!h.Homeless?h.Members:0);
                    else Mishap(flat,width,value,day,month);
                }
            }
            foreach(var p in titles)if(Market.Units(Flat.Address(p.Key))==0)gone.Add(p.Key);
            gone.Sort();
            foreach(long flat in gone){WriteOff(titles[flat].loan,titles[flat].debt);Unlink(flat);}
            // Sorted so the outcome never depends on dictionary order.
            var owners=new List<int>(net.Keys);owners.Sort();
            foreach(int id in owners)Credit(id,net[id]);
            Post();Market.Relist();
            Inherit(day);heirs.Clear();
            for(int b=0;b<Banks;b++){
                // Savers and bond holders earn less than borrowers pay.
                ref var bank=ref banks[b];
                long savers=bank.funding*Max(100,FixedRate-190)/120000;
                bank.cash-=savers;external-=savers;
                long spare=bank.cash-bank.loans/20-1000000;
                if(spare>0&&bank.funding>0){long repay=Min(spare,bank.funding);bank.cash-=repay;bank.funding-=repay;}
                else if(bank.cash<0){bank.funding-=bank.cash;bank.cash=0;}
            }
            State.HousingWaiting=waiting;
            SetRate();
            Develop(day);
            Invest(day);
            Chart(day);
            sim.RecordNeighborhoods(day);
            sim.ReviewNeighborhoods(day);
        }
        const int Months=60;
        void Chart(int day){
            int price=0,rent=0,income=0,units=0,burdened=0,homes=0,lost=0;
            long prices=0,rents=0;
            foreach(var m in Market.Reports()){
                prices+=(long)m.AveragePrice*m.Units;rents+=(long)m.AverageRent*m.Units;units+=m.Units;
                income+=(int)((long)m.AverageIncome*m.Households/1000);burdened+=m.Burdened;homes+=m.Households;
            }
            price=(int)(prices/Max(1,units));rent=(int)(rents/Max(1,units));income=(int)(income*1000L/Max(1,homes));
            foreach(var b in banks)lost+=b.foreclosures;
            var old=State.HousingPoints??Array.Empty<HousingPoint>();
            int keep=Min(old.Length,Months-1);
            var next=new HousingPoint[keep+1];
            Array.Copy(old,old.Length-keep,next,0,keep);
            next[keep]=new HousingPoint{day=day,price=price,rent=rent,income=income,units=units,vacant=Max(0,units-homes),rate=FixedRate,
                listings=State.ParisListings?.Length??0,sales=State.ParisPurchases+State.ParisSales,built=State.HousingBuilt,
                foreclosures=lost,evictions=State.HousingEvictions,burdened=burdened,households=homes,waiting=State.HousingWaiting};
            State.HousingPoints=next;
        }
        long Wealth(int owner){
            if(owner<0)return owner==Authority?Max(Org(owner).cash,2000000L):Max(0,Org(owner).cash);
            int i=Market.Locate(owner);
            return i<0?0:Market.At(i).Savings;
        }
        static int BuilderFor(long flat)=>Builders-(int)((Flat.Hash(flat)>>20)%BuilderCount);

        // Auctions clear the loan first. The family keeps any surplus and the
        // bank holds the flat until somebody buys it.
        void Repossess(ref Household h,int i,long flat,int width,int day){
            int b=BankOf(LoanBefore(flat,h));
            ref var bank=ref banks[b];
            bank.cash+=h.Paid-h.Payout;bank.loans-=h.Reduced+h.Cleared;bank.interest+=Max(0,h.Paid-h.Reduced);
            bank.foreclosures++;
            int basis=h.Cleared+h.Payout;
            bank.reo+=basis;
            for(int k=0;k<width;k++){
                SetTitle(flat+k,new Title{owner=Lenders-b,basis=Part(basis,width,k),since=day});
                Record(flat+k,day,h.Sold/width,h.Lead,Lenders-b,DeedKind.Foreclosure);
            }
        }
        // The job clears the loan code on foreclosure, but keeps its bank here.
        static int LoanBefore(long flat,Household h)=>h.Loan!=0?h.Loan:h.Lender;

        bool Reprice(ref Household h,uint draw,int month){
            if(h.Debt<=0||h.Arrears>0)return false;
            if(Loan.Variable(h.Loan)){
                if(draw%12!=month%12)return false;
                int rate=Clamp(FixedRate-35+Max(0,65-h.Credit)*5,150,1500);
                if(rate==Loan.Rate(h.Loan))return false;
                h.Loan=Loan.Reprice(h.Loan,rate);
            }else{
                // Refinance when the saving pays for a one percent fee.
                if((draw>>4)%6!=month%6||h.Debt<20000||h.Credit<65||Loan.Rate(h.Loan)<FixedRate+70)return false;
                int fee=h.Debt/100;
                if(h.Savings<fee*3||!Offer(h,h.Debt,out int bank,out int rate,out _)||rate+60>Loan.Rate(h.Loan))return false;
                Discharge(h.Loan,h.Debt);
                h.Loan=Loan.Pack(bank,rate,30,false);
                Lend(h.Loan,h.Debt);
                h.Savings-=fee;banks[bank].cash+=fee;banks[bank].interest+=fee;banks[bank].refinanced++;
            }
            h.Mortgage=Loan.Payment(h.Debt,h.Loan);
            return true;
        }

        // ---- Repairs ---------------------------------------------------
        void Renovate(long flat,int width,int value,int payer,long budget,int day,bool close,int family=0){
            if(payer==Estate||Kept(Flat.Address(flat))||promised.Contains(flat)||closedFlats.Contains(flat)||Market.BusyFlat(flat))return;
            int cost=Max(3000,value/16),grant=cost*Min(80,Policy.renovationGrant)/100;
            if(budget<cost-grant)return;
            Grant(Flat.Address(flat),grant);
            Credit(payer,grant-cost);
            Begin(flat,width,cost,payer,grant,day,close);
            if(family==0||!Market.Spare(flat,family,out long stay,out int rent))return;
            // Heavy work empties the home. Whoever pays for it also rents a flat
            // nearby for the family.
            int n=works.Count-width;var w=works[n];
            int lodging=(int)((long)rent*(w.end-day)/30),host=Landlord(stay);
            if(budget<cost-grant+lodging)return;
            Credit(payer,-lodging);Credit(host,lodging);Org(host).rents+=lodging;
            w.stay=stay;works[n]=w;Shut(stay);State.HousingStays++;
        }
        // Insurers cover floods and fires. About one flat in 250 a year.
        void Mishap(long flat,int width,int value,int day,int month){
            if(Geo.Hash(Flat.Hash(flat)^(uint)month*2654435761u)%3000!=0||closedFlats.Contains(flat)||Market.BusyFlat(flat))return;
            int cost=Max(2000,value/20);
            Org(Insurer).cash-=cost;State.HousingClaims++;
            Begin(flat,width,cost,Insurer,0,day,false);
        }
        void Begin(long flat,int width,int cost,int payer,int grant,int day,bool close){
            int builder=BuilderFor(flat);
            Org(builder).cash+=cost;Org(builder).proceeds+=cost;
            for(int k=0;k<width;k++){
                works.Add(new HousingWork{flat=flat+k,start=day,end=day+18+(int)(Flat.Hash(flat)%28),
                    cost=Part(cost,width,k),payer=payer,builder=builder,grant=Part(grant,width,k),closed=close});
                if(close)Shut(flat+k);
            }
        }
        void Works(int day){
            for(int i=works.Count-1;i>=0;i--){
                var w=works[i];
                if(day<w.end)continue;
                works.RemoveAt(i);
                if(w.closed)Reopen(w.flat);
                if(w.stay!=0)Reopen(w.stay);
                renovated[w.flat]=day;State.HousingRenovated++;
                if(!Market.Range(Flat.Address(w.flat),out int first,out int count))continue;
                for(int k=first;k<first+count;k++){
                    var h=Market.At(k);
                    if(h.Unit-1!=Flat.Unit(w.flat))continue;
                    Renovated(ref h,w.flat,day,day);Touch(k,h);break;
                }
            }
        }
        // Heating and value follow the last renovation at once, so that a
        // reload on the same day works out the same budget.
        void Renovated(ref Household h,long flat,int since,int day){
            int width=1+h.ExtraUnits;
            h.Essentials+=(Flat.Energy(flat,since,day)-Flat.Energy(flat,h.Renewed,day))*width;
            h.Price=Flat.Worth(Market.QuoteAt(Flat.Address(flat)).Price*width,Flat.Quality(flat,since,day));
            h.Renewed=since;
        }

        // ---- Estates ---------------------------------------------------
        // Homes held by somebody who died or left pass to the next of kin.
        void Inherit(int day){
            var absent=new List<int>();
            foreach(var p in holdings)if(!Market.HasResident(p.Key))absent.Add(p.Key);
            absent.Sort();
            foreach(int id in absent)Bequeath(id,day);
        }
        void Bequeath(int id,int day){
            if(!holdings.TryGetValue(id,out var list))return;
            var (first,second)=Heir(id);
            var flats=list.ToArray();Array.Sort(flats);
            for(int k=0;k<flats.Length;k++){
                int heir=second!=0&&k%2==1?second:first;
                var t=titles[flats[k]];
                t.owner=heir==0?Estate:heir;t.since=day;
                SetTitle(flats[k],t);
                Record(flats[k],day,0,id,t.owner,heir==0?DeedKind.Estate:DeedKind.Inheritance);
                if(heir!=0)State.HousingInherited++;
            }
        }

        // ---- Developers ------------------------------------------------
        // Every residential building site belongs to a named developer who
        // borrows for it, pays the builders and sells or lets the flats. Their own
        // land and proposals are in Developers.cs.
        void Projects(int day){
            bool seen=false;
            foreach(var (address,days) in Market.Sites()){
                if(address>=0&&buildings.ContainsKey(address)||Pending(address))continue;
                buildings.Remove(address); // New homes on a cleared lot.
                int developer=0;long best=long.MinValue;
                for(int k=0;k<DeveloperCount;k++){
                    int id=Developers-k;
                    long score=Org(id).cash-(long)(Geo.Hash((uint)(address^k*7919))%2000000)+Suits(id,address);
                    if(score>best){best=score;developer=id;}
                }
                int units=Max(1,Market.Units(address)),price=Max(60000,Market.QuoteAt(address).Price);
                int cost=(int)Min(1500000000L,(long)units*price*Haven.Builders.WorksShare/100);
                int land=(int)Min(400000000L,(long)units*price*Haven.Builders.LandShare/100);
                int wait=Market.Permit(address,days,units);
                var filed=new HousingProject{address=address,developer=developer,units=units,cost=cost,land=land,price=price,
                    filed=day,start=day+wait,done=day+wait+days,plan=wait>0?PlanState.Waiting:PlanState.Settled};
                if(wait==0)Fund(ref filed);
                projects.Add(filed);
                seen=true;
            }
            for(int i=projects.Count-1;i>=0;i--){
                var p=projects[i];
                if(p.finished)continue;
                if(p.stage!=SiteStage.None){
                    if(Holding(ref p,day))projects[i]=p;else projects.RemoveAt(i);
                    continue;
                }
                bool business=p.posts>0;
                bool standing=business?sim.Tiles[Lot(p.address)].kind==p.kind&&sim.Tiles[Lot(p.address)].level>0:
                    Market.Units(p.address)>0||Market.Building(p.address,out _);
                if(!standing){
                    // The site was cleared. The loan is still due.
                    if(p.debt>0){Pay(p.developer,0,p.debt);Discharge(p.loan,p.debt);}
                    Settle(p,0,day);projects.RemoveAt(i);continue;
                }
                if(p.plan!=PlanState.Settled){
                    if(!Judge(ref p,day)){projects.RemoveAt(i);continue;}
                    projects[i]=p;
                }
                int left=business?sim.Tiles[Lot(p.address)].build:Market.Building(p.address,out int days)?days:0;
                if(left>0&&p.Planning(day))continue;
                int span=Max(1,p.done-p.start);
                int due=left==0?p.cost-p.paid:Min(p.cost-p.paid,p.cost/span);
                int builder=BuilderFor(p.address*Flat.Room);
                Org(p.developer).cash-=due;Org(builder).cash+=due;Org(p.developer).spent+=due;Org(builder).proceeds+=due;p.paid+=due;
                if(left==0&&business){
                    p.finished=true;p.done=day;p.posts=Catalog.JobCapacity(sim.Tiles[Lot(p.address)]);
                    Complete(p,day);Handover(ref p);
                }else if(left==0){
                    p.finished=true;p.done=day;p.units=Max(1,Market.Units(p.address));
                    State.HousingBuilt+=p.units;Complete(p,day);
                    buildings[p.address]=(p.developer,day);
                    int office=Social(p);
                    for(int u=0;u<Min(p.units,Flat.Room);u++){
                        long flat=Flat.Key(p.address,u);
                        // Newcomers can have bought a flat this morning.
                        bool social=office>0&&!(Occupant(flat,out var first)&&first.Owner);
                        if(social)office--;
                        if(social)SetTitle(flat,new Title{owner=Authority,since=day});
                        Record(flat,day,(p.cost+p.land)/p.units,0,social?Authority:p.developer,DeedKind.Development);
                    }
                    Settle(p,p.units,day);
                }
                projects[i]=p;
            }
            if(seen)projects.Sort((a,b)=>a.address!=b.address?a.address.CompareTo(b.address):a.filed.CompareTo(b.filed));
        }
        // A company looks first at the homes it knows how to build.
        long Suits(int id,long address){
            if(address>=0)return 0;
            var t=sim.Tiles[Lot(address)];var s=StrategyOf(id);
            return s.Kind==Kind.Homes&&t.design==s.Design?1500000:t.income==s.Tier&&s.Kind==Kind.Homes?400000:0;
        }
        void Borrow(ref HousingProject p)=>Borrow(ref p,p.cost+(long)p.land);
        void Borrow(ref HousingProject p,long total){
            int debt=(int)(total*65/100),bank=0;
            for(int b=1;b<Banks;b++)if(Room(b)>Room(bank))bank=b;
            if(Room(bank)<debt)debt=(int)Max(0,Room(bank));
            p.loan=Loan.Pack(bank,Min(1500,FixedRate+150),2,true);p.debt=debt;
            if(debt>0){Lend(p.loan,debt);Org(p.developer).cash+=debt;}
        }
        internal long Lendable{get{long sum=0;for(int b=0;b<Banks;b++)sum+=Max(0,Room(b));return sum;}}
        // Owners pay the builders for the floors that work started on today. New
        // flats go to whoever holds the building's unsold ones, and firms rent
        // their space from the company that owns the land.
        void Commission(int day){
            foreach(var w in sim.Commissions){
                long address=-1L-w.Lot;
                int owner=w.Homes>0?Default(Flat.Key(address,Min(w.First,Flat.Room-1))):HousingMarket.Freeholder(address);
                var p=new HousingProject{address=address,developer=owner,units=w.Homes,posts=w.Posts,addition=true,
                    cost=(int)Min(1500000000L,w.Cost),filed=day,start=day,done=day,finished=true};
                p.paid=p.cost;
                Borrow(ref p);
                int builder=BuilderFor(address*Flat.Room);
                Pay(owner,builder,p.cost);Org(owner).spent+=p.cost;Org(builder).proceeds+=p.cost;
                projects.Add(p);
            }
            if(sim.Commissions.Length>0)sim.Commissioned();
        }
        // The builder buys the plot from the company that held it and draws the
        // loan once the plans pass.
        void Fund(ref HousingProject p){
            Borrow(ref p);
            Pay(p.developer,HousingMarket.Freeholder(p.address),p.land);Org(p.developer).spent+=p.land;
            Permission(ref p);p.due=p.done+3;
        }
        partial void TracePermit(HousingProject project,long prior,long after);
        void Permission(ref HousingProject p){
            // The city charges one percent of the works for a permit, plus what
            // this one asks. Refused plans pay nothing, so refusing earns nothing.
            int fee=(int)((long)p.cost*(1+p.levy)/100);
#if UNITY_EDITOR
            long before=Org(p.developer).cash;
#endif
            Org(p.developer).cash-=fee;Tax(p.address,fee,1);
#if UNITY_EDITOR
            TracePermit(p,before,Org(p.developer).cash);
#endif
            Org(p.developer).spent+=fee;
            // The builder grant is paid once, when work starts.
            int aid=(int)((long)p.cost*Min(10,Policy.developerAid)/100);
            Grant(p.address,aid);Org(p.developer).cash+=aid;
        }
        // ---- Permits ---------------------------------------------------
        internal const int RefusedDays=90,WithdrawnDays=30,HoldDays=60,LargePlan=10,LevyStep=5,MostLevy=20;
        // Homes for the housing office, from the city rule or this permit.
        internal int Social(in HousingProject p)=>Min(p.units,Max(p.social,(p.units*Policy.affordableShare+99)/100));
        // A plan nobody answers passes when its time is up, unless the city
        // chose to hold it.
        internal bool Held(in HousingProject p)=>Policy.holdPlans==2||Policy.holdPlans==1&&p.units>=LargePlan;
        // What the builder earns on every dollar spent, in percent.
        // ponytail: assumes the homes sell at today's price within half a year.
        internal int Margin(HousingProject p,int social,int levy){
            p.social=social;
            long spend=Haven.Builders.Spend(p.cost,p.land+(long)p.moving,levy,Policy.developerAid,FixedRate);
            return (int)((Proceeds(p)-spend)*100/Max(1,spend));
        }
        // Builders differ, and all of them take less in a rising market.
        internal int Hurdle(long address)=>8+(int)(Geo.Hash((uint)address^0x9du)%7)-Clamp(sim.Market.Change,-5,5);
        // A company stands by its own offer. More than that has to leave a profit.
        internal bool Accepts(in HousingProject p,int social,int levy)=>
            social<=p.offerSocial&&levy<=p.offerLevy&&(p.stage==SiteStage.None||p.level==p.top)||Margin(p,social,levy)>=Hurdle(p.address);
        internal int PlanAt(long address)=>projects.FindIndex(p=>p.address==address&&p.plan!=PlanState.Settled);
        internal bool Decide(long address,bool approve,int social=0,int levy=0,int level=0){
            int i=PlanAt(address);
            if(i<0)return false;
            var p=projects[i];
            if(p.stage!=SiteStage.None&&level>0)p=Lower(p,level);
            p.plan=approve?PlanState.Approved:PlanState.Refused;
            p.social=approve?Clamp(social,0,p.units):0;p.levy=approve?Clamp(levy,0,MostLevy):0;
            projects[i]=p;
            sim.RecordDecision(address,approve);
            return true;
        }
        // False when the plans are dead and the plot is open land again.
        bool Judge(ref HousingProject p,int day){
            if(p.plan==PlanState.Waiting){
                if(day<p.start)return true;
                if(!Held(p))p.plan=PlanState.Approved;
                else if(day-p.filed<HoldDays){p.start++;p.done++;Market.Delay(p.address,1);return true;}
            }
            State.HousingDecided+=100;
            if(p.plan!=PlanState.Approved||!Accepts(p,p.social,p.levy)){
                bool refused=p.plan==PlanState.Refused;
                if(refused)State.HousingRefused++;else State.HousingWithdrawn++;
                State.HousingDoubt+=100;
                Market.Vacate(p.address,refused?RefusedDays:WithdrawnDays);
                return false;
            }
            State.HousingApproved++;
            if(p.social>0||p.levy>0)State.HousingDoubt+=30;
            // A quick answer lets the builders start at once.
            int early=p.start-day;
            if(early>0){Market.Delay(p.address,-early);p.start=day;p.done-=early;}
            p.plan=PlanState.Settled;Fund(ref p);
            return true;
        }
        // ---- Sales before completion -----------------------------------
        // From halfway through the work, residents who invest can reserve up to half
        // of a building at five percent off for a ten percent deposit.
        void Presell(int day){
            var open=new List<(long flat,int price)>();
            foreach(var p in projects){
                if(p.finished||p.stage!=SiteStage.None||p.units<2||p.paid*2L<p.cost)continue;
                int price=(int)((long)Market.QuoteAt(p.address).Price*95/100),held=0;
                foreach(var s in presales)if(Flat.Address(s.flat)==p.address)held++;
                for(int k=held;k<p.units/2;k++){
                    int u=p.units-1-k;
                    if(u<Flat.Room&&u>=Social(p))open.Add((Flat.Key(p.address,u),price));
                }
            }
            for(int i=0,at=0;i<Market.Households&&at<open.Count;i++){
                var h=Market.At(i);
                var (flat,price)=open[at];
                int deposit=price/10;
                if(!h.Owner||h.Unit==0||h.Arrears>0||h.Balance<600||h.Savings<price*35/100+15000||
                   Geo.Hash((uint)h.Lead^(uint)day*53u)%8!=0||!Offer(h,price*65/100,out _,out _,out _))continue;
                h.Savings-=deposit;Touch(i,h);Org(Builder(Flat.Address(flat))).cash+=deposit;
                presales.Add(new HousingPresale{flat=flat,buyer=h.Lead,price=price,deposit=deposit,day=day});
                State.HousingPresold++;at++;
            }
        }
        int Builder(long address){foreach(var p in projects)if(p.address==address&&!p.addition&&!(p.finished&&address<0))return p.developer;return Developers;}
        // Reserved flats change hands when the building opens. A buyer who can
        // no longer pay loses the deposit. A cancelled flat refunds it.
        void Settle(HousingProject p,int units,int day){
            for(int n=presales.Count-1;n>=0;n--){
                var s=presales[n];
                if(Flat.Address(s.flat)!=p.address)continue;
                presales.RemoveAt(n);
                if(Flat.Unit(s.flat)>=units||Landlord(s.flat)!=p.developer){
                    Org(p.developer).cash-=s.deposit;Credit(s.buyer,s.deposit);continue;
                }
                int i=Market.Locate(s.buyer),debt=(int)((long)s.price*65/100),due=s.price-debt-s.deposit;
                var h=i<0?default:Market.At(i);
                if(i<0||h.Savings<due+3000||!Offer(h,debt,out int bank,out int rate,out _)){State.HousingLapsed++;continue;}
                int loan=Loan.Pack(bank,rate+45,25,false);
                h.Savings-=due;Touch(i,h);
                Org(p.developer).cash-=s.deposit; // Counted again in the full price below.
                Transfer(s.flat,1,p.developer,s.buyer,s.price,new Household{Debt=debt,Loan=loan,Mortgage=Loan.Payment(debt,loan)},
                    0,0,s.price-(int)((long)s.price*97/100),day,DeedKind.Presale,false);
            }
        }
        bool Pending(long address){foreach(var p in projects)if(p.address==address&&!p.addition&&!(p.finished&&address<0))return true;return false;}
        // Interest, repayments and insolvency.
        void Develop(int day){
            for(int i=projects.Count-1;i>=0;i--){
                var p=projects[i];
                ref var org=ref Org(p.developer);
                if(p.posts>0&&p.finished){
                    // Firms have paid this rent in their overhead already.
                    var firm=sim.Report((int)(-1-p.address));
                    int rent=Catalog.Business(firm.Kind)&&!firm.Bankrupt?p.posts*Operations.Overhead*30:0;
                    org.cash+=rent;org.rents+=rent;external+=rent;
                }
                if(p.debt>0){
                    ref var bank=ref banks[BankOf(p.loan)];
                    int interest=Loan.Interest(p.debt,p.loan);
                    org.cash-=interest;org.interest+=interest;bank.cash+=interest;bank.interest+=interest;
                    int repay=p.finished?(int)Min(p.debt,Max(0,org.cash-1000000)/2):0;
                    if(repay>0){org.cash-=repay;Discharge(p.loan,repay);p.debt-=repay;}
                }
                projects[i]=p;
                if(p.finished&&p.debt==0)projects.RemoveAt(i);
            }
            for(int k=0;k<DeveloperCount;k++){
                int id=Developers-k;
                ref var org=ref Org(id);
                if(org.cash>-4000000)continue;
                // Creditors take the sites and unsold flats. A new team buys
                // the name with fresh capital.
                State.HousingBankruptcies++;
                Tell($"{Name(id)} goes bankrupt","Creditors take its unsold homes. Other companies take its sites",0);
                int lender=0;
                for(int i=projects.Count-1;i>=0;i--){
                    var p=projects[i];
                    if(p.developer!=id)continue;
                    lender=BankOf(p.loan);
                    if(!p.finished){
                        // Work stops until the developer with the most money
                        // takes on the site together with its loan.
                        int heir=Developers-(k+1)%DeveloperCount;
                        for(int o=0;o<DeveloperCount;o++)if(o!=k&&Org(Developers-o).cash>Org(heir).cash)heir=Developers-o;
                        if(p.stage!=SiteStage.Land)Track(id).failed++;
                        p.developer=heir;
                        if(p.stage!=SiteStage.None){
                            // The new owner brings a plan of its own.
                            Assign(p,id,heir,day);
                            p.stage=SiteStage.Land;p.plan=PlanState.Settled;p.start=day+30;p.top=p.tries=0;p.due=0;
                            projects[i]=p;continue;
                        }
                        p.failed=true;
                        // Homes completed today have people in them already.
                        if(Market.Building(p.address,out _)){p.done+=45;Market.Delay(p.address,45);}
                        projects[i]=p;continue;
                    }
                    var unsold=new List<long>();
                    Occupancy(p.address,out int units);
                    for(int u=0;u<units;u++){
                        long flat=Flat.Key(p.address,u);
                        if(Landlord(flat)==id&&(occupants[u]<0||!Market.At(occupants[u]).Owner))unsold.Add(flat);
                    }
                    ref var bank=ref banks[lender];
                    if(unsold.Count==0)WriteOff(p.loan,p.debt);
                    else{bank.loans-=p.debt;bank.reo+=p.debt;}
                    for(int n=0;n<unsold.Count;n++)
                        SetTitle(unsold[n],new Title{owner=Lenders-lender,basis=Part(p.debt,unsold.Count,n),since=day});
                    if(buildings.TryGetValue(p.address,out var home))buildings[p.address]=(Lenders-lender,home.built);
                    projects.RemoveAt(i);
                }
                banks[lender].losses-=org.cash;banks[lender].cash+=org.cash;
                org.cash=3000000;external+=3000000;
            }
            // Builders need credit, so a town cannot live without a bank. One
            // that lost all its capital gets new owners, like a developer.
            for(int b=0;b<Banks;b++)if(Capital(b)<0){
                long fresh=3000000-Capital(b);
                banks[b].cash+=fresh;external+=fresh;
            }
            // The housing office buys homes with the budget the city votes it.
            if(Policy.publicHomes>0){
                long budget=(long)Policy.publicHomes*10000;
                Grant(-1,(int)budget);Org(Authority).cash+=budget;
            }
        }

        // ---- Investors -------------------------------------------------
        // Tenanted homes trade between owners. The lease and its deposit pass
        // to the buyer and nobody moves.
        void Invest(int day){
            int month=day/30;
            var stock=new List<(uint order,long flat,int lead,int price,int rent)>();
            foreach(int id in Sellers()){
                if(!byOwner.TryGetValue(id,out var list))continue;
                // A family in lodging keeps only its address, so a bank can sell
                // the flat it repossessed from them with vacant possession.
                foreach(long flat in list){
                    if(Kept(Flat.Address(flat)))continue;
                    uint order=Geo.Hash(Flat.Hash(flat)^(uint)month);
                    if(Occupant(flat,out var h)){
                        if(!h.Owner&&(!h.Homeless||IsBank(id))&&h.ExtraUnits==0&&!Market.BusyFlat(flat))
                            stock.Add((order,flat,h.Lead,h.Price,h.Rent));
                        continue;
                    }
                    // A repossession used to disappear from the investor market
                    // when the displaced family moved. Give owner-occupiers the
                    // first month and never interrupt a listing or renovation.
                    if(!IsBank(id)||!titles.TryGetValue(flat,out var title)||day-title.since<30||
                       Closed(flat)||Market.BusyFlat(flat))continue;
                    var q=Market.QuoteAt(Flat.Address(flat));
                    if(Flat.Unit(flat)>=q.Units||q.Price<=0||q.Rent<=0)continue;
                    // Underwrite a vacant flat with a tenth of rent lost to vacancy.
                    int rent=q.Rent*9/10;
                    // Price the vacant asset from expected rent at the fund's
                    // required yield. Banks keep a floor of 80% of appraisal.
                    int reserve=q.Price*4/5;
                    int bid=(int)Min(q.Price,rent*12000L/Max(1,FixedRate/12));
                    stock.Add((order,flat,0,Max(reserve,bid),rent));
                }
            }
            stock.Sort((a,b)=>a.order!=b.order?a.order.CompareTo(b.order):a.flat.CompareTo(b.flat));
            int at=0;
            // The housing office first, then residents who can invest.
            while(at<stock.Count&&Org(Authority).cash>stock[at].price+500000L&&Policy.publicHomes>0){
                var s=stock[at++];Sell(s.flat,s.price,Authority,default,day);
            }
            for(int i=0;i<Market.Households&&at<stock.Count;i++){
                var h=Market.At(i);
                if(!h.Owner||h.Savings<45000||h.Balance<600||h.Arrears>0||h.Unit==0||
                   Geo.Hash((uint)h.Lead^(uint)month*31u)%24!=0)continue;
                // The market must yield more than the loan costs.
                var s=stock[at];
                int price=s.price,down=price*35/100;
                if(h.Savings<down+15000||h.Lead==s.lead||!Offer(h,price-down,out int bank,out int rate,out _))continue;
                int loan=Loan.Pack(bank,rate+45,25,false),payment=Loan.Payment(price-down,loan);
                if(s.rent-price/1200<payment*8/10)continue;
                at++;
                h.Savings-=down;Touch(i,h);
                Sell(s.flat,s.price,h.Lead,new Household{Debt=price-down,Loan=loan,Mortgage=payment},day);
            }
            // Funds absorb what is left while the yield beats their cost.
            while(at<stock.Count){
                var s=stock[at++];
                int fund=Institutions-(int)(s.order%3);
                if(Org(fund).cash<s.price*2L||s.rent*12L*1000<(long)s.price*(FixedRate/12))continue;
                Sell(s.flat,s.price,fund,default,day);
            }
        }
        // Banks, estates, developers and struggling private landlords sell.
        readonly SortedDictionary<int,List<long>> byOwner=new();
        List<int> Sellers(){
            byOwner.Clear();
            foreach(var p in titles){
                int id=p.Value.owner;
                if(id>0){
                    if(!holdings.ContainsKey(id))continue;
                    int i=Market.Locate(id);
                    if(i<0||Market.At(i).Arrears==0)continue;
                }else if(!IsBank(id)&&id!=Estate)continue;
                if(!byOwner.TryGetValue(id,out var list))byOwner[id]=list=new List<long>();
                list.Add(p.Key);
            }
            // Companies release a few tenanted flats every month.
            int left=Min(400,Market.Households/400);
            for(int i=0;i<Market.Households&&left>0;i++){
                int k=(int)(((long)i*7919+State.Day*31L)%Market.Households);
                var h=Market.At(k);
                if(h.Tenure!=0||h.Unit==0)continue;
                long flat=Flat.Key(Market.AddressOf(k),h.Unit-1);
                int id=Landlord(flat);
                if(id<-Companies&&!IsDeveloper(id)||id>0)continue;
                left--;
                if(!byOwner.TryGetValue(id,out var list))byOwner[id]=list=new List<long>();
                if(!list.Contains(flat))list.Add(flat);
            }
            foreach(var list in byOwner.Values)list.Sort();
            return new List<int>(byOwner.Keys);
        }
        void Sell(long flat,int price,int buyer,Household loan,int day){
            int seller=Landlord(flat),fees=price-(int)((long)price*97/100);
            titles.TryGetValue(flat,out var old);
            int net=Transfer(flat,1,seller,buyer,price,loan,old.debt,old.loan,fees,day,DeedKind.Investment,false);
            if(seller>0)Credit(seller,net);
        }
    }
}
