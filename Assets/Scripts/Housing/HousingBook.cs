using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    internal enum DeedKind : byte { Sale, Tenant, Inheritance, Estate, Foreclosure, Development, Investment, Arrival, Presale }

    [Serializable] public struct HousingOrg {
        public long cash,rents,costs,interest,taxes,proceeds,spent;
        public int sales,unitsSold,purchases;
    }

    public sealed partial class CityState {
        // Titles, deeds, renovations and new buildings in one compressed table.
        public string HousingTitles;
        // A save can fall between a deed and the daily posting to the treasury.
        public long HousingDue;
        public long[] HousingCredits;
        public HousingOrg[] HousingOrgs;
        public int HousingFounded,HousingClosedAccounts,HousingInherited;
    }

    public sealed partial class CitySim {
        internal HousingBook Book { get; private set; }
    }

    // Who owns each flat, what is owed on it, and every past transfer. One book
    // covers the grid and the suburbs, so a landlord can live in either.
    internal sealed partial class HousingBook : IDisposable
    {
        // Ids -1..-8 are the original property companies.
        internal const int Companies=8,Authority=-9,Institutions=-10,Lenders=-13,Developers=-18,
            Builders=-24,Agents=-27,Insurer=-28,Estate=-29,OrgCount=29,Banks=5,DeveloperCount=6,BuilderCount=3;
        static readonly string[] names={null,null,null,null,null,null,null,null,
            "City Housing Office","Meridian Pension Fund","Northgate Property Trust","Solaris Insurance Real Estate",
            "Harbor Savings Bank","First Union Mortgage","Cooperative Credit","Metropolitan Bank","Lantern Building Society",
            "Quayside Developments","Arcade Urban","Foundry & Co.","Orchard Homes","Skyline Partners","Keystone Living",
            "Mason Brothers","Plumb Line Works","Greenframe Retrofit","Agents' Exchange","Mutual Home Insurance","Estate administrators"};
        internal static string Name(int id)=>id>=0?null:id>=-Companies?HousingMarket.Firm(id):-1-id<names.Length?names[-1-id]:"Investor";
        internal static bool IsBank(int id)=>id<=Lenders&&id>Lenders-Banks;
        internal static bool IsDeveloper(int id)=>id<=Developers&&id>Developers-DeveloperCount;

        internal struct Title { internal int owner,debt,loan,payment,basis,since; }
        internal struct Deed { internal long flat; internal int day,price,seller,buyer,prior; internal DeedKind kind; }

        readonly CitySim sim;
        CityState State=>sim.State;
        HousingMarket Market=>sim.Homes;
        internal readonly Dictionary<long,Title> titles=new();
        readonly Dictionary<int,List<long>> holdings=new();
        readonly Dictionary<long,int> renovated=new();
        readonly Dictionary<long,(int owner,int built)> buildings=new();
        internal readonly List<Deed> deeds=new();
        readonly Dictionary<long,int> lastDeed=new();
        readonly Dictionary<int,(int first,int second)> heirs=new();
        internal HousingOrg[] orgs=new HousingOrg[OrgCount];
        internal NativeHashSet<long> promised;
        internal NativeList<Household> closed;
        internal NativeList<int> arrived;

        internal HousingBook(CitySim sim){
            this.sim=sim;
            promised=new NativeHashSet<long>(256,Allocator.Persistent);
            closed=new NativeList<Household>(64,Allocator.Persistent);
            arrived=new NativeList<int>(64,Allocator.Persistent);
            Load();
        }
        public void Dispose(){
            if(promised.IsCreated)promised.Dispose();
            if(closed.IsCreated)closed.Dispose();
            if(arrived.IsCreated)arrived.Dispose();
        }

        internal ref HousingOrg Org(int id)=>ref orgs[-1-id];
        internal void Pay(int from,int to,long amount){
            if(from<0)Org(from).cash-=amount;
            if(to<0)Org(to).cash+=amount;
        }

        // ---- Titles ----------------------------------------------------
        int Default(long flat){
            long address=Flat.Address(flat);
            buildings.TryGetValue(address,out var b);
            if(b.owner!=0)return b.owner;
            if(PublicBuilding(address))return Authority;
            return PrivateOwner(Flat.Hash(flat),HousingMarket.Freeholder(address));
        }
        static bool PublicBuilding(long address)=>Geo.Hash((uint)(address^(address>>32))^0x51u)%100<13;
        static int DefaultOwner(int owner,bool authority,uint f,int freeholder){
            if(owner!=0)return owner;
            if(authority)return Authority;
            return PrivateOwner(f,freeholder);
        }
        static int PrivateOwner(uint f,int freeholder){
            return f%100<12?Institutions-(int)((f>>8)%3):f%100<24?-1-(int)((f>>10)%Companies):freeholder;
        }
        // The title holder, ignoring an owner-occupier's household record.
        internal int Landlord(long flat)=>titles.TryGetValue(flat,out var t)?t.owner:Default(flat);
        internal int Owner(long flat)=>Occupant(flat,out var h)&&h.Owner?h.Lead:Landlord(flat);
        internal bool Occupant(long flat,out Household h){
            int unit=Flat.Unit(flat)+1;
            if(Market.Range(Flat.Address(flat),out int first,out int count))
                for(int i=first;i<first+count;i++){
                    h=Market.At(i);
                    if(h.Unit>0&&unit>=h.Unit&&unit<=h.Unit+h.ExtraUnits)return true;
                }
            h=default;return false;
        }
        internal int RenovatedDay(long flat)=>renovated.TryGetValue(flat,out int day)?day:
            buildings.TryGetValue(Flat.Address(flat),out var b)&&b.built!=0?b.built:0;
        internal IReadOnlyList<long> Holdings(int person)=>holdings.TryGetValue(person,out var list)?list:Array.Empty<long>();

        internal void SetTitle(long flat,Title t){
            Unlink(flat);
            titles[flat]=t;
            if(t.owner<=0)return;
            if(!holdings.TryGetValue(t.owner,out var list))holdings[t.owner]=list=new List<long>(2);
            list.Add(flat);
        }
        void Unlink(long flat){
            if(!titles.TryGetValue(flat,out var old))return;
            titles.Remove(flat);
            if(old.owner>0&&holdings.TryGetValue(old.owner,out var list)){
                list.Remove(flat);
                if(list.Count==0)holdings.Remove(old.owner);
            }
        }
        void Record(long flat,int day,int price,int seller,int buyer,DeedKind kind){
            deeds.Add(new Deed{flat=flat,day=day,price=price,seller=seller,buyer=buyer,kind=kind,
                prior=lastDeed.TryGetValue(flat,out int prior)?prior:-1});
            lastDeed[flat]=deeds.Count-1;
        }
        internal int LastDeed(long flat)=>lastDeed.TryGetValue(flat,out int i)?i:-1;

        // One entry point for every change of owner. The buyer's down payment
        // already left their account. The return value is the seller's share.
        internal int Transfer(long flat,int units,int seller,int buyer,int price,Household loan,
            int oldDebt,int oldLoan,int fees,int day,DeedKind kind,bool occupied,bool cleared=false)
        {
            if(loan.Debt>0)Lend(loan.Loan,loan.Debt);
            if(oldDebt>0&&!cleared)Discharge(oldLoan,oldDebt);
            Fees(flat,price,fees);
            int net=price-fees-oldDebt;
            if(seller<0){
                ref var org=ref Org(seller);
                if(IsBank(seller)){ref var b=ref banks[Lenders-seller];long basis=0;
                    for(int k=0;k<units;k++)if(titles.TryGetValue(flat+k,out var held))basis+=held.basis;
                    b.cash+=net;b.reo-=basis;b.losses+=Max(0,basis-net);
                }else org.cash+=net;
                org.proceeds+=price-fees;org.sales++;org.unitsSold+=units;
            }
            if(buyer<0){ref var org=ref Org(buyer);org.cash-=price-loan.Debt;org.spent+=price;org.purchases+=units;}
            for(int k=0;k<units;k++){
                if(occupied)Unlink(flat+k);
                else SetTitle(flat+k,new Title{owner=buyer,debt=Part(loan.Debt,units,k),loan=loan.Loan,
                    payment=Part(loan.Mortgage,units,k),basis=price/units,since=day});
                Record(flat+k,day,price/units,seller,buyer,kind);
            }
            return net;
        }
        static int Part(int sum,int count,int k)=>sum/count+(k<sum%count?1:0);
        // The seller's three percent is one point of transfer tax and two for
        // the agents. Cash reaches the city only for homes inside its limits.
        void Fees(long flat,int price,int fees){
            if(fees<=0)return;
            int tax=Min(fees,(int)((long)price*TransferTax/100));
            Tax(flat,tax,2);
            Org(Agents).cash+=fees-tax;Org(Agents).proceeds+=fees-tax;
        }

        // ---- Census events ---------------------------------------------
        internal void Configure(ref HousingJob job,int day){
            job.Day=day;job.FixedRate=FixedRate;job.EvictAfter=EvictAfter;job.RentCap=Policy.rentCap;
            job.Promised=promised;
        }

        // Runs after both ledgers are published, on refreshes as well as days.
        MarketReport? settledReport;
        internal void PublishDaily(int day,bool advance){
            if(advance)PayTreasury();
            if(settledReport.HasValue)sim.Retotal(settledReport.Value,day);
            settledReport=null;Print(day);
            if(!advance||day%7==0)Look(day);
        }
        internal void Daily(int day,bool advance,bool background=false){
            foreach(var pair in sim.TakeHeirs()){heirs[pair.x]=(pair.y,pair.z);if(holdings.ContainsKey(pair.x))passed.Add(pair.x);}
            bool opening=Market.Unfounded(State.HousingFounded);
            // A saved region opens its center before the suburbs are attached.
            // Payments to suburban owners and the audit wait for both halves.
            bool whole=(State.HousingFounded&~Market.Sides)==0;
            long before=Proof&&!opening&&whole?Worth()-external:0;
            if(whole)Post();
            foreach(var h in closed.AsArray())Close(-1L-h.Home,h,day);
            Market.ForClosed((key,h)=>Close(key,h,day));
            foreach(int i in arrived.AsArray())if((State.HousingFounded&1)!=0)Arrive(i,day);
            if((State.HousingFounded&2)!=0)Market.ForArrived(i=>Arrive(i,day));
            closed.Clear();arrived.Clear();
            if(opening){Found(day);if(whole)sim.RecordNeighborhoods(day);}
            if(advance){
                foreach(int id in passed)Bequeath(id,day);
                sim.ApplyAnswers(day);
                if(day%30==0)SettleMonth(day);
                Works(day);
                Projects(day);
                Commission(day);
                Hunt(day);
                if(day%7==0)Presell(day);
                if(!background)PayTreasury();
            }
            // A lot that was cleared takes its unanswered plans with it.
            else if(whole)projects.RemoveAll(p=>p.stage==SiteStage.None&&p.plan!=PlanState.Settled&&Market.Units(p.address)==0&&!Market.Building(p.address,out _));
            Keep();
            sim.PostDisplaced(day);
            if(whole)Post();passed.Clear();
            if(Proof&&!opening&&whole)Prove(before,"Day "+day);
            if(background){
                if(dirty)settledReport=Market.RecountCore();
                dirty=false;
                return;
            }
            Print(day);
            if(dirty){Market.Retotal(day);dirty=false;}
            if(!advance||day%7==0)Look(day);
        }
        // What the street shows. Worn homes look soiled, and buildings with
        // many flats under repair stand behind a scaffold.
        // ponytail: eight flats stand for a whole building.
        void Look(int day){
            var wear=HarborView.HomeWear;Array.Clear(wear,0,wear.Length);HarborView.HomeWorks.Clear();
            var busy=new Dictionary<long,int>();
            foreach(var w in works){busy.TryGetValue(Flat.Address(w.flat),out int n);busy[Flat.Address(w.flat)]=n+1;}
            foreach(long address in Market.Addresses(0)){
                if(address>=0||-1-address>=wear.Length)continue;
                int lot=(int)(-1-address),units=Min(Market.Units(address),Flat.Room),some=Min(units,8),sum=0;
                if(units==0)continue;
                for(int u=0;u<some;u++){long flat=Flat.Key(address,u);sum+=Flat.Condition(flat,RenovatedDay(flat),day);}
                wear[lot]=(byte)Clamp((100-sum/some)*5/2,1,200);
                if(busy.TryGetValue(address,out int count)&&count*3>=units)HarborView.HomeWorks.Add(lot);
            }
        }
        readonly List<int> passed=new();

        // ---- Reconciliation --------------------------------------------
        // Money that enters or leaves the housing books for a known reason:
        // wages spent on rent, interest to savers, cash brought by newcomers.
        long external;
        internal static bool Proof;
        internal long Worth(){
            long sum=owed+State.HousingRevenue-State.HousingSpending;
            for(int i=0;i<Market.Households;i++){var h=Market.At(i);sum+=(long)h.Savings+h.Deposit+h.Escrow-h.Arrears;}
            foreach(var o in orgs)sum+=o.cash;
            foreach(var b in banks)sum+=b.cash-b.funding;
            foreach(var c in credits)sum+=c.amount;
            return sum;
        }
        internal long Open()=>Proof&&!Market.Unfounded(State.HousingFounded)?Worth()-external:0;
        internal void Prove(long before,string step){
            if(!Proof||Market.Unfounded(State.HousingFounded))return;
            long gap=Worth()-external-before;
            string issue=gap!=0?"money changed by "+gap:Audit();
            if(issue!=null)throw new InvalidOperationException("Housing audit failed. "+step+": "+issue);
        }
        // Every loan has one lender and every flat has one owner.
        internal string Audit(){
            var loans=new long[Banks];var reo=new long[Banks];
            for(int i=0;i<Market.Households;i++){
                var h=Market.At(i);
                if(h.Debt>0){if(!h.Owner)return "a tenant has a mortgage";loans[BankOf(h.Loan)]+=h.Debt;}
                if(h.Savings<0||h.Debt<0||h.Deposit<0||h.Escrow<0||h.Arrears<0)return "a negative balance";
                if(h.Unit==0)continue;
                long flat=Flat.Key(Market.AddressOf(i),h.Unit-1);
                for(int k=0;h.Owner&&k<=h.ExtraUnits;k++)if(titles.ContainsKey(flat+k))return "an occupied home has a second title";
            }
            foreach(var p in titles){
                var t=p.Value;
                if(t.debt>0)loans[BankOf(t.loan)]+=t.debt;
                if(IsBank(t.owner))reo[Lenders-t.owner]+=t.basis;
                if(t.owner>0&&!holdings[t.owner].Contains(p.Key))return "a missing holding";
            }
            foreach(var p in projects)if(p.debt>0)loans[BankOf(p.loan)]+=p.debt;
            for(int b=0;b<Banks;b++){
                if(loans[b]!=banks[b].loans)return $"bank {b} lists {banks[b].loans} of loans, borrowers owe {loans[b]}";
                if(reo[b]>banks[b].reo)return $"bank {b} lists {banks[b].reo} of homes, titles say {reo[b]}";
            }
            return null;
        }

        void Close(long address,Household h,int day){
            if(h.Unit==0||(State.HousingFounded&(address<0?1:2))==0)return;
            State.HousingClosedAccounts++;
            long flat=Flat.Key(address,h.Unit-1);
            int units=1+h.ExtraUnits;
            if(!h.Owner){
                // The household leaves. Its landlord may keep unpaid rent.
                int kept=Min(h.Deposit,h.Arrears);
                if(kept>0){Credit(Landlord(flat),kept);external+=kept;}
                // Nobody here died, and the building stands. They gave up on the rent.
                // Newcomers who leave before a full month were never priced out.
                bool gone(int id)=>id==0||!heirs.ContainsKey(id)&&!Market.HasResident(id);
                if(HousingMarket.Strained(h)&&!h.Homeless&&h.Trend.months>1&&Market.Units(address)>0&&gone(h.Lead)&&gone(h.Second))
                    sim.Displaced(Market.MarketZone(address),left:1);
                return;
            }
            if(Market.Units(address)==0){
                // The building is gone. The lender writes off what is left.
                WriteOff(h.Loan,h.Debt);return;
            }
            var (first,second)=Heir(h.Lead);
            for(int k=0;k<units;k++){
                int heir=second!=0&&k%2==1?second:first;
                SetTitle(flat+k,new Title{owner=heir==0?Estate:heir,debt=Part(h.Debt,units,k),loan=h.Loan,
                    payment=Part(h.Mortgage,units,k),basis=h.Price/units,since=day});
                Record(flat+k,day,h.Price/units,h.Lead,heir==0?Estate:heir,heir==0?DeedKind.Estate:DeedKind.Inheritance);
                if(heir!=0)State.HousingInherited++;
            }
        }
        // Follow the chain in case an heir died before the estate was settled.
        (int,int) Heir(int id){
            for(int hop=0;hop<4&&heirs.TryGetValue(id,out var next);hop++){
                bool a=Market.HasResident(next.first),b=next.second!=0&&Market.HasResident(next.second);
                if(a||b)return a?(next.first,b?next.second:0):(next.second,0);
                id=next.first;
            }
            return (0,0);
        }

        void Arrive(int i,int day){
            var h=Market.At(i);
            if(h.Unit==0)return;
            long address=Market.AddressOf(i),flat=Flat.Key(address,h.Unit-1);
            if(h.Owner){
                int seller=Landlord(flat);
                titles.TryGetValue(flat,out var old);
                int price=h.Price,fees=price-(int)((long)price*97/100);
                // Newcomers bring a down payment from their previous city. They
                // can only buy from an owner who is selling, and with a loan
                // that a bank can fund today.
                bool selling=seller<0&&seller!=Authority&&!promised.Contains(flat)&&price-fees>=old.debt;
                for(int k=1;k<=h.ExtraUnits;k++)selling&=Landlord(flat+k)==seller&&!titles.ContainsKey(flat+k);
                if(selling&&CanLend(h.Debt)){
                    Transfer(flat,1+h.ExtraUnits,seller,h.Lead,price,h,old.debt,old.loan,fees,day,DeedKind.Arrival,true);
                    external+=price-h.Debt;
                }
                else{
                    h.Tenure=0;h.Debt=h.Mortgage=h.Loan=h.Principal=h.Interest=h.Fees=0;
                    h.AgreedRent=h.Deposit=h.Housing=h.Rent;h.MonthsLeft=12;external+=h.Deposit;
                }
            }
            Renovated(ref h,flat,RenovatedDay(flat),day);
            Touch(i,h);
        }

        // Opening balances for a new city or a save from before this book.
        // Nothing is bought or sold. Affluent owners already hold some lets.
        void Found(int day){
            var rich=new List<(uint order,int id)>();
            int start=(State.HousingFounded&1)==0?0:Market.CoreHouseholds;
            var loans=new long[Banks];
            for(int i=start;i<Market.Households;i++){
                var h=Market.At(i);
                if(h.Debt>0){
                    if(Loan.Bank(h.Loan)<0)h.Loan=Loan.Pack((int)((uint)h.Id*2654435761u>>16)%Banks,Loan.Legacy,30,false);
                    loans[Loan.Bank(h.Loan)]+=h.Debt;
                    Market.Set(i,h);
                }
                if(h.Owner&&h.Members>1&&h.Savings>8000&&h.Balance>300&&h.Arrears==0)rich.Add((Geo.Hash((uint)h.Lead^77u),h.Lead));
            }
            rich.Sort();
            int next=0,left=0;
            var counts=new int[OrgCount];
            foreach(long address in Market.Addresses(State.HousingFounded)){
                Occupancy(address,out int units);
                for(int u=0;u<units;u++){
                    if(occupants[u]>=0&&Market.At(occupants[u]).Owner)continue;
                    long flat=Flat.Key(address,u);
                    int owner=Landlord(flat);
                    if(owner<=-1&&owner>=-Companies&&rich.Count>0&&(Flat.Hash(flat)>>9)%100<38&&!promised.Contains(flat)){
                        // Holdings range from one flat to a dozen.
                        if(left==0){next=(next+1)%rich.Count;left=1+(int)(rich[next].order%5)*(int)(rich[next].order%3);}
                        left--;
                        SetTitle(flat,new Title{owner=rich[next].id,since=day});
                    }else if(owner<0)counts[-1-owner]++;
                }
            }
            for(int i=0;i<OrgCount;i++)orgs[i].cash+=counts[i]*2500L;
            if(State.HousingFounded==0)for(int id=Institutions;id>Builders-BuilderCount;id--)
                if(!IsBank(id))Org(id).cash+=id>Lenders?20000000:3000000;
            OpenBanks(loans);
            State.HousingFounded|=Market.Sides;
        }

        // Slot table for the building being read. Reused, never allocated daily.
        readonly int[] occupants=new int[Flat.Room];
        PropertyQuote Occupancy(long address,out int units){
            var q=Market.QuoteAt(address);
            units=Min(q.Units,Flat.Room);
            Array.Fill(occupants,-1,0,units);
            // Extend the scratch roster only when a crowded building needs
            // extra flats. Read each household once, including joined leases.
            if(Market.Range(address,out int first,out int count))for(int i=first;i<first+count;i++){
                var h=Market.At(i);
                int end=Min(Flat.Room,h.Unit+h.ExtraUnits);
                if(end>units){Array.Fill(occupants,-1,units,end-units);units=end;}
                for(int u=h.Unit-1;u>=0&&u<end;u++)occupants[u]=i;
            }
            return q;
        }

        // ---- Persistence -----------------------------------------------
        const int Version=1;
        static T[] Sorted<T>(ICollection<T> keys){var list=new T[keys.Count];keys.CopyTo(list,0);Array.Sort(list);return list;}
        internal void Capture(CityState state){
            using var output=new MemoryStream();
            using(var zip=new DeflateStream(output,CompressionLevel.Fastest,true))
            using(var w=new BinaryWriter(new BufferedStream(zip,65536))){
                w.Write(Version);
                w.Write(titles.Count);
                // Sorted, so equal books give equal saves.
                foreach(long flat in Sorted(titles.Keys)){
                    var t=titles[flat];
                    w.Write(flat);w.Write(t.owner);w.Write(t.debt);w.Write(t.loan);w.Write(t.payment);w.Write(t.basis);w.Write(t.since);
                }
                w.Write(renovated.Count);foreach(long flat in Sorted(renovated.Keys)){w.Write(flat);w.Write(renovated[flat]);}
                w.Write(buildings.Count);foreach(long site in Sorted(buildings.Keys)){w.Write(site);w.Write(buildings[site].owner);w.Write(buildings[site].built);}
                w.Write(heirs.Count);foreach(int id in Sorted(heirs.Keys)){w.Write(id);w.Write(heirs[id].first);w.Write(heirs[id].second);}
                w.Write(deeds.Count);
                foreach(var d in deeds){w.Write(d.flat);w.Write(d.day);w.Write(d.price);w.Write(d.seller);w.Write(d.buyer);w.Write((byte)d.kind);}
            }
            state.HousingTitles=Convert.ToBase64String(output.GetBuffer(),0,(int)output.Length);
            state.HousingDue=owed;
            state.HousingCredits=new long[credits.Count*2];
            for(int i=0;i<credits.Count;i++){
                state.HousingCredits[2*i]=credits[i].owner;
                state.HousingCredits[2*i+1]=credits[i].amount;
            }
            state.HousingOrgs=(HousingOrg[])orgs.Clone();
            state.HousingBanks=(HousingBank[])banks.Clone();
            state.HousingProjects=projects.ToArray();
            state.HousingPresales=presales.ToArray();
            state.HousingWorks=works.ToArray();
            CitySim.PackNeighborhoods(state);
        }
        void Load(){
            CitySim.UnpackNeighborhoods(State);
            owed=State.HousingDue;State.HousingDue=0;
            if(State.HousingCredits is long[] pending){
                if((pending.Length&1)!=0)throw new InvalidDataException("Incomplete owner credit");
                for(int i=0;i<pending.Length;i+=2){
                    if(pending[i]<0||pending[i]>int.MaxValue)throw new InvalidDataException("Invalid owner credit");
                    credits.Add(((int)pending[i],pending[i+1]));
                }
                State.HousingCredits=null;
            }
            if(State.HousingOrgs?.Length==OrgCount)orgs=(HousingOrg[])State.HousingOrgs.Clone();
            else for(int i=0;i<Min(Companies,State.ParisLandlords?.Length??0);i++){
                var old=State.ParisLandlords[i];
                orgs[i]=new HousingOrg{cash=old.proceeds,proceeds=old.proceeds,sales=old.sales,unitsSold=old.unitsSold};
            }
            if(State.HousingBanks?.Length==Banks)banks=(HousingBank[])State.HousingBanks.Clone();
            if(State.HousingProjects!=null)projects.AddRange(State.HousingProjects);
            if(State.HousingPresales!=null)presales.AddRange(State.HousingPresales);
            if(State.HousingWorks!=null)works.AddRange(State.HousingWorks);
            foreach(var w in works){if(w.closed)Shut(w.flat);if(w.stay!=0)Shut(w.stay);}
            State.HousingOrgs=null;State.HousingBanks=null;State.HousingProjects=null;State.HousingPresales=null;State.HousingWorks=null;
            LoadPolicy();
            if(!string.IsNullOrEmpty(State.HousingTitles)){
                using var zip=new DeflateStream(new MemoryStream(Convert.FromBase64String(State.HousingTitles)),CompressionMode.Decompress);
                using var r=new BinaryReader(new BufferedStream(zip,65536));
                if(r.ReadInt32()!=Version)throw new InvalidDataException("Unknown housing titles");
                int Count(){int n=r.ReadInt32();if(n<0||n>100000000)throw new InvalidDataException("Invalid housing titles");return n;}
                for(int n=Count();n>0;n--)SetTitle(r.ReadInt64(),new Title{owner=r.ReadInt32(),debt=r.ReadInt32(),loan=r.ReadInt32(),
                    payment=r.ReadInt32(),basis=r.ReadInt32(),since=r.ReadInt32()});
                for(int n=Count();n>0;n--)renovated[r.ReadInt64()]=r.ReadInt32();
                for(int n=Count();n>0;n--)buildings[r.ReadInt64()]=(r.ReadInt32(),r.ReadInt32());
                for(int n=Count();n>0;n--)heirs[r.ReadInt32()]=(r.ReadInt32(),r.ReadInt32());
                for(int n=Count();n>0;n--)Record(r.ReadInt64(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),(DeedKind)r.ReadByte());
            }
            State.HousingTitles=null;
        }
    }
}
