using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using static System.Math;

namespace Haven
{
    // What Paris adds to the shared market. Its suburbs keep a separate
    // ledger, and commuters need seats on both trains before they can move.
    internal sealed partial class ParisRegion
    {
        internal override IEnumerable<MarketReport> Reports(){yield return sim.Market;yield return market;}
        internal override int Households=>CoreHouseholds+accountCount;
        internal override Household At(int i)=>i<CoreHouseholds?base.At(i):accounts[i-CoreHouseholds];
        internal override void Set(int i,Household h){
            if(i<CoreHouseholds)base.Set(i,h);else accounts[i-CoreHouseholds]=h;
        }
        internal override long AddressOf(int i)=>i<CoreHouseholds?base.AddressOf(i):places[accounts[i-CoreHouseholds].Home].key;
        internal override PropertyQuote QuoteAt(long address){
            if(address<0)return base.QuoteAt(address);
            if(!quotes.TryGetValue(address,out var q))return default;
            q.Start+=CoreHouseholds;return q;
        }
        internal override IEnumerable<long> Addresses(int founded){
            foreach(long key in base.Addresses(founded))yield return key;
            if((founded&2)!=0)yield break;
            var keys=new List<long>(quotes.Keys);keys.Sort();
            foreach(long key in keys)yield return key;
        }
        internal override int Sides=>3;
        internal override void ForClosed(Action<long,Household> each){
            foreach(var (key,home) in closedAccounts)each(key,home);
            closedAccounts.Clear();
        }
        internal override void ForArrived(Action<int> each){
            foreach(int i in arrivedAccounts)each(CoreHouseholds+i);
            arrivedAccounts.Clear();
        }
        internal override void Counted(int i,int owners){
            if(i<CoreHouseholds)base.Counted(i,owners);
            else{market.Owners+=owners;market.Renters-=owners;}
        }
        internal override void Retotal(int day){
            base.Retotal(day);
            market=Recount(market,CoreHouseholds,Households);
            if(day%30==0)prices[0]=market;
        }
        internal override IEnumerable<(long address,int days)> Sites(){
            foreach(var site in base.Sites())yield return site;
            for(int j=surveyCount;j<coreStart;j++)
                if(places[j].built&&places[j].kind==Kind.Homes&&places[j].homes>0)yield return (places[j].key,Left(j));
        }
        // ---- Building permits ------------------------------------------
        // Days of work that remain on a player's lot.
        int Left(int j)=>j<0||!places[j].built||places[j].homes==0?0:Max(0,sim.State.ParisSites[places[j].source].ready-calendar);
        internal override bool Building(long address,out int days){
            if(address<0)return base.Building(address,out days);
            days=Left(AddressIndex(address));return days>0;
        }
        internal override int Permit(long address,int days,int units){
            if(address<0)return base.Permit(address,days,units);
            int j=AddressIndex(address);
            if(j<0||days<Catalog.Duration(sim.State.ParisSites[places[j].source].building))return 0;
            int wait=Review(units,(uint)PriceSeed(address));
            Delay(address,wait);
            return wait;
        }
        internal override void Delay(long address,int days){
            if(address<0){base.Delay(address,days);return;}
            Change(address,(ref ParisSite s)=>s.ready+=days);
        }
        internal override void Vacate(long address,int days){
            if(address<0){base.Vacate(address,days);return;}
            Change(address,(ref ParisSite s)=>{s.ready=0;s.empty=calendar+days;});
        }
        delegate void SiteEdit(ref ParisSite site);
        // Copy on write, because a save may still read the old list. Moving a
        // date leaves every address in place, so the layout can stay.
        void Change(long address,SiteEdit edit){
            int j=AddressIndex(address);
            if(j<0||!places[j].built)return;
            var old=sim.State.ParisSites;var next=(ParisSite[])old.Clone();
            ref var site=ref next[places[j].source];
            edit(ref site);
            sim.State.ParisSites=next;
            if(old==previousSites&&site.empty==0)previousSites=next;
        }
        // Finished homes open, and builders come back to refused plots.
        void OpenSites(int day){
            var list=sim.State.ParisSites;
            for(int i=0;i<(list?.Length??0);i++){
                if(list[i].empty==0||day<list[i].empty)continue;
                if(list==sim.State.ParisSites)list=(ParisSite[])list.Clone();
                list[i].empty=0;list[i].ready=day+Catalog.Duration(list[i].building);
            }
            sim.State.ParisSites=list;
            foreach(int j in siteIndex.Values)
                if(places[j].rising&&!list[places[j].source].Rising(day)){layoutReady=false;break;}
            Layout(day);
        }
        internal override (bool school,bool clinic,int traffic) Nearby(long address){
            if(address<0)return base.Nearby(address);
            int j=AddressIndex(address);
            return j<0?default:(access[j-surveyCount].school>0,access[j-surveyCount].clinic>0,areas[places[j].hub].traffic);
        }
        internal override MarketReport LocalMarket(long address)=>address<0?sim.Market:market;
        internal override int Edition=>version;
        internal override bool Ready=>residentsReady;
        internal override int Zones=>hubs.Length+1;
        internal override int MarketZone(long key)=>HubFor(key)+1;
        internal override bool HasResident(int id)=>Residence(id)!=0;
        protected override FamilyBook Kin=>relatives;
        protected override NativeList<SocialBond> Bonds=>bonds;
        protected override int BookedTrip(int id){int n=PersonById(id);return n<0?-1:people[n].trip;}
        protected override bool MovedLately(int id)=>moves.TryGetValue(id,out var m)&&m.day>=0&&calendar-m.day<30;
        protected override void Moved()=>offersChanged=true;

