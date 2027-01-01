using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // A delivery has three pieces: the straight haul lane inside the site,
    // a turning movement through the gate, and a circuit on public roads.
    // Distances on the circuit are independent of animation playback and LOD.
    internal sealed class SiteTrip
    {
        readonly Tile[] map;
        readonly int seed,front;
        readonly Vector3 gate,inward;
        readonly float bay;
        readonly bool flat;
        int revision=-1,restrictions;
        Vector3 start,tangent;
        float curve,straight;
        internal SiteRoadRoute Road {get;private set;}
        internal float Leave=>flat?3.5f:7.1f;
        internal float Outbound {get;private set;}
        internal float Incoming {get;private set;}
        internal float Dock {get;private set;}
        internal float Period=>Road==null?18:Dock+(flat?1.55f:.06f);
        internal float Pickup {get;private set;}
        internal Vector3 Gate=>gate;
        internal SiteTrip(Tile[] map,int seed,int front,Vector3 gate,Vector3 inward,float bay,bool flat){
            this.map=map;this.seed=seed;this.front=front;this.gate=gate;this.inward=inward;this.bay=bay;this.flat=flat;
        }
        internal void Reuse(SiteTrip last){
            if(last==null||last.map!=map||last.seed!=seed||last.front!=front||
                last.gate!=gate||last.inward!=inward)return;
            // The supply circuit is independent of the vehicle and the
            // working depth. Retain it across day and district LOD changes.
            revision=last.revision;restrictions=last.restrictions;
            SetRoad(last.Road);
        }
        internal bool Pending(int version,TrafficMonitor monitor)=>
            revision!=version||restrictions!=(monitor?.Restrictions??0);
        internal void Prepare(int version,TrafficMonitor monitor=null){
            if(!Pending(version,monitor))return;
            restrictions=monitor?.Restrictions??0;
            if(revision==version&&Road!=null&&!Road.Blocked(monitor))return;
            revision=version;
            SetRoad(SiteRoadRoute.Create(map,gate,inward,seed,front,monitor));
        }
        void SetRoad(SiteRoadRoute route){
            Road=route;
            if(Road==null)return;
            Road.Sample(0,out start,out tangent);
            tangent.y=0;tangent.Normalize();
            Vector3 delta=start-gate;
            // A bad frontage hint must not produce a shortcut across another lot.
            if(Vector3.Dot(delta,inward)>-.75f||delta.sqrMagnitude>20*20||Vector3.Dot(delta,tangent)<2){
                Road=null;return;
            }
            straight=Max(0,bay);
            curve=0;
            var last=gate;
            for(int j=1;j<=16;j++){
                Turn(j/16f,out var point,out _);
                curve+=Vector3.Distance(last,point);last=point;
            }
            // Stop at the supply end. Use the trip length to set the time
            // between deliveries instead of accelerating longer routes.
            Outbound=Leave+(straight+curve)/4.3f;
            Pickup=Outbound+Road.PickupTime;
            Incoming=Outbound+Road.Duration+1.5f;
            Dock=Incoming+(straight+curve)/3.7f;
        }

        void Turn(float f,out Vector3 p,out Vector3 dir){
            var delta=start-gate;
            var a=gate-inward*Clamp(-Vector3.Dot(delta,inward)*.63f,1,6);
            var b=start-tangent*Clamp(Vector3.Dot(delta,tangent)*.59f,1,6);
            float u=1-f;
            p=gate*(u*u*u)+a*(3*f*u*u)+b*(3*f*f*u)+start*(f*f*f);
            dir=((a-gate)*(u*u)+(b-a)*(2*u*f)+(start-b)*(f*f)).normalized;
        }

        // Preserve the crane's pick and set-down times and hold the empty
        // hook clear until the next loaded flatbed has reached the gate.
        internal float WorkTime(float elapsed){
            if(Road==null)return Repeat(elapsed,18);
            float t=Repeat(elapsed,Period);
            if(t<=Leave)return t;
            float hold=flat?12.75f:12.14f;
            float ready=flat?16.45f:17.94f;
            if(t>=Dock)return ready+t-Dock;
            if(t>=Incoming)return Lerp(hold,ready,InverseLerp(Incoming,Dock,t));
            if(flat)return Min(hold,t);
            return Lerp(Leave,hold,InverseLerp(Leave,Outbound,t));
        }
        internal float Refill(float elapsed){
            float t=Repeat(elapsed,Period);
            return SmoothStep(0,1,InverseLerp(Pickup+.14f,Pickup+1.35f,t));
        }

        // Linear cruise with short acceleration/deceleration ramps.
        static float Distance(float t,float duration,float length){
            float r=Min(.5f,duration*.24f);
            t=Clamp(t,0,duration);
            float x=t<r?t*t/(2*r):t>duration-r?duration-r-(duration-t)*(duration-t)/(2*r):t-r*.5f;
            return length*x/(duration-r);
        }
        internal float RoadMeters(float t)=>Road.MetersAt(t-Outbound-Clamp(t-Pickup,0,1.5f));

        internal void Position(float elapsed,out Vector3 p,out Vector3 forward,out float wheelTravel){
            float t=Repeat(elapsed,Period);
            if(t>=Outbound&&t<Incoming){
                float meters=RoadMeters(t);
                Road.Sample(meters,out p,out forward);
                wheelTravel=straight+curve+meters;
                return;
            }
            bool back=t>=Incoming;
            float path=straight+curve;
            float distance=back?Distance(Dock-t,Dock-Incoming,path):Distance(t-Leave,Outbound-Leave,path);
            wheelTravel=distance+(back?Road.Length:0);
            if(distance<=straight){
                p=gate+inward*(straight-distance);
                forward=-inward;
            }else Turn((distance-straight)/curve,out p,out forward);
        }
    }
}
