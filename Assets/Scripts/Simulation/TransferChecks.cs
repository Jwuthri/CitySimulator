#if UNITY_EDITOR
using System;
using Unity.Collections;

namespace Haven
{
    internal sealed partial class Passengers
    {
        internal static void CheckBoardingBoundary()
        {
            using var tickets=new NativeList<Ticket>(Allocator.Temp);
            using var lines=new NativeArray<RunInfo>(Services,Allocator.Temp);
            using var calls=new NativeArray<TimetableEntry>(2,Allocator.Temp);
            using var prior=new NativeArray<int>(Services*Stride+1+Services,Allocator.Temp);
            using var offsets=new NativeArray<int>(Stride,Allocator.Temp);
            using var activity=new NativeList<int>(Allocator.Temp);
            using var windows=new NativeList<ushort>(Allocator.Temp);
            var lineData=lines;
            lineData[M]=new RunInfo{fleet=1,seats=54,stops=2,visits=2,loop=true};
            var callData=calls;
            callData[0]=callData[1]=new TimetableEntry{dwell=1};
            // Door row four boards 0.91 minutes after opening, just past
            // the end of the first interval despite the original booking.
            tickets.Add(new Ticket{network=M,seat=8,from=0,to=1,queue=Minutes-2,
                doors=Minutes-.8f,aboard=Minutes-.1f,arrive=Minutes+4});
            new IndexJob{tickets=tickets,lines=lines,calls=calls,prior=prior,
                offsets=offsets,activity=activity,windows=windows}.Execute();
            if(Bucket(tickets[0].aboard)!=1||prior[M*Stride+1]!=0||prior[M*Stride+2]!=1)
                throw new InvalidOperationException("Metro boarding total counted the wrong time interval.");
        }
    }

    // Compile with the simulation for access to its actual Burst reservation
    // job and seat masks. The editor's simulation suite invokes this fixture.
    public static class TransferChecks
    {
        static void Check(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("Transfer check failed. "+message);
        }

        public static void Run()
        {
            Passengers.CheckBoardingBoundary();
            var scaled=new RunInfo{fleet=3,seats=162,riderWeight=5};
            int total=0;
            for(int i=0;i<5;i++){
                int places=scaled.Slots(i+scaled.First);
                Check(places==32 || places==33,"nonuniform representative capacity");
                total+=places;
            }
            Check(total==162,"rounding changed the five-departure service");
            scaled.riderWeight=1;
            Check(scaled.Slots(-1)==162,"unscaled capacity");

            const int n=120, a=12*n+5, b=a+34, c=b+34, d=c+34;
            var tiles=new Tile[n*n];
            for(int i=a;i<=d;i++)tiles[i].kind=Kind.Road;
            tiles[a-n]=new Tile{kind=Kind.Homes,level=4,people=96};
            tiles[d-n]=new Tile{kind=Kind.Shops,level=5};
            tiles[a+n].kind=Kind.Power;
            tiles[d+n].kind=Kind.Water;
            tiles[a].busMask=tiles[b].busMask=1;
            using var sim=new CitySim(tiles,n);
            // Travel across the loop boundary, then take the reverse express
            // and finish on a local metro. Both changes include short walks.
            sim.StopOrder[a]=1;
            using var metro=new MetroNetwork(sim,null,false,new[]{new MetroLine{stops=new[]{c+1,d}}});
            sim.SetRailServices(null,new[]{new[]{c,b+1}},95,new[]{0,0,0,0,6});
            sim.Refresh();
            var stats=sim.Stats;
            int riders=stats.MultiTransferRiders;
            Check(riders>0&&stats.TransferRiders==riders&&stats.TransitRiders==riders,"expected three services");
            Check(stats.BusRiders==riders&&stats.TrainRiders==riders&&stats.LocalMetroRiders==riders&&
                  sim.TrainTrips[0][1]==riders&&sim.TrainTrips[0][2]==riders,"lost a boarding");
            Check(stats.BusRevenue==0&&stats.MetroRevenue==0&&stats.RailRevenue==4*riders&&
                  sim.FareRiders(Passengers.R)==riders,"wrong through fare");
            for(int i=0;i<stats.Population;i++){
                if(!sim.TryScheduled(i,out var p,out _)||!p.Transfer)continue;
                Check(p.LegCount==3&&p.ServiceAt(0)==0&&p.ServiceAt(1)==Passengers.R&&p.ServiceAt(2)==Passengers.M&&
                      p.BoardAt(0)==a&&p.AlightAt(0)==b&&p.BoardAt(1)==b+1&&p.AlightAt(1)==c&&
                      p.BoardAt(2)==c+1&&p.AlightAt(2)==d&&p.FareMode==TravelMode.Train&&
                      p.ServiceAt(3)==-1&&p.AlightAt(-1)==-1,"service or station order");
            }
            Reservations(sim,riders,new[]{b,a,c,b+1,c+1,d});
            sim.State.TransitPass=true;
            sim.Refresh();
            Check(sim.Stats.MultiTransferRiders>0&&sim.Stats.RailRevenue+sim.Stats.BusRevenue+
                  sim.Stats.MetroRevenue==0,"a free pass was charged");
            sim.SetRailServices(null,null,0,null);
            sim.Refresh();
            Check(sim.Stats.TransferRiders==0&&sim.Stats.MultiTransferRiders==0,"closed line retained");
        }

