using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;
using static Haven.RealRegion;
using Object=UnityEngine.Object;
namespace Haven
{
    // One renderable per district. Detail changes and demolition never rebuild the entire region.
    sealed partial class RegionView:IDisposable
    {
        readonly Transform root;
        readonly Material finish=new Material(Resources.Load<Shader>("AtlasGeometry"));
        readonly Tile[] tiles;
        readonly RealRegion source;
        readonly Geo geometry=new Geo();
        readonly MeshFilter[] filters=new MeshFilter[Chunks];
        readonly Mesh[] meshes=new Mesh[Chunks];
        readonly byte[] detail=new byte[Chunks];
        readonly bool[] dirty=new bool[Chunks];
        readonly Mesh landmark;
        readonly Geo monument;
        readonly Transform monumentTransform;
        readonly int landmarkLot;
        public RegionView(Transform parent,Tile[] lots,Material city,float[] heights){
            tiles=lots;root=parent;source=Current;
            if(source.world==9)FindPlatforms();
            if(source.world==5||source.world==8||source.world==10||source.world==11){
                bool paris=source.world==5;
                var geo=new Geo();
                if(source.world==10)MapMonuments.Basilica(geo);
                else if(source.world==11)MapMonuments.Spire(geo);
                else Landmarks.Draw(geo,paris?1:4,0);
                monument=geo;landmark=geo.Bake();
                var item=Create("Monument",city);item.sharedMesh=landmark;
                item.transform.position=source.world==11?source.pinnacle:new Vector3(source.focal.x,.01f,source.focal.z);
                if(paris || source.world==8 || source.world==10){
                    var lamps=new MaterialPropertyBlock();
                    lamps.SetFloat("_Floodlight",paris ? .77f:.52f);
                    item.GetComponent<MeshRenderer>().SetPropertyBlock(lamps);
                }
                monumentTransform=item.transform;
                landmarkLot=Index(RoundToInt(source.focal.x/Size),RoundToInt(source.focal.z/Size));
                item.transform.localScale=Vector3.one*(paris?3.18f:1);
                item.transform.rotation=Quaternion.Euler(0,paris?36:source.world==8?5:0,0);
            }
            for(int i=0;i<Count;i++)if(tiles[i].mapped)heights[i]=source.heights[i];
        }
        public void Invalidate(int tile)=>dirty[Chunk(tile)]=true;
        MeshFilter Create(string name,Material material){
            var go=new GameObject(name);go.transform.SetParent(root,false);
            go.AddComponent<MeshRenderer>().sharedMaterial=material;
            return go.AddComponent<MeshFilter>();
        }
        public void Render(Camera cam,float distance,bool high,bool initial=false){
            Vector3 p=cam.transform.position;
            var aim=cam.transform.forward;
            var focus=p+aim*distance;
            float budget=initial?float.PositiveInfinity:Time.realtimeSinceStartup+0.0026f;
            float far=Min(12500,Max(2050,distance*1.16f+1800));
            int count=0;
            for(int i=0;i<Chunks;i++){
                if(source.regions[i]==null)continue;
                float x=(i%Across+.5f)*256,z=(i/Across+.5f)*256;
                float d2=(x-focus.x)*(x-focus.x)+(z-focus.z)*(z-focus.z);
                if(d2>far*far&&!dirty[i]){
                    if(filters[i]&&filters[i].gameObject.activeSelf)filters[i].gameObject.SetActive(false);
                    continue;
                }
                float b2=(x-p.x)*(x-p.x)+(z-p.z)*(z-p.z)+p.y*p.y;
                int lod=high&&b2<Square(detail[i]==1?470:410)?1:b2<Square((detail[i]==2?1600:1460)*(high?1:.78f))?2:3;
                if(filters[i]&&!filters[i].gameObject.activeSelf)filters[i].gameObject.SetActive(true);
                if(detail[i]==lod&&!dirty[i])continue;
                if(!dirty[i]&&!initial && count>0&&(count>=10||Time.realtimeSinceStartup>budget))continue;
                if(!filters[i])filters[i]=Create("Map district "+i,finish);
                detail[i]=(byte)lod;dirty[i]=false;
                geometry.Clear();geometry.low=lod!=1;
                foreach(var f in source.regions[i]){
                    if(f.type==1){
                        if(f.site!=null){RebuildSite.Pave(geometry,f);continue;}
                        if(!tiles[f.tile].mapped)continue;
                    }
                    Emit(geometry,f,lod);
                }
                if(meshes[i])Object.Destroy(meshes[i]);
                Mesh m=geometry.Bake();m.UploadMeshData(true);
                filters[i].sharedMesh=meshes[i]=m;
                count++;
            }
        }
        static float Square(float v)=>v*v;
        public void Dispose(){
            foreach(Mesh m in meshes)if(m)Object.Destroy(m);
            foreach(var train in platforms)if(train!=null)Object.Destroy(train.carriage);
            if(landmark)Object.Destroy(landmark);
            Object.Destroy(finish);
        }
    }
}
