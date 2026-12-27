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
        internal int boarded;
        internal readonly ulong[] occupied;
        internal float Interval=>period/fleet;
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
