using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Eight three-bit exceptions ride with the jobs. A zero word is a legacy save.
    internal static class TicketPrice
    {
        internal static int For(int service,int fares){
            if(service<0)return 0;
            if(service>=Passengers.M)return service<Passengers.R?2:4;
            int code=fares>>(service*3)&7;
            return code==1?0:code==0?1:code;
        }
    }
    public partial struct Citizen
    {
        internal int PayingService(int tariffs){
            if(tariffs==0)return FareService;
            int best=ServiceAt(0);
            for(int j=1;j<LegCount;j++){
                int next=ServiceAt(j);
                if(TicketPrice.For(next,tariffs)>TicketPrice.For(best,tariffs))best=next;
            }
            return best;
        }
    }
    public sealed partial class CitySim
    {
        internal (int changes,int sales,int lost) Reprice(int line,int code,List<int> proposed){
            int pack=(State.BusTariffs&~(7<<(line*3)))|(code<<(line*3));
            int changes=0,sales=0,lost=0;
            for(int k=0;k<living;k++){
                var c=residents[k];
                for(int j=0;j<c.LegCount;j++){
                    if(c.ServiceAt(j)!=line)continue;
                    if(c.Transfer)changes++;
                    int a=c.BoardAt(j),b=c.AlightAt(j);
                    if(!proposed.Contains(a)||!proposed.Contains(b))lost++;
                    else if(!State.TransitPass&&c.PayingService(pack)==line)sales+=TicketPrice.For(line,pack);
                    break;
                }
            }
            return (changes,sales,lost);
        }
    }
    public sealed partial class BusNetwork
    {
        static int FleetTarget(float distance,int frequency){
            int fleet=Clamp(CeilToInt(distance/202f),1,MaxFleet);
            return frequency==1?Min(MaxFleet,fleet+Max(1,fleet/2)):frequency==2?Max(1,(fleet+1)/2):fleet;
        }
        internal string QuoteRoute(int line,List<int> plan,List<int> path,out int needed,out int metres,out int charge){
            needed=metres=charge=0;path.Clear();
            var l=Lines[line];
            if(l.surveyed)return "Surveyed route is read-only";
            if(plan.Count<2||plan.Count>MaxStops)return "Choose between 2 and 24 stops";
            for(int i=0;i<plan.Count;i++){
                int stop=plan[i];
                if(!ValidRoad(stop)||tiles[stop].slip!=0||tiles[stop].roundabout)return "Stop "+(i+1)+" needs a through street";
                if(plan.IndexOf(stop)!=i)return "Choose a different street for each stop";
                if(Array.IndexOf(l.stops,stop)>=0)continue;
                if(tiles[stop].loadingMate>0||tiles[stop].spanRoot>0)return "Keep stops outside loading spaces and raised spans";
                if(tiles[stop].furniture!=0)return "Clear the pavement at stop "+(i+1);
                charge+=StopPrice;
            }
            var stops=plan.ToArray();
            if(l.Express&&!stops.AsSpan().SequenceEqual(l.stops))return "Switch to local service to edit stops";
            if(!TraceLoop(stops,plan.Count))return "No legal loop through these stops";
            float length=0;
            var measuredLoop=measured!=null?MeasuredRoute(stops):null;
            if(measuredLoop!=null){
                foreach(var leg in measuredLoop){path.Add(leg.tile);length+=leg.length;}
            }else{
                for(int j=0,k=0;j<cells.Count;j++)
                    length+=Segment(j,k<plan.Count&&offsets[k]==j?k++:-1).length;
                path.AddRange(cells);
            }
            needed=Min(MaxFleet,FleetTarget(length,l.frequency)+(l.extraCoach?1:0));metres=RoundToInt(length);
            return charge>sim.State.Money?"Insufficient funds":null;
        }
    }
    public sealed partial class Mayor
    {
        readonly List<int> draftStops=new(),draftLoop=new();
        int editLine=-1,editStop,ticket,coachCount,routeLength,routePrice,transferReview,projectedReceipts,missingStops,routeDraftRevision;
        string routeIssue;
        bool EditingRoute=>panel==Panel.Buses&&editLine==busIndex;
        void DraftRoute(){
            var l=buses.Lines[busIndex];
            if(l.surveyed){Notify("Surveyed route is read-only");return;}
            compareBuses=false;timetableLine=-1;busSettings=true;
            editLine=busIndex;editStop=0;ticket=l.ticket;draftStops.Clear();draftStops.AddRange(l.stops);PriceRoute();
        }
        void PriceRoute(){
            routeIssue=buses.QuoteRoute(editLine,draftStops,draftLoop,out coachCount,out routeLength,out routePrice);
            (transferReview,projectedReceipts,missingStops)=sim.Reprice(editLine,ticket,draftStops);
            routeDraftRevision=sim.Revision;
            editStop=Clamp(editStop,0,Max(0,draftStops.Count-1));Preview();
        }
        void DraftPlace(int from,int to){
            if(!EditingRoute||to<0||buses.Lines[editLine].Express)return;
            int start=draftStops.IndexOf(from),end=draftStops.IndexOf(to);
            if(start>=0)editStop=start;
            if(end>=0){
                if(start>=0&&start!=end){draftStops.RemoveAt(start);draftStops.Insert(end,from);editStop=end;}
                else editStop=end;
            }else{
                if(draftStops.Count>=BusNetwork.MaxStops||tiles[to].kind!=Kind.Road){Notify("Choose a new road stop, up to 24");return;}
                editStop=Min(draftStops.Count,editStop+1);
                draftStops.Insert(editStop,to);
            }
            PriceRoute();
        }
        void FinishRoute(){
            if(!EditingRoute)return;
            PriceRoute();if(routeIssue!=null){Notify(routeIssue);return;}
            var l=buses.Lines[editLine];
            if(l.surveyed)return;
            var edit=new Edit{bus=editLine,busBefore=l.Snapshot(),price=routePrice};
            l.stops=draftStops.ToArray();l.ticket=(byte)ticket;
            wallet.Money-=routePrice;editLine=-1;
            buses.Refresh();Record(edit);ApplyEdit(edit);PlayBuild();Preview();
            Notify("Line updated   ·   Connections recalculated");
        }
        readonly Rect[] routeLabels=new Rect[BusNetwork.MaxStops];
        void RouteOverlay(){
            if(!EditingRoute)return;
            if(routeDraftRevision!=sim.Revision)PriceRoute();
            if(Event.current.type!=EventType.Repaint)return;
            Vector3 Pixel(int id){
                var p=cam.WorldToScreenPoint(Pos(id%N,id/N)+Vector3.up);
                return new Vector3(p.x/scale,H-p.y/scale,p.z);
            }
            for(int k=0;k<draftLoop.Count;k++){
                var a=Pixel(draftLoop[k]);var b=Pixel(draftLoop[(k+1)%draftLoop.Count]);
                if(a.z>0&&b.z>0)DesignLine(a,b,4,Gold);
            }
            int visible=0;
            for(int step=0;step<draftStops.Count;step++){
                int i=(editStop+step)%draftStops.Count;
                var p=Pixel(draftStops[i]);if(p.z<0)continue;
                var r=R(p.x-13,p.y-13,26,26);
                if(r.x<0||r.y<0||r.xMax>W||r.yMax>(CityBarVisible?BarTop:H))continue;
                if(r.Overlaps(R(W-373,100,351,564)))continue;
                int j=0;
                while(j<visible&&!routeLabels[j].Overlaps(r))j++;
                if(j<visible)continue;
                routeLabels[visible++]=r;
                Fill(r,i==editStop?Gold:White,13);Txt(r,(i+1).ToString(),13,Ink,true,1);
                if(!buses.Lines[editLine].Express&&i==editStop&&anchor>=0&&hover>=0&&dragged)DesignLine(p,Pixel(hover),3,Mint);
            }
        }
        void RouteSheet(float x,float y){
            Txt(R(x,y,223,28),"Stop order   ·   "+draftStops.Count+" / 24",16,White,true);
            if(HudLink(R(x+217,y,90,28),"Discard",Muted)){editLine=-1;Preview();return;}
            for(int i=0;i<draftStops.Count;i++){
                if(LotTab(R(x+(i%8)*38,y+34+i/8*32,35,28),(i+1).ToString(),editStop==i)){
                    editStop=i;GoToLot(draftStops[i],165);
                }
            }
            if(buses.Lines[editLine].Express){
                Txt(R(x,y+154,306,23),"Express service   ·   Fare only",14,Mint,true);
                Txt(R(x,y+181,306,23),"Switch to Local to edit the full stop order.",13,Pearl);
            }else{
                int step=Button(R(x,y+135,90,31),"‹ Earlier")?-1:Button(R(x+96,y+135,91,31),"Later ›")?1:0;
                if(step!=0&&editStop+step>=0&&editStop+step<draftStops.Count){
                    int i=editStop;editStop+=step;
                    (draftStops[i],draftStops[editStop])=(draftStops[editStop],draftStops[i]);PriceRoute();
                }
                if(HudLink(R(x+193,y+135,113,31),"Remove",Rose)&&draftStops.Count>2){draftStops.RemoveAt(editStop);PriceRoute();}
                Txt(R(x,y+174,306,21),"Click a street to insert after stop "+(editStop+1)+".",13,White);
                Txt(R(x,y+195,306,21),"Or drag from a stop onto a street or stop.",13,Muted);
            }
            for(int i=0;i<=4;i++)
                if(LotTab(R(x+i*62,y+224,58,30),i==0?"Std $1":i==1?"Free":"$"+i,i==ticket)){ticket=i;PriceRoute();}
            Txt(R(x,y+263,302,22),wallet.TransitPass?"City pass overrides all fares":$"{routeLength:N0} m    ·    {coachCount} buses requested",14,Mint,true);
            Txt(R(x,y+286,305,22),$"{transferReview} transfers to review   ·   {missingStops} reroutes",13,Pearl);
            Txt(R(x,y+309,305,22),"Retained trips   "+Money(projectedReceipts)+" / mo in fares",13,Pearl);
            int cost=coachCount*32+draftStops.Count*3;
            Txt(R(x,y+332,305,22),"Full fleet   "+Money(cost)+" / mo   ·   Net "+Money(projectedReceipts-cost),13,Gold);
            if(routeIssue!=null)Txt(R(x,y+369,306,36),routeIssue,13,Rose,true,1);
            else if(PrimaryButton(R(x,y+368,306,37),"Apply line    ·    "+Money(routePrice)))FinishRoute();
        }
    }
}
