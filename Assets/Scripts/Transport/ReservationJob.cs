using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Daily life has finished writing residents. Publish bookings into the
        // same native array the route index and the inspector use for this day.
        internal void ReservePassengers(ReservationJob job)
        {
            job.people=residents;
            job.sites=sites;
            job.count=living;
            job.Run();
        }
    }

    internal struct TimetableEntry
    {
        internal int stop;
        internal float arrival,dwell;
    }

    internal struct RunInfo
    {
        internal int fleet,seats,stops,visits,first,words,offset;
        internal float period,interval;
        internal bool loop;
    }

    // A single ordered Burst pass makes every seat assignment deterministic
    // across reloads. All scratch arrays are reused between simulation days.
    [BurstCompile(CompileSynchronously=true)]
    internal struct ReservationJob : IJob
    {
        public int count;
        public bool regional;
        public NativeArray<Citizen> people;
        [ReadOnly] public NativeArray<Site> sites;
        [ReadOnly] public NativeArray<RunInfo> services;
        [ReadOnly] public NativeArray<TimetableEntry> calls;
        public NativeArray<ulong> occupied;
        public NativeList<Ticket> tickets;

        // One bit per seat and route segment. Crossing the end of a loop
        // continues on the next circuit of the same bus, a fleet of runs away.
        int Reserve(RunInfo line,int run,int from,int to)
        {
            int start=(run+line.fleet)*line.visits;
            int wrap=(line.fleet-1)*line.visits;
            for(int w=0;w<line.words;w++){
                ulong mask=0;
                for(int s=from;s<to;s++)mask|=occupied[line.offset+(start+s+(s>=line.visits?wrap:0))*line.words+w];
                if(mask==ulong.MaxValue)continue;
                ulong free=~mask;
                int seat=w*64+math.tzcnt(free);
                if(seat>=line.seats)return -1;
                ulong bit=free&unchecked(0UL-free);
                for(int s=from;s<to;s++)
                    occupied[line.offset+(start+s+(s>=line.visits?wrap:0))*line.words+w]|=bit;
                return seat;
            }
            return -1;
        }

        float Access(int lot,int stop)
        {
            int blocks=math.abs(lot%Grid.N-stop%Grid.N)+math.abs(lot/Grid.N-stop/Grid.N);
            return .52f+blocks*(regional?.245f:.56f);
        }

        Ticket Book(Citizen c,int member,int network,RunInfo line,int from,int to,bool back,float first,float last)
        {
            var t=new Ticket{id=c.Id,member=member,home=c.Home,seat=-1,network=network,from=from,to=to};
            if(from<0||to<0||from==to)return t;
            if(from>to){
                if(line.loop)to+=line.visits;
                else {from=line.visits-from;to=line.visits-to;}
            }
            var a=calls[line.first+from];
            var b=calls[line.first+to%line.visits];
            float bTime=b.arrival+(to>=line.visits?line.period:0);
            float ready=first+.25f;
            // Outbound journeys work back from shift start, return journeys
            // use the first available seat after work or school.
            int run=back?(int)math.ceil((c.EndMinute+ready-a.arrival)/line.interval):
                (int)math.floor((c.StartMinute-last-b.dwell*.45f-bTime)/line.interval);
            for(;run>=-line.fleet&&run*line.interval<1440;run+=back?1:-1){
                float start=run*line.interval;
                float door=start+a.arrival,arrival=start+bTime;
                if(door-ready<0||arrival+b.dwell+last>1440)break;
                int seat=Reserve(line,run,from,to);
                if(seat<0)continue;
                float spread=(seat%5)*.018f;
                t.seat=seat;t.vehicle=(line.fleet-run%line.fleet)%line.fleet;
                t.doors=door;t.arrive=arrival;
                t.enter=door+a.dwell*(.46f+spread);
                t.aboard=door+a.dwell*(.82f+spread);
                t.exit=arrival+b.dwell*(.07f+spread);
                t.clear=arrival+b.dwell*(.37f+spread);
                t.start=back?c.EndMinute:math.max(0,math.floor(door-first-.28f-(c.Id%9)*.12f));
                t.queue=t.start+first;
                t.finish=back?math.ceil(t.clear+last):c.StartMinute;
                break;
            }
            return t;
        }

        public void Execute()
        {
            for(int index=0;index<count;index++){
                var c=people[index];
                int network=Passengers.Service(c);
                if(c.Travel<TravelMode.Bus||(uint)network>=services.Length){
                    if(c.Booking!=0){c.Booking=c.OutMinutes=c.HomeMinutes=0;people[index]=c;}
                    continue;
                }
                var line=services[network];
                int from=-1,to=-1;
                for(int j=0;j<line.stops;j++){
                    int stop=calls[line.first+j].stop;
                    if(c.Board==stop)from=j;
                    if(c.Alight==stop)to=j;
                }
                int member=index-sites[c.Home].Start;
                int dest=c.Work>=0?c.Work:c.School>=0?c.School:c.Park;
                float first=Access(c.Home,c.Board),last=Access(dest,c.Alight);
                var outward=Book(c,member,network,line,from,to,false,first,last);
                var home=Book(c,member,network,line,to,from,true,last,first);
                c.Booking=tickets.Length+1;
                c.OutMinutes=outward.seat>=0?c.StartMinute-(int)outward.start:0;
                c.HomeMinutes=home.seat>=0?(int)home.finish-c.EndMinute:0;
                tickets.Add(outward);tickets.Add(home);
                people[index]=c;
            }
        }
    }
}
