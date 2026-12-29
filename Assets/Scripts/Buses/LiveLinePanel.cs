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
        void BusRunningTimes(float x,float y,BusLine line)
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
            int stop=hover>=0 ? System.Array.IndexOf(line.stops,hover) : -1;
            if(stop<0)stop=0;
            float wait=line.Active ? buses.NextBusMinutes(busIndex,stop,localTime*60) : -1;
            string due=wait<0 ? "—" : wait<=0 ? "Now" : BusDuration(Mathf.CeilToInt(wait*60));

            Fill(R(x,y,306,48),Soft,10);
            Fill(R(x+152,y+8,1,32),Line);
            Txt(R(x+10,y+3,136,18),"Avg. traffic delay",12,Muted,true);
            Txt(R(x+10,y+20,136,24),BusDelay(average),15,DelayTint(average),true);
            Txt(R(x+165,y+3,136,18),line.Active?"Timetable  ›  Stop "+(stop+1):"Next bus",12,line.Active?Mint:Muted,true);
            Txt(R(x+165,y+20,136,24),due,15,wait<0?Muted:Mint,true);
        }

        // Community provides the 351 × 564 panel, title and close button.
        int timetableLine=-1,timetableStop;
        void StopTimetable(float x,float y,BusLine line){
            var service=line.pattern;
            int n=line.stops.Length;
            if(Button(R(x,y,306,34),"‹   Back to line "+(busIndex+1))){timetableLine=-1;return;}
            y+=44;
            int stop=Mathf.Clamp(timetableStop,0,n-1);
            if(Button(R(x,y,42,34),"‹"))stop=(stop+n-1)%n;
            if(Button(R(x+264,y,42,34),"›"))stop=(stop+1)%n;
            timetableStop=stop;
            if(Button(R(x+48,y,210,34),"Visit stop "+(stop+1)+" of "+n,true))GoToLot(line.stops[stop],130);
            y+=49;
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

        void BusRoutePanel(float x,float y)
        {
            for(int i=0;i<BusNetwork.LineCount;i++)
            {
                Rect r=R(x+39*i,y,33,33);
                Color32 color=BusNetwork.Color(i);color.a=255;
                if(busIndex==i||r.Contains(mouseUI))Fill(R(r.x-2,y-2,37,37),White,10);
                Fill(r,Ink,9);
                Fill(R(r.x+2,y+2,29,29),color,7);
                Txt(r,(i+1).ToString(),15,Ink,true,1);
                if(Action(r,"Edit line "+(i+1))){busIndex=i;timetableLine=-1;Preview();}
            }
            y+=46;
            var l=buses.Lines[busIndex];
            void Row(string label,string value,Color? color=null)
            {
                Txt(R(x,y,143,24),label,14,Muted);
                Txt(R(x+145,y,161,24),value,14,color??White,true,2);
                y+=24;
            }
            if(timetableLine==busIndex && l.Active && l.pattern!=null){StopTimetable(x,y,l);return;}
            string state=l.Broken?"Missing street":l.Active?"In service":l.stops.Length==0?"New line":"Add a second stop";
            Row($"Line {busIndex+1} · {l.stops.Length}/24 stops",state,l.Broken?Rose:l.Active?Mint:Gold);
            Row("Loop and fleet",$"{l.Metres:N0} m · {l.Fleet}/{l.Requested} buses");
            // CivicLedger adds an outbound and return trip to the bus matrix.
            // The regular rider count is per person, daily boardings are per trip.
            Row("Regular riders",(l.Riders/2).ToString("N0"));
            y+=5;
            BusRunningTimes(x,y,l);
            if(l.Active&&l.pattern!=null&&Action(R(x+152,y,154,48),"View timetable and demand")){
                timetableLine=busIndex;timetableStop=0;return;
            }
            y+=55;
            LineOccupancy(x,y,306,busIndex,l.Active);
            y+=88;
            Row("Line cost",Money(l.Cost)+" / mo",Gold);
            int fares=sim.FareRiders(busIndex);
            Row("Fares  /  net",Money(fares)+"  /  "+Money(fares-l.Cost),fares<l.Cost?Rose:Mint);
            if(l.Active||l.Express){
                string frequency=l.frequency==0?"Auto":l.frequency==1?"Frequent":"Reduced";
                string spacing=l.pattern!=null?BusDuration(Mathf.RoundToInt(l.pattern.Interval*60)):"—";
                if(Button(R(x,y+2,116,32),l.Express?"Express":"Local",l.Express)){
                    ChangeBusService(!l.Express,l.frequency);return;
                }
                if(Button(R(x+122,y+2,184,32),frequency+" · "+spacing,l.frequency==1)){
                    ChangeBusService(l.Express,(l.frequency+1)%3);return;
                }
                if(CityKits.Active){
                    string fleet=l.coach==1?"Campus shuttle":l.coach==2?"School bus":"City coach";
                    if(Button(R(x,y+38,306,26),"Vehicle     ·     "+fleet+"    ›")){
                        var edit=new Edit{bus=busIndex,busBefore=l.Snapshot()};
                        l.coach=(l.coach+1)%3;Record(edit);PlayBuild();
                    }
                }else Txt(R(x,y+37,306,24),"Tap Local for express. Select a street to edit.",12,Muted);
                y+=69;
            }else{
                Row("Network cost",Money(sim.Stats.BusExpense)+" / mo",Gold);
                Txt(R(x,y+4,306,21),"Click streets to add stops ($250 each).",13,White);
                Txt(R(x,y+24,306,21),"Hover for arrival. Click a stop to remove it.",13,Muted);
                y+=45;
            }
            if(Button(R(x,y,148,36),"View first stop")&&l.stops.Length>0){GoToLot(l.stops[0],145);goalTilt=60;}
            if(Button(R(x+158,y,148,36),"Clear line")){ChangeStop(-1);return;}
            if(Button(R(x,y+44,148,36),"Meet a rider")){MeetBusRider(busIndex);return;}
            if(Button(R(x+158,y+44,148,36),"Watch boarding",true))WatchLine(busIndex);
        }
    }
}
