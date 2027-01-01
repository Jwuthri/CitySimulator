using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using static System.Math;

namespace Haven
{
    public sealed partial class CityState
    {
        // Resident and day of each recent move, so nobody moves every week.
        public int[] HousingRecent;
    }

    public sealed partial class CitySim
    {
        internal ParisRegion Region;
        HousingMarket gridMarket;
        // One market per city. Paris swaps in the version that knows suburbs.
        internal HousingMarket Homes=>Region!=null?Region:gridMarket;
        internal int LedgerCount=>ledgerCount;
        internal int Size=>size;
        // Free beds that the building can keep filled. Where people are leaving,
        // whoever moves in today is gone tomorrow.
        internal int Room(int lot)=>
            DevelopmentJob.Keeps(Tiles[lot],sites[lot].BaseMood+UnrestAt(lot),stress[lot])-Tiles[lot].people;
        // The building's average follows, as a reload would count it.
        internal void SetAccount(int i,Household h){
            bool sameStress=households[i].Stress==h.Stress;
            households[i]=h;
            // Touch posts financial changes for every owner at settlement.
            // An unchanged contribution leaves the building average intact.
            if(sameStress)return;
            var q=propertyQuotes[h.Home];
            int sum=0,old=q.Stress;
            for(int k=q.Start;k<q.Start+q.Households;k++)sum+=households[k].Stress;
            q.Stress=sum/Max(1,q.Households);
            propertyQuotes[h.Home]=q;
            stress[h.Home]+=q.Stress/8-old/8;
        }
        internal void CountOwners(int owners){
            if(dayQueued){ownershipDelta+=owners;return;}
            var m=Market;m.Owners+=owners;m.Renters-=owners;Market=m;
        }
        internal void Retotal(MarketReport m,int day){
            int aid=m.AidPaid+m.Benefits-Market.AidPaid-Market.Benefits;
            operating.Policies+=aid;operating.Expenses+=aid;operating.Net-=aid;
            Market=m;
            if(day%30==0)history[0]=m;
        }
        // Stop work on a site for a while.
        internal void Delay(int lot,int days){
            var t=map[lot];t.build+=days;ChangeHome(lot,t);
        }
        // Plans that fail leave open land. The negative age counts the days
        // until another builder may apply.
        internal void Vacate(int lot,int days){
            var t=map[lot];t.level=t.build=t.people=t.distress=0;t.age=-days;ChangeHome(lot,t);
        }
        internal FamilyBook Relatives=>families;
        internal NativeList<SocialBond> Ties=>bonds;
        internal int PartnerOf(int id){
            var f=families.Member(id);
            if(f.Spouse!=0)return f.Spouse;
            if(contacts.IsCreated&&socialIndex.TryGetValue(id,out int n)){
                var links=contacts[n];
                for(int k=0;k<4&&links[k]!=0;k++){
                    var b=bonds[links[k]-1];
                    if(b.Partner)return b.Other(id);
                }
            }
            return 0;
        }
    }

    // The part of the market that every city shares. Homes are addressed by
    // permanent keys. This base class serves the street grid by itself, and
    // ParisRegion overrides the lookups that also reach its suburbs.
    internal partial class HousingMarket
    {
        protected readonly CitySim sim;
        internal HousingMarket(CitySim sim){this.sim=sim;French=this is ParisRegion;}
        HousingBook Book=>sim.Book;
        int Today=>sim.State.Day;

