using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Immutable survey data is shared by the streaming jobs. Time-dependent
    // fields are only touched on the main thread, never by the mesh builders.
    internal sealed partial class DistrictLife
    {
        internal struct Rule {internal int way,section,limit,lanes,allowed;}
        internal struct Spot {internal Vector3 p;internal int kind,cap;}
        internal sealed class Profile {
            internal Vector3 p,to;
            internal int id;
            internal ushort[] values;
        }
        readonly int city;
        readonly MappedStreets graph;
        internal bool AccessOnly(Vector3 p)=>graph.accessMouths.Contains(MappedStreets.Node(p));
        internal bool ExitOnly(Vector3 p)=>graph.inboundBlocked.Contains(MappedStreets.Node(p));
        readonly Dictionary<int,List<int>> turns=new();
        readonly List<(Vector3 p,byte[] mask)> hours=new();
        internal readonly List<Spot>[] props=new List<Spot>[RealRegion.Chunks];
        internal readonly List<Profile> samples=new();
        internal readonly List<Vector3> construction=new();
        readonly HashSet<int> signals=new();
        internal readonly Rule[] rules;
        internal readonly byte[] dem,jobs,seasons;
        internal readonly Dictionary<int,int> congestion=new();
        internal int matched,open,sites,parks,limitCount,lanesCount;
        internal float scale;
        internal static int Cell(Vector3 p)=>Clamp((int)((p.x+8)/64),0,127)+128*Clamp((int)((p.z+8)/64),0,127);
        internal int Businesses=>hours.Count;
        internal int Restrictions=>turns.Count;
        internal int Signals=>signals.Count;
        internal float Work(Vector3 p)=>jobs[Cell(p)]/255f;
        internal float Green(Vector3 p,float year){
            float t=Repeat(year*4-.155f,4);
            int q=(int)t,c=Cell(p);
            return Lerp(seasons[q*16384+c],seasons[((q+1)%4)*16384+c],t-q)/255f;
        }
        internal float Height(Vector3 p)=>Height(dem,p);
        internal static float Height(byte[] dem,Vector3 p){
            float x=(p.x+8)/32-.5f,z=(p.z+8)/32-.5f;
            if(x<0||x>=255||z<0||z>=255)return 0;
            int j=((int)x+256*(int)z)*2;
            int V(int k)=>dem[k]+256*dem[k+1];
            return .01f*Lerp(Lerp(V(j),V(j+2),x-(int)x),Lerp(V(j+512),V(j+514),x-(int)x),z-(int)z);
        }
        internal Vector3 Raised(Vector3 p){p.y+=Height(p)*scale-CutDepth(p);return p;}
        internal readonly string surveyFolder;
        internal void WriteCoachRules(BinaryWriter writer){
            foreach(var rule in rules){writer.Write(rule.way);writer.Write(rule.allowed);}
            foreach(var pair in turns){
                writer.Write(pair.Key);writer.Write(pair.Value.Count);
                foreach(int turn in pair.Value)writer.Write(turn);
            }
        }
        internal DistrictLife(string seed,string root,RealRegion region,byte[] lights){
            surveyFolder=seed;
            city=region.world;
            graph=MappedStreets.For(region);
            heavy=new HeavyRoads(region,this,graph);
            footprints=new Footprints(region);CheckClearances();CheckEntrances(region);
            rules=new Rule[graph.spans.Length];
            bool changes=false,extended=false;
            BinaryReader Open(string key,string magic,bool zipped=false){
                string name=key+city+".bin",path=Path.Combine(root,name);
                string shipped=Path.Combine(seed,name);
                if(key=="Life"&&File.Exists(path)&&File.Exists(shipped)){
                    using var file=File.OpenRead(path);
                    using var probe=new BinaryReader(new GZipStream(file,CompressionMode.Decompress));
                    if(new string(probe.ReadChars(4))!="LIF4"){legacy=true;path=shipped;}
                }
                var raw=File.ReadAllBytes(File.Exists(path)?path:shipped);
                var stream=new MemoryStream(raw);
                var r=new BinaryReader(zipped?(Stream)new GZipStream(stream,CompressionMode.Decompress):stream);
                string header=new string(r.ReadChars(4));
                if(key=="Life"&&(header=="LIF4"||header=="LIF3"))changes=extended=true;
                else if(key=="Life"&&header=="LIF2")changes=true;
                else if(header!=magic)throw new InvalidDataException(name);
                return r;
            }
            using(var r=Open("Relief","RLF1")){jobs=r.ReadBytes(16384);dem=r.ReadBytes(131072);}
            using(var r=Open("Season","SAT1")){r.ReadBytes(16384).CopyTo(lights,0);seasons=r.ReadBytes(65536);}
            if(dem.Length!=131072||seasons.Length!=65536)throw new InvalidDataException("Terrain size");
            var scores=new float[rules.Length];
            Array.Fill(scores,48);
            using(var r=Open("Life","LIF1",true)){
                for(int i=r.ReadInt32();i>0;i--){
                    var road=new Rule{way=r.ReadInt32(),limit=r.ReadByte(),lanes=r.ReadByte(),allowed=r.ReadSByte()};
                    int n=r.ReadInt32();
                    Vector3 a=Point(r);
                    for(int j=1;j<n;j++){var b=Point(r);Match(a,b,road,scores);a=b;}
                }
                for(int i=r.ReadInt32();i>0;i--){
                    int a=r.ReadInt32(),b=r.ReadInt32();
                    if(!turns.TryGetValue(a,out var list))turns[a]=list=new();
                    list.Add(b);
                }
                for(int i=r.ReadInt32();i>0;i--){
                    var s=new Spot{p=Point(r),kind=r.ReadByte(),cap=r.ReadUInt16()};
                    (props[RealRegion.Chunk(MappedStreets.TileAt(s.p))]??=new()).Add(s);
                    if(s.kind==10)signals.Add(MappedStreets.TileAt(s.p));
                    if(s.kind==17)construction.Add(s.p);
                    if(s.kind==16||s.kind==8)parks++;
                    sites++;
                }
                for(int i=r.ReadInt32();i>0;i--)hours.Add((Point(r),r.ReadBytes(42)));
                if(changes)ReadChanges(r);
                legacy|=!extended;
                if(extended)ReadActivity(r);
            }
            foreach(string key in new[]{"StreetLocal","Almanac","Access","Fronts","Locale","Runways"}){
                try{using var r=Open(key,"ACT1",true);ReadActivity(r);}
                catch(Exception ex){Debug.LogWarning(key+" · "+ex.Message);}
            }
            try{
                using var r=Open("Climate","ENV1",true);
                sceneDate=r.ReadInt32();
                var c=r.ReadBytes(262144);var h=r.ReadBytes(65536);
                if(h.Length==65536){cover=c;thermal=h;}
            }catch(Exception ex){Debug.LogWarning("Climate · "+ex.Message);}
            IndexActivity(region);
            IndexDetail(region);
            foreach(var road in rules){
                if(road.way>0)matched++;
                if(road.limit>0)limitCount++;
                if(road.lanes>0)lanesCount++;
            }
            if(city!=9&&city!=11){
                using var r=Open("Profile","PRF1");
                Array.Fill(scores,98);
                for(int i=r.ReadInt32();i>0;i--){
                    var row=new Profile{p=Point(r),id=r.ReadInt32(),to=Point(r)};
                    int n=r.ReadInt32();
                    if(n<0||n>480)throw new InvalidDataException("Bad local profile");
                    row.values=new ushort[n];
                    for(int j=0;j<n;j++)row.values[j]=r.ReadUInt16();
                    if(city==10)Match(row.p,row.to,new Rule{section=row.id},scores);
                    samples.Add(row);
                }
            }
            Prepare();
        }
        static Vector3 Point(BinaryReader b)=>new(b.ReadSingle(),0,b.ReadSingle());
        void Match(Vector3 a,Vector3 b,Rule road,float[] scores){
            float length=(b-a).magnitude;
            if(length<.1f||length>12000)return;
            var dir=(b-a)/length;
            for(float m=0;m<=length;m+=16){
                var p=a+m*dir;
                int x=RoundToInt(p.x/16),z=RoundToInt(p.z/16);
                for(int h=Max(0,z-2);h<=Min(Grid.N-1,z+2);h++)
                for(int u=Max(0,x-2);u<=Min(Grid.N-1,x+2);u++)
                for(int k=graph.streets[Grid.Index(u,h)];k>=0;k=graph.spans[k].link){
                    ref var s=ref graph.spans[k];
                    if(s.path||scores[k]<=0)continue;
                    float dot=Vector3.Dot(s.dir,dir);
                    if(Abs(dot)<.865f)continue;
                    Vector3 d=s.origin+s.dir*(s.length*.5f)-a;
                    d.y=0;
                    float score=(d-dir*Clamp(Vector3.Dot(d,dir),0,length)).sqrMagnitude+160*(1-Abs(dot));
                    if(score>=scores[k])continue;
                    scores[k]=score;
                    if(road.section!=0){rules[k].section=road.section;continue;}
                    rules[k]=road;
                    if(dot<0&&Abs(road.allowed)==1)rules[k].allowed*=-1;
                }
            }
        }
        internal bool Junction(Vector3 p){
            int c=MappedStreets.TileAt(p);
            for(int j=-1;j<=1;j++)for(int k=-1;k<=1;k++)if(signals.Contains(c+k+Grid.N*j))return true;
            return false;
        }
        internal int State(int e)=>congestion.TryGetValue(rules[e>>1].section,out int value)?value:0;
        internal bool Permitted(int e,int previous=-1)=>State(e)!=6&&LegalTurn(e,previous);
        internal bool LegalTurn(int e,int previous=-1){
            var r=rules[e>>1];
            if(r.allowed!=0&&r.allowed!=((e&1)==0?1:-1))return false;
            if(previous<0||r.way==0)return true;
            int from=rules[previous>>1].way;
            if(from==r.way||!turns.TryGetValue(from,out var restrictions))return true;
            bool only=false;
            foreach(int target in restrictions){
                if(target==r.way)return false;
                if(target==-r.way)return true;
                if(target<0)only=true;
            }
            return !only;
        }
        internal float Pace(int e,ParisArc arc,float pace){
            int limit=rules[e>>1].limit;
            float free=limit>0?limit/3.6f:5;
            float v=arc?.current.Valid==true?ParisFlow.Speed(arc):free*(limit>0?.81f:1);
            v*=State(e) switch {2=>.88f,3=>.66f,4=>.36f,5=>.13f,6=>0,_=>1};
            return Min(limit>0?free:50,pace*v*SurfacePace(e>>1));
        }
    }
}
