using System;
using System.Collections.Generic;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        internal sealed class Dwelling {
            internal Household account;
            internal readonly List<Citizen> members=new();
        }
        internal sealed class House {
            internal int lot;
            internal long key;
            internal readonly List<Dwelling> units=new();
            internal int Count {get{int n=0;foreach(var u in units)n+=u.members.Count;return n;}}
            internal void Renumber(){
                int slot=0;
                foreach(var u in units){
                    var h=u.account;
                    h.Home=lot;h.FirstSlot=slot;h.Members=h.FixedMembers=u.members.Count;
                    h.Lead=u.members[0].Id;h.Second=h.Members>1?u.members[1].Id:0;
                    u.account=h;slot+=h.Members;
                }
            }
        }

        House ReadHouse(long key){
            bool central=key<0;
            int j=central?(int)(-key-1):AddressIndex(key);
            var house=new House{key=key,lot=j};
            var q=central?sim.Property(j):Quote(j);
            for(int k=q.Start;k<q.Start+q.Households;k++){
                var h=central?sim.AccountAt(k):accounts[k];
                var u=new Dwelling{account=h};house.units.Add(u);
                for(int m=h.FirstSlot;m<h.FirstSlot+h.Members;m++){
                    Citizen c;
                    if(central)sim.TryResident(j,m,out c);
                    else{
                        int n=places[j].first+m;
                        c=Occupant(n);c.ParisName=people[n].name;c.Id=people[n].identity;
                    }
                    u.members.Add(c);
                }
            }
            return house;
        }

        // Repack only these addresses. Existing leases stay separate even if
        // a departing member leaves a gap in the middle of a large building.
        void WriteSuburb(House house){
            ref var a=ref places[house.lot];
            var q=quotes[house.key];
            if(accountCount+house.units.Count>accounts.Length)Array.Resize(ref accounts,accounts.Length+4096);
            q.Start=accountCount;q.Households=house.units.Count;
            quotes[house.key]=q;
            for(int j=0;j<a.residents;j++)identities.Remove(people[a.first+j].key);
            int slot=0;
            foreach(var u in house.units){
                accounts[accountCount++]=u.account;
                foreach(var c in u.members){
                    long basis=house.key*1024+slot++;
                    int gen=birthRecords.TryGetValue(basis,out var old)?old.generation:0;
                    // Reuse a key only for its previous occupant.
                    if(slot<=a.residents&&people[a.first+slot-1].identity!=c.Id)gen++;
                    birthRecords[basis]=(gen,c.BirthDay);
                    identities[basis+gen*Generation]=c.Id;
                    if(!moves.ContainsKey(c.Id))
                        moves[c.Id]=new ParisMove{id=c.Id,name=c.ParisName>0?c.ParisName:c.Id,home=house.key,day=-1};
                }
            }
            tenancies[house.key]=slot;
        }
        internal bool Relocate(MoveChoice choice){
            if(sim.MoveBusy||choice.revision!=version||choice.id<=0||
                !SearchMove(choice.id,choice.Together,choice.to<0,choice.Whole,choice.Buy,null,out var current,out _,false,choice.adjustment)||
                !choice.SameOffer(current))return false;
            choice=current;
            var changes=new List<MoveChoice>{choice};
            if(choice.buyer!=null)changes.Add(choice.buyer[0]);
            ApplyMoves(changes,calendar);
            sim.Refresh();return true;
        }
        void ApplyMoves(List<MoveChoice> choices,int moveDay){
            var core=new List<House>();
            var edits=new Dictionary<long,House>();
            House Edit(long key){
                if(!edits.TryGetValue(key,out var h))edits[key]=h=ReadHouse(key);
                return h;
            }
            foreach(var m in choices){
                var from=Edit(m.from);var to=Edit(m.to);
                var src=from.units.Find(u=>u.members.Exists(p=>p.Id==m.id));
                Dwelling dst;
                if(m.Whole){
                    // The deed, loan and lease belong to the dwelling. Replace
                    // them once and keep the members in their original order.
                    from.units.Remove(src);
                    dst=new Dwelling{account=m.settled};
                    to.units.Add(dst);
                    for(int k=0;k<m.family.Length;k++){
                        var leg=m.family[k];
                        Transfer(src.members[k],leg.work,leg.trip);
                    }
                }else{
                    int pos=src.members.FindIndex(p=>p.Id==m.id);
                    var person=src.members[pos];src.members.RemoveAt(pos);
                    if(src.members.Count==0)from.units.Remove(src);
                    else{
                        src.account.Savings-=m.share;src.account.Arrears-=m.arrears;
                        if(src.account.Id==person.Id)src.account.Id=src.members[0].Id;
                    }
                    if(m.Together){
                        dst=to.units.Find(u=>u.members.Exists(p=>p.Id==m.partner));
                        // A partner already in employment keeps their place even
                        // if the new household changes the daily hiring order.
                        int at=dst.members.FindIndex(p=>p.Id==m.partner);
                        var host=dst.members[at];
                        int n=PersonById(m.partner);
                        if(n>=0&&people[n].Employed){
                            var r=people[n];
                            int seed=host.ParisName>0?host.ParisName:host.Id;
                            if(host.Career.Field==Kind.Empty)host.Career.Assign(places[r.work].kind,host.Age,seed);
                            host.ParisName=seed;host.ParisTier=host.IncomeTier;
                            if(m.to<0)host.ParisTrip=r.trip+1;
                            dst.members[at]=host;
                            moves[m.partner]=new ParisMove{id=m.partner,home=m.to,work=places[r.work].key,
                                trip=r.trip+1,day=moveDay,career=host.Career,tier=host.IncomeTier,name=seed};
                        }
                    }
                    else{
                        dst=new Dwelling{account=new Household{Id=m.id,AgreedRent=m.rent,MonthsLeft=12}};
                        to.units.Add(dst);
                    }
                    dst.account.Savings+=m.Cash;dst.account.Arrears+=m.arrears;
                    Transfer(person,m.work,m.trip);
                }
                from.Renumber();if(from!=to)to.Renumber();
                if(m.purchase.seller<0)PayFreeholder(m.purchase,m.to,1+m.settled.ExtraUnits,moveDay);
                if(m.buyer!=null)RecordTrade(m,moveDay);
                void Transfer(Citizen person,long work,int trip){
                    int name=person.ParisName>0?person.ParisName:person.Id;
                    if(person.Career.Field==Kind.Empty&&work!=0){
                        Kind kind=work<0?sim.Tiles[(int)(-work-1)].kind:places[AddressIndex(work)].kind;
                        person.Career.Assign(kind,person.Age,name);
                    }
                    person.ParisName=name;person.ParisTier=person.IncomeTier;
                    person.Home=to.lot;person.Work=work<0?(int)(-1-work):-1;
                    person.ParisTrip=m.to<0?trip+1:0;
                    person.RegionalJob=person.ParisTrip;
                    person.School=person.Park=-1;
                    dst.members.Add(person);
                    moves[person.Id]=new ParisMove{id=person.Id,home=m.to,work=work,day=moveDay,
                        trip=trip+1,career=person.Career,name=name,tier=person.IncomeTier};
                }
                var state=sim.State;
                state.ParisMovedPeople+=m.Count;
                if(m.Whole)state.ParisHouseholdMoves++;
                if(m.oldPrice>0)state.ParisSales++;
                if(m.Buy)state.ParisPurchases++;
                state.ParisMoveCount++;state.LastParisMove=m.id;
                if(m.Together)state.ParisCouples++;
                else if(!m.Whole&&relatives.Member(m.id).Parent>0)state.ParisDepartures++;
                if((m.from<0)!=(m.to<0))state.ParisCrossings++;
            }
            PublishTrades();
            foreach(var h in edits.Values)if(h.key<0)core.Add(h);else WriteSuburb(h);
            if(core.Count>0)sim.Rehouse(core);
            offersChanged=true;
        }

        internal bool MoveWeek(int day){
            if(!residentsReady||day%7!=0)return false;
            var choices=new List<MoveChoice>();
            ListHomes();
            var round=new MoveRound{settlementDay=day,interest=new int[hubs.Length+1]};
            bool Plan(int id,bool together,bool central,bool whole=false,bool buy=false){
                if(id==0||round.used.Contains(Residence(id)))return false;
                if(!SearchMove(id,together,central,whole,buy,round,out var offer,out _,whole))return false;
                choices.Add(offer);round.used.Add(offer.from);round.used.Add(offer.to);
                if(offer.buyer!=null){choices.Add(offer.buyer[0]);round.used.Add(offer.buyer[0].from);}
                return true;
            }
            using var keys=relatives.Relatives.GetKeyArray(Allocator.Temp);
            keys.Sort();
            for(int i=0;i<keys.Length;i++){
                int id=keys[(int)(((long)day*103+i)%keys.Length)];
                var f=relatives.Member(id);
                if(f.Spouse>id&&Apart(id)>0){
                    if(!Plan(id,true,false))Plan(f.Spouse,true,false);
                }else if(f.Parent>0&&Partner(id)==0&&Person(id,out var c,out _)&&c.Age>=18&&
                         (ShareHome(id,f.Parent)||ShareHome(id,f.OtherParent))){
                    bool central=Residence(id)>0;
                    if(!Plan(id,false,central))Plan(id,false,!central);
                }
            }
            var ties=bonds.AsArray();
            for(int i=0;i<ties.Length;i++){
                var b=ties[(int)(((long)day*7919+i)%ties.Length)];
                if(!b.Partner||b.Married||b.Days<12||ShareHome(b.A,b.B))continue;
                if(!Plan(b.A,true,false))Plan(b.B,true,false);
            }
            // Stagger routine housing searches by household, independently
            // of family events. Displaced households can search every week.
            void Consider(Household h){
                if(h.Members<2&&!h.Homeless)return;
                uint seed=Geo.Hash((uint)h.Id);
                if(!h.Homeless&&seed%156!=day/7%156)return;
                int id=h.Lead;
                if(!Person(id,out var lead,out _)||round.used.Contains(Residence(id)))return;
                if(lead.Age<18){
                    long address=Residence(id);id=0;
                    for(int i=1;i<h.Members;i++){
                        int other=Member(address,h.FirstSlot+i);
                        if(Person(other,out var adult,out _)&&adult.Age>=18){id=other;break;}
                    }
                    if(id==0)return;
                }
                bool central=Residence(id)>0;
                bool buy=!h.Homeless&&(h.Owner||(seed&256)!=0);
                if(Plan(id,false,central,true,buy))return;
                if(buy&&(!h.Owner||h.Insecure))Plan(id,false,central,true);
            }
            for(int k=0;k<sim.Market.Households;k++)Consider(sim.AccountAt(k));
            for(int k=0;k<accountCount;k++)Consider(accounts[k]);
            PriceWeek(round,choices);
            sim.State.ParisLastWeek=choices.Count;
            if(choices.Count==0)return false;
            ApplyMoves(choices,day);return true;
        }
    }

    public sealed partial class CitySim
    {
        internal bool MoveBusy=>dayQueued;
        internal Household AccountAt(int i)=>households[i];
        internal void Rehouse(List<ParisRegion.House> edits){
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
            foreach(var house in edits){
                int lot=house.lot,at=sites[lot].Start;
                var q=propertyQuotes[lot];
                residents.AsSpan().Slice(read,at-read).CopyTo(plans.AsSpan().Slice(write));
                households.AsSpan().Slice(oldUnit,q.Start-oldUnit).CopyTo(priorHouseholds.AsSpan().Slice(newUnit));
                write+=at-read;newUnit+=q.Start-oldUnit;
                read=at+Tiles[lot].people;oldUnit=q.Start+q.Households;
                Tiles[lot].people=house.Count;
                map[lot]=Tiles[lot];
                q.Households=house.units.Count;
                propertyQuotes[lot]=q;
                foreach(var unit in house.units){
                    priorHouseholds[newUnit++]=unit.account;
                    foreach(var c in unit.members)plans[write++]=c;
                }
            }
            residents.AsSpan().Slice(read,living-read).CopyTo(plans.AsSpan().Slice(write));
            households.AsSpan().Slice(oldUnit,ledgerCount-oldUnit).CopyTo(priorHouseholds.AsSpan().Slice(newUnit));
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
