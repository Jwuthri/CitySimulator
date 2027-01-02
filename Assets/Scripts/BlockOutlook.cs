using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;
namespace Haven {
    public sealed partial class CitySim { internal int MonthlyRoadCost=>counts[7]; }
    [System.Serializable] public struct SchoolEstimate {
        public int site,seats,payroll,balance,price,lost,lessons,admissions;
        public string action;
    }
    public sealed partial class Mayor {
        SchoolEstimate schoolQuote;
        readonly SchoolEstimate[] schoolOptions=new SchoolEstimate[4];
        int schoolReach,schoolQueue,schoolRevision;
        void QuoteSchool(){
            int id=-1;schoolReach=0;schoolRevision=sim.Revision;
            schoolQuote=default;System.Array.Clear(schoolOptions,0,4);
            for(int j=0;j<sim.BuildingCount;j++){
                int at=sim.BuildingId(j);var t=tiles[at];
                if(t.kind!=Kind.School||t.build>0||Catalog.Independent(t)||!t.power||!t.water||t.group==0)continue;
                int reach=0;
                for(int i=0;i<reviewTiles.Count;i++)
                    if(reviewTiles[i].kind==Kind.Homes&&PlanGrid(i)==t.group&&
                        Journey.ServiceDistance(RowId(i),at,t,N,wallet.Outreach)!=int.MaxValue)reach++;
                if(reach>schoolReach){schoolReach=reach;id=at;}
            }
            if(id<0)return;
            var school=tiles[id];var report=sim.Report(id);var stage=EstimateStage(0);
            schoolQueue=sim.QueueReach(id,school,id,school.group,720).reachable;
            for(int i=0;i<4;i++){
                var t=school;int price=0,lost=0,delta=0,payroll=report.Payroll,extra=0;
                if(i==3){
                    if(t.quality>=3||!CanEdit(id))continue;
                    t.quality++;price=UpgradeCost(t);
                }else if(i>0){
                    if(t.jobs>=Catalog.JobCapacity(t)||!CanEdit(id))continue;
                    sim.Candidates(id,i==2,teachers);
                    var worker=teachers.Find(c=>i==1?c.Work<0:c.Work>=0&&tiles[c.Work].kind==Kind.School&&c.Work!=id);
                    if(worker.Id<=0)continue;
                    if(i==2){
                        var donor=tiles[worker.Work];delta-=Catalog.Upkeep(donor);donor.jobs--;
                        delta+=Catalog.Upkeep(donor);
                        lost=Max(0,sim.Report(worker.Work).Enrollment-donor.jobs*Catalog.PupilsPerTeacher);
                    }
                    var offer=sim.Offer(id,worker);
                    t.jobs++;payroll+=offer.Salary;
                    extra=new SchoolDay(school,report).LessonChange(report.Crew,offer.Productivity);
                }
                delta+=Catalog.Upkeep(t)-Catalog.Upkeep(school);
                schoolOptions[i]=new SchoolEstimate{site=id+1,seats=t.jobs*Catalog.PupilsPerTeacher,
                    action=i==0?"Current":i==1?"Hire":i==2?"Transfer":"Expand",price=price,lost=lost,
                    lessons=extra,admissions=Min(schoolQueue,(t.jobs-school.jobs)*Catalog.PupilsPerTeacher),
                    payroll=payroll,balance=sim.Stats.Net-stage.monthly-delta};
            }
            schoolQuote=schoolOptions[0];
        }
        void SchoolSheet(float x,float y){
            if(schoolRevision!=sim.Revision)QuoteSchool();
            Txt(R(x,y,300,28),"School costs   ·   Plan "+(alternative?"B":"A"),17,TypeInk,true);
            if(schoolQuote.site==0)Txt(R(x,y+40,300,44),"No public school reaches these homes.",14,SecondaryInk);
            else{
                int id=schoolQuote.site-1;
                Txt(R(x,y+29,300,25),$"{Location(id)}   ·   {schoolReach} lots in reach   ·   {schoolQueue} waiting",13,SecondaryInk);
                for(int i=0;i<4;i++){
                    var q=schoolOptions[i];float top=y+59+i*52;
                    string action=i==1?"Hire":i==2?"Transfer":"Expand";
                    if(q.site==0){Txt(R(x,top,300,35),action+" unavailable",14,SecondaryInk);continue;}
                    if(PlannerButton(R(x,top,300,28),$"{q.action}  ·  {q.seats} seats  ·  {Money(q.price)} once",schoolQuote.action==q.action))schoolQuote=q;
                    Txt(R(x,top+28,300,22),$"Net {Signed(q.balance)}/mo · {q.lost} at risk",13,SecondaryInk);
                }
                Txt(R(x,y+268,300,23),$"Up to +{schoolQuote.admissions} enrolled · +{schoolQuote.lessons} lessons before intake",12,TypeInk,true);
                var cut=tiles[id];cut.serviceCut=90;
                cut.jobs=Min(cut.jobs,Catalog.JobCapacity(cut));
                int lost=Max(0,sim.Report(id).Enrollment-cut.jobs*Catalog.PupilsPerTeacher);
                int saved=Catalog.Upkeep(tiles[id])-Catalog.Upkeep(cut);
                Txt(R(x,y+291,300,22),$"10% budget saves {Money(saved)}/mo · {lost} pupils at risk",12,lost>0?ErrorInk:SecondaryInk);
            }
            if(PlannerButton(R(x,y+318,300,32),"Return to plans"))blockTab=9;
        }
        sealed class BlockNetwork {
            internal int power,water,queuedP,queuedW,newP,newW,usedP,usedW,count,places,first=-1;
            internal int plant=-1,pump=-1;
        }
        readonly Dictionary<int,BlockNetwork> blockNetworks=new();
        int selectedGrid,servedTitles,servedPlaces,stageChoice,stageMonths=3,staffGap;
        int PlanGrid(int i)=>DraftGroup(reviewTiles[i],RowId(i));
        void MeasureBlock(List<int> order){
            blockNetworks.Clear();servedTitles=servedPlaces=staffGap=0;
            if(order.Count==0)return;
            foreach(int i in order){
                int g=PlanGrid(i);
                if(blockNetworks.ContainsKey(g))continue;
                var net=new BlockNetwork();
                sim.SiteSupply(g,out net.power,out net.water);
                blockNetworks[g]=net;
            }
            selectedGrid=PlanGrid(rowIndex);
            for(int k=0;k<sim.BuildingCount;k++){
                int address=sim.BuildingId(k);var t=tiles[address];
                if(t.mapped)continue;
                if(Catalog.StaffLimited(t)){
                    var full=t;full.jobs=Catalog.JobCapacity(full);
                    staffGap+=Max(0,Catalog.Upkeep(full)-Catalog.Upkeep(t));
                }
                if(!blockNetworks.TryGetValue(t.group,out var net)||t.group==0)continue;
                if(t.build>0){
                    net.queuedP+=Catalog.PowerLoad(t)-(t.kind==Kind.Power?Catalog.Supply(t):0);
                    net.queuedW+=Catalog.WaterLoad(t)-(t.kind==Kind.Water?Catalog.Supply(t):0);
                }else if(t.quality<3&&Catalog.Funding(t)>0){
                    int Distance(int id)=>id<0?int.MaxValue:Journey.Blocks(id,RowId(rowIndex),N);
                    if(t.kind==Kind.Power&&Distance(address)<Distance(net.plant))net.plant=address;
                    if(t.kind==Kind.Water&&Distance(address)<Distance(net.pump))net.pump=address;
                }
            }
            foreach(int i in order){
                var t=reviewTiles[i];t.level=1;
                var net=blockNetworks[PlanGrid(i)];
                int p=Catalog.PowerLoad(t),w=Catalog.WaterLoad(t);
                net.newP+=p;net.newW+=w;
                if(net.usedP+p>net.power-net.queuedP||net.usedW+w>net.water-net.queuedW||PlanGrid(i)==0){
                    if(net.first<0)net.first=i;
                    continue;
                }
                net.usedP+=p;net.usedW+=w;net.count++;servedTitles++;
                int places=CitySim.OpeningSize(t);net.places+=places;servedPlaces+=places;
            }
        }
        void SupplySheet(float x,float y){
            if(!blockNetworks.TryGetValue(selectedGrid,out var net))return;
            void LineAt(int dy,string s,bool accent=false)=>Txt(R(x,y+dy,300,25),s,14,accent?AccentInk:TypeInk,true);
            LineAt(0,$"All fronts    ·    {servedTitles} / {reviewSites.Count} lots supplied",true);
            LineAt(27,$"{servedPlaces} opening places   ·   {blockNetworks.Count} network{(blockNetworks.Count==1?"":"s")}");
            LineAt(70,selectedGrid==0?"No street connection":$"Lot {rowIndex+1}    /    Local network");
            void Numbers(int dy,string name,int p,int w){
                Txt(R(x,y+dy,131,23),name,13,SecondaryInk);
                Txt(R(x+132,y+dy,76,23),p.ToString("N0"),14,TypeInk,true,2);
                Txt(R(x+212,y+dy,86,23),w.ToString("N0"),14,TypeInk,true,2);
            }
            Txt(R(x,y+98,298,23),"Power          Water",13,SecondaryInk,true,2);
            Numbers(124,"Spare now",net.power,net.water);
            Numbers(151,"Committed load",net.queuedP,net.queuedW);
            Numbers(178,"Whole proposal",net.newP,net.newW);
            Numbers(205,"After build",net.power-net.queuedP-net.newP,net.water-net.queuedW-net.newW);
            LineAt(238,$"{net.count} local lots   ·   {net.places} places",true);
            if(net.first>=0){
                if(PlannerButton(R(x,y+274,300,35),$"Find first shortage   ·   Lot {net.first+1}")){
                    rowIndex=net.first;ReviewQuote();FindProposal();
                }
            }else LineAt(278,"No utility shortfall on this network");
            Txt(R(x,y+322,300,24),"Opening loads after construction, in permit order.",12,SecondaryInk);
            Txt(R(x,y+344,300,24),"Jobs, waste and school seats are separate.",12,SecondaryInk);
        }

