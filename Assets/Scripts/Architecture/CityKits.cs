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
            internal readonly SocketSupport support;
            internal Socket(BinaryReader reader,Part mesh){
                kind=reader.ReadString();at=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                turn=reader.ReadSingle();size=reader.ReadSingle();
                support=mesh==null?default:new SocketSupport(mesh,at,turn,size,kind);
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
        static Texture2DArray atlas,details,pigments;
        static readonly Dictionary<int,int> maskIndex=new();
        internal static int Pigment(int slice)=>maskIndex.GetValueOrDefault(slice);
        static void LoadPigments(string path){
            if(!File.Exists(path))return;
            using var file=new BinaryReader(File.OpenRead(path));
            if(file.ReadInt32()!=0x50494731||file.ReadInt32()!=9||file.ReadInt32()!=512)
                throw new InvalidDataException("Vehicle material header");
            pigments=new Texture2DArray(512,512,9,TextureFormat.DXT5,true,false){
                name="Vehicle body masks",filterMode=FilterMode.Trilinear,anisoLevel=4};
            byte[] bytes=new byte[512*512];
            for(int i=0;i<9;i++){
                maskIndex.Add(file.ReadInt32(),i+1);
                for(int mip=0;mip<pigments.mipmapCount;mip++){
                    int edge=Math.Max(4,512>>mip);
                    if(file.Read(bytes,0,edge*edge)!=edge*edge)throw new EndOfStreamException();
                    pigments.SetPixelData(bytes,mip,i);
                }
            }
            pigments.Apply(false,true);
            Shader.SetGlobalTexture("_BodyMasks",pigments);
        }
        internal static IEnumerable<Kit> Installed=>library.Values;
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
            LoadPigments(Path.Combine(root,"pigments.bin"));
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
                    for(int i=0;i<n;i++)list[i]=new Socket(read,kit.Get(slot));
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
        // Lengthen a list and return its storage, through the same field
        // layout as Unity's internal NoAllocHelpers.
        sealed class Fields<T>{internal T[] items;internal int size,version;}
        static T[] Extend<T>(List<T> list,int more){
            int need=list.Count+more;
            if(need>list.Capacity)list.Capacity=Mathf.Max(need,list.Capacity*2);
            var view=Unity.Collections.LowLevel.Unsafe.UnsafeUtility.As<List<T>,Fields<T>>(ref list);
            view.size=need;view.version++;
            return view.items;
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
            // A furnished tower copies 30,000 vertices in one uninterruptible
            // call. Combine both rotations and scales once, then fill arrays.
            var source=part.vertices;int n=source.Length;
            float c0=c*scale.x,s0=s*scale.x,c1=c*scale.z,s1=s*scale.z;
            float xx=c0*cosine-s1*sine,xz=s0*cosine+c1*sine,zx=-s1*cosine-c0*sine,zz=c1*cosine-s0*sine;
            c0=c/scale.x;s0=s/scale.x;c1=c/scale.z;s1=s/scale.z;
            float nxx=(c0*cosine-s1*sine)/size.x,nxz=(s0*cosine+c1*sine)/size.z,
                nzx=(-s1*cosine-c0*sine)/size.x,nzz=(c1*cosine-s0*sine)/size.z,nyy=1/(size.y*scale.y);
            var at=Extend(verts,n);var facing=Extend(normals,n);var tint=Extend(colors,n);var uv=Extend(kitUv,n);
            for(int i=0,j=start;i<n;i++,j++){
                ref var vertex=ref source[i];
                float x=vertex.point.x*size.x,y=vertex.point.y*size.y,z=vertex.point.z*size.z;
                if(eaves>0&&y>eaves)y=eaves;
                // Retain six-metre seams. Compress only projecting balconies
                // and porches when the sidewalk or adjacent wing is close.
                if(cellLimit>0){
                    if(x>3||x<-3)x=Projection(x,cellLimit);
                    if(z>3||z<-3)z=Projection(z,cellLimit);
                }
                ref var v=ref at[j];
                v.x=pivot.x+x*xx+z*xz;v.y=pivot.y+y*scale.y;v.z=pivot.z+x*zx+z*zz;
                x=vertex.normal.x*nxx+vertex.normal.z*nxz;
                y=vertex.normal.y*nyy;
                z=vertex.normal.x*nzx+vertex.normal.z*nzz;
                float length=(float)Math.Sqrt(x*x+y*y+z*z);
                length=length>1e-5f?1/length:0;
                v=ref facing[j];
                v.x=x*length;v.y=y*length;v.z=z*length;
                tint[j]=paint;
                v=ref uv[j];
                v.x=vertex.uv.x;v.y=vertex.uv.y;v.z=part.slice;
            }
            if(eaves==0){
                var tri=part.triangles;int k=indices.Count;
                var order=Extend(indices,tri.Length);
                for(int i=0;i<tri.Length;i++)order[k+i]=start+tri[i];
            }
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
#if UNITY_EDITOR
        // Compare the flattened kit transform with separate Unity rotations.
        public static void CheckKitPlacement(){
            void Check(bool ok,string test){if(!ok)throw new Exception("Project check failed for "+test);}
            var points=new[]{new Vector3(-4.2f,0,1),new Vector3(2,5,-3.7f),new Vector3(1,2,3),new Vector3(5,9,0)};
            var facing=new[]{Vector3.up,Vector3.right,new Vector3(.6f,0,.8f),new Vector3(0,.6f,-.8f)};
            var order=new[]{0,1,2,1,3,2};
            var data=new MemoryStream();var file=new BinaryWriter(data);
            file.Write(points.Length);file.Write(order.Length);
            for(int i=0;i<points.Length;i++){
                for(int k=0;k<3;k++)file.Write(points[i][k]);
                for(int k=0;k<3;k++)file.Write(facing[i][k]);
                file.Write(i*.25f);file.Write(1-i*.25f);
            }
            foreach(int i in order)file.Write(i);
            data.Position=0;
            var part=new CityKits.Part(new BinaryReader(data),7);
            var size=new Vector3(1.4f,.7f,2.1f);var offset=new Vector3(3,1,-2);
            var g=new Geo();var mesh=new Mesh();
            try{
                foreach(float limit in new[]{0f,1.2f}){
                    g.Clear();g.Box(0,0,0,1,1,1,C(0xffffff));int start=g.Count;
                    g.origin=new Vector3(40,2,-9);g.yaw=57;g.scale=new Vector3(.8f,1.3f,1.15f);
                    g.KitPart(part,offset,size,33,default,limit);
                    g.KitPart(part,offset,size,33,default,limit);
                    g.Write(mesh);
                    var v=mesh.vertices;var n=mesh.normals;var tri=mesh.triangles;
                    var uv=new List<Vector3>();mesh.GetUVs(0,uv);
                    Check(v.Length==start+2*points.Length&&tri.Length==36+2*order.Length,"kit vertex count");
                    var turn=Quaternion.Euler(0,33,0);var site=Quaternion.Euler(0,57,0);
                    float Limit(float x)=>limit==0||Mathf.Abs(x)<=3?x:Mathf.Sign(x)*(3+limit*(Mathf.Abs(x)-3)/(limit+Mathf.Abs(x)-3));
                    for(int i=0;i<2*points.Length;i++){
                        var p=Vector3.Scale(points[i&3],size);p.x=Limit(p.x);p.z=Limit(p.z);
                        p=g.origin+site*Vector3.Scale(offset+turn*p,g.scale);
                        var q=facing[i&3];q=turn*new Vector3(q.x/size.x,q.y/size.y,q.z/size.z);
                        q=(site*new Vector3(q.x/g.scale.x,q.y/g.scale.y,q.z/g.scale.z)).normalized;
                        Check((v[start+i]-p).magnitude<.0001f&&(n[start+i]-q).magnitude<.0001f,"kit placement");
                        Check(uv[start+i]==new Vector3((i&3)*.25f,1-(i&3)*.25f,7),"kit surface");
                    }
                    for(int i=0;i<2*order.Length;i++)
                        Check(tri[36+i]==start+order[i%6]+i/6*points.Length,"kit triangles");
                }
            }finally{UnityEngine.Object.DestroyImmediate(mesh);}
            Debug.Log("Haven kit placement checks passed.");
        }
#endif
        internal static float Projection(float x,float limit){
            float over=Mathf.Abs(x)-3;
            return over<=0?x:Mathf.Sign(x)*(3+limit*over/(limit+over));
        }
        internal bool Prop(string key,Vector3 center,float angle,float width,float height,float depth){
            string requested=key;
            if(streetDress!=null&&streetDress.props!="original@1"){
                if(key=="prop/Bench")key=streetDress.Seat;
                if(key=="prop/Light_Normal")key=streetDress.Lamp;
            }
            var part=CityKits.Find(key)?.Get("0");
            survey?.Prop(requested,key,part!=null);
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
