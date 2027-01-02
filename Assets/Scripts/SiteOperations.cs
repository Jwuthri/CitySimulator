using System;
using UnityEngine;
namespace Haven
{
    public sealed partial class Mayor
    {
        void SiteOperations(float x,float y,Action<string> title,Action<int,string,string,bool> row,Action<string> footer){
            var t=tiles[selected];
            int minute=(int)(localTime*60);
            title("Site operations   /   "+ClockText(minute));
            if(DepotDesk){
                bool access=buses.AccessibleDepot(selected);
                row(0,"Street access",access?"Open":"Gate inaccessible",!access);
                row(1,"Assigned coaches",buses.AssignedAt(selected)+" / "+Catalog.DepotSlots(t),false);
                var board=passengers.YardStatus(selected,minute);
                row(2,"First-stop queues",board.waiting+" waiting on assigned lines",false);
                row(3,"Next first-stop departure",board.line<0?"None scheduled today":"Line "+(board.line+1)+"   ·   "+ClockText(board.minute),false);
                footer("Times refer to the first stop. Each queue is shared by the line.");
                return;
            }
            if(t.kind==Kind.Power||t.kind==Kind.Water){
                var rated=t;rated.serviceCut=rated.departmentCut=0;
                int output=t.group!=0&&t.build==0?Catalog.Supply(t):0;
                row(0,"Connection",t.build>0?"Under construction":t.group==0?"Closed":"Open",output==0);
                row(1,"Rated capacity",Catalog.Supply(rated)+" units",false);
                row(2,"Output",output+" units   ·   "+Catalog.Funding(t)+"% funding",output<Catalog.Supply(rated));
                footer("Production follows funding. Open Network for shared capacity.");
                return;
            }
            var report=sim.Report(selected);
            int present=sim.PresentAt(selected,minute);
            bool open=t.build==0&&t.connected&&t.power&&t.water&&Catalog.Funding(t)>0;
            row(0,"On duty",present+" / "+report.Crew.Hired+" hired   ·   "+(open?"Connected":"Interrupted"),!open||present==0);
            if(t.kind==Kind.Waste){
                var q=yard;
                bool landfill=Catalog.Landfill(t);
                row(1,landfill?"Stored":"Latest deliveries",landfill?$"{t.refuse:N0} / {Catalog.Storage(t):N0}":q.delivered+" units",false);
                row(2,landfill?"Time to fill":"Recent intake",!landfill?$"{q.collected:N0} over {q.samples} days":q.remaining==0?"Full":!open?"Intake suspended":q.active<3?"Need three delivery days":$"{q.daysMin:N0}–{q.daysMax:N0} days at recent rates",landfill&&q.remaining==0);
                row(3,"If closed today",q.diverted+" diverted   ·   "+q.left+" left behind",q.left>0);
                row(4,"Largest alternative",q.alternative<0?"No spare route":Location(q.alternative),false);
                Txt(R(x,y+233,582,31),$"{q.active} delivery days in {q.samples} readings. {traffic.GateQueue(selected,minute)} rounds due within 10 min.",13,Pearl);
                if(q.alternative>=0){
                    if(LotTab(R(x,y+276,280,34),"Visit alternative",false))VisitSource(q.alternative);
                }else footer("The diversion is a preview of the latest collection round.");
                return;
            }
            if(t.kind==Kind.School){
                var d=new SchoolDay(t,report);
                row(1,"Rated / funded / staffed",$"{d.rated} / {d.funded} / {d.staffed} seats",d.waiting>0);
                row(2,"Enrolled / waiting",$"{d.enrolled} / {d.waiting}   ·   {d.Care} in care",d.waiting>0);
                row(3,"Present / teaching limit",$"{d.present} / {d.capacity}   ·   output rounded down",d.Short>0);
                row(4,"Lessons delivered",$"{d.Delivered}   ·   {d.Rate}   ·   {d.Short} short",d.Short>0);
                footer(d.Advice(t,report.Crew));
                return;
            }
            row(1,"Staff window",report.ClosingMinute>0?ClockText(report.OpeningMinute)+" – "+ClockText(report.ClosingMinute):"No scheduled shift",false);
            bool ready=sim.StaffedStation(selected,minute);
            var order=wallet.civic.order;
            bool busy=t.kind==Kind.Fire&&order.id>0&&order.station==selected&&order.Active;
            row(2,"Emergency crew",busy?order.Stage:ready?"On duty":"Unavailable",!ready);
            if(t.kind==Kind.Clinic){
                row(3,"Cases",report.Today.Cases+"   ·   "+report.Today.Starts+" admitted",false);
                row(4,"Mean wait",report.AverageWait+" min   ·   "+report.Today.Late+" late",report.Today.Late>0);
            }else{
                row(3,"Service capacity",Catalog.ReadyCapacity(t)+" units",false);
                if(busy)row(4,"Incident "+order.id,Location(order.destination),false);
            }
            footer("Dispatch requires road access, utilities and staff on shift.");
        }
    }
}