        // Accounts of the grid come first, followed by the suburbs.
        internal int CoreHouseholds=>sim.LedgerCount;
        internal virtual int Households=>CoreHouseholds;
        internal virtual Household At(int i)=>sim.AccountAt(i);
        internal virtual void Set(int i,Household h)=>sim.SetAccount(i,h);
        internal virtual long AddressOf(int i)=>-1L-sim.AccountAt(i).Home;
        internal virtual PropertyQuote QuoteAt(long address)=>sim.Property((int)(-1-address));
        internal bool Range(long address,out int first,out int count){
            var q=QuoteAt(address);first=q.Start;count=q.Households;
            return count>0;
        }
        internal virtual IEnumerable<MarketReport> Reports(){yield return sim.Market;}
        internal virtual int Units(long address)=>QuoteAt(address).Units;
        internal virtual IEnumerable<long> Addresses(int founded){
            if((founded&1)!=0)yield break;
            for(int i=0;i<sim.BuildingCount;i++){
                int lot=sim.BuildingId(i);
                if(sim.Tiles[lot].kind==Kind.Homes)yield return -1L-lot;
            }
        }
        // Bit one is the grid, bit two the suburbs.
        internal virtual int Sides=>1;
        internal bool Unfounded(int founded)=>(founded&Sides)!=Sides;
        internal virtual void ForClosed(Action<long,Household> each){}
        internal virtual void ForArrived(Action<int> each){}
        // Building sites with the days of work that remain.
        internal virtual IEnumerable<(long address,int days)> Sites(){
            for(int i=0;i<sim.BuildingCount;i++){
                int lot=sim.BuildingId(i);
                if(sim.Tiles[lot].kind==Kind.Homes&&sim.Tiles[lot].lotParent==0&&sim.Tiles[lot].build>0)
                    yield return (-1L-lot,sim.Tiles[lot].build);
            }
        }
        internal virtual bool Building(long address,out int days){
            days=address<0?sim.Tiles[(int)(-1-address)].build:0;
            return days>0&&sim.Tiles[(int)(-1-address)].kind==Kind.Homes;
        }
        // Days until the city decides on the plans. Nobody breaks ground before
        // that. Sites already under way in an old save keep their schedule.
        internal virtual int Permit(long address,int days,int units){
            int lot=(int)(-1-address);
            if(address>=0||days<Catalog.Duration(sim.Tiles[lot]))return 0;
            int wait=Review(units,(uint)lot);
            sim.Delay(lot,wait);
            return wait;
        }
        protected static int Review(int units,uint seed)=>2+Min(4,units/12)+(int)(Geo.Hash(seed)%3);
        // What the plans page shows about the area around a site.
        internal virtual (bool school,bool clinic,int traffic) Nearby(long address){
            ref var t=ref sim.Tiles[(int)(-1-address)];return (t.education,t.health,t.traffic);
        }
        internal virtual MarketReport LocalMarket(long address)=>sim.Market;
        internal void Relist()=>listingVersion=-1;
        // An empty company flat in the same area that fits the family.
        internal bool Spare(long flat,int beds,out long stay,out int rent){
            stay=0;rent=0;
            ListHomes();
            long address=Flat.Address(flat);
            int zone=MarketZone(address);
            foreach(var area in address<0?innerHomes:outerHomes){
                if(area.largest<beds||MarketZone(area.homes[0].key)!=zone)continue;
                foreach(var v in area.homes){
                    if(v.owner>=0||v.width<beds||v.beds<beds||Book.Closed(v.Key)||BusyFlat(v.Key)||Lived(v.Key))continue;
                    stay=v.Key;rent=Flat.Worth(v.rent,v.quality);return true;
                }
            }
            return false;
        }
        bool Lived(long flat){
            if(!Range(Flat.Address(flat),out int first,out int count))return false;
            int unit=Flat.Unit(flat);
            for(int k=first;k<first+count;k++){var h=At(k);if(h.Unit-1<=unit&&unit<h.Unit+h.ExtraUnits)return true;}
            return false;
        }
        internal virtual void Vacate(long address,int days){if(address<0)sim.Vacate((int)(-1-address),days);}
        internal virtual void Delay(long address,int days){if(address<0)sim.Delay((int)(-1-address),days);}
        // Recount the report after the book changed accounts, so a reloaded
        // city publishes exactly the same figures.
        internal MarketReport RecountCore()=>Recount(sim.Market,0,CoreHouseholds);
        internal virtual void Retotal(int day)=>sim.Retotal(RecountCore(),day);
        struct Tally {
            internal int owners,insecure,homeless,burdened,assisted,negotiated;
            internal long gross,balance,savings,equity,burden,support,granted,benefits;
        }
        // Accounts are only read here, so ranges of them are counted side by
        // side. This can run on a background thread, where no job can start.
        protected MarketReport Recount(MarketReport m,int from,int to){
            var sum=new Tally();
            var job=new HousingJob{HousingAid=sim.State.HousingAid};
            const int Block=4096;
            var gate=new object();
            System.Threading.Tasks.Parallel.For(0,(to-from+Block-1)/Block,()=>new Tally(),(block,_,t)=>{
                int first=from+block*Block,last=Min(to,first+Block);
                for(int i=first;i<last;i++){
                    var h=At(i);
                    int aid=job.Reassess(ref h);
                    if(h.Insecure)t.insecure++;
                    if(h.Homeless)t.homeless++;
                    if(h.AgreedRent>0&&h.AgreedRent<QuoteAt(AddressOf(i)).Rent*(1+h.ExtraUnits))t.negotiated++;
                    if(aid>0)t.assisted++;
                    if(h.Burden>30)t.burdened++;
                    if(h.Owner)t.owners++;
                    t.support+=aid;t.granted+=h.Aid;t.benefits+=h.Benefit;t.gross+=h.Income;t.balance+=h.Balance;t.savings+=h.Savings;t.equity+=h.Equity;t.burden+=h.Burden;
                }
                return t;
            },t=>{lock(gate){
                sum.owners+=t.owners;sum.insecure+=t.insecure;sum.homeless+=t.homeless;
                sum.burdened+=t.burdened;sum.assisted+=t.assisted;sum.negotiated+=t.negotiated;
                sum.gross+=t.gross;sum.balance+=t.balance;sum.savings+=t.savings;
                sum.equity+=t.equity;sum.burden+=t.burden;sum.support+=t.support;sum.granted+=t.granted;sum.benefits+=t.benefits;
            }});
            m.Owners=sum.owners;m.Insecure=sum.insecure;m.Homeless=sum.homeless;
            m.Burdened=sum.burdened;m.Assisted=sum.assisted;m.Negotiated=sum.negotiated;
            int occupied=Max(1,to-from);
            m.Renters=to-from-m.Owners-m.Homeless;
            m.AverageIncome=(int)(sum.gross/occupied);m.AverageSavings=(int)(sum.savings/occupied);
            m.AverageBalance=(int)(sum.balance/occupied);m.AverageEquity=(int)(sum.equity/Max(1,m.Owners));
            m.AverageBurden=(int)(sum.burden/occupied);
            m.AidCost=(int)((sum.support+249)/250);m.AidPaid=(int)((sum.granted+249)/250);
            m.Benefits=(int)((sum.benefits+249)/250);
            return m;
        }
        internal virtual void Counted(int i,int owners){
            sim.CountOwners(owners);
        }

