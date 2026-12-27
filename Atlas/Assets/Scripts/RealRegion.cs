using System;
using System.IO;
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
        public readonly Vector3 focal;
        public readonly Vector3 pinnacle;
        public readonly float angle,tilt,distance,lat,lon;
        public readonly Tile[] template=new Tile[Count];
        public readonly int[] owners=new int[Count];
        public readonly string[] streets=new string[Count];
        public readonly Vector2[] centers=new Vector2[Count];
        public readonly float[] heights=new float[Count];
        public readonly List<MapFeature>[] regions=new List<MapFeature>[Chunks];
        readonly byte[] coast;
        internal byte[] CoastField => coast;
        public static int Chunk(int tile)=>tile%N/Span+tile/N/Span*Across;
        public int Owner(int i,Tile[] map){
            if((uint)i>=Count||map[i].kind==Kind.Road)return i;
            int j=owners[i];
            return j>=0&&map[j].mapped?j:i;
        }
        public string Street(int i){
            if((uint)i>=Count)return null;
            if(streets[i]!=null)return streets[i];
            int x=i%N,z=i/N;
            for(int r=1;r<=5;r++)for(int n=-r;n<=r;n++)for(int t=0;t<4;t++){
                int a=x+(t==0?r:t==1?-r:n),b=z+(t==2?r:t==3?-r:n);
                if(Inside(a,b)&&streets[Index(a,b)]!=null)return streets[Index(a,b)];
            }
            return null;
        }
        public float Shore(float x,float z){
            if(x<-.5f||z<-.5f||x>N-.5f||z>N-.5f)return -6;
            const int W=2048;
            float u=Clamp(x*4+1.5f,0,W-1.01f),v=Clamp(z*4+1.5f,0,W-1.01f);
            int i=(int)u+(int)v*W;
            u-=(int)u;v-=(int)v;
            return (Lerp(Lerp(coast[i],coast[i+1],u),Lerp(coast[i+W],coast[i+W+1],u),v)-128)/16f+.6f;
        }
        public RealRegion(int id){
            world=id;
            using var input=new MemoryStream(File.ReadAllBytes(PathFor(id)),false);
            using var r=new BinaryReader(input);
            if(r.ReadUInt32()!=0x31414854||r.ReadInt32()!=id)throw new InvalidDataException("Region format");
            lat=r.ReadSingle();lon=r.ReadSingle();
            float x=r.ReadSingle(),z=r.ReadSingle();
            angle=r.ReadSingle();tilt=r.ReadSingle();distance=r.ReadSingle();
            float elevation=id==5?118:id==11?315:id==7?169:id==9?37:id==10?54:36;
            focal=new Vector3(x,elevation,z);
            if(id==9){distance=1350;angle=54;tilt=40;}
            if(id==5){distance=890;angle=26;tilt=31;}
            if(id==11){distance=2025;angle=-22;tilt=26;}
            if(id==10){angle=-16;distance=565;tilt=32;}
            coast=r.ReadBytes(2048*2048);
            var land=r.ReadBytes(Count);var kind=r.ReadBytes(Count);var levels=r.ReadBytes(Count);
            var design=r.ReadBytes(Count);var occupants=r.ReadBytes(Count);
            for(int i=0;i<Count;i++){
                template[i]=new Tile{kind=(Kind)kind[i],land=(Land)land[i],level=levels[i],design=design[i],people=occupants[i],mapped=kind[i]!=0};
                owners[i]=r.ReadInt32();
            }
            for(int i=0;i<Count;i++)centers[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            int names=r.ReadInt32();
            for(int i=0;i<names;i++)streets[r.ReadInt32()]=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
            int n=r.ReadInt32();
            for(int j=0;j<n;j++){
                var f=new MapFeature{type=r.ReadByte(),tile=r.ReadInt32(),seed=r.ReadInt32(),height=r.ReadSingle(),minHeight=r.ReadSingle(),width=r.ReadSingle()};
                int points=r.ReadUInt16(),rings=r.ReadUInt16(),tris=r.ReadInt32();
                f.points=new Vector3[points];
                Vector3 mid=default;
                for(int i=0;i<points;i++){var v=new Vector3(r.ReadSingle(),0,r.ReadSingle());f.points[i]=v;mid+=v;}
                mid/=points;
                f.rings=rings>0?new int[rings]:Array.Empty<int>();
                f.triangles=tris>0?new int[tris]:Array.Empty<int>();
                for(int i=0;i<rings;i++)f.rings[i]=r.ReadUInt16();
                for(int i=0;i<tris;i++)f.triangles[i]=r.ReadUInt16();
                if(f.type==1){
                    f.ordinal=buildingCount++;
                    buildings.Add(null);
                    // Conservative bounds for awnings, projecting cornices and rooftop masts.
                    var bounds=new Bounds(f.points[0],Vector3.zero);
                    foreach(var point in f.points)bounds.Encapsulate(point);
                    bounds.Encapsulate(f.points[0]+Vector3.up*(f.height+(f.height>60?30:10)));
                    bounds.Expand(new Vector3(5,1,5));
                    f.pickBounds=bounds;
                    heights[f.tile]=Max(heights[f.tile],f.height);
                    float d=(mid-new Vector3(x,0,z)).sqrMagnitude;
                    if(id==11&&f.height>=709)pinnacle=mid;
                    if(id==10&&d<47*47&&f.height>12)continue;
                    if(id==5 && d<68*68 || id==8 && d<13*13 && f.height>44)continue;
                    buildings[buildingCount-1]=f;
                }
                if(f.type==2)roadCount++;
                int c=Chunk(f.tile);(regions[c]??=new List<MapFeature>()).Add(f);
            }
            // Older THA1 extracts end after the geometry. New ones keep an
            // optional index of tile fragments and parts of the same building.
            if(input.Position<input.Length && r.ReadUInt32()==0x31444c42){
                int groups=r.ReadInt32();
                for(int i=0;i<groups;i++){
                    var parts=new MapFeature[r.ReadInt32()];
                    int used=0;
                    for(int j=0;j<parts.Length;j++){
                        var f=buildings[r.ReadInt32()];
                        if(f!=null)parts[used++]=f;
                    }
                    if(used<2)continue;
                    if(used!=parts.Length)Array.Resize(ref parts,used);
                    foreach(var part in parts)part.parts=parts;
                }
            }
            ReadUses(r);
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
                lines[k]=new BusLine{stops=stops.ToArray()};
            }
            return lines;
        }
    }
}
