using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Scan only on selection, revision or page change, never per camera frame.
        internal bool StreetVisitor(int lot,int index,bool pupil,out Citizen person,out int slot){
            for(int i=0;i<living;i++){
                var c=residents[i];
                if((pupil?c.School==lot:c.Shopping.Valid&&c.Shopping.Lot==lot)&&index--==0)
                    return TryScheduled(i,out person,out slot);
            }
            person=default;slot=-1;return false;
        }
    }
    public sealed partial class Mayor
    {
        static readonly string[] traceTabs={"Staff","Goods","Visits","Gate"};
        int traceReturn=-1,traceCitizen;
        int traceRevision=-1,traceId=-1,traceIndex,traceKind,traceMember,traceApplicants;
        bool traceFound;
        Citizen tracePerson;
        // Use the actual booking chain for a transfer. A missing or denied
        // booking cannot be presented as a zero-minute completed journey.
        string WorkJourney(Citizen c,out int service,out int stop){
            service=stop=-1;
            if(c.Absent||c.Daytime!=c.Work||c.Outbound<=0)return "No completed trip";
            float start=c.RoadArrival-c.Outbound,end=c.RoadArrival;
            if(c.MotorTrip){
                var visit=traffic.Parking.Stay(c.Id,false);
                if(visit==null||visit.destination.id!=c.Work||visit.Missed)return "No completed trip";
                end=visit.Inside;
            }
            if(c.UsesTransit){
                for(int l=0;l<c.LegCount;l++){
                    if(!passengers.Find(c,false,out var ticket,l)||ticket.seat<0)return "No completed trip";
                    if(l==0)start=ticket.start;
                    service=ticket.network;stop=ticket.from;
                    end=ticket.finish;
                    if(passengers.RideMinute(ticket,localTime*60)<ticket.finish)return "No completed trip";
                }
            }
            if(localTime*60<end||end<=start)return "No completed trip";
            return $"{ClockText(RoundToInt(start))} → {ClockText(RoundToInt(end))}   ·   {Max(1,RoundToInt(end-start))} min";
        }
        bool GateActor(int lot,Tile t,out StreetActor actor){
            for(int j=0;j<traffic.CallCount;j++){
                var a=traffic.CallAt(j);
                if(a.ResponseBase==lot+1&&traffic.ActiveCall(a,localTime*60)&&sim.StaffedStation(lot,(int)(localTime*60))){actor=a;return true;}
            }
            var street=traffic.Street;
            for(int i=0;i<street.Count;i++){
                var a=street.Items[i];
                if(a.Collecting&&a.CollectionDepot==lot||
                   a.Freight&&!a.Collecting&&(a.FreightTo==lot||a.FreightFrom==lot)){
                    actor=a;return true;
                }
            }
            actor=default;return false;
        }
        readonly System.Collections.Generic.List<Vector3> tracedWalk=new();
        string FootTrace(int home,int lot){
            tracedWalk.Clear();
            if(!AppendWalk(tracedWalk,home,lot,AccessStreet(home),AccessStreet(lot),default,default))return "No through walk";
            float metres=0;bool passage=false;
            for(int i=1;i<tracedWalk.Count;i++){
                var a=tracedWalk[i-1];var b=tracedWalk[i];
                metres+=Vector3.Distance(a,b);
                DesignLine(Project(a),Project(b),4,Mint);
                foreach(var path in Ways.lines)if(path.open&&path.trace!=null&&path.trace.Length>1&&
                    (a==path.trace[0]&&b==path.trace[1]||b==path.trace[0]&&a==path.trace[1]))passage=true;
            }
            return $"From {Location(home)} · {RoundToInt(metres)} m"+(passage?" via passage":" on foot");
        }
        void TraceCard(float x,float y,int lot,Tile t,Operations report,bool workplace=false){
            for(int i=0;i<4;i++)if(LotTab(R(x+i*76,y+56,73,30),traceTabs[i],traceMode==i)){
                traceMode=i;traceSlot=0;receivingShop=-1;
            }
            if(traceRevision!=sim.Revision||traceId!=lot||traceIndex!=traceSlot||traceKind!=traceMode){
                traceRevision=sim.Revision;traceId=lot;traceIndex=traceSlot;traceKind=traceMode;
                traceMember=traceSlot;
                traceFound=traceMode==0?sim.TryWorker(lot,traceSlot,out tracePerson):
                    traceMode==2&&(t.kind==Kind.School||report.Kind==Kind.Shops)&&
                    sim.StreetVisitor(lot,traceSlot,t.kind==Kind.School,out tracePerson,out traceMember);
                traceApplicants=traceMode==0&&report.Crew.Vacancies>0?sim.LocalApplicants(t.group):0;
            }
            void Text(int row,string value,bool warn=false){
                Txt(R(x,y+91+row*26,304,25),value,13,warn?Gold:row==0?Mint:White,row==0);
            }
            int front=sim.Frontage(lot);
            int bay=sim.ReceivingPoint(lot,out int walk);
            if(traceMode==1&&report.Kind==Kind.Shops&&front>=0){
                if(receivingShop==lot){ReceivingCard(x,y,lot);return;}
                if(Button(R(x,y+244,304,29),"Choose service curb"))BrowseCurb(lot);
            }
            bool route=bay>=0&&sim.VehicleGroup(bay)!=0;
            if(traceMode==1){
                int next=NextFreight(report,localTime*60);
                int shipment=next>=0?next:report.FreightHead-1;
                Text(0,!t.connected?"Street disconnected":front>=0&&tiles[front].submergedRoad?"Loading road flooded":
                    !route?"No truck access":t.serviceCurb>0&&bay+1!=t.serviceCurb?"Side curb blocked · nearest access":walk>0?"Loading bay   ·   "+walk+" links away":"Loading bay connected",!route);
                if(report.Kind==Kind.Shops||t.kind==Kind.Industry){
                    Text(1,$"Goods   {report.Delivered} / {report.Requested}   ·   Imports {report.Imported}",report.Shortfall>0);
                    if((uint)shipment<sim.DeliveryCount){
                        var d=sim.DeliveryAt(shipment);
                        Text(2,$"{d.Cases} cases    {ClockText(d.Departure)} → {ClockText(d.Arrival)}");
                        bool late=report.Kind==Kind.Shops&&d.Arrival>=report.ClosingMinute;
                        float minute=localTime*60;
                        bool blocked=d.Bay>0&&t.serviceCurb==d.Bay&&bay!=d.Bay-1;
                        Text(3,minute>=d.Arrival?$"Stocked {ClockText(d.Arrival)} · {d.Items} items"+(d.Bay>0?" via "+Location(d.Bay-1):" at door"):
                            blocked?"Reserved curb unavailable":d.Bay>0?
                            (minute<d.Departure?"Reserved":minute<d.Unload?"En route":"Unloading")+
                            $" · {Location(d.Bay-1)} · {d.Items} items":late?"After closing   ·   Next day stock":next<0?"Last delivery today":d.OnRoad(localTime*60)?"Truck en route":"Scheduled consignment",late||blocked);
                        if(next>=0&&Button(R(x,y+203,144,37),"Follow freight")){WatchFreight(lot);return;}
                    }else{
                        Text(2,report.Shortfall>0?"Unfilled order   ·   "+report.Shortfall+" items":"No local consignment",report.Shortfall>0);
                        Text(3,"Supply policy   ·   "+report.Sourcing);
                    }
                }else Text(1,"No retail freight ledger");
                if(bay>=0&&Button(R(x+151,y+203,151,37),"Locate bay"))GoToLot(bay,53);
            }else if(traceMode==3){
                bool plant=t.kind==Kind.Power||t.kind==Kind.Water;
                Text(0,front<0?"Disconnected entrance":LotTitle(lot)+"   ·   "+Location(lot),front<0);
                Text(1,plant?"Rated supply   "+Catalog.Supply(t):$"On shift   {sim.PresentAt(lot,(int)(localTime*60))}   /   {report.Crew.Hired} hired");
                if(t.kind==Kind.Waste){
                    int units=0;foreach(var p in sim.Dispatch)if(p.depot==lot)units+=p.units;
                    Text(2,"Assigned collections   ·   "+units+" units");
                }else if(t.kind==Kind.School)Text(2,report.Enrollment+" enrolled   ·   "+report.TurnedAway+" waiting");
                else if(plant)Text(2,HarborView.Operating(t)?"Equipment running":!t.connected?"Plant disconnected":"No active yard machinery");
                else if(Catalog.Response(t.kind))Text(2,"Service capacity   ·   "+Catalog.ReadyCapacity(t));
                else Text(2,route?"Vehicle access available":"Check the loading street",!route);
                var live=GateActor(lot,t,out var actor);
                Text(3,live?"On route   ·   "+actor.VehicleName:"No active vehicle in view");
                if(live&&Button(R(x,y+203,144,37),"Follow vehicle")){Meet(actor);FollowStreet();SetSpeed(1);return;}
                if(front>=0&&Button(R(x+151,y+203,151,37),"View gate"))GoToLot(lot,48);
            }else{
                bool staff=traceMode==0,pupil=t.kind==Kind.School;
                var c=tracePerson;
                Text(0,staff?$"{report.Crew.Hired} hired   ·   {report.Crew.Vacancies} open   ·   {report.Today.Absent} away":
                    pupil?"Assigned pupils   ·   "+report.Enrollment:"Customer visits   ·   "+report.Today.Customers);
                if(traceFound){
                    Text(1,c.Name+"   ·   "+(staff?c.Absent?"Absent":c.Travel.ToString():pupil?"Pupil":"Shopper"));
                    int line=-1,stop=-1;
                    if(staff){
                        var trip=WorkJourney(c,out line,out stop);
                        var stay=c.MotorTrip?traffic.Parking.Stay(c.Id,false):null;
                        if(c.MotorTrip&&!c.Absent){
                            bool missing=stay==null||stay.destination.id!=lot;
                            bool missed=missing?traffic.Parking.missedDrivers.Contains(c.Id):stay.Missed;
                            Text(2,missed?"Missed   ·   No parking":missing?"Scheduled   ·   Parking unknown":
                                trip=="No completed trip"?"Reserved   ·   "+ClockText((int)stay.Inside):(stay.Here(localTime*60)?"Parked   ·   ":"Booked   ·   ")+trip);
                            if(!missing&&!missed&&stay.Walk!=null){
                                var points=stay.Walk.points;
                                for(int j=1;j<points.Count;j++)DesignLine(Project(points[j-1]),Project(points[j]),4,Mint);
                            }
                            Text(3,missed?"No walk to door":missing||stay.Walk==null?"No matching stay":
                                $"Bay {stay.bay.number}   ·   {Fee(stay.lot.fee)}   ·   {RoundToInt(stay.Walk.Length)} m to door");
                        }else{
                        Text(2,trip);
                        Text(3,c.Travel==TravelMode.Walk&&!c.Absent&&c.Daytime==lot?FootTrace(c.Home,lot):c.Transfer?LineCode(c.ServiceAt(0))+" → "+LineCode(c.ServiceAt(1))+(c.LegCount==3?" → "+LineCode(c.ServiceAt(2)):""):
                            c.UsesTransit?"Service   "+LineCode(c.ServiceAt(0)):"Today   ·   One worker’s schedule");
                        }
                    }else{
                        Text(2,pupil?"Classes   "+ClockText(c.StartMinute)+" – "+ClockText(c.EndMinute):
                            "Visit   "+ClockText(c.Shopping.Start)+" – "+ClockText(c.Shopping.End));
                        Text(3,!pupil||c.Travel==TravelMode.Walk?FootTrace(c.Home,lot):"Home   ·   "+Location(c.Home));
                    }
                    if(Button(R(x,y+203,144,37),"View person")){
                        traceReturn=workplace?lot:-1;traceCitizen=c.Id;
                        ShowPerson(staff?lot:c.Home,traceMember,staff);return;}
                    if(line>=0&&stop>=0){
                        if(Button(R(x+151,y+203,151,37),"View line")){VisitQueue(line,stop);return;}
                    }else if((staff||pupil)&&c.Commute>0&&!c.Absent&&Button(R(x+151,y+203,151,37),"Follow trip")){
                        FollowRoutine(c,false);return;
                    }
                }else{
                    Text(1,traceSlot>0?"End of sample":staff?"No local worker":"No scheduled visitor");
                    Text(2,"No completed trip");
                }
                if(staff&&report.Crew.Vacancies>0){
                    string reason=report.ManualHiring?"Manual hiring":traceApplicants==0?"No local applicants":traceApplicants+" local applicants";
                    if(Button(R(x,y+244,304,29),reason+"   ›")){if(selected!=lot)InspectLot(lot);ListOccupants(true);return;}
                }
            }
            if(Button(R(x,y+277,104,33),"Back")){if(workplace)detailAddress=-1;else streetPageLot=-1;}
            if(traceMode==0||traceMode==2){
                if(Button(R(x+111,y+277,94,33),"Previous"))traceSlot=Max(0,traceSlot-1);
                if(Button(R(x+212,y+277,90,33),traceFound?"Next":"First"))traceSlot=traceFound?traceSlot+1:0;
            }
        }
    }
}
