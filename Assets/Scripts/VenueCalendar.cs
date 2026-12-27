using System;
using System.Collections;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class Mayor
    {
        // Real multi-lot venues and parking across the street. Leave roads,
        // utilities and transit stops intact in both copies of the test city.
        Snapshot VenueCity(){
            var data=Eastbank();
            var map=data.tiles;
            bool Available(Footprint box){
                for(int i=0;i<box.Area;i++){
                    var t=map[box.Cell(i)];
                    if(t.land!=Land.Plain||t.lotParent!=0||t.Area!=1||t.metroStop||
                       t.kind==Kind.Road||t.kind>Kind.Park||Catalog.Venue(t))return false;
                }
                return true;
            }
            for(int d=4;d<=Catalog.LastParkDesign;d++){
                var size=Footprint.DefaultSize(Kind.Park,d);
                bool placed=false;
                for(int z=55;z<=130&&!placed;z+=5)
                for(int x=69;x<=155&&!placed;x++){
                    var box=new Footprint(x,z+1,size.x,size.y);
                    var lot=new Footprint(x,z-2,size.x,2);
                    if(map[Index(x+(size.x-1)/2,z)].kind!=Kind.Road||!Available(box)||!Available(lot))continue;
                    box.Place(map,box.Address,new Tile{kind=Kind.Park,design=d,level=1,build=d==8?2:0});
                    lot.Place(map,lot.Address,new Tile{kind=Kind.Parking,design=2,level=1,decks=3});
                    placed=true;
                }
                if(!placed)throw new InvalidOperationException($"Venue calendar missing site for design {d}");
            }
            data.state.MonthStartPopulation=0;
            foreach(var t in map)if(t.kind==Kind.Homes)data.state.MonthStartPopulation+=t.people;
            return data;
        }

        ulong VenueDigest(){
            ulong hash=CalendarDigest();
            void Add(int part){hash=unchecked((hash^(uint)part)*1099511628211UL);}
            Add(wallet.gateReceipts);Add(wallet.gateToday);Add(sim.Events.Count);Add(sim.guests.Count);
            if(wallet.eventBookings?.Length!=sim.Events.Count)
                throw new InvalidOperationException("Venue calendar missing gate records");
            for(int i=0;i<sim.Events.Count;i++){
                var e=sim.Events[i];
                var b=wallet.eventBookings[i];
                if(!e.Connected||e.day!=wallet.Day||b.lot!=e.lot||b.day!=e.day||b.attendance!=e.attendance||
                   b.demand!=e.demand||e.attendance!=e.supporters.Count||e.attendance!=e.fans.Count+e.Visitors||
                   e.Today&&(b.admissions?.Length!=77||b.admissions[45]!=e.attendance||b.admissions[76]!=e.attendance))
                    throw new InvalidOperationException($"Venue calendar invalid admissions at {e.lot} on day {wallet.Day}");
                Add(e.lot);Add(e.design);Add(e.start);Add(e.demand);Add(e.attendance);
                Add(e.drivers);Add(e.walkers);Add(e.riders);Add(e.carGuests);Add(e.trainGuests);
                if(b.admissions!=null)foreach(int count in b.admissions)Add(count);
                foreach(var fan in e.supporters){
                    Add(fan.id);Add(fan.arrive);Add(fan.leave);
                    if(!sim.Traveler(fan.id,out var person)||person.match.lot!=e.lot)
                        throw new InvalidOperationException($"Venue calendar missing trip for {fan.id}");
                    var trip=person.match;
                    Add(person.Home);Add((int)trip.mode);Add(trip.booking);Add(trip.Depart);Add(trip.Return);
                }
            }
            return hash;
        }

        IEnumerator VenueCalendar(){
            const int days=6; // full cycle of daily, two-day and three-day shows
            var expected=new ulong[days];
            int start=streamedDays,replays=replayedFrames;
            long legs=0,admissions=0,visitors=0;
            for(int pass=0;pass<2;pass++){
                Begin(false,VenueCity());
                passengers.SerialReservations=pass==0;
                rate=0;fastDays=true;
                yield return null;
                for(int day=1;day<=days;day++){
                    localTime=23;rate=3;
                    TickClock(1f/64,pass==1);
                    rate=0;
                    yield return null;
                    while(midnightPending)yield return null;
                    if(wallet.Day!=day||cityHours!=2||midnightRequested)
                        throw new InvalidOperationException($"Venue calendar boundary on day {day} pass {pass}");
                    traffic.EnsureDay(FastRouteRevision);
                    ulong digest=VenueDigest();
                    if(pass==0){expected[day-1]=digest;continue;}
                    if(expected[day-1]!=digest)throw new InvalidOperationException($"Venue calendar mismatch on day {day}");
                    legs+=passengers.Count;
                    foreach(var e in sim.Events){admissions+=e.attendance;visitors+=e.Visitors;}
                }
                if(sim.Events.Count!=Catalog.LastParkDesign-3||wallet.gateReceipts<=0||!CheckRideSeats())
                    throw new InvalidOperationException($"Venue calendar incomplete pass {pass}");
            }
            if(streamedDays-start!=days||passengers.OverlappedPlans!=days||sim.OverlappedEvents!=days)
                throw new InvalidOperationException($"Venue calendar overlapped {sim.OverlappedEvents}/{days} venue plans");
            Debug.Log($"Venue calendar matched {days} nights, {legs} passenger legs, {admissions} admissions, {visitors} visitors, {replayedFrames-replays} replay frames");
            Debug.Log("Venue calendar finished");
            Application.Quit();
        }
    }
}
