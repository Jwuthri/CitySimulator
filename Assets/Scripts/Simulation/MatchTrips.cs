using System.Collections.Generic;
using static UnityEngine.Mathf;

namespace Haven
{
    // A second round trip, independent of the resident's job and commuter ticket.
    internal struct MatchTrip
    {
        internal int lot,booking,board,alight;
        internal ushort arrive,leave;
        internal byte outbound,inbound,line;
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
            if(Age<18||ClinicAddress!=0||RecoveryDay||first<0||last>=1440)return false;
            if(Daytime>=0&&first<EndMinute+ReturnTime+4&&last>StartMinute-Outbound-4)return false;
            var a=Shopping;var b=LeisureTrip;
            return !(a.Valid&&first<a.Return&&last>a.Depart||b.Valid&&first<b.Return&&last>b.Depart);
        }
    }

    internal partial struct ReservationJob
    {
        int Blocks(int a,int b)=>Abs(a%size-b%size)+Abs(a/size-b/size);
        int Nearest(RunInfo line,int lot){
            int best=-1,distance=11;
            for(int i=0;i<line.stops;i++){
                int d=Blocks(lot,calls[line.first+i].stop);
                if(d<distance){distance=d;best=i;}
            }
            return best;
        }

        // Probe both trains before claiming either seat. Commuters have priority.
        internal bool MatchMetro(Citizen c,int member,ref MatchTrip trip){
            for(int n=Passengers.M;n<Passengers.S&&n<services.Length;n++){
                var line=services[n];
                if(line.fleet==0)continue;
                int to=Nearest(line,trip.lot);
                if(to<0)continue;
                int from=Nearest(line,c.Home);
                if(from<0||from==to)continue;
                int a=calls[line.first+from].stop,b=calls[line.first+to].stop;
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
        readonly List<int> matchIndices=new List<int>();
        int MatchDistance(int home,int lot)=>Abs(home%size-lot%size)+Abs(home/size-lot/size);
        void BookFans(ReservationJob job){
            foreach(int i in matchIndices)if(i<living){var c=residents[i];c.match=default;residents[i]=c;}
            matchIndices.Clear();
            foreach(var e in Events){
                e.fans.Clear();e.drivers=e.walkers=e.riders=0;
                if(!e.Football||!e.Today||living==0)continue;
                int start=(int)(Geo.Hash((uint)e.Seed)%(uint)living);
                for(int k=0,chosen=0;k<Min(living,50000)&&chosen<e.attendance;k++){
                    int index=(start+k)%living;
                    var c=residents[index];
                    if(c.match.mode!=0||c.Age<18||sites[c.Home].Group<=0||sites[c.Home].Group!=sites[e.lot].Group)continue;
                    int d=MatchDistance(c.Home,e.lot);
                    uint h=Geo.Hash((uint)(c.Id+e.Seed));
                    // Triangular arrival and departure windows peak around the gate rush.
                    var t=new MatchTrip{lot=e.lot,arrive=(ushort)(e.Gates+2+h%21+(h>>8)%21),
                        leave=(ushort)(e.End+1+(h>>16)%14+(h>>24)%14)};
                    if(!c.FreeForMatch(t.arrive-3,t.leave+3))continue;
                    if(d<7||!job.MatchMetro(c,index-sites[c.Home].Start,ref t)){
                        bool drive=d>7&&d<180&&c.Travel!=TravelMode.Car;
                        if(!drive&&d>36)continue;
                        t.mode=drive?TravelMode.Car:TravelMode.Walk;
                        t.outbound=t.inbound=(byte)(drive?7+d/3:3+d);
                        if(!c.FreeForMatch(t.Depart,t.Return))continue;
                    }
                    c.match=t;residents[index]=c;matchIndices.Add(index);chosen++;
                }
            }
        }

        internal void RequestFanParking(ParkingBook parking){

            foreach(int i in matchIndices){
                var c=residents[i];
                if(c.match.mode==TravelMode.Car)parking.Request(c.ForMatch(),i-sites[c.Home].Start,true);
            }
        }
        internal void ConfirmFans(ParkingBook parking){
            foreach(var e in Events){e.fans.Clear();e.drivers=e.walkers=e.riders=0;}
            foreach(int i in matchIndices){
                var c=residents[i];var t=c.match;
                if(t.mode==0)continue;
                var e=EventAt(t.lot);
                if(t.mode==TravelMode.Car&&parking.Stay(c.Id,false)?.Missed!=false){
                    int d=MatchDistance(c.Home,t.lot);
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
        }
    }
}
