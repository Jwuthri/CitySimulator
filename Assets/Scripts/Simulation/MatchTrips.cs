using Unity.Collections;
using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    // A second round trip, independent of the resident's job and commuter ticket.
    internal struct MatchTrip
    {
        internal int lot,booking,board,alight;
        internal ushort arrive,leave;
        internal byte outbound,inbound,line,design;
        internal string Venue=>Catalog.Choice(Kind.Park,design).ToLowerInvariant();
        internal TravelMode mode;
        internal int Depart=>arrive-outbound;
        internal int Return=>leave+inbound;
        internal bool Active(float m)=>mode!=0&&m>=Depart&&m<Return;
    }

    public partial struct Citizen
    {
        internal MatchTrip match;
        internal Citizen ForTrip(float hour)=>match.Active(hour*60)?ForMatch():this;
        internal Citizen ForMatch(){
            var c=this;
            c.Work=match.lot;c.Employer=Kind.Park;
            c.StartMinute=match.arrive;c.EndMinute=match.leave;
            c.Travel=match.mode;c.Commute=c.OutMinutes=match.outbound;c.HomeMinutes=match.inbound;
            c.Board=match.board;c.Alight=match.alight;c.Line=match.line;c.Booking=match.booking;
            c.Connection=c.Onward=0;c.AtlasRail=false;
            c.match=default;
            return c;
        }
        internal bool FreeForMatch(int first,int last){
            if(Duty.Valid||Age<18||ClinicAddress!=0||RecoveryDay||first<0||last>=1440)return false;
            if(Daytime>=0&&first<EndMinute+ReturnTime+4&&last>StartMinute-Outbound-4)return false;
            var a=Shopping;var b=LeisureTrip;
            return !(a.Valid&&first<a.Return&&last>a.Depart||b.Valid&&first<b.Return&&last>b.Depart);
        }
    }

    internal partial struct ReservationJob
    {
        int Blocks(int a,int b)=>Abs(a%size-b%size)+Abs(a/size-b/size);
        // Probe both trains before claiming either seat. Commuters have priority.
        internal bool MatchMetro(Citizen c,int member,int[] access,ref MatchTrip trip){
            if(access==null)return false;
            for(int n=Passengers.M;n<Passengers.S&&n<services.Length;n++){
                var line=services[n];
                if(line.fleet==0)continue;
                int a=(access[c.Home*(access.Length/(size*size))+n-Passengers.M]&524287)-1;
                int b=(access[trip.lot*(access.Length/(size*size))+n-Passengers.M]&524287)-1;
                if(a<0||b<0||a==b)continue;
                Stops(line,a,b,out int from,out int to);
                if(Blocks(c.Home,a)+Blocks(trip.lot,b)>=Blocks(c.Home,trip.lot))continue;
                float first=Access(c.Home,a),last=Access(trip.lot,b);
                var there=Book(c,member,n,line,from,to,false,first,last,trip.arrive,true);
                if(there.seat<0)continue;
                var back=Book(c,member,n,line,to,from,true,last,first,trip.leave,true);
                if(back.seat<0||trip.arrive-there.start>90||back.finish-trip.leave>90||
                    !c.FreeForMatch((int)there.start,(int)back.finish))continue;
                Claim(there);Claim(back);
                trip.mode=TravelMode.Metro;trip.board=a;trip.alight=b;trip.line=(byte)(n-Passengers.M+1);
                trip.booking=tickets.Length+1;trip.outbound=(byte)(trip.arrive-there.start);trip.inbound=(byte)(back.finish-trip.leave);
                tickets.Add(there);tickets.Add(back);
                return true;
            }
            return false;
        }
    }

    public sealed partial class CitySim
    {
        static int MatchDistance(int home,int lot,int size)=>Abs(home%size-lot%size)+Abs(home/size-lot/size);
        void BookFans(ReservationJob job)=>activeVenues.BookFans(job,map,activeVenues.matchIndices,MetroAccess);

        sealed partial class VenuePlan
        {
            internal readonly List<int> matchIndices=new List<int>();
            // Each resident takes one slot in the same gate curve used by the
            // ledger. Unused slots remain available to visitors, even on reload.
            readonly List<MatchTrip> gateSlots=new List<MatchTrip>();
            void AllocateSlots(VenueEvent e){
                gateSlots.Clear();
                int arrive=e.Gates,leave=e.End;
                for(int i=0;i<e.demand;i++){
                    while(arrive<e.start&&e.Forecast(arrive-e.Gates,45)<=i)arrive++;
                    while(leave<e.End+30&&e.Forecast(leave-e.End,30)<=i)leave++;
                    int j=(int)(Geo.Hash((uint)(e.Seed+i))%(uint)(i+1));
                    gateSlots.Add(new MatchTrip{lot=e.lot,design=(byte)e.design,arrive=(ushort)arrive,leave=(ushort)leave});
                    var swap=gateSlots[j];gateSlots[j]=gateSlots[i];gateSlots[i]=swap;
                }
            }
            internal void BookFans(ReservationJob job,NativeArray<Tile> map,List<int> previous,int[] metroAccess){
                int size=job.size,living=job.count;
                var residents=job.people;
                var sites=job.sites;
                foreach(int i in previous)if(i<living){var c=residents[i];c.match=default;residents[i]=c;}
                matchIndices.Clear();guests.Clear();guestIds.Clear();visitingDrivers.Clear();
                foreach(var e in Events){
                    e.fans.Clear();e.drivers=e.walkers=e.riders=0;
                    if(!e.Today)continue;
                    AllocateSlots(e);
                    int chosen=0,start=(int)(Geo.Hash((uint)e.Seed)%(uint)Max(1,living));
                    for(int k=0;k<Min(living,50000)&&chosen<e.demand*3/4;k++){
                        int index=(start+k)%living;
                        var c=residents[index];
                        if(c.match.mode!=0||c.Age<18||sites[c.Home].Group<=0)continue;
                        int d=MatchDistance(c.Home,e.lot,size);
                        var t=gateSlots[chosen];
                        if(!c.FreeForMatch(t.arrive-3,t.leave+3))continue;
                        if(d<7||!job.MatchMetro(c,index-sites[c.Home].Start,metroAccess,ref t)){
                            if(sites[c.Home].Group!=sites[e.lot].Group)continue;
                            bool drive=d>7&&d<180&&c.Travel!=TravelMode.Car;
                            if(!drive&&d>36)continue;
                            t.mode=drive?TravelMode.Car:TravelMode.Walk;
                            t.outbound=t.inbound=(byte)(drive?7+d/3:3+d);
                            if(!c.FreeForMatch(t.Depart,t.Return))continue;
                        }
                        c.match=t;residents[index]=c;matchIndices.Add(index);chosen++;
                    }
                    InviteGuests(e,chosen,job,map);
                }
            }
        }

        internal void RequestFanParking(ParkingBook parking){
            foreach(var guest in activeVenues.visitingDrivers)parking.Request(guest.ForMatch(),guest.Id,true);
            foreach(int i in activeVenues.matchIndices){
                var c=residents[i];
                if(c.match.mode==TravelMode.Car)parking.Request(c.ForMatch(),i-sites[c.Home].Start,true);
            }
        }
        internal void ConfirmFans(ParkingBook parking){
            foreach(var e in Events){e.fans.Clear();e.drivers=e.walkers=e.riders=0;}
            foreach(int i in activeVenues.matchIndices){
                var c=residents[i];var t=c.match;
                if(t.mode==0)continue;
                var e=EventAt(t.lot);
                if(t.mode==TravelMode.Car&&parking.Stay(c.Id,false)?.Missed!=false){
                    int d=MatchDistance(c.Home,t.lot,size);
                    t.mode=TravelMode.Walk;t.outbound=t.inbound=(byte)(3+d);
                    if(d>36||!c.FreeForMatch(t.Depart,t.Return))t=default;
                    c.match=t;residents[i]=c;
                    if(t.mode==0)continue;
                }
                e.fans.Add(i);
                if(t.mode==TravelMode.Car)e.drivers++;
                else if(t.mode==TravelMode.Metro)e.riders++;
                else e.walkers++;
            }
            if(ConfirmGuests(parking)){
                approaches.Clear();
                foreach(var e in Events)if(e.Today)RouteCrowd(e);
            }
        }
    }
}
