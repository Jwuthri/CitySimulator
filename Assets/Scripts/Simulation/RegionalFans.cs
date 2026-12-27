using Unity.Collections;
using System.Collections.Generic;
using Unity.Mathematics;
using static UnityEngine.Mathf;

namespace Haven
{
    internal partial struct ReservationJob
    {
        // Only the R services accept intercity arrivals. Enter at a terminus
        // and walk from the closest stop to the ground, then reverse the trip.
        internal bool RegionalSeats(ref Citizen guest){
            var t=guest.match;
            for(int n=Passengers.R;n<Passengers.Services&&n<services.Length;n++){
                var line=services[n];
                if(line.fleet==0||line.stops<2)continue;
                int near=-1,best=11;
                for(int i=0;i<line.stops;i++){
                    int distance=Blocks(calls[line.first+i].stop,t.lot);
                    if(distance<best){near=i;best=distance;}
                }
                if(near<0)continue;
                int far=near*2<line.stops-1?line.stops-1:0;
                int a=calls[line.first+far].stop,b=calls[line.first+near].stop;
                if(a==b||Blocks(a,t.lot)<=best)continue;
                float last=Access(t.lot,b);
                guest.Home=a;
                var first=Book(guest,guest.Id,n,line,far,near,false,1,last,t.arrive,true);
                if(first.seat<0||first.start<t.arrive-90)continue;
                var back=Book(guest,guest.Id,n,line,near,far,true,last,1,t.leave,true);
                if(back.seat<0||back.finish>=1440||back.finish>t.leave+90)continue;
                Claim(first);Claim(back);
                t.mode=TravelMode.Train;t.board=a;t.alight=b;t.line=(byte)(n-Passengers.R+1);
                t.booking=tickets.Length+1;t.outbound=(byte)(t.arrive-first.start);t.inbound=(byte)(back.finish-t.leave);
                tickets.Add(first);tickets.Add(back);
                guest.match=t;
                return true;
            }
            return false;
        }
    }

    public sealed partial class CitySim
    {
        // Guests use a separate namespace and never enter the resident census,
        // household slots, employment records or social index.
        internal const int GuestBase=1000000000;
        internal Dictionary<int,Citizen> guests=>activeVenues.guests;
        internal bool Traveler(int id,out Citizen c)=>id>=GuestBase?guests.TryGetValue(id,out c):TryCitizen(id,out c);
        internal bool TravelerAt(int address,int slot,out Citizen c)=>slot>=GuestBase?
            guests.TryGetValue(slot,out c)&&c.Home==address:TryResident(address,slot,out c);
        internal bool TravelPlan(int index,out Citizen c,out int slot){
            if(index<GuestBase)return TryScheduled(index,out c,out slot);
            slot=index;return guests.TryGetValue(index,out c);
        }

        sealed partial class VenuePlan
        {
            readonly Queue<(int road,int depth)> reach=new Queue<(int,int)>();
            readonly HashSet<int> reached=new HashSet<int>();
            internal readonly Dictionary<int,Citizen> guests=new Dictionary<int,Citizen>();
            internal readonly List<Citizen> visitingDrivers=new List<Citizen>();

