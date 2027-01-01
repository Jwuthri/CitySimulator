using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.MappedStreets;

namespace Haven
{
    internal sealed partial class DistrictLife
    {
        // Broad phase on the original footprints, then an even-odd point
        // test including interior courtyards. A point hit is a review flag:
        // mapped canopies, podiums and deliberate undercrofts can overlap.
        internal sealed class Footprints
        {
            readonly Dictionary<int,List<MapFeature>> cells=new();
            internal Footprints(RealRegion region){
                foreach(var list in region.regions)if(list!=null)foreach(var f in list){
                    if(f.type!=1||f.minHeight>1.9f)continue;
                    var b=f.pickBounds;
                    for(int z=FloorToInt(b.min.z/32);z<=FloorToInt(b.max.z/32);z++)
                    for(int x=FloorToInt(b.min.x/32);x<=FloorToInt(b.max.x/32);x++){
                        if(!cells.TryGetValue(z*1024+x,out var cell))cells[z*1024+x]=cell=new();
                        cell.Add(f);
                    }
                }
            }
            internal bool Hit(Vector3 p,int needed=1,MapFeature source=null){
                if(!cells.TryGetValue(FloorToInt(p.z/32)*1024+FloorToInt(p.x/32),out var cell))return false;
                bool containsSource=source==null;
                foreach(var f in cell){
                    if(source!=null&&(source.height<=f.minHeight||f.height<=source.minHeight))continue;
                    var b=f.pickBounds;
                    if(Abs(b.center.x-p.x)>b.extents.x||Abs(b.center.z-p.z)>b.extents.z)continue;
                    bool inside=false;
                    for(int k=0;k<f.rings.Length;k++){
                        int a=f.rings[k],end=k+1<f.rings.Length?f.rings[k+1]:f.points.Length;
                        for(int i=a,j=end-1;i<end;j=i++){
                            var u=f.points[j];var v=f.points[i];
                            if((u.z>p.z)!=(v.z>p.z)&&p.x<u.x+(v.x-u.x)*(p.z-u.z)/(v.z-u.z))inside=!inside;
                        }
                    }
                    if(!inside)continue;
                    // An L-shaped building's bounds can be centred inside
                    // an entirely different stack across a courtyard.
                    if(f==source)containsSource=true;
                    if(--needed<=0&&containsSource)return true;
                }
                return false;
            }
        }

        internal readonly Footprints footprints;
        readonly HashSet<int> obstructedLanes=new();
        internal bool Obstacle(int edge)=>obstructedLanes.Contains(edge);
        internal bool InBuilding(Vector3 p)=>footprints.Hit(p);
        void CheckClearances(){
            // Survey polygons can include overhanging roofs. Avoid a flagged
            // lane when routing live cars. Keep the underlying graph intact,
            // including tunnel portals that have their own facade cutouts.
            for(int k=0;k<graph.spans.Length;k++){
                ref var s=ref graph.spans[k];
                if(s.path||s.underpass||s.y>.14f)continue;
                for(int e=k*2;e<=k*2+1;e++){
                    if(!graph.CanDrive(e))continue;
                    int samples=1+2*FloorToInt(s.length/6f);
                    var right=Right(graph.Dir(e))*graph.Offset(e,false,0);
                    for(int i=0;i<samples;i++){
                        var p=s.origin+s.dir*(s.length*((i+.5f)/samples))+right;
                        if(!InBuilding(p)||graph.PortalClearance(p))continue;
                        obstructedLanes.Add(e);break;
                    }
                }
            }
        }
    }
}
