using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    public sealed partial class RealRegion
    {
        internal readonly List<MapFeature> banksAtMouths=new();
        readonly HashSet<int> cutCells=new();
        internal bool AtCut(Vector3 p)=>cutCells.Contains(FloorToInt((p.x+6)/32)+512*FloorToInt((p.z+6)/32));
        readonly HashSet<int> rampTiles=new();
        internal bool TouchesCut(Vector3 a,Vector3 b,Vector3 c){
            if(rampTiles.Count==0)return false;
            int left=FloorToInt(Min(a.x,Min(b.x,c.x))/16),right=FloorToInt(Max(a.x,Max(b.x,c.x))/16);
            int down=FloorToInt(Min(a.z,Min(b.z,c.z))/16),up=FloorToInt(Max(a.z,Max(b.z,c.z))/16);
            for(int z=down;z<=up;z++)for(int x=left;x<=right;x++)if(rampTiles.Contains(x+1024*z))return true;
            return false;
        }
        void IndexApproaches(){
            // Sloped cuts are for deep bores. An arcade has a second daylight
            // opening in the same short section and stays on the street datum.
            foreach(var list in regions)if(list!=null)foreach(var f in list){
                if(f.type!=6||f.height>0||f.width>17)continue;
                var p=f.points[0];
                var along=(f.points[1]-p).normalized;
                if(along.sqrMagnitude<.9f||Shore(p.x/16,p.z/16)<1)continue;
                banksAtMouths.Add(f);
                for(int v=-30;v<=21;v+=3)for(int u=-18;u<=18;u+=3){
                    var q=p+along*v+MappedStreets.Right(along)*u;
                    rampTiles.Add(FloorToInt(q.x/16)+1024*FloorToInt(q.z/16));
                }
                for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++)
                    cutCells.Add(FloorToInt((p.x+6)/32)+x+512*(FloorToInt((p.z+6)/32)+z));
            }
        }
    }

    public sealed partial class RealRegion
    {
        readonly Vector4[] axes=new Vector4[4],extents=new Vector4[4];
        readonly float[] nearestCuts=new float[4];
        int cuts;
        // An at-grade cross street immediately above the entrance cannot
        // follow a lowered ramp. Keep those portals at their surveyed datum.
        readonly HashSet<MapFeature> levelEntries=new();
        bool checkedEntrances;
        void CheckEntrances(RealRegion region){
            checkedEntrances=true;
            if(banksAtMouths.Count==0)return;
            var graph=MappedStreets.For(region);
            foreach(var f in region.banksAtMouths){
                Vector3 start=f.points[0],axis=(f.points[1]-start).normalized;
                var target=start+axis*6;
                int x=RoundToInt(target.x/16),z=RoundToInt(target.z/16);
                for(int j=Max(0,z-2);j<=Min(Grid.N-1,z+2);j++)
                for(int i=Max(0,x-2);i<=Min(Grid.N-1,x+2);i++)
                for(int k=graph.streets[Grid.Index(i,j)];k>=0;k=graph.spans[k].link){
                    ref var s=ref graph.spans[k];
                    if(s.underpass||Abs(Vector3.Dot(s.dir,axis))>.76f)continue;
                    Vector3 d=target-s.origin;
                    float distance=(d-s.dir*Clamp(Vector3.Dot(d,s.dir),0,s.length)).magnitude;
                    if(distance<s.half+6.5f)levelEntries.Add(f);
                }
            }
        }
        internal void ApproachRelief(Vector3 center,float distance){
            cuts=0;
            var region=this;
            if(!checkedEntrances&&distance<240)CheckEntrances(this);
            if(region!=null&&distance>0&&distance<240)foreach(var f in region.banksAtMouths){
                var p=f.points[0];
                float x=p.x-center.x,z=p.z-center.z,d=x*x+z*z;
                if(d>150*150||levelEntries.Contains(f))continue;
                int i=0;
                while(i<cuts&&nearestCuts[i]<=d)i++;
                if(i==4)continue;
                cuts=Min(cuts+1,4);
                for(int k=cuts-1;k>i;k--){
                    axes[k]=axes[k-1];extents[k]=extents[k-1];nearestCuts[k]=nearestCuts[k-1];
                }
                var a=(f.points[1]-p).normalized;
                axes[i]=new Vector4(p.x,p.z,a.x,a.z);
                float weight=SmoothStep(1,0,InverseLerp(130,240,distance))*SmoothStep(1,0,InverseLerp(100,150,Sqrt(d)));
                extents[i]=new Vector4(f.width*.5f+1.6f,weight*1.18f,0,0);
                nearestCuts[i]=d;
            }
            Shader.SetGlobalInt("_MouthCount",cuts);
            if(cuts==0)return;
            Shader.SetGlobalVectorArray("_MouthAxes",axes);
            Shader.SetGlobalVectorArray("_MouthWidths",extents);
        }
        // Same displacement as LiveRelief, including labels on a cut.
        internal float CutDepth(Vector3 p){
            float deepest=0;
            for(int i=0;i<cuts;i++){
                Vector4 a=axes[i];float x=p.x-a.x,z=p.z-a.y;
                float along=x*a.z+z*a.w,across=Abs(x*a.w-z*a.z);
                float profile=SmoothStep(0,1,(along+26)/26)*SmoothStep(1,0,(along-7.5f)/10);
                deepest=Max(deepest,profile*SmoothStep(1,0,(across-extents[i].x)/10)*extents[i].y);
            }
            return deepest;
        }
    }
}
