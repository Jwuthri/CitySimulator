using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class Transit
    {
        internal RainStreets rainStreets;
        internal bool scenarioRain;
        double weatherTime=-1;
        int walkBudget;
        internal int WalkDetours{get;private set;}

        internal void WeatherStreets(int day,int routes,Vector3 focus,bool running){
            double now=day*86400d+CitySecond;
            double elapsed=running&&weatherTime>=0?Math.Max(0,now-weatherTime):0;
            weatherTime=now;
            bool observed=gauge?.automatic==true;
            double wet=observed?gauge.Take(elapsed,Snow>0):elapsed;
            // Only fictional weather and explicit sandbox presets use a
            // scenario intensity. Never infer mm from a METAR descriptor.
            double rate=observed?gauge.Rate:scenarioRain?54*Math.Pow(Clamp01(Rain-Snow),2):0;
            if(rainStreets==null){
                if(rate<=0||!running||observed&&wet==0&&elapsed>0)return;
                rainStreets=new RainStreets(sim,Conditions);
            }
            if(wet>0)rainStreets.Tick(wet,rate,routes,focus);
            if(wet<elapsed||wet==0)rainStreets.Tick(elapsed-wet,0,routes,focus);
            if((wet<elapsed||rate==0)&&rainStreets.Drained){
                rainStreets.Dispose();rainStreets=null;
            }
        }

        // Divert and ThroughTraffic review the remaining route first. When
        // every exit is flooded, brake at the wet edge and retain the trip.
        void RainDriving(ref Body body){
            var m=body.driver;
            float here=rainStreets.Depth(m.pose.Position);
            if(here>.01f)body.cruise=Min(body.cruise,Lerp(3.7f,.85f,InverseLerp(.01f,.12f,here)));
            if(here>=StreetFlood.Closed||Conditions.ClosedRoads==0)return;
            float nose=RoadMotion.Nose(m.pose)+.6f;
            float limit=Min(body.meters[^1],m.progress+Max(14,nose+m.speed*m.speed/3+3));
            for(float at=m.progress+1;at<limit;at+=1.75f){
                var p=Along(body.path,body.meters,at,out _);
                if(!Conditions.Flooded(MappedStreets.TileAt(p),false)||rainStreets.Depth(p)<StreetFlood.Closed)continue;
                float room=Max(0,at-m.progress-nose);
                body.cruise=Min(body.cruise,Sqrt(3*room));
                body.goal=Min(body.goal,m.progress+room);
                body.controlled=true;
                break;
            }
        }

        // Splice a wall-checked pedestrian detour ahead of the current pose.
        // Keep both doorsteps, the walked prefix and the simulation's clock.
        void ReviewWalk(Journey j){
            if(walkBudget<=0||j.path.Count<2||((frame+j.id)&15)!=0)return;
            float before=j.walk.pose.RouteMeter;
            float start=before+.2f;
            if(j.length-start<3)return;
            var a=Along(j.path,j.meters,start,out int first);
            if(rainStreets.Depth(a)>=StreetFlood.Crossing)return;
            bool blocked=false;
            for(float at=start+1;at<Min(start+95,j.length);at+=1.5f){
                var point=Along(j.path,j.meters,at,out _);
                bool wet=Conditions.Flooded(MappedStreets.TileAt(point),true)&&rainStreets.Depth(point)>=StreetFlood.Crossing;
                if(wet){blocked=true;continue;}
                if(!blocked){
                    if(at>start+42)return;
                    continue;
                }
                float end=Min(j.length,at+3);
                var b=Along(j.path,j.meters,end,out int last);
                if(rainStreets.Depth(b)>=StreetFlood.Crossing)continue;
                walkBudget--;
                if(!sim.Geometry.AroundWater(a,b,rainStreets,detour))return;
                if((b-j.path[last]).sqrMagnitude<.0001f)detour.RemoveAt(detour.Count-1);
                j.path.RemoveRange(first,last-first);
                j.path.InsertRange(first,detour);
                j.meters.RemoveRange(first,j.meters.Count-first);
                for(int k=first;k<j.path.Count;k++)
                    j.meters.Add(j.meters[^1]+Vector3.Distance(j.path[k-1],j.path[k]));
                j.length=j.meters[^1];
                j.walk.Route(junctions,sim.Geometry,j.path,null,0,true);
                j.walk.Rejoin(j.meters);
                WalkDetours++;return;
            }
        }
    }
}
