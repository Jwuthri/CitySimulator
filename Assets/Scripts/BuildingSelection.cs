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

        static bool WithinRay(Bounds bounds,Ray ray,float best) =>
            bounds.Contains(ray.origin) || bounds.IntersectRay(ray,out float near) && near<best;

        // Broad phase uses already loaded districts. Replay only candidate buildings
        // into the existing scratch buffer at the same detail level as the last frame.
        internal void Pick(Ray ray,ref float best,ref BuildingHit hit)
        {
            if(monument!=null){
                Matrix4x4 inverse=monumentTransform.worldToLocalMatrix;
                Ray local=new Ray(inverse.MultiplyPoint3x4(ray.origin),inverse.MultiplyVector(ray.direction));
                float scale=monumentTransform.localScale.x;
                float limit=best/scale;
                if(WithinRay(landmark.bounds,local,limit) && monument.Nearest(local,ref limit)){
                    best=limit*scale;
                    hit=new BuildingHit{lot=landmarkLot,monument=true};
                }
            }
            for(int i=0;i<RealRegion.Chunks;i++){
                if(!shown[i] || detail[i]==0 || !WithinRay(meshes[i].bounds,ray,best))continue;
                foreach(var f in source.regions[i]){
                    if(f.type!=1 || !tiles[f.tile].mapped || !WithinRay(f.pickBounds,ray,best))continue;
                    geometry.Clear();
                    Emit(geometry,f,detail[i]);
                    if(geometry.Nearest(ray,ref best))hit=new BuildingHit{lot=f.tile,feature=f};
                }
            }
        }

        bool Visible(MapFeature f)
        {
            int i=RealRegion.Chunk(f.tile);
            return tiles[f.tile].mapped && shown[i] && detail[i]!=0;
        }

        // Service links, resident addresses and the bulldozer can select by lot
        // without a pointer ray. Cache the largest footprint at that address.
        int lookupLot=-1;
        BuildingHit lookupHit;
        internal BuildingHit BuildingAt(int lot)
        {
            if(lot==lookupLot)return lookupHit;
            lookupLot=lot;
            lookupHit=new BuildingHit{lot=lot};
            if(monument!=null && lot==landmarkLot){
                lookupHit.monument=true;
                return lookupHit;
            }
            var features=source.regions[RealRegion.Chunk(lot)];
            if(features==null)return lookupHit;
            float largest=-1;
            foreach(var f in features){
                if(f.type!=1 || f.tile!=lot)continue;
                var size=f.pickBounds.size;
                float area=size.x*size.z;
                if(area<=largest)continue;
                largest=area;lookupHit.feature=f;
            }
            return lookupHit;
        }

        // Bulldozing still operates on lots. Show *every* structure that would
        // actually disappear. Inspection instead follows the clicked building.
        internal int Selection(Geo draw,BuildingHit hit,bool clear)
        {
            int state=1;
            void Part(MapFeature part){
                if(!Visible(part))return;
                int lod=detail[RealRegion.Chunk(part.tile)];
                state=unchecked(state*31+lod+part.seed);
                if(draw!=null)Emit(draw,part,lod);
            }
            if(clear){
                int index=RealRegion.Chunk(hit.lot);
                if(!shown[index] || detail[index]==0)return 0;
                if(draw!=null)foreach(var f in source.regions[index])
                    if(f.type==1 && f.tile==hit.lot)Part(f);
                return detail[index];
            }else if(hit.feature.parts!=null){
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
        // PickSurface owns ray tests, including competition with street actors.
        internal BuildingHit lastSurfaceHit;
        Mesh selectedMesh;
        Material selectionInk;
        BuildingHit lastSelection;
        int lastVersion;
        bool lastClear;

        int BlockId(int lot)=>lot%N/Block+(lot/N/Block)*Across;
        bool LocalBuilding(int i)=>!map[i].mapped && !fair.Has(i) &&
            ((int)map[i].kind>=2 && (!Zoned(map[i].kind)||map[i].level>0));
        void DrawLocal(int lot,bool monument)
        {
            int x=lot%N,z=lot/N;
            scratch.Clear();
            scratch.low=coarse[BlockId(lot)];
            scratch.origin=Pos(x,z);
            if(monument)Landmarks.Draw(scratch,Bay.World,lot);
            else{
                scratch.origin=Footprint.At(lot,map[lot]).Center;
                scratch.yaw=LotFacing(lot,map[lot]);
                Architecture.Draw(scratch,map[lot],StyleSeed(x,z));
            }
        }
        BuildingHit SelectionFor(int lot)
        {
            if((uint)lot>=Count)return default;
            if(region==null){
                bool landmark=Bay.World!=0 && WorldCities.Landmark(Bay.World)==lot;
                return new BuildingHit{lot=lot,monument=landmark};
            }
            if(lastSurfaceHit.lot==lot && lastSurfaceHit.IsBuilding &&
               (lastSurfaceHit.monument || map[lot].mapped))return lastSurfaceHit;
            if(map[lot].mapped || Bay.Protected(lot))return region.BuildingAt(lot);
            return new BuildingHit{lot=lot};
        }

        internal bool HasShape(int lot)=> (uint)lot<Count &&
            (LocalBuilding(lot) || SelectionFor(lot).IsBuilding);

        Mesh Shape(int lot,BuildingHit hit,bool clear,out Matrix4x4 matrix)
        {
            matrix=Matrix4x4.identity;
            if(!hit.IsBuilding && !LocalBuilding(lot))return null;
            if(hit.monument && region!=null)return region.Monument(out matrix);
            int version=hit.feature!=null?region.Selection(null,hit,clear):
                unchecked((signatures[lot]*97+cached[lot])*1000+LotFacing(lot,map[lot])*2+(coarse[BlockId(lot)]?1:0));
            if(!selectedMesh || lastSelection.lot!=lot || lastSelection.feature!=hit.feature ||
                lastSelection.monument!=hit.monument || version!=lastVersion || clear!=lastClear){
                if(!selectedMesh)selectedMesh=new Mesh{name="Inspected building"};
                scratch.Clear();
                if(hit.feature!=null)region.Selection(scratch,hit,clear);
                else DrawLocal(lot,hit.monument);
                scratch.Write(selectedMesh);
                lastSelection=hit;lastVersion=version;lastClear=clear;
            }
            return selectedMesh.vertexCount>0?selectedMesh:null;
        }

        // Return false when the caller should run the normal scene blit.
        internal bool Highlight(RenderTexture src,RenderTexture dst,int lot,Material finish=null,bool clear=false)
        {
            if((uint)lot>=Count)return false;
            var mesh=Shape(lot,SelectionFor(lot),clear,out var world);
            if(!mesh)return false;
            if(!selectionInk){
                var shader=Resources.Load<Shader>("Selection");
                if(!shader || !shader.isSupported)return false;
                selectionInk=new Material(shader);
            }
            var format=SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)?
                RenderTextureFormat.R8:RenderTextureFormat.ARGB32;
            var mask=RenderTexture.GetTemporary(src.width,src.height,0,format,RenderTextureReadWrite.Linear);
            mask.wrapMode=TextureWrapMode.Clamp;
            var previous=RenderTexture.active;
            try{
                Graphics.SetRenderTarget(mask);
                GL.Clear(false,true,Color.clear);
                selectionInk.SetMatrix("_PickVP",GL.GetGPUProjectionMatrix(cam.projectionMatrix,true)*cam.worldToCameraMatrix*world);
                selectionInk.SetVector("_Pixel",new Vector4(1f/src.width,1f/src.height,src.width,src.height));
                selectionInk.SetColor("_Accent",clear?new Color(1,.24f,.17f):new Color(.035f,.91f,.84f));
                if(!selectionInk.SetPass(0))return false;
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
                selectionInk.SetTexture("_Mask",null);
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