        struct StageEstimate {
            internal int capital,monthly,power,water;
            internal StreetYield revenue;
            internal bool unavailable;
        }
        StageEstimate EstimateStage(int choice){
            var result=new StageEstimate{capital=rowBill,monthly=reviewUpkeep};
            if(works.active&&(choice==0||choice==4)){
                result.capital+=orderQuote.price;result.monthly+=orderQuote.monthly;
                result.unavailable=orderQuote.error!=null;return result;
            }
            if(choice==1){
                for(int i=(reviewTiles.Count+1)/2;i<reviewTiles.Count;i++){
                    result.capital-=Catalog.Price(reviewTiles[i]);result.monthly-=Catalog.FullUpkeep(reviewTiles[i]);
                }
                return result;
            }
            if(choice<2||!blockNetworks.TryGetValue(selectedGrid,out var net))return result;
            if(selectedGrid==0)result.unavailable=true;
            void Add(Kind kind,int id,int missing){
                if(missing<=0)return;
                bool expand=choice==2;
                if(expand&&id<0){result.unavailable=true;return;}
                var old=expand?tiles[id]:default;
                var t=expand?old:new Tile{kind=kind,design=1,level=1};
                if(expand)t.quality++;
                result.capital+=expand?UpgradeCost(t):Catalog.Price(t);
                result.monthly+=Catalog.Upkeep(t)-(expand?Catalog.Upkeep(old):0);
                int gain=Catalog.Supply(t)-(expand?Catalog.Supply(old):0);
                result.power+=(kind==Kind.Power?gain:0)-Catalog.PowerLoad(t)+(expand?Catalog.PowerLoad(old):0);
                result.water+=(kind==Kind.Water?gain:0)-Catalog.WaterLoad(t)+(expand?Catalog.WaterLoad(old):0);
            }
            Add(Kind.Power,net.plant,net.newP+net.queuedP-net.power);
            Add(Kind.Water,net.pump,net.newW+net.queuedW-net.water);
            return result;
        }
        void CostSheet(float x,float y){
            for(int i=0;i<4;i++){
                var at=EstimateStage(i);
                string label=i==0?(works.active?"With works":"Whole row"):i==1?"First half":i==2?"Expand local":"New supply";
                if(PlannerButton(R(x,y+36*i,300,33),label+"    ·    "+(at.unavailable?"Unavailable":Money(at.capital)+"    "+Money(at.monthly)+"/mo"),stageChoice==i)&&!at.unavailable)stageChoice=i;
            }
            var e=EstimateStage(stageChoice);
            void LineAt(int dy,string text)=>Txt(R(x,y+dy,300,22),text,13,TypeInk,true);
            if(e.unavailable){
                LineAt(153,"Select another option");
                if(PlannerButton(R(x,y+197,300,34),"Review utility sites or road"))blockTab=4;
                return;
            }
            LineAt(151,$"Roads in city budget   {Money(sim.MonthlyRoadCost)}/mo");
            LineAt(175,$"Filling funded vacancies   +{Money(staffGap)}/mo");
            for(int i=0;i<3;i++){
                int m=i==0?1:i==1?3:12;
                if(PlannerButton(R(x+101*i,y+204,98,31),m+" mo",m==stageMonths))stageMonths=m;
            }
            var path=ProjectCash(wallet,sim.Stats.Net,stageMonths,e.monthly,e.capital);
            long cash=path.cash;
            long full=ProjectCash(wallet,sim.Stats.Net,stageMonths,e.monthly+staffGap+(works.active?orderQuote.extraStaff:0),e.capital).cash;
            LineAt(242,"Cash at current staffing   "+AnnualMoney(cash));
            LineAt(265,"Cash fully staffed   "+AnnualMoney(full));
            if(stageChoice==1&&(pinnedLots.Count>0||crossing!=null))LineAt(289,"Keep pinned lots and walks together");
            else if(e.capital>wallet.Money)LineAt(289,e.capital-wallet.Money>sim.CreditAvailable?"Exceeds available credit":"Borrow before purchase");
            else if(stageChoice>=2)LineAt(289,$"Local gain   {e.power} power   ·   {e.water} water");
            else LineAt(289,"Low "+Dollars(path.low)+(path.draw>0?"   ·   Draw day +"+path.draw:"   ·   No reserve draw"));
            if(stageChoice==1&&reviewSites.Count>1&&pinnedLots.Count==0&&crossing==null){
                if(PlannerButton(R(x,y+316,300,34),"Keep first half for review")){
                    int keep=(reviewSites.Count+1)/2;
                    RememberStreet();var restore=undoStreet;
                    while(reviewSites.Count>keep){rowIndex=reviewSites.Count-1;SkipLot();}
                    undoStreet=restore;stageChoice=blockTab=0;
                }
            }else if(PlannerButton(R(x,y+315,300,30),works.active?"Review included works":"Choose utility sites or road")){blockTab=4;ReviewQuote();}
            Txt(R(x,y+346,300,20),works.active?"Purchase includes works "+Money(orderQuote.price):"Estimates only. Buy row pays for lots.",12,SecondaryInk);
        }
    }
}
