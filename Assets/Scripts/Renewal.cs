using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // The contracted crew takes away existing refuse only. New waste
        // still needs regular collection. Requote before charging the city.
        int BlockPickup(int home,Edit order=null){
            if(midnightPending||wallet.Insolvent||!CanEdit(home)||tiles[home].kind!=Kind.Homes)return 0;
            int cost=0;
            for(int dz=-3;dz<=3;dz++)for(int dx=-3;dx<=3;dx++){
                if(!Inside(home%N+dx,home/N+dz))continue;
                int id=home+dx+dz*N;
                ref var n=ref tiles[id];
                if(n.refuse<=0||!NetworkJob.SameBlock(tiles[home],n,dx,dz)||!CanEdit(id)||!sim.ServiceRoute(home,id))continue;
                cost+=35+Min(5000,n.refuse);
                if(order!=null){order.ids.Add(id);order.before.Add(n);}
            }
            return cost>0?cost+80:0;
        }
        bool OrderPickup(int home,int quote){
            var order=new Edit{price=quote,rescueDay=wallet.Day};
            if(quote<=0||quote!=BlockPickup(home,order))return false;
            if(wallet.Money<quote){Notify("Not enough money for a cleanup");return false;}
            foreach(int id in order.ids)tiles[id].refuse=0;
            wallet.Money-=quote;Record(order);ApplyEdit(order);
            Notify($"Cleared {order.ids.Count} homes   ·   Regular collection still needed");
            return true;
        }

        // A quote is disposable. Check the live site again when the player orders work.
        enum Intervention:byte { Wait,Repair,Reopen,Convert,Homes }
        struct RescueQuote
        {
            internal int cost,days,capacity,upkeep;
            internal Tile plan;
            internal string error;
        }
        int streetPageLot=-1,traceSlot,traceMode;
        Intervention chosenWork;
        static readonly string[] workLabels={"Wait","Repair","Reopen","Convert","Homes"};
        RescueQuote PriceWork(int id,Intervention action){
            var t=tiles[id];
            var q=new RescueQuote{plan=t,capacity=Catalog.Capacity(t),upkeep=Catalog.Upkeep(t)};
            if(action==Intervention.Wait)return q;
            var state=t.condition;
            if(!Zoned(t.kind)||t.level<1||t.build>0||state.daysLeft>0)q.error="Wait for current work to finish";
            else if(Viability.Protected(t)||!CanEdit(id)||Architecture.RegionalHome(t,Bay.World))q.error="Protected building";
            else if(!t.connected||sim.Frontage(id)<0)q.error="Reconnect the entrance first";
            else if(!t.power||!t.water)q.error="Restore water and power first";
            if(q.error!=null)return q;
            if(state.fireCall==wallet.Day&&wallet.civic.Burning(wallet.Day,localTime*60)){
                q.error="Wait for containment";return q;
            }
            if(state.damage>0&&action!=Intervention.Repair){q.error="Repair fire damage first";return q;}
            int basis=Max(300,Catalog.Price(t));
            var after=t;
            switch(action){
                case Intervention.Repair:
                    if(state.repaired&&state.closed==0&&!state.Warning&&t.distress==0)q.error="Already in good repair";
                    after.condition.repaired=true;after.condition.closed=after.condition.damage=after.condition.unsafeSpace=0;
                    q.cost=Max(150,basis/3)+state.damage*(3+Min(20,t.Area));q.days=Viability.RepairDays(state.damage);break;
                case Intervention.Reopen:
                    if(state.closed==0)q.error="No closed space";
                    after.condition.closed/=2;
                    q.cost=Max(60,basis/8);q.days=5;break;
                case Intervention.Homes:
                    // Reuse the normal edit, utility and affordability checks.
                    // Never evict an active firm or strip a protected shell.
                    if(t.kind!=Kind.Offices&&t.kind!=Kind.Industry)q.error="Select a vacant office or factory";
                    else if(t.people!=0||Catalog.FilledJobs(t)>0||sim.TryWorker(id,0,out _))q.error="Requires zero workers";
                    else if(t.district.Active||t.rules.Planned||t.wings.Custom||t.lotParent!=0||
                        !Lot.StreetRenovation(t)||t.style.Key!=0)q.error="Retain the existing plan";
                    else if(sim.Report(id).Bankrupt)q.error="Resolve the closure first";
                    if(q.error!=null)return q;
                    after.kind=Kind.Homes;after.design=t.kind==Kind.Industry?4:0;
                    after.income=2;after.age=after.distress=after.declineSince=0;after.declineCause=0;
                    after.condition=new Viability{relief=90};
                    if(t.parcel.Active){
                        if(!ParcelBook.For(tiles).sites.TryGetValue(id,out var parcel)){
                            q.error="Missing parcel";return q;
                        }
                        after=parcel.Measure(after);
                        if(parcel.Envelope(after)==null){q.error="Keep the apartment entrance clear";return q;}
                    }
                    if(Catalog.Capacity(after)<1){q.error="No usable dwelling space";return q;}
                    // Converted workshops keep masonry piers around a retail
                    // ground floor. Use the existing, editable finish table.
                    if(t.kind==Kind.Industry){
                        if(Catalog.JobCapacity(after)<1){q.error="No space for ground-floor jobs";return q;}
                        after.style=new BuildingStyle{wall=2,trim=3,roof=RoofStyle.Gravel,
                            ground=Facade.Piers,middle=Facade.Frames,top=Facade.Frames};
                    }
                    q.plan=after;q.cost=Max(300,basis/2+Catalog.Price(after)/4);
                    break;
                case Intervention.Convert:
                    // A vacant shell can change occupancy class immediately.
                    // Never carry residents, contracts or an active shop ledger across.
                    if(t.people>0||Catalog.FilledJobs(t)>0||sim.TryWorker(id,0,out _)||
                       t.kind==Kind.Homes&&sim.Property(id).Households>0)q.error="Requires zero tenants and workers";
                    else if(t.parcel.Active){
                        var report=sim.Report(id);
                        if(t.kind!=Kind.Shops&&t.kind!=Kind.Offices||Catalog.Mixed(t))q.error="Requires a shop or office";
                        else if(report.Lease!=0)q.error="New tenant already signed";
                        else if(report.Bankrupt||report.Capital<0)q.error="Resolve the closure or debt first";
                        else if(t.condition.closed>0||t.condition.unsafeSpace>0)q.error="Reopen closed space first";
                    }
                    else if(t.kind==Kind.Industry||t.district.Active||t.Area>1||
                       t.wings.Custom||t.rules.Planned||Catalog.Mixed(t)||t.style.Key!=0)q.error="Use the site designer for this plan";
                    else if(sim.Report(id).Bankrupt)q.error="Resolve the closure first";
                    if(q.error!=null)return q;
                    after.kind=t.kind==Kind.Offices?Kind.Shops:Kind.Offices;
                    after.design=0;after.condition=new Viability{relief=90};
                    after.age=after.distress=after.declineCause=0;after.declineSince=0;
                    if(t.parcel.Active){
                        q.error=CheckReuse(id,t,ref after);
                        if(q.error!=null)return q;
                    }
                    q.plan=after;q.cost=Max(230,basis/2);break;
            }
            if(q.days>0){
                q.plan.condition.work=(byte)action;q.plan.condition.daysLeft=q.days;
            }
            q.capacity=Catalog.Capacity(after);q.upkeep=Catalog.Upkeep(after);
            sim.SiteSupply(t.group,out int power,out int water);
            if(Catalog.PowerLoad(after)-Catalog.PowerLoad(t)>Max(0,power)||
                Catalog.WaterLoad(after)-Catalog.WaterLoad(t)>Max(0,water))q.error??="Increase utility reserves";
            if(t.people>q.capacity||Catalog.FilledJobs(t)>Catalog.JobCapacity(after))q.error??="Keep occupied space available";
            q.cost=(q.cost*(100-wallet.RenewalDiscount)+99)/100;
            if(wallet.Money<q.cost)q.error??="Insufficient funds";
            return q;
        }
        string CheckReuse(int id,Tile old,ref Tile after){
            if(!ParcelBook.For(tiles).sites.TryGetValue(id,out var p))return "Missing survey";
            if(!p.FitsPlan(after.wings)||!after.rules.Allows(after.wings))return "Incompatible floor plan";
            var original=p.Envelope(old);
            after.shellSetback=old.ExistingSetback;
            after=p.Measure(after);
            var next=p.Envelope(after);
            if((original==null)!=(next==null)||original!=null&&
               (original.doorX!=next.doorX||original.doorZ!=next.doorZ||!System.Linq.Enumerable.SequenceEqual(original.roof,next.roof)))
                return "Conversion would move the walls or door";
            if(Catalog.JobCapacity(after)<1)return "No usable workplaces";
            string rule=PolicyIssue(id,p,after,p.street,p.fit.yaw);
            if(rule!=null)return rule;
            var access=new ParkingLot(id,after,p.street,p.fit.yaw,p);
            if(access.fromStreet==null)return "Keep the entrance accessible";
            var permit=sim.SurveyPermit(after,Footprint.At(id,after),out _,out _);
            return permit==Permit.Ready||permit==Permit.Review?null:PermitHint(permit);
        }
        bool OrderWork(int id,Intervention action){
            var q=PriceWork(id,action);
            if(action==Intervention.Wait||q.error!=null)return false;
            var edit=new Edit{price=q.cost,rescueDay=wallet.Day,
                reuse=action==Intervention.Convert&&tiles[id].parcel.Active?id:-1};
            edit.ids.Add(id);edit.before.Add(tiles[id]);
            tiles[id]=q.plan;wallet.Money-=q.cost;
            Record(edit);ApplyEdit(edit);PlayBuild();
            Notify(q.days==0?Catalog.Mixed(q.plan)?"Converted to mixed use":"Converted to "+Names[(int)q.plan.kind]:workLabels[(int)action]+" ordered   ·   "+q.days+" days");
            return true;
        }
        static string StageLabel(Tile t){
            var v=t.condition;
            if(v.daysLeft>0)return workLabels[Clamp(v.work,0,3)]+" · "+v.daysLeft+"d";
            if(v.damage>0)return "Fire damage   ·   "+v.damage+"%";
            if(v.closed>0)return v.closed+" closed";
            if(v.Warning)return "Review · "+v.Weak+"d";
            if(t.distress>0)return "Stress "+t.distress+"/75";
            return v.relief>0?"Relief · "+v.relief+"d":"No decline";
        }
        void RescueCard(float x,float y,int id,Tile t){
            var v=t.condition;
            int options=t.kind==Kind.Offices||t.kind==Kind.Industry?5:4;
            if((int)chosenWork>=options)chosenWork=Intervention.Wait;
            float tabWidth=304f/options;
            for(int j=0;j<options;j++)
                if(LotTab(R(x+j*tabWidth,y+56,tabWidth-2,30),workLabels[j],(int)chosenWork==j))chosenWork=(Intervention)j;
            var q=PriceWork(id,chosenWork);
            int now=Catalog.Capacity(t);
            string label=chosenWork==Intervention.Homes?(t.kind==Kind.Industry?"Convert to mixed use":"Convert to apartments"):
                chosenWork==Intervention.Convert?"Reuse as "+(t.kind==Kind.Offices?"shops":"offices"):
                chosenWork==Intervention.Wait?"Current outlook":chosenWork==Intervention.Repair?v.damage>0?$"Repair   ·   {v.damage}% fire damage":"Full repair":"Open half the closed space";
            Txt(R(x,y+91,306,24),label,15,Mint,true);
            Txt(R(x,y+117,306,22),$"Space   {now} → {q.capacity}     ·     {Max(v.unsafeSpace,v.closed)} closed",13,White,true);
            int residents=t.kind==Kind.Homes?t.people:0;
            string occupancy=chosenWork==Intervention.Homes&&q.error==null?
                $"{q.capacity} resident spaces   ·   {Catalog.JobCapacity(q.plan)} jobs":
                $"{residents} residents   ·   {Catalog.FilledJobs(t)} staff   ·   0 moves";
            Txt(R(x,y+141,306,22),occupancy,13,Pearl);
            Txt(R(x,y+165,306,22),$"Work {Money(q.cost)}   ·   Upkeep {Money(q.upkeep)}/mo",13,Pearl);
            Fill(R(x-3,y+194,308,60),Recess,7);
            bool wait=chosenWork==Intervention.Wait;
            string message=q.error??(wait?StageLabel(t):q.days>0?q.days+" days   ·   Open during work":"Immediate change of use");
            string hint=!wait&&wallet.RenewalDiscount>0&&q.error==null?$"Charter saving   ·   {wallet.RenewalDiscount}% included":wait&&v.damage>0?(t.kind==Kind.Homes?"The owner repairs it if the rent pays for it":"The owner repairs it if the lost sales pay for it"):wait?(v.closed>0?$"Recovery   {v.goodDays} / 30 healthy days":$"Low value {v.valueDays}d   ·   Low demand {v.demandDays}d"):
                q.error!=null?"No work ordered":q.days>0?"Scaffolds   ·   90 days of relief":chosenWork==Intervention.Homes?"Vacant homes enter the housing market":"New business hires independently";
            Txt(R(x+6,y+198,296,25),message,13,q.error==null?Mint:Gold,true);
            Txt(R(x+6,y+224,296,23),hint,12,Pearl);
            if(Button(R(x,y+268,111,37),"Cancel")){streetPageLot=-1;return;}
            if(!wait&&q.error==null&&PrimaryButton(R(x+117,y+268,185,37),"Order   "+Money(q.cost))){
                if(OrderWork(id,chosenWork))streetPageLot=-1;
            }
        }
    }
}
