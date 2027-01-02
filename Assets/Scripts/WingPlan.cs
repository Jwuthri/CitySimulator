using UnityEngine;
using static UnityEngine.Mathf;
namespace Haven
{
    // Coordinates are local to the street-facing lot. The same plan can be
    // turned or carried to a larger parcel without rounding its shared edges.
    public struct BuildingWing
    {
        public const int GridSize=16, MinSide=3, MaxFloors=24;
        public int x,z,w,d,floors;
        public int Right=>x+w;
        public int Back=>z+d;
        public BuildingWing(int x,int z,int width,int depth,int floors){
            this.x=x;this.z=z;w=width;d=depth;this.floors=floors;
        }
        public int Code=>x|(z<<4)|(w<<8)|(d<<13)|(floors<<18);
        public static BuildingWing Decode(int code)=>new BuildingWing(code&15,(code>>4)&15,(code>>8)&31,(code>>13)&31,code>>18);
        public bool Fits=>x>=0 && z>=0 && Right<=GridSize && Back<=GridSize && w>=MinSide && d>=MinSide &&
            floors>=1 && floors<=MaxFloors;
        public bool Overlaps(BuildingWing b)=>x<b.Right && Right>b.x && z<b.Back && Back>b.z;
        public Rect Rect(float width,float depth){
            float sx=(width-2)/GridSize,sz=(depth-2)/GridSize;
            return new Rect((x-8)*sx,(z-8)*sz,w*sx,d*sz);
        }
    }

    // Blittable, value-owned data. Drafts, undo snapshots, saves and ECS jobs
    // must never alias a mutable list of wings.
    [System.Serializable]
    public partial struct WingPlan
    {
        public const int Limit=6;
        public int a,b,c,d,e,f;
        // A hand-painted building has no rectangular wings. Reserve a tag
        // outside the packed wing range, including during an empty draft.
        internal bool HandDrawn=>a==-1;
        public bool Custom=>a!=0;
        public int Count=>HandDrawn?0:f!=0?6:e!=0?5:d!=0?4:c!=0?3:b!=0?2:a!=0?1:0;
        public int Key=>unchecked(a*486187739^b*1031^c*65537^d*16777619^e*257^f^site.Key);
        public bool Same(WingPlan other)=>a==other.a && b==other.b && c==other.c && d==other.d && e==other.e && f==other.f && site.Same(other.site);
        public BuildingWing this[int i]{
            get=>BuildingWing.Decode(i==0?a:i==1?b:i==2?c:i==3?d:i==4?e:f);
            set{
                int code=value.Code;
                switch(i){case 0:a=code;break;case 1:b=code;break;case 2:c=code;break;
                    case 3:d=code;break;case 4:e=code;break;case 5:f=code;break;}
            }
        }
        public bool Allows(int index,BuildingWing wing){
            if(!wing.Fits)return false;
            for(int i=0;i<Count;i++)if(i!=index && this[i].Overlaps(wing))return false;
            return true;
        }
        public bool Valid(){
            if(HandDrawn&&(b!=0||c!=0||d!=0||e!=0||f!=0||site.QuarterUnits==0))return false;
            if(site.parkingAngle>2 || site.floors>BuildingWing.MaxFloors || !site.Active && !site.Same(default))return false;
            for(int i=0;i<Count;i++){
                var w=this[i];
                if(!Allows(i,w))return false;
                if(site.Active)for(int z=w.z;z<w.Back;z++)for(int x=w.x;x<w.Right;x++)
                    if(site[x,z]!=SiteUse.Grass)return false;
            }
            return true;
        }
        internal WingPlan PaintBuilding(bool blank,int floors){
            var grid=blank?default:site;
            grid.floors=(byte)floors;
            if(!blank)for(int i=0;i<Count;i++){
                var wing=this[i];
                for(int z=wing.z;z<wing.Back;z++)for(int x=wing.x;x<wing.Right;x++)
                    grid[x,z]=SiteUse.Building;
            }
            return new WingPlan{a=-1,site=grid};
        }

        // Find an exposed street-facing wall. A narrow projection should
        // not steal the entrance from a wider wall just behind it.
        Rect PaintedEntry(float width,float depth){
            float dx=(width-2)/32,dz=(depth-2)/32;
            uint covered=0;
            Rect best=default;
            for(int z=0;z<32;z++){
                int run=0;
                for(int x=0;x<32;x++){
                    uint bit=1u<<x;
                    if((covered&bit)!=0||!site.BuiltAt(x,z)){run=0;continue;}
                    covered|=bit;
                    run++;
                    if(run*dx>best.width)best=new Rect((x+1-run-16)*dx,(z-16)*dz,run*dx,dz);
                }
                if(best.width>=1.8f)break;
            }
            return best;
        }
        public Rect Entrance(float width,float depth){
            if(HandDrawn)return PaintedEntry(width,depth);
            int main=0;
            for(int i=1;i<Count;i++)
                if(this[i].z<this[main].z || this[i].z==this[main].z && this[i].w>this[main].w)main=i;
            return this[main].Rect(width,depth);
        }
        public int Tallest{
            get{int n=site.Units>0?site.floors:0;for(int i=0;i<Count;i++)n=Max(n,this[i].floors);return n;}
        }
        internal int QuarterUnits{
            get{int n=site.QuarterUnits;for(int i=0;i<Count;i++){var r=this[i];n+=4*r.w*r.d*r.floors;}return n;}
        }
        public int Units=>(QuarterUnits+3)/4;
        public int Area(Tile t){
            if(t.shellPlate>0&&t.parcel.Active&&Custom){
                // Weight unequal wings by their footprints. Mixed uses share this plate.
                int cells=0;
                for(int i=0;i<Count;i++)cells+=this[i].w*this[i].d;
                if(cells>0)return Max(1,(int)(((long)t.shellPlate*Units+cells/2)/cells)-t.garageArea);
            }
            return RoundToInt((QuarterUnits*.25f)*((t.SiteWidth(0)-2)*(t.SiteDepth(0)-2)/256f));
        }
        public static float Pitch(Kind k)=>k==Kind.Industry?4.5f:3.22f;

        public static WingPlan From(Tile t){
            if(t.wings.Custom)return t.wings;
            int n=Architecture.Storeys(t);
            var plan=new WingPlan();
            if(t.layout==0){
                plan[0]=new BuildingWing(3,4,10,11,n);
            }else{
                plan[0]=new BuildingWing(1,9,14,6,n);
                plan[1]=new BuildingWing(1,1,t.layout==1?5:4,8,Max(1,n-1));
                if(t.layout==2)plan[2]=new BuildingWing(11,1,4,8,Max(1,n-1));
            }
            return plan;
        }
        public bool Add(int current){
            int count=Count;
            if(HandDrawn||count>=Limit)return false;
            var source=this[current];
            // Prefer a free site along the active wing, then the closest open space.
            int best=int.MaxValue;
            BuildingWing next=default;
            for(int size=5;size>=3;size--){
                for(int z=0;z<=16-size;z++)for(int x=0;x<=16-size;x++){
                    var wing=new BuildingWing(x,z,size,size,Max(1,source.floors-1));
                    if(!Allows(-1,wing))continue;
                    int score=Abs(x-source.x)+Abs(z-source.z);
                    if(score<best){next=wing;best=score;}
                }
                if(best<int.MaxValue){this[count]=next;return true;}
            }
            return false;
        }
        public void Remove(int index){
            int n=Count;
            if(n<=1)return;
            for(int i=index;i<n-1;i++)this[i]=this[i+1];
            this[n-1]=default;
        }
    }
}
