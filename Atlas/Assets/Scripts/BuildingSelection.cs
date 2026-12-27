using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Each mapped part retains its own identity even when two addresses share one simulation lot.
    internal struct BuildingHit
    {
        public int lot;
        public MapFeature feature;
        public bool monument;
        public bool IsBuilding => feature!=null || monument;
    }

    sealed partial class RegionView
    {
        void Emit(Geo g,MapFeature f,int lod)
        {
            g.low=lod!=1;
            if(lod==3)MappedArt.Distant(g,f,source.world);
            else MappedArt.Draw(g,f,source.world);
        }

        // Broad phase uses already loaded districts. Replay only candidate buildings
        // into the existing scratch buffer at the same detail level as the last frame.
        internal void Pick(Ray ray,ref float best,ref BuildingHit hit)
        {
            if(monument!=null){
                Matrix4x4 inverse=monumentTransform.worldToLocalMatrix;
                Ray local=new Ray(inverse.MultiplyPoint3x4(ray.origin),inverse.MultiplyVector(ray.direction));
                float scale=monumentTransform.localScale.x;
                float limit=best/scale;
                if(landmark.bounds.IntersectRay(local) && monument.Intersect(local,ref limit)){
                    best=limit*scale;
                    hit=new BuildingHit{lot=landmarkLot,monument=true};
                }
            }
            for(int i=0;i<RealRegion.Chunks;i++){
                if(detail[i]==0 || !meshes[i].bounds.IntersectRay(ray,out float near) || near>best ||
                    !filters[i].gameObject.activeSelf)continue;
                foreach(var f in source.regions[i]){
                    if(f.type!=1 || f.site!=null || !tiles[f.tile].mapped || !f.pickBounds.IntersectRay(ray,out float t) || t>best)continue;
                    geometry.Clear();
                    Emit(geometry,f,detail[i]);
                    if(geometry.Intersect(ray,ref best))hit=new BuildingHit{lot=f.tile,feature=f};
                }
            }
        }

        bool Visible(MapFeature f)
        {
            int i=RealRegion.Chunk(f.tile);
            return f.site==null && tiles[f.tile].mapped && detail[i]!=0 && filters[i].gameObject.activeSelf;
        }

        // The preview, inspection and removal all refer to the same set of parts.
        internal int Selection(Geo draw,BuildingHit hit)
        {
            int state=1;
            void Part(MapFeature part){
                if(!Visible(part))return;
                int lod=detail[RealRegion.Chunk(part.tile)];
                state=unchecked(state*31+lod+part.seed);
                if(draw!=null)Emit(draw,part,lod);
            }
            if(hit.feature.parts!=null){
                foreach(var part in hit.feature.parts)Part(part);
            }else Part(hit.feature);
            return state;
        }

        internal Mesh Monument(out Matrix4x4 matrix){
            matrix=monumentTransform.localToWorldMatrix;
            return landmark;
        }
    }

    public sealed partial class HarborView
    {
        Mesh selectedMesh;
        Material selectionInk;
        BuildingHit lastSelection;
        int lastVersion;
        bool lastClear;

        int BlockId(int lot)=>lot%N/Block+(lot/N/Block)*Across;
        internal bool LocalBuilding(int i)=>!map[i].mapped && !fair.Has(i) &&
            ((int)map[i].kind>=2 && (!Zoned(map[i].kind)||map[i].level>0));
        void DrawLocal(int lot,bool monument)
        {
            int x=lot%N,z=lot/N;
            scratch.Clear();
            scratch.low=coarse[BlockId(lot)];
            scratch.origin=Pos(x,z);
            if(monument)Landmarks.Draw(scratch,Bay.World,lot);
            else DrawAddress(scratch,lot);
        }
        internal BuildingHit PickBuilding(Ray ray)
        {
            var hit=new BuildingHit{lot=-1};
            float best=ray.direction.y<0?Min(cam.farClipPlane,-ray.origin.y/ray.direction.y):cam.farClipPlane;
            region?.Pick(ray,ref best,ref hit);
            int landmark=region==null && Bay.World!=0?WorldCities.Landmark(Bay.World):-1;
            for(int block=0;block<blocks.Length;block++){
                if(!blocks[block] || !blocks[block].bounds.IntersectRay(ray,out float start) || start>best)continue;
                int x0=block%Across*Block,z0=block/Across*Block;
                for(int z=z0;z<z0+Block;z++)for(int x=x0;x<x0+Block;x++){
                    int lot=Index(x,z);
                    bool monument=lot==landmark;
                    if(!monument){
                        if(!LocalBuilding(lot) || Bay.Protected(lot))continue;
                        float h=heights[lot]+1;
                        var site=map[lot].infill?RealRegion.Current.Site(lot):null;
                        float w=site==null?19:site.fit.half*3+1;
                        var bounds=new Bounds((site?.Origin??Pos(x,z))+Vector3.up*(h*.5f),new Vector3(w,h+1,w));
                        if(!bounds.IntersectRay(ray,out float entry) || entry>best)continue;
                    }
                    DrawLocal(lot,monument);
                    if(scratch.Intersect(ray,ref best))hit=new BuildingHit{lot=lot,monument=monument};
                }
            }
            return hit;
        }

        RebuildSite Vacant(int lot)=>region!=null && map[lot].kind==Kind.Empty?RealRegion.Current.Site(lot):null;
        internal bool HasShape(int lot,BuildingHit hit)=>lot>=0 && (LocalBuilding(lot) || Vacant(lot)!=null ||
            (hit.lot==lot && hit.IsBuilding && (hit.monument || map[lot].mapped)));

        Mesh Shape(int lot,BuildingHit hit,bool clear,out Matrix4x4 matrix)
        {
            matrix=Matrix4x4.identity;
            if(!HasShape(lot,hit))return null;
            if(lot!=hit.lot)hit=new BuildingHit{lot=lot};
            if(hit.monument && region!=null)return region.Monument(out matrix);
            if(!map[lot].mapped)hit.feature=null;
            int version=hit.feature!=null?region.Selection(null,hit):
                unchecked((signatures[lot]*97+cached[lot])*1000+Facing(lot%N,lot/N)*2+(coarse[BlockId(lot)]?1:0));
            if(!selectedMesh || lastSelection.lot!=lot || lastSelection.feature!=hit.feature ||
                lastSelection.monument!=hit.monument || version!=lastVersion || clear!=lastClear){
                if(!selectedMesh)selectedMesh=new Mesh{name="Inspected building"};
                scratch.Clear();
                if(hit.feature!=null)region.Selection(scratch,hit);
                else if(Vacant(lot) is RebuildSite site)site.Pad(scratch);
                else DrawLocal(lot,hit.monument);
                scratch.Write(selectedMesh);
                lastSelection=hit;lastVersion=version;lastClear=clear;
            }
            return selectedMesh.vertexCount>0?selectedMesh:null;
        }

        internal bool Highlight(RenderTexture src,RenderTexture dst,int lot,BuildingHit hit,bool clear,Material finish)
        {
            var mesh=Shape(lot,hit,clear,out var world);
            if(!mesh)return false;
            if(!selectionInk)selectionInk=new Material(Resources.Load<Shader>("Selection"));
            var mask=RenderTexture.GetTemporary(src.width,src.height,0,RenderTextureFormat.R8,RenderTextureReadWrite.Linear);
            var previous=RenderTexture.active;
            try{
                Graphics.SetRenderTarget(mask);
                GL.Clear(false,true,Color.clear);
                selectionInk.SetMatrix("_PickVP",GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*cam.worldToCameraMatrix*world);
                selectionInk.SetVector("_Pixel",new Vector4(1f/src.width,1f/src.height,src.width,src.height));
                selectionInk.SetColor("_Accent",clear?new Color(1,.24f,.17f):new Color(.035f,.91f,.84f));
                selectionInk.SetPass(0);
                Graphics.DrawMeshNow(mesh,Matrix4x4.identity);
                selectionInk.SetTexture("_Mask",mask);
                if(!finish)Graphics.Blit(src,dst,selectionInk,1);
                else{
                    var scene=RenderTexture.GetTemporary(src.width,src.height,0,src.format);
                    try{
                        Graphics.Blit(src,scene,finish);
                        Graphics.Blit(scene,dst,selectionInk,1);
                    }finally{RenderTexture.ReleaseTemporary(scene);}
                }
            }finally{
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(mask);
            }
            return true;
        }
        void DisposeSelection(){
            if(selectedMesh)Object.Destroy(selectedMesh);
            if(selectionInk)Object.Destroy(selectionInk);
        }
    }
}
