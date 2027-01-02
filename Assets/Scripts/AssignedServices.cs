using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        readonly List<int> providers=new(),schoolChildren=new();
        int providerPage;
        Citizen servicePerson;
        bool assigned;
        void AssignProvider(){
            assigned=false;servicePerson=default;providers.Clear();schoolChildren.Clear();
            if(detail<=0||detail>=6)return;
            if(detail>=3){
                for(int n=0;sim.TryResident(selected,n,out var c);n++){
                    if(detail==4){
                        if(c.Age<6||c.Age>=18)continue;
                        schoolChildren.Add(c.Id);
                        if(c.Id==pupilId||servicePerson.Id==0||servicePerson.Id!=pupilId&&servicePerson.School>=0&&c.School<0)servicePerson=c;
                    }else if(detail==5&&c.ClinicLot>=0){sourceLot=c.ClinicLot;servicePerson=c;assigned=true;break;}
                    else if(detail==3){
                        int destination=c.Park>=0&&c.Daytime==c.Park?c.Park:c.LeisureTrip.Valid?c.LeisureTrip.Lot:-1;
                        if(destination<0||tiles[destination].kind!=Kind.Park)continue;
                        sourceLot=destination;servicePerson=c;assigned=true;break;
                    }
                }
                if(detail!=4)return;
                if(servicePerson.Id>0){pupilId=servicePerson.Id;sourceLot=servicePerson.School;assigned=sourceLot>=0;}
            }
            var kind=ServiceKinds[detail];
            for(int j=0;j<sim.BuildingCount;j++){
                int id=sim.BuildingId(j);var plant=tiles[id];
                if(plant.kind!=kind)continue;
                if(kind!=Kind.School&&(plant.group==0||plant.group!=tiles[selected].group||plant.build>0||Catalog.Supply(plant)==0))continue;
                providers.Add(id);
            }
            providers.Sort((a,b)=>{
                int d=Journey.Blocks(selected,a,N).CompareTo(Journey.Blocks(selected,b,N));
                return d==0?a.CompareTo(b):d;
            });
            providerPage=Clamp(providerPage,0,Max(0,(providers.Count-1)/4));
        }
        string Admission(int id,Citizen child,out bool fund)=>Admission(id,child,out fund,out _);
        string Admission(int id,Citizen child,out bool fund,out bool needsStaff){
            var site=tiles[id];fund=needsStaff=false;
            if(child.School==id)return "Enrolled here";
            if(site.build>0)return "Under construction";
            if(site.group==0||site.group!=tiles[child.Home].group)return "Different street network";
            if(!site.power||!site.water)return "Needs water or power";
            if(Catalog.Independent(site)&&Journey.HouseholdTier(child,tiles[child.Home])<2)return "Tuition out of reach";
            var active=site;active.serviceCut=0;active.departmentCut=0;
            if(Journey.ServiceDistance(child.Home,id,active,N,wallet.Outreach)==int.MaxValue)return "Outside catchment";
            if(Catalog.Funding(site)==0&&site.departmentCut>=100&&!Catalog.Independent(site))return "Education budget closed";
            fund=child.School<0&&!Catalog.Independent(site)&&CanEdit(id)&&site.serviceCut>site.departmentCut;
            if(Catalog.Funding(site)==0)return "Local budget closed";
            if(site.jobs==0){needsStaff=true;return "No teachers on duty";}
            if(sim.Report(id).Enrollment>=site.jobs*Catalog.PupilsPerTeacher){
                if(!fund&&child.School<0&&!Catalog.Independent(site)&&CanEdit(id)&&site.quality<3&&site.jobs>=Catalog.JobCapacity(site)){
                    var next=site;next.quality++;
                    fund=Catalog.JobCapacity(next)>site.jobs;
                }
                needsStaff=site.jobs<Catalog.JobCapacity(site);
                return "All staffed seats taken";
            }
            fund=false;return child.School>=0?"Other school chosen":"Waiting for placement";
        }
        readonly List<Citizen> teachers=new();
        // A funded vacancy is not a staffed classroom. Give unemployed
        // applicants priority. A transfer always takes a separate player action.
        bool TeachingCandidate(int id,out Citizen hire){
            hire=default;
            var t=tiles[id];
            if(t.kind!=Kind.School||t.build!=0||t.jobs>=Catalog.JobCapacity(t)||!CanEdit(id)||t.mapped)return false;
            int best=int.MaxValue;
            for(int i=0;i<2&&best==int.MaxValue;i++){
                sim.Candidates(id,i==1,teachers);
                foreach(var c in teachers){
                    if(c.Work>=0&&(Catalog.Civic(tiles[c.Work])||c.Career.PlayerContract))continue;
                    int distance=Journey.Blocks(id,c.Home,N);
                    if(distance>=best)continue;
                    hire=c;best=distance;
                }
            }
            return best!=int.MaxValue;
        }
        void FillClassroom(int site,Citizen candidate){
            if(!sim.Recruit(site,candidate.Id,candidate.Work)){Notify("Applicant no longer available");return;}
            serviceRevision=-1;ReadSource();FrameService();
            InvalidateDailyRoutes();traffic.Refresh();view.Changed();RefreshMap();
            Notify(assigned?"Teacher hired   ·   School place assigned":"Teacher hired   ·   Check remaining demand");
        }
        int SeatPrice(Tile t){
            if(t.serviceCut>t.departmentCut)return 0;
            t.quality++;return UpgradeCost(t);
        }
        void EditSchool(int id,bool convert){
            var plan=tiles[id];
            if(plan.kind!=Kind.School||plan.mapped||!CanEdit(id)||plan.build>0)return;
            int cost=0;
            if(convert){
                if(plan.design==5)return;
                plan.privateSchool=!plan.privateSchool;
            }else{
                if(Catalog.Independent(plan))return;
                if(plan.serviceCut>plan.departmentCut)plan.serviceCut=0;
                else if(plan.quality<3){cost=SeatPrice(plan);plan.quality++;}
                else return;
            }
            if(cost>wallet.Money){Notify("Insufficient funds");return;}
            var edit=new Edit{price=cost};edit.ids.Add(id);edit.before.Add(tiles[id]);
            sim.TrackQueue(id,id,plan,plan.group,0,cost);
            Record(edit);tiles[id]=plan;wallet.Money-=cost;ApplyEdit(edit);
            serviceRevision=-1;
            if(detail==4){
                ReadSource();FrameService();
                Notify(assigned?"School place assigned":"Posts funded   ·   Check hiring and demand");
            }else Notify(Catalog.Independent(plan)?"Tuition funded   ·   Middle and high incomes":"Public school   ·   Open admissions");
        }
        void ProviderPanel(){
            if(detail!=1&&detail!=2&&(detail!=4||servicePerson.Id<=0))return;
            bool school=detail==4;
            float x=40,y=111;
            LotCard(R(22,100,341,416));
            Txt(R(x,y,308,32),school?servicePerson.Name:"Shared "+(detail==1?"power":"water")+" network",18,White,true);
            if(school){
                Txt(R(x,y+36,247,27),servicePerson.Income+" income   ·   "+(assigned?"Enrolled":"Needs a place"),14,assigned?Mint:Gold);
                if(schoolChildren.Count>1&&Button(R(x+246,y+34,59,30),"Next")){
                    pupilId=schoolChildren[(schoolChildren.IndexOf(pupilId)+1)%schoolChildren.Count];serviceRevision=-1;ReadSource();FrameService();return;
                }
            }else{
                sim.CapacityAt(selected,ServiceKinds[detail],out int used,out int cap);
                Txt(R(x,y+36,306,27),tiles[selected].group==0?"No connected network":cap>=used?(cap-used).ToString("N0")+" units spare":(used-cap).ToString("N0")+" unit shortfall",15,cap<used?Gold:Mint,true);
            }
            int total=0;
            if(!school)foreach(int id in providers)total+=Catalog.Supply(tiles[id]);
            if(providers.Count==0)Txt(R(x,y+104,304,30),school?"No school sites":"No local plants on this network",14,Gold);
            for(int n=providerPage*4;n<Min(providers.Count,providerPage*4+4);n++){
                int id=providers[n];var t=tiles[id];
                float top=y+78+n%4*65;
                Fill(R(x,top-3,304,1),Line);
                bool fund=false,needsStaff=false;
                string state=school?Admission(id,servicePerson,out fund,out needsStaff):Catalog.Supply(t).ToString("N0")+" units   ·   "+RoundToInt(100f*Catalog.Supply(t)/Max(1,total))+"% of local output";
                Txt(R(x,top+1,202,24),(school?(Catalog.Independent(t)?"Private":"Public"):Catalog.Choice(t.kind,t.design))+"   "+Location(id),14,id==sourceLot?Mint:White,true);
                Txt(R(x,top+25,219,25),state,13,Pearl);
                int price=fund?SeatPrice(t):0;
                var candidate=default(Citizen);
                bool vacancy=school&&!assigned&&!fund&&needsStaff&&TeachingCandidate(id,out candidate);
                string action=vacancy?candidate.Work>=0?"Transfer":"Hire":fund?price>0?Money(price):"Restore":"View";
                if(Button(R(x+211,top+7,92,34),action)){
                    if(vacancy)FillClassroom(id,candidate);
                    else if(fund)EditSchool(id,false);
                    else{InspectLot(id);GoToLot(id,142);}
                    return;
                }
                if(vacancy&&R(x+211,top+7,92,34).Contains(mouseUI))
                    tip=(candidate.Work<0?"Hire ":"Transfer ")+candidate.Name+(candidate.Work<0?"":" from "+Location(candidate.Work))+" to open up to "+Catalog.PupilsPerTeacher+" places";
                if(fund&&R(x+211,top+7,92,34).Contains(mouseUI))tip=price==0?"Restore local funding. A teacher must fill each post.":"Expand classrooms. Hiring still depends on available teachers.";
            }
            if(!school){
                sim.CapacityAt(selected,ServiceKinds[detail],out _,out int cap);
                Txt(R(x,y+343,306,23),"Regional supply   "+Max(0,cap-total).ToString("N0")+" units",14,Muted);
            }else Txt(R(x,y+343,302,23),"Private seats require middle or high income.",13,Muted);
            if(providers.Count>4&&Button(R(x,y+369,303,28),"More sites   ·   "+(providerPage+1)+" / "+((providers.Count+3)/4)))providerPage=(providerPage+1)%((providers.Count+3)/4);
        }
        void PickupReport(int id){
            var log=sim.LastWaste;const float x=40,y=123;
            LotCard(R(x-18,y-12,344,352));
            Txt(R(x,y,308,28),"Waste   /   Last completed day",17,White,true);
            var book=sim.Cleaning;
            int runs=0;
            for(int j=0;j<book.CountRuns;j++)if(book.Route(j).depot==id)runs++;
            Fill(R(x,y+271,306,1),Line);
            Txt(R(x,y+281,306,21),$"Sweeping today   ·   {runs} yard routes",14,White,true);
            Txt(R(x,y+304,306,21),$"Citywide   ·   {book.Planned:N0} sections scheduled",13,Muted);
            if(log?.loads==null){Txt(R(x,y+55,308,34),"Run one full day to record collections.",14,Muted);return;}
            long here=0,old=0;int stops=0;
            foreach(var stop in log.loads)if(stop.depot==id){here+=stop.units;if(stop.arrears)old+=stop.units;stops++;}
            Txt(R(x,y+43,306,26),here.ToString("N0")+" units    ·    "+old+" from backlog",15,Mint,true);
            Txt(R(x,y+71,306,26),stops+" pickups    ·    "+((here+Transit.Payload-1)/Transit.Payload)+" loads of up to "+Transit.Payload,14,Pearl);
            Fill(R(x,y+114,306,1),Line);
            Txt(R(x,y+134,306,24),"Citywide balance",15,White,true);
            Txt(R(x,y+166,306,24),$"{log.opening:N0} previous   +   {log.newWaste:N0} generated",14,Pearl);
            long loaded=log.Collected;
            Txt(R(x,y+195,306,24),$"{loaded:N0} picked up   +   {log.backlog:N0} left",14,Pearl);
            long gap=log.opening+log.newWaste-loaded-log.backlog-log.overflow;
            Txt(R(x,y+236,306,25),gap!=0?"Difference   "+gap:log.overflow>0?log.overflow+" over storage limit":"All waste accounted for",14,gap==0&&log.overflow==0?Mint:Gold,true);
        }
    }
}
