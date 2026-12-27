using System;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    /// <summary>
    /// Bounded, local visual traffic for imported streets. Simulation demand
    /// stays on lots. Vehicle positions and headings stay on directed edges.
    /// </summary>
    internal sealed class MappedFlow
    {
        struct Agent
        {
            internal int previous,edge,next,model,link;
            internal float d,lane,speed,wait,gait;
            internal Vector3 p,heading;
            internal bool live;
        }

        const int CarCount=384,FootCount=480,SampleCount=6144;
        readonly MappedStreets graph;
        readonly Tile[] tiles;
        readonly Agent[] agents=new Agent[CarCount+FootCount];
        readonly int[] roadSamples=new int[SampleCount],footSamples=new int[SampleCount];
        readonly int[] heads=new int[16384];
        readonly int[] touched=new int[CarCount];
        int occupied,roadCount,footCount,cars,walkers;
        int focusX=-500,focusZ=-500,extent;
        float refresh;
        uint seed=372911;
        bool[] buses;

        internal MappedFlow(Tile[] map)
        {
            graph=MappedStreets.For(RealRegion.Current);
            tiles=map;
        }
        internal void Changed(){refresh=0;}
        int Random(int n)
        {
            seed=Geo.Hash(seed+9341u);
            return (int)(seed%(uint)n);
        }
        float Uniform()=>Random(10000)*.0001f;

        void Gather(Vector3 focus,int radius)
        {
            int x=focusX=RoundToInt(focus.x/16),z=focusZ=RoundToInt(focus.z/16);
            refresh=2;extent=radius;
            roadCount=footCount=0;
            float capacity=0,footfall=0;
            // Sample in proportion to visible street length. Pieces are no
            // longer than 20 m, so a narrow side street gets a fair share.
            for(int v=Max(0,z-radius);v<=Min(Grid.N-1,z+radius);v++)
            for(int u=Max(0,x-radius);u<=Min(Grid.N-1,x+radius);u++)
            {
                int tile=Grid.Index(u,v);
                if(!tiles[tile].mapped && tiles[tile].kind!=Kind.Empty)continue;
                for(int i=graph.streets[tile];i>=0;i=graph.spans[i].link)
                {
                    ref var s=ref graph.spans[i];
                    if(!s.path)
                    {
                        float traffic=Clamp01(tiles[tile].traffic*.01f);
                        capacity+=s.length*(.042f+traffic*.027f)*(s.half<2.6f?.86f:1.2f);
                        if(s.length>4.4f && roadCount<SampleCount)roadSamples[roadCount++]=i;
                    }
                    if(s.path || s.sidewalk)
                    {
                        footfall+=s.length*(s.path?.066f:.058f);
                        if(s.length>2 && footCount<SampleCount)footSamples[footCount++]=i;
                    }
                }
            }
            cars=Min(CarCount,RoundToInt(capacity));
            walkers=Min(FootCount,RoundToInt(footfall));
        }

        int Choose(int edge,bool walk)
        {
            Vector3 forward=graph.Dir(edge);
            bool path=graph.spans[edge>>1].path;
            int best=-1;float rank=-100;
            for(int j=graph.first[edge];j>=0;j=graph.next[j])
            {
                if((j^1)==edge)continue;
                ref var candidate=ref graph.spans[j>>1];
                if(walk)
                {
                    if(path!=candidate.path || !path&&!candidate.sidewalk)continue;
                }
                else if(!graph.CanDrive(j))continue;
                float dot=Vector3.Dot(forward,graph.Dir(j));
                if(dot<(walk?(path?-.65f:.68f):-.28f))continue;
                float score=dot*.63f+Uniform();
                if(score<=rank)continue;
                rank=score;best=j;
            }
            return best;
        }

        // A small hash grid only stores live cars. A perpendicular crossing
        // yields at the junction; opposite lanes can pass each other.
        static int Bucket(int x,int z)=>((x*761)^(z*2309))&16383;
        bool Blocked(Vector3 p,Vector3 dir,int slot)
        {
            int x=FloorToInt(p.x/10),z=FloorToInt(p.z/10);
            for(int v=z-1;v<=z+1;v++)
            for(int u=x-1;u<=x+1;u++)
            for(int id=heads[Bucket(u,v)]-1;id>=0;id=agents[id].link)
            {
                if(id==slot)continue;
                ref Agent other=ref agents[id];
                if(!other.live)continue;
                Vector3 delta=p-other.p;
                if(delta.sqrMagnitude>5.65f*5.65f)continue;
                float across=Abs(delta.x*dir.z-delta.z*dir.x);
                if(across>2.21f && Abs(Vector3.Dot(other.heading,dir))>.91f)continue;
                return true;
            }
            if(buses==null)return false;
            int k=MappedStreets.TileAt(p)*4;
            int d=Abs(dir.z)>Abs(dir.x)?(dir.z>0?0:2):(dir.x>0?1:3);
            return buses[k+d];
        }

        void Register(int index)
        {
            ref Agent a=ref agents[index];
            int key=Bucket(FloorToInt(a.p.x/10),FloorToInt(a.p.z/10));
            if(heads[key]==0)touched[occupied++]=key;
            a.link=heads[key]-1;
            heads[key]=index+1;
        }

        bool Spawn(ref Agent a,bool walk,int slot)
        {
            int samples=walk?footCount:roadCount;
            if(samples==0)return false;
            int[] pool=walk?footSamples:roadSamples;
            for(int tries=0;tries<5;tries++)
            {
                int index=pool[Random(samples)];
                ref var s=ref graph.spans[index];
                if(s.length<Uniform()*15)continue;
                int edge=index*2+Random(2);
                if(!walk && !graph.CanDrive(edge))edge^=1;
                int next=Choose(edge,walk);
                float d=s.length*(.11f+Uniform()*.77f);
                if(!walk && next<0 && s.length-d<4)continue;
                float lane=Uniform()*2-1;
                graph.Sample(-1,edge,next,d,walk,lane,out Vector3 p,out Vector3 forward);
                if(!walk && Blocked(p,forward,slot))continue;
                a=new Agent{
                    live=true,edge=edge,previous=-1,next=next,d=d,lane=lane,p=p,heading=forward,
                    speed=walk?1.06f+Uniform()*.73f:6.9f+Uniform()*3.62f,gait=Uniform()*2,
                    model=walk?TransitModels.Pedestrian+2*Random(4):Random(TransitModels.Pedestrian)
                };
                return true;
            }
            return false;
        }

        void Move(ref Agent a,bool walk,float dt,int slot)
        {
            float travel=a.speed*dt;
            if(!walk)
            {
                int tile=MappedStreets.TileAt(a.p);
                travel*=1-.0056f*tiles[tile].traffic;
                if(a.next>=0 && Vector3.Dot(graph.Dir(a.edge),graph.Dir(a.next))<.81f &&
                   graph.spans[a.edge>>1].length-a.d<6)travel*=.66f;
            }
            Agent proposed=a;
            proposed.d+=travel;
            for(int j=0;j<24;j++)
            {
                float length=graph.spans[proposed.edge>>1].length;
                if(proposed.next<0 && proposed.d>length-(walk?.2f:2.3f)){a.live=false;return;}
                if(proposed.d<length)break;
                proposed.d-=length;
                proposed.previous=proposed.edge;proposed.edge=proposed.next;
                proposed.next=Choose(proposed.edge,walk);
            }
            graph.Sample(proposed.previous,proposed.edge,proposed.next,proposed.d,walk,a.lane,out proposed.p,out proposed.heading);
            if(!walk && Blocked(proposed.p,proposed.heading,slot))
            {
                a.wait+=dt;
                if(a.wait>6.7f)a.live=false;
                return;
            }
            proposed.gait=(a.gait+travel*1.6f)%2;
            proposed.wait=0;
            a=proposed;
        }

        internal void Tick(Transit sink,Vector3 focus,float dt,bool[] busLanes,int spareCars,int spareWalkers)
        {
            buses=busLanes;
            // Spread the same bounded pool over a wider shot at skyline zoom.
            int radius=sink.ViewHeight>450 ? 33:sink.ViewHeight>210 ? 23:14;
            float outer=radius*24+16;
            if((refresh-=dt)<=0 || radius!=extent || Abs(focusX*16-focus.x)>55 || Abs(focusZ*16-focus.z)>55)
                Gather(focus,radius);
            for(int j=0;j<occupied;j++)heads[touched[j]]=0;
            occupied=0;
            int carLimit=Min(cars,spareCars),footLimit=Min(walkers,spareWalkers);
            for(int i=0;i<carLimit;i++)if(agents[i].live)
            {
                if((agents[i].p-focus).sqrMagnitude>outer*outer)agents[i].live=false;
                else Register(i);
            }
            for(int i=0;i<agents.Length;i++)
            {
                ref Agent a=ref agents[i];
                bool walk=i>=CarCount;
                if(walk && a.live && (a.p-focus).sqrMagnitude>outer*outer)a.live=false;
                if(walk?i-CarCount>=footLimit:i>=carLimit)
                {
                    a.live=false;
                    continue;
                }
                if(!a.live)
                {
                    if(!Spawn(ref a,walk,i))continue;
                    if(!walk)Register(i);
                }
                else if(dt>0)Move(ref a,walk,dt,i);
                if(!a.live)continue;
                Vector3 p=a.p;
                if(walk)p.y+=.032f*Abs(Sin(a.gait*PI));
                sink.Submit(a.model+(walk?(int)a.gait:0),p,a.heading);
            }
        }
    }
}
