using System;

namespace Haven
{
    public sealed partial class CitySim
    {
        // One settlement per new incident loss, between simulation days.
        internal int ParisInsure(int lot,int loss){
            if(loss<=0||(uint)lot>=(uint)Tiles.Length)return 0;
            lot=Footprint.Owner(Tiles,lot);
            if((uint)lot>=(uint)Tiles.Length)return 0;
            var t=Tiles[lot];
            if(!t.mapped||t.kind!=Kind.Homes||t.level<=0||t.build>0)return 0;
            if(dayQueued)throw new InvalidOperationException("Finish the active day before settling Paris property losses");
            return Book.ParisRepair(-1L-lot,loss);
        }

        // Mutates a disposable playable city. Run after the housing census.
        internal void CheckParisInsurance(Action<bool,string> check){
            for(int i=0;i<BuildingCount;i++){
                int lot=BuildingId(i);
                var t=Tiles[lot];
                if(t.mapped&&t.kind==Kind.Homes&&t.level>0&&t.build<=0&&Property(lot).Households>0&&Property(lot).Units>0){
                    Book.CheckParisRepair(lot,check);
                    return;
                }
            }
            check(false,"No occupied mapped Paris home for insurance check");
        }
    }

    internal sealed partial class HousingBook
    {
        internal int ParisRepair(long address,int loss){
            if(Market.Units(address)<=0)return 0;
            Occupancy(address,out int units);
            // The policy covers 90%, rounded down. Like Mishap, the mutual
            // honors claims even before the first monthly premium collection.
            int paid=(int)(9L*loss/10),deductible=loss-paid;
            long first=Flat.Key(address,0);
            int builder=BuilderFor(first);
            Pay(Insurer,builder,paid);
            if(paid>0)State.HousingClaims++;

            // Split common repairs by unit. Joined leases use the title at
            // their first slot, as in monthly settlement. Never bill tenants.
            for(int u=0;u<units;){
                int i=occupants[u];
                var h=i<0?default:Market.At(i);
                int end=Math.Min(units,u+1+h.ExtraUnits);
                int share=(end-u)*(deductible/units)+Math.Clamp(deductible%units-u,0,end-u);
                if(share>0){
                    int owner=h.Owner?h.Lead:Landlord(first+u);
                    Credit(owner,-share);
                    if(owner<0)Org(owner).costs+=share;
                    Org(builder).cash+=share;
                }
                u=end;
            }
            return paid;
        }

        internal void CheckParisRepair(int lot,Action<bool,string> check){
            const int loss=12003;
            long before=Worth(),insurer=Org(Insurer).cash;
            int claims=State.HousingClaims,money=State.Money;
            long first=Flat.Key(-1L-lot,0);
            int builder=BuilderFor(first),owner=Owner(first);
            long OwnerBalance(){
                if(owner<0)return Org(owner).cash;
                long net=0;
                foreach(var bill in credits)if(bill.owner==owner)net+=bill.amount;
                return net;
            }
            long balance=OwnerBalance();
            long repairs=Org(builder).cash;
            check(sim.ParisInsure(-1,loss)==0&&sim.ParisInsure(lot,0)==0&&
                State.HousingClaims==claims&&Org(builder).cash==repairs,"Invalid Paris claims leave accounts alone");
            int paid=sim.ParisInsure(lot,loss);
            check(paid==10802&&insurer-Org(Insurer).cash==paid&&State.HousingClaims==claims+1,
                "Paris mutual pays one rounded claim");
            check(OwnerBalance()<balance,"First flat owner contributes to the deductible");
            check(Org(builder).cash-repairs==loss,"Paris builder receives insurance and owner contributions");
            check(Worth()==before&&State.Money==money,"Paris repair conserves housing cash including pending owner bills and leaves treasury unchanged");
        }
    }
}
