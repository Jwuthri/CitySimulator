using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        // Reduce the opening requirement, never the eventual floor limit.
        // Only regenerate a footprint if the original was generated too.
        static Tile ResizePlate(Tile t,CurveParcel site){
            if(site!=null)return site.Measure(site.Plan(t));
            t.wings=t.rules.Layout(t.rules.minFloors,t.design);
            return t;
        }
        bool SmallerPlan(int id,Tile old,CurveParcel site,int room,out Tile offer,out string reason){
            offer=old;reason="No places left in this market";
            if(room<=0)return false;
            reason="Keep protected or fixed floors";
            if(!old.rules.Planned||old.rules.minFloors==old.rules.maxFloors||old.mapped||old.district.historic||
                old.build>0||old.level>0||old.blockForm==4||earth.grades.ContainsKey(id))return false;
            int road=site?.street??sim.SiteFront(Footprint.At(id,old));
            if(road<0){reason="Connect the lot first";return false;}
            int yaw=site?.fit.yaw??view.LotFacing(id,old);
            var prior=new ParkingLot(id,old,road,yaw,site);
            int minimum=Mathf.Max(prior.usable,old.district.bays);
            var t=old;
            int floor=Mathf.Max(1,(int)t.district.min);
            reason="Minimum legal plan still too large";
            while(t.rules.minFloors>floor||t.rules.building>15){
                if(t.rules.minFloors>floor){
                    t.rules.minFloors--;FitFloors(ref t,t.rules.minFloors);
                    if(site!=null)t=site.Measure(t);
                }else{
                    if(site?.painted==true||!ResizePlate(old,site).wings.Same(old.wings)){
                        reason="Keep the existing site layout";break;
                    }
                    t.rules.building=(byte)Mathf.Max(15,t.rules.building-5);
                    t=ResizePlate(t,site);
                }
                int size=CitySim.OpeningSize(t);
                if(size<1||size>room||size>=CitySim.OpeningSize(old))continue;
                var issue=UseIssue(id,t,site);
                if(issue!=null){reason=issue;continue;}
                var lot=new ParkingLot(id,t,road,yaw,site);
                if(lot.fromStreet==null||lot.usable<minimum){reason="Keep the entrance and parking";continue;}
                // A smaller company still needs a viable bid, even if it fits.
                if(Catalog.ForSale(old)&&tiles[id].kind==old.kind){
                    var check=sim.Replacement(id,id,old.group,t,out _);
                    if(!Eligible(check)){reason=Remedy(check,t.kind);continue;}
                }
                offer=t;reason=null;return true;
            }
            return false;
        }
        bool DraftFit(out Tile offer,out string reason){
            offer=reviewTiles[rowIndex];reason="Unpin or retain the painted plan";
            if(FixedTitle(rowIndex))return false;
            reason="Check the permit before resizing";
            return QuotePermit(rowIndex)==Permit.Size&&SmallerPlan(RowId(rowIndex),reviewTiles[rowIndex],
                reviewSites[rowIndex],selectedRoom,out offer,out reason);
        }
        void FitSheet(float x,float y){
            var t=reviewTiles[rowIndex];bool fit=DraftFit(out var next,out string reason);
            Txt(R(x,y,300,28),$"Lot {rowIndex+1}   ·   {selectedRoom} places available",16,TypeInk,true);
            Txt(R(x,y+32,300,24),$"Minimum {t.rules.minFloors} → {next.rules.minFloors} floors   ·   {t.rules.building}% → {next.rules.building}%",14,TypeInk);
            Txt(R(x,y+60,300,24),$"Needs {CitySim.OpeningSize(t)} → {CitySim.OpeningSize(next)}   ·   {Money(Catalog.Price(t))} → {Money(Catalog.Price(next))}",15,AccentInk,true);
            Txt(R(x,y+88,300,24),reason??$"Keep {t.rules.maxFloors} floor cap and {t.rules.parking}% parking",13,SecondaryInk);
            if(PlannerButton(R(x,y+121,147,33),fit?"Use smaller":"Try division")){
                if(fit){RememberStreet();reviewTiles[rowIndex]=next;ReviewQuote();blockTab=6;}
                else DivideDraft();
                return;
            }
            if(PlannerButton(R(x+153,y+121,147,33),"Keep plan"))blockTab=6;
            StageOptions(x,y+170);
        }
    }
}
