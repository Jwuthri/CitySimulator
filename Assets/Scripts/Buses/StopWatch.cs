using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable] internal struct StopHour
    {
        public int tile,transfers,trip,day,line,stop,hour,route,calls,boarded,left,person,home,member,gaps;
        public float delay,longest,last,transferWait;
        public int[] identified;
        public long vehicles;
        internal int Seen {
            get{int count=0;for(long v=vehicles;v!=0;v&=v-1)count++;return count;}
        }
    }

    internal sealed partial class Passengers
    {
        // Only count a call after its doors close. Sampling a timetable or
        // seeking across a large interval does not manufacture observations.
        readonly StopHour[] hours=new StopHour[M*BusNetwork.MaxStops*24];
        static int HourSlot(int line,int stop,int hour)=>(line*BusNetwork.MaxStops+stop)*24+hour;
        internal StopHour Hour(int line,int stop,int hour){
            var h=hours[HourSlot(line,stop,hour)];
            return h.day==sim.State.Day&&h.route==buses.Lines[line].signature?h:default;
        }
        internal StopHour[] SaveHours(){
            var list=new List<StopHour>();
            foreach(var h in hours)if(h.calls>0&&h.day==sim.State.Day&&h.route==buses.Lines[h.line].signature)list.Add(h);
            return list.ToArray();
        }
        internal void RestoreHours(StopHour[] rows){
            if(rows==null)return;
            foreach(var h in rows){
                if((uint)h.line>=M||(uint)h.stop>=BusNetwork.MaxStops||(uint)h.hour>=24||h.calls<=0||
                    h.day!=sim.State.Day||h.route!=buses.Lines[h.line].signature||!float.IsFinite(h.last)||
                    (int)(h.last/60)!=h.hour||h.vehicles<=0||!float.IsFinite(h.longest)||!float.IsFinite(h.delay))continue;
                hours[HourSlot(h.line,h.stop,h.hour)]=h;ArchiveStop(h);
            }
        }
        internal void NoteCall(int line,int stop,int coach,float minute,float delay,int aboard,int missed,Ticket example,int transfers=0,List<int> people=null,float minutes=0){
            int hour=Clamp((int)(minute/60),0,23);
            var h=Hour(line,stop,hour);
            if(h.calls==0)h=new StopHour{line=line,stop=stop,day=sim.State.Day,route=buses.Lines[line].signature,hour=hour};
            else if(minute<=h.last)return;
            var previous=h.calls>0?h:hour>0?Hour(line,stop,hour-1):default;
            if(previous.calls>0&&minute>previous.last){
                h.gaps++;h.longest=Max(h.longest,(minute-previous.last)*60);
            }
            h.calls++;h.delay+=Max(0,delay);h.vehicles|=1L<<coach;
            h.last=minute;h.boarded+=aboard;h.left+=missed;
            if((uint)stop<buses.Lines[line].stops.Length)h.tile=buses.Lines[line].stops[stop];
            h.transfers+=transfers;h.transferWait+=minutes;
            if(people!=null&&people.Count>0){
                var ids=new HashSet<int>(h.identified??Array.Empty<int>());
                ids.UnionWith(people);h.identified=new int[ids.Count];ids.CopyTo(h.identified);
            }
            if(example.id>0){h.trip=example.run;h.person=example.id;h.home=example.home;h.member=example.member;}
            hours[HourSlot(line,stop,hour)]=h;ArchiveStop(h);
        }
        void StopDeparture(int i,int k,BusLine.CoachPose priorPose,float minute,float previousClock){
            var line=buses.Lines[i];int stop=priorPose.stop;
            if(stop<0||!line.scheduled||minute<=now||minute-now>.3f||now<0||
               line.poses[k].stop==stop||priorPose.remaining<=0)return;
            float close=previousClock+priorPose.remaining;
            if(busMinutes[i*BusNetwork.MaxFleet+k]<close-.001f)return;
            float at=Lerp(now,minute,InverseLerp(previousClock,busMinutes[i*BusNetwork.MaxFleet+k],close));
            int board=0,left=0,transfers=0,bucket=Bucket(at);Ticket sample=default;
            List<int> people=null;float minutes=0;
            // Count unique tickets at this call. A missed departure is a
            // queue event, not another fare or an estimate of unmet demand.
            for(int p=offsets[bucket];p<offsets[bucket+1];p++){
                var t=tickets[activity[p]];
                if(t.network!=i||t.from!=stop||t.seat<0||t.queue>at)continue;
                if(t.vehicle==k&&Abs(t.doors+priorPose.dwell-close)<.003f)board++;
                else if(t.queue<=at-priorPose.dwell&&t.aboard>busMinutes[i*BusNetwork.MaxFleet+t.vehicle]){
                    left++;(people??=new List<int>()).Add(t.id);if(t.second){transfers++;minutes+=Max(0,at-t.queue);}if(sample.id==0||t.second)sample=t;
                }
            }
            NoteCall(i,stop,k,at,priorPose.delay,board,left,sample,transfers,people,minutes);
        }
    }

    public sealed partial class BusNetwork
    {
        internal int AvailableCoaches(int i){
            var l=Lines[i];if(!l.Active)return 0;
            if(!sim.State.MunicipalFleet)return MaxFleet;
            int n=l.Fleet;
            foreach(var yard in yards)if(yard.spare>0&&(yard.gate==l.stops[0]||TraceLoop(new[]{yard.gate,l.stops[0]},2)))n+=yard.spare;
            return Min(n,MaxFleet);
        }
    }

    public sealed partial class Mayor
    {
        bool stopReport;
        int pickedHour=-1,fleetRevision=-1,fleetLine=-1,available;
        void PeakSheet(float x,float y,BusLine line,int stop){
            int hour=pickedHour<0?Clamp((int)localTime,0,23):pickedHour;
            var h=passengers.Hour(busIndex,stop,hour);
            HistoryStrip(line,stop,hour);
            Txt(R(x,y,192,26),"Boardings by hour",15,White,true);
            if(Button(R(x+208,y,98,27),"Now"))pickedHour=-1;
            int peak=1;
            for(int i=0;i<24;i++)peak=Max(peak,passengers.Hour(busIndex,stop,i).boarded);
            for(int i=0;i<24;i++){
                var row=passengers.Hour(busIndex,stop,i);
                var cell=R(x+12.75f*i,y+34,11,48);
                Fill(cell,hour==i?Selected:Soft,3);
                if(row.calls>0){
                    float height=Max(3,43f*row.boarded/peak);
                    Fill(R(cell.x,cell.yMax-height,11,height),row.left>0?Gold:Mint,2);
                }
                if(hour==i)Fill(R(cell.x,cell.yMax+1,11,2),White);
                if(i%6==0)Txt(R(cell.x,cell.yMax+4,36,16),i.ToString("00"),11,Muted);
                if(Action(cell,$"{i:00}h   ·   "+(row.calls==0?"Unobserved":$"{row.boarded} boarded   /   {row.left} left")))pickedHour=i;
            }
            bool seen=h.calls!=0;
            string Count(int count)=>seen?count.ToString("N0"):"—";
            void Pair(int n,string label,string value,Color c){
                float top=y+105+26*n;
                Txt(R(x,top,171,25),label,13,Muted);
                Txt(R(x+165,top,141,25),value,14,c,true,2);
            }
            Pair(0,$"{hour:00}h  ·  Departures",seen?Count(h.calls):"No observations",White);
            Pair(1,"Longest gap / avg delay",(h.gaps==0?"—":BusDuration(RoundToInt(h.longest)))+" / "+(seen?$"{h.delay/h.calls:0} s":"—"),White);
            Pair(2,"Boarded / left at curb",Count(h.boarded)+" / "+Count(h.left),h.left>0?Gold:Mint);
            if(fleetRevision!=sim.Revision||fleetLine!=busIndex){
                fleetRevision=sim.Revision;fleetLine=busIndex;available=buses.AvailableCoaches(busIndex);
            }
            Pair(3,"Requested / available",line.Requested+" / "+available,available<line.Requested?Rose:White);
            Pair(4,"Dispatched / seen",line.Fleet+" / "+Count(h.Seen),White);
            string limit=line.Requested>available?"Depot capacity limits service":!seen?"Blank hours have no observed calls":h.left==0?"No observed queues left behind":"Gold bars mark missed departures";
            Txt(R(x,y+237,306,25),limit,13,Muted);
            if(h.person>0&&sim.TryResident(h.home,h.member,out var c)&&c.Id==h.person){
                if(Button(R(x,y+265,306,33),"View waiting rider   ·   #"+h.person))ShowPerson(h.home,h.member);
            }else Txt(R(x,y+265,306,30),"No matched waiting rider",13,Muted);
            if(!line.surveyed&&!line.Express&&line.stops.Length>=3){
                if(Button(R(x,y+307,306,36),"Preview short turn from this stop")){
                    DraftRoute();draftStops.Clear();
                    for(int i=0;i<=(line.stops.Length-1)/2;i++)draftStops.Add(line.stops[(stop+i)%line.stops.Length]);
                    PriceRoute();stopReport=false;
                }
            }else Txt(R(x,y+307,306,30),"Short turn needs 3 or more local stops",13,Muted);
        }
    }
}
