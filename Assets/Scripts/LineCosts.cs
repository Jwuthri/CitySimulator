using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        bool compareBuses,descending,showBusLedger;
        int orderBy=3;
        static int RouteKey(BusLine line){
            int key=17;
            foreach(int stop in line.stops)key=unchecked(key*16777619+stop);
            return key==0?1:key;
        }
        void ForgetCosts(int line){
            for(int i=line;i<lineDays.Length;i+=Passengers.Services)lineDays[i]=default;
        }
        struct ServiceCost
        {
            internal int line,rides,peak,missed,minutes;
            internal double cost;
            internal double Unit=>rides>0?cost/rides:double.PositiveInfinity;
            internal double Value(int k)=>k switch{0=>line,1=>rides,2=>cost,3=>Unit,4=>peak,_=>missed};
        }
        ServiceCost CostOfLine(int i){
            var total=new ServiceCost{line=i};
            int key=RouteKey(buses.Lines[i]);
            for(int j=0;j<HistoryDays;j++){
                var day=LineReading(i,j);
                if(day.routeKey!=key||day.minutes<=0)continue;
                total.minutes+=day.minutes;total.rides+=day.observed;
                total.cost+=day.costMinutes/(30d*1440);
                total.peak=Max(total.peak,day.load);total.missed+=day.unassigned;
            }
            return total;
        }
        static readonly string[] LedgerLabels={"Line","Riders","Fleet","Ticket","Cost","Fares","Net"};
        static readonly string[] CostLabels={"Line","Boardings","Cost","$/board","Peak","Unserved"};
        readonly List<ServiceCost> costRows=new();
        void CostTable(float x,float y){
            x=Max(20,x);
            LotCard(R(x,y,572,456));x+=15;y+=12;
            Txt(R(x,y,340,30),showBusLedger?"Monthly line accounts":"Bus costs   ·   Last 30 days",19,White,true);
            if(Button(R(x+355,y,140,30),showBusLedger?"Observations":"Line accounts"))showBusLedger=!showBusLedger;
            if(Sym(R(x+506,y,33,30),24,"Close comparison")){compareBuses=false;return;}
            if(showBusLedger){
                for(int k=0;k<LedgerLabels.Length;k++)Txt(R(x+k*77,y+45,77,27),LedgerLabels[k],13,Muted,true,1);
                for(int i=0;i<BusNetwork.LineCount;i++){
                    var l=buses.Lines[i];var r=R(x,y+79+35*i,540,33);
                    if(r.Contains(mouseUI)||busIndex==i)Fill(r,Selected,6);
                    int price=TicketPrice.For(i,wallet.BusTariffs),sales=sim.FareRiders(i)*price;
                    void Cell(int n,string text,Color ink)=>Txt(R(x+n*77,r.y,77,33),text,text.Length>8?12:14,ink,true,1);
                    Cell(0,"Line "+(i+1),White);Cell(1,(l.Riders/2).ToString("N0"),White);Cell(2,l.Fleet.ToString(),White);
                    Cell(3,wallet.TransitPass?"Pass":price==0?"Free":Money(price),Gold);
                    Cell(4,Money(l.Cost),White);Cell(5,Money(sales),White);Cell(6,Money(sales-l.Cost),sales>=l.Cost?Mint:Rose);
                    if(Action(r)){editLine=-1;timetableLine=-1;busIndex=i;busSettings=true;Preview();}
                }
                Txt(R(x,y+378,539,27),"One through fare per commuter. The highest fare receives it.",14,Pearl);
                Txt(R(x,y+407,539,23),"Select a row to configure its service.",13,Muted);return;
            }
            for(int k=0;k<6;k++){
                if(LotTab(R(x+k*90,y+42,88,31),CostLabels[k]+(orderBy==k?(descending?" ↓":" ↑"):""),orderBy==k)){
                    descending=k==orderBy&&!descending;orderBy=k;
                }
            }
            costRows.Clear();
            for(int i=0;i<BusNetwork.LineCount;i++)if(buses.Lines[i].stops.Length>0)costRows.Add(CostOfLine(i));
            costRows.Sort((a,b)=>{
                bool Missing(ServiceCost q)=>q.minutes==0||orderBy==3&&q.rides==0;
                int cmp=Missing(a).CompareTo(Missing(b));
                if(cmp!=0)return cmp;
                cmp=a.Value(orderBy).CompareTo(b.Value(orderBy));
                return cmp==0?a.line.CompareTo(b.line):descending?-cmp:cmp;
            });
            float top=y+80;
            if(costRows.Count==0)Txt(R(x,top,530,30),"Add two stops to start measuring a line.",15,Muted);
            foreach(var row in costRows){
                int i=row.line;
                var rect=R(x,top,538,32);
                if(i==busIndex||rect.Contains(mouseUI))Fill(rect,Selected,6);
                void Cell(int n,string text)=>Txt(R(x+n*90,rect.y,88,32),text,14,n==3?Mint:White,true,1);
                Cell(0,"Line "+(i+1));
                if(row.minutes==0)Txt(R(x+105,top,400,32),"No matched observations",14,Muted);
                else{
                    Cell(1,row.rides.ToString("N0"));Cell(2,"$"+row.cost.ToString("N2"));
                    Cell(3,row.rides==0?"—":"$"+row.Unit.ToString("N2"));Cell(4,row.peak.ToString());Cell(5,row.missed.ToString());
                }
                if(Action(rect,$"{row.minutes:N0} minutes observed · Open line and schedule")){
                    editLine=-1;busIndex=i;timetableLine=buses.Lines[i].Active?i:-1;timetableStop=0;stopReport=true;pickedHour=-1;Preview();
                }
                top+=33;
            }
            Txt(R(x,y+350,540,24),"Cost per boarding counts transfers. Only observed intervals count.",13,Pearl);
            Txt(R(x,y+377,540,24),"Peak is the highest total aboard. Unserved sums daily unassigned trips.",13,Muted);
            Txt(R(x,y+404,540,24),"Select a line for its timetable. A dash means zero boardings.",13,Muted);
        }
    }
}