        static void Reservations(CitySim sim,int riders,int[] stops)
        {
            const int stride=512;
            int[] lines={0,Passengers.R,Passengers.M};
            var services=new NativeArray<RunInfo>(Passengers.Services,Allocator.TempJob);
            var calls=new NativeArray<TimetableEntry>(6,Allocator.TempJob);
            var seats=new NativeArray<ulong>(3*stride,Allocator.TempJob);
            var tickets=new NativeList<Ticket>(6*riders,Allocator.TempJob);
            try{
                for(int i=0;i<3;i++){
                    services[lines[i]]=new RunInfo{fleet=1,seats=128,stops=2,visits=2,first=2*i,
                        words=2,offset=i*stride,period=20,interval=20,loop=i==0};
                    for(int k=0;k<2;k++)calls[2*i+k]=new TimetableEntry{stop=stops[2*i+k],arrival=10*k,dwell=.5f};
                }
                var job=new ReservationJob{services=services,calls=calls,occupied=seats,tickets=tickets};
                // The bus is the final offer checked in either direction.
                // Saturate every departure and prove that neither train is held.
                for(int i=0;i<stride;i++)seats[i]=ulong.MaxValue;
                sim.ReservePassengers(job);
                Check(tickets.Length==6*riders,"expected three tickets in both directions");
                for(int i=0;i<tickets.Length;i++)Check(tickets[i].seat<0,"partial booking");
                for(int i=stride;i<seats.Length;i++)Check(seats[i]==0,"leaked seat after failed connection");

                tickets.Clear();
                for(int i=0;i<stride;i++)seats[i]=0;
                sim.ReservePassengers(job);
                Check(tickets.Length==6*riders,"missing return tickets");
                for(int i=0;i<tickets.Length;i++){
                    var t=tickets[i];
                    int leg=i%3;
                    bool back=i%6>=3;
                    var reverse=tickets[i-i%6+5-i%6];
                    Check(t.seat>=0&&t.leg==leg&&t.back==back&&t.second==(leg>0)&&t.more==(leg<2)&&
                          t.network==lines[back?2-leg:leg]&&t.id==reverse.id&&t.from==reverse.to&&t.to==reverse.from,
                          "incorrect direction, identity or service");
                    if(leg==0)continue;
                    var prev=tickets[i-1];
                    Check(prev.id==t.id&&prev.clear==prev.finish&&prev.finish==t.start&&t.start<t.queue&&
                          t.queue<t.doors&&t.Phase((t.start+t.queue)/2)==RidePhase.Transfer,"missed interchange");
                }
            }finally{
                tickets.Dispose();seats.Dispose();calls.Dispose();services.Dispose();
            }
        }
    }
}
#endif
