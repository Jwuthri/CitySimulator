using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        [Serializable]
        sealed class JobWatch {
            public int id,day,home,lot,source,salary,employed,staff,former,start,last;
            public int attended,due;
            public Kind sourceKind;
            public string name,first,month,quarter;
            internal JobWatch Copy()=>(JobWatch)MemberwiseClone();
            internal static JobWatch Start(CitySim city,int lot,Citizen before,int minute){
                city.TryCitizen(before.Id,out var c);
                return new JobWatch{id=before.Id,home=before.Home,lot=lot,source=before.Work,
                    day=city.State.Day,last=city.State.Day-1,name=before.Name,salary=c.Salary,
                    sourceKind=before.Work<0?Kind.Empty:city.Tiles[before.Work].kind,
                    staff=city.Report(lot).Crew.Hired,former=before.Work<0?0:city.Report(before.Work).Crew.Hired,
                    employed=city.Stats.Employed,start=city.State.Day+(minute>c.ShiftStart?1:0)};
            }
            internal string Status(CitySim city,bool valid,out Citizen c){
                if(!city.TryCitizen(id,out c))return "Resident missing";
                if(!valid)return "Site replaced";
                var r=city.Report(lot);
                if(r.Bankrupt||r.Crew.Positions==0)return "Closed";
                if(c.Work!=lot)return r.Crew.Hired>=staff?"Replaced":c.HasJob?"Changed job":"Left job";
                return c.Home==home?"Retained":"Moved home";
            }
            internal string Reading(CitySim city,bool valid){
                string status=Status(city,valid,out var c);
                string current=valid?city.Report(lot).Crew.Hired.ToString():"—";
                string formerCount=source<0?"":city.Tiles[source].kind==sourceKind?" / "+city.Report(source).Crew.Hired:" / —";
                string pay=c.Id==id?Money(c.Salary):"—";
                return $"{status}  ·  {attended}/{due}  ·  {pay}  ·  {current}{formerCount}";
            }
            internal void CloseDay(CitySim city,bool valid,string trip){
                int today=city.State.Day;
                if(today<start||today<=last||today>=day+90)return;
                last=today;
                string status=Status(city,valid,out var c);
                if(valid&&c.Work==lot&&c.Id==id){
                    due++;
                    if(!c.Absent)attended++;
                    if(string.IsNullOrEmpty(first))first=c.Absent?"Absent":trip??"Present on roster";
                }else if(string.IsNullOrEmpty(first))first=status;
                // Called just before midnight. The hiring day is the first interval.
                if(today+1==day+30)month=Reading(city,valid);
                if(today+1==day+90)quarter=Reading(city,valid);
            }
        }
        int resumeJob=-1;
        bool CanWatchJob(int lot)=>Watched(lot)>=0||streetReadings.Count<WatchLimit;
        bool NewWatch(int lot){
            int i=Watched(lot);
            return i<0?CanWatchJob(lot):streetReadings[i].job==null;
        }
        void FollowOption(float x,float y,int lot,ref bool follow){
            var box=R(x,y,306,34);
            if(!CanWatchJob(lot)){Txt(box,"Watch list full · hire without tracking",13,Pearl);follow=false;return;}
            string label=NewWatch(lot)?"Follow hire for 90 days":"Replace prior follow-up";
            if(Button(box,label+(follow?"  ·  On":"  ·  Off"),follow))follow=!follow;
        }
        JobWatch WatchHire(int lot,Citizen before){
            if(!CanWatchJob(lot)||!CardLot(lot))return null;
            int at=Watched(lot);
            if(at<0||!SameSite(streetReadings[at])){TrackStreet(lot);at=Watched(lot);}
            if(at<0)return null;
            cityEdits++;
            return streetReadings[at].job=JobWatch.Start(sim,lot,before,(int)(localTime*60));
        }
        // The payroll roster records attendance independently of transport.
        // A denied seat alone cannot prove an absence or a completed journey.
        string ShiftEvidence(Citizen c,int minute,out int line,out int stop,out bool parking){
            line=stop=-1;parking=false;
            if(minute<c.ShiftStart)return "Off duty · starts "+ClockText(c.ShiftStart);
            if(c.Absent)return "Absent · "+(c.ClinicLot>=0?"medical care":"recovery");
            if(c.Daytime!=c.Work)return "No work trip scheduled";
            if(c.MotorTrip){
                var stay=traffic.Parking.Stay(c.Id,false);
                parking=stay==null?traffic.Parking.missedDrivers.Contains(c.Id):stay.destination.id==c.Work&&stay.Missed;
                if(parking)return "Missed parking · check attendance";
                if(stay==null||stay.destination.id!=c.Work)return "No matching parking record";
                if(minute<stay.Inside)return "Parking reserved";
            }
            if(c.UsesTransit){
                bool pending=false;
                for(int leg=0;leg<c.LegCount;leg++){
                    if(!passengers.Find(c,false,out var ticket,leg)){
                        if(ticket.id!=c.Id||ticket.failure==0)return "Booking unconfirmed";
                        // A missed connection cancels seats on other legs too.
                        // Prefer the actual denied leg over a cancelled feeder.
                        line=ticket.network;stop=ticket.from;
                        if(ticket.failure!=4)return "Booking denied";
                    }else pending|=passengers.RideMinute(ticket,minute)<ticket.finish;
                }
                if(line>=0)return "Missed connection";
                if(pending)return "Trip scheduled";
            }
            if(minute<c.StartMinute)return "On the way";
            if(c.Home==c.Work)return "Working on site";
            if(c.Travel==TravelMode.Home||c.Outbound<=0)return "Present on roster";
            return "Arrived · "+c.Mode;
        }
        void RecordJobShifts(){
            foreach(var r in streetReadings){
                var w=r.job;
                if(w==null||wallet.Day>=w.day+90)continue;
                bool valid=SameSite(r);
                string trip=null;
                if(valid&&string.IsNullOrEmpty(w.first)&&wallet.Day>=w.start&&sim.TryCitizen(w.id,out var c)&&c.Work==w.lot)
                    trip=ShiftEvidence(c,1440,out _,out _,out _);
                w.CloseDay(sim,valid,trip);
            }
        }
        void ResumeJobButton(){
            if(resumeJob<0||panel!=Panel.None&&panel!=Panel.Inspect||tool!=0||midnightPending)return;
            int lot=resumeJob;
            if(!CardLot(lot)||Watched(lot)<0){resumeJob=-1;return;}
            var rect=R(W/2-110,BarTop-60,220,42);Card(rect);
            if(Button(R(rect.x+4,rect.y+4,172,34),"Return to hire")){
                resumeJob=-1;StreetCard(lot);addressTab=3;BeginJobs(lot,false);GoToLot(lot);
            }
            if(Sym(R(rect.x+181,rect.y+4,34,34),24,"Dismiss"))resumeJob=-1;
        }
        void JobFollowUp(JobSearch q,float x,float y){
            var w=q.watch;
            int at=Watched(w.lot);
            bool valid=at>=0&&streetReadings[at].job==w&&SameSite(streetReadings[at]);
            string status=w.Status(sim,valid,out var c);
            bool hired=valid&&c.Id==w.id&&c.Work==w.lot&&wallet.Day>=w.start;
            JobMarkers(q,c.Id==w.id?c.Home:w.home,w.lot);
            Card(R(x-14,y-10,360,390));
            void Row(int n,string label,Color color)=>Txt(R(x,y+42+n*25,332,24),label,13,color,true);
            if(Button(R(x,y,72,32),"Back")){LeaveJobs(true);return;}
            Txt(R(x+86,y,241,32),w.name,17,White,true);
            int line=-1,stop=-1;bool parking=false;
            string now=hired?ShiftEvidence(c,(int)(localTime*60),out line,out stop,out parking):status;
            if(valid&&wallet.Day<w.start)now="Off duty · starts tomorrow";
            if(hired&&localTime*60>=c.ShiftStart+480)now="Off duty · shift finished";
            Row(0,"Today   ·   "+now,Mint);
            Row(1,"First shift   ·   "+(string.IsNullOrEmpty(w.first)?"Pending":w.first),White);
            Row(2,"Status   ·   Attendance   ·   Pay   ·   Staff here / prior",Pearl);
            Row(3,"Hire   "+Money(w.salary)+"   ·   "+w.staff+(w.source<0?"":" / "+w.former)+" staff",Pearl);
            Row(4,"Now   "+w.Reading(sim,valid),White);
            Row(5,"30d   "+(string.IsNullOrEmpty(w.month)?"Pending":w.month),Pearl);
            Row(6,"90d   "+(string.IsNullOrEmpty(w.quarter)?"Pending":w.quarter),Pearl);
            Row(7,$"City employed   {w.employed} → {sim.Stats.Employed}",White);
            if(Button(R(x,y+254,102,34),"Home"))GoToLot(c.Id==w.id?c.Home:w.home);
            if(Button(R(x+109,y+254,102,34),"Work"))GoToLot(w.lot);
            if(w.source>=0&&Button(R(x+218,y+254,112,34),"Prior job"))GoToLot(w.source);
            if(Button(R(x,y+303,143,39),"Compare jobs")){q.watch=null;q.revision=-1;return;}
            bool ride=(uint)line<passengers.lines.Length&&passengers.lines[line]!=null&&(uint)stop<passengers.lines[line].stops.Length;
            bool paint=parking&&ParkingLock(w.lot)==null;
            bool road=valid&&!tiles[w.lot].connected;
            if(valid&&Button(R(x+151,y+303,180,39),ride?"View line":paint?"Edit parking":road?"Street access":"Staff roster")){
                LeaveJobs(false);resumeJob=w.lot;InspectLot(w.lot);
                if(ride)VisitQueue(line,stop);
                else if(paint){OpenDesigner(true);if(Designing){siteTool=SiteUse.Parking;planView=true;FrameDesign();}}
                else if(road)LocalView(0);
                else ListOccupants(true);
            }
        }
    }
}
