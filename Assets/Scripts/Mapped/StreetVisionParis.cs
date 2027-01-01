using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // Belongs to this survey only. A retiring worker may still have another
        // survey open, including an older set of road clearances and outlines.
        internal readonly StreetVision.ParisIndex surveyedStreets;
    }

    internal static partial class StreetVision
    {
        // Fixed-size geometry metadata from Tools/Maps/StreetVision/paris_index.py.
        // A geometry seed can occur on more than one fragment after block fitting.
        internal sealed class Frontage
        {
            internal int seed,vertices,edge,wall,size;
            internal float x,z,width,eave;
            internal byte roof;
            internal long offset;
            internal string address;
            internal Frontage next,otherEdge;
            internal Site[] decoded;

            internal bool Same(Frontage a)=>a.vertices==vertices&&Abs(a.x-x)<.01f&&Abs(a.z-z)<.01f;
            internal bool Fits(MapFeature f){
                var p=f.points;
                if(p.Length!=vertices||Abs(p[0].x-x)>=.01f||Abs(p[0].z-z)>=.01f)return false;
                int end=f.rings.Length>1?f.rings[1]:p.Length;
                for(var item=this;item!=null;item=item.otherEdge){
                    if(item.edge>=end||Abs((p[item.edge]-p[(item.edge+1)%end]).magnitude-item.width)>.025f)return false;
                }
                return true;
            }
        }

        internal sealed partial class ParisIndex
        {
            readonly Dictionary<int,Frontage> entries=new();
            readonly string path;
            readonly bool packed;
            // Immutable data once decoded. Eviction releases only our reference.
            readonly Queue<Frontage> recent=new();
            const int Keep=2048;
            readonly bool[] districts=new bool[RealRegion.Chunks];
            internal int Count {get;private set;}
            internal int Matched {get;private set;}
            internal int Buildings {get;private set;}
            int warnings;
            internal static ParisIndex Load(RealRegion map,string folder,List<MapFeature> buildings){
                var args=Environment.GetCommandLineArgs();
                bool Flag(string key)=>Array.IndexOf(args,key)>=0;
                if(Flag("-noParisStreetVision")||Flag("-streetVisionQA")&&!Flag("-parisStreetCapture"))return null;
                int arg=Array.IndexOf(args,"-parisStreetVision");
                string file=arg>=0&&arg+1<args.Length?args[arg+1]:Path.Combine(folder,"ParisStreetVision.bin");
                bool check=Flag("-parisStreetCheck");
                if(!File.Exists(file)){
                    if(check||arg>=0)Debug.LogError("StreetVisionParis missing "+file);
                    return null;
                }
                try{
                    var index=new ParisIndex(file);
                    index.LoadBoundaries(Path.GetDirectoryName(file));
                    if(check)index.Check();
                    index.Bind(map,buildings);
                    Debug.Log($"StreetVisionParis records {index.Count} central {index.Matched} buildings {index.Buildings} checked={check}");
                    return index;
                }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException){
                    Debug.LogWarning("StreetVisionParis disabled "+e.Message);
                    return null;
                }
            }

            ParisIndex(string file){
                path=file;
                using var s=File.OpenRead(Path.ChangeExtension(path,".idx"));
                using var input=new BinaryReader(s);
                long size=new FileInfo(path).Length;
                int magic=input.ReadInt32();
                packed=magic==0x32565350;
                if((magic!=0x31565350&&!packed)||input.ReadInt64()!=size)
                    throw new InvalidDataException("Index does not match ParisStreetVision data");
                Count=input.ReadInt32();
                if(Count<0||Count>1000000)throw new InvalidDataException("Street survey size");
                long cursor=0;
                for(int i=0;i<Count;i++){
                    var a=new Frontage{
                        seed=input.ReadInt32(),vertices=input.ReadInt32(),edge=input.ReadInt32(),
                        x=input.ReadSingle(),z=input.ReadSingle(),width=input.ReadSingle(),eave=input.ReadSingle(),
                        offset=input.ReadInt64(),size=input.ReadInt32(),wall=input.ReadInt32(),roof=input.ReadByte()
                    };
                    int bytes=input.ReadUInt16();
                    if(a.offset!=cursor||a.size<1||a.size>262144||bytes>1024||a.vertices<3||
                       (uint)a.edge>=a.vertices||!(a.width>=1&&a.width<=512&&a.eave>3&&a.eave<=128)||
                       !(Abs(a.x)<1000000&&Abs(a.z)<1000000)||a.roof>4)
                        throw new InvalidDataException("Invalid frontage index at "+cursor);
                    cursor+=a.size;
                    if(bytes>0)a.address=Encoding.UTF8.GetString(input.ReadBytes(bytes));
                    entries.TryGetValue(a.seed,out var first);
                    var group=first;
                    while(group!=null&&!a.Same(group))group=group.next;
                    if(group==null){
                        a.next=first;entries[a.seed]=a;
                    }else{
                        while(true){
                            if(group.edge==a.edge)throw new InvalidDataException("Duplicate street edge");
                            if(group.otherEdge==null)break;
                            group=group.otherEdge;
                        }
                        group.otherEdge=a;
                    }
                }
                if(s.Position!=s.Length||cursor!=size)throw new InvalidDataException("Incomplete street index");
            }
            internal Frontage Find(MapFeature f){
                if(f==null||f.type!=1||f.generated||f.minHeight>.25f||
                   f.streetShell is not (StreetShell.Original or StreetShell.Setback)||
                   !entries.TryGetValue(f.seed,out var first)||Vendome.Lookup(f)!=null)return null;
                for(var a=first;a!=null;a=a.next)if(a.Fits(f))return a;
                return null;
            }
            void Bind(RealRegion map,List<MapFeature> buildings){
                foreach(var f in buildings){
                    if(f.pickBounds.size.x<=0)continue; // replaced by an authored monument
                    var a=Find(f);
                    if(a==null)continue;
                    districts[RealRegion.Chunk(f.tile)]=true;
                    Buildings++;
                    for(var item=a;item!=null;item=item.otherEdge){
                        Matched++;
                        // The map already resolved building and business names.
                        if(f.name==null&&!string.IsNullOrEmpty(item.address))f.name=item.address;
                    }
                    var hi=f.pickBounds.max;
                    float top=a.eave+4.75f;
                    hi.y=Max(hi.y,top);
                    f.pickBounds.SetMinMax(f.pickBounds.min,hi);
                    map.heights[f.tile]=Max(map.heights[f.tile],top);
                }
            }
            // Explicit QA only. Ordinary map loads never parse nonresident floors.
            void Check(){
                using var stream=File.OpenRead(path);
                foreach(var group in entries.Values)
                    for(var a=group;a!=null;a=a.next)Decode(stream,a);
            }
            internal Site[] Lookup(MapFeature f)=>Decode(Find(f));
            internal Site[] Decode(Frontage a){
                if(a==null)return null;
                var data=System.Threading.Volatile.Read(ref a.decoded);
                if(data==null){
                    lock(a){
                        data=a.decoded;
                        if(data==null){
                            try{
                                using var stream=File.OpenRead(path);
                                data=Decode(stream,a);
                            }catch(Exception e) when(e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException){
                                if(System.Threading.Interlocked.Increment(ref warnings)<=3)
                                    Debug.LogWarning($"StreetVisionParis fallback {a.seed} {e.Message}");
                                data=Array.Empty<Site>();
                            }
                            lock(recent){
                                if(recent.Count>=Keep){
                                    var old=recent.Dequeue();
                                    System.Threading.Volatile.Write(ref old.decoded,null);
                                }
                                recent.Enqueue(a);
                                System.Threading.Volatile.Write(ref a.decoded,data);
                            }
                        }
                    }
                }
                return data.Length>0?data:null;
            }
            // Each wall is an independent raw DEFLATE stream, prefixed by the
            // exact decoded length. Never decompress a district to fetch one door.
            static byte[] Expand(byte[] bytes){
                if(bytes.Length<5)throw new InvalidDataException("Empty compressed wall");
                int n=BitConverter.ToInt32(bytes,0);
                if(n<1||n>262144)throw new InvalidDataException("Invalid wall length");
                var output=new byte[n];
                using var buffer=new MemoryStream(bytes,4,bytes.Length-4,false);
                using var zip=new DeflateStream(buffer,CompressionMode.Decompress);
                for(int pos=0;pos<n;){
                    int len=zip.Read(output,pos,n-pos);
                    if(len<=0)throw new InvalidDataException("Incomplete street wall");
                    pos+=len;
                }
                if(zip.ReadByte()!=-1)throw new InvalidDataException("Excess wall bytes");
                return output;
            }
            Site[] Decode(FileStream stream,Frontage group){
                int n=0;
                for(var a=group;a!=null;a=a.otherEdge)n++;
                var result=new Site[n];
                int i=0;
                for(var a=group;a!=null;a=a.otherEdge){
                    stream.Position=a.offset;
                    var bytes=new byte[a.size];
                    for(int j=0;j<a.size;){
                        int len=stream.Read(bytes,j,a.size-j);
                        if(len==0)throw new EndOfStreamException("Truncated Paris street survey");
                        j+=len;
                    }
                    if(packed)bytes=Expand(bytes);
                    var site=JsonUtility.FromJson<Site>(Encoding.UTF8.GetString(bytes));
                    if(!Valid(site,a))throw new InvalidDataException($"Invalid street face {a.seed} edge {a.edge}");
                    site.places??=Array.Empty<string>();
                    site.surface=0; // Captures use their own temporary texture array.
                    site.city=true;
                    if(a!=group){
                        // Corner buildings have one roofline. Keep the primary
                        // elevation and scale secondary window levels into it.
                        float scale=group.eave/site.eave;
                        site.ground*=scale;site.eave=group.eave;
                        foreach(var row in site.rows){row.bottom*=scale;row.top*=scale;}
                    }
                    result[i++]=site;
                }
                return result;
            }
            static bool Valid(Site s,Frontage a){
                if(s==null||string.IsNullOrEmpty(s.key)||s.seed!=a.seed||s.vertices!=a.vertices||s.edge!=a.edge||
                   !(Abs(s.startX-a.x)<.01f&&Abs(s.startZ-a.z)<.01f&&Abs(s.width-a.width)<.025f&&
                     Abs(s.eave-a.eave)<.01f&&s.ground>=1.5f&&s.ground<=10&&s.eave>=s.ground)||
                   s.rows==null||s.rows.Length>32||(s.rows.Length==0&&(s.ground!=s.eave||s.dormers!="none"))||s.openings==null||s.openings.Length>64||
                   s.tint==null||s.tint.Length!=3||s.bays<1||s.bays>32||s.upper_floors!=s.rows.Length)return false;
                float bottom=s.ground;
                foreach(var row in s.rows){
                    if(row==null||!(Abs(row.bottom-bottom)<.05f&&row.top>bottom+1.2f)||
                       row.x==null||row.x.Length<1||row.x.Length>32||row.w==null||row.x.Length!=row.w.Length||
                       !(row.left>=0&&row.right<=1&&row.left<=row.right))return false;
                    float prev=-1;
                    for(int i=0;i<row.x.Length;i++){
                        if(!(row.x[i]>prev&&row.x[i]>=0&&row.x[i]<=1&&row.w[i]>0&&row.w[i]<=a.width))return false;
                        prev=row.x[i];
                    }
                    bottom=row.top;
                }
                if(!(Abs(bottom-s.eave)<.05f))return false;
                foreach(var op in s.openings)
                    if(op==null||!(op.left>=0&&op.left<op.right&&op.right<=1))return false;
                return true;
            }
        }
    }
}
