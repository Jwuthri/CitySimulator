using System;
using System.Collections.Generic;
using UnityEngine;
using static Haven.MappedStreets;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class HeavyRoads
    {
        // Keep the heading used by clearance and drawing identical. The
        // schedule, road motor and service clock each supply their own metre.
        internal sealed class Course
        {
            internal readonly List<Vector3> points=new(),heading=new();
            internal readonly List<float> metres=new();
            internal float Length=>metres.Count==0?0:metres[^1];
            internal bool reverseIn;
            internal float bay;
            internal void Reset(){bay=0;reverseIn=false;points.Clear();heading.Clear();metres.Clear();}
            internal void Trim(int count){
                int n=points.Count-count;
                points.RemoveRange(count,n);heading.RemoveRange(count,n);metres.RemoveRange(count,n);
            }
            internal void Add(Pose q){
                float d=points.Count==0?0:Vector3.Distance(points[^1],q.p);
                if(d<.001f&&points.Count!=0)return;
                metres.Add(Length+d);points.Add(q.p);heading.Add(q.f);
            }
            // Lateral acceleration near 1.8 m/s² with 2 m/s² available
            // for braking before the front axle reaches the bend.
            internal float CornerSpeed(int next,float at,float speed){
                for(int k=Max(1,next);k<metres.Count;k++){
                    float gap=Max(0,metres[k-1]-at-1.8f);
                    if(gap*4>=speed*speed)break;
                    float angle=(heading[k]-heading[k-1]).magnitude;
                    if(angle<.001f)continue;
                    float radius=(metres[k]-metres[k-1])/angle;
                    speed=Min(speed,Sqrt(radius*1.8f+gap*4));
                }
                return speed;
            }
            internal Pose At(float d){
                if(d<=0)return new(points[0],heading[0]);
                if(d>=Length)return new(points[^1],heading[^1]);
                int k=metres.BinarySearch(d);
                if(k>=0)return new(points[k],heading[k]);
                k=~k;
                return Pose.Mix(new(points[k-1],heading[k-1]),new(points[k],heading[k]),InverseLerp(metres[k-1],metres[k],d));
            }
        }

        readonly Dictionary<int,Pose> stops=new();
        readonly Dictionary<long,byte> bends=new();
        internal Pose Station(Body body,int e){
            int key=body.bus?~e:e;
            if(stops.TryGetValue(key,out var station))return station;
            ref var span=ref map.spans[e>>1];
            map.Sample(-1,e,-1,span.length*.5f,false,0,out var p,out var f);
            var right=Right(f);
            float lane=map.Offset(e,false,0);
            p-=right*lane;
            // Roll the mirrors clear of the kerb. Prefer the correct lane,
            // borrowing space towards the crown only where necessary.
            float desired=Sign(lane)*Min(Abs(lane),Max(0,span.half-body.side-.32f));
            for(int i=0;i<=6;i++){
                // A narrow obstruction on the usual side may require
                // the opposing half of a shared passage.
                station=new(p+right*(desired*(1-i/3f)),f);
                if(Clear(body,station,station))return stops[key]=station;
                if(desired==0)break;
            }
            return stops[key]=default;
        }

        // Cubic controls are collinear across adjoining links. Never swivel
        // a long body in place to negotiate an unreasonably short corner.
        internal bool Link(Body body,int from,int to,Course output=null){
            long key=((long)from<<32)|(uint)to;
            if(body.bus)key=~key;
            bool known=bends.TryGetValue(key,out byte choice);
            if(known&&(choice==0||output==null))return choice!=0;
            var a=Station(body,from);var b=Station(body,to);
            float dot=Vector3.Dot(a.f,b.f);
            var delta=b.p-a.p;float distance=delta.magnitude;
            if(a.f==default||b.f==default||dot<-.74f||distance<.025f||
               distance<(body.bus?4.65f:2.5f)*Sqrt(Max(0,2-2*dot))){
                bends[key]=0;return false;
            }
            int count=Max(1,Max(CeilToInt(distance/3.5f),CeilToInt(Sqrt(Max(0,2-2*dot))*6)));
            for(byte style=known?choice:(byte)1;style<=3;style++){
                float arm=distance*(style==1?.39f:style==2?.57f:.23f);
                var u=a.p+a.f*arm;var v=b.p-b.f*arm;
                var prior=a;
                bool ok=true;
                for(int j=1;j<=count;j++){
                    float t=(float)j/count;
                    var h=Vector3.Lerp(a.p,u,t);var k=Vector3.Lerp(u,v,t);var l=Vector3.Lerp(v,b.p,t);
                    var r=Vector3.Lerp(h,k,t);var s=Vector3.Lerp(k,l,t);
                    var q=j==count?b:new Pose(Vector3.Lerp(r,s,t),Vector3.Slerp(a.f,b.f,t));
                    if(!known){
                        var run=q.p-prior.p;
                        float radius=body.bus?4.65f:2.5f;
                        if(Vector3.Dot(run,prior.f+q.f)<run.magnitude*1.04f||
                           run.sqrMagnitude<radius*radius*(prior.f-q.f).sqrMagnitude||!Clear(body,prior,q)){ok=false;break;}
                    }else output.Add(q);
                    prior=q;
                }
                if(!ok)continue;
                bends[key]=style;
                if(!known&&output!=null)return Link(body,from,to,output);
                return true;
            }
            bends[key]=0;return false;
        }
        readonly Dictionary<int,int> priorService=new();
        readonly Queue<int> deliveries=new();
        internal bool ServiceLoop(int start,Course course){
            if(!BusEdge(start,-1)||!life.Permitted(start)||!Start(truck,start,course)||
               !Open(truck,Station(truck,start)))return false;
            priorService.Clear();deliveries.Clear();
            priorService[start]=-1;deliveries.Enqueue(start);
            while(deliveries.Count>0&&priorService.Count<800){
                int e=deliveries.Dequeue();
                for(int j=map.first[e];j>=0;j=map.next[j]){
                    if(j!=start&&priorService.ContainsKey(j)||!BusEdge(j,e)||!life.Permitted(j,e)||!Link(truck,e,j))continue;
                    if(j==start){
                        reverse.Clear();
                        for(int k=e;k!=start;k=priorService[k])reverse.Add(k);
                        if(reverse.Count<3)continue;
                        int last=start;
                        Start(truck,start,course);
                        for(int i=reverse.Count-1;i>=0;i--){
                            Link(truck,last,reverse[i],course);last=reverse[i];
                        }
                        Link(truck,last,start,course);
                        if(course.Length>35)return true;
                    }else{
                        priorService[j]=e;deliveries.Enqueue(j);
                    }
                }
            }
            return false;
        }

        internal bool Start(Body body,int e,Course route){
            route.Reset();
            var q=Station(body,e);
            if(q.f==default)return false;
            route.Add(q);
            return true;
        }
    }
}
