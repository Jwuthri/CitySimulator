using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;

namespace Haven
{
    // ParisUtilities.bin is built by Tools/Maps/paris_utilities.py. Each
    // segment is oriented from supply to demand. Base loads are annual
    // averages. A zero means no modelled withdrawal on this route.
    internal sealed class ParisUtilities : IDisposable
    {
        internal enum Route : byte { Low,Medium,Link,Pipe,Ring,Aqueduct }
        internal struct Segment
        {
            internal Route kind;
            internal Vector3 a,b;
            internal float load,metres;
            internal bool Water=>kind>=Route.Pipe;
            internal string Label=>kind switch{
                Route.Low=>"Enedis  ·  Low voltage",
                Route.Medium=>"Enedis  ·  Medium voltage",
                Route.Link=>"Inferred cable link",
                Route.Ring=>"Ceinture intérieure  ·  Corridor",
                Route.Aqueduct=>"Mapped aqueduct",
                _=>"Inferred water pipe"
            };
            internal Vector3 Nearest(Vector3 p){
                var d=b-a;
                return a+d*Clamp01(Vector3.Dot(p-a,d)/Max(.0001f,d.sqrMagnitude));
            }
        }
        internal struct Site
        {
            internal byte kind;
            internal Vector3 p;
            internal float load;
            internal string name;
            internal bool Water=>kind==0;
            internal string Label=>kind==0?name+" reservoir":kind==1?name+" substation":"Enedis transformer";
        }
        internal readonly Site[] sites;
        internal readonly float litres,kilowatts,regionalMW;
        internal bool coverage;
        internal int waterSite=-1,powerSite=-1;
        readonly Segment[] lines;
        readonly Dictionary<Vector2Int,List<int>> cells=new();
        static Vector3 Point(BinaryReader f)=>new(f.ReadSingle(),.8f,f.ReadSingle());
        static Vector2Int Cell(Vector3 p)=>new(FloorToInt(p.x/320),FloorToInt(p.z/320));
        internal ParisUtilities(string root){
            using var file=File.OpenRead(Path.Combine(root,"ParisUtilities.bin"));
            using var stream=new GZipStream(file,CompressionMode.Decompress);
            using var f=new BinaryReader(new BufferedStream(stream,65536));
            if(f.ReadUInt32()!=0x32305550)throw new InvalidDataException("Unknown utility map");
            litres=f.ReadSingle();kilowatts=f.ReadSingle();regionalMW=f.ReadSingle();
            int n=f.ReadInt32(),m=f.ReadInt32();
            if(n<1||n>50000||m<1||m>2000000||!(litres>0&&kilowatts>0&&regionalMW>0))
                throw new InvalidDataException("Invalid Paris utility totals");
            for(int i=0;i<powerDay.Length;i++){
                powerDay[i]=f.ReadSingle();
                if(!(powerDay[i]>0&&powerDay[i]<5))throw new InvalidDataException("Invalid RTE profile");
            }
            sites=new Site[n];lines=new Segment[m];
            for(int i=0;i<n;i++){
                sites[i]=new Site{kind=f.ReadByte(),p=Point(f),load=f.ReadSingle(),name=Encoding.UTF8.GetString(f.ReadBytes(f.ReadByte()))};
            }
            if(!Array.Exists(sites,s=>s.kind==0)||!Array.Exists(sites,s=>s.kind==1)||!Array.Exists(sites,s=>s.kind==2))
                throw new InvalidDataException("Missing Paris supply points");
            for(int i=0;i<m;i++){
                ref var line=ref lines[i];
                line.kind=(Route)f.ReadByte();line.a=Point(f);line.b=Point(f);line.load=f.ReadSingle();line.metres=f.ReadSingle();
                if(line.kind>Route.Aqueduct||!(line.load>=0))throw new InvalidDataException("Invalid Paris utility segment");
                // Index the full bounding box, including long aqueducts
                // and crossings whose midpoint can be in a different cell.
                var lo=Cell(Vector3.Min(line.a,line.b));var hi=Cell(Vector3.Max(line.a,line.b));
                for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                    var key=new Vector2Int(x,z);
                    if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<int>();
                    list.Add(i);
                }
            }
            BuildBlocks();
        }

        // Normalized hourly factors with periodic interpolation. Varying a
        // single multiplier per network keeps each branch in balance.
        static readonly float[] waterDay=Profile(.65f,.47f,.36f,.32f,.34f,.49f,.87f,1.47f,1.65f,1.35f,1.16f,1.11f,
            1.24f,1.16f,1.02f,.97f,.98f,1.07f,1.27f,1.48f,1.43f,1.24f,1.02f,.85f);
        // Regional half-hour averages from the 2025 RTE series.
        readonly float[] powerDay=new float[48];
        static float[] Profile(params float[] v){
            float sum=0;foreach(float w in v)sum+=w;
            for(int i=0;i<v.Length;i++)v[i]*=24/sum;
            return v;
        }
        internal float Factor(bool water,float hour){
            var curve=water?waterDay:powerDay;
            float h=Repeat(hour,24)*curve.Length/24;
            int i=FloorToInt(h)%curve.Length;
            return Lerp(curve[i],curve[(i+1)%curve.Length],h-i);
        }

