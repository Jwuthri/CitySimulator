using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
namespace Haven
{
    public sealed partial class CitySim
    {
        internal void Roster(int lot,bool jobs,List<Citizen> output)
        {
            output.Clear();
            if((uint)lot>=map.Length)return;
            if(jobs){
                for(int i=0;i<living;i++)if(residents[i].Work==lot)output.Add(residents[i]);
            }else for(int j=0;TryResident(lot,j,out var c);j++)output.Add(c);
        }
    }
    public sealed partial class Mayor
    {
        Rect residentsKey;
        CitySim rosterCity;
        int rosterLot=-1,rosterPage,rosterRevision=-1,rosterAverage;
        bool rosterJobs,rosterWasJobs;
        readonly List<Citizen> occupants=new List<Citizen>(128);
        void ReadRoster(){
            if(rosterCity==sim&&rosterRevision==sim.Revision&&rosterLot==selected&&rosterWasJobs==rosterJobs)return;
            sim.Roster(selected,rosterJobs,occupants);
            rosterCity=sim;rosterRevision=sim.Revision;rosterLot=selected;rosterWasJobs=rosterJobs;
            int sum=0;
            foreach(var c in occupants)sum+=c.Happiness;
            rosterAverage=RoundToInt(sum/(float)Max(1,occupants.Count));
        }

        void ListOccupants(bool jobs){
            if((uint)selected>=tiles.Length)return;
            employeeId=staffFilter=0;hiring=choosing=showEfficiency=false;rosterJobs=jobs;rosterPage=0;panel=Panel.Occupants;ReadRoster();
        }
        void OccupantPanel(float x,float y){
            if((uint)selected>=tiles.Length){Close();return;}
            ReadRoster();
            Card(R(x,y,351,580));
            Icon(19,x+32,y+31,23,Mint);
            Txt(R(x+53,y+13,231,36),rosterJobs?"Employees":"Residents",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            x+=22;y+=66;
            if(rosterJobs){
                if(Catalog.Mixed(tiles[selected])&&Button(R(x+154,y-53,111,35),"Residents")){
                    ListOccupants(false);return;
                }
                StaffPanel(x,y);return;
            }
            if(Catalog.Mixed(tiles[selected])){
                if(Button(R(x,y,148,32),"Residents",!rosterJobs))ListOccupants(false);
                if(Button(R(x+158,y,148,32),"Shop staff",rosterJobs))ListOccupants(true);
            }else Txt(R(x,y,303,32),ProjectName(tiles[selected])+"    ·    "+Location(selected),14,Muted,true);
            y+=39;
            int n=occupants.Count;
            int present=0;
            foreach(var current in occupants){
                bool here=current.Destination(localTime)==selected&&(!current.Trip(localTime,out _,out _,out _)||current.Work==selected);
                if(here)present++;
            }
            Txt(R(x,y,137,30),present+" / "+n+" here now",14,White,true);
            if(n>0)Txt(R(x+105,y,201,30),"Avg. happiness   "+rosterAverage+"%",14,MoodColor(rosterAverage),true,2);
            y+=38;
            const int pageSize=6;
            int pages=Max(1,(n+pageSize-1)/pageSize);
            rosterPage=Clamp(rosterPage,0,pages-1);
            if(n==0)Txt(R(x,y,306,54),"No occupants here yet.",14,Muted,false,1);
            for(int k=0;k<pageSize;k++){
                int index=rosterPage*pageSize+k;
                if(index>=n)break;
                var c=occupants[index];
                Rect r=R(x,y+58*k,306,53);
                ListRow(r);
                Portrait(x+6,r.y+5,43,StreetActor.Look(c),c.Id);
                Txt(R(x+59,r.y+4,181,23),c.Name,15,White,true);
                Txt(R(x+59,r.y+26,183,23),c.Age+"   ·   "+ActivityAt(c),12,Muted);
                Txt(R(x+238,r.y,57,53),c.Happiness+"%",15,MoodColor(c.Happiness),true,2);
                if(Action(r,"Open profile   /   "+c.Need)){ShowPerson(selected,index,rosterJobs);return;}
            }
            y+=355;
            if(Button(R(x,y,142,39),"Back to building")){panel=Panel.Inspect;return;}
            if(pages>1){
                if(Button(R(x+152,y,42,39),"‹"))rosterPage=(rosterPage+pages-1)%pages;
                Txt(R(x+194,y,70,39),(rosterPage+1)+" / "+pages,13,Muted,true,1);
                if(Button(R(x+264,y,42,39),"›"))rosterPage=(rosterPage+1)%pages;
            }
        }
    }
}

namespace Haven
{
    public sealed partial class CitySim
    {
        internal void Visits(int lot,List<Citizen> output)
        {
            output.Clear();
            for(int i=0;i<living;i++)if(residents[i].ClinicLot==lot)output.Add(residents[i]);
            output.Sort((a,b)=>a.StartMinute==b.StartMinute?a.Id.CompareTo(b.Id):a.StartMinute.CompareTo(b.StartMinute));
        }
    }

