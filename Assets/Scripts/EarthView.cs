using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Grid;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class HarborView
    {
        readonly Dictionary<Vector2Int,Mesh> landPatches=new();
        readonly HashSet<Vector2Int> changedPatches=new();
        readonly List<Vector3> patchBuffer=new(), patchNormals=new();
        readonly List<Color32> patchSoil=new();
        EarthField earth;
        RegionalBanks banks;
        Texture2D cuts;
        byte[] cutMask;
        Material runoff;
        Mesh waterSheet;
        readonly List<Vector3> surfacePoints=new();
        readonly List<int> surfaceTris=new();
        readonly List<Vector2> surfaceInfo=new();
        internal int SurfaceFaces=>surfaceTris.Count/3;
        internal float RenderedGrade(int id){
            int x=id%N,z=id/N;
            if(!landPatches.TryGetValue(new Vector2Int(x/32,z/32),out var mesh))return float.NaN;
            mesh.GetVertices(patchBuffer);
            if(banks==null)return patchBuffer[(x%32)*2+130*(z%32)].y+.035f;
            foreach(var p in patchBuffer)if(p.x==x*16&&p.z==z*16)return p.y+.035f;
            return float.NaN;
        }
        internal void Regrade(IEnumerable<int> ids){
            changedPatches.Clear();
            if(cuts==null){
                cuts=new Texture2D(N,N,TextureFormat.R8,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
                water.DisableKeyword("UNCUT_WATER");
                cutMask=new byte[Count];water.SetTexture("_Excavation",cuts);
            }
            foreach(int id in ids){
                int x=id%N,z=id/N;
                cutMask[id]=earth.grades.ContainsKey(id)?(byte)255:(byte)0;
                for(int j=Max(0,z-1);j<=Min(N-1,z+1);j++)
                for(int i=Max(0,x-1);i<=Min(N-1,x+1);i++){
                    changedPatches.Add(new Vector2Int(i/32,j/32));
                    InvalidateBlock(i/Block+j/Block*Across);
                }
            }
            cuts.SetPixelData(cutMask,0);cuts.Apply(false);
            foreach(var key in changedPatches){
                if(!landPatches.TryGetValue(key,out var mesh))continue;
                if(banks!=null){banks.Patch(key.x*128,key.y*128,128,mesh);continue;}
                mesh.GetVertices(patchBuffer);
                // The first 65x65 vertices are the editable terrain grid.
                // Re-interpolate the temporary lip after changing the grade.
                if(surveyPits.ContainsKey(key)){
                    excavationPatches.Add(key);
                    int count=(TerrainSteps+1)*(TerrainSteps+1);
                    patchBuffer.RemoveRange(count,patchBuffer.Count-count);
                    mesh.SetTriangles(System.Array.Empty<int>(),0,false);
                }
                for(int n=0;n<patchBuffer.Count;n++){
                    var v=patchBuffer[n];
                    v.y=EarthField.Natural(v.x/16,v.z/16)+earth.Vertex(RoundToInt(v.x/8),RoundToInt(v.z/8))-.035f;
                    patchBuffer[n]=v;
                }
                // Match ScenarioTerrain across the edited patch and its neighbours.
                float Sample(int i,int j)=>EarthField.Natural(i*.5f,j*.5f)+earth.Vertex(i,j);
                const int stride=TerrainSteps+1;
                patchNormals.Clear();patchSoil.Clear();
                for(int n=0;n<patchBuffer.Count;n++){
                    var v=patchBuffer[n];
                    int i=RoundToInt(v.x/8),j=RoundToInt(v.z/8);
                    float left=n%stride==0?Sample(i-1,j):patchBuffer[n-1].y+.035f;
                    float right=n%stride==TerrainSteps?Sample(i+1,j):patchBuffer[n+1].y+.035f;
                    float south=n<stride?Sample(i,j-1):patchBuffer[n-stride].y+.035f;
                    float north=n+stride>=patchBuffer.Count?Sample(i,j+1):patchBuffer[n+stride].y+.035f;
                    var normal=LandscapeDetail.Normal(left,right,south,north);
                    patchNormals.Add(normal);
                    patchSoil.Add(LandscapeDetail.Soil(i*.5f,j*.5f,Bay.Shore(i*.5f,j*.5f),v.y+.035f,normal));
                }
                mesh.SetVertices(patchBuffer);mesh.SetNormals(patchNormals);mesh.SetColors(patchSoil);
                mesh.RecalculateBounds();
            }
            if(excavationPatches.Count!=0)ApplyOpenings();
        }
        HashSet<int> submerged=new(),flooded=new();
        void UpdateVegetation(){
            flooded.Clear();
            foreach(var pool in earth.pools.Values)if(pool.depth>.075f)flooded.Add(pool.id);
            foreach(var id in flooded)if(!submerged.Contains(id))InvalidateBlock(id%N/Block+id/N/Block*Across);
            foreach(var id in submerged)if(!flooded.Contains(id))InvalidateBlock(id%N/Block+id/N/Block*Across);
            (submerged,flooded)=(flooded,submerged);
        }
        internal void DrawRunoff(){
            UpdateVegetation();
            if(waterSheet==null){
                if(earth.pools.Count==0)return;
                runoff=new Material(Resources.Load<Shader>("Runoff"));
                waterSheet=new Mesh{name="Surface water",indexFormat=IndexFormat.UInt32};
                waterSheet.MarkDynamic();statics.Add(waterSheet);
                var go=Materialize(waterSheet,runoff,"Runoff");go.layer=4;
                go.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;
            }
            surfacePoints.Clear();surfaceInfo.Clear();surfaceTris.Clear();
            foreach(var cell in earth.pools.Values){
                if(cell.depth<.002f)continue;
                int id=cell.id,x=id%N,z=id/N,first=surfacePoints.Count;
                float head=earth.Bed(id)+cell.depth;
                surfacePoints.Add(new Vector3(x*16,head+.018f,z*16));
                surfaceInfo.Add(new Vector2(cell.depth,cell.flow));
                for(int k=0;k<8;k++){
                    int dx=k==1||k==5?0:k<2||k>5?-1:1;
                    int dz=k==3||k==7?0:k<3?1:-1;
                    float h=0,depth=0;int wet=0;
                    for(int j=Min(dz,0);j<=Max(dz,0);j++)
                    for(int i=Min(dx,0);i<=Max(dx,0);i++){
                        if(!Inside(x+i,z+j))continue;
                        int n=Index(x+i,z+j);float d=earth.Water(n);
                        if(d<.002f)continue;
                        h+=earth.Bed(n)+d;depth+=d;wet++;
                    }
                    float u=x+dx*.5f,v=z+dz*.5f;
                    int neighbours=dx*dz==0?2:4;
                    // The wet front tapers to the bed. Interior edges share
                    // the same vertices, so two different heads cannot crack.
                    float y=h/wet;
                    if(wet<neighbours){y=Min(y,earth.Surface(u,v));depth=0;}
                    surfacePoints.Add(new Vector3(u*16,y+.018f,v*16));
                    surfaceInfo.Add(new Vector2(depth/wet,0));
                    surfaceTris.Add(first);surfaceTris.Add(first+k+1);surfaceTris.Add(first+(k+1)%8+1);
                }
            }
            waterSheet.Clear();
            waterSheet.SetVertices(surfacePoints);waterSheet.SetUVs(0,surfaceInfo);
            waterSheet.SetTriangles(surfaceTris,0,true);
        }
    }
}
