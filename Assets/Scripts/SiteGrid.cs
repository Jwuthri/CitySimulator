using System;
using Unity.Mathematics;
using UnityEngine;

namespace Haven
{
    internal enum PlantChoice : byte { Auto, Tree, Shrub, Clear }
    public enum SiteUse : byte { Grass, Building, Parking, Paving }

    // Two bits per cell. A grid is a plain value in the same lot-local space
    // as the wings, so draft edits, the city and undo never share a mutable array.
    [Serializable]
    public struct SiteGrid
    {
        // Two bits per cell independent of ground use. Snapshots store only
        // edited grids. Drafts and undo keep their own value copies.
        [NonSerialized] internal uint4x4 planting,species;
        // A building cannot contain planting. Its four unused detail bits
        // mark missing quarters, so legacy buildings (zero bits) remain full.
        internal bool HasDetail=>!planting.Equals(default(uint4x4))||!species.Equals(default(uint4x4));
        internal int FootprintMask(int x,int z)=>this[x,z]!=SiteUse.Building?0:
            15^((int)(planting[z>>2][z&3]>>(x*2))&3)^(((int)(species[z>>2][z&3]>>(x*2))&3)<<2);
        internal bool BuiltAt(int x,int z)=>(uint)x<32&&(uint)z<32&&
            (FootprintMask(x>>1,z>>1)&(1<<((x&1)+2*(z&1))))!=0;
        internal void PaintQuarter(int u,int v,bool build){
            int x=u>>1,z=v>>1,bit=1<<((u&1)+2*(v&1));
            int mask=FootprintMask(x,z);
            if(!build&&mask==0)return;
            mask=build?mask|bit:mask&~bit;
            this[x,z]=mask==0?SiteUse.Grass:SiteUse.Building;
            if(mask==0||mask==15)return;
            int shift=x*2;
            planting[z>>2][z&3]|=(uint)(~mask&3)<<shift;
            species[z>>2][z&3]|=(uint)((~mask>>2)&3)<<shift;
        }
        internal int Variety(int x,int z)=>this[x,z]==SiteUse.Building?0:(int)((species[z>>2][z&3]>>(x*2))&3);
        internal PlantChoice At(int x,int z)=>this[x,z]==SiteUse.Building?PlantChoice.Auto:(PlantChoice)((planting[z>>2][z&3]>>(x*2))&3);
        internal void PlantAt(int x,int z,PlantChoice item,int variety=0){
            int shift=x*2;
            uint detail=species[z>>2][z&3];
            species[z>>2][z&3]=(detail&~(3u<<shift))|((uint)(item==PlantChoice.Tree||item==PlantChoice.Shrub?variety&3:0)<<shift);
            uint row=planting[z>>2][z&3];
            planting[z>>2][z&3]=(row&~(3u<<shift))|((uint)item<<shift);
        }
        public uint4 rows0,rows1,rows2,rows3;
        public byte floors,parkingAngle;
        public bool Active=>floors!=0;
        uint Row(int z)=>z<4?rows0[z]:z<8?rows1[z-4]:z<12?rows2[z-8]:rows3[z-12];
        public SiteUse this[int x,int z]{
            get=>(SiteUse)((Row(z)>>(x*2))&3u);
            set{
                if(value!=SiteUse.Grass||this[x,z]!=SiteUse.Grass)PlantAt(x,z,PlantChoice.Auto);
                int shift=x*2;
                uint v=Row(z)&~(3u<<shift) | ((uint)value<<shift);
                if(z<4)rows0[z]=v;else if(z<8)rows1[z-4]=v;else if(z<12)rows2[z-8]=v;else rows3[z-12]=v;
            }
        }
        public bool Same(SiteGrid other)=>species.Equals(other.species)&&planting.Equals(other.planting) && floors==other.floors && parkingAngle==other.parkingAngle && rows0.Equals(other.rows0) &&
            rows1.Equals(other.rows1) && rows2.Equals(other.rows2) && rows3.Equals(other.rows3);
        public int Key=>Active?unchecked((int)math.hash(new uint4(math.hash(rows0),math.hash(rows1),
            math.hash(rows2),math.hash(rows3)))^(int)math.hash(species)*31^(int)math.hash(planting)^floors*100003^parkingAngle*239):0;
        static int Buildings(uint4 group)=>math.csum(math.countbits((group & ~(group>>1)) & 0x55555555u));
        static bool Parking(uint4 rows)=>math.any((~rows & (rows>>1) & 0x55555555u)!=0u);
        public bool HasParking=>Active && (Parking(rows0)||Parking(rows1)||Parking(rows2)||Parking(rows3));
        int Missing(uint4 group,int i){
            var bits=(group&~(group>>1))&0x55555555u;
            var mask=bits|(bits<<1);
            return math.csum(math.countbits(planting[i]&mask)+math.countbits(species[i]&mask));
        }
        internal int MissingQuarters=>Missing(rows0,0)+Missing(rows1,1)+Missing(rows2,2)+Missing(rows3,3);
        internal int QuarterUnits{
            get{
                if(!Active)return 0;
                int full=Buildings(rows0)+Buildings(rows1)+Buildings(rows2)+Buildings(rows3);
                return full==0?0:floors*(4*full-MissingQuarters);
            }
        }
        public int Units=>(QuarterUnits+3)/4;
        public bool Is(int x,int z,SiteUse use)=>(uint)x<16 && (uint)z<16 && this[x,z]==use;
        public void ClearUnder(BuildingWing w){
            for(int z=w.z;z<w.Back;z++)for(int x=w.x;x<w.Right;x++){this[x,z]=SiteUse.Grass;PlantAt(x,z,PlantChoice.Auto);}
        }

        // Match the previous courtyard's garden patches on the first stroke.
        // The player can also fill the remaining space in a single action.
        public static SiteGrid Start(WingPlan plan,float width,float depth){
            if(plan.site.Active)return plan.site;
            var grid=new SiteGrid{floors=1};
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                if(plan.Owner(x,z)>=0)continue;
                float px=(x+.5f)*(width-2)/16+1,pz=(z+.5f)*(depth-2)/16+1;
                float ax=Mathf.Floor(px/6)*6+3-width/2,az=Mathf.Floor(pz/6)*6+3-depth/2;
                bool lawn=ax<=width/2-3 && az<=depth/2-3;
                for(int i=0;i<plan.Count && lawn;i++){
                    var r=plan[i].Rect(width,depth);
                    if(ax>r.xMin-2.4f && ax<r.xMax+2.4f && az>r.yMin-2.4f && az<r.yMax+2.4f)lawn=false;
                }
                grid[x,z]=lawn?SiteUse.Grass:SiteUse.Paving;
            }
            return grid;
        }
        public int WorkCost(WingPlan plan, WingPlan was, float width,float depth){
            if(!Active)return 0;
            var prior=Start(was,width,depth);
            int cost=0;
            for(int z=0;z<16;z++)for(int x=0;x<16;x++){
                var use=this[x,z];
                if(plan.Owner(x,z)>=0 || prior[x,z]==use&&prior.FootprintMask(x,z)==FootprintMask(x,z))continue;
                cost+=use==SiteUse.Parking?12:use==SiteUse.Paving?4:use==SiteUse.Grass?2:6;
            }
            return cost;
        }
    }
    public partial struct WingPlan
    {
        public SiteGrid site;
        public int Owner(int x,int z){
            for(int i=0;i<Count;i++){
                var w=this[i];
                if(x>=w.x && x<w.Right && z>=w.z && z<w.Back)return i;
            }
            return -1;
        }
    }
}
