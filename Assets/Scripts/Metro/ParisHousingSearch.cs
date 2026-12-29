using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        internal struct MemberTrip { internal int id,trip; internal long work; }

        // Different itineraries can use the same stretch of track. Hold seats
        // on every segment until this household accepts or rejects the home.
        sealed class MoveRound {
            internal readonly HashSet<long> used=new();
            internal int[] interest;
            internal int settlementDay;
            internal readonly HashSet<int> trips=new();
            internal readonly Dictionary<(int,int),int> seats=new();
            internal void Hold(ParisRegion city,int trip,bool add){
                if(trip<0)return;
                if(add)trips.Add(trip);else trips.Remove(trip);
                foreach(var leg in city.bookings[trip].legs)
                    for(int j=leg.from;j<leg.to;j++){
                        var key=(leg.train,j);
                        seats.TryGetValue(key,out int count);
                        seats[key]=count+(add?1:-1);
                    }
            }
        }
        int Itinerary(long home,long work,MoveRound round=null){
            if(work==0)return -1;
            if(home<0&&work<0)return sim.Tiles[(int)(-1-home)].group==sim.Tiles[(int)(-1-work)].group?-1:-2;
            int a=HubFor(home),b=HubFor(work);
            if(a<0||b<0)return -2;
            if(a==b&&home>0&&work>0)return -1;
            if(!connections.TryGetValue((a,b),out var candidates))return -2;
            foreach(int trip in candidates){
                if(reservedTrips.Contains(trip)||round!=null&&round.trips.Contains(trip))continue;
                bool available=true;
                foreach(var leg in bookings[trip].legs){
                    var train=trains[leg.train];
                    for(int j=leg.from;j<leg.to;j++){
                        int held=0;
                        round?.seats.TryGetValue((leg.train,j),out held);
                        if(train.calls[j].load+held>=train.Capacity){available=false;break;}
                    }
                    if(!available)break;
                }
                if(available)return trip;
            }
            return -2;
        }

        struct Listing { internal long key; internal int beds,width,price,rent; }
        sealed class DistrictHomes {
            internal int largest;
            internal readonly List<Listing> homes=new();
        }
        // A census revision has a single set of serviced, vacant dwellings.
        // All homes in one bucket have the same rail and road reachability.
        int listingVersion=-1;
        readonly List<DistrictHomes> innerHomes=new(),outerHomes=new();
        void ListHomes(){
            if(listingVersion==version)return;
            innerHomes.Clear();outerHomes.Clear();
            Array.Clear(vacancies,0,vacancies.Length);Array.Clear(leased,0,leased.Length);
            supply=new int[hubs.Length+1];stock=new int[supply.Length];
            var districts=new Dictionary<(int,int),DistrictHomes>();
            void Add(long key,int group,int free,int width,PropertyQuote q){
                // A large family can lease adjacent vacant units together.
                // Never count the spare beds on an occupied lease.
                int available=Max(0,q.Units-q.Households-q.ExtraUnits);
                int owner=-1-Freeholder(key);
                vacancies[owner]+=available;
                for(int k=q.Start;k<q.Start+q.Households;k++){
                    var tenant=key<0?sim.AccountAt(k):accounts[k];
                    if(!tenant.Owner&&!tenant.Homeless)leased[owner]+=1+tenant.ExtraUnits;
                }
                int zone=MarketZone(key);
                stock[zone]+=q.Units;
                supply[zone]+=Min(available,Max(0,free));
                int beds=Min(free,width*available);
                if(beds<=0||q.Households>=q.Units||q.Rent<=0||q.Price<=0)return;
                var bucket=(HubFor(key),group);
                if(!districts.TryGetValue(bucket,out var area)){
                    districts.Add(bucket,area=new DistrictHomes());
                    (key<0?innerHomes:outerHomes).Add(area);
                }
                area.largest=Max(area.largest,beds);
                area.homes.Add(new Listing{key=key,beds=beds,width=width,rent=q.Rent,price=q.Price});
            }
            for(int i=0;i<sim.BuildingCount;i++){
                int lot=sim.BuildingId(i);
                ref var t=ref sim.Tiles[lot];
                if(t.kind!=Kind.Homes||t.lotParent!=0||!t.connected||!t.water||!t.power||t.level<=0||t.build!=0)continue;
                Add(-1L-lot,t.group,Catalog.Capacity(t)-t.people,HousingJob.UnitSize(lot,t),sim.Property(lot));
            }
            districts.Clear();
            for(int j=surveyCount;j<coreStart;j++){
                ref var a=ref places[j];
                if(a.kind!=Kind.Homes||!a.Open)continue;
                Add(a.key,0,a.homes-a.residents,HousingJob.UnitSize(PriceSeed(a.key),Building(j)),Quote(j));
            }
            listingVersion=version;
        }

        bool FindHome(int id,bool together,bool central,bool whole,bool buy,MoveRound round,
            out MoveChoice result,out string reason,bool voluntary,List<DistrictHomes> resale=null){
            result=default;reason="This resident is unavailable.";
            if(!Person(id,out var c,out var h))return false;
            if(c.Age<18){reason="Residents can move independently at 18.";return false;}
            long from=Residence(id);
            if(round!=null&&round.used.Contains(from))return false;
            int partner=together?Apart(id):0;
            if(together&&partner==0){reason="No partner living elsewhere.";return false;}
            int size=whole?h.Members:1;
            var party=new MemberTrip[size];
            int adults=0,earners=0,tax=0,workers=0;
            var budget=new Household{Members=size};
            var job=new HousingJob{Rates=sim.State.Rates,Pass=sim.State.TransitPass};
            for(int k=0;k<h.Members;k++){
                int member=Member(from,h.FirstSlot+k);
                if(member<=0||!Person(member,out var person,out _))return false;
                if(person.Age>=18)adults++;
                if(!whole&&member!=id)continue;
                if(person.ClinicAddress>0){reason="Wait for everyone moving to leave the clinic.";return false;}
                if(round!=null&&moves.TryGetValue(member,out var previous)&&previous.day>=0&&calendar-previous.day<30)return false;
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
            int share=whole?h.Savings:h.Savings/h.Members,arrears=whole?h.Arrears:h.Arrears/h.Members;
            int proceeds=sells?(int)((long)h.Price*97/100)-h.Debt:0;
            int fee=h.Homeless?0:160+45*size;
            long available=(long)share+proceeds-fee;
            if(available<0||available>int.MaxValue){reason="Savings and sale proceeds do not cover the move.";return false;}
            var choice=new MoveChoice{id=id,partner=partner,from=from,work=Workplace(id),share=share,arrears=arrears,
                fee=fee,sale=proceeds,revision=version,oldPrice=sells?h.Price:0,oldDebt=sells?h.Debt:0,
                family=whole?party:null,paid=whole?Min(arrears,(int)available):0};
            budget.Savings=(int)available-choice.paid;
            budget.Arrears=arrears-choice.paid;
            if(buy&&budget.Arrears>0){reason="Clear overdue bills before buying.";return false;}
            if(together){
                long target=Residence(partner);
                reason="No free bed or return commute at the partner’s home.";
                if(target==0||round!=null&&round.used.Contains(target)||!Person(partner,out _,out var host)||host.Homeless||
                   (long)host.Savings+available>int.MaxValue||(long)host.Arrears+arrears>int.MaxValue)return false;
                int capacity,width;
                if(target<0){
                    int j=(int)(-1-target);var t=sim.Tiles[j];
                    if(!t.water||!t.power||!t.connected||t.build!=0||t.level<=0)return false;
                    capacity=Catalog.Capacity(t)-t.people;width=HousingJob.UnitSize(j,t);
                }else{
                    int j=AddressIndex(target);var a=places[j];
                    if(!a.Open)return false;
                    capacity=a.homes-a.residents;width=HousingJob.UnitSize(PriceSeed(target),Building(j));
                }
                if(host.Members>=width||target!=from&&capacity<=0)return false;
                int n=target==from?PersonById(id):-1;
                choice.trip=n>=0?people[n].trip:Itinerary(target,choice.work,round);
                if(choice.trip==-2)return false;
                if(target!=from)round?.Hold(this,choice.trip,true);
                choice.to=target;result=choice;reason=null;return true;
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
            int best=int.MaxValue,compared=0,neighbourhoods=0;
            var trips=new int[size];
            for(int k=0;k<visits;k++){
                DistrictHomes area;
                if(voluntary){
                    var side=(k%2==0)==central?innerHomes:outerHomes;
                    if(k/2>=side.Count)continue;
                    area=side[(int)((seed+(uint)(k/2))%(uint)side.Count)];
                }else area=groups[(start+k)%groups.Count];
                if(area.largest<size)continue;
                fits=true;
                int planned=0;
                for(;planned<size;planned++){
                    ref var p=ref party[planned];
                    p.trip=Itinerary(area.homes[0].key,p.work,holds);
                    if(p.trip==-2)break;
                    holds.Hold(this,p.trip,true);
                }
                if(planned==size){
                    reachable=true;
                    int offset=id%area.homes.Count;
                    int seen=0;
                    for(int j=0;j<area.homes.Count&&seen<4;j++){
                        var v=area.homes[(offset+j)%area.homes.Count];
                        if(v.key==from||v.beds<size||holds.used.Contains(v.key))continue;
                        var next=budget;
                        int units=(size+v.width-1)/v.width;
                        next.ExtraUnits=units-1;
                        next.Price=v.price*units;next.Rent=v.rent*units;next.Id=whole?h.Id:id;
                        next.Trend=whole?h.Trend:default;
                        next.AssetHistory=whole?h.AssetHistory:(byte)0;next.PriorAssets=whole?h.PriorAssets:0;
                        ParisDeal purchase=default;
                        if(buy){
                            if(resale==null){
                                purchase=DirectDeal(v.key,id,next);
                                if(purchase.accepted.final<=0)continue;
                                next.Price=purchase.accepted.final;
                            }
                            if(!CitySim.ApplyTerms(ref next,HousingChoice.Purchase,default,default,false,out _))continue;
                        }else{
                            int aid=sim.State.HousingAid&&next.NetIncome<5000?Clamp(next.Rent-next.NetIncome*3/10,0,450):0;
                            if(next.NetIncome+aid<next.Essentials+next.Transport+next.Rent)continue;
                            next.AgreedRent=next.Rent;next.MonthsLeft=12;
                        }
                        // Voluntary transfers must save at least ten percent
                        // in monthly housing costs or secure a first purchase.
                        int monthly=buy?next.Mortgage+next.Price/720:next.Rent;
                        if(voluntary&&!h.Homeless&&(!buy||h.Owner)&&monthly>h.Housing*9/10)continue;
                        int score=HomeScore(v.key,party,whole?size-adults:0,monthly,next,id,out int minutes,out bool school);
                        if(seen++==0&&round?.interest!=null)round.interest[MarketZone(v.key)]++;
                        compared++;
                        if(score>=best)continue;
                        best=score;
                        choice.purchase=purchase;choice.score=score;choice.commute=minutes;choice.school=school;
                        choice.to=v.key;choice.rent=next.Rent;choice.settled=next;
                        for(int n=0;n<size;n++)trips[n]=party[n].trip;
                    }
                    if(seen>0)neighbourhoods++;
                }
                for(int i=0;i<planned;i++)holds.Hold(this,party[i].trip,false);
                if(neighbourhoods>=6)break;
            }
            if(compared>0){
                for(int i=0;i<size;i++){
                    party[i].trip=trips[i];
                    if(party[i].id==id)choice.trip=trips[i];
                    round?.Hold(this,trips[i],true);
                }
                choice.compared=compared;result=choice;reason=null;return true;
            }
            reason=!fits?"No serviced vacancy fits everyone.":!reachable?"No vacancy has a return commute for every worker.":
                buy?"No home fits the down payment and monthly budget.":"No affordable rental fits this move.";
            return false;
        }
    }
}
