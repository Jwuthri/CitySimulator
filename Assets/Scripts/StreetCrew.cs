using UnityEngine;
using static Haven.Grid;

namespace Haven {
    public sealed partial class Mayor {
        void ForecastCrew(WorkOrder o,CollectionStudy study){
            if(study.candidate.yard.kind!=Kind.Waste){
                float nearest=float.MaxValue;
                for(int j=0;j<sim.BuildingCount;j++){
                    int id=sim.BuildingId(j);var t=tiles[id];
                    if(t.kind!=Kind.Waste||t.mapped||t.build>0||!o.groups.Contains(t.group))continue;
                    int street=sim.Frontage(id);
                    if(street<0||sim.VehicleGroup(street)==0)continue;
                    int at=reviewTiles.Count==0?id:RowId(rowIndex);
                    float d=(Pos(at%N,at/N)-Pos(id%N,id/N)).sqrMagnitude;
                    if(d>=nearest)continue;
                    nearest=d;study.candidate=(id,t,street);
                }
            }
            var (target,yard,front)=study.candidate;
            if(yard.kind==Kind.Waste){
                o.yardId=target;
                int g=tiles[target].kind==Kind.Waste?tiles[target].group:ServiceGroup(yard,Footprint.At(target,yard));
                if(yard.power&&yard.water&&front>=0&&sim.VehicleGroup(front)!=0)
                    o.candidates=sim.YardApplicants(target,g,Catalog.JobCapacity(yard)-yard.jobs);
            }
            void Round(int count,bool protect=false){
                var t=yard;t.jobs+=count;
                study.candidate=(target,t,front);
                study.transferFrom=count>0?o.candidates[0].Work:-1;
                study.secondTransfer=count>1?o.candidates[1].Work:-1;
                study.Collect(protect:protect);
            }
            for(int k=0;k<=o.candidates.Count;k++){
                Round(k);
                o.rounds[k]=study.Served;
                if(k==0)continue;
                var t=yard;t.jobs+=k;
                int delta=Catalog.Upkeep(t)-Catalog.Upkeep(yard);
                for(int j=0;j<k;j++){
                    int id=o.candidates[j].Work;
                    if(id<0||!Catalog.StaffLimited(tiles[id]))continue;
                    var donor=tiles[id];
                    if(j==1&&id==o.candidates[0].Work)donor.jobs--;
                    int prior=Catalog.Upkeep(donor);donor.jobs=Mathf.Max(0,donor.jobs-1);
                    delta+=Catalog.Upkeep(donor)-prior;
                }
                o.payroll[k]=delta;
            }
            o.crewCount=Mathf.Min(works.crew,o.candidates.Count);
            o.crewCost=o.payroll[o.crewCount];o.pickups=o.rounds[o.crewCount];
            Round(o.crewCount);
            foreach(var pair in study.requests){
                int id=pair.Key;
                if(!study.reachable.Contains(id)&&pair.Value.units>0)o.unreachable.Add(id);
                o.marks[id]=study.Supply(id)-pair.Value.units;
            }
            foreach(int id in study.affected){
                int change=study.Supply(id)-tiles[id].coverage.x;
                if(change!=0)o.marks[id]=change;
            }
            Round(o.crewCount,true);o.reserved=study.Served;
            study.Collect(full:true);o.wasteFull=study.Served;
        }
        string CrewLoss(Citizen c,int prior){
            if(c.Work<0)return "Available locally";
            var t=tiles[c.Work];t.jobs=Mathf.Max(0,t.jobs-prior);
            var after=t;after.jobs=Mathf.Max(0,after.jobs-1);
            string loss=Catalog.Response(t.kind)?$"{Catalog.ReadyCapacity(t)-Catalog.ReadyCapacity(after)} units":
                t.kind==Kind.School?$"{Catalog.PupilsPerTeacher} seats":"1 worker";
            return $"{t.kind} {Location(c.Work)} loses {loss}";
        }
        void CrewSheet(float x,float y){
            var o=orderQuote;int id=o.yardId;
            if(PlannerButton(R(x,y,114,29),"‹ Works")){blockTab=4;return;}
            bool live=id>=0&&tiles[id].kind==Kind.Waste;
            Txt(R(x+120,y,180,29),id<0?"Choose a yard":(live?"Yard ":"Draft ")+Location(id),14,TypeInk,true);
            Txt(R(x,y+32,300,23),$"Need {o.wasteNeed} · Full {o.wasteFull} · Out of reach {o.unreachable.Count}",13,SecondaryInk);
            for(int i=0;i<3;i++){
                bool valid=i<=o.candidates.Count;
                if(PlannerButton(R(x+i*101,y+57,98,30),valid?$"+{i}  ·  {o.rounds[i]}":"N/A",valid&&o.crewCount==i)&&valid){
                    works.crew=i;
                    if(i>0&&works.waste>=0)works.active=true;
                    ReviewQuote();return;
                }
            }
            Txt(R(x,y+90,300,23),$"{Dollars(o.crewCost)}/mo · Existing first {o.reserved}",13,TypeInk,true);
            for(int k=0;k<2;k++){
                float top=y+116+k*67;
                if(k>=o.candidates.Count){Txt(R(x,top,300,25),"No further eligible worker",13,SecondaryInk);break;}
                var worker=o.candidates[k];
                Txt(R(x,top,193,28),worker.Name,13,TypeInk,true);
                Txt(R(x,top+29,300,24),CrewLoss(worker,k==1&&worker.Work==o.candidates[0].Work?1:0),12,SecondaryInk);
                if(live&&k==0&&PlannerButton(R(x+195,top,105,28),worker.Work<0?"Hire now":"Transfer")){
                    if(midnightPending)return;
                    if(!sim.Recruit(id,worker.Id,worker.Work))Notify("Staffing changed · review candidates");
                    else works.crew=Mathf.Max(0,works.crew-1);
                    ReviewQuote();return;
                }
            }
            if(sim.LastWaste is {} day){
                long today=0,old=0;
                foreach(var stop in day.loads)if(stop.arrears)old+=stop.units;else today+=stop.units;
                Txt(R(x,y+252,300,43),$"City pickups {today}/{day.newWaste} today\nOld pile {day.opening} · cleared {old}",13,TypeInk);
            }
            Txt(R(x,y+302,300,48),live?"Preview only. Confirm each worker here.\nOffers refresh after each hire.":"Hire individually after the yard opens.\nCandidates may change before then.",12,SecondaryInk);
        }
    }
}
