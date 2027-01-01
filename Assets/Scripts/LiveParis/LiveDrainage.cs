using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    public sealed partial class RealRegion { internal LiveDrainage drainage; }

    internal sealed class LiveDrainage : IDisposable
    {
        internal enum Kind : byte { Sewer,Storm,Combined,Channel,Culvert,Access,Inlet,Unknown }
        internal static readonly string[] Labels={"Sewer","Storm pipe","Combined sewer","Drain channel","Enclosed drain","Sewer manhole","Drain / inlet","Unclassified cover"};
        internal static readonly string[] Sources={"© OpenStreetMap contributors","Département des Hauts-de-Seine","San Francisco PUC","NYC DEP","Waternet · Amsterdam"};
        internal static readonly Color32[] Colors={C(0xffae61,255),C(0x52ccff,255),C(0xd5a2ff,255),C(0x53e5bc,255),C(0x74b4db,255),C(0xffda76,255),C(0x6deaff,255),C(0xd8dce2,255)};
        internal struct Feature {
            internal Vector3 a,b;
            internal Kind kind;
            internal byte source;
            internal string label;
            internal bool Point=>kind>=Kind.Access;
            internal Vector3 Center=>(a+b)*.5f;
            internal Vector3 Nearest(Vector3 p){
                var v=b-a;
                return Point?a:a+v*Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude);
            }
        }
        internal readonly Feature[] items;
        internal readonly int[] counts=new int[8];
        internal readonly float[] lengths=new float[8];
        readonly Dictionary<Vector2Int,List<int>> cells=new();
        readonly List<int>[] covers=new List<int>[RealRegion.Chunks];
        readonly Dictionary<Vector2Int,List<int>> outerCovers=new();
        readonly List<int> visible=new();
        readonly List<Vector3> positions=new(),offsets=new();
        readonly List<Vector2> uv=new();
        readonly List<Vector3> water=new();
        readonly List<int> wetRoads=new(),spills=new();
        internal readonly StormView storm=new();
        StormFlow.Frame painted;
        readonly List<Color32> colors=new();
        readonly List<int> indices=new();
        Vector3 origin;
        float radius;
        Mesh mesh;
        Material ink;
        internal int selected=-1;
        internal bool overlay=true;
        internal int Visible=>visible.Count;
        internal static LiveDrainage Load(string root,int id){
            string path=Path.Combine(root,$"Drainage{id}.bin");
            if(!File.Exists(path))return null;
            using var stream=File.OpenRead(path);
            using var zip=new GZipStream(stream,CompressionMode.Decompress);
            using var r=new BinaryReader(zip);
            if(r.ReadUInt32()!=0x314e5244||r.ReadInt32()!=id)throw new InvalidDataException("Wrong drainage map");
            return new LiveDrainage(r);
        }
        LiveDrainage(BinaryReader r){
            int n=r.ReadInt32();
            if(n<1||n>500000)throw new InvalidDataException("Invalid drainage map size");
            items=new Feature[n];
            Vector3 ReadPoint(){
                var p=new Vector3(r.ReadSingle(),.14f,r.ReadSingle());
                if(!(Abs(p.x-4088)<12000&&Abs(p.z-4088)<12000))throw new InvalidDataException("Invalid drainage position");
                return p;
            }
            for(int i=0;i<n;i++){
                ref var f=ref items[i];
                f.kind=(Kind)r.ReadByte();f.source=r.ReadByte();
                f.a=ReadPoint();f.b=ReadPoint();
                int size=r.ReadByte();
                var bytes=r.ReadBytes(size);
                if(bytes.Length!=size||f.kind>Kind.Unknown||f.source>=Sources.Length||f.Point!=(f.a==f.b))
                    throw new InvalidDataException("Invalid drainage record");
                f.label=Encoding.UTF8.GetString(bytes);
                counts[(int)f.kind]++;
                lengths[(int)f.kind]+=Vector3.Distance(f.a,f.b);
                if(f.Point){
                    if(!ParisWorld.Outside(f.a))
                        (covers[RealRegion.Chunk(MappedStreets.TileAt(f.a))]??=new()).Add(i);
                    else{
                        var section=new Vector2Int(FloorToInt(f.a.x/512),FloorToInt(f.a.z/512));
                        if(!outerCovers.TryGetValue(section,out var points))outerCovers[section]=points=new();
                        points.Add(i);
                    }
                }
                var p=f.Center;
                var cell=new Vector2Int(FloorToInt(p.x/256),FloorToInt(p.z/256));
                if(!cells.TryGetValue(cell,out var bucket))cells[cell]=bucket=new();
                bucket.Add(i);
            }
            if(r.BaseStream.ReadByte()!=-1)throw new InvalidDataException("Trailing drainage data");
        }
        // Static street furniture shares the normal close-detail mesh and lighting.
        internal void Street(Geo g,int chunk)=>Street(g,covers[chunk]);
        internal void Street(Geo g,Vector2Int section){
            if(outerCovers.TryGetValue(section,out var points))Street(g,points);
        }
        void Street(Geo g,List<int> points){
            if(points==null)return;
            var iron=C(0x404347);var rim=C(0x686764);var slot=C(0x232526);
            foreach(int i in points){
                ref var f=ref items[i];
                var p=f.a-Vector3.up*.04f;
                if(f.kind==Kind.Inlet){
                    g.Box(p,new Vector3(.48f,.048f,.68f),rim);
                    g.Box(p+Vector3.up*.026f,new Vector3(.40f,.01f,.60f),slot);
                    for(int j=-2;j<=2;j++)g.Box(p+new Vector3(.073f*j,.034f,0),new Vector3(.031f,.012f,.60f),iron);
                }else{
                    g.Cylinder(p,.36f,.035f,rim,12);
                    g.Cylinder(p+Vector3.up*.035f,.312f,.009f,iron,12);
                    for(int j=-2;j<=2;j++)g.Box(p+new Vector3(0,.047f,j*.085f),new Vector3(.43f,.008f,.018f),rim);
                }
            }
        }
        internal int Nearest(int kind,Vector3 center){
            float best=float.MaxValue;
            int index=-1;
            for(int i=0;i<items.Length;i++){
                ref var f=ref items[i];
                if((int)f.kind!=kind)continue;
                float gap=(f.Nearest(center)-center).sqrMagnitude;
                if(gap<best){index=i;best=gap;}
            }
            return index;
        }
        internal int Pick(Camera cam,DistrictLife terrain,Vector2 mouse,float tolerance){
            Vector3 Project(Vector3 p)=>cam.WorldToScreenPoint(terrain?.Raised(p)??p);
            float best=tolerance*tolerance;
            int index=-1;
            void Test(Vector3 start,Vector3 end,bool point,int id){
                var a=Project(start);var b=point?a:Project(end);
                if(a.z<=0||b.z<=0||Min(a.z,b.z)>cam.farClipPlane)return;
                Vector2 v=b-a,offset=mouse-(Vector2)a;
                float gap=(offset-v*Clamp01(Vector2.Dot(v,offset)/Max(.001f,v.sqrMagnitude))).sqrMagnitude;
                if(point)gap*=.45f;
                if(gap<best){index=id;best=gap;}
            }
            var model=storm.result;
            if(storm.active){
                if(painted==null||painted!=storm.Current)return -1;
                foreach(int j in spills)Test(model.nodes[j].p,default,true,j);
                foreach(int k in wetRoads){
                    ref var r=ref model.roads[k];
                    Test(r.a,r.b,false,r.basin);
                }
            }
            foreach(int i in visible){
                ref var f=ref items[i];
                Test(f.a,f.b,f.Point,storm.active?model.byFeature[i]:i);
            }
            return index;
        }
        // UV1 encodes layer, signed distance along the link and flow / depth.
        void Quad(Vector3 a,Vector3 b,bool point,Color32 color,int layer,float value=0,float width=0,bool reverse=false){
            int first=positions.Count;
            var dir=(b-a).normalized;
            var side=new Vector3(-dir.z,0,dir.x);
            float length=Vector3.Distance(a,b)*(reverse?-1:1);
            void Vertex(Vector3 p,float x,float y){
                positions.Add(p+side*(x*width*.5f));colors.Add(color);
                offsets.Add(width>0?Vector3.zero:side*x);
                uv.Add(new Vector2(x,point?y:0));
                water.Add(new Vector3(layer,y>0?length:0,value));
            }
            Vertex(a,-1,-1);Vertex(a,1,-1);Vertex(b,1,1);Vertex(b,-1,1);
            indices.Add(first);indices.Add(first+1);indices.Add(first+2);
            indices.Add(first);indices.Add(first+2);indices.Add(first+3);
        }
        void Build(Vector3 center,float span){
            origin=center;radius=span;
            positions.Clear();colors.Clear();offsets.Clear();indices.Clear();uv.Clear();visible.Clear();
            painted=storm.Current;
            var model=storm.result;
            water.Clear();wetRoads.Clear();spills.Clear();
            bool Near(Vector3 p)=>Abs(p.x-center.x)<span+100&&Abs(p.z-center.z)<span+100;
            if(painted!=null){
                foreach(int j in storm.hotspots){
                    var basin=model.nodes[j];
                    if(!Near(basin.p))continue;
                    if(painted.spill[j]>.00001f)spills.Add(j);
                    foreach(int k in basin.streets){
                        ref var road=ref model.roads[k];
                        float depth=painted.depth[j]-road.sill;
                        if(depth<.01f)break;
                        wetRoads.Add(k);
                        Quad(road.a,road.b,false,C(0x1682ff,255),2,depth,road.width);
                    }
                }
            }
            // Draw point symbols last. Thin dense registers only at city scale.
            for(int pass=0;pass<2;pass++)foreach(var pair in cells){
                // Long collector segments can cross the view from a neighbouring cell.
                if(Abs(pair.Key.x*256+128-center.x)>span+672||Abs(pair.Key.y*256+128-center.z)>span+672)continue;
                int marks=0;
                foreach(int i in pair.Value){
                    ref var f=ref items[i];
                    if(f.Point!=(pass==1))continue;
                    if(painted==null&&f.Point&&span>2600&&++marks>8)continue;
                    if(painted!=null){
                        int j=model.byFeature[i];
                        if(j<0||model.nodes[j].drainArea<=0||!Near(f.Center))continue;
                        if(f.Point&&span>2600&&++marks>8)continue;
                        float load=painted.flux[j]/model.nodes[j].capacity;
                        Quad(f.a,f.b,f.Point,C(load>.96f?0xffbe52:load>.001f?0x35efda:0x8496a9,255),
                            1,load,reverse:model.nodes[j].reverse);
                    }else Quad(f.a,f.b,f.Point,Colors[(int)f.kind],0);
                    visible.Add(i);
                }
            }
            foreach(int j in spills){
                var p=model.nodes[j].p;
                Quad(p,p,true,C(0xff412e,255),3);
            }
            mesh.Clear();mesh.SetVertices(positions);mesh.SetUVs(1,water);
            mesh.SetNormals(offsets);mesh.SetUVs(0,uv);mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            var bounds=mesh.bounds;bounds.Expand(250);mesh.bounds=bounds;
        }
        internal void Draw(Camera cam,Vector3 center,float distance){
            if(!overlay||storm.active&&storm.Current==null)return;
            if(!mesh){
                ink=new Material(Resources.Load<Shader>("LiveDrainage"));
                mesh=new Mesh{name="Mapped drainage",indexFormat=IndexFormat.UInt32};
                mesh.MarkDynamic();
            }
            float span=256*Pow(2,Clamp(CeilToInt(Log(Max(distance,1)/110,2)),0,6));
            if(storm.Current!=painted||span!=radius||(center-origin).sqrMagnitude>span*span*.04f)Build(center,span);
            if(positions.Count==0)return;
            ink.SetFloat("_Span",distance);
            Graphics.DrawMesh(mesh,Matrix4x4.identity,ink,0,cam,0,null,ShadowCastingMode.Off,false);
        }
        public void Dispose(){
            storm.Dispose();
            if(mesh)UnityEngine.Object.Destroy(mesh);
            if(ink)UnityEngine.Object.Destroy(ink);
        }
    }
}
