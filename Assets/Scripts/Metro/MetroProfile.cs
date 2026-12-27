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
        readonly float[] stops,approach;
        internal const string Obstructed="Buildings in the way. Move the stop or use a tunnel.";
        // Reserve the entire width, including platforms and covered approaches.
        internal readonly HashSet<int> overhead=new HashSet<int>();
        internal readonly List<(Vector3 position,Vector3 forward,bool lift)> supports=new List<(Vector3,Vector3,bool)>();

        internal void IndexSupports(WalkField field)
        {
            foreach(var item in supports){
                if(item.lift)field.Obstacle(item.position,item.forward,0,0,1.04f,1.33f);
                else field.Portal(item.position,item.forward);
            }
        }

        internal MetroProfile(CitySim sim,int elevated,float[] platforms,IList<Vector3> points,
            IList<float> distance,MetroTrack local=null)
        {
            stops=platforms;
            Mask=elevated & ((1<<stops.Length)-1);
            if(Mask==0)return;
            approach=new float[stops.Length];
            for(int j=1;j<stops.Length;j++){
                float span=stops[j]-stops[j-1];
                approach[j]=Min(235f,span-2*Min(18f,span*.28f));
            }
            // Older saves may request a viaduct through a building. Lower only
            // the affected stop, then recheck the newly formed approaches.
            while(Mask!=0){
                int blocked=Conflict(sim.Geometry,points,distance,local,out int leg);
                if(blocked<0)break;
                // A tight corner beside a tunnel can often be cleared by
                // bringing just that portal closer to its surface station.
                if(leg>0&&Elevated(leg-1)!=Elevated(leg)&&approach[leg]>150)
                    approach[leg]=Max(150,approach[leg]-25);
                else Mask&=~(1<<blocked);
                overhead.Clear();
            }
        }

        int Conflict(WalkField field,IList<Vector3> p,IList<float> d,MetroTrack local,out int leg)
        {
            leg=0;
            int k=1;
            for(int j=0;j<stops.Length;j++){
                if(!Elevated(j))continue;
                while(k<d.Count-1&&d[k]<stops[j])k++;
                var dir=(p[k]-p[k-1]).normalized;
                var center=p[k-1]+dir*(stops[j]-d[k-1]);
                if(local!=null){
                    var right=local.Right[local.Keys[j]];
                    dir=new Vector3(-right.z,0,right.x);
                    center=p[local.Keys[j]];
                }
                if(!field.RailClear(center-dir*18,center+dir*18,7.55f,overhead))return j;
            }
            for(k=1;k<p.Count;k++){
                float h0=Height(d[k-1]),h1=Height(d[k]);
                if(Max(h0,h1)<Portal)continue;
                var a=p[k-1];var b=p[k];
                if(Min(h0,h1)<Portal){
                    var mouth=Vector3.Lerp(a,b,InverseLerp(h0,h1,Portal));
                    var extension=(b-a).normalized*6.5f;
                    if(h0<h1)a=mouth-extension;else b=mouth+extension;
                }
                if(field.RailClear(a,b,5.45f,overhead))continue;
                float mid=(d[k-1]+d[k])*.5f;
                while(leg<stops.Length&&mid>stops[leg])leg++;
                if(leg==0)return 0;
                if(leg==stops.Length){leg=0;return stops.Length-1;}
                if(!Elevated(leg))return leg-1;
                if(!Elevated(leg-1))return leg;
                return mid-stops[leg-1]<stops[leg]-mid?leg-1:leg;
            }
            return -1;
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
            float run=approach[end];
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
