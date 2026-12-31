using UnityEngine;

namespace Haven
{
    public sealed partial class Mayor
    {
        // ServicePattern is the boarding ledger used by the vehicles. Reading
        // just this line on repaint avoids a citywide resident scan in OnGUI.
        void LineOccupancy(float x,float y,float width,int network,bool active)
        {
            if(Event.current.type!=EventType.Repaint)return;
            var line=active && passengers!=null?passengers.lines[network]:null;
            int load=0,capacity=0,waiting=0,entering=0,leaving=0;
            if(line!=null)
            {
                capacity=line.seats*line.fleet;
                for(int k=0;k<line.fleet;k++)
                {
                    load+=line.load[k];
                    entering+=line.entered[k];
                    leaving+=line.exited[k];
                }
                for(int s=0;s<line.waiting.Length;s++)waiting+=line.waiting[s];
            }
            var accent=capacity>0 && load>=capacity?Gold:Mint;
            Fill(R(x,y,width,82),Soft,10);
            Txt(R(x+10,y+4,115,18),"Seats in use",12,Muted,true);
            Txt(R(x+10,y+21,117,24),line==null?"—":$"{load:N0} / {capacity:N0}",15,accent,true);
            Txt(R(x+131,y+4,69,18),"Waiting",12,Muted,true);
            Txt(R(x+131,y+21,70,24),line==null?"—":waiting.ToString("N0"),15,White,true);
            Txt(R(x+202,y+4,width-212,18),"Boarded today",12,Muted,true,2);
            Txt(R(x+202,y+21,width-212,24),line==null?"—":line.boarded.ToString("N0"),15,White,true,2);
            Fill(R(x+10,y+48,width-20,4),Ink,2);
            if(capacity>0 && load>0)
                Fill(R(x+10,y+48,(width-20)*Mathf.Clamp01(load/(float)capacity),4),accent,2);
            Txt(R(x+10,y+55,78,22),"Boarding",13,Muted);
            Txt(R(x+89,y+55,49,22),line==null?"—":entering.ToString("N0"),14,White,true,2);
            Fill(R(x+width*.5f,y+59,1,14),Line);
            Txt(R(x+width*.5f+14,y+55,70,22),"Exiting",13,Muted);
            Txt(R(x+width-62,y+55,52,22),line==null?"—":leaving.ToString("N0"),14,White,true,2);
        }

        static string BusDuration(int seconds)
        {
            if(seconds<60)return seconds+" s";
            return seconds%60==0 ? seconds/60+" min" : $"{seconds/60} min {seconds%60:00} s";
        }

        static string BusDelay(float seconds)
        {
            if(seconds<0)return "—";
            int rounded=Mathf.RoundToInt(seconds);
            return rounded==0 ? "On time" : BusDuration(rounded);
        }

        static Color32 DelayTint(float seconds)
            =>seconds<0?Muted:seconds<.5f?Mint:seconds<60?Gold:Rose;

        // Delay is measured against free-flow travel, in city seconds.
        // The next arrival is a duration from the current city minute.
        void BusRunningTimes(float x,float y,BusLine line,int stop)
        {
            if(Event.current.type!=EventType.Repaint)return;
            float delay=0;
            int reports=0;
            for(int v=0;v<line.Fleet;v++)
            {
                float seconds=buses.DelaySeconds(busIndex,v);
                if(seconds<0)continue;
                delay+=seconds;
                reports++;
            }
            float average=reports>0 ? delay/reports : -1;
            float wait=line.Active ? buses.NextBusMinutes(busIndex,stop,localTime*60) : -1;
            string due=wait<0 ? "—" : wait<=0 ? "Now" : BusDuration(Mathf.CeilToInt(wait*60));

            Txt(R(x,y,170,20),"Next bus at stop "+(stop+1),13,Muted);
            Txt(R(x,y+20,171,36),due,24,Mint,true);
            Txt(R(x+176,y,130,20),"Avg. traffic delay",13,Muted,false,2);
            Txt(R(x+176,y+20,130,36),BusDelay(average),17,DelayTint(average),true,2);
        }

