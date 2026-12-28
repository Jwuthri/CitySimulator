using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // The same distance table drives boarding offsets, the route strip, the
    // selected commuter and each car's two bogies. A line reverses at its ends.
    internal sealed class MetroTrack
    {
        const float Dwell=1.35f, Speed=21f;
        public const int MaxTrains=18;
        public readonly Vector3[] Points, Right;
        public readonly int[] Keys;
        public readonly float[] Station,Distance;
        readonly float[] arrival;
        public readonly float Length,Period;
        public readonly int Fleet;

        internal readonly MetroProfile Profile;

        public MetroTrack(CitySim sim,Vector3[] stops,int elevated,ParisRail.Segment[] alignment=null)
        {
            int n=stops.Length;
            Keys=new int[n];
            Station=new float[n];
            arrival=new float[n];
            Vector3[] tangent=new Vector3[n];
            tangent[0]=(stops[1]-stops[0]).normalized;
            tangent[n-1]=(stops[n-1]-stops[n-2]).normalized;
            for(int j=1;j<n-1;j++)
            {
                var before=(stops[j]-stops[j-1]).normalized;
                var after=(stops[j+1]-stops[j]).normalized;
                tangent[j]=((before+after)*.5f);
                // Keep the ramp centred between its two traffic lanes.
                bool Raised(int stop)=>(elevated&(1<<stop))!=0;
                if(Raised(j)!=Raised(j-1))tangent[j]=before;
                else if(Raised(j)!=Raised(j+1))tangent[j]=after;
            }

            var path=new List<Vector3>{stops[0]};
            var cumulative=new List<float>{0};
            for(int i=1;i<n;i++)
            {
                var a=stops[i-1];var b=stops[i];
                if(alignment!=null)alignment[i-1].Append(a,b,path,cumulative);
                else{
                    float d=Vector3.Distance(a,b);
                    // Smooth centripetal handles are limited beside short platforms.
                    float left=i==1?d:Min(d,Vector3.Distance(a,stops[i-2])*1.45f);
                    float right=i==n-1?d:Min(d,Vector3.Distance(b,stops[i+1])*1.45f);
                    var c=a+tangent[i-1]*(left/3f);
                    var e=b-tangent[i]*(right/3f);
                    int steps=Clamp(CeilToInt(d/4f),6,160);
                    for(int j=1;j<=steps;j++)
                    {
                        float t=j/(float)steps, u=1-t;
                        var p=a*(u*u*u)+c*(3*t*u*u)+e*(3*t*t*u)+b*(t*t*t);
                        float segment=Vector3.Distance(path[path.Count-1],p);
                        cumulative.Add(cumulative[cumulative.Count-1]+segment);
                        path.Add(p);
                    }
                }
                Keys[i]=path.Count-1;
                Station[i]=cumulative[Keys[i]];
                arrival[i]=arrival[i-1]+Dwell+2.15f+(Station[i]-Station[i-1])/Speed;
            }
            Points=path.ToArray();
            Distance=cumulative.ToArray();
            Right=new Vector3[Points.Length];
            for(int i=0;i<Points.Length;i++)
            {
                var dir=Points[Min(i+1,Points.Length-1)]-Points[Max(i-1,0)];
                if(dir.sqrMagnitude<.000001f)dir=i==0?Vector3.forward:Points[i]-Points[i-1];
                Right[i]=new Vector3(dir.z,0,-dir.x).normalized;
            }
            Profile=new MetroProfile(sim,elevated,Station,Points,Distance,this);
            Length=Station[n-1];
            Period=arrival[n-1]*2;
            Fleet=Clamp(CeilToInt(Period/21f),1,MaxTrains);
        }

        // Time reversal over the same timetable keeps arrivals synchronized.
        public float Position(float cycle,out int sign)
        {
            float t=Repeat(cycle,1)*Period;
            sign=t>=Period*.5f?-1:1;
            if(sign<0)t=Period-t;
            int i=1;
            while(i<arrival.Length-1 && t>arrival[i])i++;
            float duration=arrival[i]-arrival[i-1]-Dwell;
            float u=Clamp01((t-arrival[i-1]-Dwell*.5f)/duration);
            // Integrate a trapezoidal velocity profile with acceleration
            // and braking each limited to the first and last 2.15 seconds.
            float ramp=Min(.46f,2.15f/duration);
            float f=(u<ramp?u*u/(2*ramp):u>1-ramp?1-ramp-(1-u)*(1-u)/(2*ramp):u-.5f*ramp)/(1-ramp);
            return Lerp(Station[i-1],Station[i],f);
        }

        public Vector3 Rail(float distance,int sign)
            => Plan(distance,sign)+Vector3.up*Profile.Height(distance);

        Vector3 Plan(float distance,int sign)
        {
            int a=0,b=Points.Length-1;
            if(distance<0) return Points[0]+new Vector3(-Right[0].z,0,Right[0].x)*distance;
            if(distance>Length)return Points[b]+new Vector3(-Right[b].z,0,Right[b].x)*(distance-Length);
            while(b-a>1)
            {
                int m=(a+b)/2;
                if(Distance[m]<=distance)a=m;else b=m;
            }
            float s=InverseLerp(Distance[a],Distance[b],distance);
            return Vector3.Lerp(Points[a]+Right[a]*Lane(Distance[a])*sign,
                                Points[b]+Right[b]*Lane(Distance[b])*sign,s);
        }
        // The two tracks converge at a single platform at each terminus.
        public float Lane(float distance)=>2.06f*SmoothStep(0,1,Clamp01((Min(distance,Length-distance)-16)/21));
    }
}
