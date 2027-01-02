using UnityEngine;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    // Each mapped part retains its own identity even when two addresses share one simulation lot.
    internal struct SurfaceHit
    {
        public int lot;
        public MapFeature feature;
        public bool monument;
        public float station;
        public bool IsRoad => feature?.type==2;
        public bool IsBuilding => feature?.type==1 || monument;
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

        // A surveyed road can cross several simulation cells, or run along a cell edge.
        // Match the clicked point to a nearby simulated road address.
        int RoadLot(Vector3 point){
            int x=RoundToInt(point.x/Size),z=RoundToInt(point.z/Size),lot=-1;
            float best=Size*Size*2;
            for(int v=z-1;v<=z+1;v++)for(int u=x-1;u<=x+1;u++){
                if(!Inside(u,v))continue;
                int id=Index(u,v);
                if(!tiles[id].mapped || tiles[id].kind!=Kind.Road)continue;
                float distance=(source.centers[id]-new Vector2(point.x,point.z)).sqrMagnitude;
                if(distance<best){lot=id;best=distance;}
            }
            return lot;
        }

        static float Station(MapFeature f,Vector3 point){
            point.y=0;
            float best=float.PositiveInfinity,station=0,travelled=0;
            for(int j=1;j<f.points.Length;j++){
                var a=f.points[j-1];
                var delta=f.points[j]-a;
                float length=delta.magnitude;
                if(length<.02f)continue;
                float t=Clamp01(Vector3.Dot(point-a,delta)/(length*length));
                float distance=(point-a-delta*t).sqrMagnitude;
                if(distance<best){best=distance;station=travelled+t*length;}
                travelled+=length;
            }
            return travelled<=Size ? travelled*.5f : Clamp(station,Size*.5f,travelled-Size*.5f);
        }

        static Bounds RaisedBounds(Bounds b){
            b.center+=Vector3.up*CityGrade.Rise(b.center);
            b.Expand(new Vector3(0,2+1.2f*b.extents.magnitude,0));
            return b;
        }

        internal void Pick(Ray ray,ref float best,ref SurfaceHit hit,bool roads)
        {
            if(monument!=null){
                Matrix4x4 inverse=monumentTransform.worldToLocalMatrix;
                Ray local=new Ray(inverse.MultiplyPoint3x4(ray.origin),inverse.MultiplyVector(ray.direction));
                float scale=monumentTransform.localScale.x;
                float limit=best/scale;
                if(WithinRay(landmark.bounds,local,limit) && monument.Nearest(local,ref limit)){
                    best=limit*scale;
                    hit=new SurfaceHit{lot=landmarkLot,monument=true};
                }
            }
            for(int i=0;i<RealRegion.Chunks;i++){
                if(!shown[i] || detail[i]==0 || !WithinRay(RaisedBounds(districtBounds[i]),ray,best))continue;
                foreach(var f in source.regions[i]){
                    if(roads && f.type==2 && WithinRay(RaisedBounds(f.pickBounds),ray,best)){
                        geometry.Clear();
                        MappedArt.RoadSurface(geometry,f,detail[i]);geometry.RaiseProbe();
                        float depth=best;
                        if(!geometry.Nearest(ray,ref depth))continue;
                        var point=ray.GetPoint(depth);
                        int lot=RoadLot(point);
                        if(lot<0)continue;
                        best=depth;
                        hit=new SurfaceHit{lot=lot,feature=f,station=Station(f,point)};
                        continue;
                    }
                    if(f.type!=1 || !tiles[f.tile].mapped || !WithinRay(RaisedBounds(f.pickBounds),ray,best))continue;
                    geometry.Clear();
                    Emit(geometry,f,detail[i]);geometry.RaiseProbe();
                    if(geometry.Nearest(ray,ref best))hit=new SurfaceHit{lot=f.tile,feature=f};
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
        SurfaceHit lookupHit;
        internal SurfaceHit BuildingAt(int lot)
        {
            if(lot==lookupLot)return lookupHit;
            lookupLot=lot;
            lookupHit=new SurfaceHit{lot=lot};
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
        internal int Selection(Geo draw,SurfaceHit hit,bool clear)
        {
            if(hit.IsRoad){
                int chunk=RealRegion.Chunk(hit.feature.tile);
                if(!shown[chunk] || detail[chunk]==0)return 0;
                if(draw!=null)MappedArt.RoadSurface(draw,hit.feature,detail[chunk],Max(0,hit.station-Size*.5f),hit.station+Size*.5f);
                return detail[chunk];
            }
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
        internal SurfaceHit lastSurfaceHit;
        Mesh selectedMesh;
        Material selectionInk;
        SurfaceHit lastSelection;
        int lastVersion;
        bool lastClear;

        int BlockId(int lot)=>lot%N/Block+(lot/N/Block)*Across;
        bool LocalBuilding(int i)=>!map[i].mapped && !fair.Has(i) &&
            ((int)map[i].kind>=2 && (!Zoned(map[i].kind)||map[i].level>0||map[i].parcel.Active));
        void DrawLocal(int lot,bool monument)
        {
            int x=lot%N,z=lot/N;
            probe.low=coarse[BlockId(lot)];
            if(!probe.low)probe.streetLibrary=streetLibrary;
            probe.origin=Pos(x,z);
            if(map[lot].kind==Kind.Road){
                Streets.Draw(probe,map,x,z);
                probe.KeepRoadSurface();
            }
            else if(monument)Landmarks.Draw(probe,Bay.World,lot);
            else{
                probe.origin=Footprint.At(lot,map[lot]).Center;
                probe.yaw=LotFacing(lot,map[lot]);
                if(!DrawStudio(probe,lot))Architecture.Draw(probe,map[lot],StyleSeed(x,z),map);
            }
        }
        SurfaceHit SelectionFor(int lot)
        {
            if((uint)lot>=Count)return default;
            if(region==null){
                bool landmark=Bay.World!=0 && WorldCities.Landmark(Bay.World)==lot;
                return new SurfaceHit{lot=lot,monument=landmark};
            }
            if(lastSurfaceHit.lot==lot){
                if(lastSurfaceHit.monument)return lastSurfaceHit;
                if(map[lot].mapped && (lastSurfaceHit.IsBuilding ||
                    lastSurfaceHit.IsRoad && map[lot].kind==Kind.Road))return lastSurfaceHit;
            }
            if(map[lot].mapped || Bay.Protected(lot))return region.BuildingAt(lot);
            return new SurfaceHit{lot=lot};
        }

        internal bool HasShape(int lot)=> (uint)lot<Count &&
            (LocalBuilding(lot) || map[lot].kind==Kind.Road || SelectionFor(lot).IsBuilding);

        internal MapFeature SurveyBuilding(int lot){
            if(region==null||(uint)lot>=Count||!map[lot].mapped||Bay.Protected(lot))return null;
            var hit=SelectionFor(lot);
            return hit.feature?.type==1?hit.feature:null;
        }

        Mesh Shape(int lot,SurfaceHit hit,bool clear,out Matrix4x4 matrix)
        {
            matrix=Matrix4x4.identity;
            bool road=map[lot].kind==Kind.Road;
            if(road && (clear || map[lot].mapped && !hit.IsRoad))return null;
            if(!road && !hit.IsBuilding && !LocalBuilding(lot))return null;
            if(hit.monument && region!=null)return region.Monument(out matrix);
            int version=hit.feature!=null?region.Selection(null,hit,clear):
                unchecked((signatures[lot]*97+cached[lot])*1000+LotFacing(lot,map[lot])*2+(coarse[BlockId(lot)]?1:0));
            if(road && !map[lot].mapped)
                version=unchecked(version*97+Streets.Links(map,lot%N,lot/N)*5+Streets.CurbDirection(map,lot));
            if(!selectedMesh || lastSelection.lot!=lot || lastSelection.feature!=hit.feature ||
                lastSelection.station!=hit.station || lastSelection.monument!=hit.monument || version!=lastVersion || clear!=lastClear){
                if(!selectedMesh)selectedMesh=new Mesh{name="Inspected surface"};
                // A district can be midway through generation when the
                // outline changes. Reuse the completed ray probe instead
                // of clearing the staged geometry and its planting plan.
                probe.Clear();
                if(hit.feature!=null)region.Selection(probe,hit,clear);
                else DrawLocal(lot,hit.monument);
                probe.Write(selectedMesh);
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
                selectionInk.SetFloat("_Road",map[lot].kind==Kind.Road?1:0);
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
