using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    internal partial class HousingMarket
    {
        internal sealed class Dwelling {
            internal Household account;
            List<Citizen> list;
            // A home in the grid stays in the roster until someone moves in
            // or out. Most homes in an affected building never change.
            readonly CitySim city;
            internal readonly int first;
            readonly int size;
            internal Dwelling(int room){list=new List<Citizen>(room);}
            internal Dwelling(CitySim sim,int at,int count){city=sim;first=at;size=count;}
            internal bool Untouched=>list==null;
            internal List<Citizen> members{get{
                if(list!=null)return list;
                list=new List<Citizen>(size);
                foreach(ref readonly var c in city.Roster(first,size))list.Add(c);
                return list;
            }}
            internal int Count=>list?.Count??size;
            internal int IdAt(int k)=>list!=null?list[k].Id:city.Roster(first,size)[k].Id;
            internal int Find(int id){
                for(int k=0,n=Count;k<n;k++)if(IdAt(k)==id)return k;
                return -1;
            }
        }
        internal sealed class House {
            internal int lot;
            internal long key;
            internal readonly List<Dwelling> units=new();
            internal int Count {get{int n=0;foreach(var u in units)n+=u.Count;return n;}}
            internal Dwelling With(int id){
                foreach(var u in units)if(u.Find(id)>=0)return u;
                return null;
            }
            internal void Renumber(){
                int slot=0;
                foreach(var u in units){
                    var h=u.account;
                    h.Home=lot;h.FirstSlot=slot;h.Members=h.FixedMembers=u.Count;
                    h.Lead=u.IdAt(0);h.Second=h.Members>1?u.IdAt(1):0;
                    u.account=h;slot+=h.Members;
                }
            }
        }

        internal bool Relocate(MoveChoice choice){
            if(sim.MoveBusy||choice.fromUnit>0&&BusyFlat(choice.FromFlat)||!choice.Together&&BusyFlat(choice.ToFlat)||
                choice.revision!=Edition||choice.id<=0||
                !SearchMove(choice.id,choice.Together,choice.to<0,choice.Whole,choice.Buy,null,out var current,out _,false,choice.adjustment)||
                !choice.SameOffer(current))return false;
            choice=current;
            if(choice.Buy||choice.oldPrice>0){
                AddPending(Post(choice,Today,true));return true;
            }
            var changes=new List<MoveChoice>{choice};
            if(choice.buyer!=null)changes.Add(choice.buyer[0]);
            ApplyMoves(changes,Today);
            sim.Refresh();return true;
        }
        void ApplyMoves(List<MoveChoice> choices,int moveDay){
            var core=new List<House>();
            var edits=new Dictionary<long,House>();
            House Edit(long key){
                if(!edits.TryGetValue(key,out var h))edits[key]=h=ReadHouse(key);
                return h;
            }
            var appointments=new List<MovingDay>(Min(CityState.RemovalLimit,choices.Count));
            foreach(var m in choices){
                if(appointments.Count<CityState.RemovalLimit)
                    appointments.Add(Appointment(m.id,m.Count,m.from,m.to,moveDay));
                Book.MovingBill(m.FromFlat,m.id,m.fee,m.paid);
                var from=Edit(m.from);var to=Edit(m.to);
                var src=from.With(m.id);
                Dwelling dst;
                if(m.Whole){
                    if((Strained(src.account)||Book.Leaving(m.from))&&MarketZone(m.from)!=MarketZone(m.to))sim.Displaced(MarketZone(m.from),moved:1);
                    // The deed, loan and lease belong to the dwelling. Replace
                    // them once and keep the members in their original order.
                    from.units.Remove(src);
                    dst=new Dwelling(m.Count){account=m.settled};
                    to.units.Add(dst);
                    for(int k=0;k<m.family.Length;k++){
                        var leg=m.family[k];
                        Transfer(src.members[k],leg.work,leg.trip);
                    }
                }else{
                    int pos=src.Find(m.id);
                    var person=src.members[pos];src.members.RemoveAt(pos);
                    if(src.members.Count==0)from.units.Remove(src);
                    else{
                        src.account.Savings-=m.share;src.account.Arrears-=m.arrears;
                        if(src.account.Id==person.Id)src.account.Id=src.members[0].Id;
                    }
                    if(m.Together){
                        dst=to.With(m.partner);
                        KeepColleague(dst,m.partner,m.to,moveDay);
                    }
                    else{
                        dst=new Dwelling(1){account=new Household{Id=m.id,AgreedRent=m.rent,MonthsLeft=12,
                            Unit=m.toUnit,Credit=m.settled.Credit,Renewed=m.settled.Renewed}};
                        to.units.Add(dst);
                    }
                    dst.account.Savings+=m.Cash;dst.account.Arrears+=m.arrears;
                    Transfer(person,m.work,m.trip);
                }
                if(m.purchase.seller!=0)PayFreeholder(m.purchase,m.to,m.settled,moveDay);
                if(m.buyer!=null)RecordTrade(m,moveDay);
                void Transfer(Citizen person,long work,int trip){
                    person.Home=to.lot;
                    person.School=person.Park=-1;
                    Settle(ref person,m.to,work,trip,moveDay);
                    dst.members.Add(person);
                }
                var state=sim.State;
                state.ParisMovedPeople+=m.Count;
                if(m.Whole)state.ParisHouseholdMoves++;
                if(m.oldPrice>0)state.ParisSales++;
                if(m.Buy)state.ParisPurchases++;
                state.ParisMoveCount++;state.LastParisMove=m.id;
                if(m.Together)state.ParisCouples++;
                else if(!m.Whole&&Kin.Member(m.id).Parent>0)state.ParisDepartures++;
                if((m.from<0)!=(m.to<0))state.ParisCrossings++;
            }
            // Slots depend only on the final roster, so number each house once.
            foreach(var h in edits.Values)h.Renumber();
            PublishTrades();sim.PostDisplaced(moveDay);
            foreach(var h in edits.Values)if(h.key<0)core.Add(h);else WriteOutside(h);
            if(core.Count>0)sim.Rehouse(core);
            sim.State.PublishMoves(appointments,moveDay);
            Moved();
        }

        // Checks compare every shortcut below with the rule it stands for.
        internal static bool Plain;
        // Accounts of the grid, read in place. The rest go through At.
        ReadOnlySpan<Household> Core=>Plain?default:sim.Ledger;
        internal bool MoveWeek(int day){
            if(!Ready)return false;
            long before=Book.Open();
            bool any=Week(day);
            Book.Prove(before,"Market day "+day);
            return any;
        }
        bool Week(int day){
            var state=sim.State;
            if(day%7!=0&&(state.ParisListings?.Length??0)==0)return false;
            var choices=new List<MoveChoice>();
            ListHomes();
            var round=new MoveRound{settlementDay=day,interest=new int[Zones]};
            var active=AdvanceListings(day,round,choices,out bool boughtLease);
            if(day%7!=0)return FinishMarket(day,active,choices,boughtLease);
            // Whoever wanted a home that just went drives its rent up to their
            // own offer. Offers stop at 10% above the asking rent.
            void Outbid(MoveRound view){
                if(view.wanted==0)return;
                var lease=round.leases[view.wanted];
                var won=choices[lease.choice];
                int rent=Min(lease.most,Min(sim.Frozen(MarketZone(Flat.Address(view.wanted)),day)?lease.asking:lease.asking*11/10,view.bid));
                if(rent>won.rent){won.rent=won.settled.Rent=won.settled.AgreedRent=rent;choices[lease.choice]=won;}
            }
            // Addresses with new promises since the current batch of searches.
            var changed=new HashSet<long>();
            bool Plan(int id,bool together,bool central,bool whole=false,bool buy=false,EarlySearch early=default){
                if(id==0||round.used.Contains(FlatOf(id)))return false;
                var offer=early.offer;
                if(early.view!=null&&StillTrue(early.view,round,changed)){
                    foreach(var (zone,means) in early.view.viewed)round.interest[zone]+=means;
                    Outbid(early.view);
                    if(!early.ok)return false;
                }else{
                    bool found=SearchMove(id,together,central,whole,buy,round,out offer,out _,whole);
                    Outbid(round);
                    if(!found)return false;
                }
                Take(round,offer);changed.Add(offer.to);
                if(offer.Buy||offer.oldPrice>0){
                    HoldParty(offer,round,false);active.Add(Post(offer,day,false));
                }else{
                    // A tenant moves to save a tenth, and gives up no more of that.
                    if(whole&&Person(id,out _,out var was)){
                        var next=offer.settled;
                        int room=next.NetIncome-next.Essentials-next.Transport;
                        if(sim.State.HousingAid&&next.NetIncome<5000&&room>=next.NetIncome*3/10)room+=450;
                        int ceiling=Min(Means(next),room);
                        if(!was.Homeless&&!Book.Leaving(-1L-was.Home))ceiling=Min(ceiling,was.Housing*9/10);
                        round.leases[offer.ToFlat]=(choices.Count,offer.rent,Max(offer.rent,ceiling));
                    }
                    choices.Add(offer);
                }
                return true;
            }
            int Next(int at,int count)=>at+1<count?at+1:0;
            using var keys=Kin.Relatives.GetKeyArray(Allocator.Persistent);
            keys.Sort();
            for(int i=0,at=keys.Length>0?(int)((long)day*103%keys.Length):0;i<keys.Length;i++,at=Next(at,keys.Length)){
                int id=keys[at];
                var f=Kin.Member(id);
                if(f.Spouse>id){
                    if(!Plain&&!CanHost(f.Spouse,Residence(id),round,out _,out _)&&
                       !CanHost(id,Residence(f.Spouse),round,out _,out _)||Apart(id)==0)continue;
                    if(!Plan(id,true,false))Plan(f.Spouse,true,false);
                }else if(f.Parent>0&&Partner(id)==0&&Person(id,out var c,out _)&&c.Age>=18&&
                         (ShareHome(id,f.Parent)||ShareHome(id,f.OtherParent))){
                    bool central=Residence(id)>0;
                    if(!Plan(id,false,central))Plan(id,false,!central);
                }
            }
            var ties=Bonds.AsArray().AsReadOnlySpan();
            for(int i=0,at=ties.Length>0?(int)((long)day*7919%ties.Length):0;i<ties.Length;i++,at=Next(at,ties.Length)){
                ref readonly var b=ref ties[at];
                if(!b.Partner||b.Married||b.Days<12||ShareHome(b.A,b.B))continue;
                if(!Plan(b.A,true,false))Plan(b.B,true,false);
            }
            // Stagger routine housing searches by household, independently
            // of family events. Displaced households can search every week.
            uint week=Geo.Hash((uint)(day/7)^0x5e11u);
            bool Routine(in Household h)=>h.Homeless||Book.Leaving(-1L-h.Home)||h.Members>=2&&Geo.Hash((uint)h.Id)%156==day/7%156;
            // Rent above 30% of income, or a missed bill, sends any tenant
            // looking for a cheaper lease. Once a year, as leases run out, or
            // once a month for those who may soon lose their home.
            bool Relief(in Household h){
                int every=h.Insecure||h.Arrears>0?4:52;
                return Strained(h)&&Geo.Hash((uint)h.Id)%every==day/7%every;
            }
            bool Searches(in Household h)=>Routine(h)||Relief(h);
            // Whoever looks for the household, or zero.
            int Seeker(in Household h,out bool buy){
                buy=!h.Homeless&&Routine(h)&&(h.Owner||(Geo.Hash((uint)h.Id)&256)!=0);
                if(!Searches(h)||!Person(h.Lead,out var lead,out _))return 0;
                if(lead.Age>=18)return h.Lead;
                long address=Residence(h.Lead);
                for(int i=1;i<h.Members;i++){
                    int other=Member(address,h.FirstSlot+i);
                    if(Person(other,out var adult,out _)&&adult.Age>=18)return other;
                }
                return 0;
            }
            void Consider(in Household h,int id,bool buy,in EarlySearch first,in EarlySearch second){
                // Six tenant families in a thousand ask their landlord to sell
                // each week. No empty home is needed for that.
                if(!h.Owner&&Geo.Hash((uint)h.Lead^week)%1000<6&&BuyOwn(h.Lead,h,round,day,active))return;
                if(id==0||round.used.Contains(FlatOf(h.Lead)))return;
                bool central=Residence(id)>0;
                if(Plan(id,false,central,true,buy,first))return;
                if(buy&&(!h.Owner||h.Insecure))Plan(id,false,central,true,false,second);
            }
            // Most of the city does not move this week. Pick out the others
            // first. Nothing changes an account until the market closes.
            var rows=Scan((in Household h)=>!h.Owner&&Geo.Hash((uint)h.Lead^week)%1000<6||Searches(h));
            // The highest offer chooses first, so it wins any home that others want
            // too. Whoever could pay 10% above the average rent is equal, and
            // equal offers keep ledger order. Tenants who make way for a new
            // building choose first, then households in temporary lodging.
            int top=sim.Market.AverageRent*11/10;
            var offers=new int[rows.Count];
            for(int i=0;i<offers.Length;i++){
                var h=At(rows[i]);
                offers[i]=Book.Leaving(-1L-h.Home)?int.MinValue:h.Homeless?int.MinValue+1:-Min(top,Means(h));
            }
            rows=Enumerable.Range(0,offers.Length).OrderBy(i=>offers[i]).Select(i=>rows[i]).ToList();
            // Search in batches on every core, then decide in that order.
            // Riders in Paris compete for seats, so they search one by one.
            const int batch=64;
            var views=new MoveRound[batch*2];
            var seekers=new (int id,bool buy,EarlySearch first,EarlySearch second)[batch];
            for(int from=0;from<rows.Count;from+=batch){
                int start=from,count=Min(batch,rows.Count-from);
                changed.Clear();
                System.Threading.Tasks.Parallel.For(0,count,i=>{
                    var h=At(rows[start+i]);
                    int id=Seeker(h,out bool buy);
                    EarlySearch Early(bool purchase){
                        var view=views[2*i+(purchase?1:0)]??=new MoveRound(round);
                        view.ResetSearch();
                        var e=new EarlySearch{view=view};
                        e.ok=SearchMove(id,false,Residence(id)>0,true,purchase,e.view,out e.offer,out _,true);
                        return e;
                    }
                    EarlySearch first=default,second=default;
                    if(id!=0&&sim.Region==null&&!Plain){
                        first=Early(buy);
                        if(!first.ok&&buy&&(!h.Owner||h.Insecure))second=Early(false);
                    }
                    seekers[i]=(id,buy,first,second);
                });
                for(int i=0;i<count;i++)Consider(At(rows[from+i]),seekers[i].id,seekers[i].buy,seekers[i].first,seekers[i].second);
            }
            return FinishMarket(day,active,choices,boughtLease,round);
        }
    }

    public sealed partial class CitySim
    {
        internal bool MoveBusy=>dayQueued;
        internal int RosterStart(int lot)=>sites[lot].Start;
        internal ReadOnlySpan<Citizen> Roster(int at,int count)=>residents.AsReadOnlySpan().Slice(at,count);
        internal Household AccountAt(int i)=>households[i];
        internal ReadOnlySpan<Household> Ledger=>households.AsReadOnlySpan().Slice(0,ledgerCount);
        static void CopyRanges<T>(NativeArray<T> from,NativeArray<T> to,List<(int from,int to,int count)> ranges) where T:unmanaged{
            const int most=16384;
            var parts=new List<(int from,int to,int count)>();
            foreach(var r in ranges)for(int k=0;k<r.count;k+=most)parts.Add((r.from+k,r.to+k,Math.Min(most,r.count-k)));
            System.Threading.Tasks.Parallel.ForEach(parts,p=>
                from.AsReadOnlySpan().Slice(p.from,p.count).CopyTo(to.AsSpan().Slice(p.to,p.count)));
        }
        internal void Rehouse(List<HousingMarket.House> edits){
            // Rebuild the two sorted arrays in one pass using the idle job
            // buffers. Each untouched range is copied once per moving day.
            edits.Sort((x,y)=>x.lot.CompareTo(y.lot));
            int count=living,units=ledgerCount;
            foreach(var house in edits){
                count+=house.Count-Tiles[house.lot].people;
                units+=house.units.Count-propertyQuotes[house.lot].Households;
            }
            EnsureRoom(count);EnsureBudgets(units);
            int read=0,write=0,oldUnit=0,newUnit=0;
            var people=new List<(int from,int to,int count)>();var accounts=new List<(int from,int to,int count)>();
            foreach(var house in edits){
                int lot=house.lot,at=sites[lot].Start;
                var q=propertyQuotes[lot];
                people.Add((read,write,at-read));accounts.Add((oldUnit,newUnit,q.Start-oldUnit));
                write+=at-read;newUnit+=q.Start-oldUnit;
                read=at+Tiles[lot].people;oldUnit=q.Start+q.Households;
                var t=Tiles[lot];t.people=house.Count;ChangeHome(lot,t);
                q.Households=house.units.Count;
                propertyQuotes[lot]=q;
                foreach(var unit in house.units){
                    priorHouseholds[newUnit++]=unit.account;
                    if(unit.Untouched){
                        // Join neighbours into one copy.
                        var last=people[people.Count-1];
                        if(last.from+last.count==unit.first&&last.to+last.count==write)
                            people[people.Count-1]=(last.from,last.to,last.count+unit.Count);
                        else people.Add((unit.first,write,unit.Count));
                        write+=unit.Count;
                    }else foreach(var c in unit.members)plans[write++]=c;
                }
            }
            people.Add((read,write,living-read));accounts.Add((oldUnit,newUnit,ledgerCount-oldUnit));
            CopyRanges(residents,plans,people);CopyRanges(households,priorHouseholds,accounts);
            (residents,plans)=(plans,residents);
            (households,priorHouseholds)=(priorHouseholds,households);
            living=count;ledgerCount=units;
            // Estate transfers run against this book before monthly billing.
            int first=0;
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);
                if(Tiles[lot].kind!=Kind.Homes)continue;
                var q=propertyQuotes[lot];
                q.Start=first;first+=q.Households;propertyQuotes[lot]=q;
            }
        }
    }
}
