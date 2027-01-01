using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal readonly Dictionary<MapFeature,List<MapFeature>> openings=new();

        // A covered road often shares its footprint with a building. Keep the
        // storeys above the passage, even for a wall in a neighbouring chunk.
        void IndexOpening(MapFeature arch){
            float depth=arch.height>0?arch.height*.5f:7.2f;
            if(depth<1)return;
            var p=arch.points[0];
            var forward=(arch.points[1]-p).normalized;
            var bounds=new Bounds(p+forward*(depth*.5f)+Vector3.up*2,Vector3.one*4.6f);
            var side=MappedStreets.Right(forward)*(.5f*arch.width);
            foreach(int sign in new[]{-1,1}){
                bounds.Encapsulate(p+side*sign-forward*1.25f);
                bounds.Encapsulate(p+side*sign+forward*depth);
            }
            int center=Chunk(arch.tile),x=center%Across,z=center/Across;
            for(int j=Max(z-1,0);j<=Min(z+1,Across-1);j++)
            for(int i=Max(x-1,0);i<=Min(x+1,Across-1);i++){
                var list=regions[j*Across+i];
                if(list==null)continue;
                foreach(var f in list){
                    if(f.type!=1||f.minHeight>4.5f||!bounds.Intersects(f.pickBounds))continue;
                    if(!openings.TryGetValue(f,out var arches))openings[f]=arches=new List<MapFeature>();
                    arches.Add(arch);
                }
            }
        }
    }

    public sealed partial class Geo
    {
        internal int IndexStart=>indices.Count;

        // Subtract just the portal opening from a facade, including glazing,
        // plinths and shop fronts. Each plane emits its outside polygon and
        // passes the interior to the next plane. The lining seals the cut.
        internal void ClearPassage(int start,MapFeature arch){
            var p=arch.points[0];
            var forward=(arch.points[1]-p).normalized;
            var side=MappedStreets.Right(forward);
            float half=arch.width*.5f+.08f,depth=arch.height>0?arch.height*.5f:7.2f;
            Span<Plane> planes=stackalloc Plane[5];
            planes[0]=new Plane(Vector3.down,arch.type==2?arch.minHeight:4.49f);
            planes[1]=new Plane(forward,p-forward*1.25f);
            planes[2]=new Plane(-forward,p+forward*depth);
            planes[3]=new Plane(side,p-side*half);
            planes[4]=new Plane(-side,p+side*half);
            Span<int> inside=stackalloc int[10],rest=stackalloc int[10],outside=stackalloc int[10];
            int limit=indices.Count;
            for(int i=start;i<limit;i+=3){
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                if(a==b||a==c||b==c)continue;
                bool clear=false;
                foreach(var plane in planes){
                    if(plane.GetDistanceToPoint(verts[a])<=0&&plane.GetDistanceToPoint(verts[b])<=0&&
                       plane.GetDistanceToPoint(verts[c])<=0){clear=true;break;}
                }
                if(clear)continue;
                inside[0]=a;inside[1]=b;inside[2]=c;
                int count=3;
                indices[i+1]=indices[i+2]=a;
                foreach(var plane in planes){
                    int ni=0,no=0;
                    int last=inside[count-1];
                    float prev=plane.GetDistanceToPoint(verts[last]);
                    for(int j=0;j<count;j++){
                        int next=inside[j];
                        float d=plane.GetDistanceToPoint(verts[next]);
                        if((d>0)!=(prev>0)){
                            float t=prev/(prev-d);
                            int v=verts.Count;
                            if(kitUv?.Count>0){
                                var uv=KitUV();
                                uv.Add(Vector3.Lerp(uv[last],uv[next],t));
                            }
                            verts.Add(Vector3.Lerp(verts[last],verts[next],t));
                            normals.Add(Vector3.Lerp(normals[last],normals[next],t).normalized);
                            colors.Add(Color32.Lerp(colors[last],colors[next],t));
                            rest[ni++]=outside[no++]=v;
                        }
                        if(d>0)rest[ni++]=next;
                        else outside[no++]=next;
                        last=next;prev=d;
                    }
                    for(int j=2;j<no;j++){
                        indices.Add(outside[0]);indices.Add(outside[j-1]);indices.Add(outside[j]);
                    }
                    if(ni<3)break;
                    count=ni;
                    var swap=inside;inside=rest;rest=swap;
                }
            }
        }
    }
}