    public sealed partial class Mayor
    {
        readonly List<Citizen> visits=new List<Citizen>();
        CitySim visitCity;
        int visitLot,visitRevision,visitPage;

        void ReadVisits(){
            if(visitCity==sim&&visitLot==selected&&visitRevision==sim.Revision)return;
            sim.Visits(selected,visits);
            visitCity=sim;visitLot=selected;visitRevision=sim.Revision;
        }

        int careTab,chartId;
        void OpenCare(int tab=0,int patient=0){
            careTab=tab;chartId=patient;visitPage=0;panel=Panel.Care;
        }
        static string CareTime(int minute){
            if(minute==Visit.Pending)return "Pending";
            int days=FloorToInt(minute/1440f);
            return ClockText(minute-days*1440)+(days==0?"":" ("+Signed(days)+"d)");
        }

        void CarePanel(float x,float y){
            ReadVisits();
            var t=tiles[selected];
            int now=(int)(localTime*60),waiting=0,busy=0,treated=0,minutes=0,longest=0,beds=0,units=0,critical=0;
            Citizen chart=default;
            foreach(var c in visits){
                var v=c.Visit;
                if(c.Id==chartId)chart=c;
                if(v.Call>now)continue;
                if(v.Emergency && v.Dispatch<=now && now<v.Arrival+10)units++;
                if(v.Emergency && v.Finish>now)critical++;
                if(v.Arrival>now)continue;
                if(v.Start>now){waiting++;continue;}
                if(v.Start>=0){
                    int wait=v.Start-v.Arrival;
                    minutes+=wait;longest=Max(longest,wait);treated++;
                }
                if(v.Finish>now)busy++;
                if(v.Bed>0 && v.Leave>now)beds++;
            }
            ResponseHistory(chart.Id);
            int staff=sim.Report(selected).Crew.OnDuty(now);
            Card(R(x,y,351,580));
            Icon((int)Kind.Clinic,x+32,y+32,22,Rose);
            Txt(R(x+53,y+12,235,38),"Patient care",19,White,true);
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            x+=22;y+=60;
            void LineItem(int dy,string label,string value,Color color){
                Txt(R(x,y+dy,176,28),label,14,Muted);
                Txt(R(x+142,y+dy,164,28),value,14,color,true,2);
            }
            void TileStat(int column,int dy,string label,string value,Color color){
                float left=x+column*157;
                Fill(R(left,y+dy,149,76),Soft,10);
                Txt(R(left+12,y+dy+7,127,22),label,13,Muted,true);
                Txt(R(left+12,y+dy+30,127,38),value,22,color,true);
            }
            if(Button(R(x,y,100,34),"Overview",careTab==0))OpenCare();
            if(Button(R(x+105,y,99,34),"Patients",careTab==1))OpenCare(1);
            if(Button(R(x+209,y,97,34),"Shifts",careTab==2))OpenCare(2);
            y+=49;
            if(careTab==0){
                LineItem(0,ClockText(now)+"   ·   24h service",staff==0?"No staff on duty":staff+" on duty",staff==0?Rose:Mint);
                TileStat(0,44,"Waiting",waiting.ToString(),waiting>0?Gold:White);
                TileStat(1,44,"Avg. wait today",treated==0?"—":(minutes/(float)treated).ToString("0.#")+" min",Mint);
                TileStat(0,128,"In treatment",busy+" / "+Catalog.Rooms(t),White);
                TileStat(1,128,"Beds in use",beds+" / "+Catalog.Beds(t),White);
                LineItem(220,"Critical cases",critical.ToString(),critical>0?Rose:White);
                LineItem(254,"Ambulances out",units+" / "+Catalog.Ambulances(t),White);
                LineItem(288,"Longest wait today",treated==0?"—":longest+" min",Gold);
                Txt(R(x,y+329,306,22),"Arrival to treatment · "+treated+" starts today",13,Muted);
                if(PrimaryButton(R(x,y+368,306,37),"View patients   ›"))OpenCare(1);
            }else if(careTab==2){
                LineItem(0,"Clinical positions",t.jobs+" / "+Catalog.JobCapacity(t),Mint);
                for(int k=0;k<3;k++){
                    int start=k*480,n=sim.Report(selected).Crew.OnDuty(start),dy=48+k*85;
                    Fill(R(x,y+dy,306,75),Soft,10);
                    Txt(R(x+13,y+dy+8,175,26),k==0?"Night":k==1?"Day":"Evening",16,White,true);
                    Txt(R(x+13,y+dy+35,175,24),ClockText(start)+" – "+ClockText(start+480),13,Muted);
                    Txt(R(x+150,y+dy+8,142,26),n+" clinicians",15,n==0?Rose:Mint,true,2);
                    Txt(R(x+150,y+dy+35,142,24),now/480==k?"On duty now":n==0?"Uncovered":"Scheduled",13,Muted,false,2);
                }
                LineItem(320,"Open positions",(Catalog.JobCapacity(t)-t.jobs).ToString(),Gold);
                if(Button(R(x,y+373,306,34),"Operations & history   ›"))OpenReports();
            }else if(chart.Id!=0){
                var v=chart.Visit;
                Portrait(x,y,44,StreetActor.Look(chart),chart.Id);
                Txt(R(x+56,y,245,23),chart.Name,17,White,true);
                Txt(R(x+56,y+23,245,22),v.Service+"  ·  "+v.Priority+"  ·  "+v.Status(now),13,v.Emergency?Rose:Mint,true);
                int loss=v.Loss(now);
                TileStat(0,60,"Delay · "+v.Target+"m target",v.Delay(now)+" min",v.Delay(now)>v.Target?Rose:Gold);
                TileStat(1,60,"Health lost",loss+" pts",loss>0?Rose:Mint);
                LineItem(148,"Request",CareTime(v.Call),White);
                LineItem(177,v.Emergency?"Ambulance "+(v.Unit>0?"#"+v.Unit:""):"Travel",v.Emergency?CareTime(v.Dispatch):v.Travel+" min",White);
                LineItem(206,"Arrival",CareTime(v.Arrival),White);
                LineItem(235,"Care starts",CareTime(v.Start),Mint);
                LineItem(264,v.Bed>0?"Bed "+v.Bed+" · discharge":"Departure",CareTime(v.Leave),White);
                LineItem(293,"Queue so far",Max(0,Min(now,v.Start)-v.Arrival)+" min",Gold);
                LineItem(322,v.Specialist?"Specialist":"Clinician",v.Provider==0?"Pending":Haven.Names.FullName(v.Provider),Muted);
                LineItem(351,v.Emergency?"Mortality risk":"Care benefit",v.Emergency?v.Risk(chart.Health,now)+"%":"+"+v.Benefit+" on discharge",v.Emergency?Rose:Mint);
                if(Button(R(x,y+385,147,32),"‹  Patients"))chartId=0;
                if(v.Emergency&&now>=v.Dispatch&&now<v.Arrival&&!RealRegion.Active){
                    if(PrimaryButton(R(x+155,y+385,151,32),"Ambulance"))FollowAmbulance(chart);
                }else if(PrimaryButton(R(x+155,y+385,151,32),"Profile")){
                    for(int slot=0;sim.TryResident(chart.Home,slot,out var person);slot++)
                        if(person.Id==chart.Id){ShowPerson(chart.Home,slot);return;}
                }
            }else{
                LineItem(0,"Today & overnight",visits.Count+" patients",White);
                const int size=5;
                int pages=Max(1,(visits.Count+size-1)/size);
                visitPage=Clamp(visitPage,0,pages-1);
                if(visits.Count==0)Txt(R(x,y+85,306,90),"No patients scheduled.",15,Muted,false,1);
                for(int k=0;k<size && visitPage*size+k<visits.Count;k++){
                    var c=visits[visitPage*size+k];var v=c.Visit;
                    Rect r=R(x,y+41+k*65,306,58);
                    ListRow(r);
                    Txt(R(x+12,r.y+5,180,24),c.Name,15,White,true);
                    Txt(R(x+160,r.y+5,134,24),v.Status(now),13,v.Emergency?Rose:Mint,true,2);
                    Txt(R(x+12,r.y+30,282,22),v.Priority+"   ·   "+(now<v.Call?CareTime(v.Call)+" request":v.Delay(now)+" min delay   ·   "+v.Loss(now)+" pts lost"),13,Muted);
                    if(Action(r,"Patient timeline"))chartId=c.Id;
                }
                if(pages>1){
                    if(Button(R(x,y+378,56,33),"‹"))visitPage=(visitPage+pages-1)%pages;
                    Txt(R(x+62,y+378,182,33),(visitPage+1)+" / "+pages,14,Muted,true,1);
                    if(Button(R(x+250,y+378,56,33),"›"))visitPage=(visitPage+1)%pages;
                }
            }
            if(Button(R(x,y+428,147,30),"Building"))panel=Panel.Inspect;
            if(Button(R(x+155,y+428,151,30),"Staff roster"))ListOccupants(true);
        }
    }
}

namespace Haven
{
    public sealed partial class Mayor
    {
        int reportPeriod;
        void OpenReports(){reportPeriod=0;panel=Panel.Operations;}
        void OperationsPanel(float x,float y){
            var r=sim.Report(selected);
            bool medical=r.Kind==Kind.Clinic,school=r.Kind==Kind.School;
            bool shop=Catalog.Business(r.Kind);
            Card(R(x,y,351,580));
            Txt(R(x+22,y+13,265,37),medical?"Hospital operations":school?"School operations":shop?"":"Workforce",18,White,true);
            if(shop){
                string firm=(r.Bankrupt?"Premises to let":FirmNames.Name(selected,tiles[selected],r.Brand))+"  ›";
                Txt(R(x+22,y+13,184,37),firm,Fit(firm,184,18),White,true);
                if(Action(R(x+18,y+13,190,37),"About this business")){ShowBusiness(selected);return;}
            }
            if(Sym(R(x+299,y+13,38,38),24,"Close")){Close();return;}
            if(shop&&Button(R(x+211,y+15,81,34),r.Kind==Kind.Offices?"Terms":"Supply",reportPeriod==4))reportPeriod=4;
            x+=22;y+=63;
            if(Button(R(x,y,77,34),"Plan",reportPeriod==0))reportPeriod=0;
            if(Button(R(x+83,y,62,34),"Day",reportPeriod==1))reportPeriod=1;
            if(Button(R(x+151,y,78,34),"Month",reportPeriod==2))reportPeriod=2;
            if(Button(R(x+235,y,71,34),"Year",reportPeriod==3))reportPeriod=3;
            if(reportPeriod==4&&shop){SupplyPanel(x,y+50,r);return;}
            var a=reportPeriod==0?r.Today:reportPeriod==1?r.Yesterday:reportPeriod==2?r.LastMonth:r.LastYear;
            y+=50;
            float line=y+38;
            void Stat(string label,string value,Color? color=null){
                Txt(R(x,line,172,27),label,14,Muted);
                Txt(R(x+146,line,160,27),value,14,color??White,true,2);
                line+=32;
            }
            Txt(R(x,y,306,26),reportPeriod==0?"Today’s forecast":reportPeriod==1?"Yesterday":reportPeriod==2?"Last completed month":"Last completed year",15,Mint,true);
            if(a.Days==0){
                Txt(R(x,y+91,306,60),"No completed period yet.",14,Muted,false,1);
            }else{
                Stat("Staff per day",(a.Staff/(float)a.Days).ToString("0.#"));
                Stat("Missed shifts",a.Absent.ToString("N0"));
                if(reportPeriod!=0)Stat("Efficiency",a.ShiftCapacity==0?"—":(a.ShiftOutput/(float)a.ShiftCapacity).ToString("0.#")+"%",Mint);
                if(reportPeriod==0){
                    Stat("Monthly payroll","$"+r.Payroll.ToString("N0"));
                    Stat("Trained staff",r.Qualified+" / "+a.Staff);
                    Stat("Average fatigue",a.Staff==0?"—":r.Fatigue/a.Staff+"%");
                }
                line+=10;
                if(medical){
                    Stat("Care requests",a.Cases.ToString("N0"));
                    Stat("Critical calls",a.Critical.ToString("N0"));
                    Stat("Treatments started",a.Starts.ToString("N0"));
                    Stat("Mean queue time",a.Starts==0?"—":a.Wait/a.Starts+" min",Mint);
                    Stat("Patient-days harmed",a.Late.ToString("N0"),a.Late>0?Rose:White);
                    Stat("City deaths in care",sim.State.HospitalDeaths+" all time");
                }else if(school){
                    if(reportPeriod==0){
                        Stat("Staffed classrooms",a.Staff+" / "+Catalog.JobCapacity(tiles[selected]));
                        Stat("Enrollment",r.Enrollment+" / "+a.Staff*Catalog.PupilsPerTeacher);
                        Stat("Unplaced pupils",r.TurnedAway.ToString(),r.TurnedAway>0?Gold:Mint);
                        Stat("Pupils per teacher",a.Staff==0?"—":(r.Enrollment/(float)a.Staff).ToString("0.#"));
                    }
                    Stat("Student days",a.Attendance.ToString("N0"));
                    Stat("Graduates",a.Graduates.ToString("N0"));
                }else if(shop){
                    if(reportPeriod==0){
                        if(r.Kind==Kind.Offices){
                            Stat("Clients seeking service",r.Demand.ToString("N0"));
                            Stat("Service capacity",r.ServiceLimit.ToString("N0"));
                        }else{
                            Stat("Stock after sales",r.ClosingStock.ToString("N0"));
                            Stat("Inventory delivered",r.Delivered.ToString("N0"));
                        }
                        Stat(r.Bankrupt?"To let from":"Cash balance",r.Bankrupt?"Day "+r.ClosedUntil:"$"+r.Capital.ToString("N0"),r.Bankrupt?Rose:Mint);
                    }
                    Stat(r.Kind==Kind.Shops?"Customers":r.Kind==Kind.Offices?"Clients":"Orders filled",a.Customers.ToString("N0"));
                    Stat("Revenue","$"+a.Revenue.ToString("N0"));
                    Stat("Profit","$"+a.Profit.ToString("N0"),a.Profit<0?Rose:Mint);
                }
            }
            if(Button(R(x,y+407,147,38),"Building"))panel=Panel.Inspect;
            if(PrimaryButton(R(x+155,y+407,151,38),medical?"Patient care":"Staff roster")){
                if(medical)OpenCare();else ListOccupants(true);
            }
        }
    }
}
