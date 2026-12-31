using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        [Serializable]
        struct LineDay
        {
            public int routeKey,rate,priorMinute,minutes,priorBoarded,observed;
            public long costMinutes,fareMinutes;
            public int fareRate;public bool fareKnown;
            internal void Accrue(int now,int riders,int monthly){
                // Following a journey can revisit an earlier time today.
                // Keep the latest observation so replaying those minutes
                // cannot bill the same service or count its riders twice.
                if(now<priorMinute)return;
                if(rate>0&&now>priorMinute){
                    int dt=now-priorMinute;
                    costMinutes+=(long)dt*rate;fareMinutes+=(long)dt*fareRate;minutes+=dt;
                    observed+=Max(0,riders-priorBoarded);
                }
                priorMinute=now;priorBoarded=riders;rate=monthly;
            }
            public int day,line,boarded,peak,minute,stop,load,seats,unassigned,samples;
        }
        const int HistoryDays=30,LineSlots=HistoryDays*Passengers.Services;
        readonly LineDay[] lineDays=new LineDay[LineSlots];
        static int DaySlot(int day,int line)=>(day%HistoryDays)*Passengers.Services+line;
        int historyLine=-1,historyMetric,historyOffset,observationDay=-1,observationMinute=-1,observationRevision=-1;
        static readonly string[] Measures={"Boardings","Stop queue","On board","Unassigned"};
        static void ValidateLineDays(LineDay[] rows,int today){
            if(rows==null||rows.Length==0)return;
            if(rows.Length>LineSlots)throw new InvalidDataException("Excess transit history");
            var seen=new bool[LineSlots];
            for(int i=0;i<rows.Length;i++){
                ref var row=ref rows[i];
                if(row.day<0||row.day>today||today-row.day>=HistoryDays||(uint)row.line>=Passengers.Services||
                    row.minutes<0||row.costMinutes<0||row.observed<0||(uint)row.priorMinute>=1440||
                    row.samples<=0||row.peak<0||row.load<0||row.boarded<0||row.seats<0||row.unassigned<0||
                    (uint)row.minute>=1440||(uint)row.stop>=Grid.Count||seen[DaySlot(row.day,row.line)])
                    throw new InvalidDataException("Invalid transit history");
                // Older saves could bill replayed intervals until the total
                // exceeded an entire day. Only the cost comparison is then
                // unreliable. Keep the city, occupancy and demand history.
                if(row.minutes>row.priorMinute){
                    row.minutes=row.observed=0;
                    row.costMinutes=0;
                }
                seen[DaySlot(row.day,row.line)]=true;
            }
        }
        LineDay[] CaptureLineDays(){
            var rows=new List<LineDay>();
            foreach(var r in lineDays)if(r.samples>0&&wallet.Day-r.day<HistoryDays&&wallet.Day>=r.day)rows.Add(r);
            return rows.ToArray();
        }
        void RestoreLineDays(LineDay[] rows){
            Array.Clear(lineDays,0,lineDays.Length);
            historyLine=observationDay=observationRevision=-1;historyOffset=historyMetric=0;
            if(rows!=null)foreach(var r in rows)lineDays[DaySlot(r.day,r.line)]=r;
            ObserveTransit();
        }
        // Sample after Dispatch has published the current vehicle manifests.
        // Do not add a cumulative boarding count again on pause, reload or replan.
        void ObserveTransit(){
            int day=wallet.Day,minute=Clamp((int)(localTime*60),0,1439);
            if(observationDay==day&&observationMinute==minute&&observationRevision==sim.Revision)return;
            observationDay=day;observationMinute=minute;observationRevision=sim.Revision;
            for(int line=0;line<Passengers.Services;line++){
                var s=passengers.lines[line];
                if(s==null||s.stops.Length==0)continue;
                ref var r=ref lineDays[DaySlot(day,line)];
                int key=line<BusNetwork.LineCount?RouteKey(buses.Lines[line]):0;
                if(r.day!=day||r.samples==0||r.routeKey!=0&&r.routeKey!=key)r=new LineDay{day=day,line=line};
                if(key!=0){
                    r.routeKey=key;
                    r.Accrue(minute,s.boarded,buses.Lines[line].Cost);
                    r.fareRate=wallet.TransitPass?0:sim.FareRiders(line)*TicketPrice.For(line,wallet.BusTariffs);r.fareKnown=true;
                }
                r.samples++;
                r.boarded=Max(r.boarded,s.boarded);
                r.unassigned=passengers.unassignedLine[line];
                int aboard=0;
                for(int j=0;j<s.fleet;j++)aboard+=s.load[j];
                if(r.samples==1||aboard>=r.load){r.load=aboard;r.seats=s.fleet*s.seats;}
                for(int j=0;j<s.waiting.Length;j++)if(s.waiting[j]>r.peak){
                    r.peak=s.waiting[j];r.stop=s.stops[j];r.minute=minute;
                }
            }
        }
        LineDay LineReading(int line,int offset){
            int day=wallet.Day-offset;
            if(day<0)return default;
            var record=lineDays[DaySlot(day,line)];
            return record.day==day?record:default;
        }
        bool HasRecord(int line){
            if(StopCount(line)>0)return true;
            for(int i=0;i<HistoryDays;i++)if(LineReading(line,i).samples>0)return true;
            return false;
        }
        int Metric(LineDay r)=>historyMetric==0?r.boarded:historyMetric==1?r.peak:historyMetric==2?r.load:r.unassigned;
        void LineHistory(Rect anchor){
            float x=Min(W-502,anchor.x-60),y=anchor.y-450;
            LotCard(R(x-16,y-12,494,448));
            Txt(R(x,y,265,36),"Transit history",19,White,true);
            if(Button(R(x+344,y,116,34),"‹  Live lines")){historyLine=-1;historyOffset=0;return;}
            if(Button(R(x,y+46,36,32),"‹")||Button(R(x+424,y+46,36,32),"›")){
                int delta=mouseUI.x<x+200?-1:1;
                for(int i=0;i<Passengers.Services;i++){
                    historyLine=(historyLine+delta+Passengers.Services)%Passengers.Services;
                    if(HasRecord(historyLine))break;
                }
                historyOffset=0;
            }
            Txt(R(x+40,y+44,380,34),LineCode(historyLine)+"     /     Last 30 days",16,Mint,true,1);
            for(int m=0;m<4;m++)if(LotTab(R(x+m*116,y+91,113,33),Measures[m],m==historyMetric))historyMetric=m;
            int max=0;
            for(int n=0;n<HistoryDays;n++)max=Max(max,Metric(LineReading(historyLine,n)));
            for(int n=0;n<HistoryDays;n++){
                int offset=HistoryDays-1-n;
                var row=LineReading(historyLine,offset);
                var cell=R(x+1+n*15.36f,y+141,15.36f,111);
                bool selected=offset==historyOffset;
                Fill(cell,selected?Selected:Recess);
                if(row.samples==0)continue;
                int value=Metric(row);
                float h=Max(2,104f*value/Max(1,max));
                Fill(R(cell.x+2,cell.yMax-h,11,h),selected?Gold:value==0?Muted:Mint,2);
                if(Action(cell,$"Day {row.day+1}   ·   {value:N0}"))historyOffset=offset;
            }
            Txt(R(x,y+253,140,25),"29 days ago",12,Muted);
            Txt(R(x+151,y+253,162,25),"Peak   "+max.ToString("N0"),12,Muted,true,1);
            if(LotTab(R(x+374,y+253,86,25),"Today",historyOffset==0))historyOffset=0;
            var r=LineReading(historyLine,historyOffset);
            if(r.samples==0){Txt(R(x,y+315,460,34),"No observations for this day",16,Pearl,true,1);return;}
            string when=historyOffset==0?"Today":"Day "+(r.day+1);
            Txt(R(x,y+285,460,29),$"{when}    ·    {r.boarded:N0} boardings    ·    {r.unassigned:N0} unassigned",15,White,true);
            string peak=r.peak>0?$"{r.peak:N0} waiting at {r.minute/60:00}:{r.minute%60:00}":"No queue observed";
            Txt(R(x,y+319,326,24),"Largest stop queue     "+peak,14,Pearl);
            Txt(R(x,y+346,330,24),$"Peak on board     {r.load:N0} / {r.seats:N0} seats",14,Pearl);
            if(r.peak>0&&PrimaryButton(R(x+340,y+321,120,42),"Locate peak")){
                goal=Grid.Pos(r.stop%Grid.N,r.stop/Grid.N);goalDistance=126;goalTilt=52;dockMenu=-1;
            }
            Txt(R(x,y+377,460,22),"Observed daily peaks. Transfers count as separate boardings.",12,Muted);
            Txt(R(x,y+400,460,22),"Unassigned trips have no reserved seat in the latest timetable.",12,Muted);
        }
    }
}