        internal virtual int Edition=>sim.Revision;
        internal virtual bool Ready=>true;
        internal virtual int Zones{get{int w=(sim.Size+31)/32;return 1+w*w;}}
        internal virtual int MarketZone(long key){
            int lot=(int)(-1-key),w=(sim.Size+31)/32;
            return key<0?1+lot%sim.Size/32+lot/sim.Size/32*w:0;
        }
        internal virtual string AddressLabel(long key){
            int lot=(int)(-1-key);
            return "Block "+(lot%sim.Size+1)+" · "+(lot/sim.Size+1);
        }
        protected virtual Vector3 DoorOf(long key){
            int lot=(int)(-1-key);
            return Grid.Pos(lot%sim.Size,lot/sim.Size);
        }
        protected virtual Tile Setting(long key,out bool school,out int jobs){
            int lot=(int)(-1-key);
            school=sim.Tiles[lot].education;jobs=sim.JobDistance(lot);
            return sim.Tiles[lot];
        }
        // Road districts connect the grid. Itineraries exist only in Paris.
        protected virtual int Itinerary(long home,long work,MoveRound round=null)=>
            work==0||sim.Tiles[(int)(-1-home)].group==sim.Tiles[(int)(-1-work)].group?-1:-2;
        protected virtual int RideTime(int trip,Vector3 home,Vector3 work)=>0;
        protected virtual void HoldSeats(MoveRound round,int trip,bool add){}

        internal virtual bool HasResident(int id)=>sim.TryCitizen(id,out _);
        internal virtual long Residence(int id)=>sim.TryCitizen(id,out var c)?-1L-c.Home:0;
        internal virtual long Workplace(int id)=>sim.TryCitizen(id,out var c)&&c.Work>=0?-1L-c.Work:0;
        internal virtual bool Person(int id,out Citizen c,out Household h){
            h=default;return sim.TryCitizen(id,out c)&&sim.TryHousehold(c,out h);
        }
        protected virtual int Member(long key,int slot)=>sim.TryResident((int)(-1-key),slot,out var c)?c.Id:0;
        protected virtual int Partner(int id)=>sim.PartnerOf(id);
        protected virtual FamilyBook Kin=>sim.Relatives;
        protected virtual NativeList<SocialBond> Bonds=>sim.Ties;
        protected virtual int BookedTrip(int id)=>-1;

        // Flats a building can let, with the beds that are really free.
        protected virtual bool Serviced(long key,out int beds,out int width){
            int lot=(int)(-1-key);
            ref var t=ref sim.Tiles[lot];
            beds=width=0;
            if(t.condition.damage>0||t.kind!=Kind.Homes||t.lotParent!=0||!t.connected||!t.water||!t.power||t.level<=0||t.build!=0)return false;
            beds=sim.Room(lot);width=HousingJob.UnitSize(lot,t);
            return true;
        }
        protected virtual void ListOutside(Action<long,int> add){}

        // A move keeps the career, employer and name of everyone involved.
        protected virtual void Settle(ref Citizen person,long to,long work,int trip,int day)=>
            recent[person.Id]=day;
        protected virtual House ReadHouse(long key){
            int lot=(int)(-key-1);
            var house=new House{key=key,lot=lot};
            Range(key,out int first,out int count);
            int start=sim.RosterStart(lot);
            for(int k=first;k<first+count;k++){
                var h=sim.AccountAt(k);
                house.units.Add(new Dwelling(sim,start+h.FirstSlot,h.Members){account=h});
            }
            return house;
        }
        protected virtual void WriteOutside(House house){}
        protected virtual void KeepColleague(Dwelling home,int id,long to,int day){}
        protected virtual void Moved(){}

