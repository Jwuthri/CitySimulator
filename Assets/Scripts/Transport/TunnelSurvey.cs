using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // The small companion file upgrades cached maps without re-numbering
        // buildings, moving parcel owners or zoning the land above a tunnel.
        internal readonly List<MapFeature> bores=new();
        internal readonly HashSet<int> mouths=new();
        internal readonly HashSet<int> boreJunctions=new();

        // Independently clipped tiles can disagree by up to one source
        // pixel. Snap only unsupported tunnel ends to another tunnel end.
        // Two explicit endpoints can also mark a change of underground layer.
        void JoinBores(){
            var tips=new List<(MapFeature road,int index)>();
            foreach(var road in bores){
                tips.Add((road,0));tips.Add((road,road.points.Length-1));
            }
            foreach(var (road,index) in tips){
                var p=road.points[index];
                int key=MappedStreets.Node(p);
                if(mouths.Contains(key)||boreJunctions.Contains(key))continue;
                float best=.81f*.81f;
                var match=p;
                foreach(var (other,k) in tips){
                    if(other.points==road.points)continue;
                    var q=other.points[k];
                    int node=MappedStreets.Node(q);
                    if(mouths.Contains(node))continue;
                    if(node==key){match=q;best=0;break;}
                    float sq=(p-q).sqrMagnitude;
                    if(sq>=best||other.height!=road.height)continue;
                    var a=road.points[index==0?1:index-1]-p;
                    var b=other.points[k==0?1:k-1]-q;
                    if(sq>.24f*.24f&&Vector3.Dot(a.normalized,b.normalized)>-.45f)continue;
                    match=q;best=sq;
                }
                if(best>=.81f*.81f)continue;
                if(best>0)road.points[index]=match;
                boreJunctions.Add(MappedStreets.Node(match));
            }
            // Simplification may leave a branch ending against the middle
            // of a straight line. Only split an unambiguous T, never two
            // crossing lines or the parallel carriageway next to the ramp.
            foreach(var (road,end) in tips){
                int index=end==0?0:road.points.Length-1;
                var p=road.points[index];
                int key=MappedStreets.Node(p);
                if(mouths.Contains(key)||boreJunctions.Contains(key)||
                   p.x<=-7.99f||p.z<=-7.99f||p.x>=8183.99f||p.z>=8183.99f)continue;
                var approach=(p-road.points[index==0?1:index-1]).normalized;
                MapFeature target=null;
                int segment=0;
                Vector3 landing=p;
                float best=.81f*.81f;
                void Inspect(MapFeature other){
                    if(other==road||other.type!=2||other.width<4||
                       other.height!=0&&other.height!=road.height)return;
                    for(int j=1;j<other.points.Length;j++){
                        var a=other.points[j-1];var b=other.points[j];
                        if(p.x<Min(a.x,b.x)-.81f||p.x>Max(a.x,b.x)+.81f||
                           p.z<Min(a.z,b.z)-.81f||p.z>Max(a.z,b.z)+.81f)continue;
                        var v=b-a;
                        if(v.sqrMagnitude<.0169f)continue;
                        float t=Clamp01(Vector3.Dot(p-a,v)/v.sqrMagnitude);
                        var q=a+v*t;
                        bool vertex=false;
                        if((q-a).sqrMagnitude<.04f){q=a;vertex=true;}
                        else if((q-b).sqrMagnitude<.04f){q=b;vertex=true;}
                        float d=(q-p).sqrMagnitude;
                        if(d>=best)continue;
                        // A directed on-ramp may merge at a shallow angle
                        // underground. Never snap one to a road above it.
                        float dot=Vector3.Dot(approach,v.normalized);
                        bool merge=other.height<0&&road.minHeight!=0&&other.minHeight!=0&&
                            dot*other.minHeight*road.minHeight*(index==0?-1:1)>.5f;
                        if(!merge&&d>.24f*.24f&&(Abs(dot)>.5f||d>.56f*.56f||vertex))continue;
                        best=d;target=other;segment=vertex?0:j;landing=q;
                    }
                }
                foreach(var other in bores)Inspect(other);
                if(target==null)foreach(var list in regions)if(list!=null)foreach(var other in list)Inspect(other);
                if(target==null)continue;
                if(segment!=0){
                    var line=new List<Vector3>(target.points);
                    line.Insert(segment,landing);target.points=line.ToArray();
                }
                road.points[index]=landing;
                if(target.height==0)mouths.Add(MappedStreets.Node(landing));
            }
        }

        void LoadTunnels(string file){
            var input=new RegionReader(File.ReadAllBytes(file));
            if(input.ReadUInt32()!=0x314e5554||input.ReadInt32()!=world)
                throw new InvalidDataException("Wrong underground road survey");
            int count=input.ReadInt32();
            if((uint)count>100000)throw new InvalidDataException("Invalid tunnel count");
            var ends=new HashSet<int>();
            for(int i=0;i<count;i++){
                float width=input.ReadSingle();
                int way=input.ReadInt32(),layer=input.ReadInt32(),n=input.ReadInt32();
                if(!(width>=4&&width<=32)||n<2||n>65536||way< -1||way>1)
                    throw new InvalidDataException("Invalid tunnel section");
                var points=new Vector3[n];
                for(int j=0;j<n;j++){
                    points[j]=new Vector3(input.ReadSingle(),0,input.ReadSingle());
                    if(!(points[j].sqrMagnitude<140000000))throw new InvalidDataException("Tunnel coordinate");
                }
                bores.Add(new MapFeature{type=2,points=points,minHeight=way,height=Min(-1,layer),width=width,seed=911000+i});
                ends.Add(MappedStreets.Node(points[0]));
                ends.Add(MappedStreets.Node(points[^1]));
            }
            if(input.Remaining!=0)throw new InvalidDataException("Trailing tunnel data");
            foreach(var list in regions)if(list!=null)foreach(var f in list){
                if(f.type!=2||f.height<0)continue;
                // A mapped service drive is normally excluded from car
                // routing. Retain only actual continuations of a passage.
                if(f.width>=3.89f&&f.width<4&&f.height==0&&
                    (ends.Contains(MappedStreets.Node(f.points[0]))||ends.Contains(MappedStreets.Node(f.points[^1]))))
                    f.width=4;
                if(f.width<4)continue;
                foreach(var p in f.points){
                    int key=MappedStreets.Node(p);
                    if(ends.Contains(key))mouths.Add(key);
                }
            }
            JoinBores();
            // Emit only the mouths, each owned by the chunk at that end.
            // Intermediate vector-tile cuts never get walls or a second ramp.
            var placed=new HashSet<int>();
            var portals=new List<MapFeature>();
            foreach(var f in bores){
                Place(f,0,1);
                Place(f,f.points.Length-1,-1);
            }
            void Place(MapFeature f,int i,int step){
                var mouth=f.points[i];
                int key=MappedStreets.Node(mouth);
                if(!mouths.Contains(key)||!placed.Add(key))return;
                int j=i+step;
                while((uint)(j+step)<f.points.Length&&(f.points[j]-mouth).sqrMagnitude<9)j+=step;
                int tile=MappedStreets.TileAt(mouth);
                // A short covered street (often a building passage) needs
                // a single continuous ceiling with daylight at the far end.
                int other=step>0?f.points.Length-1:0;
                float chord=(mouth-f.points[other]).magnitude;
                bool arcade=chord>0&&chord<=20&&mouths.Contains(MappedStreets.Node(f.points[other]));
                if(arcade)j=other;
                var portal=new MapFeature{type=6,tile=tile,width=f.width,minHeight=f.minHeight*step,height=arcade?chord:0,
                    seed=f.seed,points=new[]{mouth,f.points[j]}};
                // Road-class width estimates can be wider than the separation
                // of twin one-way bores. Allow room for a shared central pier.
                if(portal.minHeight!=0)foreach(var twin in portals){
                    if(twin.minHeight*portal.minHeight>=0)continue;
                    var inward=(portal.points[1]-mouth).normalized;
                    var gap=twin.points[0]-mouth;
                    if(gap.sqrMagnitude>16*16||Abs(Vector3.Dot(inward,gap))>2.5f||
                       Vector3.Dot(inward,(twin.points[1]-twin.points[0]).normalized)<.94f)continue;
                    float split=Abs(Vector3.Dot(MappedStreets.Right(inward),gap));
                    if(split<4.2f||split>(portal.width+twin.width)*.5f+1.4f)continue;
                    float lane=Max(4f,split-1.44f);
                    portal.width=Min(portal.width,lane);twin.width=Min(twin.width,lane);
                    f.width=Min(f.width,lane);
                    var partner=bores[twin.seed-911000];
                    partner.width=Min(partner.width,lane);
                }
                portals.Add(portal);
                IndexOpening(portal);
                (regions[Chunk(tile)]??=new List<MapFeature>()).Add(portal);
            }
        }

        internal IEnumerable<MapFeature> RoadLines(){
            foreach(var list in regions)if(list!=null)foreach(var feature in list)
                if(feature.type==2||feature.type==5)yield return feature;
            foreach(var bore in bores)yield return bore;
        }
    }
}
