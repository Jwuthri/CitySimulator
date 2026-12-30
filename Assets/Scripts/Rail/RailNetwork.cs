using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    [Serializable]
    public sealed class RailLine
    {
        public int[] stops=Array.Empty<int>();
        public int minutes=8;
        public int elevated;
        public bool Elevated(int stop)=>(elevated&(1<<stop))!=0;
        public bool paused,started;
        public float phase;
        public float[] queue;
        public int[] manifest, served;
        public int fingerprint;
        [NonSerialized] public int Fleet, Metres, Cost, Waiting, Onboard, Riders, Boarded, Entering, Exiting;
        [NonSerialized] public bool Broken;
        public bool Active => !Broken && !paused && stops.Length>=2;

        internal RailLine Copy() => new RailLine{
            stops=(int[])stops.Clone(),minutes=minutes,elevated=elevated,paused=paused,started=started,phase=phase,
            queue=queue==null?null:(float[])queue.Clone(),
            manifest=manifest==null?null:(int[])manifest.Clone(),
            served=served==null?null:(int[])served.Clone(),fingerprint=fingerprint
        };
    }

    /// <summary>
    /// Metro lines can emerge from tunnels onto viaducts. Regional viaducts use street rights of way.
    /// The same sampled alignment drives the track, vehicles and trip view.
    /// </summary>
    public sealed partial class RailNetwork : IDisposable
    {
        public const int Modes=4, LineCount=8, MaxStops=16;
        public const int MetroPrice=1400, TrainPrice=2400;
        static readonly int[] Hues={0x13cbb3,0x9182ff,0xee617e,0x3388ed,0xf38b3b,0x397ece,0xcc5485,0x56ab56};
        static readonly int[] Step={N,1,-N,-1};
        public readonly RailLine[] Lines=new RailLine[LineCount];
        readonly RailPath[] paths=new RailPath[LineCount];
        readonly Tile[] tiles;
        readonly CitySim sim;
        readonly AlignmentSearch search;
        readonly RailPath trial=new RailPath();
        int lastIndex=-1,lastStop=-1;
        string lastProblem;
        int lastPrice;
        public static Color32 Color(int i,byte opacity=255) => Geo.C(Hues[i],opacity);
        public static string Name(int index)=> (index<Modes?"S":"R")+(index%Modes+1);
        public static int BasePrice(int index)=>index<Modes?MetroPrice:TrainPrice;

        public RailNetwork(CitySim sim,Material material,bool starter,RailLine[] saved=null)
        {
            this.sim=sim;tiles=sim.Tiles;
            search=new AlignmentSearch(tiles);
            for(int i=0;i<LineCount;i++) paths[i]=new RailPath();
            if(material!=null)InitModels(material);
            Import(saved);
            if(saved==null && starter)Seed();
            Refresh();
            sim.Attaching=true;
        }

        void Import(RailLine[] saved)
        {
            for(int i=0;i<LineCount;i++)
            {
                var s=saved!=null && saved.Length>i?saved[i]:null;
                if(s?.stops==null || s.stops.Length>MaxStops)
                    s=new RailLine{minutes=i<Modes?6:12};
                bool valid=true;
                for(int j=0;j<s.stops.Length;j++)
                    if((uint)s.stops[j]>=Count || Array.IndexOf(s.stops,s.stops[j])!=j)valid=false;
                Lines[i]=valid?s.Copy():new RailLine();
                Lines[i].minutes=Clamp(Lines[i].minutes,3,30);
            }
        }

        public RailLine[] Snapshot()
        {
            var saved=new RailLine[LineCount];
            for(int i=0;i<LineCount;i++)saved[i]=Lines[i].Copy();
            return saved;
        }

        public void Restore(RailLine[] snapshot)
        {
            Import(snapshot);
            Refresh();
        }

        // Elevated line supports straddle the travel lanes at curb height.
        // Preserve this clearance even while passenger service is paused.
        readonly HashSet<int> railClearance=new HashSet<int>();
        internal bool BlocksCurb(int tile)=>railClearance.Contains(tile);
        internal bool Overhead(int tile){
            for(int i=0;i<Modes;i++)if(paths[i].profile?.overhead.Contains(tile)==true)return true;
            return false;
        }

        MetroProfile Profile(RailPath path,int count,int mask)
        {
            var platforms=new float[count];
            for(int j=0;j<count;j++)platforms[j]=TrainCenter(path,count,true,path.station[j]);
            return new MetroProfile(sim,mask,platforms,path.nodes,path.metres);
        }

        internal bool Fits(int index,int mask)
        {
            int n=Lines[index].stops.Length;
            return mask==0||n<2||!Lines[index].Broken&&Profile(paths[index],n,mask).Mask==mask;
        }

        public void Refresh()
        {
            railClearance.Clear();
            for(int id=0;id<tiles.Length;id++)tiles[id].metroWorks&=0x13;
            var metros=new int[Modes][];
            var trains=new int[Modes][];
            int[] minutes=new int[LineCount];
            int total=0;
            for(int i=0;i<LineCount;i++)
            {
                var line=Lines[i];
                line.Broken=!Build(paths[i],i,line.stops);
                line.Metres=line.Broken?0:RoundToInt(paths[i].Length);
                Schedule(i);
                if(i<Modes){
                    line.elevated&=(1<<line.stops.Length)-1;
                    var path=paths[i];
                    path.profile=null;
                    if(!line.Broken && line.stops.Length>=2){
                        path.profile=Profile(path,line.stops.Length,line.elevated);
                        line.elevated=path.profile.Mask;
                        path.profile.Publish(tiles,2);
                    }
                    foreach(int stop in line.stops)railClearance.Add(stop);
                }else if(!line.Broken&&line.stops.Length>=2){
                    foreach(int tile in paths[i].cells)railClearance.Add(tile);
                }
                if(line.Active)
                {
                    minutes[i]=line.minutes;
                    total+=line.Cost;
                }
                var service=line.Active?line.stops:Array.Empty<int>();
                if(i<Modes)metros[i]=service; else trains[i-Modes]=service;
                if(street!=null){
                    RebuildModel(i);
                    if(i<Modes&&paths[i].profile!=null)railClearance.UnionWith(paths[i].profile.overhead);
                }
            }
            sim.SetRailServices(metros,trains,total,minutes);
            lastIndex=lastStop=-1;
            previewReady=false;
        }

        public bool IsStation(int line,int id)=>Array.IndexOf(Lines[line].stops,id)>=0;
        public bool Suitable(int id) => (uint)id<Count && tiles[id].kind==Kind.Road &&
            tiles[id].land==Land.Plain && !Bay.Protected(id);

        // Cache the candidate alignment so pointer hover, tooltips and clicks
        // agree about geometry and price even on a large road graph.
        public string Check(int lineIndex,int tile,out int price)
        {
            if(lastIndex!=lineIndex || lastStop!=tile)
            {
                lastIndex=lineIndex;lastStop=tile;previewReady=false;
                trial.Clear();
                lastProblem=Inspect(lineIndex,tile,out lastPrice);
            }
            price=lastPrice;
            return lastProblem;
        }

        string Inspect(int index,int tile,out int price)
        {
            price=0;
            var line=Lines[index];
            if(IsStation(index,tile))return null;
            if(!Suitable(tile))return "Choose a street on dry land";
            if(tiles[tile].furniture!=0)return "Move the individual sidewalk items first";
            if(line.Broken)return "Repair the missing street or remove the station";
            if(line.stops.Length>=MaxStops)return "This line has 16 stations";
            var point=Point(tile);
            foreach(int stop in line.stops)
                if((Point(stop)-point).sqrMagnitude<48*48)return "Leave at least three lots between stations";
            int[] next=Append(line.stops,tile);
            if(!Build(trial,index,next))return index<Modes?"Move the station farther along the line":
                "Choose a connected street with a clear route";
            int mask=MetroProfile.Append(line.elevated,line.stops.Length);
            if(index<Modes&&mask!=0&&Profile(trial,next.Length,mask).Mask!=mask)return MetroProfile.Obstructed;
            price=BasePrice(index)+Max(0,RoundToInt(trial.Length)-line.Metres)*(index<Modes?3:5);
            return null;
        }

        static int[] Append(int[] stops,int tile)
        {
            var result=new int[stops.Length+1];
            stops.CopyTo(result,0);result[stops.Length]=tile;
            return result;
        }

        public string Change(int i,int tile,out int price)
        {
            string err=Check(i,tile,out price);
            if(err!=null)return err;
            int[] old=Lines[i].stops;
            int j=Array.IndexOf(old,tile);
            if(j<0){
                Lines[i].elevated=MetroProfile.Append(Lines[i].elevated,old.Length);
                Lines[i].stops=Append(old,tile);
            }
            else
            {
                int[] next=new int[old.Length-1];
                Array.Copy(old,next,j);
                Array.Copy(old,j+1,next,j,next.Length-j);
                int mask=MetroProfile.Remove(Lines[i].elevated,j);
                if(i<Modes&&mask!=0&&next.Length>=2&&Build(trial,i,next)&&Profile(trial,next.Length,mask).Mask!=mask)
                    return MetroProfile.Obstructed;
                Lines[i].elevated=mask;
                Lines[i].stops=next;
            }
            Refresh();
            return null;
        }

        public void Clear(int index)
        {
            Lines[index]=new RailLine{minutes=index<Modes?6:12};
            Refresh();
        }
        public Vector3 Station(int line,int j)
        {
            var path=paths[line];
            if(path.nodes.Count==0 || Lines[line].Broken)return Point(Lines[line].stops[j]);
            return path.At(path.station[j],out _);
        }

        public bool Trace(int line,int board,int alight,List<Vector3> output)
        {
            if((uint)line>=LineCount || !Lines[line].Active)return false;
            int a=Array.IndexOf(Lines[line].stops,board),b=Array.IndexOf(Lines[line].stops,alight);
            if(a<0 || b<0 || a==b)return false;
            var path=paths[line];
            int start=path.nodeAtStop[a],end=path.nodeAtStop[b],step=start<end?1:-1;
            for(int j=start;;j+=step)
            {
                output.Add(path.nodes[j]+Vector3.up*(line<Modes?.6f:DeckHeight+.5f));
                if(j==end) break;
            }
            return true;
        }

        Vector3 Point(int tile)=>Curves.Center(tiles,tile);
        static int Direction(int delta)=>delta==N?0:delta==1?1:delta==-N?2:3;

        bool Build(RailPath path,int line,int[] stops)
        {
            path.Clear();
            int n=stops.Length;
            if(n==0)return true;
            for(int j=0;j<n;j++)if(!Suitable(stops[j]))return false;
            if(n==1){path.Add(Point(stops[0]));path.Stop(0);return true;}
            if(line<Modes)
            {
                path.Add(Point(stops[0]));
                path.Stop(0);
                for(int j=1;j<n;j++)
                {
                    Vector3 a=Point(stops[j-1]),b=Point(stops[j]);
                    float distance=(b-a).magnitude;
                    if(distance<32)return false;
                    Vector3 begin=j==1?b-a:b-Point(stops[j-2]);
                    Vector3 end=j==n-1?b-a:Point(stops[j+1])-a;
                    Vector3 c=a+begin.normalized*(distance*.28f);
                    Vector3 d=b-end.normalized*(distance*.28f);
                    int steps=Clamp(CeilToInt(distance/7),8,400);
                    for(int s=1;s<=steps;s++)
                    {
                        float t=s/(float)steps,v=1-t;
                        path.Add(a*(v*v*v)+c*(3*v*v*t)+d*(3*v*t*t)+b*(t*t*t));
                    }
                    path.Stop(j);
                }
                return true;
            }
            path.cells.Add(stops[0]);
            for(int j=1;j<n;j++)
            {
                if(!search.Connect(stops[j-1],stops[j],path.cells) || path.cells.Count>1350)return false;
                path.cellAtStop[j]=path.cells.Count-1;
            }
            if(RealRegion.Active)return MappedViaduct(path,n);
            int station=0;
            for(int j=0;j<path.cells.Count;j++)
            {
                int tile=path.cells[j];
                int incoming=Direction(j==0?path.cells[1]-tile:tile-path.cells[j-1]);
                int outgoing=j+1==path.cells.Count?incoming:Direction(path.cells[j+1]-tile);
                int pieces=incoming!=outgoing || Curves.Curved(tiles[tile])?6:2;
                int first=j==0?pieces/2:0,last=j==path.cells.Count-1?pieces/2:pieces;
                for(int s=first;s<=last;s++)
                {
                    Curves.Sample(tiles,tile,incoming,outgoing,s/(float)pieces,0,out var p,out _);
                    path.Add(p);
                    if(s==pieces/2 && station<n && j==path.cellAtStop[station])path.Stop(station++);
                }
            }
            return station==n;
        }

        // Imported streets need their measured centerline rather than the
        // grid's cardinal turns. Smooth the intermediate waypoints, anchoring
        // all platforms to their actual mapped street coordinates.
        readonly List<Vector3> controls=new List<Vector3>();
        bool MappedViaduct(RailPath path,int n)
        {
            controls.Clear();
            int count=path.cells.Count;
            int station=0;
            for(int j=0;j<count;j++)
            {
                Vector3 p=Point(path.cells[j]);
                if(station<n && path.cellAtStop[station]==j)station++;
                else if(j>0 && j+1<count)
                {
                    Vector3 a=Point(path.cells[j-1]),b=Point(path.cells[j+1]);
                    p=p*.4f+(a+b)*.3f;
                }
                controls.Add(p);
            }
            station=1;
            path.Add(controls[0]);path.Stop(0);
            for(int j=1;j<count;j++)
            {
                Vector3 a=controls[j-1],b=controls[j];
                float length=(b-a).magnitude;
                Vector3 c=a+(b-controls[Max(0,j-2)]).normalized*(length*.32f);
                Vector3 d=b-(controls[Min(count-1,j+1)]-a).normalized*(length*.32f);
                int pieces=Clamp(CeilToInt(length/5f),2,12);
                for(int k=1;k<=pieces;k++)
                {
                    float t=k/(float)pieces,u=1-t;
                    path.Add(a*(u*u*u)+c*(3*u*u*t)+d*(3*u*t*t)+b*(t*t*t));
                }
                if(station<n && j==path.cellAtStop[station])path.Stop(station++);
            }
            return station==n && path.Length>=32;
        }

        sealed class RailPath
        {
            internal MetroProfile profile;
            internal readonly List<Vector3> nodes=new List<Vector3>(256);
            internal readonly List<float> metres=new List<float>(256);
            internal readonly List<int> cells=new List<int>(256);
            internal readonly int[] cellAtStop=new int[MaxStops],nodeAtStop=new int[MaxStops];
            internal readonly float[] station=new float[MaxStops];
            internal float Length=>metres.Count==0?0:metres[metres.Count-1];
            internal void Clear(){nodes.Clear();metres.Clear();cells.Clear();}
            internal void Add(Vector3 p)
            {
                p.y=0;int j=nodes.Count;
                float distance=j==0?0:(p-nodes[j-1]).magnitude;
                if(j>0 && distance<.012f)return;
                metres.Add(Length+distance);nodes.Add(p);
            }
            internal void Stop(int j){station[j]=Length;nodeAtStop[j]=nodes.Count-1;}
            internal Vector3 At(float d,out Vector3 direction)
            {
                if(nodes.Count==1){direction=Vector3.forward;return nodes[0];}
                int i=metres.BinarySearch(d);
                i=Clamp(i>=0?i:~i,1,nodes.Count-1);
                direction=(nodes[i]-nodes[i-1]).normalized;
                return nodes[i-1]+direction*(d-metres[i-1]);
            }
        }
    }
}
