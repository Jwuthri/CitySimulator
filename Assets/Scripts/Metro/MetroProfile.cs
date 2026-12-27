using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Distance along the horizontal alignment remains the timetable coordinate.
    // Each bit belongs to a stop, including the two flat terminal aprons.
    internal sealed class MetroProfile
    {
        internal const float Tunnel=-8f, Deck=RailNetwork.DeckHeight+.2f;
        internal const float Portal=7f;
        // The rider's reference point is the floor, 80 cm above the rails.
        internal static bool Underground(int network,float floor)
            =>network>=Passengers.M && network<Passengers.R && floor<Portal+.8f;
        internal readonly int Mask;
        readonly float[] stops;
        // Filled by the same bake that places the platform lifts and piers.
        internal readonly HashSet<int> overhead=new HashSet<int>();
        internal readonly List<(Vector3 position,Vector3 forward,bool lift)> supports=new List<(Vector3,Vector3,bool)>();

        internal void IndexSupports(WalkField field)
        {
            foreach(var item in supports){
                if(item.lift)field.Obstacle(item.position,item.forward,0,0,1.04f,1.33f);
                else field.Portal(item.position,item.forward);
            }
        }

        internal MetroProfile(int elevated,float[] platforms)
        {
            stops=platforms;
            Mask=elevated & ((1<<stops.Length)-1);
        }
        internal bool Elevated(int station)=>(Mask & (1<<station))!=0;
        internal float Platform(int station)=>Elevated(station)?Deck:Tunnel;

        internal float Height(float metres)
        {
            if(Mask==0)return Tunnel;
            int end=1;
            while(end<stops.Length && metres>stops[end])end++;
            if(end==stops.Length)return Platform(end-1);
            float a=Platform(end-1),b=Platform(end);
            if(a==b)return a;
            // Keep the platform level and put the extra length of long
            // approaches underground, clear of intervening buildings.
            float span=stops[end]-stops[end-1];
            float half=Min(18f,span*.28f);
            float run=Min(235f,span-2*half);
            float start=a>b?stops[end-1]+half:stops[end]-half-run;
            return SmoothStep(a,b,(metres-start)/Max(.01f,run));
        }

        internal static int Remove(int mask,int index)
        {
            int before=(1<<index)-1;
            return (mask&before)|((mask>>1)&~before);
        }
        internal static int Append(int mask,int count)
            =>count>0 && (mask&(1<<(count-1)))!=0 ? mask|(1<<count) : mask;
    }
}
