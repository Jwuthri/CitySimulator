using System;
using System.Collections.Generic;
using Unity.Collections;
using static System.Math;

namespace Haven
{
    internal partial class HousingMarket
    {
        internal sealed class Dwelling {
            internal Household account;
            internal readonly List<Citizen> members;
            // Most families have at most three members. A record is large, so an
            // empty list would grow straight to four.
            internal Dwelling(int size=3){members=new List<Citizen>(size);}
            internal int Find(int id){
                for(int k=0;k<members.Count;k++)if(members[k].Id==id)return k;
                return -1;
            }
        }
        internal sealed class House {
            internal int lot;
            internal long key;
            internal readonly List<Dwelling> units=new();
            internal int Count {get{int n=0;foreach(var u in units)n+=u.members.Count;return n;}}
            internal Dwelling With(int id){
                foreach(var u in units)if(u.Find(id)>=0)return u;
                return null;
            }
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
            foreach(var m in choices){
                Book.MovingBill(m.FromFlat,m.id,m.fee,m.paid);
                var from=Edit(m.from);var to=Edit(m.to);
                var src=from.With(m.id);
                Dwelling dst;
                if(m.Whole){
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
            PublishTrades();
            foreach(var h in edits.Values)if(h.key<0)core.Add(h);else WriteOutside(h);
            if(core.Count>0)sim.Rehouse(core);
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
            bool Plan(int id,bool together,bool central,bool whole=false,bool buy=false){
                if(id==0||round.used.Contains(FlatOf(id)))return false;
                if(!SearchMove(id,together,central,whole,buy,round,out var offer,out _,whole))return false;
                Take(round,offer);
                if(offer.Buy||offer.oldPrice>0){
                    HoldParty(offer,round,false);active.Add(Post(offer,day,false));
                }else choices.Add(offer);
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
            void Consider(in Household h){
                // Six tenant families in a thousand ask their landlord to sell
                // each week. No empty home is needed for that.
                if(!h.Owner&&Geo.Hash((uint)h.Lead^week)%1000<6&&BuyOwn(h.Lead,h,round,day,active))return;
                if(h.Members<2&&!h.Homeless)return;
                uint seed=Geo.Hash((uint)h.Id);
                if(!h.Homeless&&seed%156!=day/7%156)return;
                int id=h.Lead;
                if(!Person(id,out var lead,out _)||round.used.Contains(FlatOf(id)))return;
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
            // Most of the city does not move this week. Read those accounts in
            // place instead of copying each one.
            var core=Core;
            for(int k=0,all=Households;k<all;k++)if(k<core.Length)Consider(core[k]);else Consider(At(k));
            return FinishMarket(day,active,choices,boughtLease,round);
        }
    }

    public sealed partial class CitySim
    {
        internal bool MoveBusy=>dayQueued;
        internal Household AccountAt(int i)=>households[i];
        internal ReadOnlySpan<Household> Ledger=>households.AsReadOnlySpan().Slice(0,ledgerCount);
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
            foreach(var house in edits){
                int lot=house.lot,at=sites[lot].Start;
                var q=propertyQuotes[lot];
                residents.AsSpan().Slice(read,at-read).CopyTo(plans.AsSpan().Slice(write));
                households.AsSpan().Slice(oldUnit,q.Start-oldUnit).CopyTo(priorHouseholds.AsSpan().Slice(newUnit));
                write+=at-read;newUnit+=q.Start-oldUnit;
                read=at+Tiles[lot].people;oldUnit=q.Start+q.Households;
                var t=Tiles[lot];t.people=house.Count;ChangeHome(lot,t);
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