            // Each direction's outermost reachable road acts as a regional gateway.
            // Use network distance for the drive so bridges and detours count.
            readonly int[] portals=new int[4],depths=new int[4];
            void FindPortals(int root,int size,NativeArray<Tile> tiles){
                for(int k=0;k<4;k++){portals[k]=root;depths[k]=0;}
                reached.Clear();reached.Add(root);reach.Enqueue((root,0));
                while(reach.Count>0){
                    var (road,depth)=reach.Dequeue();
                    for(int k=0;k<4;k++){
                        int sign=(k&1)==0?-1:1;
                        int delta=k<2?road%size-portals[k]%size:road/size-portals[k]/size;
                        if(delta*sign>0){portals[k]=road;depths[k]=depth;}
                        int next=road+sign*(k<2?1:size);
                        if((uint)next>=tiles.Length||k<2&&next/size!=road/size||tiles[next].kind!=Kind.Road||!reached.Add(next))continue;
                        reach.Enqueue((next,depth+1));
                    }
                }
            }
            void InviteGuests(VenueEvent e,int first,ReservationJob job,NativeArray<Tile> map){
                FindPortals(e.front,job.size,map);
                for(int i=first;i<gateSlots.Count;i++){
                    uint seed=Geo.Hash(unchecked((uint)(e.Seed*4099+i)));
                    int id=GuestBase+(int)(seed%1000000000);
                    while(!guestIds.Add(id))id++;
                    var guest=new Citizen{Id=id,Age=18+(int)(seed%63),Work=-1,School=-1,Park=-1,match=gateSlots[i]};
                    if(seed%3!=0&&job.RegionalSeats(ref guest)){
                        guests.Add(id,guest);
                        continue;
                    }
                    int side=(int)((seed>>10)%4);
                    for(int j=0;j<4&&depths[side]<4;j++)side=(side+1)%4;
                    if(depths[side]<4)continue;
                    guest.Home=portals[side];
                    guest.match.mode=TravelMode.Car;
                    guest.match.outbound=guest.match.inbound=(byte)Min(90,9+depths[side]/3);
                    if(guest.match.Return<1440)visitingDrivers.Add(guest);
                }
            }
            readonly HashSet<int> guestIds=new HashSet<int>();
        }

        bool ConfirmGuests(ParkingBook parking){
            foreach(var c in activeVenues.visitingDrivers)
                if(parking.Stay(c.Id,false)?.Missed==false)guests[c.Id]=c;
            bool changed=false;
            GateBooking[] bookings=null;
            for(int i=0;i<Events.Count;i++){
                var e=Events[i];
                if(!e.Today)continue;
                changed=true;
                e.visitors.Clear();e.supporters.Clear();e.trainGuests=e.carGuests=0;
                var counts=new int[77];
                void Admit(Citizen c){
                    var t=c.match;
                    e.supporters.Add((c.Id,t.arrive,t.leave));
                    counts[t.arrive-e.Gates]++;
                    counts[46+t.leave-e.End]++;
                }
                foreach(int index in e.fans)Admit(residents[index]);
                foreach(var c in guests.Values){
                    if(c.match.lot!=e.lot)continue;
                    e.visitors.Add(c.Id);
                    if(c.match.mode==TravelMode.Train)e.trainGuests++;else e.carGuests++;
                    Admit(c);
                }
                // Save immutable time buckets alongside the demand. Replanning
                // a line after gates open cannot resell or refund existing tickets.
                if(e.admissions!=null&&State.gateThrough>=e.Gates)continue;
                for(int k=1;k<counts.Length;k++)if(k!=46)counts[k]+=counts[k-1];
                e.admissions=counts;e.attendance=counts[45];
                bookings??=(GateBooking[])State.eventBookings.Clone();
                bookings[i].attendance=e.attendance;bookings[i].admissions=counts;
            }
            if(bookings!=null)State.eventBookings=bookings;
            return changed;
        }

        internal void AddGuestCandidates(Unity.Collections.NativeList<int2> list,float hour,UnityEngine.Vector3 focus,Passengers passengers){
            foreach(var guest in guests.Values){
                if(!guest.Trip(hour,out var a,out var b,out float t))continue;
                var c=guest.ForMatch();
                bool car=c.Travel==TravelMode.Car;
                if(!car&&passengers.FindAt(c,b==c.Home,hour*60,out var ride)){
                    var phase=ride.Phase(hour*60);
                    if(phase==RidePhase.Riding)continue;
                    if(phase<=RidePhase.Boarding)b=passengers.lines[ride.network].stops[ride.from];
                    else a=passengers.lines[ride.network].stops[ride.to];
                }
                int band=StreetCandidatesJob.Band(Lerp(a%size,b%size,t)*Grid.Size-focus.x,Lerp(a/size,b/size,t)*Grid.Size-focus.z);
                list.Add(new int2(c.Id,car?~band:band));
            }
        }
    }
}
