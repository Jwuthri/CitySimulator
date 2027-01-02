using System;
using System.IO;
using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;
namespace Haven
{
    // ODbL data files are kept separate from the game and read only for the chosen region.
    public sealed partial class RealRegion
    {
        public const int Span=16,Across=N/Span,Chunks=Across*Across;
        public static RealRegion Current;
        public static bool Active=>Bay.World>=5 && Current!=null && Current.world==Bay.World;
        public static string PathFor(int id,string ext=".city")=>Path.Combine(Application.streamingAssetsPath,"Regions",id+ext);
        public readonly int world,buildingCount,roadCount;
        internal readonly MappedArt.Corners corners=new MappedArt.Corners();
        public readonly bool mixedUse;
        internal readonly bool unionSquare;
        public readonly Vector3 focal;
        public readonly Vector3 pinnacle;
        public readonly float angle,tilt,distance,lat,lon;
        public readonly Tile[] template=new Tile[Count];
        public readonly int[] owners=new int[Count];
        public readonly string[] streets=new string[Count];
        public readonly Vector2[] centers=new Vector2[Count];
        public readonly float[] heights=new float[Count];
        internal readonly bool[] metroClearance=new bool[Count];
        public readonly List<MapFeature>[] regions=new List<MapFeature>[Chunks];
        readonly byte[] coast;
        internal byte[] CoastField=>coast;
        public static int Chunk(int tile)=>tile%N/Span+tile/N/Span*Across;
        public int Owner(int i,Tile[] map){
            if((uint)i>=Count||map[i].kind==Kind.Road)return i;
            int j=owners[i];
            return j>=0&&map[j].mapped?j:i;
        }
        public string Street(int i){
            if((uint)i>=Count)return null;
            if(template[i].kind==Kind.Road)return streets[i];
            return NearbyStreet(Pos(i%N,i/N));
        }
        public float Shore(float x,float z){
            if(x<-.5f||z<-.5f||x>N-.5f||z>N-.5f)return -6;
            const int W=2048;
            float u=Clamp(x*4+1.5f,0,W-1.01f),v=Clamp(z*4+1.5f,0,W-1.01f);
            int i=(int)u+(int)v*W;
            u-=(int)u;v-=(int)v;
            return (Lerp(Lerp(coast[i],coast[i+1],u),Lerp(coast[i+W],coast[i+W+1],u),v)-128)/16f+.6f;
        }
        // Decode the selected map from one buffer. Only the caller on Unity's
        // thread may resolve streamingAssetsPath or publish Current.
        // A spectator survey belongs to this exact region instance. Restoring
        // a saved city also restores its own original street and hub database.
        internal string liveSurvey;
        internal static string SurveyFolder=>Current?.liveSurvey??Path.Combine(Application.streamingAssetsPath,"Regions");
        internal static Task<RealRegion> ReadAsync(int id,bool unionSquare=false){
            string path=PathFor(id);
            return Task.Run(()=>new RealRegion(id,true,path,unionSquare));
        }
        internal static RealRegion ReadLiveSurvey(string folder,string installed)=>new RealRegion(5,true,Path.Combine(folder,"5.city"),labels:installed){liveSurvey=folder};
        ref struct RegionReader {
            ReadOnlySpan<byte> bytes;
            public RegionReader(byte[] file){bytes=file;}
            public int Remaining=>bytes.Length;
            public ReadOnlySpan<byte> Take(int size){
                if((uint)size>bytes.Length)throw new EndOfStreamException("Incomplete region");
                var part=bytes.Slice(0,size);
                bytes=bytes.Slice(size);
                return part;
            }
            public byte ReadByte()=>Take(1)[0];
            public ushort ReadUInt16()=>BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
            public uint ReadUInt32()=>BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
            public int ReadInt32()=>BinaryPrimitives.ReadInt32LittleEndian(Take(4));
            public float ReadSingle()=>BitConverter.Int32BitsToSingle(ReadInt32());
            public int[] ReadIndices(int count){
                if(count==0)return Array.Empty<int>();
                var data=Take(checked(count*2));
                var result=new int[count];
                if(BitConverter.IsLittleEndian){
                    var indices=MemoryMarshal.Cast<byte,ushort>(data);
                    for(int i=0;i<indices.Length;i++)result[i]=indices[i];
                }else for(int i=0;i<count;i++)result[i]=BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(i*2));
                return result;
            }
        }
        public RealRegion(int id,bool mixedUse=true,bool unionSquare=false):this(id,mixedUse,PathFor(id),unionSquare){}
        RealRegion(int id,bool mixedUse,string path,bool unionSquare=false,string labels=null){
            grade=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-hillsFlat")>=0?null:CityGrade.Load(labels??Path.GetDirectoryName(path),id);
            this.unionSquare=id==6&&unionSquare;
            world=id;
            if(grade!=null)ReadSteps(labels??Path.GetDirectoryName(path));
            this.mixedUse=mixedUse;
            var tunnels=Path.ChangeExtension(path,".roads");
            if(labels!=null&&!File.Exists(tunnels))tunnels=Path.Combine(labels,id+".roads");
            bool hasSurvey=id>=5&&id<=11&&File.Exists(tunnels);
            var source=File.ReadAllBytes(path);
            var r=new RegionReader(source);
            if(r.ReadUInt32()!=0x31414854||r.ReadInt32()!=id)throw new InvalidDataException("Region format");
            lat=r.ReadSingle();lon=r.ReadSingle();
            float x=r.ReadSingle(),z=r.ReadSingle();
            angle=r.ReadSingle();tilt=r.ReadSingle();distance=r.ReadSingle();
            float elevation=id==5?118:id==11?315:id==7?169:id==9?37:id==10?54:36;
            focal=new Vector3(x,elevation,z);
            if(this.unionSquare){focal=new Vector3(4446.8f,3,4425.6f);distance=210;angle=9;tilt=54;}
            if(id==9){distance=1350;angle=54;tilt=40;}
            if(id==5){distance=890;angle=26;tilt=31;}
            if(id==11){distance=2025;angle=-22;tilt=26;}
            if(id==10){angle=-16;distance=565;tilt=32;}
            coast=r.Take(2048*2048).ToArray();
            var land=r.Take(Count);var kind=r.Take(Count);var levels=r.Take(Count);
            var design=r.Take(Count);var occupants=r.Take(Count);
            for(int i=0;i<Count;i++){
                template[i]=new Tile{kind=(Kind)kind[i],land=(Land)land[i],level=levels[i],design=design[i],people=occupants[i],mapped=kind[i]!=0};
            }
            if(BitConverter.IsLittleEndian){
                r.Take(Count*4).CopyTo(MemoryMarshal.AsBytes(owners.AsSpan()));
                r.Take(Count*8).CopyTo(MemoryMarshal.AsBytes(centers.AsSpan()));
            }else{
                for(int i=0;i<Count;i++)owners[i]=r.ReadInt32();
                for(int i=0;i<Count;i++)centers[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            }
            int names=r.ReadInt32();
            var streetLabels=new HashSet<string>(StringComparer.Ordinal);
            for(int i=0;i<names;i++){
                int tile=r.ReadInt32();
                string label=System.Text.Encoding.UTF8.GetString(r.Take(r.ReadByte()));
                if(!streetLabels.TryGetValue(label,out string shared))streetLabels.Add(shared=label);
                streets[tile]=shared;
            }
            int n=r.ReadInt32();
            // BLD1 indices count every footprint in file order, including
            // the ones later replaced with bespoke monuments.
            var buildings=new List<MapFeature>();
            for(int j=0;j<n;j++){
                var f=new MapFeature{type=r.ReadByte(),tile=r.ReadInt32(),seed=r.ReadInt32(),height=r.ReadSingle(),minHeight=r.ReadSingle(),width=r.ReadSingle()};
                int points=r.ReadUInt16(),rings=r.ReadUInt16(),tris=r.ReadInt32();
                if((uint)f.tile>=Count||points==0||tris<0)throw new InvalidDataException("Region feature");
                f.points=new Vector3[points];
                Vector3 mid=default;
                for(int i=0;i<points;i++){var v=new Vector3(r.ReadSingle(),0,r.ReadSingle());f.points[i]=v;mid+=v;}
                mid/=points;
                f.rings=r.ReadIndices(rings);
                f.triangles=r.ReadIndices(tris);
                if(f.type==1){
                    buildings.Add(f);
                    heights[f.tile]=Max(heights[f.tile],f.height);
                    float d=(mid-new Vector3(x,0,z)).sqrMagnitude;
                    if(id==11&&f.height>=709)pinnacle=mid;
                    if(id==10&&d<47*47&&f.height>12)continue;
                    if(id==5 && d<68*68 || id==8 && d<13*13 && f.height>44)continue;
                    Site(f,mid);
                    if(id==5 && StreetVision.Lookup(f) is StreetVision.Site scanned){
                        heights[f.tile]=Max(heights[f.tile],scanned.Top);
                        var hi=f.pickBounds.max;
                        hi.y=Max(hi.y,scanned.Top);
                        f.pickBounds.SetMinMax(f.pickBounds.min,hi);
                    }
                    if(id==5 && Vendome.Lookup(f) is Vendome.Site site){
                        // Keep the simulation's original floor areas and occupations.
                        float top=site.eave+(f.seed==88198367?7.8f:5.6f);
                        heights[f.tile]=Max(heights[f.tile],top);
                        var hi=f.pickBounds.max;
                        hi.y=Max(hi.y,top);
                        f.pickBounds.SetMinMax(f.pickBounds.min,hi);
                    }
                }
                if(f.type==2){
                    if(f.height<0&&hasSurvey)continue; // supersedes the old Central Park subset
                    roadCount++;
                    IndexStreet(f);
                    corners.Add(f);
                    f.pickBounds=new Bounds(mid,Vector3.zero);
                    foreach(var point in f.points)f.pickBounds.Encapsulate(point);
                    // Allow for mitered bends and elevated bridge decks.
                    float margin=3*Max(1.2f,f.width);
                    f.pickBounds.Expand(new Vector3(margin,2+2*Max(0,f.height),margin));
                }
                int c=Chunk(f.tile);(regions[c]??=new List<MapFeature>()).Add(f);
            }
            // THA1 files originally ended after the geometry. Read the optional
            // table of survey fragments without affecting parcel ownership.
            if(r.Remaining>0 && r.ReadUInt32()==0x31444c42){
                int groups=r.ReadInt32();
                if((uint)groups>buildings.Count)throw new InvalidDataException("Building groups");
                for(int i=0;i<groups;i++){
                    int count=r.ReadInt32();
                    if(count<1||count>buildings.Count)throw new InvalidDataException("Building parts");
                    var parts=new MapFeature[count];
                    for(int j=0;j<count;j++){
                        int index=r.ReadInt32();
                        if((uint)index>=buildings.Count)throw new InvalidDataException("Building part index");
                        var part=buildings[index];
                        parts[j]=part;part.parts=parts;
                    }
                }
            }
            if(id>=5&&id<=11)FitBlocks(path,labels,source,buildings);
            // WalkField allocates one slot per shell, including splits.
            buildingCount=buildings.Count;
            NameBuildings(buildings,labels??Path.GetDirectoryName(path));
            if(id==5)surveyedStreets=StreetVision.ParisIndex.Load(this,labels??Path.GetDirectoryName(path),buildings);
            if(hasSurvey)LoadTunnels(tunnels);
            if(id>=5&&id<=11){GradeBridges();IndexApproaches();IndexPaint();}
        }
        static float FootprintArea(MapFeature f)=>Abs(PhotoFacade.Area(f,0,PhotoFacade.Faces(f)));
        // Prefer a principal face looking at a nearby surveyed road,
        // never an inner courtyard or a party wall simply due to length.
        int Frontage(MapFeature f,float minimum){
            int n=PhotoFacade.Faces(f),face=-1;
            float area=PhotoFacade.Area(f,0,n);
            float score=float.NegativeInfinity;
            for(int i=0;i<n;i++){
                var a=f.points[i];
                var b=f.points[i+1==n?0:i+1];
                var edge=b-a;
                float width=edge.magnitude;
                if(width<minimum)continue;
                var normal=new Vector2(edge.z,-edge.x)*(area<0?-1/width:1/width);
                var origin=new Vector2((a.x+b.x)*.5f,(a.z+b.z)*.5f);
                var target=origin+normal*13;
                int x=RoundToInt(target.x/Size),z=RoundToInt(target.y/Size);
                for(int v=z-1;v<=z+1;v++)for(int u=x-1;u<=x+1;u++){
                    if(!Inside(u,v))continue;
                    int id=Index(u,v);
                    if(template[id].kind!=Kind.Road)continue;
                    var delta=centers[id]-origin;
                    float outward=Vector2.Dot(delta,normal);
                    if(outward<2.4f || outward>25)continue;
                    float cross=Abs(normal.x*delta.y-normal.y*delta.x);
                    if(cross>outward+.25f*width)continue;
                    float rank=Min(18,width)*.38f-outward-cross*.76f;
                    if(rank<=score)continue;
                    score=rank;face=i;
                }
            }
            return face;
        }

        static void ShapeBounds(MapFeature f,Vector3 mid)
        {
            var bounds=new Bounds(mid,Vector3.zero);
            foreach(var p in f.points)bounds.Encapsulate(p);
            var lo=bounds.min;
            var hi=bounds.max;
            lo.y=Max(0,f.minHeight)-.6f;
            hi.y=f.height+(f.height>31?31:7);
            f.pickBounds.SetMinMax(lo-new Vector3(3,0,3),hi+new Vector3(3,0,3));

        }

        void Site(MapFeature f,Vector3 mid){
            ShapeBounds(f,mid);
            if(f.minHeight>.29f || f.height<=4.69f)return;
            ref Tile t=ref template[f.tile];
            // The survey describes geometry. Simulated retail is seeded by
            // owner so a group of annexes supplies just one set of jobs.
            uint roll=Geo.Hash((uint)(world*Count+f.tile));
            bool candidate=mixedUse && t.kind==Kind.Homes && t.design==1 && t.people>0 && t.level>0
                && f.height>=6.4f && roll%6==0 && !Protected(f.tile);
            if(t.kind!=Kind.Shops&&!candidate)return;
            if(FootprintArea(f)<72)return;
            f.frontage=Frontage(f,9.2f);
            if(f.frontage<0)return;
            f.storefront=true;
            if(!candidate)return;
            // Keep every household and address from the file. Only the
            // ground-floor employment capacity is new. Hiring fills t.jobs.
            f.apartments=true;
            t.design=4;
        }

        public bool Protected(int i){
            float d=(Pos(i%N,i/N)-new Vector3(focal.x,0,focal.z)).sqrMagnitude;
            return d<(world==5?4900:world==8?256:world==10?2304:world==11?1225:0);
        }
        public BusLine[] Buses(){
            // Select stops from a single connected component around the starting district.
            int center=Index(RoundToInt(focal.x/16),RoundToInt(focal.z/16));
            int best=-1;float min=999999;
            for(int i=0;i<Count;i++)if(template[i].kind==Kind.Road&&template[i].land==Land.Plain){
                float d=(Pos(center%N,center/N)-Pos(i%N,i/N)).sqrMagnitude;
                if(d<min){min=d;best=i;}
            }
            var nodes=new List<int>();var seen=new bool[Count];
            int[] offsets={1,-1,N,-N};
            if(best>=0){nodes.Add(best);seen[best]=true;}
            for(int j=0;j<nodes.Count;j++){
                int i=nodes[j];foreach(int offset in offsets){
                    int p=i+offset;
                    if((uint)p<Count&&!seen[p]&&template[p].kind==Kind.Road&&Abs(i%N-p%N)<=1){seen[p]=true;nodes.Add(p);}
                }
            }
            var lines=new BusLine[3];
            for(int k=0;k<lines.Length;k++){
                var stops=new List<int>();
                for(int j=0;j<12;j++){
                    float a=j*PI/6;
                    float u=center%N+(k==0?23:k==1?45:10)*Cos(a),v=center/N+(k==0?24:k==1?11:41)*Sin(a);
                    float nearest=99999;int node=-1;
                    foreach(int i in nodes){
                        if(template[i].land!=Land.Plain)continue;
                        float dx=i%N-u,dz=i/N-v,d=dx*dx+dz*dz;
                        if(d<nearest&&!stops.Contains(i)){nearest=d;node=i;}
                    }
                    if(node>=0)stops.Add(node);
                }
                lines[k]=new BusLine{stops=stops.ToArray(),surveyed=true};
            }
            return lines;
        }
    }
}
