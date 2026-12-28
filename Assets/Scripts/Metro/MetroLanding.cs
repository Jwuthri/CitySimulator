using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Each side has its own local coordinates. +Z follows the departing train,
    // +X is out towards the pavement. Board, gate and walk use this same frame.
    internal readonly struct MetroLanding
    {
        internal const float Floor=.8f, Run=6.45f, Stairs=6.12f, Escalator=7.02f;
        internal readonly Vector3 origin,forward;
        internal readonly float edge;
        internal readonly int facing;
        internal readonly float lift,shift;
        internal bool High=>origin.y>0;
        internal Vector3 At(float x,float y,float z)=>origin+new Vector3(forward.z*x,y,-forward.x*x)+forward*z;
        internal float Street=>High?Streets.Surface-origin.y:6.1f;

        // A flight needs clear pavement at its foot. Reverse it where the
        // street crosses the viaduct, or use just the lift on a tight corner.
        internal MetroLanding(Vector3 center,Vector3 dir,float edge,Tile[] tiles)
        {
            this.edge=edge;origin=center;forward=dir;
            facing=1;lift=12.6f;shift=0;
            if(center.y<0)return;
            bool Clear(float z){
                var p=center+new Vector3(dir.z,0,-dir.x)*6.42f+dir*z;
                if(RealRegion.Active){
                    var roads=MappedStreets.For(RealRegion.Current);
                    int e=roads.Closest(p,Vector3.zero,out _);
                    if(e<0)return true;
                    var span=roads.spans[e>>1];
                    var a=p-span.origin;a.y=0;
                    float r=span.half+1.05f;
                    return (a-span.dir*Clamp(Vector3.Dot(a,span.dir),0,span.length)).sqrMagnitude>r*r;
                }
                int id=MappedStreets.TileAt(p);
                if((uint)id>=tiles.Length)return false;
                if(tiles[id].kind!=Kind.Road)return tiles[id].land==Land.Plain;
                var d=p-Curves.Center(tiles,id);
                int links=Streets.Links(tiles,id%Grid.N,id/Grid.N);
                return ((links&5)==0||Abs(d.x)>4.92f)&&((links&10)==0||Abs(d.z)>4.92f);
            }
            bool Flight(int s,float offset){
                // The last few metres of the flight are high enough to
                // span a side road. Keep the landing and low end clear.
                for(int k=-9;k<=3;k++)if(!Clear(offset+s*k))return false;
                return true;
            }
            facing=0;
            for(int i=0;i<=9&&facing==0;i++){
                for(int sign=1;sign>=-1;sign-=2){
                    float z=-sign*i;
                    if(!Flight(sign,z))continue;
                    facing=sign;shift=z;break;
                }
            }
            float candidate=facing==0?0:facing*12.6f;
            for(int i=0;i<=32;i++){
                float z=i==0?candidate:(i%2==1?1:-1)*(16-(i-1)/2);
                if(facing!=0&&Abs(z-shift)<10.8f)continue;
                if(Clear(z)&&Clear(z-1.35f)&&Clear(z+1.35f)){
                    lift=z;return;
                }
            }
            lift=float.NaN;
        }

        internal Vector3 PlatformEye(Vector3 target){
            float z=Vector3.Dot(target-origin,forward);
            return At(Min(5.25f,edge+1.56f),2.47f,z+(z>0?-5.5f:5.5f));
        }
        internal Vector3 Gate(bool escalator){
            if(facing==0)return At(6.55f,Street,lift-1.92f);
            return At(escalator?Escalator:Stairs,Street,shift-9.55f*facing);
        }
        internal void Register(WalkField field){
            if(!float.IsNaN(lift))field.Obstacle(At(6.52f,-origin.y,lift),forward,0,0,.92f,1.24f);
            if(facing!=0)field.Obstacle(At(6.56f,-origin.y,shift-2.36f*facing),forward,0,0,.99f,6.57f);
        }
        internal void Append(List<Vector3> path,Vector3 gate,Vector3 platform,bool up)
        {
            int first=path.Count;
            path.Add(gate);
            float lane=Min(edge+1.35f,5.15f);
            if(facing!=0){
                float x=up?Escalator:Stairs;
                if(!High){
                    // The street pavilion and the underground mezzanine may
                    // be on different alignments on a surveyed map.
                    path.Add(new Vector3(gate.x,-1.9f,gate.z));
                    path.Add(Gate(up));
                }
                path.Add(At(x,Street,shift-Run*facing));
                path.Add(At(x,Floor,shift+Run*facing));
                path.Add(At(x,Floor,shift+7.45f*facing));
                path.Add(At(lane,Floor,shift+7.45f*facing));
            }else{
                path.Add(At(6.55f,Street,lift));
                path.Add(At(6.55f,Floor,lift));
                path.Add(At(lane,Floor,lift));
            }
            path.Add(At(lane,Floor,Vector3.Dot(platform-origin,forward)));
            path.Add(platform);
            if(!up)path.Reverse(first,path.Count-first);
        }
    }

    public sealed partial class RailNetwork
    {
        internal MetroProfile ProfileAt(int line)=>paths[line].profile;
    }

    internal sealed partial class Passengers
    {
        internal bool Landing(Ticket t,bool end,out MetroLanding side)
        {
            side=default;
            if(t.network<M||t.network>=R)return false;
            var profile=t.network<S?metro.Lines[t.network-M].track?.Profile:rail.ProfileAt(t.network-S);
            if(profile==null)return false;
            int k=end?t.to:t.from;
            // At a terminus the train has already changed direction when
            // its doors open. Both boarding and alighting use that side.
            bool plus=k==0||k<lines[t.network].stops.Length-1&&t.to>t.from;
            side=profile.landings[k*2+(plus?0:1)];
            return side.forward.sqrMagnitude>.9f;
        }

        readonly List<Vector3> steps=new List<Vector3>(10);
        internal void StationPaths(List<Vector3> path,RideSpan[] rides,int legs)
        {
            // Work backwards to keep the original street indices valid.
            int Insert(int at,MetroLanding side,Vector3 platform,bool up){
                steps.Clear();
                side.Append(steps,path[at],platform,up);
                steps.RemoveAt(up?0:steps.Count-1);
                path.InsertRange(up?at+1:at,steps);
                return steps.Count;
            }
            for(int i=legs-1;i>=0;i--){
                ref var leg=ref rides[i];
                int delta=0;
                if(Landing(leg.ride,true,out var exit))
                    delta=Insert(leg.alight,exit,leg.landing,false);
                if(Landing(leg.ride,false,out var entry)){
                    int n=Insert(leg.board,entry,leg.platform,true);
                    leg.board+=n;leg.alight+=n;delta+=n;
                }
                for(int j=i+1;j<legs;j++){rides[j].board+=delta;rides[j].alight+=delta;}
            }
        }
    }
}
