using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;
using Object=UnityEngine.Object;

namespace Haven
{
    // Absolute Paris coordinates. The central survey remains owned by RegionView.
    // Mesh generation never touches the simulation's fixed-size native arrays.
    internal sealed partial class ParisWorld : IDisposable
    {
        internal static bool Outside(Vector3 p)=>p.x< -8||p.z< -8||p.x>=8184||p.z>=8184;
        internal static Vector2Int Address(Vector3 p)=>new Vector2Int(FloorToInt((p.x+8)/16),FloorToInt((p.z+8)/16));
        internal static Vector3 Point(Vector2Int cell)=>new Vector3(16*cell.x,0,16*cell.y);
        static Vector2Int Section(Vector3 p)=>new Vector2Int(FloorToInt(p.x/512),FloorToInt(p.z/512));
        readonly string path;
        readonly ParisRegion region;
        readonly CitySim sim;
        readonly Material atlas=new Material(Resources.Load<Shader>("AtlasGeometry"));
        readonly Mesh floor;
        readonly Dictionary<Vector2Int,Chunk> index=new();
        readonly List<Chunk> resident=new(),pending=new();
        readonly RealRegion source;
        readonly List<(float score,Chunk chunk)> wanted=new();
        sealed class Chunk
        {
            internal StreetVision.Focus streetFocus;
            internal Vector2Int cell;
            internal int offset,length,lod,frame,version;
            internal Mesh mesh;
            internal Task<Survey> work;
            internal List<MapFeature> features;
        }
        sealed class Survey
        {
            internal Geo geometry;
            internal List<MapFeature> features;
            internal int lod,version;
        }
        internal int Loaded=>resident.Count;
        internal bool Surveyed(Vector3 point)=>!Outside(point)||index.ContainsKey(Section(point));
        internal ParisWorld(CitySim owner){
            source=RealRegion.Current;
            sim=owner;region=owner.Region;
            path=Path.Combine(RealRegion.SurveyFolder,"ParisWorld.bin");
            using var file=new BinaryReader(File.OpenRead(path));
            if(file.ReadInt32()!=0x57504d31)throw new InvalidDataException("Paris survey version");
            int n=file.ReadInt32(),start=8+12*n;
            for(int i=0;i<n;i++){
                var cell=new Vector2Int(file.ReadInt32(),file.ReadInt32());
                int size=file.ReadInt32();
                index.Add(cell,new Chunk{cell=cell,offset=start,length=size});
                start+=size;
            }
            if(file.BaseStream.Length!=start)throw new InvalidDataException("Paris survey length");
            var geo=new Geo();
            geo.Box(0,-.5f,0,1,1,1,C(0xc2b19f));
            floor=geo.Bake();
            RestoreSites();
            LoadTrack();
        }
        List<MapFeature> Read(Chunk c){
            using var stream=File.OpenRead(path);
            stream.Position=c.offset;
            using var input=new BinaryReader(stream);
            using var data=new MemoryStream(input.ReadBytes(c.length));
            using var b=new BinaryReader(data);
            var result=new List<MapFeature>();
            while(data.Position<data.Length){
                int id=c.offset+(int)data.Position;
                int type=b.ReadByte();
                float value=b.ReadUInt16()*.1f,low=b.ReadUInt16()*.1f;
                int n=b.ReadUInt16(),r=b.ReadUInt16(),t=b.ReadInt32();
                var pts=new Vector3[n];
                for(int i=0;i<n;i++)pts[i]=new Vector3(c.cell.x*512+b.ReadInt16()*.0625f,0,c.cell.y*512+b.ReadInt16()*.0625f);
                var rings=new int[r];var triangles=new int[t];
                for(int i=0;i<r;i++)rings[i]=b.ReadUInt16();
                for(int i=0;i<t;i++)triangles[i]=b.ReadUInt16();
                var f=new MapFeature{type=type,points=pts,rings=rings,triangles=triangles,
                    height=type==1?value:0,minHeight=low,width=value,seed=id,tile=0};
                var bounds=new Bounds(pts[0],Vector3.zero);
                foreach(var p in pts)bounds.Encapsulate(p);
                bounds.Expand(new Vector3(r==0?value:0,0,r==0?value:0));
                f.pickBounds=bounds;
                result.Add(f);
            }
            return result;
        }
        Survey Prepare(Chunk c,int lod,int version,HashSet<int> hidden,List<MapFeature> existing){
            var features=existing??Read(c);
            var geo=new Geo{low=lod!=1,streetFocus=lod==1?source.surveyedStreets?.focus:null};
            MappedArt.workerRegion=source;
            try{
                foreach(var f in features){
                    if(hidden.Contains(f.seed))continue;
                    if(f.type==6)geo.SurveyCap(f,.005f,C(0x367381),false);
                    else if(f.type==3){
                        geo.SurveyCap(f,-.023f,C(0x709960,64),false);
                        if(lod<=2){
                            var box=f.pickBounds;
                            int n=Min(85,(int)(box.size.x*box.size.z/135));
                            for(int j=0;j<n;j++){
                                uint seed=Hash((uint)(f.seed+j));
                                Vector3 p=box.min+new Vector3(box.size.x*(seed%997)/997f,0,box.size.z*((seed>>16)%991)/991f);
                                if(!Contains(f,p))continue;
                                geo.Tree(p,4+(seed%41)*.12f,(int)(seed&0x7fffffff));
                            }
                        }
                    }else if(lod==3)MappedArt.Distant(geo,f,5);
                    else MappedArt.Draw(geo,f,5);
                }
                if(lod==1)source.drainage?.Street(geo,c.cell);
                if(lod==1)source.surveyedStreets?.DrawBoundaries(geo,c.cell);
            }finally{MappedArt.workerRegion=null;}
            return new Survey{features=features,geometry=geo,lod=lod,version=version};
        }
        static bool Contains(MapFeature f,Vector3 p){
            if(!f.pickBounds.Contains(p))return false;
            var points=f.points;
            if(f.rings.Length==0){
                for(int i=1;i<points.Length;i++){
                    var a=points[i-1];var d=points[i]-a;
                    float u=Clamp01(Vector3.Dot(p-a,d)/Max(.001f,d.sqrMagnitude));
                    if((a+u*d-p).sqrMagnitude<=f.width*f.width*.25f)return true;
                }
                return false;
            }
            bool inside=false;
            for(int i=0;i<f.rings.Length;i++){
                int a=f.rings[i],b=i+1==f.rings.Length?points.Length:f.rings[i+1];
                for(int j=a,k=b-1;j<b;k=j++){
                    var u=points[j];var v=points[k];
                    if((u.z>p.z)!=(v.z>p.z)&&p.x<(v.x-u.x)*(p.z-u.z)/(v.z-u.z)+u.x)inside=!inside;
                }
            }
            return inside;
        }
        internal bool Ready(Vector3 p){
            var cell=Section(p);
            for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++)
                if(index.TryGetValue(cell+new Vector2Int(x,y),out var c)&&c.features==null)return false;
            return true;
        }
        internal void Stream(Camera cam,Vector3 center,float distance,Material city){
            if(!Outside(center)&&Min(Min(center.x,center.z),8176-Max(center.x,center.z))>2300+distance*1.1f&&resident.Count==0&&pending.Count==0)return;
            int frame=Time.frameCount;
            // Four clipped ground sheets leave the original riverbed open.
            void Ground(float x0,float z0,float x1,float z1){
                if(x0>=x1||z0>=z1)return;
                var matrix=Matrix4x4.TRS(new Vector3((x0+x1)*.5f,-.12f,(z0+z1)*.5f),Quaternion.identity,
                    new Vector3(x1-x0,1,z1-z0));
                Graphics.DrawMesh(floor,matrix,city,0,cam);
            }
            float left=center.x-19000,right=center.x+19000,back=center.z-19000,front=center.z+19000;
            Ground(left,back,Min(-8,right),front);
            Ground(Max(8184,left),back,right,front);
            Ground(Max(-8,left),back,Min(8184,right),Min(-8,front));
            Ground(Max(-8,left),Max(8184,back),Min(8184,right),front);
            int uploads=0;
            for(int i=pending.Count-1;i>=0&&uploads<3;i--){
                var chunk=pending[i];
                if(!chunk.work.IsCompleted)continue;
                pending.RemoveAt(i);
                if(chunk.work.IsFaulted){Debug.LogException(chunk.work.Exception);chunk.work=null;continue;}
                var data=chunk.work.Result;chunk.work=null;
                if(data.version!=chunk.version)continue;
                if(chunk.features==null)resident.Add(chunk);
                chunk.features=data.features;chunk.lod=data.lod;
                chunk.streetFocus=data.geometry.streetFocus;
                if(chunk.mesh)Object.Destroy(chunk.mesh);
                chunk.mesh=data.geometry.Count>0?data.geometry.Bake():null;
                if(chunk.mesh)chunk.mesh.UploadMeshData(true);
                uploads++;
            }
            var origin=Section(center);
            wanted.Clear();
            int radius=distance>1700?5:4;
            for(int i=-radius;i<=radius;i++)for(int j=-radius;j<=radius;j++){
                if(!index.TryGetValue(origin+new Vector2Int(i,j),out var c))continue;
                var d=new Vector3(c.cell.x*512+256,0,c.cell.y*512+256)-center;
                float range=d.magnitude;
                if(range>radius*512+120)continue;
                c.frame=frame;
                int lod=range<460&&distance<420?1:range<960&&distance<1150?2:3;
                if(c.work==null&&(c.lod!=lod||lod==1&&StreetChanged(c)))wanted.Add((range+(c.lod>0?450:0),c));
            }
            wanted.Sort((a,b)=>a.score.CompareTo(b.score));
            foreach(var pair in wanted){
                if(pending.Count>=4)break;
                var c=pair.chunk;
                float range=pair.score-(c.lod>0?450:0);
                int lod=range<460&&distance<420?1:range<960&&distance<1150?2:3;
                var hidden=removed;var old=c.features;int version=c.version;
                c.work=Task.Run(()=>Prepare(c,lod,version,hidden,old));
                pending.Add(c);
            }
            for(int i=resident.Count-1;i>=0;i--){
                var chunk=resident[i];
                if(frame-chunk.frame>15&&chunk.work==null){
                    if(chunk.mesh)Object.Destroy(chunk.mesh);
                    chunk.mesh=null;chunk.features=null;chunk.lod=0;resident.RemoveAt(i);continue;
                }
                if(chunk.mesh)Graphics.DrawMesh(chunk.mesh,Vector3.zero,Quaternion.identity,atlas,0,cam);
            }
            DrawSites(cam,city,center);
        }
        bool StreetChanged(Chunk c){
            var position=source.surveyedStreets?.focus;
            if(position==null||position==c.streetFocus)return false;
            float x=c.cell.x*512+256,z=c.cell.y*512+256;
            return position.Affects(x,z,256)||c.streetFocus?.Affects(x,z,256)==true;
        }
        public void Dispose(){
            foreach(var c in resident)if(c.mesh)Object.Destroy(c.mesh);
            Object.Destroy(atlas);Object.Destroy(floor);
            DisposeSites();DisposeTrack();
        }
    }
}
