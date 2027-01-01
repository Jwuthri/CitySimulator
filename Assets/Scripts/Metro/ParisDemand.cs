using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The importer keeps the evaluation date's observations outside StreamingAssets.
    [Serializable] internal sealed class ParisDemand
    {
#pragma warning disable 0649
        [Serializable] internal sealed class Gate {
            public string name;
            public int hub,id,line,extra;
            public float[] hourly;
            [NonSerialized] internal int entries,visitors;
        }
        [Serializable] internal sealed class Surface {
            public string name,group;
            public bool tram;
            public float bridge;
            public int stops,extra;
            public int[] runs,xy;
            public float[] @base;
            internal int Seats=>tram?250:75;
        }
        [Serializable] internal sealed class Counter {
            public int id,x,z;
            public int[] baseline,delta;
            public float[] occupancy,deltaK;
            [NonSerialized] internal int flow;
            [NonSerialized] internal float busy;
        }
        public int version;
        public int[] zones,od,interchange,walk,links;
        public float[] mix;
        public Surface[] lines;
        public Gate[] gates;
        public Counter[] counters;
#pragma warning restore 0649
        internal readonly Dictionary<(int,int),int> seconds=new();
        internal readonly Dictionary<(int,int),List<int>> options=new();
        internal readonly Dictionary<(int,int),int> workers=new();
        internal static ParisDemand Load(int n){
            var d=new ParisDemand();
            JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Regions","ParisMobility.json")),d);
            if(d.version!=2||d.zones.Length!=n||d.walk.Length!=n||d.mix.Length!=432||
               d.od.Length%3!=0||d.links.Length%6!=0||d.interchange.Length%3!=0)
                throw new InvalidDataException("Paris demand does not match the station network");
            foreach(var s in d.counters)
                if(s.baseline.Length!=96||s.occupancy.Length!=96||s.delta.Length!=6||s.deltaK.Length!=6)
                    throw new InvalidDataException("Paris counter profile");
            foreach(var l in d.lines)
                if(l.bridge<=0||l.runs.Length!=120||l.@base.Length!=120)
                    throw new InvalidDataException("Paris surface profile");
            for(int i=0;i<d.od.Length;i+=3)d.workers.Add((d.od[i],d.od[i+1]),d.od[i+2]);
            for(int i=0;i<d.interchange.Length;i+=3)d.seconds.Add((d.interchange[i],d.interchange[i+1]),d.interchange[i+2]);
            for(int i=0;i<d.links.Length;i+=6){
                var pair=(d.links[i],d.links[i+1]);
                if(!d.options.TryGetValue(pair,out var group))d.options[pair]=group=new();
                group.Add(i);
            }
            foreach(var group in d.options.Values)group.Sort((a,b)=>d.links[a+3].CompareTo(d.links[b+3]));
            return d;
        }
        internal int Walk(int a,int b){
            if(seconds.TryGetValue((a,b),out int min))return min;
            return a==b?2*walk[a]:0;
        }
    }

    internal sealed partial class ParisRegion
    {
        internal readonly ParisDemand demand;
        internal int[] offerOrder;
        internal float[] preference;
        internal int timedOut,weighted,adjustedRiders;
        // Weight the possible itineraries, not saved residents. A zone pair
        // with more timetable options must not receive its census count twice.
        void CommuteWeights(){
            int n=bookings.Length;
            offerOrder=new int[n];preference=new float[n];
            var options=new Dictionary<(int,int),int>();
            var sums=new double[hubs.Length];var counts=new int[hubs.Length];
            (int,int) Key(Booking b)=>(demand.zones[b.home],demand.zones[b.work]);
            for(int i=0;i<n;i++){
                offerOrder[i]=i;
                var b=bookings[i];var legs=b.legs;
                bool ok=true;
                for(int j=1;j<legs.Length;j++){
                    if(j==legs.Length/2)continue;
                    int min=demand.Walk(Destination(legs[j-1]),Origin(legs[j]));
                    if(min>0&&Start(legs[j])-End(legs[j-1])<min){ok=false;break;}
                }
                if(!ok){timedOut++;continue;}
                var key=Key(b);
                preference[i]=1;
                if(key.Item1==0||key.Item2==0)continue;
                options.TryGetValue(key,out int size);
                options[key]=size+1;
            }
            for(int i=0;i<n;i++){
                var b=bookings[i];
                if(preference[i]==0||!options.TryGetValue(Key(b),out int choices))continue;
                demand.workers.TryGetValue(Key(b),out int flow);
                // Smooth small census cells and keep jobs reachable as the player builds.
                float value=Sqrt((flow+1f)/choices);
                preference[i]=value;sums[b.home]+=value;counts[b.home]++;weighted++;
            }
            for(int i=0;i<n;i++){
                var b=bookings[i];
                if(preference[i]!=0&&options.ContainsKey(Key(b)))
                    preference[i]=Clamp((float)(preference[i]*counts[b.home]/sums[b.home]),.2f,3);
            }
            Array.Sort(offerOrder,(a,b)=>{
                int order=preference[b].CompareTo(preference[a]);
                return order==0?a.CompareTo(b):order;
            });
        }
    }
}
