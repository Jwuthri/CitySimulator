using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class Transit
    {
        // Work permits remain tied to the same resurfacing event that drives
        // the patch and cones. Reuse this tiny approach index until expiry.
        readonly Dictionary<int,float> workWindows=new();
        internal static bool StopBoard(int road,float seconds)=>Repeat(seconds+road%19,24)<8;
        void WorkTraffic(int tile,ref Body b,in StreetActor a){
            if(a.Urgent||a.Kind!=StreetKind.Driver||a.Passing)return;
            var v=a.Forward;
            int dir=Abs(v.x)>.91f?(v.x>0?1:3):Abs(v.z)>.91f?(v.z>0?0:2):-1;
            if(dir<0)return;
            float now=sim.State.Day*24+hour;
            void Limit(int road,ref Body body,in StreetActor actor){
                if((uint)road>=Count||!workWindows.TryGetValue(road,out float end)||now>=end||now<end-.75f||
                   sim.Tiles[road].age>1||Streets.CurbDirection(sim.Tiles,road)!=dir)return;
                var center=Pos(road%N,road/N);
                float ahead=Vector3.Dot(center-actor.Position,v);
                if(ahead< -8||ahead>18)return;
                body.cruise=Min(body.cruise,1.68f);
                float stop=ahead-4.25f-RoadMotion.Nose(actor);
                if(stop<-.04f||!StopBoard(road,hour*3600)||body.driver.AtJunction(junctions))return;
                body.goal=Min(body.goal,body.driver.progress+Max(0,stop));
                body.cruise=Min(body.cruise,Sqrt(Max(0,stop)*3.6f));
                body.controlled=true;
            }
            Limit(tile,ref b,a);
            Limit(Junction.Neighbour(tile,dir),ref b,a);
        }
        void DrawTrafficMarshal(Vector3 p,Vector3 forward,bool stop,int key,bool police){
            if((eye-p).sqrMagnitude>64*64||!sim.Geometry.Dry(p))return;
            int style=0,index=TransitModels.Riders+style;
            if(counts[index]>=DrawCapacity-2)return;
            float wave=stop?0:.19f*Sin((float)(CitySecond%3600)*4);
            var target=new Vector3(.33f+wave,stop?1.55f:1.17f,.315f);
            var pose=new Vector4(target.x,target.y,target.z,-7);
            var rotation=Quaternion.LookRotation(forward);
            Extra(index,Matrix4x4.TRS(p,rotation,Vector3.one),StreetModels.OnShift(pose,key,police?84:77));
            var g=detail;
            g.origin=p;g.yaw=Atan2(forward.x,forward.z)*Rad2Deg;
            var tip=target+new Vector3(wave*.43f,.29f,0);
            g.Beam(target-Vector3.up*.12f,tip,.031f,C(0x2e363a));
            var paint=stop?C(0xd73822,68):C(0x35bf87,64);
            g.Box(tip,new Vector3(.259f,.247f,.037f),paint);
            if(stop)g.Box(tip+Vector3.forward*.023f,new Vector3(.196f,.058f,.018f),C(0xfdf7e7,96));
            else g.Beam(tip+new Vector3(-.063f,-.073f,.023f),tip+new Vector3(.063f,.073f,.023f),.039f,C(0xe2fce8));
        }
        void PoliceAtCrash(){
            for(int j=0;j<calls.Count;j++){
                var trip=calls[j];
                var a=trip.motion.pose;
                if(!trip.motion.live||a.Response!=ResponseKind.Police||a.Patrol||trip.motion.progress<trip.length-1||
                   sim.CrashMinutes(a.Incident,hour*60)<=0||(a.Position-eye).sqrMagnitude>64*64)continue;
                var side=MappedStreets.Right(a.Forward);
                var p=a.Position-a.Forward*3.5f+side*1.72f;
                DrawTrafficMarshal(p,-a.Forward,StopBoard(a.Incident,hour*3600),a.Id,true);
            }
        }
        void ControlIncidents(ref Body b,in StreetActor a){
            if(a.Urgent||a.Kind!=StreetKind.Driver)return;
            foreach(var trip in calls){
                var police=trip.motion.pose;
                if(!trip.motion.live||police.Response!=ResponseKind.Police||police.Patrol||
                   trip.motion.progress<trip.length-1||Vector3.Dot(police.Forward,a.Forward)<.85f||
                   sim.CrashMinutes(police.Incident,hour*60)<=0)continue;
                var distance=police.Position-a.Position;
                if(distance.sqrMagnitude>22*22||Abs(Vector3.Dot(distance,MappedStreets.Right(a.Forward)))>4.4f)continue;
                float room=Vector3.Dot(distance,a.Forward)-RoadMotion.Nose(a)-4.9f;
                if(room<0)continue;
                b.cruise=Min(b.cruise,1.94f);
                if(!StopBoard(police.Incident,hour*3600)||b.driver.AtJunction(junctions))continue;
                b.goal=Min(b.goal,b.driver.progress+room);
                b.cruise=Min(b.cruise,Sqrt(room*3.6f));
                b.controlled=true;
            }
        }
    }
}