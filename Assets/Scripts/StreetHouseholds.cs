using System;
using System.Collections.Generic;
using static System.Math;
using static Haven.Grid;

namespace Haven
{
    [Serializable] internal struct DoorReading
    {
        public int person,home,unit,owner,debt,loan,cash,equity,afterRent,budget,members,reachable,affordable;
        public bool owns,displaced,unknown;
        public string tenure=>unknown?"Untraced":person==0?"Vacant":displaced?"Temporary":owns?"Owner":"Tenant";
        public string Change(DoorReading now){
            if(now.unknown)return "Untraced";
            if(person==0)return now.person==0?"Still vacant":"Now occupied";
            if(now.displaced)return now.reachable==0?"No vacancy":now.affordable==0?"Beyond budget*":"Displaced";
            if(now.home==home&&now.unit==unit)return "Stayed";
            bool local=Abs(now.home%N-home%N)+Abs(now.home/N-home/N)<=14;
            if(local)return "Moved nearby";
            return now.affordable==0&&now.reachable>0?"Beyond budget*":"Moved away";
        }
    }

    public sealed partial class CitySim
    {
        // Compare against the original block, even after a family moves.
        internal DoorReading[] ReadDoors(int lot,DoorReading[] previous=null){
            var offers=new List<(int price,int units)>();
            int supply=0;
            for(int i=0;i<BuildingCount;i++){
                int at=BuildingId(i);var t=Tiles[at];
                if(t.kind!=Kind.Homes||t.build>0||!t.connected||!t.water||!t.power||
                   t.group==0||t.group!=Tiles[lot].group||Journey.Blocks(at,lot,size)>14)continue;
                var q=Property(at);
                int empty=Max(0,q.Units-q.Households-q.ExtraUnits+q.Displaced);
                if(empty>0&&q.Rent>0){offers.Add((q.Rent,empty));supply+=empty;}
            }
            DoorReading Read(int home,int unit,Household h,bool occupied){
                long flat=Flat.Key(-1L-home,unit-1);
                var r=new DoorReading{unit=unit,home=home,reachable=supply};
                if(unit>0&&Book!=null){
                    r.owner=Book.Owner(flat);
                    if(Book.titles.TryGetValue(flat,out var title)){r.debt=title.debt;r.loan=title.loan;}
                }
                if(!occupied)return r;
                r.person=h.Lead;r.members=h.Members;r.cash=h.Cash;r.owns=h.Owner;r.displaced=h.Homeless;
                r.equity=h.Equity;r.afterRent=h.NetIncome+h.Aid-h.Housing;r.budget=h.Balance+h.Housing;
                if(h.Owner){r.debt=h.Debt;r.loan=h.Loan;r.owner=h.Lead;}
                foreach(var offer in offers)if(offer.price<=r.budget)r.affordable+=offer.units;
                return r;
            }
            var result=new List<DoorReading>();
            if(previous==null){
                var q=Property(lot);var taken=new HashSet<int>();
                for(int i=0;i<q.Households&&q.Start+i<ledgerCount;i++){
                    var h=households[q.Start+i];
                    if(h.Home!=lot)continue;
                    result.Add(Read(lot,h.Unit,h,true));
                    if(!h.Homeless)for(int u=h.Unit;u<=h.Unit+h.ExtraUnits;u++)taken.Add(u);
                }
                for(int i=1;i<=Min(q.Units,Flat.Room);i++)if(!taken.Contains(i))result.Add(Read(lot,i,default,false));
            }else foreach(var old in previous){
                if(old.person==0){
                    var key=Flat.Key(-1L-lot,old.unit-1);
                    if(Tiles[lot].kind!=Kind.Homes||old.unit>Property(lot).Units)result.Add(new DoorReading{unknown=true});
                    else if(Book!=null&&Book.Occupant(key,out var next))result.Add(Read(lot,old.unit,next,true));
                    else result.Add(Read(lot,old.unit,default,false));
                }else if(TryCitizen(old.person,out var c)&&TryHousehold(c,out var h)){
                    var r=Read(h.Home,h.Unit,h,true);r.person=old.person;result.Add(r);
                }else result.Add(new DoorReading{unknown=true});
            }
            return result.ToArray();
        }
        internal bool FindDoor(int person,out int lot,out int slot){
            lot=slot=-1;
            if(!TryCitizen(person,out var c))return false;
            lot=c.Home;
            for(int i=0;TryResident(lot,i,out var who);i++)if(who.Id==person){slot=i;return true;}
            return false;
        }
    }

    public sealed partial class Mayor
    {
        void LogNeighbourhood(int id,string question,DoorReading[] households=null,int monthly=0){
            var point=ObserveDecision(id);
            decisions.Insert(0,new Decision{key=++nextReview,lot=id,day=wallet.Day,use=tiles[id].kind,
                question=question,count=1,start=point,monthly=monthly,doors=households});
            if(decisions.Count>256)decisions.RemoveRange(256,decisions.Count-256);
            paperDate=-1;cityEdits++;
        }
        void ReadResidents(Decision d,int day){
            if(d.doors==null||d.doors.Length==0||d.closedDay!=0||day<=d.day||day%30!=0)return;
            d.results=sim.ReadDoors(d.lot,d.doors);d.closedDay=day;
        }
        // Run the normal permit and geometry checks against a disposable
        // draft. Opening the report must not watch, edit or buy a title.
        (Tile plan,int cost,string error,Permit permit) ReplacementOffer(int lot){
            var old=tiles[lot];
            var saved=(revisionId,revisionBase,revisionRules,revisionUse,division);
            try{
                revisionId=lot;revisionBase=old;revisionUse=Kind.Shops;division=0;
                revisionRules=old.rules.Planned?old.rules:LotRules.Preset(1);
                if(!old.rules.Planned)revisionRules.maxFloors=(byte)Max(3,old.wings.Tallest);
                var t=RevisedPlan(old);
                string issue=Viability.Protected(old)||Architecture.RegionalHome(old,Bay.World)?"Protected architecture":RevisionProblem(old,t);
                return (t,RevisionCost(old,t),issue,issue==null?sim.Replacement(lot,lot,old.group,t,out _):Permit.Review);
            }finally{(revisionId,revisionBase,revisionRules,revisionUse,division)=saved;}
        }
    }
}
