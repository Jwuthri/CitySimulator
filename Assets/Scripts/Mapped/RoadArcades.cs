using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    public sealed partial class RealRegion
    {
        // The ground floor fit is produced before bridge grades are assigned.
        // Carry actual overhead constraints back down the deck to the banks.
        void Arcades(Dictionary<int,List<(int key,float length)>> links){
            var roofs=new Dictionary<int,List<MapFeature>>();
            int Bin(Vector3 p)=>FloorToInt(p.x/32)+1024*FloorToInt(p.z/32);
            foreach(var group in regions)if(group!=null)foreach(var b in group){
                if(b.type!=1||b.minHeight<3||b.minHeight>10)continue;
                var bounds=b.pickBounds;
                for(int x=FloorToInt((bounds.min.x-7)/32);x<=FloorToInt((bounds.max.x+7)/32);x++)
                for(int z=FloorToInt((bounds.min.z-7)/32);z<=FloorToInt((bounds.max.z+7)/32);z++){
                    int key=x+1024*z;
                    if(!roofs.TryGetValue(key,out var items))roofs[key]=items=new();
                    items.Add(b);
                }
            }
            float clearance=world==8?4.43f:3.53f;
            var spans=new List<(Vector3 a,Vector3 b,float half,float y,float roof)>();
            var queue=new Queue<int>();
            foreach(var group in regions)if(group!=null)foreach(var road in group){
                if(road.type!=2||road.width<4||road.height<0)continue;
                float baseY=road.height+.091f+road.width*.001f;
                float offset=road.minHeight!=0&&road.width<6?0:Min(road.width*.25f,1.92f);
                for(int j=1;j<road.points.Length;j++){
                    var a=road.points[j-1];var b=road.points[j];var axis=(b-a).normalized;
                    int n=Max(1,CeilToInt((b-a).magnitude/6));
                    for(int k=0;k<n;k++){
                        var p=Vector3.Lerp(a,b,(k+.5f)/n);
                        if(!roofs.TryGetValue(Bin(p),out var items))continue;
                        float roof=float.PositiveInfinity;
                        foreach(var shell in items){
                            var side=Right(axis)*offset;
                            if(HeavyRoads.Inside(shell,p)||HeavyRoads.Inside(shell,p+side)||HeavyRoads.Inside(shell,p-side))
                                roof=Min(roof,shell.minHeight);
                        }
                        if(float.IsInfinity(roof)){
                            // Continue a bridge opening into the next support
                            // even if the centre is just beyond the roof edge.
                            foreach(var shell in items){
                                if(shell.streetShell is StreetShell.Overhead or StreetShell.Canopy&&
                                   HeavyRoads.NearWall(shell,p,axis,8,2.5f))
                                    roof=Min(roof,shell.minHeight);
                            }
                        }
                        if(float.IsInfinity(roof)||roof<baseY+clearance)continue;
                        var u=Vector3.Lerp(a,b,(float)k/n);var v=Vector3.Lerp(a,b,(float)(k+1)/n);
                        float half=Max(offset+1.84f,Min(4.4f,road.width*.5f));
                        // Allow the corner of a rigid body to sweep past
                        // the jamb at a short junction under an arcade.
                        if((a-b).sqrMagnitude<9&&road.width>=6)half+=.65f;
                        spans.Add((u,v,half,baseY,roof));
                        if(road.height==0)continue;
                        void Limit(int node){
                            if(!rise.TryGetValue(node,out var y)||y+baseY+clearance<roof)return;
                            rise[node]=Max(0,roof-baseY-clearance-.32f);queue.Enqueue(node);
                        }
                        Limit(Node(a));Limit(Node(b));
                    }
                }
            }
            while(queue.Count>0){
                int n=queue.Dequeue();
                foreach(var link in links[n]){
                    float maxY=rise[n]+link.length*.057f;
                    if(rise[link.key]<=maxY)continue;
                    rise[link.key]=maxY;queue.Enqueue(link.key);
                }
            }
            foreach(var s in spans){
                var axis=(s.b-s.a).normalized;
                // Both ends of a rigid vehicle cross the neighbouring grade.
                // Leave room for the highest axle position under this roof.
                float top=Min(s.roof-.025f,s.y+clearance+.62f+(s.y>.14f?Max(Deck(s.a),Deck(s.b)):0));
                var center=(s.a+s.b)*.5f;
                int tile=Chunk(TileAt(center));
                var box=new Bounds(center,new Vector3(24,20,24));
                MapFeature cut=null;
                for(int j=Max(0,tile/Across-1);j<=Min(Across-1,tile/Across+1);j++)
                for(int i=Max(0,tile%Across-1);i<=Min(Across-1,tile%Across+1);i++){
                    var list=regions[j*Across+i];
                    if(list==null)continue;
                    foreach(var b in list){
                        if(b.type!=1||b.minHeight>=top||!b.pickBounds.Intersects(box)||b.photo!=null)continue;
                        if(world==5&&(Vendome.Lookup(b)!=null||StreetVision.Lookup(b)!=null))continue;
                        // Ground streets already have FIT2 openings. Touch the
                        // support itself and its immediate frontage, never an
                        // unrelated shell in the same block.
                        if(b.streetShell==StreetShell.Original&&
                           !HeavyRoads.NearWall(b,center,axis,6,Min(2.1f,s.half)))continue;
                        if(!HeavyRoads.Inside(b,center)&&!HeavyRoads.NearWall(b,center,axis,11,s.half))continue;
                        if(!openings.TryGetValue(b,out var arches))openings[b]=arches=new();
                        cut??=new MapFeature{type=2,width=s.half*2,minHeight=top,
                            height=((s.b-s.a).magnitude+11)*2,points=new[]{s.a-axis*4.9f,s.b}};
                        arches.Add(cut);
                    }
                }
            }
        }
    }
}