        readonly Dictionary<int,int> recent=new();
        protected virtual bool MovedLately(int id)=>recent.TryGetValue(id,out int day)&&Today-day<30;
        static MoveMotive Motive(Household h,Citizen c,int adults){
            if(h.Homeless)return MoveMotive.Displaced;
            if(h.Insecure||h.Arrears>0||h.Balance<0&&h.Savings<3*h.Housing)return MoveMotive.Hardship;
            if(h.ExtraUnits>0||h.Members-adults>1)return MoveMotive.Growing;
            if(!h.Owner&&h.MonthsLeft<=2)return MoveMotive.LeaseEnding;
            if(c.Commute>45)return MoveMotive.Commute;
            if(!h.Owner)return MoveMotive.FirstHome;
            return h.Members<=2&&c.Age>=62?MoveMotive.Downsize:MoveMotive.Upgrade;
        }
        internal void SaveRecent(CityState state){
            var list=new List<int>();
            var ids=new List<int>(recent.Keys);ids.Sort();
            foreach(int id in ids){
                if(state.Day-recent[id]>=30){recent.Remove(id);continue;}
                list.Add(id);list.Add(recent[id]);
            }
            state.HousingRecent=list.ToArray();
        }
        internal void LoadRecent(){
            var list=sim.State.HousingRecent;
            for(int i=0;i+1<(list?.Length??0);i+=2)recent[list[i]]=list[i+1];
            sim.State.HousingRecent=null;
        }

        internal bool ShareHome(int id,int other)=>
            other>0&&Residence(id)!=0&&Residence(id)==Residence(other)&&Person(id,out _,out var a)&&
                Person(other,out _,out var b)&&a.FirstSlot==b.FirstSlot;
        internal int Apart(int id){
            int partner=Partner(id);
            return partner!=0&&!ShareHome(id,partner)?partner:0;
        }
        internal bool Offer(int id,bool together,bool central,out MoveChoice result,out string reason)=>
            SearchMove(id,together,central,false,false,null,out result,out reason);
        internal bool HouseholdOffer(int id,bool central,bool buy,out MoveChoice result,out string reason,int adjustment=0)=>
            SearchMove(id,false,central,true,buy,null,out result,out reason,false,adjustment);

        // Current account by resident, and the flat that household occupies.
        internal int Locate(int id){
            if(id<=0||!Person(id,out _,out var h)||!Range(Residence(id),out int first,out int count))return -1;
            for(int i=first;i<first+count;i++)if(At(i).FirstSlot==h.FirstSlot)return i;
            return -1;
        }
        internal long FlatOf(int id)=>Person(id,out _,out var h)&&h.Unit>0?Flat.Key(Residence(id),h.Unit-1):0;

        internal struct MoveChoice {
            internal int id,partner,trip,share,arrears,sale,fee,rent,revision;
            internal long from,to,work;
            // Flat numbers plus one, as in the household record.
            internal int fromUnit,toUnit,landlord;
            internal MemberTrip[] family;
            internal MoveChoice[] buyer;
            internal ParisDeal listing,purchase;
            internal int adjustment;
            internal int commute,score,compared;
            internal bool school;
            internal MoveMotive motive;
            internal Household settled;
            internal int paid,oldPrice,oldDebt,oldLoan;
            internal long FromFlat=>Flat.Key(from,Max(0,fromUnit-1));
            internal long ToFlat=>Flat.Key(to,Max(0,toUnit-1));
            internal bool Whole=>family!=null;
            internal bool Buy=>Whole&&settled.Owner;
            internal int Count=>family?.Length??1;
            internal bool SameOffer(MoveChoice b){
                if((buyer==null)!=(b.buyer==null)||buyer!=null&&!buyer[0].SameOffer(b.buyer[0]))return false;
                var a=this;a.buyer=b.buyer=null;
                if(a.listing.Count!=b.listing.Count)return false;
                for(int i=0;i<a.listing.Count;i++)if(!a.listing.At(i).Equals(b.listing.At(i)))return false;
                a.listing.offers=b.listing.offers=null;
                if(!Whole)return a.Equals(b);
                if(!b.Whole||Count!=b.Count)return false;
                for(int i=0;i<Count;i++)if(!family[i].Equals(b.family[i]))return false;
                a.family=b.family=null;
                return a.Equals(b);
            }
            internal bool Together=>partner>0;
            internal int Cash=>share+sale-fee;
        }
    }

    // Why a household looks for another home. Stored on every listing.
    internal enum MoveMotive : byte {
        None, Displaced, Hardship, Growing, Commute, LeaseEnding, FirstHome, Upgrade, Downsize,
        Separation, Partner, LeavingHome, Vacancy, Estate, Repossession, NewBuild, Investment
    }
}
