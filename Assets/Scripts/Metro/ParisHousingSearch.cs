using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    internal partial class HousingMarket
    {
        internal struct MemberTrip { internal int id,trip; internal long work; }

        // Different itineraries can use the same stretch of track. Hold seats
        // on every segment until this household accepts or rejects the home.
        internal sealed class MoveRound {
            // Flats and households that are committed today, by flat.
            internal readonly HashSet<long> used;
            // Beds promised at each address before anyone has moved.
            internal readonly Dictionary<long,int> beds;
            internal int[] interest;
            internal int settlementDay;
            // Homes let this week: which move, the asking rent and the most the tenant gives.
            internal readonly Dictionary<long,(int choice,int asking,int most)> leases;
            // The let home that the last search would have picked, and its offer.
            internal long wanted;internal int bid;
            internal readonly HashSet<int> trips=new();
            internal readonly Dictionary<(int,int),int> seats=new();
            internal MoveRound(){used=new();beds=new();leases=new();}
            // A search made ahead of its turn. It reads today's promises and
            // keeps the homes it compared. Promises only grow, so its result
            // holds for as long as all of those are still free.
            internal readonly List<(Listing home,int size,int units)> seen;
            internal readonly List<(int zone,int means)> viewed;
            internal MoveRound(MoveRound today){
                used=today.used;beds=today.beds;leases=today.leases;settlementDay=today.settlementDay;seen=new();viewed=new();
            }
            // Only the promises belong to the whole week. Each speculative
            // search owns its lists until the batch has been committed.
            internal void ResetSearch(){
                seen.Clear();viewed.Clear();trips.Clear();seats.Clear();
                wanted=0;bid=0;
            }
        }
        struct EarlySearch{internal bool ok;internal MoveChoice offer;internal MoveRound view;}
        bool Vacant(MoveRound round,Listing v,int size,int units)=>BedsLeft(round,v)>=size&&Open(round,v,units);
        bool StillTrue(MoveRound view,MoveRound round,HashSet<long> changed){
            if(changed.Count>0)foreach(var (home,size,units) in view.seen)
                if(changed.Contains(home.key)&&!Vacant(round,home,size,units))return false;
            return true;
        }
        // Every vacant flat has its own key, landlord and price.
        readonly Dictionary<long,Listing> forRent=new();
        internal struct Listing {
            internal long key;
            internal int unit,run,beds,width,price,rent,quality,owner;
            // A home under contract has an agreed price and an appraisal.
            internal int agreed,appraisal;
            internal long Key=>Flat.Key(key,unit);
            internal int Price(int units)=>agreed>0?agreed:Flat.Worth(price*units,quality);
            internal int Rent(int units,int net)=>owner==HousingBook.Authority?
                HousingBook.SocialRent(Flat.Worth(rent*units,quality),net):Flat.Worth(rent*units,quality);
        }
        protected sealed class DistrictHomes {
            internal int largest;
            // The lowest asking price of a single flat.
            internal int cheapest,minimumRent;
            internal readonly List<Listing> homes=new();
        }
        // A census revision has a single set of serviced, vacant dwellings.
        // All homes in one bucket have the same rail and road reachability.
        int listingVersion=-1;
        protected readonly List<DistrictHomes> innerHomes=new(),outerHomes=new();
        // A city can rebuild tens of thousands of rental offers every day.
        // Reuse only the backing storage. Bucket order and every offer still
        // come from the current census, including the updated free beds.
        readonly List<DistrictHomes> rentalBuckets=new();
        readonly Dictionary<(int,int),DistrictHomes> rentalIndex=new();
        DistrictHomes NextRentalBucket(){
            int index=innerHomes.Count+outerHomes.Count;
            if(index==rentalBuckets.Count)rentalBuckets.Add(new DistrictHomes());
            var bucket=rentalBuckets[index];
            bucket.largest=0;bucket.cheapest=bucket.minimumRent=int.MaxValue;bucket.homes.Clear();
            return bucket;
        }
        readonly int[] owners=new int[Flat.Room];
        // One share of the city's homes. The shares are surveyed side by side
        // and joined in address order, as if one pass had read them all.
        sealed class HomeShare {
            internal readonly bool[] taken=new bool[Flat.Room];
            internal readonly int[] vacancies=new int[HousingBook.OrgCount],leased=new int[HousingBook.OrgCount];
            internal int[] supply=Array.Empty<int>(),stock;
            internal readonly List<(int zone,int group,int beds,Listing home)> homes=new();
            internal void Clear(int zones){
                homes.Clear();
                Array.Clear(vacancies,0,vacancies.Length);Array.Clear(leased,0,leased.Length);
                if(supply.Length!=zones){supply=new int[zones];stock=new int[zones];}
                else{Array.Clear(supply,0,zones);Array.Clear(stock,0,zones);}
            }
        }
        readonly List<HomeShare> surveys=new();
        readonly List<(long key,int group)> homeKeys=new();
        void SurveyHomes(HomeShare s,int from,int to){
            s.Clear(Zones);
            var taken=s.taken;
            for(int i=from;i<to;i++){
                var (key,group)=homeKeys[i];
                if(!Serviced(key,out int free,out int width))continue;
                var q=QuoteAt(key);
                int units=Min(q.Units,Flat.Room);
                Array.Clear(taken,0,units);
                void Occupy(in Household h){
                    for(int u=Max(0,h.Unit-1);u<Min(units,h.Unit+h.ExtraUnits);u++)taken[u]=true;
                    if(h.Tenure!=0||h.Unit==0)return;
                    int landlord=Book.Landlord(Flat.Key(key,h.Unit-1));
                    if(landlord<0)s.leased[-1-landlord]+=1+h.ExtraUnits;
                }
                if(key<0&&!Plain)foreach(ref readonly var h in sim.Ledger.Slice(q.Start,q.Households))Occupy(h);
                else for(int k=q.Start;k<q.Start+q.Households;k++)Occupy(At(k));
                int zone=MarketZone(key);
                s.stock[zone]+=q.Units;
                // A large family can lease adjacent vacant units together.
                // Never count the spare beds on an occupied lease.
                int available=Max(0,q.Units-q.Households-q.ExtraUnits);
                s.supply[zone]+=Min(available,Max(0,free));
                int beds=Min(free,width*available);
                bool open=beds>0&&q.Rent>0&&q.Price>0;
                int run=0,next=0;
                for(int u=units-1;u>=0;u--){
                    if(taken[u]){run=0;continue;}
                    long flat=Flat.Key(key,u);
                    if(Book.Closed(flat)){run=0;continue;}
                    int owner=Book.Landlord(flat);
                    if(owner<0)s.vacancies[-1-owner]++;
                    // Neighbouring flats combine only under the same owner.
                    run=owner==next?run+1:1;next=owner;
                    if(open)s.homes.Add((zone,group,beds,new Listing{key=key,unit=u,run=run,owner=owner,beds=Min(beds,width*run),
                        width=width,rent=q.Rent,price=q.Price,quality=Flat.Quality(flat,Book.RenovatedDay(flat),Today)}));
                }
            }
        }
        protected void ListHomes(){
            if(listingVersion==Edition)return;
            innerHomes.Clear();outerHomes.Clear();forRent.Clear();
            Array.Clear(vacancies,0,vacancies.Length);Array.Clear(leased,0,leased.Length);
            if(supply==null||supply.Length!=Zones){supply=new int[Zones];stock=new int[supply.Length];}
            else{Array.Clear(supply,0,supply.Length);Array.Clear(stock,0,stock.Length);}
            var districts=rentalIndex;
            districts.Clear();homeKeys.Clear();
            for(int i=0;i<sim.BuildingCount;i++){
                int lot=sim.BuildingId(i);
                if(sim.Tiles[lot].kind==Kind.Homes)homeKeys.Add((-1L-lot,sim.Tiles[lot].group));
            }
            ListOutside((key,group)=>homeKeys.Add((key,group)));
            int shares=Clamp(homeKeys.Count/64,1,32);
            while(surveys.Count<shares)surveys.Add(new HomeShare());
            System.Threading.Tasks.Parallel.For(0,shares,i=>SurveyHomes(surveys[i],
                (int)((long)homeKeys.Count*i/shares),(int)((long)homeKeys.Count*(i+1)/shares)));
            for(int n=0;n<shares;n++){
                var s=surveys[n];
                for(int i=0;i<vacancies.Length;i++){vacancies[i]+=s.vacancies[i];leased[i]+=s.leased[i];}
                for(int i=0;i<supply.Length;i++){supply[i]+=s.supply[i];stock[i]+=s.stock[i];}
                foreach(var (zone,group,beds,home) in s.homes){
                    // Road groups are scoped to their market zone.
                    var bucket=(zone,home.key<0?group:int.MinValue);
                    if(!districts.TryGetValue(bucket,out var area)){
                        districts.Add(bucket,area=NextRentalBucket());
                        (home.key<0?innerHomes:outerHomes).Add(area);
                    }
                    area.largest=Max(area.largest,beds);
                    forRent[home.Key]=home;
                    area.homes.Add(home);area.cheapest=Min(area.cheapest,home.Price(1));
                    // A single unit at the lowest social rent is a lower
                    // bound for every household, including larger families.
                    area.minimumRent=Min(area.minimumRent,home.Rent(1,0));
                }
            }
            listingVersion=Edition;
        }
        static int BedsLeft(MoveRound round,Listing v)=>
            v.beds-(v.agreed==0&&round!=null&&round.beds.TryGetValue(v.key,out int held)?held:0);
        // Flats of one run that nobody else is buying or renting today.
        bool Open(MoveRound round,Listing v,int units){
            if(v.run<units)return false;
            for(int k=0;k<units;k++){
                long flat=v.Key+k;
                if(round!=null?round.used.Contains(flat):BusyFlat(flat))return false;
            }
            return true;
        }

        // Rent above 30% of income, or a bill already missed.
        internal static bool Strained(in Household h)=>!h.Owner&&!h.Homeless&&(h.Insecure||h.Arrears>0||h.Burden>30);

        bool CanHost(int partner,long from,MoveRound round,out long target,out Household host){
            host=default;target=Residence(partner);
            if(target==0||!Serviced(target,out int capacity,out int width))return false;
            if(round!=null&&round.beds.TryGetValue(target,out int held))capacity-=held;
            return (target==from||capacity>0)&&Person(partner,out _,out host)&&
                host.Members<width&&!host.Homeless&&host.Unit!=0&&
                (round==null||!round.used.Contains(Flat.Key(target,host.Unit-1)));
        }

        protected bool FindHome(int id,bool together,bool central,bool whole,bool buy,MoveRound round,
            out MoveChoice result,out string reason,bool voluntary,List<DistrictHomes> resale=null,int salePrice=0,bool manual=false){
            result=default;reason="This resident is unavailable.";
            if(round!=null)round.wanted=0;
            if(!Person(id,out var c,out var h))return false;
            if(c.Age<18){reason="Residents can move independently at 18.";return false;}
            long from=Residence(id);
            if(from==0||round!=null&&h.Unit>0&&round.used.Contains(Flat.Key(from,h.Unit-1)))return false;
            int partner=together?Apart(id):0;
            if(together&&partner==0){reason="No partner living elsewhere.";return false;}
            long target=0;
            Household host=default;
            bool hosted=together&&CanHost(partner,from,round,out target,out host);
            // Most couples who live apart have no spare bed on either side.
            // The weekly market needs no reason, so stop before the budget.
            if(together&&!hosted&&round!=null&&!Plain)return false;
            int size=whole?h.Members:1;
            // Most offers are rejected. Only a successful whole-household
            // move needs to retain the itinerary after the search.
            Span<MemberTrip> party=size<=16?stackalloc MemberTrip[size]:new MemberTrip[size];
            // The building comes down, so any home the family can pay will do.
            bool leaving=whole&&!h.Homeless&&Book.Leaving(from);
            int adults=0,earners=0,tax=0,workers=0;
            var budget=new Household{Members=size};
            var job=new HousingJob{Rates=sim.State.Rates,Pass=sim.State.TransitPass};
            for(int k=0;k<h.Members;k++){
                int member=Member(from,h.FirstSlot+k);
                if(member<=0||!Person(member,out var person,out _))return false;
                if(person.Age>=18)adults++;
                if(!whole&&member!=id)continue;
                if(person.ClinicAddress>0){reason="Wait for everyone moving to leave the clinic.";return false;}
                if(!manual&&round!=null&&MovedLately(member))return false;
                // DailyLife processes resignations after the weekly market.
                // Defer the move until the household has its revised income.
                if(from<0&&round!=null&&round.settlementDay>0&&person.PlansResignation(round.settlementDay)){
                    reason="A worker is leaving their job.";return false;
                }
                long work=Workplace(member);
                if(work!=0)workers++;
                party[whole?k:0]=new MemberTrip{id=member,work=work,trip=-1};
                job.AddMember(person,ref budget,ref earners,ref tax);
            }
            if(!whole&&h.Members>1&&adults<2){reason="Children need an adult at home.";return false;}
            HousingJob.FinishBudget(ref budget,earners,tax);
            budget.Transport=Max(budget.Transport,sim.State.TransitPass?0:185*workers);
            bool sells=h.Owner&&size==h.Members;
            int share=whole?h.Cash:h.Savings/h.Members,arrears=whole?h.Arrears:h.Arrears/h.Members;
            if(salePrice>0){if(!sells)return false;h.Price=salePrice;}
            int proceeds=sells?(int)((long)h.Price*97/100)-h.Debt:0;
            int fee=h.Homeless?0:160+45*size;
            // Whoever leaves a rented home empty gets its lease deposit back.
            if(size==h.Members&&!h.Owner)share=(int)Min(int.MaxValue,(long)share+h.Deposit);
            long available=(long)share+proceeds-fee;
            if(available<0||available>int.MaxValue){reason="Savings and sale proceeds do not cover the move.";return false;}
            var choice=new MoveChoice{id=id,partner=partner,from=from,work=Workplace(id),share=share,arrears=arrears,
                fee=fee,sale=proceeds,revision=Edition,oldPrice=sells?h.Price:0,oldDebt=sells?h.Debt:0,oldLoan=h.Loan,
                fromUnit=h.Unit,motive=!whole?MoveMotive.LeavingHome:leaving?MoveMotive.Displaced:Motive(h,c,adults),
                paid=whole?Min(arrears,(int)available):0};
            budget.Credit=h.Credit;budget.Lead=whole?h.Lead:id;budget.Id=whole?h.Id:id;
            budget.FirstHome=!h.Owner;
            budget.Savings=(int)available-choice.paid;
            budget.Arrears=arrears-choice.paid;
            if(buy&&budget.Arrears>0){reason="Clear overdue bills before buying.";return false;}
            if(together){
                reason="No free bed or return commute at the partner’s home.";
                if(!hosted||(long)host.Savings+available>int.MaxValue||(long)host.Arrears+arrears>int.MaxValue)return false;
                int n=target==from?BookedTrip(id):-1;
                choice.trip=n>=0?n:Itinerary(target,choice.work,round);
                if(choice.trip==-2)return false;
                if(target!=from&&round!=null)HoldSeats(round,choice.trip,true);
                choice.motive=MoveMotive.Partner;
                choice.to=target;choice.toUnit=host.Unit;
                if(whole)choice.family=party.ToArray();
                result=choice;reason=null;return true;
            }
            ListHomes();
            var groups=resale??(central?innerHomes:outerHomes);
            var holds=round??new MoveRound();
            // Automatic searches alternate both markets. A player's choice
            // restricts the shortlist to the requested side of the boundary.
            uint seed=Geo.Hash((uint)id);
            int start=(int)(seed%(uint)Max(1,groups.Count));
            int visits=voluntary?2*Max(innerHomes.Count,outerHomes.Count):groups.Count;
            bool fits=false,reachable=false;
            int most=buy&&resale==null?Book.MaxPrice(budget,int.MaxValue):0;
            int affordable=budget.NetIncome-budget.Essentials-budget.Transport;
            // Aid only pays the part above 30% of income, capped at $450.
            if(sim.State.HousingAid&&budget.NetIncome<5000&&affordable>=budget.NetIncome*3/10)affordable+=450;
            // A tenant already short of money still gains from a cheaper lease,
            // so the landlord looks at the rent alone, as at a renewal.
            bool relief=voluntary&&whole&&!buy&&(leaving||Strained(h));
            if(relief)affordable=Max(affordable,budget.NetIncome*45/100+(sim.State.HousingAid&&budget.NetIncome<5000?450:0));
            // Even with help, a routine renter must save a tenth or pay at
            // most a fifth of income for a better place. Skip entire areas
            // before routing the family when neither outcome is possible.
            if(voluntary&&!buy&&!leaving&&!h.Homeless)
                affordable=Min(affordable,Max(h.Housing*9/10,budget.NetIncome/5));
            int best=int.MaxValue,lost=int.MaxValue,compared=0,neighbourhoods=0;
            // What the family has around its home today.
            int around=voluntary?PlaceValue(Setting(from,out _,out _)):0;
            Span<int> trips=size<=16?stackalloc int[size]:new int[size];
            for(int k=0;k<visits;k++){
                DistrictHomes area;
                if(voluntary){
                    var side=(k%2==0)==central?innerHomes:outerHomes;
                    if(k/2>=side.Count)continue;
                    area=side[(int)((seed+(uint)(k/2))%(uint)side.Count)];
                }else area=groups[(start+k)%groups.Count];
                if(area.largest<size)continue;
                fits=true;
                // Nothing here is within reach. Only a player reads the reason.
                if(resale==null&&round!=null&&!Plain&&
                    (buy?area.cheapest*9L/10>most:area.minimumRent>affordable))continue;
                int planned=0;
                for(;planned<size;planned++){
                    ref var p=ref party[planned];
                    p.trip=Itinerary(area.homes[0].key,p.work,holds);
                    if(p.trip==-2)break;
                    HoldSeats(holds,p.trip,true);
                }
                if(planned==size){
                    reachable=true;
                    int offset=id%area.homes.Count;
                    int seen=0;
                    // Skip through the list so a shortlist spans several buildings.
                    for(int j=0;j<Min(area.homes.Count,32)&&seen<4;j++){
                        var v=area.homes[(int)((offset+j*7919L)%area.homes.Count)];
                        int units=(size+v.width-1)/v.width;
                        if(v.key==from&&v.unit==h.Unit-1)continue;
                        bool let=!Vacant(round,v,size,units);
                        if(let&&(buy||round==null||!round.leases.ContainsKey(v.Key)||v.run<units))continue;
                        if(resale==null&&v.owner==HousingBook.Authority&&(buy||!leaving&&!HousingBook.Eligible(h,budget,v.Rent(units,int.MaxValue/2))))continue;
                        if(buy&&resale==null&&v.Price(units)*9L/10>most)continue;
                        var next=budget;
                        next.ExtraUnits=units-1;
                        next.Price=v.Price(units);next.Rent=v.Rent(units,budget.NetIncome);next.Id=whole?h.Id:id;
                        next.Trend=whole?h.Trend:default;
                        next.AssetHistory=whole?h.AssetHistory:(byte)0;next.PriorAssets=whole?h.PriorAssets:0;
                        ParisDeal purchase=default;
                        if(buy){
                            int value=next.Price;
                            if(resale==null){
                                purchase=DirectDeal(v,units,id,next);
                                if(purchase.accepted.final<=0)continue;
                                next.Price=purchase.accepted.final;
                            }else value=v.appraisal;
                            if(!Book.Finance(ref next,next.Price,value)||
                               !CitySim.ApplyTerms(ref next,HousingChoice.Purchase,default,default,false,out _))continue;
                        }else{
                            int aid=sim.State.HousingAid&&next.NetIncome<5000?Clamp(next.Rent-next.NetIncome*3/10,0,450):0;
                            if(next.NetIncome+aid<next.Essentials+next.Transport+next.Rent&&
                               (!relief||(next.Rent-aid)*100L>next.NetIncome*45L))continue;
                            // Where homes are dearer than in the rest of the city,
                            // landlords pick tenants who earn four times the rent.
                            if(!relief&&!manual&&v.owner!=HousingBook.Authority&&
                               v.rent*100L>sim.Market.AverageRent*105L&&next.Rent*4L>next.NetIncome)continue;
                            next.AgreedRent=next.Rent;next.MonthsLeft=12;
                            // One month up front, as far as savings allow. A
                            // person leaving a shared home finds a guarantor.
                            if(whole){next.Deposit=Min(next.Rent,next.Savings/2);next.Savings-=next.Deposit;}
                        }
                        next.Unit=v.unit+1;next.Renewed=Book.RenovatedDay(v.Key);
                        // Voluntary transfers must save at least ten percent
                        // in monthly housing costs or secure a first purchase.
                        int monthly=buy?next.Mortgage+next.Price/720:next.Rent;
                        // Families with money to spare also move up to a better
                        // place, for up to a fifth of their income.
                        if(voluntary&&!h.Homeless&&!leaving&&(!buy||h.Owner)&&monthly>h.Housing*9/10&&
                            (monthly*5L>next.NetIncome||PlaceValue(Setting(v.key,out _,out _))<around+Better))continue;
                        int score=HomeScore(v.key,party,whole?size-adults:0,monthly+Flat.Energy(v.Key,next.Renewed,Today)*units,next,id,out int minutes,out bool school)-
                            (resale==null?3*v.quality:0);
                        if(let){
                            if(score<lost){lost=score;round.wanted=v.Key;round.bid=Means(budget);}
                            continue;
                        }
                        if(seen++==0){
                            int means=Means(budget.NetIncome,Flat.Worth(v.rent*units,v.quality));
                            if(round?.interest!=null)round.interest[MarketZone(v.key)]+=means;
                            round?.viewed?.Add((MarketZone(v.key),means));
                        }
                        round?.seen?.Add((v,size,units));
                        compared++;
                        if(score>=best)continue;
                        best=score;
                        choice.purchase=purchase;choice.score=score;choice.commute=minutes;choice.school=school;
                        choice.to=v.key;choice.toUnit=v.unit+1;choice.landlord=v.owner;choice.rent=next.Rent;choice.settled=next;
                        for(int n=0;n<size;n++)trips[n]=party[n].trip;
                    }
                    if(seen>0)neighbourhoods++;
                }
                for(int i=0;i<planned;i++)HoldSeats(holds,party[i].trip,false);
                if(neighbourhoods>=6)break;
            }
            if(lost>=best&&round!=null)round.wanted=0;
            if(compared>0){
                for(int i=0;i<size;i++){
                    party[i].trip=trips[i];
                    if(party[i].id==id)choice.trip=trips[i];
                    if(round!=null)HoldSeats(round,trips[i],true);
                }
                if(whole)choice.family=party.ToArray();
                choice.compared=compared;result=choice;reason=null;return true;
            }
            reason=!fits?"No serviced vacancy fits everyone.":!reachable?"No vacancy has a return commute for every worker.":
                buy?"No home fits the down payment and monthly budget.":"No affordable rental fits this move.";
            return false;
        }
    }
}
