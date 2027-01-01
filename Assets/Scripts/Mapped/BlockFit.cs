using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using UnityEngine;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal int fittedBlocks,coveredBlocks;

        // Apply after decoding BLD1. Parcel simulation and saved addresses keep
        // their survey IDs, even when a visible shell splits into several parts.
        void FitBlocks(string path,string installed,byte[] source,List<MapFeature> buildings){
            string file=Path.ChangeExtension(path,".fit");
            if(!File.Exists(file)&&installed!=null)file=Path.Combine(installed,world+".fit");
            if(!File.Exists(file))return;
            using var stream=File.OpenRead(file);
            using var gzip=new GZipStream(stream,CompressionMode.Decompress);
            using var data=new MemoryStream();
            gzip.CopyTo(data);
            var r=new RegionReader(data.ToArray());
            using var hash=SHA256.Create();
            uint format=r.ReadUInt32();
            bool streets=format==0x32544946;
            if((!streets&&format!=0x31544946)||!r.Take(32).SequenceEqual(hash.ComputeHash(source)))return;
            var replacements=new Dictionary<MapFeature,MapFeature[]>();
            int count=r.ReadInt32();
            if((uint)count>buildings.Count)throw new InvalidDataException("Building fit count");
            for(int i=0;i<count;i++){
                int index=r.ReadInt32();
                if((uint)index>=buildings.Count)throw new InvalidDataException("Building fit index");
                var old=buildings[index];
                var pieces=new MapFeature[r.ReadUInt16()];
                for(int j=0;j<pieces.Length;j++){
                    var treatment=streets?(StreetShell)r.ReadByte():StreetShell.Original;
                    if((byte)treatment>4)throw new InvalidDataException("Street shell");
                    Vector3[] brace=null;
                    if(treatment==StreetShell.Canopy)
                        brace=new[]{new Vector3(r.ReadSingle(),0,r.ReadSingle()),new Vector3(r.ReadSingle(),0,r.ReadSingle())};
                    var f=new MapFeature{type=1,seed=old.seed,tile=old.tile,fitted=true,
                        streetShell=treatment,gantry=brace,
                        minHeight=r.ReadSingle(),height=r.ReadSingle(),apartments=old.apartments};
                    int n=r.ReadUInt16(),rings=r.ReadUInt16(),indices=r.ReadInt32();
                    if(n<3||rings<1||indices<3||indices%3!=0)throw new InvalidDataException("Building fit shape");
                    f.points=new Vector3[n];
                    for(int k=0;k<n;k++)f.points[k]=new Vector3(r.ReadSingle(),0,r.ReadSingle());
                    f.rings=r.ReadIndices(rings);
                    f.triangles=r.ReadIndices(indices);
                    ShapeBounds(f,f.points[0]);
                    if(old.storefront&&j==0&&f.minHeight<.3f&&f.height>4.69f){
                        f.frontage=Frontage(f,9.2f);
                        f.storefront=f.frontage>=0;
                    }
                    pieces[j]=f;
                }
                if(old.pickBounds.size.x<=0)continue; // landmark replaced by hand-built model
                // The measured Vendôme elevations use the original ring vertices.
                // Splitting or reordering those shells would lose their window and door bindings.
                if(world==5 && (Vendome.Lookup(old)!=null||StreetVision.Lookup(old)!=null))continue;
                replacements.Add(old,pieces);
                fittedBlocks++;
                if(pieces.Length==0)coveredBlocks++;
            }
            if(r.Remaining!=0)throw new InvalidDataException("Trailing building fit data");
            List<MapFeature> Expand(IEnumerable<MapFeature> group){
                var result=new List<MapFeature>();
                foreach(var f in group){
                    if(f.type==1&&replacements.TryGetValue(f,out var shells))result.AddRange(shells);
                    else result.Add(f);
                }
                return result;
            }
            var groups=new HashSet<MapFeature[]>();
            foreach(var item in replacements){
                var group=item.Key.parts;
                if(group!=null&&!groups.Add(group))continue;
                var members=group==null?item.Value:Expand(group).ToArray();
                foreach(var f in members)f.parts=members.Length>1?members:null;
            }
            for(int i=0;i<regions.Length;i++)if(regions[i]!=null)regions[i]=Expand(regions[i]);
            var visible=Expand(buildings);
            buildings.Clear();
            buildings.AddRange(visible);
        }
    }
}
