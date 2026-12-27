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
            Txt(R(x+165,y+3,136,18),line.Active?"Next at stop "+(stop+1):"Next bus",12,Muted,true);
            Txt(R(x+165,y+20,136,24),due,15,wait<0?Muted:Mint,true);
        }

        // Community provides the 351 × 564 panel, title and close button.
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
                if(Action(r,"Edit line "+(i+1))){busIndex=i;Preview();}
            }
            y+=46;
            var l=buses.Lines[busIndex];
            void Row(string label,string value,Color? color=null)
            {
                Txt(R(x,y,143,24),label,14,Muted);
                Txt(R(x+145,y,161,24),value,14,color??White,true,2);
                y+=24;
            }
            string state=l.Broken?"Missing street":l.Active?"In service":l.stops.Length==0?"New line":"Add a second stop";
            Row($"Line {busIndex+1} · {l.stops.Length}/24 stops",state,l.Broken?Rose:l.Active?Mint:Gold);
            Row("Loop and fleet",$"{l.Metres:N0} m · {l.Fleet} "+(l.Fleet==1?"bus":"buses"));
            // CivicLedger adds an outbound and return trip to the bus matrix.
            // The regular rider count is per person, daily boardings are per trip.
            Row("Regular riders",(l.Riders/2).ToString("N0"));
            y+=5;
            BusRunningTimes(x,y,l);
            y+=55;
            LineOccupancy(x,y,306,busIndex,l.Active);
            y+=88;
            Row("Line cost",Money(l.Cost)+" / mo",Gold);
            Row("Network fares",wallet.TransitPass?"Free travel":Money(sim.Stats.BusRevenue)+" / mo",Mint);
            Row("Network cost",Money(sim.Stats.BusExpense)+" / mo",Gold);
            Fill(R(x,y+3,306,1),Line);y+=9;
            Txt(R(x,y,306,21),"Click streets to add stops ($250 each).",13,White);
            Txt(R(x,y+20,306,21),"Hover for arrival. Click a stop to remove it.",13,Muted);
            y+=46;
            if(Button(R(x,y,148,36),"View first stop")&&l.stops.Length>0){GoToLot(l.stops[0],145);goalTilt=60;}
            if(Button(R(x+158,y,148,36),"Clear line")){ChangeStop(-1);return;}
            if(Button(R(x,y+44,148,36),"Meet a rider")){MeetBusRider(busIndex);return;}
            if(Button(R(x+158,y+44,148,36),"Watch boarding",true))WatchLine(busIndex);
        }
    }
}
