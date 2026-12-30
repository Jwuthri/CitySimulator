using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        internal GroupMarket AddressMarket(int id)=>sites[id].Groups;
        internal void DensityInputs(int id,Tile t,out int local,out int value)=>
            DevelopmentJob.DensityInputs(t,DevelopmentJob.GrowthActivity(t,sites[id],networks[sites[id].Group]),id,out local,out value);

        // Replay just this network in the same priority and address order as
        // NetworkJob. Omit the property being replaced, even if it held a place.
        internal Permit Replacement(int old,int address,int group,Tile proposal,out int available,
            int other=-1,Tile sibling=default){
            var net=networks[group];
            var existing=Tiles[old];
            if(group!=0&&existing.group==group&&existing.level>0&&existing.build==0){
                // Vacant shops still supply jobs until the conversion is confirmed.
                net.AddJobs(existing,-Catalog.JobCapacity(existing));
                net.PowerLoad-=Catalog.PowerLoad(existing);
                net.WaterLoad-=Catalog.WaterLoad(existing);
                net.Demand=net.Measure(State.Rates);
            }
            available=0;
            proposal.connected=group!=0;
            proposal.power=net.PowerCoverage==100;proposal.water=net.WaterCoverage==100;
            int demand=net.Demand.For(proposal);
            if(group!=0 && net.CanReserve(demand)){
                net.ResetOpenings();
                for(int pass=0;pass<3;pass++){
                    bool inserted=other<0||!net.CanReserve(net.Demand.For(sibling));
                    for(int j=0;j<BuildingCount;j++){
                        int id=BuildingId(j);
                        if(pass==2 && !inserted && other<address && other<=id){
                            net.openings.Reserve(sibling,other,false);inserted=true;
                        }
                        if(pass==(proposal.age>0?1:2)&&id>=address)break;
                        ref var t=ref Tiles[id];
                        if(id==old || t.group!=group || !Grid.Zoned(t.kind) || t.build==0&&t.level>0)continue;
                        if((t.build>0?0:t.age>0?1:2)!=pass)continue;
                        if(pass==0||net.CanReserve(net.Demand.For(t)))net.openings.Reserve(t,id,pass==0);
                    }
                    if(pass==2&&!inserted&&other<address)net.openings.Reserve(sibling,other,false);
                    if(pass==(proposal.age>0?1:2))break;
                }
                available=net.openings.Reserve(proposal,address,false);
            }
            return CheckPermit(proposal,proposal.age,net,demand,available);
        }
    }

    public sealed partial class Mayor
    {
        int revisionId=-1;
        Tile revisionBase;
        LotRules revisionRules;
        Kind revisionUse;
        int division;
        void Revise(int id){
            Watch(id,false);
            revisionId=id;revisionBase=tiles[id];capDraft=revisionBase.rules.maxFloors;revisionUse=revisionBase.kind;
            division=0;acceptLoss=false;draggingDivision=false;revisionRules=revisionBase.rules;
            if(!revisionRules.Planned){
                revisionRules=LotRules.Preset(1);
                revisionRules.maxFloors=(byte)Max(3,revisionBase.wings.Tallest);
            }
            if(revisionBase.level==0&&revisionBase.income>0)revisionRules.bands=(byte)(1<<(revisionBase.income-1));
        }
        static void FitFloors(ref Tile t,int floors){
            for(int j=0;j<t.wings.Count;j++){
                var wing=t.wings[j];wing.floors=floors;t.wings[j]=wing;
            }
            if(t.wings.site.Active)t.wings.site.floors=(byte)floors;
        }
        Tile RevisedPlan(Tile old){
            var t=old;
            bool conversion=old.kind!=revisionUse;
            t.kind=revisionUse;t.rules=revisionRules;
            if(conversion){
                t.design=t.kind==Kind.Homes&&t.district.shops>0?4:0;
                t.level=t.age=t.distress=t.people=t.jobs=t.quality=t.layout=0;
                t.siteScore=default;t.blockForm=0;t.shellPlate=t.garageArea=0;t.retainShell=false;t.style=default;t.income=0;t.declineSince=0;t.declineCause=0;t.condition=default;
            }
            if(t.level==0){
                if(conversion||t.rules.bands!=ZoneDemand.Bands(old))t.income=0;
                if(t.rules.building!=old.rules.building){
                    ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var boundary);
                    t=ResizePlate(t,boundary);
                }else if(!t.wings.Custom)t.wings=t.rules.Layout(t.rules.minFloors,t.design);
                if(conversion||!old.rules.Planned||old.rules.minFloors!=t.rules.minFloors)
                    FitFloors(ref t,t.rules.minFloors);
                else if(t.rules.maxFloors<t.wings.Tallest)FitFloors(ref t,t.rules.maxFloors);
            }
            if(t.level==0&&t.parcel.Active&&ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var lot))
                t=lot.Measure(t);
            return t;
        }
        string RevisionProblem(Tile old,Tile t){
            if(!CanEdit(revisionId)||old.district.historic||old.mapped||!Zoned(old.kind)||old.lotParent!=0)return "Protected or imported site";
            if(old.build>0||old.kind!=revisionBase.kind||old.level!=revisionBase.level)return "Project changed. Reopen the site.";
            if(old.district.Active && (t.rules.minFloors<old.district.min||t.rules.maxFloors>old.district.max))
                return "Outside district floor limits.";
            if(old.kind!=t.kind && (old.people>0||old.jobs>0))
                return $"{(old.kind==Kind.Homes?old.people:0)} residents · {Catalog.FilledJobs(old)} staff must move first";
            if(old.kind!=t.kind){
                ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var boundary);
                int street=sim.Frontage(revisionId);
                if(street<0||t.kind==Kind.Homes&&boundary==null&&HomeFronts.Street(tiles,revisionId,Footprint.At(revisionId,t))<0)
                    return "Connect the new use to a street first.";
                if(new ParkingLot(revisionId,t,street,view.LotFacing(revisionId,t),boundary,entranceOnly:true).fromStreet==null)
                    return "Clear a path to the new entrance first.";
            }
            if(old.kind==t.kind && old.level>0 && !old.rules.Planned)return "This building has no planned floor range.";
            if(!t.wings.Valid()||!t.rules.Allows(t.wings))return "Floor rules conflict with this design.";
            if(old.parcel.Active&&(!ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var p)||!p.FitsPlan(t.wings)))
                return "Design no longer fits the boundary.";
            if(division==0&&t.level==0&&t.district.Active){
                ParcelBook.For(tiles).sites.TryGetValue(revisionId,out var site);
                return PolicyIssue(revisionId,site,t,sim.Frontage(revisionId),view.LotFacing(revisionId,t));
            }
            return null;
        }
        static int RevisionCost(Tile old,Tile next)=>Max(0,Catalog.Price(next)-Catalog.Price(old))+
            (old.kind!=next.kind&&old.level>0?Max(20,Catalog.Price(old)/4):0);
        void ConfirmRevision(){
            int id=revisionId;var old=tiles[id];var t=RevisedPlan(old);
            string error=RevisionProblem(old,t);
            if(error!=null){Notify(error);return;}
            if(division>0){CommitSplit(old,t);return;}
            var permit=t.level==0?sim.Replacement(id,id,t.group,t,out _):Permit.Ready;
            int cost=RevisionCost(old,t);
            if(cost>wallet.Money){Notify("Insufficient funds");return;}
            revisionId=-1;
            ChargeSite(Footprint.At(id,old),id,t,cost);
            if(t.level>0){InspectLot(id);profile=ProfilePage.Summary;}
            else{
                Watch(id,false);
                if(permit!=Permit.Ready&&permit!=Permit.Review)Notify(Remedy(permit,t.kind));
            }
        }
        void RevisionSheet(float x,float y){
            int id=revisionId;var old=tiles[id];bool built=old.level>0;
            Card(R(x,y,351,604));x+=20;y+=14;
            Txt(R(x,y,270,32),"Revise plan   ·   "+Location(id),18,White,true);
            if(Sym(R(x+276,y,34,32),24,"Cancel")){revisionId=-1;return;}
            y+=44;
            Kind[] uses={Kind.Homes,Kind.Shops,Kind.Offices,Kind.Industry};
            for(int i=0;i<4;i++){
                var k=uses[i];
                if(LotTab(R(x+i*78,y,76,31),Names[(int)k],revisionUse==k)){
                    revisionUse=k;division=0;
                }
            }
            bool convert=revisionUse!=old.kind;
            bool cap=built&&!convert;
            y+=44;
            byte Step(float top,string title,int n,int lo,int hi){
                Txt(R(x,top,158,32),title,14,Pearl);
                if(Button(R(x+163,top,38,31),"−"))n--;
                if(Button(R(x+269,top,38,31),"+"))n++;
                n=Clamp(n,lo,hi);Txt(R(x+202,top,66,31),n.ToString(),16,Mint,true,1);
                return (byte)n;
            }
            if(!cap){
                revisionRules.minFloors=Step(y,"Minimum floors",revisionRules.minFloors,1,revisionRules.maxFloors);
                revisionRules.maxFloors=Step(y+38,"Maximum floors",revisionRules.maxFloors,revisionRules.minFloors,24);
                Txt(R(x,y+78,305,23),revisionUse==Kind.Homes?"Allowed incomes":"Allowed markets",13,Muted);
                for(int i=0;i<4;i++){
                    int bit=i==0?0:1<<(i-1);
                    if(LotTab(R(x+i*78,y+104,76,30),i==0?"Any":Catalog.Tier(revisionUse,i),
                        i==0?revisionRules.bands==0:(revisionRules.bands&bit)!=0)){
                        revisionRules.bands=(byte)(i==0?0:revisionRules.bands^bit);
                        if(revisionRules.bands==7)revisionRules.bands=0;
                    }
                }
            }else{
                revisionRules=old.rules.Planned?old.rules:LotRules.Preset(1);
                revisionRules.maxFloors=Step(y,"Maximum floors",capDraft,revisionRules.maxFloors,24);
                capDraft=revisionRules.maxFloors;
                Txt(R(x,y+47,310,28),$"Built   {old.wings.Tallest} floors   ·   Level {old.level}",15,White,true);
                Txt(R(x,y+82,310,23),GrowthReason(id,old),13,Gold,true);
                Txt(R(x,y+107,310,23),"Permits future growth. No rebuild today.",13,Pearl);
            }
            y+=150;
            var t=RevisedPlan(old);
            string error=RevisionProblem(old,t);
            int cost=RevisionCost(old,t);
            if(!built&&!convert){
                if(Button(R(x,y,307,33),division>0?"Keep one lot":"Split along the street",division>0))division=division>0?0:50;
            }else if(convert)Txt(R(x,y,310,33),built?$"Demolition {Money(Max(20,Catalog.Price(old)/4))}   ·   Reuse footprint":"Replace listing · restart review",14,Gold,true);
            Fill(R(x,y+44,308,1),Line);
            y+=56;
            if(division>0)error??=SplitSheet(x,y,old,t,out cost);
            else if(!cap){
                var state=sim.Replacement(id,id,t.group,t,out int space);
                Txt(R(x,y,310,27),$"Opening   {CitySim.OpeningSize(old)} → {CitySim.OpeningSize(t)} "+(t.kind==Kind.Homes?"residents":"jobs"),16,White,true);
                Txt(R(x,y+31,310,24),state==Permit.Size||state==Permit.Ready||state==Permit.Review?
                    $"Market fits {space}   ·   "+(state==Permit.Size?"Too large":state==Permit.Ready?"Ready":"Review"):PermitHint(state),14,state==Permit.Size?Gold:Mint,true);
                var live=t;live.level=1;
                Txt(R(x,y+61,310,23),$"Power {Catalog.PowerLoad(live)}   ·   Water {Catalog.WaterLoad(live)}   ·   {Catalog.Duration(t)} days",13,Pearl);
                Txt(R(x,y+88,310,24),state==Permit.Size?"Reduce the minimum or divide the lot.":Remedy(state,t.kind),13,Muted);
                string comparison=convert&&error==null?"Street entrance verified · reuse site":old.wings.Custom?"Keep surfaces, planting and entrance.":"Generate a floor plan on this site.";
                if(wallet.rows!=null)foreach(var order in wallet.rows){
                    if(order.expected==null)continue;
                    int index=System.Array.IndexOf(order.lots,id);
                    if(index<0||index>=order.expected.Length||order.fees[index]==-1)continue;
                    comparison=$"At purchase · {order.expected[index]}   →   Revised · {state}";break;
                }
                if(Catalog.Business(t.kind))comparison=$"City {sim.Stats.Demand.For(t)}%   ·   {AvailableApplicants(t.group)} local applicants";
                if(old.rules.building!=t.rules.building)comparison=$"Building share {old.rules.building}% → {t.rules.building}% · Parking {t.rules.parking}%";
                Txt(R(x,y+117,310,23),comparison,13,Pearl);
            }else{
                Txt(R(x,y,310,27),$"Legal cap   {old.rules.maxFloors} → {t.rules.maxFloors} floors",16,Mint,true);
                Txt(R(x,y+35,310,25),StreetOccupancy(old),14,White);
                Txt(R(x,y+67,310,25),"Existing floors and leases stay in place.",13,Pearl);
            }
            if(cost>wallet.Money)error="Insufficient funds";
            if(error==null&&division==0&&!convert&&old.rules.Equals(t.rules)&&old.wings.Same(t.wings))error="Choose a change to apply.";
            Txt(R(x,y+156,310,24),error??$"Changes   {Money(cost)}   ·   Land already owned",13,error!=null?Gold:Mint,true);
            if(Button(R(x,y+192,119,37),"Cancel")){revisionId=-1;return;}
            if(error==null&&PrimaryButton(R(x+127,y+192,181,37),"Apply   "+Money(cost)))ConfirmRevision();
        }
        int capDraft;
        bool ValueBinds(int id,Tile t){
            if(t.district.historic||t.level>=t.rules.Levels)return false;
            sim.DensityInputs(id,t,out _,out int value);
            return value<=t.level;
        }
        string GrowthReason(int id,Tile t){
            if(t.district.historic)return "Historic district protection";
            if(t.level>=5)return "Highest development level reached";
            if(t.level>=t.rules.Levels)return "Permitted floor limit reached";
            sim.DensityInputs(id,t,out int local,out int value);
            if(value<=t.level)return $"Land value {t.value} · needs {31+12*t.level}";
            if(local<=t.level)return t.kind==Kind.Industry?"Needs school coverage":"Retail and spending limit growth";
            return t.potential<=t.level?"Local growth limit":DevelopmentText(id,t);
        }
        void PropertyActions(int id,Tile t){
            float y=t.siteScore.Rated?354:140;
            LotCard(R(22,y,300,143));
            Txt(R(37,y+10,270,23),t.rules.Planned?$"{t.wings.Tallest} floors   ·   {t.rules.maxFloors} permitted":"Building rules",16,White,true);
            Txt(R(37,y+39,270,24),t.level==0?"Waiting for a developer":GrowthReason(id,t),13,Gold,true);
            Txt(R(37,y+64,270,21),$"Level {t.level}   ·   Local potential {t.potential} / 5",13,Muted);
            if(t.kind==Kind.Homes&&t.level>0)ProsperityCard(id,y+151);
            if(PrimaryButton(R(37,y+93,270,34),t.level==0?"Revise plan":"Floor limit and land use"))Revise(id);
        }
    }
}
