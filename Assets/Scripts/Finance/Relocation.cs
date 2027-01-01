using System;
using Unity.Collections;
using Unity.Mathematics;

namespace Haven
{
    public struct MoveOffer
    {
        public int Home, Destination, Household, Members, Rent, Fee, Proceeds, Distance, Cash, Arrears;
        public bool Recovery;
        internal int InsertSlot, InsertUnit;
    }

    public sealed partial class CitySim
    {
        // Search only on request. Offers reference real, vacant dwelling units.
        // The last unit may be occupied by a smaller family, never by two leases.
        bool Vacancy(Household h,int lot,out MoveOffer offer)
        {
            offer=default;
            if(lot==h.Home || (uint)lot>=(uint)map.Length)return false;
            var tile=map[lot];
            if(tile.condition.damage>0||tile.kind!=Kind.Homes || tile.lotParent!=0 || tile.level<=0 || tile.build!=0 ||
                !tile.connected || !tile.power || !tile.water)return false;
            if(tile.group!=map[h.Home].group && h.Workers!=0)return false;
            var q=propertyQuotes[lot];
            if(q.Rent<=0 || q.Households+q.ExtraUnits>=q.Units || Room(lot)<h.Members)return false;
            int width=HousingJob.UnitSize(lot,tile);
            if(h.Members>width)return false;
            int tail=tile.people%width;
            // Insert a full family before a partial last unit. Its occupants
            // keep their IDs, accounts and order. Leave smaller parties intact.
            if(tail>0 && h.Members!=width)return false;
            int proceeds=h.Owner?h.Price*97/100-h.Debt:0;
            int fee=h.Homeless?0:160+45*h.Members;
            int available=h.Savings+proceeds-fee;
            if(available<0)return false;
            int rent=q.Rent;
            int aid=State.HousingAid&&h.NetIncome<5000?math.clamp(rent-h.NetIncome*3/10,0,450):0;
            if(h.NetIncome+aid<h.Essentials+h.Transport+rent)return false;
            int paid=math.min(available,h.Arrears);
            offer=new MoveOffer{
                Home=h.Home,Destination=lot,Household=h.Id,Members=h.Members,Rent=rent,
                Fee=fee,Proceeds=proceeds,Distance=Journey.Blocks(h.Home,lot,size),
                Cash=available-paid,Arrears=h.Arrears-paid,Recovery=h.Homeless,
                InsertUnit=tile.people/width,InsertSlot=tile.people-tail
            };
            return true;
        }

        public int FindVacancies(int residentId,MoveOffer[] results,bool nearest=false)
        {
            if(results==null || results.Length==0 || dayQueued || !TryCitizen(residentId,out var person)
                || !TryHousehold(person,out var h))return 0;
            int found=0;
            for(int i=0;i<counts[4];i++){
                if(!Vacancy(h,buildings[i],out var offer))continue;
                int j=0;
                while(j<found){
                    var other=results[j];
                    if(nearest ? offer.Distance<other.Distance || offer.Distance==other.Distance&&offer.Rent<other.Rent :
                        offer.Rent<other.Rent || offer.Rent==other.Rent&&offer.Distance<other.Distance)break;
                    j++;
                }
                if(j>=results.Length)continue;
                for(int k=math.min(results.Length-1,found);k>j;k--)results[k]=results[k-1];
                results[j]=offer;
                found=math.min(found+1,results.Length);
            }
            return found;
        }

        public bool Relocate(int residentId,MoveOffer accepted)
        {
            if(dayQueued || !TryCitizen(residentId,out var person) || !TryHousehold(person,out var h)
                || !Vacancy(h,accepted.Destination,out var offer) || !offer.Equals(accepted))return false;
            int old=h.Home,lot=offer.Destination,n=h.Members;
            var origin=propertyQuotes[old];
            var target=propertyQuotes[lot];
            int source=origin.Start;
            while(source<origin.Start+origin.Households&&households[source].FirstSlot!=h.FirstSlot)source++;
            if(source>=ledgerCount || households[source].Id!=h.Id)return false;
            int from=sites[old].Start+h.FirstSlot,to=sites[lot].Start+offer.InsertSlot;
            int insert=target.Start+offer.InsertUnit;
            // The idle plan buffer holds only the moving family. Span.CopyTo
            // safely handles overlap when moving either way in address order.
            var roster=residents.AsSpan();
            var moving=plans.AsSpan().Slice(0,n);
            roster.Slice(from,n).CopyTo(moving);
            for(int i=0;i<n;i++)moving[i].Home=lot;
            if(to>from){
                roster.Slice(from+n,to-from-n).CopyTo(roster.Slice(from));
                to-=n;
            }else roster.Slice(to,from-to).CopyTo(roster.Slice(to+n));
            moving.CopyTo(roster.Slice(to));

            var accounts=households.AsSpan();
            for(int i=source+1;i<origin.Start+origin.Households;i++)accounts[i].FirstSlot-=n;
            for(int i=insert;i<target.Start+target.Households;i++)accounts[i].FirstSlot+=n;
            if(insert>source){
                accounts.Slice(source+1,insert-source-1).CopyTo(accounts.Slice(source));
                insert--;
            }else accounts.Slice(insert,source-insert).CopyTo(accounts.Slice(insert+1));

            if(h.Owner&&h.Unit>0){
                // A quick sale. The building's company buys the flat today.
                int fees=h.Price-h.Price*97/100;
                Book.Transfer(Flat.Key(-1L-old,h.Unit-1),1+h.ExtraUnits,h.Lead,HousingMarket.Freeholder(-1L-old),
                    h.Price,default,h.Debt,h.Loan,fees,State.Day,DeedKind.Sale,false);
            }
            Book.MovingBill(h.Unit>0?Flat.Key(-1L-old,h.Unit-1):0,h.Lead,offer.Fee,h.Arrears-offer.Arrears);
            h.Unit=h.Loan=h.Renewed=0;
            h.Trend=default;
            h.Home=lot;h.FirstSlot=offer.InsertSlot;
            h.Savings=offer.Cash;h.Arrears=offer.Arrears;
            h.Tenure=h.Missed=0;h.Debt=h.Mortgage=h.ExtraUnits=0;
            h.AgreedRent=offer.Rent;h.MonthsLeft=12;
            accounts[insert]=h;
            Tiles[old].people-=n;Tiles[lot].people+=n;
            State.PublishMoves(new System.Collections.Generic.List<MovingDay>{
                Homes.Appointment(h.Lead,n,-1L-old,-1L-lot,State.Day)
            },State.Day);
            Refresh();
            return true;
        }
    }
}