        protected override Vector3 DoorOf(long key)=>key>0?places[AddressIndex(key)].point:base.DoorOf(key);
        protected override Tile Setting(long key,out bool school,out int jobs){
            if(key<0)return base.Setting(key,out school,out jobs);
            int j=AddressIndex(key);
            var tile=Building(j);
            school=Connected(j,Kind.School)>=0;jobs=LocalValue(j,ref tile).WorkDistance;
            return tile;
        }
        protected override bool Serviced(long key,out int beds,out int width){
            if(key<0)return base.Serviced(key,out beds,out width);
            beds=width=0;
            int j=AddressIndex(key);
            if(j<0||places[j].kind!=Kind.Homes||!places[j].Open)return false;
            beds=places[j].homes-places[j].residents;
            width=HousingJob.UnitSize(PriceSeed(key),Building(j));
            return true;
        }
        protected override void ListOutside(Action<long,int> add){
            for(int j=surveyCount;j<coreStart;j++)if(places[j].kind==Kind.Homes&&places[j].Open)add(places[j].key,0);
        }

        // Different itineraries can use the same stretch of track. Hold seats
        // on every segment until this household accepts or rejects the home.
        protected override void HoldSeats(MoveRound round,int trip,bool add){
            if(trip<0)return;
            if(add)round.trips.Add(trip);else round.trips.Remove(trip);
            foreach(var leg in bookings[trip].legs)
                for(int j=leg.from;j<leg.to;j++){
                    var key=(leg.train,j);
                    round.seats.TryGetValue(key,out int count);
                    round.seats[key]=count+(add?1:-1);
                }
        }
        protected override int Itinerary(long home,long work,MoveRound round=null){
            if(work==0)return -1;
            if(home<0&&work<0)return base.Itinerary(home,work,round);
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
                        if(train.calls[j].load+train.calls[j].unavailable+held>=train.Capacity){available=false;break;}
                    }
                    if(!available)break;
                }
                if(available)return trip;
            }
            return -2;
        }
        protected override int RideTime(int trip,Vector3 home,Vector3 work){
            var route=bookings[trip];var legs=route.legs;
            int mid=legs.Length/2;
            int ride=End(legs[mid-1])-Start(legs[0]);
            float walks=Vector2.Distance(new Vector2(home.x,home.z),hubs[route.home].point)+
                Vector2.Distance(new Vector2(work.x,work.z),hubs[route.work].point);
            return 3+Max(1,ride/60)+(int)(walks/84);
        }

        protected override House ReadHouse(long key){
            if(key<0)return base.ReadHouse(key);
            int j=AddressIndex(key);
            var house=new House{key=key,lot=j};
            var q=Quote(j);
            for(int k=q.Start;k<q.Start+q.Households;k++){
                var h=accounts[k];
                var u=new Dwelling(h.Members){account=h};house.units.Add(u);
                for(int m=h.FirstSlot;m<h.FirstSlot+h.Members;m++){
                    int n=places[j].first+m;
                    var c=Occupant(n);c.ParisName=people[n].name;c.Id=people[n].identity;
                    u.members.Add(c);
                }
            }
            return house;
        }
        // Repack only these addresses. Existing leases stay separate even if
        // a departing member leaves a gap in the middle of a large building.
        protected override void WriteOutside(House house){
            ref var a=ref places[house.lot];
            var q=quotes[house.key];
            if(accountCount+house.units.Count>accounts.Length)Array.Resize(ref accounts,accounts.Length+4096);
            // The old entries stay in the array until the next census. Empty them
            // so nobody is counted twice.
            Array.Clear(accounts,q.Start,q.Households);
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
        // A partner already in employment keeps their place even
        // if the new household changes the daily hiring order.
        protected override void KeepColleague(Dwelling home,int id,long to,int day){
            int n=PersonById(id);
            if(n<0||!people[n].Employed)return;
            int at=home.members.FindIndex(p=>p.Id==id);
            var host=home.members[at];
            var r=people[n];
            int seed=host.ParisName>0?host.ParisName:host.Id;
            if(host.Career.Field==Kind.Empty)host.Career.Assign(places[r.work].kind,host.Age,seed);
            host.ParisName=seed;host.ParisTier=host.IncomeTier;
            if(to<0)host.ParisTrip=r.trip+1;
            home.members[at]=host;
            moves[id]=new ParisMove{id=id,home=to,work=places[r.work].key,
                trip=r.trip+1,day=day,career=host.Career,tier=host.IncomeTier,name=seed};
        }
        protected override void Settle(ref Citizen person,long to,long work,int trip,int day){
            int name=person.ParisName>0?person.ParisName:person.Id;
            if(person.Career.Field==Kind.Empty&&work!=0){
                Kind kind=work<0?sim.Tiles[(int)(-work-1)].kind:places[AddressIndex(work)].kind;
                person.Career.Assign(kind,person.Age,name);
            }
            person.ParisName=name;person.ParisTier=person.IncomeTier;
            person.Work=work<0?(int)(-1-work):-1;
            person.ParisTrip=to<0?trip+1:0;
            person.RegionalJob=person.ParisTrip;
            moves[person.Id]=new ParisMove{id=person.Id,home=to,work=work,day=day,
                trip=trip+1,career=person.Career,name=name,tier=person.IncomeTier};
        }
    }
}