        // Community provides the 351 × 564 panel, title and close button.
        int timetableLine=-1,timetableStop;
        void StopTimetable(float x,float y,BusLine line){
            var service=line.pattern;
            int n=line.stops.Length;
            if(LotTab(R(x,y,86,34),"Live")){timetableLine=-1;busSettings=false;return;}
            if(LotTab(R(x+88,y,110,34),"Service")){timetableLine=-1;busSettings=true;return;}
            if(LotTab(R(x+200,y,106,34),stopReport?"Timetable":"Peak hours",true))stopReport=!stopReport;
            y+=44;
            int stop=Mathf.Clamp(timetableStop,0,n-1);
            if(Button(R(x,y,42,34),"‹"))stop=(stop+n-1)%n;
            if(Button(R(x+264,y,42,34),"›"))stop=(stop+1)%n;
            timetableStop=stop;
            if(PrimaryButton(R(x+48,y,210,34),"Visit stop "+(stop+1)+" of "+n))GoToLot(line.stops[stop],130);
            y+=49;
            if(stopReport){PeakSheet(x,y,line,stop);return;}
            int board=0,alight=0;
            for(int k=0;k<n;k++){
                int origin=busIndex*BusNetwork.MaxStops*BusNetwork.MaxStops;
                board+=sim.BusTrips[origin+stop*BusNetwork.MaxStops+k];
                alight+=sim.BusTrips[origin+k*BusNetwork.MaxStops+stop];
            }
            void Pair(string title,string value,float dy,Color color){
                Txt(R(x+11,y+dy,151,24),title,14,Muted);
                Txt(R(x+156,y+dy,139,24),value,14,color,true,2);
            }
            Fill(R(x,y,306,87),Soft,9);
            Pair("Daily demand",board.ToString("N0")+" board",5,White);
            Pair("Daily arrivals",alight.ToString("N0")+" alight",31,White);
            Pair("Waiting now",service.waiting[stop].ToString("N0"),57,Mint);
            y+=100;
            Txt(R(x,y,306,25),"Next departures   ·   city time",15,White,true);
            y+=31;
            float now=localTime*60;
            int first=service.RunAt(stop,now);
            if(service.Arrival(first,stop)+service.dwell[stop]<now)first++;
            int last=service.firstRun+service.ScheduledRuns;
            int printed=0;
            for(int run=first;run<last&&printed<5;run++){
                float arrival=service.Arrival(run,stop);
                float leave=arrival+service.dwell[stop];
                if(leave<now||leave>=1440)continue;
                int seconds=Mathf.FloorToInt(leave*60);
                string at=ClockText(seconds/60)+":"+(seconds%60).ToString("00");
                if((printed&1)==0)Fill(R(x,y+printed*30,306,30),Soft,5);
                Pair(at,arrival<=now?"Boarding":BusDuration(Mathf.CeilToInt((leave-now)*60)),3+printed*30,arrival<=now?Mint:White);
                printed++;
            }
            if(printed==0)Txt(R(x,y,306,27),"No more departures today",14,Muted);
        }

        void ChangeBusService(bool express,int frequency){
            var edit=new Edit{bus=busIndex,busBefore=buses.Lines[busIndex].Snapshot()};
            var error=buses.SetService(busIndex,express,frequency);
            if(error!=null){Notify(error);return;}
            Record(edit);ApplyEdit(edit);PlayBuild();Preview();
        }

        bool busSettings;

        void BusRoutePanel(float x,float y)
        {
            for(int i=0;i<BusNetwork.LineCount;i++){
                Rect r=R(x+39*i,y,33,33);
                RouteBadge(r,(i+1).ToString(),BusNetwork.Color(i),i==busIndex);
                if(Action(r,"Edit line "+(i+1))){
                    editLine=-1;busIndex=i;timetableLine=-1;busSettings=false;Preview();return;
                }
            }
            y+=46;
            var l=buses.Lines[busIndex];
            if(timetableLine==busIndex && l.Active && l.pattern!=null){StopTimetable(x,y,l);return;}
            if(EditingRoute){RouteSheet(x,y);return;}
            int n=l.stops.Length;
            string state=l.Broken?"Missing street":l.Active?"In service":n==0?"New line":"Add a second stop";
            Txt(R(x,y,141,28),"Line "+(busIndex+1),21,White,true);
            Txt(R(x+142,y,164,28),state,14,l.Broken?Rose:l.Active?Mint:Gold,true,2);
            Txt(R(x,y+29,306,22),$"{n}/{BusNetwork.MaxStops} stops   ·   {l.Metres:N0} m   ·   {l.Fleet}/{l.Requested} buses",14,Muted);
            y+=58;
            bool settings=busSettings||!l.Active;
            if(l.Active){
                if(LotTab(R(x,y,86,36),"Live",!settings,"See buses and riders"))busSettings=false;
                if(LotTab(R(x+88,y,110,36),"Service",settings,"Edit stops, fares and frequency"))busSettings=true;
                if(l.pattern!=null&&LotTab(R(x+200,y,106,36),"Timetable",false,"Departures by stop")){
                    timetableLine=busIndex;timetableStop=0;return;
                }
            }
            y+=44;
            if(settings){BusServicePanel(x,y,l);return;}

            // Each marker visits its stop. Hover previews the next arrival.
            Color32 route=BusNetwork.Color(busIndex);route.a=255;
            int stop=hover>=0?System.Array.IndexOf(l.stops,hover):-1;
            float step=286f/Mathf.Max(1,n-1);
            Fill(R(x+10,y+17,286,3),route,1);
            for(int i=0;i<n;i++){
                float cx=x+10+i*step;
                Rect hit=R(cx-step/2,y,step,36);
                hit.xMin=Mathf.Max(hit.xMin,x);hit.xMax=Mathf.Min(hit.xMax,x+306);
                if(hit.Contains(mouseUI))stop=i;
                if(Action(hit,"Visit stop "+(i+1))){GoToLot(l.stops[i],145);goalTilt=60;return;}
                Fill(R(cx-4,y+14,8,8),route,4);
                Fill(R(cx-2,y+16,4,4),Ink,2);
            }
            stop=Mathf.Max(0,stop);
            Fill(R(x+3+step*stop,y+11,14,14),route,7);
            Fill(R(x+6+step*stop,y+14,8,8),White,4);
            BusRunningTimes(x,y+45,l,stop);
            if(l.pattern!=null&&HudLink(R(x-8,y+101,112,30),"Timetable  ›",Mint)){
                timetableLine=busIndex;timetableStop=stop;return;
            }
            LineOccupancy(x,y+143,306,busIndex,true);
            // The trip matrix includes both directions for each regular rider.
            Txt(R(x,y+232,152,28),"Regular riders",14,Muted);
            Txt(R(x+153,y+232,153,28),(l.Riders/2).ToString("N0"),15,White,true,2);
            Fill(R(x,y+270,306,1),Line);
            if(HudLink(R(x,y+282,140,40),"Meet a rider",White)){MeetBusRider(busIndex);return;}
            if(PrimaryButton(R(x+148,y+282,158,40),"Watch boarding"))WatchLine(busIndex);
        }

