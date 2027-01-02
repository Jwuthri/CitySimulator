using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion {internal LiveAtlas atlas;}
    internal sealed partial class LiveAtlas
    {
        readonly ushort[] population=new ushort[128*128];
        internal readonly byte[] lights;
        internal readonly List<Vector3>[] crowns=new List<Vector3>[RealRegion.Chunks];
        internal int trees;
        internal readonly Dictionary<MapFeature,Survey> facades=new();
        internal readonly struct Survey
        {
            internal readonly float x,z,w,d,h;
            internal readonly byte floors,shape,style;
            internal readonly int wall,roof;
            internal Survey(BinaryReader b){
                x=b.ReadSingle();z=b.ReadSingle();w=b.ReadSingle();d=b.ReadSingle();h=b.ReadSingle();
                floors=b.ReadByte();shape=b.ReadByte();style=b.ReadByte();wall=b.ReadInt32();roof=b.ReadInt32();
            }
        }
        static int Index(Vector3 p)=>Clamp((int)((p.x+8)/64),0,127)+128*Clamp((int)((p.z+8)/64),0,127);
        internal int People(Vector3 p)=>population[Index(p)]*3;
        internal float Light(Vector3 p)=>lights[Index(p)]/255f;
        internal readonly DistrictLife life;
        internal LiveAtlas(string folder,RealRegion map,string root){
            string local=Path.Combine(root,"District");
            using var input=new BinaryReader(File.OpenRead(Path.Combine(folder,$"Live{map.world}.bin")));
            if(input.ReadInt32()!=0x314c5441)throw new InvalidDataException("Bad atlas");
            for(int j=0;j<population.Length;j++)population[j]=input.ReadUInt16();
            lights=input.ReadBytes(population.Length);
            try{life=new DistrictLife(folder,local,map,lights);}
            catch(Exception e){
                Debug.LogWarning("District cache · "+e.Message);
                try{life=new DistrictLife(folder,folder,map,lights);}
                catch(Exception ex){Debug.LogWarning("District seed · "+ex.Message);}
            }
            if(map.world==9){
                if(File.Exists(Path.Combine(local,"Chiyoda.bin")))LoadTokyo(local);
                if(tokyo==null)LoadTokyo(folder);
                LoadTokyo(File.Exists(Path.Combine(local,"TokyoWards.bin"))?local:folder,"TokyoWards.bin");
            }
            int n=input.ReadInt32();
            if(n<1||n>300000)throw new InvalidDataException("Bad canopy size");
            for(int j=0;j<n;j++){
                var p=new Vector3(input.ReadUInt16()-8,0,input.ReadUInt16()-8);
                int tile=MappedStreets.TileAt(p);
                p.y=input.ReadUInt16()*.1f;
                if(p.y<3||p.y>30||map.Shore(p.x/16,p.z/16)<.913f)continue;
                (crowns[RealRegion.Chunk(tile)]??=new()).Add(p);trees++;
            }
            using var r=new BinaryReader(File.OpenRead(Path.Combine(folder,$"Facades{map.world}.bin")));
            if(r.ReadInt32()!=0x31434146)throw new InvalidDataException("Bad facade data");
            var cells=new Dictionary<int,List<Survey>>();
            while(r.BaseStream.Position<r.BaseStream.Length){
                var v=new Survey(r);
                int key=FloorToInt(v.x/16)+1024*FloorToInt(v.z/16);
                if(!cells.TryGetValue(key,out var rows))cells[key]=rows=new();
                rows.Add(v);
            }
            foreach(var district in map.regions){
                if(district==null)continue;
                foreach(var f in district){
                    if(f.type!=1||f.minHeight>0||f.points.Length<3)continue;
                    var lo=f.points[0];var hi=lo;
                    foreach(var p in f.points){lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
                    var c=(lo+hi)*.5f;var d=hi-lo;
                    int key=FloorToInt(c.x/16)+1024*FloorToInt(c.z/16);
                    life?.MatchChanges(f,c,d);
                    if(tokyo!=null&&f.parts==null)MatchTokyo(f,c,d,key);
                    float best=1;Survey match=default;
                    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
                        if(!cells.TryGetValue(key+x+1024*y,out var options))continue;
                        foreach(var v in options){
                            float score=(Abs(c.x-v.x)+Abs(c.z-v.z)+.55f*(Abs(d.x-v.w)+Abs(d.z-v.d)))/
                                Clamp(.22f*Min(d.x,d.z),1.6f,5f);
                            if(score<best){best=score;match=v;}
                        }
                    }
                    if(best<1)facades.Add(f,match);
                }
            }
            tokyo=null;
        }
    }
    public static partial class MappedArt
    {
        internal static void Canopy(Geo g,RealRegion map,int chunk,int level){
            // The district streamer reserves zero for an unloaded chunk. MappedArt
            // instead uses zero for close detail. Keep distant foliage culled.
            int lod=level==1?Close:level==2?Mid:level;
            map.atlas?.life?.DrawProps(g,chunk,lod);
            if(lod==Close&&map.atlas?.life==null&&map.stairs.TryGetValue(chunk,out var flights))
                foreach(var flight in flights)g.Steps(flight,map.grade);
            if(lod==Close)map.drainage?.Street(g,chunk);
            if(lod==Close)map.surveyedStreets?.DrawBoundaries(g,chunk);
            var crowns=map.atlas?.crowns[chunk];
            if(crowns==null||lod>2)return;
            var site=planting??=new Planting();
            site.IndexDistrict(map,chunk);
            foreach(var point in crowns){
                Vector3 p=new(point.x,.08f,point.z);
                if(map.unionSquare && InUnionSquare(p))continue;
                if(map.atlas.life?.TreeClear(p)==false||map.atlas.life?.HasTree(p)==true||!site.Free(p))continue;
                if(site.InBuilding(p,map,chunk,map.surveyedStreets!=null,out bool prune))continue;
                uint seed=Geo.Hash((uint)((p.x+8)*8192+p.z+8));
                Tree(g,p,point.y,seed,lod,prune);
            }
        }
    }
}
