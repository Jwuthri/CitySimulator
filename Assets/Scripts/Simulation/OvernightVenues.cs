using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Unity.Collections;
using Unity.Jobs;

namespace Haven
{
    public sealed partial class CitySim
    {
        VenuePlan activeVenues=new VenuePlan(),nextVenues;
        GCHandle venueHandle;
        internal int OverlappedEvents { get; private set; }

        sealed partial class VenuePlan
        {
            internal int day;
            internal HomeFixture fixture;
            internal float through;
            internal GateBooking[] priorBookings;
            internal int[] metroAccess;
            internal List<int> lots,previous;
        }

        // Keep managed fan lists private to one worker. The main thread
        // can still draw yesterday's crowd. Every native container is part
        // of the job so seat, resident and map dependencies remain checked.
        struct VenueJob : IJob
        {
            public IntPtr destination;
            [ReadOnly] public NativeArray<Tile> map;
            public ReservationJob reservations;

            public void Execute(){
                var next=(VenuePlan)GCHandle.FromIntPtr(destination).Target;
                next.Schedule(map,reservations.sites,next.lots,next.day,reservations.count,next.fixture,next.through,next.priorBookings);
                next.BookFans(reservations,map,next.previous,next.metroAccess);
            }
        }

        // The timetable already has commuter seats claimed. Event tickets
        // must precede the boarding index, including in a newly opened venue.
        internal JobHandle ScheduleVenues(ReservationJob reservations,NativeArray<Tile> tiles,JobHandle commuters){
            if(eventLots.Count==0)return commuters;
            var next=nextVenues??=new VenuePlan();
            next.day=queuedDay.Day;
            next.fixture=State.fixture;
            next.through=queuedDay.Advanced?0:State.gateThrough;
            next.priorBookings=queuedDay.Advanced?null:State.eventBookings;
            next.metroAccess=MetroAccess;
            next.previous=activeVenues.matchIndices;
            next.lots=eventLots;
            venueHandle=GCHandle.Alloc(next);
            try {
                return new VenueJob{destination=GCHandle.ToIntPtr(venueHandle),map=tiles,
                    reservations=reservations}.Schedule(commuters);
            }
            catch {
                venueHandle.Free();
                commuters.Complete();
                throw;
            }
        }

        void PublishVenues(){
            venueHandle.Free();
            (activeVenues,nextVenues)=(nextVenues,activeVenues);
            State.eventBookings=activeVenues.bookings;
            // Parking confirmation computes traffic pressure from admitted
            // drivers. All counts are zero until those stays are resolved.
            approaches.Clear();
            OverlappedEvents++;
        }
    }
}