        void BusServicePanel(float x,float y,BusLine l){
            bool Setting(float dy,string name,string value){
                Rect r=R(x,y+dy,306,40);
                if(r.Contains(mouseUI))Fill(r,Soft,6);
                Txt(R(x,y+dy,104,40),name,14,Muted);
                Txt(R(x+104,y+dy,202,40),value+"    ›",14,White,true,2);
                return Action(r,"Change "+name.ToLowerInvariant());
            }
            if(l.surveyed){
                Txt(R(x,y,305,40),"Surveyed service   ·   Read only",15,Gold,true);
                Txt(R(x,y+47,305,40),"Use Live to explore this route.",14,White);
            }else if(l.Active||l.Express){
                if(Setting(0,"Stops",l.Express?"Express":"Local")){
                    ChangeBusService(!l.Express,l.frequency);return;
                }
                string frequency=l.frequency==0?"Auto":l.frequency==1?"Frequent":"Reduced";
                string spacing=l.pattern!=null?BusDuration(Mathf.RoundToInt(l.pattern.Interval*60)):"—";
                if(Setting(40,"Frequency",frequency+" · "+spacing)){
                    ChangeBusService(l.Express,(l.frequency+1)%3);return;
                }
                string fleet=l.coach==1?"Campus shuttle":l.coach==2?"School bus":"City coach";
                if(CityKits.Active&&Setting(80,"Vehicle",fleet)){
                    var edit=new Edit{bus=busIndex,busBefore=l.Snapshot()};
                    l.coach=(l.coach+1)%3;Record(edit);PlayBuild();
                }
            }else{
                Txt(R(x,y,306,30),l.Broken?"Reconnect the route":"Build a route",18,White,true);
                Txt(R(x,y+36,306,24),"Click streets to add stops ($250 each).",14,White);
                Txt(R(x,y+62,306,24),"Click a stop again to remove it.",14,Muted);
                Txt(R(x,y+88,306,24),"Service starts with two connected stops.",14,Muted);
            }
            Fill(R(x,y+127,306,1),Line);
            void Row(int dy,string label,int value,Color tint){
                Txt(R(x,y+dy,155,26),label,14,Muted);
                Txt(R(x+156,y+dy,150,26),Money(value),15,tint,true,2);
            }
            int fares=sim.FareRiders(busIndex)*TicketPrice.For(busIndex,wallet.BusTariffs);
            Txt(R(x,y+142,306,22),"Monthly finances",15,White,true);
            Row(170,"Line cost",l.Cost,White);
            Row(197,wallet.TransitPass?"City pass":l.ticket==1?"Free line":"Fares   ·   $"+TicketPrice.For(busIndex,wallet.BusTariffs),fares,White);
            Row(224,"Net",fares-l.Cost,fares<l.Cost?Rose:Mint);
            if(!l.Active)Row(251,"Network cost",sim.Stats.BusExpense,Gold);
            else if(Button(R(x,y+248,306,32),"Compare service trials   ›")){OpenLineLab(busIndex,0);return;}
            if(l.stops.Length==0||l.surveyed)return;
            if(l.Active&&Button(R(x,y+282,178,40),l.Express?"Edit express fare":"Edit stops & fare")){DraftRoute();return;}
            if(!l.Active&&HudLink(R(x,y+282,146,40),"View first stop",Mint)){GoToLot(l.stops[0],145);goalTilt=60;}
            if(HudLink(R(x+188,y+282,118,40),"Clear line",Rose))ChangeStop(-1);
        }
    }
}
