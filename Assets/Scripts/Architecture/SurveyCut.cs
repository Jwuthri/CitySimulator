using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    // The original terrain grid stays at the beginning of the vertex buffer.
    // Only boundary triangles need new vertices. Regrading and subsequent
    // rebuilds always start from the original grid, never from an earlier cut.
    internal sealed class SurveyCut
    {
        const int GridVertices=65*65;
        Vector3 origin;
        readonly List<Vector3> positions=new(),normals=new();
        readonly List<Color32> colors=new();
        readonly List<Face> masks=new();
        readonly List<int> fragments=new(),next=new();
        readonly int[] inside=new int[7],outside=new int[7],source=new int[7];
        internal bool Active=>masks.Count>0;
        internal static bool Extended(Mesh mesh)=>mesh.vertexCount>GridVertices;

        readonly struct Face
        {
            internal readonly Vector3 a,b,c;
            internal readonly Rect box;
            internal Face(Vector3 a,Vector3 b,Vector3 c){
                this.a=a;this.b=b;this.c=c;
                var min=Vector3.Min(a,Vector3.Min(b,c));var max=Vector3.Max(a,Vector3.Max(b,c));
                box=Rect.MinMaxRect(min.x,min.z,max.x,max.z);
            }
        }

        internal void Begin(Mesh patch,List<ParcelExcavation> sites){
            masks.Clear();
            if(sites==null&&!Extended(patch))return;
            patch.GetVertices(positions);patch.GetNormals(normals);patch.GetColors(colors);
            if(Extended(patch)){
                positions.RemoveRange(GridVertices,positions.Count-GridVertices);
                normals.RemoveRange(GridVertices,normals.Count-GridVertices);
                colors.RemoveRange(GridVertices,colors.Count-GridVertices);
            }
            // Keep all intermediate edge intersections close to zero. In a
            // remote district, repeated operations on world coordinates can
            // move an intersection onto the wrong side of the next edge.
            origin=sites==null?Vector3.zero:positions[GridVertices/2];
            origin.y=0;
            if(sites==null)return;
            for(int i=0;i<positions.Count;i++)positions[i]-=origin;
            foreach(var site in sites)foreach(var t in site.Triangles){
                var p=site.Ring;
                masks.Add(new Face(p[t.x]-origin,p[t.y]-origin,p[t.z]-origin));
            }
        }
        internal void Write(Mesh patch){
            // The old index buffer may reference vertices beyond the new end.
            patch.SetTriangles(System.Array.Empty<int>(),0,false);
            if(positions.Count>65534)patch.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            for(int i=0;i<positions.Count;i++)positions[i]+=origin;
            patch.SetVertices(positions);patch.SetNormals(normals);patch.SetColors(colors);
        }
        static float Side(Vector3 a,Vector3 b,Vector3 p)=>
            (b.z-a.z)*(p.x-a.x)-(b.x-a.x)*(p.z-a.z);
        int Between(int i,int j,float f){
            if(f<=.00001f)return i;
            if(f>=.99999f)return j;
            int k=positions.Count;
            positions.Add(Vector3.Lerp(positions[i],positions[j],f));
            normals.Add(Vector3.Lerp(normals[i],normals[j],f).normalized);
            colors.Add(Color32.Lerp(colors[i],colors[j],f));
            return k;
        }

        // Split a convex remainder along the next inward-facing edge. Emit
        // its outside part once. Only the inside passes to the next edge.
        int Split(int count,Vector3 a,Vector3 b){
            int n=0,m=0,prev=source[count-1];
            float d=Side(a,b,positions[prev]);
            for(int j=0;j<count;j++){
                int curr=source[j];float e=Side(a,b,positions[curr]);
                if((d<0)!=(e<0)){
                    int k=Between(prev,curr,d/(d-e));
                    outside[m++]=k;inside[n++]=k;
                }
                if(e<0)outside[m++]=curr;else inside[n++]=curr;
                prev=curr;d=e;
            }
            for(int j=2;j<m;j++){
                int u=outside[0],v=outside[j-1],w=outside[j];
                if(Side(positions[u],positions[v],positions[w])<=.000001f)continue;
                next.Add(u);next.Add(v);next.Add(w);
            }
            System.Array.Copy(inside,source,n);
            return n;
        }
        static bool Separated(Vector3 a,Vector3 b,in Face tri)=>
            Side(a,b,tri.a)<=0&&Side(a,b,tri.b)<=0&&Side(a,b,tri.c)<=0;
        internal void Trim(int a,int b,int c,List<int> output){
            var bounds=new Face(positions[a],positions[b],positions[c]).box;
            fragments.Clear();fragments.Add(a);fragments.Add(b);fragments.Add(c);
            foreach(var cut in masks){
                if(!bounds.Overlaps(cut.box))continue;
                next.Clear();
                for(int i=0;i<fragments.Count;i+=3){
                    int x=fragments[i],y=fragments[i+1],z=fragments[i+2];
                    var f=new Face(positions[x],positions[y],positions[z]);
                    if(Separated(cut.a,cut.b,f)||Separated(cut.b,cut.c,f)||Separated(cut.c,cut.a,f)||
                       Separated(f.a,f.b,cut)||Separated(f.b,f.c,cut)||Separated(f.c,f.a,cut)){
                        next.Add(x);next.Add(y);next.Add(z);continue;
                    }
                    source[0]=x;source[1]=y;source[2]=z;
                    int n=Split(3,cut.a,cut.b);
                    if(n>=3)n=Split(n,cut.b,cut.c);
                    if(n>=3)Split(n,cut.c,cut.a);
                }
                if(next.Count==0)return;
                fragments.Clear();fragments.AddRange(next);
            }
            // Conversion back to the world's float grid can collapse a
            // hairline fragment. Never submit a reversed triangle to Unity.
            for(int j=0;j<fragments.Count;j+=3){
                int x=fragments[j],y=fragments[j+1],z=fragments[j+2];
                if(Side(positions[x]+origin,positions[y]+origin,positions[z]+origin)<=0)continue;
                output.Add(x);output.Add(y);output.Add(z);
            }
        }
    }
}