        internal int Transformer(Vector3 p){
            int result=-1;
            float best=float.MaxValue;
            for(int i=0;i<sites.Length;i++){
                if(sites[i].kind!=2)continue;
                float gap=(sites[i].p-p).sqrMagnitude;
                if(gap<best){best=gap;result=i;}
            }
            return result;
        }
        internal Vector3 Nearby(Vector3 p,bool water,Route? kind=null){
            float best=float.MaxValue;
            var result=p;
            foreach(ref readonly var line in lines.AsSpan()){
                if(line.Water!=water||line.load<=0||line.kind==Route.Link||kind!=null&&line.kind!=kind)continue;
                var near=line.Nearest(p);
                float gap=(near-p).sqrMagnitude;
                if(gap<best){best=gap;result=near;}
            }
            return result;
        }
        internal (Vector3 center,float range) Section(Vector3 p){
            // Water routes are sparser. Find one first, then the nearest
            // powered branch, so that both fit inside the underground view.
            var pipe=Nearby(p,true);
            var cable=Nearby(pipe,false);
            float gap=Vector3.Distance(pipe,cable);
            if(gap>180)return (pipe,300);
            return ((pipe+cable)*.5f,Clamp(4*gap,225,720));
        }
        // The import is sorted by load. Keep this order inside each block
        // so stronger lines draw over service connections at intersections.
        struct Stroke { internal Vector4 endpoints,style; }
        struct Block { internal Bounds bounds; internal int offset,count; internal bool water; }
        readonly List<Block> blocks=new();
        readonly Plane[] planes=new Plane[6];
        Stroke[] strokes;
        GraphicsBuffer routes;
        MaterialPropertyBlock props;
        Material ink;
        int lastMode;
        internal int Count { get; private set; }
        internal int Total(bool water)=>water?waterCount:lines.Length-waterCount;
        int waterCount;

        void BuildBlocks(){
            var groups=new Dictionary<Vector3Int,List<int>>();
            for(int i=0;i<lines.Length;i++){
                ref var line=ref lines[i];
                var middle=(line.a+line.b)*.5f;
                var key=new Vector3Int(FloorToInt(middle.x/1024),FloorToInt(middle.z/1024),line.Water?1:0);
                if(!groups.TryGetValue(key,out var group))groups[key]=group=new List<int>();
                group.Add(i);
                if(line.Water)waterCount++;
            }
            strokes=new Stroke[lines.Length];
            int cursor=0;
            foreach(var group in groups.Values){
                ref var first=ref lines[group[0]];
                var bounds=new Bounds(first.a,Vector3.zero);
                int start=cursor;
                foreach(int index in group){
                    ref var line=ref lines[index];
                    bounds.Encapsulate(line.a);bounds.Encapsulate(line.b);
                    float intensity=Clamp01(Log10(1+line.load*(line.Water?4:.035f))/(line.Water?3:3.3f));
                    strokes[cursor++]=new Stroke{
                        endpoints=new Vector4(line.a.x,line.a.z,line.b.x,line.b.z),
                        style=new Vector4(line.metres,(float)line.kind,intensity,(line.b-line.a).magnitude)
                    };
                }
                bounds.Expand(96);
                blocks.Add(new Block{bounds=bounds,offset=start,count=group.Count,water=first.Water});
            }
        }
        internal bool Inspect(Vector3 p,float radius,out Segment selected){
            selected=default;
            float best=radius*radius;
            bool found=false;
            var lo=Cell(p-Vector3.one*radius);var hi=Cell(p+Vector3.one*radius);
            for(int x=lo.x;x<=hi.x;x++)for(int z=lo.y;z<=hi.y;z++){
                if(!cells.TryGetValue(new Vector2Int(x,z),out var bucket))continue;
                foreach(int i in bucket){
                    ref var line=ref lines[i];
                    if(line.Water?lastMode==2:lastMode==1)continue;
                    float gap=(line.Nearest(p)-p).sqrMagnitude;
                    if(gap>best)continue;
                    best=gap;selected=line;found=true;
                }
            }
            return found;
        }
        internal void Draw(Camera camera,float distance,int mode,bool motion,float water,float power){
            if(routes==null){
                routes=new GraphicsBuffer(GraphicsBuffer.Target.Structured,strokes.Length,32);
                routes.SetData(strokes);strokes=null;
                ink=new Material(Resources.Load<Shader>("ParisUtilities"));
                ink.SetBuffer("_Routes",routes);
                props=new MaterialPropertyBlock();
            }
            lastMode=mode;Count=0;
            float units=2*Tan(camera.fieldOfView*Deg2Rad*.5f)/Max(1,camera.pixelHeight);
            ink.SetVector("_Flow",new Vector4(units,motion?Time.unscaledTime:0,water,power));
            ink.SetFloat("_FocusRange",distance);
            ink.SetFloat("_Overview",SmoothStep(0,1,InverseLerp(350,4000,distance)));
            GeometryUtility.CalculateFrustumPlanes(camera,planes);
            var draw=new RenderParams(ink){camera=camera,matProps=props,shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false};
            // Zoom changes stroke width only. Bounds include both endpoints
            // and stroke padding, so a block can only drop out off camera.
            foreach(var block in blocks){
                if(block.water?mode==2:mode==1)continue;
                if(!GeometryUtility.TestPlanesAABB(planes,block.bounds))continue;
                props.SetFloat("_First",block.offset);
                draw.worldBounds=block.bounds;
                Graphics.RenderPrimitives(draw,MeshTopology.Triangles,6*block.count);
                Count+=block.count;
            }
        }
        public void Dispose(){
            routes?.Dispose();routes=null;
            if(ink)UnityEngine.Object.Destroy(ink);
        }
    }
}
