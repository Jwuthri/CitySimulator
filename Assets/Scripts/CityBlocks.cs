using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace Haven
{
    // All source geometry is opaque and expressed in the same world frame.
    // Join compatible coarse meshes without changing vertices, indices, lot
    // addresses, materials or shadow passes. Never merge the close LODs.
    internal sealed class CityBlocks
    {
        const int Width=4;
        sealed class Group
        {
            internal Mesh mesh;
            internal MeshRenderer renderer;
            internal MeshRenderer[] originals;
            internal int bytes;
        }
        readonly Dictionary<int,Group> joined=new();
        readonly Queue<int> queue=new();
        readonly HashSet<int> scheduled=new();
        readonly int[] selected=new int[Width*Width];
        readonly int across,limit;
        readonly Transform root;
        readonly Mesh[] meshes;
        readonly MeshFilter[] filters;
        readonly Material material;
        readonly bool[] coarse;
        readonly bool trees;
        int bytes;
        internal int Count=>joined.Count;
        internal int Bytes=>bytes;
        internal bool Pending=>queue.Count!=0;
        internal CityBlocks(Transform root,int across,int limit,Mesh[] meshes,MeshFilter[] filters,
                            Material material,bool[] coarse=null,bool trees=false){
            this.root=root;this.across=across;this.limit=limit;this.meshes=meshes;
            this.filters=filters;this.material=material;this.coarse=coarse;this.trees=trees;
        }

        // Restore every original before an edit, LOD change or park. Never
        // wait for a replacement to show the new individual district.
        internal void Split(int i){
            int start=i%across/Width*Width+i/across/Width*Width*across;
            if(joined.Remove(start,out var old)){
                old.renderer.enabled=false;
                foreach(var r in old.originals)r.enabled=true;
                bytes-=old.bytes;
                Object.Destroy(old.mesh);
                Object.Destroy(old.renderer.gameObject);
            }
            if(scheduled.Add(start))queue.Enqueue(start);
        }

        internal void Join(double deadline){
            while(queue.Count>0&&Time.realtimeSinceStartupAsDouble<deadline){
                int start=queue.Dequeue();scheduled.Remove(start);
                int count=0,vertices=0,cost=0;
                for(int n=0;n<Width*Width;n++){
                    int i=start+n%Width+n/Width*across;
                    var mesh=meshes[i];
                    if((coarse!=null&&!coarse[i])||!mesh||mesh.vertexCount==0||!mesh.isReadable)continue;
                    if(!trees&&(!mesh.HasVertexAttribute(VertexAttribute.TexCoord1)||
                        mesh.HasVertexAttribute(VertexAttribute.TexCoord0)))continue;
                    if(vertices+mesh.vertexCount>65534)continue;
                    vertices+=mesh.vertexCount;
                    cost+=mesh.vertexCount*(trees?40:32)+(int)mesh.GetIndexCount(0)*2;
                    selected[count++]=i;
                }
                if(count<4||bytes+cost>limit)continue;
                var parts=new CombineInstance[count];
                var originals=new MeshRenderer[count];
                for(int j=0;j<count;j++){
                    int i=selected[j];
                    parts[j].mesh=meshes[i];
                    originals[j]=filters[i].GetComponent<MeshRenderer>();
                }
                var combined=new Mesh{name=trees?"Grove":"Street blocks"};
                combined.CombineMeshes(parts,true,false);
                if(combined.vertexCount!=vertices){Object.Destroy(combined);continue;}
                if(CityRendering.Overview&&CityRendering.Replay&&!trees)
                    CityRendering.CheckDistricts(parts,combined);
                combined.UploadMeshData(true);
                var go=new GameObject(combined.name);
                go.transform.SetParent(root,false);
                go.AddComponent<MeshFilter>().sharedMesh=combined;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=material;
                foreach(var r in originals)r.enabled=false;
                joined.Add(start,new Group{mesh=combined,renderer=renderer,originals=originals,bytes=cost});
                bytes+=cost;
            }
        }
        internal void Dispose(){
            foreach(var item in joined.Values)Object.Destroy(item.mesh);
        }
    }

    public sealed partial class HarborView
    {
        CityBlocks streetGroups,treeGroups;
        void SplitBlock(int i){
            streetGroups?.Split(i);
            treeGroups?.Split(i);
        }
        void JoinBlocks(bool initial){
            double deadline=initial?double.PositiveInfinity:Time.realtimeSinceStartupAsDouble+.00035;
            streetGroups?.Join(deadline);
            treeGroups?.Join(deadline);
        }
        internal int ParisGroupBytes=>region?.grouped?.Bytes??0;
        internal int RenderGroups=>(streetGroups?.Count??0)+(treeGroups?.Count??0)+(region?.grouped?.Count??0);
    }
}
