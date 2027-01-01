using System.Collections.Generic;
using UnityEngine;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class HarborView
    {
        // Each regular terrain tile is four 8 m quads. Remove just its ground
        // triangles while the district mesh owns the excavation. No heightfield
        // or simulation data changes. Regrading can still update the vertices.
        readonly Dictionary<int,int> excavationOwner=new();
        readonly Dictionary<Vector2Int,int[]> uncutGround=new();
        readonly HashSet<Vector2Int> excavationPatches=new();
        readonly List<int> groundIndices=new();
        readonly SurveyCut surveyCut=new();
        readonly Dictionary<Vector2Int,List<ParcelExcavation>> surveyPits=new();
        internal bool Excavated(int id)=>excavationOwner.ContainsKey(id)||
            machines.TryGetValue(id,out var site)&&site.survey!=null;

        void ChangeSurvey(ParcelExcavation pit,bool open){
            if(pit==null)return;
            var min=pit.Ring[0];var max=min;
            foreach(var p in pit.Ring){min=Vector3.Min(min,p);max=Vector3.Max(max,p);}
            const float span=32*Grid.Size;
            for(int z=Mathf.FloorToInt(min.z/span);z<=Mathf.FloorToInt(max.z/span);z++)
                for(int x=Mathf.FloorToInt(min.x/span);x<=Mathf.FloorToInt(max.x/span);x++){
                    var key=new Vector2Int(x,z);
                    if(!landPatches.ContainsKey(key))continue;
                    if(!surveyPits.TryGetValue(key,out var pits)){
                        if(!open)continue;
                        surveyPits[key]=pits=new();
                    }
                    if(open)pits.Add(pit);
                    else if(pits.Remove(pit)&&pits.Count==0)surveyPits.Remove(key);
                    excavationPatches.Add(key);
                }
        }
        internal SiteShift? ShiftAt(int id){
            if(!machines.TryGetValue(id,out var state))return null;
            state.shift?.trip?.Prepare(haulRevision);
            return state.shift;
        }

        bool CanOpenPit(int id,Tile t){
            if(t.build<=0||Catalog.Stage(t)!=0||region!=null||t.walkEdges!=0)return false;
            var box=Footprint.At(id,t);
            return box.X>0&&box.Z>0&&box.Right<N-1&&box.North<N-1;
        }

        void ChangeOpening(int owner,Footprint box,bool open){
            for(int k=0;k<box.Area;k++){
                int id=box.Cell(k);
                if(open)excavationOwner[id]=owner;
                else if(excavationOwner.TryGetValue(id,out int current)&&current==owner)excavationOwner.Remove(id);
                else continue;
                int x=id%N,z=id/N;
                // A cell on the 32-tile seam straddles two ground meshes.
                for(int j=(z-1)/32;j<=z/32;j++)
                    for(int i=(x-1)/32;i<=x/32;i++)
                        excavationPatches.Add(new Vector2Int(i,j));
            }
        }

        void ApplyOpenings(){
            foreach(var key in excavationPatches){
                if(!landPatches.TryGetValue(key,out var patch))continue;
                if(!uncutGround.TryGetValue(key,out var src))src=patch.triangles;
                surveyPits.TryGetValue(key,out var sites);
                surveyCut.Begin(patch,sites);
                groundIndices.Clear();
                bool removed=false;
                const int stride=TerrainSteps+1;
                for(int k=0;k<src.Length;k+=3){
                    int a=src[k],b=src[k+1],c=src[k+2];
                    int x=32*key.x+(a%stride+b%stride+c%stride+3)/6;
                    int z=32*key.y+(a/stride+b/stride+c/stride+3)/6;
                    if(x<N&&z<N&&excavationOwner.ContainsKey(Index(x,z))){removed=true;continue;}
                    if(surveyCut.Active){surveyCut.Trim(a,b,c,groundIndices);continue;}
                    groundIndices.Add(a);groundIndices.Add(b);groundIndices.Add(c);
                }
                if(surveyCut.Active||SurveyCut.Extended(patch))surveyCut.Write(patch);
                if(!removed&&!surveyCut.Active)uncutGround.Remove(key);
                else uncutGround[key]=src;
                patch.SetTriangles(groundIndices,0,false);
            }
            excavationPatches.Clear();
        }
    }
}
