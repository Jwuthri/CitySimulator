using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    // A site that a company owns, from the purchase to the first day of work.
    public enum SiteStage : byte { None, Land, Proposed, Clearing, Ready }

    [Serializable] public struct DeveloperRecord {
        public int finished,late,failed,homes,posts,bought,sold,proposed,refused,outbid;
    }
    public sealed partial class CityState {
        // One record per developer. Replaced on every change.
        public DeveloperRecord[] Developers;
        // Lots that a company gave up, each followed by the day they may be bought again.
        public int[] DeveloperShun;
    }

    // What a company builds, the neighborhoods it prefers and what it offers the city.
    internal readonly struct Strategy {
        internal readonly string Builds,Seeks;
        internal readonly Kind Kind;
        internal readonly byte Design,Tier,Levels,Social,Levy; // Social is a percent of the homes.
        internal Strategy(string builds,string seeks,Kind kind,byte design,byte tier,byte levels,byte social,byte levy){
            Builds=builds;Seeks=seeks;Kind=kind;Design=design;Tier=tier;Levels=levels;Social=social;Levy=levy;
        }
    }

    internal sealed partial class HousingBook
    {
        internal static readonly Strategy[] Strategies={
            new("Luxury condos","expensive areas",Kind.Homes,3,3,4,0,10),
            new("Shops with homes above","busy areas",Kind.Homes,4,2,4,0,5),
            new("Offices","business areas",Kind.Offices,2,2,5,0,5),
            new("Affordable apartments","low-income areas",Kind.Homes,2,1,4,20,0),
            new("High-rises","areas with tall buildings",Kind.Homes,6,2,5,10,0),
            new("Row houses","built-up areas",Kind.Homes,5,2,3,0,0)};
        internal static Strategy StrategyOf(int id)=>Strategies[Developers-id];
        internal const int AnswerDays=45,ClearDays=180,MostProposals=3,MovingMonths=3;
        const int Rest=60,ShunDays=360;

        internal DeveloperRecord RecordOf(int id)=>State.Developers?[Developers-id]??default;
        ref DeveloperRecord Track(int id){
            var next=new DeveloperRecord[DeveloperCount];
            State.Developers?.CopyTo(next,0);
            State.Developers=next;
            return ref next[Developers-id];
        }
        // The Gazette belongs to the main thread, and this book can run on another.
        readonly List<(string title,string body,int lot)> news=new();
        void Tell(string title,string body,long address)=>news.Add((title,body,Lot(address)));
        void Print(int day){
            foreach(var (title,body,lot) in news)CivicLife.Add(ref State.civic.paper,day,title,body,lot);
            news.Clear();
        }
        static int Lot(long address)=>(int)(-1-address);

        // ---- Sites that companies hold -----------------------------------
        // Their empty flats stay shut, nobody buys one, and once a project is
        // approved the tenants look for another home every week.
        readonly HashSet<long> kept=new(),leaving=new();
        internal bool Kept(long address)=>kept.Count>0&&kept.Contains(address);
        internal bool Leaving(long address)=>leaving.Count>0&&leaving.Contains(address);
        void Keep(){
            kept.Clear();leaving.Clear();
            foreach(var p in projects){
                if(p.stage==SiteStage.None)continue;
                kept.Add(p.address);
                if(p.stage==SiteStage.Clearing)leaving.Add(p.address);
                if(p.was==Kind.Empty||!Owned(p))continue;
                Notice(p.address,1);
                if(p.was!=Kind.Homes)continue;
                Occupancy(p.address,out int units);
                for(int u=0;u<units;u++)if(occupants[u]<0&&!Closed(Flat.Key(p.address,u)))Shut(Flat.Key(p.address,u));
            }
        }
        void Notice(long address,byte notice){
            var t=sim.Tiles[Lot(address)];
            if(t.condition.notice==notice)return;
            sim.Notice(Lot(address),notice);
        }
        bool Owned(in HousingProject p){
            int lot=Lot(p.address);
            ref var t=ref sim.Tiles[lot];
            if(p.was!=Kind.Empty)return t.kind==p.was&&t.lotParent==0&&t.level>0&&t.build==0;
            foreach(int cell in Cells(p))if(sim.Tiles[cell].kind!=Kind.Empty)return false;
            return true;
        }
        IEnumerable<int> Cells(HousingProject p){
            int lot=Lot(p.address),wide=Max(1,(int)p.width),deep=Max(1,(int)p.depth);
            for(int z=0;z<deep;z++)for(int x=0;x<wide;x++)yield return lot+x-(wide-1)/2+(z-(deep-1)/2)*sim.Size;
        }
        internal int HeldBy(int id){int n=0;foreach(var p in projects)if(p.developer==id&&p.stage!=SiteStage.None)n++;return n;}

        // ---- Plans -------------------------------------------------------
        internal Tile PlanTile(in HousingProject p){
            var t=sim.Tiles[Lot(p.address)];
            var plan=new Tile{kind=p.kind,design=p.design,income=p.tier,level=p.level,land=t.land,district=t.district,metroMask=t.metroMask,
                value=t.value,traffic=t.traffic,pollution=t.pollution,mood=t.mood,connected=t.connected,power=t.power,water=t.water,
                health=t.health,education=t.education,park=t.park,group=t.group,
                lotWidth=p.width,lotDepth=p.depth,west=t.kind==Kind.Empty?(byte)0:t.west,south=t.kind==Kind.Empty?(byte)0:t.south};
            // A measured parcel keeps its boundary and gets the layout that the
            // zoning tool would draw for the new use.
            if(!t.parcel.Active||!ParcelBook.For(sim.Tiles).sites.TryGetValue(Lot(p.address),out var site))return plan;
            plan=site.Measure(site.Plan(plan));
            plan.curveFrom=t.curveFrom;plan.curveTo=t.curveTo;
            Raise(ref plan,p.level);
            return plan;
        }
        static void Raise(ref Tile t,int level){t.level=level;if(t.rules.Planned)t.rules.SetHeight(ref t.wings,level);}
        // What a fund pays for one post of finished offices: a year of rent at its
        // required yield.
        long PostValue=>Operations.Overhead*360L*10000/(FixedRate+400);
        long Proceeds(in HousingProject p)=>p.units>0?(long)(p.units-Social(p))*p.price:p.posts*PostValue;
        // Homes, posts, cost and price for the height that the project has now.
        void Shape(ref HousingProject p)=>Shape(ref p,PlanTile(p));
        void Shape(ref HousingProject p,Tile t){
            int lot=Lot(p.address);
            Raise(ref t,p.level);
            if(p.kind==Kind.Homes){
                p.posts=0;p.units=(int)Min(Flat.Room,UpgradeCase.Units(lot,t));p.price=Max(60000,sim.PriceFor(lot,t));
                // Each level above the first costs three points more of the price.
                p.cost=(int)Min(1500000000L,(long)p.units*p.price*(Haven.Builders.WorksShare+3*(p.level-1))/100);
            }else{
                p.units=p.price=0;p.posts=Catalog.JobCapacity(t);
                p.cost=(int)Min(1500000000L,(long)p.posts*UpgradeCase.PostArea*(UpgradeCase.FloorCost(1)+UpgradeCase.FloorCost(p.level))/2);
            }
        }
        // The same project with fewer floors.
        internal HousingProject Lower(HousingProject p,int level){
            level=Clamp(level,1,(int)p.top);
            if(level==p.level)return p;
            p.level=(byte)level;Shape(ref p);
            p.offerSocial=p.units*StrategyOf(p.developer).Social/100;
            return p;
        }
        internal int Jobs(in HousingProject p)=>Catalog.JobCapacity(PlanTile(p));
        // City tax a month once the building is full, at today's rates.
        internal int TaxOf(in HousingProject p){
            var t=PlanTile(p);var bands=new TaxBands();
            if(t.kind==Kind.Homes)bands[t.income-1]+=Catalog.Capacity(t)*Catalog.TaxYield(t);
            if(t.kind!=Kind.Homes||Catalog.Mixed(t))bands.AddBusiness(t,Catalog.JobCapacity(t)*Catalog.ShopTaxYield(t));
            return bands.Collect(State.Rates).Total;
        }

        // ---- Offers for land ---------------------------------------------
        // The best plan a company has for a site, and what it would pay. The price
        // is for the site, or for each cell of open land.
        bool Bid(int id,int lot,long ask,bool cells,in HousingProject held,out HousingProject best,out long gain){
            var s=StrategyOf(id);
            var t=sim.Tiles[lot];
            best=default;gain=-1;
            int hurdle=Hurdle(-1L-lot),top=Min(held.top>0?held.top:s.Levels,1+(t.value-Viability.Floor(1))/12);
            if(top<1)return false;
            Span<(byte wide,byte deep)> shapes=stackalloc (byte,byte)[3];
            int count=1;
            if(held.width>0)shapes[0]=(held.width,held.depth);
            else if(t.kind!=Kind.Empty)shapes[0]=((byte)t.Width,(byte)t.Depth);
            else{
                var usual=Footprint.DefaultSize(s.Kind,s.Design);
                shapes[0]=((byte)usual.x,(byte)usual.y);shapes[1]=((byte)usual.y,(byte)usual.x);shapes[2]=(1,1);
                count=usual.x*usual.y>1?3:1;
            }
            long cash=Org(id).cash;
            int seats=s.Kind==Kind.Homes?HomeRoom:Max(40,sim.Stats.Jobs*8/100);
            for(int n=0;n<count;n++){
                var plan=new HousingProject{address=-1L-lot,developer=id,kind=s.Kind,design=s.Design,tier=s.Tier,was=t.kind,
                    width=shapes[n].wide,depth=shapes[n].deep,flats=held.flats,families=held.families,moving=held.moving,levy=s.Levy,offerLevy=s.Levy};
                if(t.kind==Kind.Empty&&held.width==0&&!Free(plan))continue;
                long price=cells?ask*plan.width*plan.depth:ask;
                plan.level=1;var model=PlanTile(plan);
                for(int level=top;level>=1;level--){
                    var p=plan;p.level=p.top=(byte)level;
                    Shape(ref p,model);
                    if(p.units+p.posts==0||p.units+p.posts>seats)continue;
                    p.social=p.offerSocial=p.units*s.Social/100;
                    // What is left for the land once the works, the city and the profit are paid.
                    long room=(Proceeds(p)*100/(100+hurdle)-Haven.Builders.Spend(p.cost,0,p.levy,Policy.developerAid,FixedRate))*100/103-p.moving;
                    if(room<price||room-price<=gain)continue;
                    long offer=price+(room-price)*(25+(int)(Geo.Hash((uint)lot^(uint)id*7919u)%30))/100;
                    // The company brings a third of the money, and half of that today.
                    if((p.cost+offer+p.moving)*35/200>cash-200000)continue;
                    if(!sim.Wanted(lot,PlanTile(p),p.posts))break;
                    p.land=(int)Min(400000000L,offer);best=p;gain=room-price;
                }
            }
            return gain>=0;
        }
        bool Free(in HousingProject p){
            int lot=Lot(p.address),size=sim.Size,wide=p.width,deep=p.depth,x=lot%size-(wide-1)/2,z=lot/size-(deep-1)/2;
            // Larger footprints use the full-size map's coordinates.
            if(x<0||z<0||x+wide>size||z+deep>size||wide*deep>1&&size!=Grid.N)return false;
            foreach(int cell in Cells(p))if(!sim.OpenLand(cell)||Shunned(cell))return false;
            return true;
        }
        // Homes the city can still absorb on top of those being planned and built.
        int HomeRoom{get{
            int units=sim.Market.Units,empty=Max(0,units-sim.Market.Households),coming=0;
            foreach(var p in projects)if(!p.finished)coming+=p.units;
            return empty*100>units*12?0:Max(24,units*6/100)-coming;
        }}
        bool Shunned(int lot){
            var list=State.DeveloperShun;
            for(int i=0;i+1<(list?.Length??0);i+=2)if(list[i]==lot&&list[i+1]>State.Day)return true;
            return false;
        }
        void Shun(int lot,int day){
            var next=new List<int>{lot,day+ShunDays};
            for(int i=0;i+1<(State.DeveloperShun?.Length??0);i+=2)
                if(State.DeveloperShun[i+1]>day&&State.DeveloperShun[i]!=lot)next.AddRange(new[]{State.DeveloperShun[i],State.DeveloperShun[i+1]});
            State.DeveloperShun=next.ToArray();
        }

        // What every owner of a building wants for it. False when one of them
        // refuses, or when the building is not worth replacing.
        readonly List<(long flat,int width,long value)> parts=new();
        internal bool Ask(int lot,out long price,out int families,out int flats,out long moving){
            price=moving=0;families=flats=0;parts.Clear();
            ref var t=ref sim.Tiles[lot];
            long address=-1L-lot;
            if(!sim.Replaceable(lot)||t.age<90||Shunned(lot))return false;
            foreach(var p in projects)if(p.address==address&&(!p.addition||p.units>0))return false;
            if(t.kind!=Kind.Homes){
                // Working premises are not for sale. Closed and half-empty ones are.
                var firm=sim.Report(lot);
                if(!firm.Bankrupt&&firm.Crew.Hired*2>=firm.Crew.Positions)return false;
                price=(long)Catalog.PhysicalCapacity(t)*UpgradeCase.PostArea*UpgradeCase.FloorCost(t.level)*(firm.Bankrupt?35:60)/100;
                return price>0;
            }
            var q=Occupancy(address,out flats);
            if(q.Units==0)return false;
            int wear=0,empty=0;
            for(int u=0;u<flats;u++){
                long flat=Flat.Key(address,u);
                if(promised.Contains(flat)||Closed(flat)||Market.BusyFlat(flat))return false;
                wear+=Flat.Condition(flat,RenovatedDay(flat),State.Day);
                int i=occupants[u],owner,width=1;long value,debt;
                if(i>=0&&Market.At(i).Unit-1!=u)continue; // Part of a joined flat.
                var h=i<0?default:Market.At(i);
                if(i<0)empty++;else{width+=h.ExtraUnits;families++;moving+=(long)MovingMonths*h.Rent;}
                if(h.Owner){
                    if(Geo.Hash((uint)h.Lead^0x5e11u)%6==0)return false; // Will not leave at any price.
                    value=h.Price*125L/100;debt=h.Debt;
                }else{
                    owner=Landlord(flat);
                    if(owner==Authority||IsDeveloper(owner)||owner>0&&Geo.Hash((uint)owner^0x5e11u)%10==0)return false;
                    // Joined flats keep their own titles and loans.
                    for(int k=0;k<width;k++){
                        titles.TryGetValue(flat+k,out var title);
                        value=Max((long)Flat.Worth(q.Price,Flat.Quality(flat,RenovatedDay(flat),State.Day))*(i<0?100:owner>0?115:108)/100,title.debt*105L/100);
                        parts.Add((flat+k,1,value));price+=value;
                    }
                    continue;
                }
                value=Max(value,debt*105/100);
                parts.Add((flat,width,value));price+=value;
            }
            return CanMove(families)&&(t.level<=2||empty*2>=flats||wear<55*flats);
        }
        // Tenants of a full city have nowhere to go, so no company tries.
        bool CanMove(int families)=>families==0||sim.Market.Units-sim.Market.Households-closedFlats.Count>=families*4;

        internal string Survey(){ // TEMP
            int homes=0,can=0,old=0,ask=0,pay=0,low=0;long best=0,open=0;
            for(int n=0;n<sim.BuildingCount;n++){
                int lot=sim.BuildingId(n);ref var t=ref sim.Tiles[lot];
                if(t.kind!=Kind.Homes||t.people==0)continue;
                homes++;if(t.level==1)low++;if(!sim.Replaceable(lot))continue;can++;if(t.age<90)continue;old++;
                if(!Ask(lot,out long price,out int families,out int flats,out long moving))continue;ask++;
                bool any=false;
                for(int k=0;k<DeveloperCount;k++)if(Bid(Developers-k,lot,price,false,new HousingProject{families=families,flats=flats,moving=(int)moving},out _,out long gain)){any=true;best=Max(best,gain);}
                if(any)pay++;
            }
            return $"day {State.Day}: {homes} occupied homes, {low} at level 1, {can} replaceable, {old} old, {ask} for sale, {pay} pay, best {best:N0}. Homes {sim.Market.Units}, households {sim.Market.Households}, closed {closedFlats.Count}";
        }
        // ---- The weekly search -------------------------------------------
        // ponytail: a few hundred lots a week, drawn by the date. Look at them all
        // if companies ever run out of sites.
        const int Sample=192;
        void Hunt(int day){
            var zones=sim.NeighborhoodsNow;
            if(day%7!=3||zones.Length==0||sim.Region!=null||!sim.LandForSale)return;
            Span<int> free=stackalloc int[DeveloperCount];int buyers=0;
            for(int k=0;k<DeveloperCount;k++){
                int id=Developers-k,busy=0;
                foreach(var p in projects)if(p.developer==id&&!p.finished&&!p.addition)busy+=p.stage!=SiteStage.None?9:1;
                if(busy<4&&Org(id).cash>500000&&Geo.Hash((uint)day*31u+(uint)k)%170<Appetite)free[buyers++]=id;
            }
            if(buyers==0)return;
            var offers=new List<(int id,long score,HousingProject plan)>();
            void Look(int lot,long ask,bool cells,in HousingProject held,Span<int> companies,ReadOnlySpan<NeighborhoodPoint> areas){
                int zone=sim.NeighborhoodOf(lot);
                foreach(int id in companies){
                    int fit=Fit(id,zone,areas);
                    // Open land is nearly always the better deal. One week in three
                    // a company goes for old buildings first.
                    int taste=!cells&&Geo.Hash((uint)day*131u^(uint)id)%3==0?20:1;
                    if(fit>=70&&Bid(id,lot,ask,cells,held,out var plan,out long gain))offers.Add((id,gain*fit/100*fit*taste,plan));
                }
            }
            uint draw=Geo.Hash((uint)day^0x1a4du);
            for(int n=0,count=sim.BuildingCount;n<Min(Sample,count);n++){
                int lot=sim.BuildingId((int)((draw+n*7919L)%count));
                if(!Ask(lot,out long price,out int families,out int flats,out long moving))continue;
                Look(lot,price,false,new HousingProject{families=families,flats=flats,moving=(int)moving},free[..buyers],zones);
            }
            for(int n=0;n<Min(Sample*20,sim.Tiles.Length);n++){
                // Open land next to a road.
                int lot=(int)((draw+n*104729L)%sim.Tiles.Length);
                if(!sim.OpenLand(lot)||sim.Frontage(lot)<0||Shunned(lot)||!sim.Fronts(lot))continue;
                foreach(var z in zones)if(z.zone==sim.NeighborhoodOf(lot)&&z.price>0){Look(lot,z.price*2L/5,true,default,free[..buyers],zones);break;}
            }
            // Every company goes for its best site. Where others want the same one
            // nearly as much as their own best, the highest offer wins.
            var most=new long[DeveloperCount];
            foreach(var o in offers)most[Developers-o.id]=Max(most[Developers-o.id],o.score);
            offers.Sort((a,b)=>a.score!=b.score?b.score.CompareTo(a.score):a.plan.address!=b.plan.address?a.plan.address.CompareTo(b.plan.address):b.id.CompareTo(a.id));
            var done=new HashSet<int>();var taken=new HashSet<long>();
            foreach(var o in offers){
                if(done.Contains(o.id)||taken.Contains(o.plan.address))continue;
                var win=Best(offers,o,most,done);
                bool clear=true;
                foreach(int cell in Cells(win))clear&=!taken.Contains(-1L-cell);
                if(!clear)continue;
                foreach(int cell in Cells(win))taken.Add(-1L-cell);
                done.Add(win.developer);
                if(win.developer!=o.id){done.Add(o.id);Track(o.id).outbid++;}
                Purchase(win,day);
            }
        }
        // The highest offer among the companies that want this site.
        static HousingProject Best(List<(int id,long score,HousingProject plan)> offers,(int id,long score,HousingProject plan) lead,long[] most,HashSet<int> done){
            var win=lead.plan;
            foreach(var o in offers)
                if(o.plan.address==lead.plan.address&&!done.Contains(o.id)&&o.score*5>=most[Developers-o.id]*4&&o.plan.land>win.land)win=o.plan;
            return win;
        }
        // How well a neighborhood suits a company, in percent of the city average.
        static int Fit(int id,int zone,ReadOnlySpan<NeighborhoodPoint> areas){
            long part=0,whole=0,size=0,sizes=0;
            foreach(var a in areas){
                var (value,weight)=(Developers-id) switch{
                    0=>((long)a.price,a.homes),
                    1=>((long)a.posts,a.buildings),
                    2=>((long)a.posts,Max(1,a.people)),
                    3=>((long)a.income,a.households),
                    4=>((long)a.floors,a.buildings),
                    _=>((long)a.buildings,1)};
                // Prices and incomes are averages already.
                long sum=(Developers-id) is 0 or 3?value*weight:value;
                whole+=sum;sizes+=weight;
                if(a.zone==zone){part=sum;size=weight;}
            }
            if(size==0||whole==0)return 0;
            double ratio=part/(double)size/(whole/(double)Max(1,sizes));
            return (int)Clamp(100*(Developers-id==3?1/Max(.1,ratio):ratio),0,300);
        }

        // ---- Buying and selling a site -----------------------------------
        void Purchase(HousingProject p,int day){
            int id=p.developer,lot=Lot(p.address);
            if(p.was==Kind.Homes){
                Ask(lot,out long ask,out p.families,out p.flats,out long moving);
                long paid=0;p.moving=(int)moving;
                foreach(var (flat,width,value) in parts){
                    int price=(int)Min(1000000000L,value*p.land/Max(1,ask)),fees=price-(int)((long)price*97/100);
                    paid+=price;
                    int i=occupants[Flat.Unit(flat)];
                    var h=i<0?default:Market.At(i);
                    if(h.Owner){
                        // The family sells and stays as a tenant until it has to leave.
                        int debt=h.Debt,loan=h.Loan,held=h.Deposit;
                        h.Tenure=0;h.Debt=h.Mortgage=h.Loan=h.Principal=h.Interest=h.Fees=0;
                        h.AgreedRent=h.Deposit=h.Housing=h.Rent;h.MonthsLeft=12;
                        Touch(i,h);
                        int net=Transfer(flat,width,h.Lead,id,price,default,debt,loan,fees,day,DeedKind.Development,false);
                        Credit(h.Lead,net-h.Deposit+held);
                    }else{
                        int seller=Landlord(flat);
                        titles.TryGetValue(flat,out var title);
                        int net=Transfer(flat,1,seller,id,price,default,title.debt,title.loan,fees,day,DeedKind.Development,false);
                        if(seller>0)Credit(seller,net);
                    }
                }
                p.land=(int)paid;
            }else{
                int seller=HousingMarket.Freeholder(p.address);
                Pay(id,seller,p.land);Org(id).spent+=p.land;Org(seller).proceeds+=p.land;
                // The seller clears what it owes for floors it added.
                for(int i=projects.Count-1;i>=0;i--){
                    var a=projects[i];
                    if(a.address!=p.address)continue;
                    Repay(ref a);projects.RemoveAt(i);
                }
            }
            p.stage=SiteStage.Land;p.plan=PlanState.Settled;p.filed=day;p.start=day+7;p.social=p.levy=0;
            Borrow(ref p,p.land);
            Track(id).bought++;
            projects.Add(p);
            projects.Sort((a,b)=>a.address!=b.address?a.address.CompareTo(b.address):a.filed.CompareTo(b.filed));
        }
        void Repay(ref HousingProject p){
            if(p.debt>0){Pay(p.developer,0,p.debt);Discharge(p.loan,p.debt);}
            p.debt=0;
        }
        // The flats of a held site follow the company that holds it.
        void Assign(in HousingProject p,int from,int to,int day){
            for(int u=0;u<p.flats;u++){
                long flat=Flat.Key(p.address,u);
                if(Landlord(flat)==from)SetTitle(flat,new Title{owner=to,basis=p.land/Max(1,p.flats),since=day});
            }
        }
        // Another company that sees a profit in the site buys it.
        bool SellOn(ref HousingProject p,int day){
            var win=default(HousingProject);
            p.top=0;
            for(int k=0;k<DeveloperCount;k++){
                int id=Developers-k;
                if(id!=p.developer&&HeldBy(id)==0&&Org(id).cash>500000&&Bid(id,Lot(p.address),p.land*4L/5,false,p,out var plan,out _)&&plan.land>win.land)win=plan;
            }
            if(win.developer==0)return false;
            int seller=p.developer;
            Pay(win.developer,seller,win.land);Org(win.developer).spent+=win.land;Org(seller).proceeds+=win.land;
            Repay(ref p);
            Assign(p,seller,win.developer,day);
            Track(seller).sold++;Track(win.developer).bought++;
            win.stage=SiteStage.Land;win.plan=PlanState.Settled;win.filed=day;win.start=day+14;win.social=win.levy=0;win.due=0;
            Borrow(ref win,win.land);
            p=win;return true;
        }
        // Nobody wants the site. Land goes back to the estate company for less, and
        // a building becomes an ordinary rental again.
        bool GiveUp(ref HousingProject p,int day)=>SellOn(ref p,day)||Release(ref p,day);
        bool Release(ref HousingProject p,int day){
            Shun(Lot(p.address),day);
            Reopen(p);
            if(p.was==Kind.Homes&&Owned(p)){
                p.stage=SiteStage.None;p.plan=PlanState.Settled;p.addition=p.finished=true;p.units=p.posts=0;
                p.cost=p.paid=p.land;p.done=day;p.social=p.levy=0;
                return true;
            }
            if(Owned(p))Pay(HousingMarket.Freeholder(p.address),p.developer,p.land*9L/10);
            Repay(ref p);
            return false;
        }
        void Reopen(in HousingProject p){
            for(int u=0;u<p.flats;u++)Reopen(Flat.Key(p.address,u));
            if(p.was!=Kind.Empty&&Owned(p))Notice(p.address,0);
        }

        // ---- A held site, day by day --------------------------------------
        // False when the company no longer has it.
        bool Holding(ref HousingProject p,int day){
            int lot=Lot(p.address);
            var t=sim.Tiles[lot];
            if(p.stage==SiteStage.Ready&&t.kind==p.kind&&t.design==p.design&&t.level==p.level&&t.build>0){Break(ref p,day,t.build);return true;}
            if(p.was==Kind.Empty&&t.kind==Kind.Homes&&t.lotParent==0){
                // The player zoned the land. The company builds what the zone allows.
                p.stage=SiteStage.Land;p.plan=PlanState.Settled;
                if(t.build==0&&t.level==0)return true;
                p.design=(byte)t.design;p.tier=(byte)t.income;p.level=(byte)Max(1,t.level);p.width=(byte)t.Width;p.depth=(byte)t.Depth;
                p.kind=Kind.Homes;p.posts=0;p.units=Max(1,Market.Units(p.address));p.price=Max(60000,Market.QuoteAt(p.address).Price);
                p.cost=(int)Min(1500000000L,(long)p.units*p.price*Haven.Builders.WorksShare/100);p.social=p.levy=0;
                Break(ref p,day,Max(1,t.build));return true;
            }
            if(!Owned(p)){
                // The player used or cleared it. A sale of open land is undone.
                if(p.was==Kind.Empty)Pay(HousingMarket.Freeholder(p.address),p.developer,p.land);
                Reopen(p);Repay(ref p);return false;
            }
            bool allowed=p.was==Kind.Empty?Clean(p):sim.Replaceable(lot);
            if(!allowed)return Release(ref p,day);
            switch(p.stage){
                case SiteStage.Land:return day<p.start||File(ref p,day);
                case SiteStage.Proposed:Answer(ref p,day);return true;
                case SiteStage.Clearing:
                    if(p.was!=Kind.Homes||t.people==0&&Market.QuoteAt(p.address).Households==0&&!Working(p.address)){p.stage=SiteStage.Ready;p.start=day;return true;}
                    if(day-p.start<ClearDays)return true;
                    break;
                default:
                    if(day-p.start<30)return true;
                    break;
            }
            // The families found nothing they can pay, or the works never began.
            Track(p.developer).failed++;
            if(t.people>0)Tell($"{Name(p.developer)} drops a project",$"The tenants at {Market.AddressLabel(p.address)} found no other home in time. They can stay",p.address);
            return GiveUp(ref p,day);
        }
        internal bool Clean(in HousingProject p){foreach(int cell in Cells(p))if(!sim.OpenLand(cell))return false;return true;}
        bool Working(long address){foreach(var w in works)if(Flat.Address(w.flat)==address)return true;return false;}
        // The company brings its best plan for today's market. After a refusal the
        // next one is lower.
        bool File(ref HousingProject p,int day){
            int waiting=0;
            foreach(var o in projects)if(o.stage==SiteStage.Proposed)waiting++;
            if(waiting>=MostProposals)return true;
            Count(ref p);
            if(p.tries>2)return GiveUp(ref p,day);
            // Without a plan that pays, the company waits for a better month.
            if(!CanMove(p.families)||!Bid(p.developer,Lot(p.address),p.land*9L/10,false,p,out var plan,out _)){p.tries++;p.start=day+30;return true;}
            plan.land=p.land;plan.loan=p.loan;plan.debt=p.debt;plan.tries=p.tries;plan.was=p.was;
            plan.stage=SiteStage.Proposed;plan.plan=PlanState.Waiting;plan.filed=day;plan.start=day+AnswerDays;
            p=plan;
            Track(p.developer).proposed++;
            if(p.families>0||p.units>=30||p.posts>=60)
                Tell($"{Name(p.developer)} wants to build",$"{Pitch(p)} at {Market.AddressLabel(p.address)}. "+
                    (p.families>0?p.families+(p.families==1?" household":" households")+" would move":"The city decides within "+AnswerDays+" days"),p.address);
            return true;
        }
        // Who lives there now, and what it costs to help them move.
        void Count(ref HousingProject p){
            p.families=0;p.moving=0;
            if(p.was!=Kind.Homes||!Market.Range(p.address,out int first,out int count))return;
            p.families=count;
            for(int i=first;i<first+count;i++)p.moving+=MovingMonths*Market.At(i).Rent;
        }
        internal string Pitch(in HousingProject p)=>StrategyOf(p.developer).Builds+", "+(p.units>0?p.units+(p.units==1?" home":" homes"):p.posts+" jobs");
        // An open proposal never changes the map. Only an approval does.
        void Answer(ref HousingProject p,int day){
            void Rested(ref HousingProject q,int days,bool lower=true){
                q.stage=SiteStage.Land;q.plan=PlanState.Settled;q.start=day+days;q.tries++;if(lower)q.top=(byte)Max(1,q.level-1);q.social=q.levy=0;
            }
            if(p.plan==PlanState.Waiting){
                if(day>=p.start)Rested(ref p,Rest,false);
                return;
            }
            State.HousingDecided+=100;
            if(p.plan==PlanState.Refused){
                State.HousingRefused++;State.HousingDoubt+=100;Track(p.developer).refused++;
                Rested(ref p,RefusedDays);return;
            }
            if(!Accepts(p,p.social,p.levy)){
                State.HousingWithdrawn++;State.HousingDoubt+=100;
                Rested(ref p,WithdrawnDays);return;
            }
            State.HousingApproved++;
            if(p.social>p.offerSocial||p.levy>p.offerLevy||p.level<p.top)State.HousingDoubt+=30;
            Count(ref p);
            if(p.families>0&&Market.Range(p.address,out int first,out int count))for(int i=first;i<first+count;i++){
                var h=Market.At(i);
                Credit(p.developer,-(long)MovingMonths*h.Rent);Credit(h.Lead,(long)MovingMonths*h.Rent);
            }
            p.plan=PlanState.Settled;p.stage=SiteStage.Clearing;p.start=day;
            p.due=day+(p.families>0?Rest:0)+Catalog.Duration(PlanTile(p))+3;
        }
        // Work began this morning.
        void Break(ref HousingProject p,int day,int days){
            for(int u=0;u<p.flats;u++){long flat=Flat.Key(p.address,u);Unlink(flat);renovated.Remove(flat);Reopen(flat);}
            buildings.Remove(p.address);
            Repay(ref p);
            p.land+=p.moving;p.moving=0;
            Borrow(ref p,p.cost+(long)p.land);
            Permission(ref p);
            p.stage=SiteStage.None;p.plan=PlanState.Settled;p.start=day;p.done=day+days;
            if(p.due==0)p.due=p.done+3;
            if(p.units>=20||p.posts>=40)Tell($"{Name(p.developer)} breaks ground",$"{Pitch(p)} at {Market.AddressLabel(p.address)}",p.address);
        }
        // Finished offices go to the fund with the most money.
        void Handover(ref HousingProject p){
            int fund=Institutions;
            for(int k=1;k<3;k++)if(Org(Institutions-k).cash>Org(fund).cash)fund=Institutions-k;
            long price=p.posts*PostValue;
            p.addition=true;
            if(Org(fund).cash<price+1000000)return; // The company lets them itself.
            Pay(fund,p.developer,price);Org(fund).spent+=price;Org(p.developer).proceeds+=price;
            Repay(ref p);p.posts=0;
        }
        void Complete(in HousingProject p,int day){
            ref var r=ref Track(p.developer);
            r.finished++;r.homes+=p.units;r.posts+=p.posts;
            if(p.failed||p.due>0&&day>p.due)r.late++;
        }
    }

    public sealed partial class CitySim
    {
        // Land that the player's own networks cross. Set by the game, empty in checks.
        internal Func<int,bool> Blocked;
        // Imported cities stand on real parcels that no company may touch.
        internal bool LandForSale=>size!=Grid.N||!RealRegion.Active;
        internal bool Fronts(int lot)=>sites[lot].Group!=0&&sites[lot].Depth==1;
        internal bool OpenLand(int i){
            ref var t=ref Tiles[i];
            if(t.kind!=Kind.Empty||t.land!=Land.Plain||t.lotParent!=0||t.publicPath||t.submergedRoad||t.spanRoot!=0||t.district.Active||Blocked?.Invoke(i)==true)return false;
            if(size!=Grid.N)return true;
            if(Bay.Protected(i)||ParcelBook.For(Tiles).Occupied(i)||Curves.Reserved(Tiles,i))return false;
            for(int d=0;d<4;d++){int next=EarthField.Next(i,d);if(next>=0&&Tiles[next].slip!=0)return false;}
            return true;
        }
        // A plain building. Landmarks, protected buildings and whatever the player
        // designed stay out of reach.
        internal bool Replaceable(int lot){
            ref var t=ref Tiles[lot];
            return Grid.Zoned(t.kind)&&t.lotParent==0&&t.level>0&&t.build==0&&!Viability.Protected(t)&&!t.district.Active&&t.style.Automatic&&t.condition.damage==0&&t.condition.daysLeft==0&&
                Fronts(lot)&&(size!=Grid.N||!Bay.Protected(lot))&&Blocked?.Invoke(lot)!=true&&Automatic(lot,t);
        }
        // True while the layout is the one that the zoning tool drew.
        bool Automatic(int lot,Tile t){
            CurveParcel site=null;
            if(t.blockForm!=0||t.parcel.Active&&(!ParcelBook.For(Tiles).sites.TryGetValue(lot,out site)||site.painted))return false;
            if(!t.wings.Custom)return true;
            if(!t.rules.Planned)return false;
            t.rules.SetHeight(ref t.wings,1);
            var plain=t;
            for(int side=0;side<2;side++){
                if(site!=null)plain=site.Plan(plain);
                else plain.wings=t.rules.Layout(t.rules.minFloors,t.design,side==1);
                t.rules.SetHeight(ref plain.wings,1);
                if(plain.wings.Same(t.wings))return true;
            }
            return false;
        }
        // Demand, utilities and, for offices, people to work there.
        internal bool Wanted(int lot,Tile plan,int posts){
            int group=sites[lot].Group;
            var net=networks[group];
            if(net.Generation<=net.PowerLoad||net.Supply<=net.WaterLoad||net.DemandFor(plan,ShareAt(lot,group))<45)return false;
            int zone=ZoneNear(lot,group);
            return posts==0||zone>=0&&zone<economies.Length&&economies[zone].Manned(posts);
        }
        // The price of one home in a building that does not stand yet.
        internal int PriceFor(int lot,Tile plan){
            var s=sites[lot];bool bus=false;
            for(int b=0;b<8;b++)bus|=stops[lot*8+b]>0;
            var q=new PropertyQuote{MarketPressure=propertyQuotes[lot].MarketPressure};
            new HousingJob{FixedRate=Book.FixedRate,Demand=operating.ResidentialDemand,Premium=State.economy.activePremium,
                Vacancy=100*Math.Max(0,operating.Homes-operating.Population)/Math.Max(1,operating.Homes)}
                .Appraise(lot,plan,plan.design*8+plan.income,ref q,s.WorkDistance,s.Coast,bus,railAccess[lot]);
            return q.Price;
        }
        internal void Notice(int lot,byte notice){var t=map[lot];t.condition.notice=notice;ChangeHome(lot,t);}

        // Approved projects whose site is empty go on the map before the day starts,
        // like a player's own edit.
        internal int Groundbreaking {get;private set;}
        void BreakGround(){
            bool any=false;
            foreach(var p in Book.projects){
                if(p.stage!=SiteStage.Ready)continue;
                int lot=(int)(-1-p.address);
                if(!(p.was==Kind.Empty?Book.Clean(p):Replaceable(lot)&&Tiles[lot].kind==p.was&&(p.was!=Kind.Homes||Tiles[lot].people==0)))continue;
                var old=Tiles[lot];
                var plan=Book.PlanTile(p);
                plan.build=Catalog.Duration(plan);
                int wide=Math.Max(1,(int)p.width),deep=Math.Max(1,(int)p.depth);
                if(wide*deep==1)Tiles[lot]=plan;
                else{
                    int west=p.was==Kind.Empty?(wide-1)/2:old.west,south=p.was==Kind.Empty?(deep-1)/2:old.south;
                    new Footprint(lot%size-west,lot/size-south,wide,deep).Place(Tiles,lot,plan);
                }
                Clear(lot,State.Day);
                any=true;
            }
            if(!any)return;
            Evaluate(false);Groundbreaking++;
        }
    }
}
