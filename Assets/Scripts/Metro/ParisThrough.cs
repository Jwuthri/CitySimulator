using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class ParisRegion
    {
        // Prefer through streets, occasionally turn, and allow crossing a
        // catchment boundary wherever the surveyed road continues.
        internal void ThroughPath(int node,uint seed,List<Vector3> path,List<float> meters){
            path.Clear();meters.Clear();
            int previous=-1;
            float length=0;
            var direction=Vector3.zero;
            for(int i=0;i<110&&length<900;i++){
                var p=streets[node].point;
                int choice=-1;
                float best=-10;
                for(int j=head[node];j<head[node+1];j++){
                    int next=edges[j];
                    if(next==previous||streets[next].parent<0||streets[next].width<39)continue;
                    var dir=(streets[next].point-p).normalized;
                    if(dir.sqrMagnitude<.5f)continue;
                    seed=Geo.Hash(seed+(uint)next);
                    float score=Vector3.Dot(dir,direction)+(seed%100)*.012f;
                    if(score>best){best=score;choice=next;}
                }
                if(choice<0)break;
                var forward=(streets[choice].point-p).normalized;
                var offset=MappedStreets.Right((direction+forward).normalized)*Min(1.65f,streets[node].width*.0255f);
                var pt=p+offset;
                float step=i==0?0:Vector3.Distance(path[^1],pt);
                if(i==0||step>.03f){path.Add(pt);length+=step;meters.Add(length);}
                previous=node;node=choice;direction=forward;
            }
        }
    }

    internal sealed partial class ParisWorld
    {
        readonly List<Body> passing=new();
        readonly ApproachLoad inbound=new();
        readonly List<int> approaches=new();
        Vector3 streamCenter;
        int sequence;
        uint streamSeed=2377;
        int Roll(int limit){
            streamSeed=unchecked(streamSeed*1664525u+1013904223u);
            return (int)((streamSeed>>8)%(uint)limit);
        }
        void Through(Vector3 center,float time,bool reset,bool advance){
            if(reset)passing.Clear();
            for(int i=passing.Count-1;i>=0;i--){
                var b=passing[i];
                if(b.motor.progress<b.meters[^1]-.05f&&(b.Pose.Position-center).sqrMagnitude<340*340)continue;
                passing.RemoveAt(i);pool.Push(b);
            }
            bool initial=reset||sequence==0||(center-streamCenter).sqrMagnitude>115*115;
            if(initial)streamCenter=center;
            float hour=time%86400/3600;
            int usual=ThroughTraffic.Demand(hour,1);
            int demand=(sim.mobility?.PassingDemand(usual)??usual)+(sim.mobility?.Cars(center)??0);
            int attempts=initial?demand*3:advance?6:0;
            if(attempts>0&&passing.Count<demand){
                region.signals.Nearby(center,270,approaches);
                inbound.Clear();
                foreach(var b in moving)if(b.Car)inbound.Add(b.motor);
                foreach(var b in passing)inbound.Add(b.motor);
            }
            for(int j=0;j<attempts&&approaches.Count>0&&passing.Count<demand;j++){
                var arm=region.signals.Arms[approaches[Roll(approaches.Count)]];
                if(!initial&&(arm.center-center).sqrMagnitude<160*160)continue;
                var b=pool.Count==0?new Body():pool.Pop();
                region.ThroughPath(arm.id-1,streamSeed,b.path,b.meters);
                if(b.path.Count<2||b.meters[^1]<90){pool.Push(b);continue;}
                float start=Min(b.meters[^1]*.4f,10+Roll(initial?85:10));
                int id=-10001-sequence++;
                int model=sim.mobility?.PassingVehicle(id)??StreetVehicles.PassingModel(id);
                float speed=(sim.mobility?.TravelSpeed??1)*4.35f*(.85f+Roll(33)*.01f)*(model>=6?.61f:1);
                var actor=new StreetActor{Id=id,Key=id,Kind=StreetKind.Driver,Model=model,Speed=speed*.7f,RouteMeter=start};
                RoadMotion.Sample(b.path,b.meters,start,out actor.Position,out actor.Forward);
                bool clear=true;
                foreach(var other in passing)if((other.Pose.Position-actor.Position).sqrMagnitude<49){clear=false;break;}
                if(!clear){pool.Push(b);continue;}
                b.key=int.MaxValue;b.space=.76f;
                b.motor.Start(region.signals,b.path,b.meters,actor,start);
                if(inbound.Full(b.motor,region.signals)){pool.Push(b);continue;}
                inbound.Add(b.motor);
                actor.Speed=speed/1.18f;
                b.previous=actor.RouteMeter=b.meters[^1];b.goal=actor;
                passing.Add(b);
            }
            moving.AddRange(passing);
        }
    }
}
