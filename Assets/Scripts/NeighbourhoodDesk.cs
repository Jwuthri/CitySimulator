using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        static readonly string[] neighbourhoodTabs={"Shops","Clinics","Housing","Month close"};
        int deskTab,deskAddress=-1,deskDay=-1,deskVersion,deskMinute,deskCase,careShift=1,monthBack;
        bool careGoal;
        int careView,careChoice;
        TradingDay trading;
        List<Catchment> zones;
        DoorReading[] liveDoors;
        Decision doorOrder;
        (Tile plan,int cost,string error,Permit permit) alternateUse;
        CitySim reportCity;
        void Neighbourhood(int id,int tab){
            if(panel!=Panel.Neighbourhood)Open(Panel.Neighbourhood);
            deskTab=tab;deskAddress=id;deskDay=-1;deskCase=monthBack=careView=careChoice=0;careGoal=false;
        }
        bool MatchesDesk(int id){
            if((uint)id>=tiles.Length)return false;
            var t=tiles[id];
            if(t.lotParent!=0||t.build!=0)return false;
            return deskTab==0?(t.kind==Kind.Shops||Catalog.Mixed(t))&&sim.Report(id).Kind==Kind.Shops:
                deskTab==1?t.kind==Kind.Clinic:t.kind==Kind.Homes&&t.level>0;
        }
        void SelectBlock(int step){
            int next=-1;float best=float.MaxValue;
            for(int i=0;i<sim.BuildingCount;i++){
                int id=sim.BuildingId(i);
                if(!MatchesDesk(id))continue;
                float distance=step==0?(Pos(id%N,id/N)-focus).sqrMagnitude:((id-deskAddress)*step+Count)%Count;
                if(step!=0&&id==deskAddress)distance=Count;
                if(distance<best){best=distance;next=id;}
            }
            deskAddress=next;deskDay=-1;deskCase=careView=careChoice=0;careGoal=false;
        }
        void UpdateDesk(){
            int minute=Clamp((int)(localTime*60),0,1439);
            if(deskDay==wallet.Day&&reportCity==sim&&deskVersion==sim.Revision&&(deskTab!=1||deskMinute==minute))return;
            if(deskTab!=3&&!MatchesDesk(deskAddress)){
                if(deskTab==1&&MatchesDesk(wallet.clinicOrder.source-1))deskAddress=wallet.clinicOrder.source-1;
                else SelectBlock(0);
            }
            deskDay=wallet.Day;reportCity=sim;deskVersion=sim.Revision;deskMinute=minute;
            if(deskTab==1)zones=sim.Catchments(minute);
            if(deskAddress<0)return;
            if(deskTab==0)trading=sim.ReadTrading(deskAddress);
            if(deskTab==2){
                liveDoors=sim.ReadDoors(deskAddress);
                doorOrder=decisions.Find(d=>d.lot==deskAddress&&d.doors?.Length>0);
                alternateUse=ReplacementOffer(deskAddress);
            }
        }
        void NeighbourhoodSheet(){
            float x=(W-880)/2,y=Max(47,(H-548)/2);
            Card(R(x,y,880,548));Fill(R(x+1,y+1,878,546),Solid(0x151d25,253),10);x+=22;
            if(midnightPending){Txt(R(x,y+20,690,35),"Closing the register…",18,Mint,true);return;}
            UpdateDesk();
            int id=deskAddress;
            Txt(R(x,y+10,302,37),"Neighbourhood",22,White,true);
            Txt(R(x+198,y+13,131,30),$"DAY {wallet.Day:N0}",13,Muted,true);
            if(deskTab!=3&&id>=0){
                Fill(R(x+511,y+11,250,34),Soft,7);
                if(Button(R(x+511,y+11,36,34),"‹")){SelectBlock(-1);return;}
                if(Button(R(x+548,y+11,176,34),Location(id)+"   ↗")){Close();GoToLot(id,92);InspectLot(id);return;}
                if(Button(R(x+725,y+11,36,34),"›")){SelectBlock(1);return;}
            }
            if(Sym(R(x+797,y+10,36,36),24,"Close")){Close();return;}
            Fill(R(x,y+52,836,40),Recess,9);
            for(int i=0;i<4;i++){
                var tab=R(x+4+207*i,y+56,207,32);
                if(i==deskTab)Fill(tab,Selected,7);
                Txt(tab,neighbourhoodTabs[i],15,i==deskTab?Mint:Pearl,true,1);
                if(Action(tab)&&i!=deskTab){Neighbourhood(id,i);return;}
            }
            y+=105;
            if(deskTab==3){ClosePage(x,y);return;}
            if(deskTab==1){ClinicPage(x,y);return;}
            if(id<0){Txt(R(x,y+26,824,35),deskTab==0?"No open retail site in this city.":"No completed housing in this city.",17,Pearl,true);return;}
            if(deskTab==0)TradePage(x,y,id);else DoorPage(x,y,id);
        }

        void TradePage(float x,float y,int id){
            var d=trading;var r=d.report;var totals=r.Today;
            Fill(R(x,y,836,69),Recess,9);
            Txt(R(x+14,y+5,568,29),$"Daily register    {r.Demand} orders    /    {totals.Customers} sold    /    {totals.Missed} missed",17,White,true);
            Txt(R(x+14,y+34,565,26),$"{ClockText(r.OpeningMinute)} – {ClockText(r.ClosingMinute)}     {r.Qualified} qualified    ·    {r.Crew.Absent} absent    ·    {r.OpeningStock} opening + {r.Delivered} received",13,Pearl);
            Txt(R(x+599,y+4,215,29),AnnualMoney(totals.Revenue)+" sales",18,Mint,true,2);
            Txt(R(x+587,y+33,227,27),"Forecast demand   "+sim.DemandAt(id,tiles[id].group,tiles[id])+"%",13,Gold,true,2);
            string[] labels={"Through","Trips","Travel","Shut","Unqualified","Empty","Unknown","Orders","Sold"};
            for(int j=0;j<labels.Length;j++)Txt(R(x+j*93,y+79,90,22),labels[j],13,j<7?Muted:Mint,true,1);
            for(int i=0;i<4;i++){
                float at=y+104+i*30;var now=d.till[i];var old=i==0?default:d.till[i-1];
                if(i%2==0)Fill(R(x,at,836,29),Recess,5);
                int[] values={0,d.attempted[i],d.travel[i],d.closed[i],d.staff[i],d.stock[i],d.unlinked[i],now.requests-old.requests,now.paid-old.paid};
                for(int j=0;j<values.Length;j++)Txt(R(x+j*93,at,90,29),j==0?(i==3?"24:00":ClockText((i+1)*360)):values[j].ToString(),14,j>=7?Mint:j>1&&j<6&&values[j]>0?Gold:White,true,1);
            }
            var last=d.till[3];
            Txt(R(x,y+228,830,23),$"Missed orders    Closed {last.closed}    ·    Service limit {last.staff}    ·    Stock {last.stock}    ·    Unknown {last.unknown}",14,Gold,true);
            Txt(R(x,y+251,835,23),"Trips show the first observed obstacle. A till sale has no buyer ID. Unknown includes visits with no linked purchase.",13,Pearl);
            string[] bands={"Constrained","Middle","Comfortable"};
            for(int b=0;b<3;b++){
                float left=x+b*281;
                Fill(R(left,y+283,274,66),Recess,8);
                Txt(R(left+12,y+286,248,26),bands[b]+"   ·   "+d.visits[b]+" visits",14,White,true);
                Txt(R(left+12,y+313,253,25),$"{d.reach[b]}/{d.local[b]} residents in reach",13,Mint);
            }
            Txt(R(x,y+353,828,24),$"Within 14 blocks by street network. Six-hour intervals exclude {d.unscheduled} intended trips without a time here.",13,Muted);
            int road=sim.Frontage(id);
            if(Button(R(x,y+387,192,38),"Delivery hours",last.stock>0)&&road>=0){OpenStreetTask(road,0);return;}
            if(Button(R(x+201,y+387,198,38),"Staff and vacancies",last.staff>0)){InspectLot(id);ListOccupants(true);return;}
            if(Button(R(x+408,y+387,201,38),"Access to jobs")){CardLayer(Layer.Employment);return;}
            if(Button(R(x+618,y+387,218,38),"Follow this shop")){
                TrackStreet(id);LogNeighbourhood(id,"Did the shop recover?");Notify("Saved a register baseline");return;
            }
        }

        void ClinicPage(float x,float y){
            var row=zones.Find(r=>r.lot==deskAddress)??zones[0];
            int id=row.lot,m=deskMinute;
            var order=wallet.clinicOrder;
            bool active=order.source>0&&!order.complete;
            int target=sim.Alternative(zones,id,m);
            var other=zones.Find(a=>a.lot==target);
            bool patient=sim.TryCitizen(row.sample,out var person);
            int free=sim.FreeRooms(row,m);
            void Label(int offset,string title,string value,int left=0,int width=396){
                Txt(R(x+left,y+offset,width*.58f,28),title,14,Muted);
                Txt(R(x+left+width*.45f,y+offset,width*.55f,28),value,15,White,true,2);
            }
            void Heading(int offset,string title,string caption){
                Txt(R(x,y+offset,535,33),title,21,White,true);
                Txt(R(x,y+offset+34,824,25),caption,14,Pearl);
            }
            void Back(){if(Button(R(x,y+381,155,39),"‹   Overview"))careView=0;}
            if(id<0){
                Heading(15,"No clinic in service",$"{zones[0].residents:N0} residents outside coverage");
                if(PrimaryButton(R(x,y+89,218,40),"Show health coverage"))CardLayer(Layer.Health);
                return;
            }
            if(careView==3){NightStaffPage(x,y,id,row);return;}
            if(careView==1){
                Heading(3,"Today’s patients",$"{row.patients:N0} patients   ·   {row.booked:N0} bookings   ·   {row.legs:N0} journey legs started");
                string Rate(int value)=>row.residents>0?$"{value}   /   {1000f*value/row.residents:F1} per 1,000":value+"   /   No local base";
                Label(74,"Booked",Rate(row.booked));Label(108,"Waiting",Rate(row.waiting));Label(142,"Completed",Rate(row.treated));
                Label(74,"Median wait",row.delays.Count==0?"—":row.Percentile(50)+" min",440);
                Label(108,"90th percentile",row.delays.Count==0?"—":row.Percentile(90)+" min",440);
                Label(142,"Failed journeys",row.failed.ToString(),440);
                Txt(R(x,y+177,832,23),"Wait times include people still waiting. Times below include scheduled care.",13,Muted);
                Fill(R(x,y+216,836,143),Recess,10);
                if(patient){
                    var v=person.Visit;
                    Txt(R(x+18,y+225,348,32),person.Name+"    ·    "+v.Priority,17,White,true);
                    Txt(R(x+380,y+225,434,32),Location(person.Home)+"   →   "+Location(id)+"     ·     "+v.Status(m),14,Mint,true,2);
                    int[] times={v.Call,v.Arrival,v.Start,v.Finish};
                    string[] labels={"Called","Arrival","Treatment","Finish"};
                    for(int j=0;j<4;j++){
                        int at=times[j];float left=x+20+j*205;
                        string time=at==Visit.Pending?"Pending":at<0?"Prior day":(at>=1440?"Tomorrow ":"")+ClockText(at);
                        Fill(R(left,y+269,183,3),at<=m?Mint:Soft,1);
                        Txt(R(left,y+281,180,23),labels[j],13,Muted);
                        Txt(R(left,y+304,180,32),time,17,at<=m?White:Pearl,true);
                    }
                    if(PrimaryButton(R(x+603,y+381,233,39),"Open household")){VisitFamily(row.sample);return;}
                }else Txt(R(x+18,y+245,798,42),"No patients recorded yet today.",16,Pearl);
                Back();return;
            }
            if(careView==2){
                Heading(3,active?"Care trial in progress":"Plan a 30-day trial",active?
                    $"Clinic {Location(order.source-1)}   ·   Through day {order.end}   ·   Review at {ClockText(order.minute)}":
                    "Starts tomorrow. Existing appointments stay with their clinic.");
                if(active){
                    Label(92,"Intervention",order.Referral?"Refer to "+Location(order.destination-1):"Extra clinician");
                    Label(131,"Spent so far",Money(order.paid));Label(170,"Treatment starts",order.served.ToString());
                    Label(92,"Initial queue",order.initial.ToString(),440);Label(131,"Initially urgent",order.urgent.ToString(),440);
                    Label(170,"Care goal",order.challenge?"Enrolled":"Off",440);
                    if(PrimaryButton(R(x+603,y+381,233,39),"Open trial clinic"))Neighbourhood(order.source-1,1);
                }else{
                    for(int j=0;j<2;j++){
                        float left=x+j*424;var box=R(left,y+78,412,85);
                        Fill(box,careChoice==j?Selected:Recess,9);
                        Txt(R(left+16,y+87,380,28),j==0?"Add a clinician":"Refer new patients",17,careChoice==j?Mint:White,true);
                        Txt(R(left+16,y+119,380,26),j==0?"$30 per day    ·    $900 total":target<0?"No reachable clinic with a free room":$"Clinic {Location(target)}    ·    No added fee",14,Pearl);
                        if(Action(box))careChoice=j;
                    }
                    if(careChoice==0){
                        Txt(R(x,y+187,176,36),"Daily shift",15,White,true);
                        for(int j=0;j<3;j++)if(LotTab(R(x+186+217*j,y+187,212,36),new[]{"00 – 08","08 – 16","16 – 24"}[j],j==careShift))careShift=j;
                    }else Txt(R(x,y+187,832,36),target<0?"Check the health map for alternative clinics.":$"{sim.FreeRooms(other,m)} staffed rooms available at {Location(target)}",15,Pearl);
                    Fill(R(x,y+252,836,94),Recess,8);
                    Txt(R(x+16,y+262,547,31),"Optional goal   ·   Reduce urgent waits",16,White,true);
                    Txt(R(x+16,y+297,624,27),row.urgent==0?"Available when an urgent patient is waiting.":"Keep both queues from growing and stay within $900.",14,Pearl);
                    if(row.urgent>0&&Button(R(x+648,y+278,170,39),careGoal?"✓  Enrolled":"Join goal",careGoal))careGoal=!careGoal;
                    bool refer=careChoice==1;
                    if(PrimaryButton(R(x+564,y+381,272,39),refer?target<0?"Health map":"Confirm referral":"Fund shift   ·   $900")){
                        if(refer&&target<0){CardLayer(Layer.Health);return;}
                        string reason=sim.BeginCare(id,refer?target:-1,careShift,careGoal&&row.urgent>0,m);
                        if(reason!=null){Notify(reason);return;}
                        LogNeighbourhood(id,refer?"Did referral move the queue?":"Did a funded shift reduce waits?",null,refer?0:CareOrder.Cost);
                        deskDay=-1;careGoal=false;return;
                    }
                }
                if(Button(R(x+183,y+381,180,39),"Save branches")){OpenBranches();return;}
                Back();return;
            }
            Heading(1,"Clinic overview",$"{row.residents:N0} residents served    ·    {zones[0].residents:N0} outside coverage citywide");
            Txt(R(x+636,y+1,200,31),ClockText(m)+"   local time",14,Muted,true,2);
            Fill(R(x,y+80,471,214),Recess,10);
            Fill(R(x+485,y+80,351,214),Recess,10);
            Txt(R(x+19,y+94,244,26),"Patient queue",16,White,true);
            Txt(R(x+258,y+94,193,26),row.urgent==0?"No urgent waits":$"{row.urgent} urgent  ·  {row.critical} critical",14,row.urgent==0?Mint:Gold,true,2);
            int[] counts={row.waiting,row.active,row.treated};
            string[] states={"Waiting","In care","Completed"};
            Color[] colors={row.urgent>0?Gold:Solid(0x95b9fa),Solid(0xb6a8ed),Mint};
            float bar=x+19;
            for(int j=0;j<3;j++){
                float left=x+19+j*148;
                Txt(R(left,y+131,131,44),counts[j].ToString(),29,White,true);
                Txt(R(left,y+174,137,24),states[j],14,colors[j],true);
                float length=433f*counts[j]/Max(1,row.patients);
                if(length>0)Fill(R(bar,y+207,length,7),colors[j],2);
                bar+=length;
            }
            Txt(R(x+19,y+237,225,31),"Longest current wait",14,Muted);
            Txt(R(x+255,y+237,197,31),row.waiting==0?"—":row.oldest+" min",17,White,true,2);
            Txt(R(x+504,y+94,200,26),"Care capacity",16,White,true);
            Txt(R(x+504,y+128,315,42),free==1?"1 room free":free+" rooms free",24,free==0?Gold:White,true);
            Label(176,"On duty",(row.staff[m/480]+(order.Active(wallet.Day)&&!order.Referral&&order.source==id+1&&order.shift==m/480?1:0))+" clinicians",504,313);
            Label(207,"Nearby capacity",target<0?"None":sim.FreeRooms(other,m)+" at "+Location(target),504,313);
            if(Button(R(x+500,y+246,321,34),"Staff shifts and journeys   ›")){OpenNightDesk(id);return;}
            string status=active?"Trial at "+Location(order.source-1)+"   ·   "+Money(order.paid)+" spent":
                order.cancelled?"Trial stopped after clinic closure":order.complete?
                $"Last trial   ·   Waiting {order.initial} → {order.final}    Urgent {order.urgent} → {order.afterUrgent}    Other {order.other} → {order.otherFinal}    {Money(order.paid)}   "+(order.Shifted?"Queue moved":order.won?"Goal met":""):
                row.urgent>0?"Urgent patients are waiting. Check staffing or nearby rooms.":row.waiting==0?"All arrivals accounted for.":"Longest wait"+(patient?"   ·   "+person.Name+"    ·    "+person.Visit.Status(m):"   ·   See patient details");
            Txt(R(x,y+310,836,38),status,15,order.Shifted||row.urgent>0?Gold:Pearl);
            Fill(R(x,y+370,836,1),Soft);
            if(Button(R(x,y+382,203,39),"Health map")){CardLayer(Layer.Health);return;}
            if(Button(R(x+212,y+382,248,39),"Patient details   ›"))careView=1;
            if(PrimaryButton(R(x+588,y+382,248,39),active?"Review trial":"Plan care trial"))careView=2;
        }

        void VisitFamily(int person){
            if(sim.FindDoor(person,out int home,out int slot)){OpenAccount(home,slot);householdDetails=true;}
            else Notify("This resident is no longer on the local roll");
        }
        void DoorPage(float x,float y,int id){
            var t=tiles[id];var v=t.condition;var repair=PriceWork(id,Intervention.Repair);
            Txt(R(x,y,836,29),$"Upgrade   {sim.NextLevel(id,out _)}   ·   Age {t.age}d    /    Repair {v.daysLeft}d    /    Low demand {v.demandDays}d    /    Low value {v.valueDays}d",15,White,true);
            Txt(R(x,y+29,836,25),$"{StageLabel(t)}    ·    {Max(0,Catalog.Capacity(t)-t.people)} spare places    ·    Review at 90 and 120 weak days    ·    Recovery {v.goodDays}/30 days",14,Pearl);
            string block=alternateUse.error??Short(alternateUse.permit);
            void Choice(int i,string title,string detail){
                float left=x+i*281;
                Fill(R(left,y+63,274,72),Recess,8);
                Txt(R(left+11,y+69,251,26),title,15,Mint,true);
                Txt(R(left+11,y+97,251,27),detail,13,Pearl);
            }
            Choice(0,"Leave alone   ·   $0",$"{t.people} residents    /    {sim.Property(id).Units} units");
            Choice(1,"Repair    "+Money(repair.cost),repair.error??$"{repair.days} days   ·   {repair.capacity} places after");
            Choice(2,"Replace with shops   "+Money(alternateUse.cost),block);
            var order=doorOrder;var doors=order?.doors??liveDoors;
            int total=doors.Length;
            Txt(R(x,y+143,700,25),(order==null?"Live household ledger":$"Before day {order.day}   /   "+(order.closedDay>0?"Closed day "+order.closedDay:"Pending month close"))+$"   ·   {total} records",15,White,true);
            if(total>0){
                deskCase=Clamp(deskCase,0,total-1);
                if(Button(R(x+660,y+142,36,30),"‹"))deskCase=(deskCase+total-1)%total;
                Txt(R(x+698,y+142,94,30),$"{deskCase+1} / {total}",13,White,true,1);
                if(Button(R(x+798,y+142,36,30),"›"))deskCase=(deskCase+1)%total;
                string[] headings={"Flat","Tenure","After housing","Equity","Vacancies","Month outcome"};
                int[] widths={0,69,194,352,488,645,836};
                for(int j=0;j<6;j++)Txt(R(x+widths[j]+5,y+180,widths[j+1]-widths[j]-8,22),headings[j],13,Muted,true);
                for(int k=deskCase/3*3;k<Min(total,deskCase/3*3+3);k++){
                    var h=doors[k];float at=y+205+k%3*31;
                    var r=R(x,at,836,30);
                    Fill(r,k==deskCase?Selected:Recess,5);
                    string outcome=order?.results!=null&&k<order.results.Length?h.Change(order.results[k]):"—";
                    string[] cells={h.unit.ToString(),h.tenure,h.person>0?Money(h.afterRent):"—",h.owns?Money(h.equity):"—",h.person>0?$"{h.affordable} / {h.reachable}":"—",outcome};
                    for(int j=0;j<6;j++)Txt(R(x+widths[j]+5,at,widths[j+1]-widths[j]-8,30),cells[j],14,j==5?Gold:White,true);
                    if(Action(r))deskCase=k;
                }
                var item=doors[deskCase];
                Txt(R(x,y+305,830,22),$"Title {item.owner}   ·   Debt {Money(item.debt)}    ·    {(item.debt>0?"Lender "+(Loan.Bank(item.loan)+1):"No mortgage")}    ·    Household cash {Money(item.cash)}",13,Pearl);
                if(order?.results!=null&&deskCase<order.results.Length){
                    var end=order.results[deskCase];
                    string summary=end.unknown?"No current record":end.person==0?"Vacant":
                        $"{end.tenure}   ·   After housing {Money(end.afterRent)}    ·    Cash {Money(end.cash)}    ·    "+
                        (end.owns?$"Equity {Money(end.equity)}":$"{end.affordable} affordable vacancies");
                    Txt(R(x,y+352,836,23),"At close    /    "+summary,13,Mint,true);
                }
                if(Button(R(x+636,y+382,200,39),item.person==0?"Open unit":"Open household")){
                    if(item.person>0)VisitFamily(item.person);else OpenFlat(Flat.Key(-1L-id,item.unit-1));
                    return;
                }
            }
            Txt(R(x,y+329,835,22),"Vacancies show affordable / reachable within 14 blocks. *Budget screen only. It cannot establish why a family moved.",13,Muted);
            if(Button(R(x,y+382,198,39),"Record baseline")){
                LogNeighbourhood(id,"Who stayed after this close?",liveDoors);deskDay=-1;return;
            }
            if(Button(R(x+208,y+382,188,39),"Order repair")){
                if(repair.error!=null){Notify(repair.error);return;}
                OrderWork(id,Intervention.Repair);deskDay=-1;return;
            }
            if(Button(R(x+406,y+382,220,39),"Review replacement")){
                if(alternateUse.error!=null){Notify(alternateUse.error);return;}
                Revise(id);revisionUse=Kind.Shops;
            }
        }
        void ClosePage(float x,float y){
            var series=wallet.MonthlyAccounts??Array.Empty<CityMonth>();
            monthBack=Clamp(monthBack,0,Max(0,series.Length-1));
            var m=series.Length==0?sim.LiveAccounts:series[series.Length-1-monthBack];
            var before=ReviewRules.Month(series,m.day-30);
            bool full=m.flowsKnown&&m.measuredDays==30;
            string date=series.Length==0?$"Day {wallet.Day} · partial":CloseLabel(m)+(full?" · 30 days":" · partial or legacy");
            Txt(R(x,y,570,32),date+"    /    Rules "+ReviewRules.Version,18,White,true);
            if(monthBack+1<series.Length&&Button(R(x+639,y,94,32),"‹ Earlier"))monthBack++;
            if(monthBack>0&&Button(R(x+739,y,96,32),"Later ›"))monthBack--;
            void Value(int i,string title,long value,long previous,bool compare){
                float left=x+i*211;Fill(R(left,y+44,203,87),Recess,8);
                Txt(R(left+12,y+47,182,24),title,13,Pearl,true);
                Txt(R(left+12,y+71,182,29),AnnualMoney(value),17,Mint,true);
                Txt(R(left+12,y+101,183,22),compare?"Change "+AnnualMoney(value-previous):"No matched prior",12,Muted);
            }
            bool pair=full&&before.flowsKnown&&before.measuredDays==30&&before.rules==m.rules;
            Value(0,full?"Operating receipts":"Receipt rate / mo",full?m.earnedRates/30:m.receipts,before.earnedRates/30,pair);
            Value(1,full?"Operating expenses":"Spending rate / mo",full?m.spentRates/30:m.spending,before.spentRates/30,pair);
            Value(2,"Net posted to cash",m.paid,before.paid,pair);
            Value(3,"Land sales",m.sales,before.sales,pair);
            Txt(R(x,y+137,836,24),$"Debt paid {Money(m.service)}   ·   Gross amounts round down. Cash keeps the fractional balance.   ·   {m.people:N0} residents",13,Pearl);
            Txt(R(x,y+171,817,25),"Street decisions    /    Capital paid    ·    Change at full service    ·    At decision → first close",14,White,true);
            var seen=new HashSet<int>();int rows=0;
            foreach(var d in decisions){
                if(d.day>m.day||!seen.Add(d.key))continue;
                int people=0,after=0;bool homes=false,measured=true;
                foreach(var e in decisions)if(e.key==d.key&&e.use==Kind.Homes){
                    homes=true;people+=e.start.used;after+=e.month.used;
                    measured&=e.month.date>0&&e.month.date-1<=m.day;
                }
                bool observed=d.month.date>0&&d.month.date-1<=m.day&&d.month.observed;
                string impact=homes?$"{people} → {(measured?after.ToString():"…")} residents":
                    d.start.observed&&d.use==Kind.Clinic?$"{d.start.starts} → {(observed?d.month.starts.ToString():"…")} starts/day":
                    d.start.observed&&d.use==Kind.Shops?$"{AnnualMoney(d.start.receipts)} → {(observed?AnnualMoney(d.month.receipts):"…")} sales/day":
                    $"{d.count} sites";
                float at=y+201+rows*49;
                var box=R(x,at,836,44);Fill(box,Recess,7);
                Txt(R(x+12,at,378,43),$"D{d.day}    {Location(d.lot)}    ·    {d.question}",13,White,true);
                Txt(R(x+406,at,416,43),$"{Money(d.cash)}   /   {Money(d.monthly)} per mo   /   {impact}    ↗",13,Mint,true,2);
                if(Action(box,"Reopen this street")){Close();GoToLot(d.lot,98);if(CardLot(d.lot))InspectLot(d.lot);return;}
                if(++rows==3)break;
            }
            if(rows==0)Txt(R(x,y+205,836,40),"Use Activity at an address to record a baseline, fund a shift or follow a shop.",15,Muted);
            int year=(Max(1,m.day)-1)/360+1;
            var review=new AnnualReview(series,year*360);
            Txt(R(x,y+354,831,22),$"Year {year}    ·    {review.complete}/12 full closes    ·    Operations {AnnualMoney(review.paid)}   ·   Debt paid {AnnualMoney(review.service)}   ·   Land sales {AnnualMoney(review.sales)}",14,Pearl,true);
            if(Button(R(x,y+388,202,37),"Monthly trends")){Open(Panel.Budget);showAccounts=true;return;}
            if(Button(R(x+212,y+388,201,37),"Compare saves")){OpenBranches();OpenComparison();return;}
            if(Button(R(x+423,y+388,199,37),"Follow-ups")){Gazette(6);return;}
            if(Button(R(x+632,y+388,204,37),wallet.careMedalYear==year?"Care goal met ✓":"Care goal"))Neighbourhood(-1,1);
        }
    }
}
