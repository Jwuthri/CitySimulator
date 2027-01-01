using System;
using System.Collections.Generic;
using static System.Math;

namespace Haven
{
    // One contract may depend on selling the current home and buying another.
    // Store stable IDs and financial terms only. Never save census or trip slots.
    [Serializable] public struct ParisListing {
        public int id,opened,start,partner,units,members,extra,closingDay;
        // Flat numbers plus one. Zero comes from a save with one deal per address.
        public int fromUnit,toUnit,viewings,backups;
        public byte motive;
        public long FromFlat=>Flat.Key(from,Math.Max(0,fromUnit-1));
        public long ToFlat=>Flat.Key(to,Math.Max(0,toUnit-1));
        public long from,to;
        public bool manual,whole,lease;
        public ParisDeal sale,purchase;
    }
    public sealed partial class CityState {
        public ParisListing[] ParisListings;
        public int ParisExpiredBids,ParisCuts,ParisWithdrawn,ParisPendingSales,ParisPendingResales,ParisPendingMoves;
        public int ParisFailedClosings,HousingBackups,HousingInspections,HousingForfeits;
        public int[] ParisAreaSales;
    }
    internal partial class HousingMarket {
        readonly HashSet<long> pendingHomes=new();
        ParisListing[] indexed;
        // Contracts lock single flats. Neighbours in the same building can
        // buy, sell and move at the same time.
        void IndexListings(){
            var list=sim.State.ParisListings;
            if(indexed==list&&!unindexed)return;
            pendingHomes.Clear();indexed=list;unindexed=false;
            Book.promised.Clear();Book.Hold();
            if(list!=null)foreach(var a in list){
                if(a.from!=0&&a.fromUnit>0)pendingHomes.Add(a.FromFlat);
                if(a.to!=0&&a.toUnit>0&&a.partner==0&&!a.lease)
                    for(int k=0;k<a.units;k++){pendingHomes.Add(a.ToFlat+k);Book.promised.Add(a.ToFlat+k);}
                if(a.closingDay==0)continue;
                pendingHomes.Add(FlatOf(a.purchase.accepted.buyer));
                pendingHomes.Add(FlatOf(a.sale.accepted.buyer));
            }
        }
        internal void Promise()=>IndexListings();
        bool unindexed;
        internal void Unindex()=>unindexed=true;
        internal bool BusyFlat(long flat){IndexListings();return pendingHomes.Contains(flat);}
        internal static ParisDeal Unpriced(ParisDeal d){d.accepted=default;d.offers=null;d.agreedDay=0;return d;}
        ParisListing Post(MoveChoice m,int day,bool manual){
            Person(m.id,out _,out var h);
            return new ParisListing{id=m.id,opened=day,start=day,manual=manual,from=m.from,to=m.to,
                members=h.Members,extra=h.ExtraUnits,whole=m.Whole,partner=m.partner,fromUnit=m.fromUnit,toUnit=m.toUnit,motive=(byte)m.motive,
                units=1+m.settled.ExtraUnits,sale=Unpriced(m.listing),purchase=Unpriced(m.purchase)};
        }
        void AddPending(ParisListing a){
            var list=new List<ParisListing>(sim.State.ParisListings??Array.Empty<ParisListing>());
            list.Insert(0,a);sim.State.ParisListings=list.ToArray();
        }
        // Rebuild the household, affordability and every worker's itinerary
        // at the same flat, including after a save or a monthly assessment.
        bool AtHome(ParisListing a,int id,bool original,bool purchase,int price,int salePrice,
            MoveRound round,out MoveChoice m){
            m=default;
            if(!Person(id,out _,out var h)||!original&&(h.Owner||h.Homeless||h.Arrears>0))return false;
            Listing v;
            int units=1+a.extra;
            if(purchase){
                if(!forRent.TryGetValue(a.ToFlat,out v)||v.run<a.units)return false;
                units=a.units;v.beds=Min(BedsLeft(round,v),v.width*units);
                v.appraisal=v.Price(units);
                v.agreed=price==0?v.appraisal:price;
            }else{
                var q=QuoteAt(a.from);
                v=new Listing{key=a.from,unit=a.fromUnit-1,beds=a.members,rent=q.Rent,
                    appraisal=a.sale.appraisal,agreed=price};
            }
            v.width=(v.beds+units-1)/units;v.run=units;
            if(v.beds<=0)return false;
            bool buy=!original||a.purchase.seller!=0;
            var here=new DistrictHomes{largest=v.beds};here.homes.Add(v);
            if(!FindHome(id,false,v.key<0,!original||a.whole,buy,round,out m,out _,false,
                new List<DistrictHomes>{here},salePrice,original&&a.manual))return false;
            m.settled.ExtraUnits=units-1;
            return true;
        }
        // Use one shopping decision per household per week. A short lease,
        // high rent or ample savings makes an unsolicited search more likely.
        const int BaseInterest=20,RenewalInterest=45,RentInterest=25,SavingsInterest=18;
        const int MaxInterest=BaseInterest+RenewalInterest+RentInterest+SavingsInterest;
        static uint InterestRoll(int lead,uint week)=>Geo.Hash((uint)lead^week)%1000;
        internal static bool Shopping(Household h,int day){
            int chance=BaseInterest+(h.MonthsLeft<=2?RenewalInterest:0)+(h.Burden>30?RentInterest:0)+(h.Savings>h.Price/5?SavingsInterest:0);
            return InterestRoll(h.Lead,Geo.Hash((uint)(day/7)))<chance;
        }
        readonly HashSet<int> committed=new();
        readonly Dictionary<int,(long key,int score)> preferred=new();
        void KeepBid(ParisDeal d,int day){
            if(d.accepted.buyer>0){committed.Add(d.accepted.household);return;}
            for(int i=0;i<d.Count;i++){
                var b=d.At(i);
                if(!b.withdrawn&&b.expires>=day)committed.Add(b.household);
            }
        }
        void SelectHome(ref ParisDeal d,long flat){
            if(d.offers==null)return;
            int n=0;
            foreach(var b in d.offers){
                if(preferred[b.household].key==flat)d.offers[n++]=b;
            }
            if(n<d.offers.Length)Array.Resize(ref d.offers,n);
        }
        int Invite(ParisListing a,bool purchase,ref ParisDeal d,int day,MoveRound round){
            if(d.seller==0)return 0;
            var bids=new List<ParisBid>();
            int visitors=0;
            long key=purchase?a.to:a.from,flat=purchase?a.ToFlat:a.FromFlat;
            var quote=d;
            void Consider(int id,bool original){
                if(!Person(id,out var c,out var h)||c.Age<18&&!a.lease||h.Arrears>0&&!original)return;
                if(committed.Contains(h.Lead)||!original&&!Shopping(h,day))return;
                var origin=Residence(id);
                if(!original&&(h.Unit==0||round.used.Contains(Flat.Key(origin,h.Unit-1))||h.Lead==quote.seller||
                   h.Owner||h.Homeless||h.Savings<quote.reserve/20))return;
                var budget=h;
                int preference=0,score=0;
                if(!a.lease){
                    if(!AtHome(a,id,original,purchase,quote.reserve,0,round,out var m))return;
                    HoldParty(m,round,false);visitors++;
                    budget=m.settled;budget.Savings+=budget.DownPayment;
                    score=m.score;
                    int cost=budget.Mortgage+budget.Price/720;
                    int premium=cost-h.Housing+10*(m.commute-c.Commute);
                    if(!original){
                        // Keep a month of essentials available after the down
                        // payment. Never volunteer the last of a tenant's cash.
                        budget.Savings-=budget.Essentials+budget.Transport;
                        if(budget.Savings<quote.reserve/20||premium>h.NetIncome/5)return;
                        budget.Transport=Max(budget.Transport,budget.NetIncome-budget.Essentials-
                            (cost+h.NetIncome/5-premium));
                        preference=-premium/200;
                    }
                }
                var b=Bid(quote,key,id,budget,preference);
                if(b.final<quote.reserve){Book.Decline(h.Lead);return;}
                b.origin=origin;b.limit=b.final;b.final=0;b.household=h.Lead;
                b.score=original?int.MinValue:score+Max(0,b.opening-quote.reserve)/180;
                if(!preferred.TryGetValue(h.Lead,out var best)||b.score<best.score||
                    b.score==best.score&&flat<best.key)preferred[h.Lead]=(flat,b.score);
                int patience=h.MonthsLeft==0?1:2;
                b.expires=day+(original?5:patience+(int)(Geo.Hash((uint)(id+day))%4));
                bids.Add(b);
            }
            if(purchase&&a.id>0)Consider(a.id,true);
            if(!a.lease){
                BuyerPool();
                uint seed=Geo.Hash((uint)(flat+day));
                uint week=Geo.Hash((uint)(day/7));
                int zone=MarketZone(key);
                var local=nearbyBuyers[zone];
                int nearby=Min(96,local?.Count??0);
                for(int i=0;i<nearby+Min(128,buyers.Count);i++){
                    bool here=i<nearby;
                    var pool=here?local:buyers;
                    int id=pool[(int)((seed+(uint)i)%(uint)pool.Count)];
                    // Keep the exact same sample and order. BuyerPool stores
                    // household leads, so a roll outside every possible
                    // interest band needs no resident or address lookup.
                    if(InterestRoll(id,week)>=MaxInterest)continue;
                    if(!here&&MarketZone(Residence(id))==zone)continue;
                    Consider(id,false);
                }
            }
            d.offers=bids.ToArray();
            return visitors;
        }
        void Review(ref ParisDeal d,int day,int age){
            if(d.seller==0)return;
            // Prior arrays can still belong to the background save writer.
            var bids=(ParisBid[])(d.offers??Array.Empty<ParisBid>()).Clone();
            d.offers=bids;
            for(int i=0;i<bids.Length;i++){
                ref var b=ref bids[i];
                if(day>b.expires){
                    if(day==b.expires+1)sim.State.ParisExpiredBids++;
                    continue;
                }
                if(age==2){
                    int rival=0;
                    foreach(var other in bids)if(other.buyer!=b.buyer&&day<=other.expires)rival=Max(rival,other.opening);
                    if(b.opening<d.ask||rival>=b.opening)
                        b.counter=Max(d.reserve,Max(rival+100,(d.ask+b.opening)/200*100));
                }
                if(age==3)b.final=Max(b.opening,Min(b.limit,b.counter));
            }
        }
        void Rank(ref ParisDeal d,int day,MoveRound round){
            if(d.seller==0)return;
            d.accepted=default;
            for(int i=0;i<d.offers.Length;i++){
                ref var b=ref d.offers[i];
                if(day>b.expires||b.final<d.reserve)continue;
                // A rival may have bought elsewhere during the bidding window.
                // Move on to the next valid offer without blocking this sale.
                b.withdrawn=Residence(b.buyer)!=b.origin||round.used.Contains(FlatOf(b.buyer));
                if(b.withdrawn)continue;
                if(b.final>d.accepted.final||b.final==d.accepted.final&&b.opening>d.accepted.opening)d.accepted=b;
            }
        }
        internal static int PriceCut(int offers,int viable,int pressure){
            if(viable>0)return 0;
            return Clamp((offers==0?4:2)-pressure/5,1,6);
        }
        void Discount(ref ParisDeal d,long address,int day){
            if(d.seller==0)return;
            // A delayed chain or funding issue doesn't mean the home was
            // overpriced. Distinguish it from no interest or only low offers.
            int viable=0;
            for(int i=0;i<d.Count;i++){
                var b=d.At(i);
                if(!b.withdrawn&&b.expires>=(d.agreedDay>0?d.agreedDay:day)&&b.final>=d.reserve)viable++;
            }
            int cut=PriceCut(d.Count,viable,Pressure(address));
            d.reserve=Max(d.minimum,d.reserve-Percent(d.appraisal,(cut+1)/2));
            int ask=Max(d.reserve,d.ask-Percent(d.appraisal,cut));
            if(ask<d.ask)sim.State.ParisCuts++;
            d=Unpriced(d);d.ask=ask;
        }
        // The deposit sits in the buyer's account until the keys change hands.
        void Escrow(ParisDeal d,bool hold){
            int i=d.accepted.buyer>0?Locate(d.accepted.buyer):-1;
            if(i<0)return;
            var h=At(i);
            int sum=hold?Min(d.accepted.final/20,h.Savings*9/10):-h.Escrow;
            h.Escrow+=sum;h.Savings-=sum;Set(i,h);
        }
        bool CloseLease(ParisListing a,int day){
            int id=a.purchase.accepted.buyer,i=Locate(id);
            if(i<0||id!=a.id)return false;
            var h=At(i);
            if(h.Owner||h.Homeless||h.ExtraUnits+1!=a.units||h.Unit!=a.toUnit||Book.Landlord(a.ToFlat)!=a.purchase.seller)return false;
            // The lease ends on completion, so its deposit goes to the buyer.
            h.Savings+=h.Escrow+h.Deposit;h.Escrow=h.Deposit=0;
            h.Price=a.purchase.accepted.final;h.FirstHome=true;
            if(!Book.Finance(ref h,h.Price,a.purchase.appraisal)||
               !CitySim.ApplyTerms(ref h,HousingChoice.Purchase,default,default,false,out _)){Book.Decline(h.Lead);return false;}
            Set(i,h);Counted(i,1);
            PayFreeholder(a.purchase,a.to,h,day);
            return true;
        }
        static void Take(MoveRound round,MoveChoice m){
            round.beds.TryGetValue(m.to,out int n);round.beds[m.to]=n+m.Count;
            for(int k=0;k<=m.settled.ExtraUnits;k++)round.used.Add(m.ToFlat+k);
            if(m.fromUnit>0)round.used.Add(m.FromFlat);
        }
        bool CloseListing(ParisListing a,int day,MoveRound round,List<MoveChoice> choices){
            var buy=a.purchase.accepted;
            var sale=a.sale.accepted;
            bool purchasing=a.purchase.seller!=0,selling=a.sale.seller!=0;
            if(purchasing&&(buy.buyer==0||Book.Landlord(a.ToFlat)!=a.purchase.seller))return false;
            if(purchasing&&buy.buyer!=a.id){
                // An independent winner takes the vacancy. The losing bidder's
                // conditional sale must not displace their family.
                if(Residence(buy.buyer)!=buy.origin||
                   !AtHome(a,buy.buyer,false,true,buy.final,0,round,out var rival))return false;
                rival.purchase=a.purchase;
                choices.Add(rival);Take(round,rival);return true;
            }
            if(selling&&(sale.buyer==0||Residence(sale.buyer)!=sale.origin))return false;
            MoveChoice mover;
            if(a.partner!=0){
                if(Apart(a.id)!=a.partner||Residence(a.partner)!=a.to||
                   !FindHome(a.id,true,a.to<0,false,false,round,out mover,out _,false,null,sale.final,a.manual))return false;
            }else if(!AtHome(a,a.id,true,true,buy.final,sale.final,round,out mover))return false;
            mover.purchase=a.purchase;
            if(selling){
                if(!AtHome(a,sale.buyer,false,false,sale.final,0,round,out var bidder)){
                    HoldParty(mover,round,false);return false;
                }
                mover.listing=a.sale;mover.buyer=new[]{bidder};
                choices.Add(mover);choices.Add(bidder);
                if(bidder.fromUnit>0)round.used.Add(bidder.FromFlat);
            }else choices.Add(mover);
            Take(round,mover);
            return true;
        }
        // Acceptance locks the price and the parties, not their money.
        // Funding and trips are rebuilt from the live census on moving day.
        void Reserve(ParisListing a,MoveRound round,bool add){
            void Mark(long flat){
                if(flat==0)return;
                if(add)round.used.Add(flat);else round.used.Remove(flat);
            }
            if(a.fromUnit>0)Mark(a.FromFlat);
            if(a.toUnit>0&&a.partner==0&&!a.lease)for(int k=0;k<a.units;k++)Mark(a.ToFlat+k);
            if(a.closingDay==0)return;
            Mark(FlatOf(a.purchase.accepted.buyer));Mark(FlatOf(a.sale.accepted.buyer));
        }
        bool Agree(ref ParisListing a,int day,MoveRound round){
            Rank(ref a.purchase,day,round);Rank(ref a.sale,day,round);
            if(a.purchase.seller!=0){
                if(a.purchase.accepted.buyer==0)return false;
                if(a.purchase.accepted.buyer!=a.id){
                    // A higher bidder doesn't depend on the original buyer's sale.
                    a.sale=default;a.id=0;a.from=0;a.fromUnit=0;a.manual=false;
                }
            }
            if(a.sale.seller!=0&&a.sale.accepted.buyer==0)return false;
            if(a.purchase.seller!=0)a.purchase.agreedDay=day;
            if(a.sale.seller!=0)a.sale.agreedDay=day;
            int delay=2+(int)(Geo.Hash((uint)(a.to^a.from))%3);
            if(a.sale.seller!=0&&a.purchase.seller!=0)delay++;
            a.closingDay=day+delay;
            Escrow(a.purchase,true);Escrow(a.sale,true);
            return true;
        }
        // The day after acceptance a surveyor visits. Repairs lower the price
        // while the seller still clears their floor. Otherwise, or if an
        // unrelated buyer has second thoughts, the runner-up steps in.
        bool Inspect(ref ParisDeal d,long flat,int owner,int day){
            if(d.accepted.buyer<=0)return true;
            sim.State.HousingInspections++;
            uint luck=Geo.Hash(Flat.Hash(flat)^(uint)d.accepted.buyer);
            int state=Flat.Condition(flat,Book.RenovatedDay(flat),day);
            if(state<50&&luck%2==0){
                int repairs=Percent(d.accepted.final,(60-state)/6);
                if(d.accepted.final-repairs>=Max(d.minimum,d.reserve-repairs/2)){
                    d.repairs=repairs;d.accepted.final-=repairs;d.reserve=Min(d.reserve,d.accepted.final);
                }else if(d.accepted.buyer!=owner)return false;
            }
            if(d.accepted.buyer!=owner&&luck%97==0){
                // No contingency covers a change of heart. The deposit is lost.
                int i=Locate(d.accepted.buyer);
                if(i>=0){
                    var h=At(i);
                    Book.Credit(d.seller,h.Escrow);h.Escrow=0;Set(i,h);
                    sim.State.HousingForfeits++;
                }
                return false;
            }
            return true;
        }
        // Promote the best remaining offer after a failed deal.
        bool Backup(ref ParisDeal d,int owner,int day,MoveRound round){
            if(d.seller==0)return true;
            Escrow(d,false);
            if(d.offers==null)return false;
            var bids=(ParisBid[])d.offers.Clone();d.offers=bids;
            int next=-1;
            for(int i=0;i<bids.Length;i++){
                ref var b=ref bids[i];
                if(b.buyer==d.accepted.buyer)b.withdrawn=true;
                if(b.withdrawn||b.final<d.reserve||b.buyer==owner||committed.Contains(b.household)||
                   preferred.ContainsKey(b.household)|| // Bid on another home today.
                   Residence(b.buyer)!=b.origin||round.used.Contains(FlatOf(b.buyer)))continue;
                if(next<0||b.final>bids[next].final)next=i;
            }
            if(next<0)return false;
            bids[next].expires=Max(bids[next].expires,day+6);
            d.accepted=bids[next];d.agreedDay=day;d.repairs=0;
            committed.Add(d.accepted.household);
            Escrow(d,true);
            sim.State.HousingBackups++;
            return true;
        }
        // Replace whichever buyer dropped out. The rest of a chain can wait.
        bool Rescue(ref ParisListing a,bool purchase,bool sale,int day,MoveRound round){
            if(a.lease||purchase&&(a.purchase.seller==0||a.purchase.accepted.buyer==a.id)||sale&&a.sale.seller==0)return false;
            if(purchase&&!Backup(ref a.purchase,a.id,day,round))return false;
            if(sale&&!Backup(ref a.sale,a.id,day,round))return false;
            foreach(bool side in new[]{true,false}){
                ref var d=ref (side?ref a.purchase:ref a.sale);
                if(d.seller==0)continue;
                d.agreedDay=day;d.accepted.expires=Max(d.accepted.expires,day+6);
            }
            a.closingDay=day+2+(int)(Geo.Hash((uint)a.ToFlat)%3);
            a.backups++;
            return true;
        }
        bool Reopen(ref ParisListing a,int day){
            // Only reopen if the full four-day round fits the listing period.
            if(day-a.opened+4>12){
                if(a.closingDay>0){Escrow(a.sale,false);Escrow(a.purchase,false);}
                sim.State.ParisWithdrawn++;return false;
            }
            if(a.closingDay>0){Escrow(a.sale,false);Escrow(a.purchase,false);}
            Discount(ref a.sale,a.from,day);Discount(ref a.purchase,a.to,day);
            a.start=day;a.closingDay=0;
            return true;
        }
        // FinishMarket publishes an independent array. Reuse the working
        // list and compact it in order so a pending save keeps its own copy.
        readonly List<ParisListing> listingWork=new();
        List<ParisListing> AdvanceListings(int day,MoveRound round,List<MoveChoice> choices,out bool converted){
            converted=false;
            var state=sim.State;
            var live=listingWork;
            live.Clear();
            if(state.ParisAreaSales!=null)state.ParisAreaSales=(int[])state.ParisAreaSales.Clone();
            if(state.ParisSalePremium!=null)state.ParisSalePremium=(int[])state.ParisSalePremium.Clone();
            if(state.ParisListings==null)return live;
            preferred.Clear();committed.Clear();
            if(live.Capacity<state.ParisListings.Length)live.Capacity=state.ParisListings.Length;
            foreach(var row in state.ParisListings){
                var a=row;
                Number(ref a);
                live.Add(a);
                Reserve(a,round,true);
                KeepBid(a.sale,day);KeepBid(a.purchase,day);
            }
            int retained=0;
            for(int index=0;index<live.Count;index++){
                var a=live[index];
                Household owner=default;
                bool changed=a.id>0&&(!Person(a.id,out _,out owner)||Residence(a.id)!=a.from||owner.Unit!=a.fromUnit||
                    !a.lease&&(owner.Members!=a.members||owner.ExtraUnits!=a.extra||
                        (owner.Owner&&(a.whole||owner.Members==1))!=(a.sale.seller!=0)));
                if(changed||!a.lease&&a.partner==0&&!forRent.ContainsKey(a.ToFlat)){
                    if(a.closingDay>0){state.ParisFailedClosings++;Escrow(a.sale,false);Escrow(a.purchase,false);}
                    state.ParisWithdrawn++;continue;
                }
                int age=day-a.start;
                Reserve(a,round,false);
                bool keep=true;
                if(a.closingDay>0){
                    if(day>=a.closingDay){
                        bool closed=a.lease?CloseLease(a,day):CloseListing(a,day,round,choices);
                        if(closed){
                            if(a.lease){converted=true;state.ParisPurchases++;CountSale(a.to,false,a.purchase);}
                            keep=false;
                        }else{
                            state.ParisFailedClosings++;
                            bool independent=a.purchase.seller!=0&&a.purchase.accepted.buyer!=a.id;
                            keep=Rescue(ref a,independent,!independent,day,round)||Reopen(ref a,day);
                        }
                    }else if(a.purchase.agreedDay+1==day||a.sale.agreedDay+1==day){
                        bool bought=Inspect(ref a.purchase,a.ToFlat,a.id,day),sold=Inspect(ref a.sale,a.FromFlat,a.id,day);
                        if(!bought||!sold){
                            state.ParisFailedClosings++;
                            keep=Rescue(ref a,!bought,!sold,day,round)||Reopen(ref a,day);
                        }
                    }
                }else if(age==1){
                    a.viewings+=Invite(a,true,ref a.purchase,day,round)+Invite(a,false,ref a.sale,day,round);
                }else if(age>=2){
                    Review(ref a.purchase,day,age);Review(ref a.sale,day,age);
                    if(age>=4&&!Agree(ref a,day,round))keep=Reopen(ref a,day);
                }
                Reserve(a,round,true);
                if(keep)live[retained++]=a;
            }
            live.RemoveRange(retained,live.Count-retained);
            // Compare all newly accessible homes before submitting an offer.
            for(int i=0;i<live.Count;i++){
                var a=live[i];
                if(day-a.start!=1)continue;
                SelectHome(ref a.purchase,a.ToFlat);SelectHome(ref a.sale,a.FromFlat);
                live[i]=a;
            }
            return live;
        }
        // Deals in old saves named a building. Give them its first free flat.
        void Number(ref ParisListing a){
            if(a.from!=0&&a.fromUnit==0&&Person(a.id,out _,out var h))a.fromUnit=h.Unit;
            if(a.to==0||a.toUnit!=0)return;
            if(a.lease)a.toUnit=a.fromUnit;
            else if(a.partner!=0&&Person(a.partner,out _,out var host))a.toUnit=host.Unit;
            else for(int u=0;u<Units(a.to)&&a.toUnit==0;u++)
                if(forRent.TryGetValue(Flat.Key(a.to,u),out var v)&&v.run>=a.units)a.toUnit=u+1;
            // The buyer negotiated with the building's company, so it sells.
            if(a.purchase.seller!=0&&a.toUnit>0&&a.purchase.seller!=Book.Landlord(a.ToFlat))
                Book.SetTitle(a.ToFlat,new HousingBook.Title{owner=a.purchase.seller,since=Today});
        }
        // Lenders and estates sell everything they hold, and so do landlords who
        // cannot pay their bills. A developer releases a few flats of a building
        // each week. Others rotate a share of their vacancies and let the rest.
        void Advertise(List<DistrictHomes> districts,int day,MoveRound round,List<ParisListing> active){
            var released=new Dictionary<long,int>();
            foreach(var district in districts){
                var homes=district.homes;
                int quota=1+homes.Count/64;
                for(int j=0;j<homes.Count;j++){
                    var v=homes[(int)((day/7+j*7919L)%homes.Count)];
                    bool must=HousingBook.IsBank(v.owner)||v.owner==HousingBook.Estate||v.owner>0&&Person(v.owner,out _,out var landlord)&&landlord.Arrears>0;
                    if(HousingBook.IsDeveloper(v.owner)){
                        released.TryGetValue(v.key,out int n);
                        if(n>=6)continue;
                        released[v.key]=n+1;must=true;
                    }
                    if(v.owner==HousingBook.Authority||!must&&quota<=0||!round.used.Add(v.Key))continue;
                    if(!must)quota--;
                    active.Add(new ParisListing{opened=day,start=day,to=v.key,toUnit=v.unit+1,units=1,
                        motive=(byte)(HousingBook.IsBank(v.owner)?MoveMotive.Repossession:v.owner==HousingBook.Estate?MoveMotive.Estate:
                            HousingBook.IsDeveloper(v.owner)?MoveMotive.NewBuild:MoveMotive.Vacancy),
                        purchase=VacancyListing(v,1)});
                }
            }
        }
        void CountSale(long key,bool resale,ParisDeal deal){
            var state=sim.State;
            if(state.ParisAreaSales?.Length!=Zones)state.ParisAreaSales=new int[Zones];
            if(state.ParisSalePremium?.Length!=Zones)state.ParisSalePremium=new int[Zones];
            int zone=MarketZone(key);
            state.ParisAreaSales[zone]++;
            if(deal.appraisal>0)state.ParisSalePremium[zone]+=Clamp((int)((long)deal.accepted.final*100/deal.appraisal)-100,-15,15);
            state.ParisPendingSales++;
            if(resale)state.ParisPendingResales++;
        }
        bool FinishMarket(int day,List<ParisListing> active,List<MoveChoice> choices,bool converted,MoveRound weekly=null){
            var state=sim.State;
            if(weekly!=null){
                Advertise(innerHomes,day,weekly,active);
                Advertise(outerHomes,day,weekly,active);
            }
            state.ParisListings=active.ToArray();
            state.ParisPendingMoves+=choices.Count;
            foreach(var m in choices){
                if(m.purchase.seller!=0)CountSale(m.to,false,m.purchase);
                if(m.buyer!=null)CountSale(m.from,true,m.listing);
            }
            if(weekly!=null){
                PriceWeek(weekly);
                state.ParisLastWeek=state.ParisPendingMoves;state.ParisPendingMoves=0;
            }
            if(choices.Count>0)ApplyMoves(choices,day);
            else if(converted)PublishTrades();
            return converted||choices.Count>0;
        }
    }
}
