using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    // One depth field for driving, walking and the street mesh. A span is
    // at most 20 m long. Paths and elevated roads have no assigned pond.
    internal sealed class StreetFlood : IDisposable
    {
        internal const float Closed=.12f, Crossing=.08f;
        readonly MappedStreets map;
        readonly StormFlow model;
        readonly float[] water,previous;
        readonly List<Vector3> vertices=new();
        readonly List<Vector4> profile=new();
        readonly List<int> indices=new();
        readonly Vector4[] wakes=new Vector4[8];
        int wakeCount;
        Vector3 center,anchor;
        float changed;
        Mesh mesh;
        Material material;
        StormFlow.Frame frame;
        bool dirty;
        internal int cars,walkers,stopped,waiting,patches;
        internal int Wakes=>wakeCount;
        float rain;
        internal float Rain=>Clamp01(rain/18);
        readonly Tile[] built;
        readonly List<int> streets=new();
        internal StreetFlood(StormFlow model,MappedStreets map){
            this.model=model;this.map=map;
            water=new float[map.spans.Length];previous=new float[water.Length];
        }
        internal StreetFlood(Tile[] tiles){
            built=tiles;
            water=new float[Grid.Count];previous=new float[Grid.Count];
        }
        internal void Focus(Vector3 at){center=at;wakeCount=0;}
        internal void GridWater(Dictionary<int,float> depths,float rate){
            foreach(int id in streets){previous[id]=depths.ContainsKey(id)?water[id]:0;water[id]=0;}
            streets.Clear();
            foreach(var pair in depths){
                water[pair.Key]=pair.Value;streets.Add(pair.Key);
            }
            rain=rate;dirty=true;changed=Time.unscaledTime;
        }
        internal float Depth(int edge)=>water[edge>>1];
        internal void Begin(StormFlow.Frame sample,Vector3 at,bool advance=false){
            center=at;cars=walkers=stopped=waiting=wakeCount=0;
            if(sample==frame&&!advance)return;
            rain=sample.rain;
            Array.Copy(water,previous,water.Length);
            foreach(ref readonly var road in model.roads.AsSpan())
                water[road.span]=Max(0,sample.depth[road.basin]-road.sill);
            if(frame==null)Array.Copy(water,previous,water.Length);
            frame=sample;changed=Time.unscaledTime;dirty=true;
        }

        // Separate footpaths sometimes cross the same road without sharing
        // a graph node. Test the pavement footprint, never the nearest pipe.
        internal float At(Vector3 p){
            int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16);
            float depth=0;
            for(int v=Max(0,z-1);v<=Min(Grid.N-1,z+1);v++)
            for(int u=Max(0,x-1);u<=Min(Grid.N-1,x+1);u++)
            for(int id=map.streets[Grid.Index(u,v)];id>=0;id=map.spans[id].link){
                if(water[id]<=depth)continue;
                var s=built==null?map.spans[id]:BuiltSpan(id);
                var delta=p-s.origin;
                float d=Vector3.Dot(delta,s.dir);
                if(d>=0&&d<=s.length&&Abs(Vector3.Dot(delta,MappedStreets.Right(s.dir)))<=s.half)
                    depth=water[id];
            }
            return depth;
        }
        internal void Wake(Vector3 p,Vector3 forward,float speed){
            if(speed<.25f||wakeCount==wakes.Length||(p-center).sqrMagnitude>45*45)return;
            float strength=Clamp(speed*.32f,.24f,1);
            wakes[wakeCount++]=new Vector4(p.x,p.z,forward.x*strength,forward.z*strength);
        }

        // Blend the last few metres of neighbouring spans. At a dry end
        // the water tapers down to the asphalt instead of a vertical step.
        float End(int edge,float[] heights){
            float value=heights[edge>>1];
            if(value<=0)return 0;
            float next=0;
            for(int k=map.first[edge];k>=0;k=map.next[k]){
                if((k>>1)==(edge>>1))continue;
                next=Max(next,heights[k>>1]);
            }
            return next>0?(value+next)*.5f:0;
        }
        void Patch(int id){
            var s=built==null?map.spans[id]:BuiltSpan(id);
            float h=water[id],old=previous[id];
            var side=MappedStreets.Right(s.dir);
            float taper=Min(s.length*.32f,2.6f);
            // A narrow shoulder turns down at each curb. Interior rows carry
            // real elevations above the road and follow the live relief shader.
            for(int row=0;row<=4;row++){
                float d=row switch{0=>0,1=>taper,2=>s.length*.5f,3=>s.length-taper,_=>s.length};
                int edge=id*2+(row==0?1:0);
                bool end=row==0||row==4;
                float a=end?Edge(previous):old,b=end?Edge(water):h;
                float Edge(float[] field){
                    if(built==null)return End(edge,field);
                    int next=id+(row==0?-1:1)*(s.dir.z>.5f?Grid.N:1);
                    return (uint)next<field.Length&&field[next]>0?(field[id]+field[next])*.5f:0;
                }
                var p=s.origin+s.dir*d;p.y=s.y;
                for(int col=0;col<=4;col++){
                    float lateral=col switch{0=>-1,1=>-.91f,2=>0,3=>.91f,_=>1};
                    int i=vertices.Count;
                    vertices.Add(p+side*(lateral*s.half));
                    profile.Add(new Vector4(a,b,lateral,col==0||col==4?0:1));
                    if(row==0||col==0)continue;
                    indices.Add(i-6);indices.Add(i-1);indices.Add(i);
                    indices.Add(i-6);indices.Add(i);indices.Add(i-5);
                }
            }
        }
        MappedStreets.Span BuiltSpan(int id){
            int x=id%Grid.N,z=id/Grid.N;
            int mask=Streets.Links(built,x,z);
            Vector3 dir=(mask&5)==0?Vector3.right:Vector3.forward;
            return new MappedStreets.Span{origin=Curves.Center(built,id)-dir*8,dir=dir,length=16,
                half=Min(built[id].RoadWidth*.48f,Streets.Intersection(mask)?7.4f:3.6f),y=Streets.Surface};
        }
        void Build(){
            if(!mesh){
                mesh=new Mesh{name="Street flood",indexFormat=IndexFormat.UInt32};
                mesh.MarkDynamic();
                material=new Material(Resources.Load<Shader>("StreetFlood"));
            }
            anchor=center;dirty=false;
            vertices.Clear();profile.Clear();indices.Clear();patches=0;
            if(built!=null){
                foreach(int id in streets){
                    if(water[id]<.004f||(Curves.Center(built,id)-center).sqrMagnitude>550*550)continue;
                    Patch(id);patches++;
                }
            }else foreach(ref readonly var road in model.roads.AsSpan()){
                if(Max(water[road.span],previous[road.span])<.004f||(road.Center-center).sqrMagnitude>550*550)continue;
                Patch(road.span);patches++;
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetUVs(0,profile);mesh.SetTriangles(indices,0);
            var bounds=mesh.bounds;bounds.Expand(220);mesh.bounds=bounds;
        }
        internal void Draw(Camera cam,float distance){
            if(distance>420)return;
            if(dirty||!mesh||(anchor-center).sqrMagnitude>55*55)Build();
            if(patches==0)return;
            material.SetFloat("_Rise",SmoothStep(0,1,(Time.unscaledTime-changed)/.46f));
            material.SetFloat("_Rain",Rain);
            material.SetInt("_WakeCount",wakeCount);
            material.SetVectorArray("_Wakes",wakes);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,material,0,cam,0,null,ShadowCastingMode.Off,false);
        }
        public void Dispose(){
            if(mesh)UnityEngine.Object.Destroy(mesh);
            if(material)UnityEngine.Object.Destroy(material);
        }
    }
}
