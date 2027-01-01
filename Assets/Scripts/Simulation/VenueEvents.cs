using Unity.Collections;
using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    [Serializable]
    public struct GateBooking
    {
        public int lot,design,day,attendance,demand;
        public int[] admissions;
    }

    public sealed partial class CityState
    {
        // Actual cash, separate from the projected monthly tax balance.
        public int gateReceipts,previousGates,gateToday;
        public float gateThrough;
        public GateBooking[] eventBookings;
    }

    internal sealed class VenueEvent
    {
        internal int lot,design,front,day,capacity,attendance,price,start,duration,interval;
        internal readonly List<int> fans=new List<int>();
        internal int drivers,walkers,riders;
        internal readonly List<int> visitors=new List<int>();
        internal readonly List<(int id,ushort arrive,ushort leave)> supporters=new List<(int,ushort,ushort)>();
        internal int SeatAt(int index)=>Football?(index*1151+lot)%3920:index;
        internal int Seat(int id)=>SeatAt(supporters.FindIndex(f=>f.id==id));
        internal int trainGuests,carGuests,demand;
        // First 46 entries count admissions by minute, last 31 departures.
        internal int[] admissions;
        internal int Visitors=>visitors.Count;
        internal int Forecast(int m,int span)=>FloorToInt(demand*SmoothStep(0,1,(float)m/span));
        internal int End=>start+duration;
        internal int Gates=>start-45;
        internal bool Football=>design==4;
        internal bool Connected=>front>=0;
        internal HomeFixture fixture;
        internal int DaysUntil=>fixture!=null?fixture.day-day:(interval-day%interval)%interval;
        internal bool Today=>Connected&&DaysUntil==0;
        internal int Seed=>unchecked(lot*31+day*997);
        internal string Title=>design==4?"League match":design==5?"Opening night":design==6?"Film screening":design==7?"Casino gala":"Gallery tour";
        internal int Entered(float m)=>admissions!=null?admissions[Clamp(FloorToInt(m-Gates),0,45)]:Today?FloorToInt(attendance*SmoothStep(0,1,(m-Gates)/45f)):0;
        internal int Inside(float m)=>Entered(m)-(admissions!=null?admissions[46+Clamp(FloorToInt(m-End),0,30)]:Today?FloorToInt(attendance*SmoothStep(0,1,(m-End)/30f)):0);
        internal bool Active(float m)=>Today&&m>=Gates-10&&m<End+40;
        internal float Wave(float m){
            if(!Active(m))return 0;
            return m<start?Sin(PI*Clamp01((m-Gates+10)/55f)):1.3f*Sin(PI*Clamp01((m-End)/40f));
        }
        internal void Schedule(int id,Tile t,int date,int road,int residents,int eventLots,HomeFixture imported=null){
            lot=id;day=date;design=t.design;front=road;
            fans.Clear();drivers=riders=walkers=0;visitors.Clear();supporters.Clear();trainGuests=carGuests=0;admissions=null;
            interval=Football?3:design==5?2:1;
            start=Football?1080:design==5?1140:design==6?1110:design==7?1200:840;
            fixture=Football&&imported!=null&&imported.lot==id&&imported.day>=date&&imported.Valid?imported:null;
            if(fixture!=null)start=fixture.minute;
            duration=Football?105:design==7?150:design==8?75:120;
            price=Football?12:design==5?18:design==6?8:design==7?20:6;
            capacity=Min(Football?3456:600,t.Area*(Football?126:design==6?42:55));
            int demand=Min(capacity,(residents/Max(1,eventLots)+240)*(Football?65:25)/100);
            int draw=74+(int)(Geo.Hash((uint)Seed)%27);
            attendance=Today?Max(1,demand*draw/100):0;this.demand=attendance;
        }
    }

    public sealed partial class CitySim
    {
        internal List<VenueEvent> Events=>activeVenues.Events;
        readonly List<int> eventLots=new List<int>();
        readonly Dictionary<int,List<(VenueEvent show,float strength)>> approaches=new Dictionary<int,List<(VenueEvent,float)>>();
        readonly Queue<(int road,int depth)> reach=new Queue<(int,int)>();
        readonly HashSet<int> reached=new HashSet<int>();

        internal VenueEvent EventAt(int id){
            foreach(var e in Events)if(e.lot==id)return e;
            return null;
        }

        // Site edits call Refresh. Day ticks only revisit known lots, including
        // unfinished venues, instead of scanning the city at every midnight.
        void ScheduleEvents(bool advance){
            if(!advance){
                eventLots.Clear();
                for(int j=0;j<BuildingCount;j++){
                    int id=BuildingId(j);
                    if(Catalog.Venue(Tiles[id])&&Tiles[id].lotParent==0)eventLots.Add(id);
                }
            }
            approaches.Clear();
            activeVenues.Schedule(map,sites,eventLots,State.Day,Stats.Population,State.fixture,State.gateThrough,State.eventBookings);
            State.eventBookings=activeVenues.bookings;
        }

        sealed partial class VenuePlan
        {
            internal readonly List<VenueEvent> Events=new List<VenueEvent>();
            internal GateBooking[] bookings;

            internal void Schedule(NativeArray<Tile> tiles,NativeArray<Site> sites,List<int> eventLots,
                int date,int population,HomeFixture fixture,float gateThrough,GateBooking[] prior){
                int open=0;
                foreach(int id in eventLots)if(tiles[id].build==0&&sites[id].Front>=0)open++;
                int used=0;
                // Freeze an event's ticket allocation once the gates open. A
                // refresh, reload or construction elsewhere must not revise sales.
                foreach(int id in eventLots){
                    var t=tiles[id];
                    if(t.build!=0||!Catalog.Venue(t))continue;
                    if(Events.Count==used)Events.Add(new VenueEvent());
                    var e=Events[used++];
                    e.Schedule(id,t,date,sites[id].Front,population,open,fixture);
                    if(!e.Today)continue;
                    if(gateThrough>=e.Gates && prior!=null){
                        foreach(var booking in prior)if(booking.day==date&&booking.lot==id&&booking.design==t.design){
                            e.attendance=Clamp(booking.attendance,0,e.capacity);
                            e.demand=booking.demand>0?Min(booking.demand,e.capacity):e.attendance;
                            if(booking.admissions?.Length==77)e.admissions=booking.admissions;
                            break;
                        }
                    }
                }
                if(used<Events.Count)Events.RemoveRange(used,Events.Count-used);
                // Immutable once published, so a background save can share it.
                bookings=used==0?null:new GateBooking[used];
                for(int i=0;i<used;i++){
                    var e=Events[i];
                    var current=new GateBooking{lot=e.lot,day=e.day,design=e.design,attendance=e.attendance,demand=e.demand,admissions=e.admissions};
                    // Importing tomorrow's match after full-time must preserve the
                    // completed game's sales if the schedule is refreshed again.
                    if(e.fixture!=null&&!e.Today&&prior!=null)
                        foreach(var previous in prior)if(previous.day==e.day&&previous.lot==e.lot&&previous.design==e.design){
                            current=previous;break;
                        }
                    bookings[i]=current;
                }
            }
        }

        void RouteCrowd(VenueEvent e){
            // Both local and regional drivers have actual parking reservations.
            reached.Clear();reached.Add(e.front);reach.Enqueue((e.front,0));
            float cars=e.carGuests+e.drivers;
            while(reach.Count>0){
                var (road,depth)=reach.Dequeue();
                if(!approaches.TryGetValue(road,out var links))approaches.Add(road,links=new List<(VenueEvent,float)>());
                links.Add((e,Min(90,cars*.078f)*(1-depth/13f)));
                if(depth>=12)continue;
                for(int dir=0;dir<4;dir++){
                    int next=road+(dir==0?-1:dir==1?1:dir==2?-size:size);
                    if((uint)next>=Tiles.Length||dir<2&&next/size!=road/size||Tiles[next].kind!=Kind.Road||!reached.Add(next))continue;
                    reach.Enqueue((next,depth+1));
                }
            }
        }

        int EventPressure(int road,float minute){
            int extra=mobility==null?0:mobility.Road(road)+mobility.SensorPressure(road);
            if(approaches.Count==0||!approaches.TryGetValue(road,out var links))return extra;
            float pressure=0;
            foreach(var link in links)pressure+=link.strength*link.show.Wave(minute);
            return extra+RoundToInt(pressure);
        }

        internal void CollectTickets(float through){
            if(through<=State.gateThrough)return;
            int paid=0;
            foreach(var e in Events)paid+=(e.Entered(through)-e.Entered(State.gateThrough))*e.price;
            State.gateThrough=through;
            paid=State.ApplyCash(paid);State.civicReceipts+=paid;State.gateToday+=paid;State.gateReceipts+=paid;
        }
        void EndEventDay(){
            CollectTickets(1440);
            State.gateToday=0;State.gateThrough=0;
            if((State.Day+1)%30==0){State.previousGates=State.gateReceipts;State.gateReceipts=0;}
        }
    }
}
