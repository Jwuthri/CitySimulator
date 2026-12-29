using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Haven
{
    // The compiler resolves OBJ split indices and slot aliases. Loading is
    // confined to startup, before any district or survey worker can be started.
    internal static class CityKits
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct Vertex { internal Vector3 point,normal; internal Vector2 uv; }
        internal sealed class Part
        {
            internal readonly Vertex[] vertices;
            internal readonly int[] triangles;
            internal readonly Bounds bounds;
            internal readonly int slice;
            internal Part(BinaryReader file,int slice){
                this.slice=slice;
                int n=file.ReadInt32(),t=file.ReadInt32();
                vertices=MemoryMarshal.Cast<byte,Vertex>(file.ReadBytes(n*32).AsSpan()).ToArray();
                triangles=MemoryMarshal.Cast<byte,int>(file.ReadBytes(t*4).AsSpan()).ToArray();
                if(vertices.Length!=n||triangles.Length!=t)throw new EndOfStreamException();
                var b=new Bounds(vertices[0].point,Vector3.zero);
                foreach(var v in vertices)b.Encapsulate(v.point);
                bounds=b;
            }
        }
        internal readonly struct Socket
        {
            internal readonly string kind;
            internal readonly Vector3 at;
            internal readonly float turn,size;
            internal Socket(BinaryReader reader){
                kind=reader.ReadString();at=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                turn=reader.ReadSingle();size=reader.ReadSingle();
            }
        }
        internal sealed class Kit
        {
            internal readonly Dictionary<string,Part> parts=new Dictionary<string,Part>();
            internal readonly Dictionary<string,Socket[]> sockets=new();
            internal readonly string name;
            internal readonly int slice;
            internal Kit(BinaryReader file){
                name=file.ReadString();
                slice=file.ReadInt32()+1;
                int n=file.ReadInt32();
                for(int i=0;i<n;i++)parts.Add(file.ReadString(),new Part(file,slice));
            }
            internal Part Get(string slot,bool low=false){
                if(low&&parts.TryGetValue(slot+"~",out var far))return far;
                return parts.TryGetValue(slot,out var part)?part:null;
            }
        }

        static Dictionary<string,Kit> library;
        static Texture2DArray atlas,details;
        internal static bool Active=>library!=null&&Architecture.StreetKit;
        internal static Kit Find(string name)=>Active&&library.TryGetValue(name,out var kit)?kit:null;
        internal static void Load(){
            if(library!=null||!SystemInfo.supports2DArrayTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.DXT5))return;
            string root=Path.Combine(Application.streamingAssetsPath,"CityKits");
            if(!File.Exists(Path.Combine(root,"meshes.bin")))return;
            var all=new Dictionary<string,Kit>();
            using var file=new BinaryReader(File.OpenRead(Path.Combine(root,"meshes.bin")));
            if(file.ReadInt32()!=0x43495431)throw new InvalidDataException("City kit format");
            int count=file.ReadInt32(),layers=file.ReadInt32(),size=file.ReadInt32();
            int parts=0;
            for(int i=0;i<count;i++){
                var kit=new Kit(file);
                all.Add(kit.name,kit);
                parts+=kit.parts.Count;
            }
            using var paint=new BinaryReader(File.OpenRead(Path.Combine(root,"paint.bin")));
            atlas=new Texture2DArray(size,size,layers,TextureFormat.DXT5,true,false){
                name="City kit materials",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4
            };
            var buffer=new byte[size*size];
            for(int layer=0;layer<layers;layer++){
                for(int mip=0;mip<atlas.mipmapCount;mip++){
                    int edge=Math.Max(4,size>>mip),bytes=edge*edge;
                    if(paint.Read(buffer,0,bytes)!=bytes)throw new EndOfStreamException();
                    atlas.SetPixelData(buffer,mip,layer);
                }
            }
            if(paint.BaseStream.Position!=paint.BaseStream.Length)throw new InvalidDataException("Kit atlas length");
            atlas.Apply(false,true);
            Shader.SetGlobalTexture("_CityKits",atlas);
            string extra=Path.Combine(root,"fittings.bin");
            Shader.SetGlobalFloat("_HasKitDetails",0);
            if(File.Exists(extra)){
                using var read=new BinaryReader(File.OpenRead(extra));
                if(read.ReadInt32()!=0x46495431||read.ReadInt32()!=layers||read.ReadInt32()!=512)throw new InvalidDataException("Kit fitting header");
                int total=0;
                for(string key=read.ReadString();key!="";key=read.ReadString()){
                    string slot=read.ReadString();
                    int n=read.ReadInt32();
                    if(n<1||n>512||!all.TryGetValue(key,out var kit))throw new InvalidDataException("Kit socket list");
                    var list=new Socket[n];
                    for(int i=0;i<n;i++)list[i]=new Socket(read);
                    kit.sockets.Add(slot,list);total+=n;
                }
                details=new Texture2DArray(512,512,layers,TextureFormat.DXT5,true,true){
                    name="Facade and vehicle surface detail",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear
                };
                for(int i=0;i<layers;i++)for(int mip=0;mip<details.mipmapCount;mip++){
                    int edge=Math.Max(4,512>>mip);
                    if(read.Read(buffer,0,edge*edge)!=edge*edge)throw new EndOfStreamException();
                    details.SetPixelData(buffer,mip,i);
                }
                if(read.BaseStream.Position!=read.BaseStream.Length)throw new InvalidDataException("Kit surface data");
                details.Apply(false,true);
                Shader.SetGlobalTexture("_KitDetails",details);
                Shader.SetGlobalFloat("_HasKitDetails",1);
                Debug.Log("Loaded "+total+" building fittings and "+layers+" surface layers");
            }
            library=all;
            Debug.Log($"City kits loaded {all.Count} sets, {parts} mesh slots, {layers} texture layers");
        }
    }

    public sealed partial class Geo
    {
        internal string buildingKit;
        List<Vector3> kitUv;
        List<Vector3> KitUV(){
            if(kitUv==null||kitUv.Count==0)return null;
            while(kitUv.Count<Count)kitUv.Add(default);
            return kitUv;
        }
        // Share the district mesh, selection triangles and parcel ownership.
        // Slice zero marks ordinary geometry and needs no atlas lookup.
        internal void KitPart(CityKits.Part part,Vector3 offset,Vector3 size,float turn=0,Color32 paint=default,float cellLimit=0,float eaves=0){
            int start=Count;
            kitUv??=new List<Vector3>(4096);
            while(kitUv.Count<start)kitUv.Add(default);
            if(paint.Equals(default(Color32)))paint=C(0xffffff);
            float a=turn*Mathf.Deg2Rad,c=Mathf.Cos(a),s=Mathf.Sin(a);
            Vector3 pivot=P(offset);
            foreach(var vertex in part.vertices){
                var v=Vector3.Scale(vertex.point,size);
                if(eaves>0)v.y=Mathf.Min(v.y,eaves);
                // Retain six-metre seams. Compress only projecting balconies
                // and porches when the sidewalk or adjacent wing is close.
                if(cellLimit>0){
                    v.x=Projection(v.x,cellLimit);
                    v.z=Projection(v.z,cellLimit);
                }
                var n=vertex.normal;
                float x=(v.x*c+v.z*s)*scale.x,z=(v.z*c-v.x*s)*scale.z;
                verts.Add(pivot+new Vector3(x*cosine+z*sine,v.y*scale.y,z*cosine-x*sine));
                n.x/=size.x;n.y/=size.y;n.z/=size.z;
                x=(n.x*c+n.z*s)/scale.x;z=(n.z*c-n.x*s)/scale.z;
                normals.Add(new Vector3(x*cosine+z*sine,n.y/scale.y,z*cosine-x*sine).normalized);
                colors.Add(paint);
                kitUv.Add(new Vector3(vertex.uv.x,vertex.uv.y,part.slice));
            }
            if(eaves==0)foreach(int i in part.triangles)indices.Add(start+i);
            else{
                // Remove the integral roof above the new deck. Only the last
                // row of wall triangles needs to terminate at the eaves.
                var tri=part.triangles;
                for(int k=0;k<tri.Length;k+=3){
                    int first=tri[k],b=tri[k+1],d=tri[k+2];
                    if(part.vertices[first].point.y>=eaves&&part.vertices[b].point.y>=eaves&&part.vertices[d].point.y>=eaves)continue;
                    indices.Add(start+first);indices.Add(start+b);indices.Add(start+d);
                }
            }
        }
        static float Projection(float x,float limit){
            float over=Mathf.Abs(x)-3;
            return over<=0?x:Mathf.Sign(x)*(3+limit*over/(limit+over));
        }
        internal bool Prop(string key,Vector3 center,float angle,float width,float height,float depth){
            var part=CityKits.Find(key)?.Get("0");
            if(part==null)return false;
            var bounds=part.bounds;
            float Ratio(float goal,float span)=>span<.0001f?1:Mathf.Max(.0001f,goal)/span;
            var fit=new Vector3(Ratio(width,bounds.size.x),Ratio(height,bounds.size.y),Ratio(depth,bounds.size.z));
            var local=Vector3.Scale(new Vector3(bounds.center.x,bounds.min.y,bounds.center.z),fit);
            KitPart(part,center-Quaternion.Euler(0,angle,0)*local,fit,angle);
            return true;
        }
    }
}
