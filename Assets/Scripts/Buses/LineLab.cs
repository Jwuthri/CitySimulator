using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Mayor
    {
        [Serializable] struct TrialDay
        {
            public int day,minutes,rides,peak,seats,calls,left,changes;
            public long cost,fares;
            public float wait;
            public bool fareKnown;
            public int[] riders;
        }
        [Serializable] struct LineTrial
        {
            public int line,kind,day,route,prior,stop,tile,curb,lost,coach,rate,hour;
            public bool interrupted;
            public TrialDay[] before,after;
        }
        readonly List<LineTrial> trials=new();
        int labLine,labStop,labKind,labIndex,labCurb,labLost,labLoads,labSpare;
        int labDay,labVersion;
        string labIssue;
        readonly List<int> labStops=new(),labRoad=new();
        static readonly string[] labNames={"Extra coach","Short turn","Receiving hours"};
        void RestoreTrials(LineTrial[] saved){
            trials.Clear();
            if(saved==null)return;
            foreach(var t in saved)if((uint)t.line<BusNetwork.LineCount&&(uint)t.kind<3&&t.day>=0&&t.day<=wallet.Day&&
                t.before?.Length==7&&t.after?.Length==7&&(uint)t.tile<Grid.Count)trials.Add(t);
        }
        TrialDay TrialReading(int day,int line,int route,int signature,int stop){
            if(day<0)return default;
            var r=lineDays[DaySlot(day,line)];
            var d=new TrialDay{day=day};
            if(r.day==day&&r.routeKey==route&&r.minutes>0){
                d.minutes=r.minutes;d.rides=r.observed;d.peak=r.load;d.seats=r.seats;
                d.cost=r.costMinutes;d.fares=r.fareMinutes;d.fareKnown=r.fareKnown;
            }
            HashSet<int> seen=null;
            for(int h=0;h<24;h++){
                var entry=passengers.Past(day,line,signature,stop,h);
                if(entry.calls==0)continue;
                d.calls+=entry.calls;d.left+=entry.left;d.changes+=entry.transfers;d.wait+=entry.transferWait;
                if(entry.identified!=null)(seen??=new()).UnionWith(entry.identified);
            }
            if(seen!=null){d.riders=new int[seen.Count];seen.CopyTo(d.riders);}
            return d;
        }
        void CloseTrials(){
            for(int i=0;i<trials.Count;i++){
                var t=trials[i];int index=wallet.Day-t.day-2;
                if(t.interrupted||index<0||index>=7)continue;
                var l=buses.Lines[t.line];
                if(!l.Active||l.signature!=t.route||l.Fleet!=t.coach||l.Cost!=t.rate||
                    t.kind==2&&((uint)t.curb>=tiles.Length||tiles[t.curb].loadingMate==0||tiles[t.curb].loadingStart!=t.hour))
                    t.interrupted=true;
                else{
                    t.after=(TrialDay[])t.after.Clone();
                    t.after[index]=TrialReading(wallet.Day-1,t.line,RouteKey(l),t.route,t.stop);
                }
                trials[i]=t;
            }
        }
        void OpenLineLab(int line,int stop){
            if((uint)line>=BusNetwork.LineCount||!buses.Lines[line].Active)return;
            Open(Panel.LineLab);labLine=line;labStop=Clamp(stop,0,buses.Lines[line].stops.Length-1);
            labIndex=trials.FindIndex(t=>t.line==line);labKind=0;PriceTrial();
        }
        void PriceTrial(){
            var l=buses.Lines[labLine];
            labDay=wallet.Day;labVersion=sim.Revision;labStops.Clear();labLost=labLoads=0;labCurb=-1;
            labSpare=Max(0,buses.AvailableCoaches(labLine)-l.Fleet);
            if(!l.Active||(uint)labStop>=l.stops.Length){labIssue="Route unavailable";return;}
            int address=l.stops[labStop];
            int distance=4;
            for(int dx=-3;dx<=3;dx++)for(int dy=-3;dy<=3;dy++){
                int at=address+dx+dy*Grid.N;
                if((uint)at>=tiles.Length||tiles[at].loadingMate==0||tiles[at].loadingStart==9||tiles[at].loadingEnd<=9)continue;
                int blocks=Journey.Blocks(at,address,Grid.N);
                if(blocks>=distance)continue;
                int mate=tiles[at].loadingMate-1;
                if((uint)mate>=tiles.Length||!CurbWindow.Pair(at,tiles[at],mate,tiles[mate],Grid.N))continue;
                distance=blocks;labCurb=at;
            }
            for(int i=0;i<sim.DeliveryCount;i++){
                var d=sim.DeliveryAt(i);int road=d.Bay-1;
                if(road<0||Journey.Blocks(road,address,Grid.N)>3)continue;
                if(d.Unload<540)labLoads++;

            }
            if(labKind==1){
                labStops.AddRange(l.stops);
                if(labStop>=1&&labStop<l.stops.Length-1)labStops.RemoveRange(labStop+1,l.stops.Length-labStop-1);
                labLost=sim.Reprice(labLine,l.ticket,labStops).lost;
            }
            labIssue=trials.Exists(t=>t.line==labLine&&!t.interrupted&&wallet.Day<t.day+8)?"An observation week is already running.":
                l.surveyed&&labKind!=2?"Surveyed routes are read-only.":
                labKind==0?(l.extraCoach?"Extra coach already assigned.":labSpare==0||l.Requested>l.Fleet?"No spare coach at a connected depot.":null):
                labKind==1?(labStops.Count==l.stops.Length?"Choose an intermediate stop as the new terminus.":buses.QuoteRoute(labLine,labStops,labRoad,out _,out _,out _)):
                labCurb<0?"No nearby adjustable loading window.":wallet.Money<35?"Need $35 to change hours.":null;
        }
        void CommitTrial(){
            PriceTrial();if(labIssue!=null){Notify(labIssue);return;}
            var l=buses.Lines[labLine];
            var t=new LineTrial{line=labLine,day=wallet.Day,kind=labKind,stop=labStop,tile=l.stops[labStop],
                prior=l.signature,curb=labCurb,lost=labLost,hour=9,before=new TrialDay[7],after=new TrialDay[7]};
            for(int k=0;k<7;k++)t.before[k]=TrialReading(t.day-7+k,t.line,RouteKey(l),l.signature,t.stop);
            if(labKind==2){
                int prior=selected;bool flip=otherCurb;
                selected=labCurb;otherCurb=Streets.CurbDirection(tiles,selected)!=tiles[selected].loadingSide;
                curbStart=9;curbEnd=tiles[selected].loadingEnd;ApplyCurb(false);
                selected=prior;otherCurb=flip;
                if(tiles[labCurb].loadingStart!=9)return;
            }else{
                var edit=new Edit{bus=labLine,busBefore=l.Snapshot()};
                if(labKind==0)l.extraCoach=true;else l.stops=labStops.ToArray();
                buses.Refresh();
                if(!l.Active||labKind==0&&l.Fleet!=edit.busBefore.vehicles.Length+1){
                    buses.Lines[labLine]=edit.busBefore;buses.Refresh();Notify("Service unavailable");return;
                }
                Record(edit);ApplyEdit(edit);
            }
            t.route=l.signature;t.coach=l.Fleet;t.rate=l.Cost;
            trials.Insert(0,t);if(trials.Count>24)trials.RemoveAt(24);
            labIndex=0;labVersion=-1;
        }
        void LineLabSheet(){
            float x=(W-800)/2,y=(H-498)/2;
            Card(R(x,y,800,498));Fill(R(x+1,y+1,798,496),Solid(0x151d25,253),10);x+=22;y+=15;
            if(Sym(R(x+719,y,35,35),24,"Close")){Close();return;}
            Txt(R(x,y,610,33),"Bus "+(labLine+1)+"    /    Service trials",21,White,true);
            if(midnightPending)return;
            var l=buses.Lines[labLine];
            if(!l.Active){Txt(R(x,y+77,740,44),"Reconnect this line to compare service.",17,Pearl);return;}
            if(labVersion!=sim.Revision||labDay!=wallet.Day)PriceTrial();
            if(labIndex>=0&&labIndex<trials.Count){
                TrialResults(x,y,trials[labIndex]);return;
            }
            if(Button(R(x+498,y,36,34),"‹")){labStop=(labStop+l.stops.Length-1)%l.stops.Length;PriceTrial();}
            if(Button(R(x+662,y,36,34),"›")){labStop=(labStop+1)%l.stops.Length;PriceTrial();}
            Txt(R(x+534,y,128,34),"Stop "+(labStop+1),15,Mint,true,1);
            for(int j=0;j<3;j++)if(LotTab(R(x+j*254,y+56,246,35),labNames[j],labKind==j)){labKind=j;PriceTrial();}
            Fill(R(x,y+114,756,129),Recess,10);
            string title=labKind==0?$"{l.Fleet} → {l.Fleet+1} coaches":labKind==1?$"{l.stops.Length} → {labStops.Count} stops":"Open receiving at 09:00";
            string detail=labKind==0?$"{labSpare} available    ·    +$32 per month":labKind==1?$"{labLost} current riders lose a platform on this line":
                labCurb<0?"Requires a reserved pair within three blocks.":$"{Location(labCurb)}    ·    $35 once    ·    {labLoads} nearby early loads today";
            Txt(R(x+18,y+126,717,38),title,21,White,true);
            Txt(R(x+18,y+168,717,28),detail,15,Mint,true);
            Txt(R(x+18,y+202,717,27),labIssue??"The change stays in place until you edit it or undo.",14,labIssue==null?Pearl:Gold);
            var total=CostOfLine(labLine);
            Txt(R(x,y+260,751,33),"Current stop order    /    Last 30 days",16,White,true);
            Txt(R(x,y+295,751,28),total.minutes==0?"No measured service yet":$"{total.minutes:N0} service minutes    ·    {total.rides:N0} boardings    ·    ${total.cost:N2} cost    ·    {total.peak} peak load",15,Pearl);
            Txt(R(x,y+351,750,29),"Compare seven completed days before the change with seven starting tomorrow.",14,Muted);
            int saved=trials.FindIndex(t=>t.line==labLine);
            if(saved>=0&&Button(R(x,y+414,183,42),"Past trials"))labIndex=saved;
            if(Button(R(x+222,y+414,186,42),"Save branches"))OpenBranches();
            if(labIssue==null&&PrimaryButton(R(x+497,y+414,259,42),"Apply and measure"))CommitTrial();
        }
        void TrialResults(float x,float y,LineTrial t){
            int elapsed=Clamp(wallet.Day-t.day-1,0,7);
            Txt(R(x,y+42,738,30),$"{labNames[t.kind]}    ·    Stop {t.stop+1}    ·    "+(t.interrupted?"Service changed":elapsed+"/7 complete days"),16,Mint,true);
            string[] labels={"Before  /  After","Service minutes","Cost / fare allocation","Boardings","Peak load / seats","Calls at this stop","Missed events / people","Mean transfer wait at miss"};
            string[] Column(TrialDay[] days,int start){
                long cost=0,fare=0;int minutes=0,rides=0,peak=0,seats=0,calls=0,left=0,changes=0;
                float wait=0;var people=new HashSet<int>();bool known=true;
                foreach(var d in days){
                    if(d.minutes>0){minutes+=d.minutes;cost+=d.cost;fare+=d.fares;known&=d.fareKnown;rides+=d.rides;
                        if(d.peak>=peak){peak=d.peak;seats=d.seats;}}
                    calls+=d.calls;left+=d.left;changes+=d.changes;wait+=d.wait;
                    if(d.riders!=null)people.UnionWith(d.riders);
                }
                return new[]{start+6<0?"No prior week":$"D{Max(0,start)} – D{start+6}",minutes>0?minutes.ToString("N0"):"—",
                    minutes>0?$"${cost/43200d:N2} / "+(known?"$"+(fare/43200d).ToString("N2"):"—"):"—",
                    minutes>0?rides.ToString("N0"):"—",minutes>0?$"{peak} / {seats}":"—",calls>0?calls.ToString():"—",
                    calls>0?$"{left} / {people.Count} identified":"—",changes>0?$"{wait/changes:0.0} min":"—"};
            }
            var a=Column(t.before,t.day-7);var b=Column(t.after,t.day+1);
            for(int j=0;j<labels.Length;j++){
                float top=y+85+34*j;
                if(j%2==0)Fill(R(x,top,754,33),Recess,5);
                Txt(R(x+12,top,298,32),labels[j],14,Muted);
                Txt(R(x+313,top,198,32),a[j],14,Pearl,true,2);
                Txt(R(x+533,top,208,32),b[j],14,White,true,2);
            }
            Txt(R(x,y+366,750,31),(t.route==t.prior?"Same route":$"Route changed   ·   {t.lost} riders lost a stop")+"    ·    — No observations",13,Muted);
            if(trials.FindIndex(r=>r.line==labLine&&r.day!=t.day)>=0&&Button(R(x,y+416,174,39),"Other trials")){
                int k=trials.FindIndex(labIndex+1,r=>r.line==labLine);
                labIndex=k<0?trials.FindIndex(r=>r.line==labLine):k;
            }
            if(PrimaryButton(R(x+516,y+416,240,40),"Compare options")){labIndex=-1;PriceTrial();}
        }
    }
}
