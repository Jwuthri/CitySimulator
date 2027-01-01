using UnityEngine;
namespace Haven
{
    // Times are minutes since midnight. A run begins when a vehicle reaches
    // stop 0. A shuttle visits 0,1,...,N-1,N-2,...,1 before starting again.
    internal sealed class ServicePattern
    {
        internal readonly int[] stops,load,waiting,entered,exited;
        internal readonly int fleet,seats;
        internal readonly bool loop;
        internal readonly float period;
        internal readonly float[] arrival,dwell;
        // Optional absolute bus times in run-major order. A run can start
        // before midnight and still serve later stops during the current day.
        internal float[] runArrivals,extraDwell;
        internal int[] standing,platform;
        internal int leftBehind,reboarded,switched,byTransit,byRoad,onFoot;
        internal float delay;
        internal int Capacity=>standing==null?seats:seats+seats/54*Passengers.Aisle;
        internal int firstRun,runCount;
        internal int boarded;
        internal readonly ulong[] occupied;
        internal float Interval=>period/fleet;
        internal int ScheduledRuns=>runArrivals!=null && arrival.Length!=0
            ?Mathf.Clamp(runCount,0,runArrivals.Length/arrival.Length):0;
        internal float Dwell(int run,int visit)=>dwell[visit]+(extraDwell==null?0:
            extraDwell[Mathf.Clamp(run-firstRun,0,runCount-1)*arrival.Length+visit]);
        internal int VehicleRun(int vehicle,float minute){
            int run=RunAt(0,minute);
            return run-(run+vehicle+fleet)%fleet;
        }
        internal int Visit(int run,float minute){
            int j=0;
            while(j+1<arrival.Length&&Arrival(run,j+1)<=minute)j++;
            return j;
        }

        internal float Arrival(int run,int stop)
        {
            int n=ScheduledRuns;
            if(n==0)return run*Interval+arrival[stop];
            int row=Mathf.Clamp(run-firstRun,0,n-1);
            return runArrivals[row*arrival.Length+stop];
        }

        internal int RunAt(int stop,float minute)
        {
            int n=ScheduledRuns;
            if(n==0){
                float spacing=Interval;
                int run=Mathf.FloorToInt((minute-arrival[stop])/spacing);
                // Roundoff in the quotient can put an exact call on the
                // adjacent run. Compare against the same clock as Arrival.
                if(run*spacing+arrival[stop]>minute)return run-1;
                return (run+1)*spacing+arrival[stop]<=minute?run+1:run;
            }
            int lo=0,hi=n;
            while(lo<hi){
                int mid=(lo+hi)>>1;
                if(runArrivals[mid*arrival.Length+stop]<=minute)lo=mid+1;
                else hi=mid;
            }
            return firstRun+Mathf.Max(0,lo-1);
        }

        internal ServicePattern(int[] stops,int fleet,int seats,bool loop,float period)
        {
            this.stops=stops;this.fleet=fleet;this.seats=seats;this.loop=loop;this.period=period;
            occupied=new ulong[fleet];
            load=new int[fleet];entered=new int[fleet];exited=new int[fleet];
            waiting=new int[stops.Length];
            arrival=new float[loop?stops.Length:2*(stops.Length-1)];
            dwell=new float[arrival.Length];
        }
    }

    internal readonly struct RidePose
    {
        internal readonly Vector3 center,forward,door,platform;
        internal RidePose(Vector3 center,Vector3 forward,Vector3 door,Vector3 platform)
        {
            this.center=center;this.forward=forward;this.door=door;this.platform=platform;
        }
    }
}
