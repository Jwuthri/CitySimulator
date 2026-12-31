using UnityEngine;
using Object=UnityEngine.Object;

namespace Haven
{
    public sealed partial class HarborView
    {
        PlantBatch plants;
        Material foliage,turf;
        readonly MeshFilter[] plantFilters=new MeshFilter[Chunks];
        readonly Mesh[] plantMeshes=new Mesh[Chunks],sparePlants=new Mesh[Chunks];
        readonly byte[] levels=new byte[Chunks],savedLevels=new byte[Chunks];

        // Mirror the cells that Wild() will omit on purchase, without
        // invalidating entire district meshes on every metre of a drag.
        Texture2D surveyMask;
        byte[] surveyCells;
        internal void ClearSurveyPlants(){
            if(surveyMask)foliage.SetFloat("_SurveyActive",0);
        }
        internal void SurveyPlants(System.Collections.Generic.List<(Footprint box,CurveParcel parcel)> lots){
            if(!foliage||lots.Count==0||lots.Count>128)return;
            if(!surveyMask){
                surveyCells=new byte[Grid.Count];
                surveyMask=new Texture2D(Grid.N,Grid.N,TextureFormat.R8,false,true){
                    filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                foliage.SetTexture("_SurveyMask",surveyMask);
            }
            System.Array.Clear(surveyCells,0,surveyCells.Length);
            foreach(var (box,parcel) in lots){
                if(parcel!=null){
                    foreach(int id in parcel.cells)if(map[id].kind==Kind.Empty)surveyCells[id]=255;
                }else for(int i=0;i<box.Area;i++)surveyCells[box.Cell(i)]=255;
            }
            surveyMask.SetPixelData(surveyCells,0);surveyMask.Apply(false);
            foliage.SetFloat("_SurveyActive",1);
        }

        void InitPlanting(){
            plants=new PlantBatch();
            foliage=new Material(Resources.Load<Shader>("Planting"));
            foliage.SetTexture("_BarkTex",Resources.Load<Texture2D>("ParkBark"));
            foliage.SetTexture("_LeafTex",Resources.Load<Texture2D>("ParkBranch"));
            foliage.SetTexture("_Hedge",Resources.Load<Texture2D>("GardenHedge"));
            var grass=Resources.Load<Texture2D>("GardenGrass");
            foliage.SetTexture("_Grass",grass);
            turf=new Material(material);
            turf.EnableKeyword("GARDEN_TURF");
            turf.SetFloat("_TerrainRelief",1);
            turf.SetTexture("_LawnMap",grass);
        }

        byte PlantLevel(int i,float squareDistance,bool low){
            if(plants==null||low)return 2;
            squareDistance/=SceneDetail.Trees*SceneDetail.Trees;
            // Overlap thresholds so a camera near an edge does not keep rebuilding.
            float close=levels[i]==0?152:132,medium=levels[i]==2?292:322;
            return (byte)(quality && squareDistance<close*close?0:squareDistance<medium*medium?1:2);
        }

        void CachePlanting(int i){
            savedLevels[i]=levels[i];
            sparePlants[i]=plantMeshes[i];
            plantMeshes[i]=null;
        }

        void SwapPlanting(int i){
            (plantMeshes[i],sparePlants[i])=(sparePlants[i],plantMeshes[i]);
            (levels[i],savedLevels[i])=(savedLevels[i],levels[i]);
            if(plantFilters[i])plantFilters[i].sharedMesh=plantMeshes[i];
        }

        void UploadPlanting(int i,byte lod){
            levels[i]=lod;
            if(plants.Triangles==0){
                if(plantFilters[i])plantFilters[i].sharedMesh=null;
                if(plantMeshes[i])Object.Destroy(plantMeshes[i]);
                plantMeshes[i]=null;
                return;
            }
            if(!plantMeshes[i])plantMeshes[i]=new Mesh{name="Vegetation"};
            plants.Upload(plantMeshes[i]);
            if(!plantFilters[i])
                plantFilters[i]=Materialize(plantMeshes[i],foliage,"Planting "+i).GetComponent<MeshFilter>();
            else plantFilters[i].sharedMesh=plantMeshes[i];
        }

        internal void FollowPlanting(bool on){
            streetLibrary.Follow(material,on);
            SyncFollow(foliage,on);
            SyncFollow(urbanSurfaces,on);
        }

        void SyncFollow(Material target,bool on){
            if(!target)return;
            const string key="HAVEN_FOLLOW";
            if(on){
                if(!target.IsKeywordEnabled(key))target.EnableKeyword(key);
                target.SetVector("_FollowRay",material.GetVector("_FollowRay"));
                target.SetVector("_FollowPoint",material.GetVector("_FollowPoint"));
            }else if(target.IsKeywordEnabled(key))target.DisableKeyword(key);
        }

        internal string PlantStats(){
            int near=0,mid=0,far=0;
            long triangles=0;
            for(int i=0;i<Chunks;i++){
                if(blocks[i])triangles+=blocks[i].GetIndexCount(0)/3;
                if(!plantMeshes[i])continue;
                if(levels[i]==0)near++;else if(levels[i]==1)mid++;else far++;
                triangles+=plantMeshes[i].GetIndexCount(0)/3;
            }
            return $"plantBlocks={near}/{mid}/{far} staticTriangles={triangles}";
        }

        void DisposePlanting(){
            if(plants==null)return;
            foreach(var m in plantMeshes)if(m)Object.Destroy(m);
            foreach(var m in sparePlants)if(m)Object.Destroy(m);
            if(surveyMask)Object.Destroy(surveyMask);
            Object.Destroy(foliage);Object.Destroy(turf);
        }
    }
}
