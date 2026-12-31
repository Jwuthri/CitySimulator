using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    public sealed partial class CitySim
    {
        // Walking and construction share the survey's cell index, including
        // buildings whose owning lot is several streets from the track.
        WalkField field;
        internal WalkField Geometry {
            get {
                var source=RealRegion.Active?RealRegion.Current:null;
                if(field==null||!field.Matches(Tiles,source))field=new WalkField(Tiles,source);
                return field;
            }
        }
    }

    // Main-thread queries on an immutable survey. Index by intersected cells
    // instead of owner address: a large building often spans many city blocks.
    // Demolitions and new local parcels are read from the live lot array.
    internal sealed partial class WalkField
    {
        const float Radius=.44f;
        readonly Tile[] map;
        readonly ParcelBook parcels;
        readonly RealRegion region;
        readonly int[] starts,entries,seen;
        readonly MapFeature[] buildings;
        int stamp;
        internal bool Matches(Tile[] tiles,RealRegion survey)=>map==tiles&&region==survey;

        static int Cell(float a)=>Clamp(FloorToInt(a/Size+.5f),0,N-1);
        internal WalkField(Tile[] tiles,RealRegion survey)
        {
            map=tiles;region=survey;parcels=ParcelBook.For(tiles);publicPaths=PublicPaths.For(tiles);
            streetHeads=new int[tiles.Length];prepared=new bool[tiles.Length];
            if(region==null)return;
            starts=new int[Count+1];
            buildings=new MapFeature[region.buildingCount];
            int count=0;
            foreach(var district in survey.regions)if(district!=null)
                foreach(var f in district)if(f.type==1&&f.points.Length>=3)buildings[count++]=f;
            seen=new int[count];
            // First count memberships, then fill the ranges backwards.
            for(int pass=0;pass<2;pass++){
                for(int i=0;i<count;i++){
                    var f=buildings[i];
                    var lo=f.pickBounds.min;var hi=f.pickBounds.max;
                    int x0=Cell(lo.x),z0=Cell(lo.z),x1=Cell(hi.x),z1=Cell(hi.z);
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                        int cell=Index(x,z);
                        if(pass==0)starts[cell]++;
                        else entries[--starts[cell]]=i;
                    }
                }
                if(pass==0){
                    for(int j=1;j<starts.Length;j++)starts[j]+=starts[j-1];
                    entries=new int[starts[Count]];
                }
            }
        }

        static float Distance2(Vector3 p,Vector3 a,Vector3 b)
        {
            float x=p.x-a.x,z=p.z-a.z,dx=b.x-a.x,dz=b.z-a.z;
            float dot=x*dx+z*dz;
            if(dot>0){
                float length=dx*dx+dz*dz;
                float t=dot>=length?1:dot/length;
                x-=t*dx;z-=t*dz;
            }
            return x*x+z*z;
        }

        // Crossing + endpoint distances are the exact capsule/edge test
        // in 2D, including parallel segments and zero-length point queries.
        static bool Touch(Vector3 a,Vector3 b,Vector3 u,Vector3 v,float r2)
        {
            float x=b.x-a.x,z=b.z-a.z,dx=v.x-u.x,dz=v.z-u.z;
            float r=u.x-a.x,s=u.z-a.z,d=x*dz-z*dx;
            if(d!=0){
                float t=(r*dz-s*dx)/d,q=(r*z-s*x)/d;
                if(t>=0&&t<=1&&q>=0&&q<=1)return true;
            }
            return Distance2(a,u,v)<=r2||Distance2(b,u,v)<=r2||
                Distance2(u,a,b)<=r2||Distance2(v,a,b)<=r2;
        }

        static bool Hit(MapFeature f,Vector3 a,Vector3 b,float x0,float z0,float x1,float z1,float r2)
        {
            // Survey rings use even/odd fill, so courtyards are free space.
            bool inside=false;
            var p=f.points;
            int rings=Max(1,f.rings.Length);
            for(int k=0;k<rings;k++){
                int start=k==0?0:f.rings[k],end=k+1<rings?f.rings[k+1]:p.Length;
                if(end-start<3)continue;
                Vector3 u=p[end-1];
                for(int i=start;i<end;i++){
                    var v=p[i];
                    if((u.z>a.z)!=(v.z>a.z)&&a.x<u.x+(a.z-u.z)*(v.x-u.x)/(v.z-u.z))inside=!inside;
                    if(!(u.x<x0&&v.x<x0||u.z<z0&&v.z<z0||u.x>x1&&v.x>x1||u.z>z1&&v.z>z1)&&Touch(a,b,u,v,r2))return true;
                    u=v;
                }
            }
            return inside;
        }

        // Segment versus square with the pedestrian's shoulder clearance.
        // Separating axes are x, z and the normal of the segment.
        internal static bool Box(Vector3 a,Vector3 b,float x,float z,float hx,float hz)
        {
            float dx=(b.x-a.x)*.5f,dz=(b.z-a.z)*.5f;
            float cx=a.x+dx-x,cz=a.z+dz-z;
            return Abs(cx)<=hx+Abs(dx)&&Abs(cz)<=hz+Abs(dz)&&
                Abs(cx*dz-cz*dx)<=hx*Abs(dz)+hz*Abs(dx);
        }

        bool Monument(Vector3 a,Vector3 b)
        {
            int world=Bay.World;
            if(world==0||world==2||world==6||world==7||world==9||world==11)return false;
            int lot=region==null?WorldCities.Landmark(world):0;
            Vector3 m=region!=null?region.focal:Pos(lot%N,lot/N);
            if(!Box(a,b,m.x,m.z,100,100))return false;
            if(world==3)return Box(a,b,m.x,m.z,22.5f,22.5f);
            float yaw=world==5?36:world==8?5:world==10?43:0;
            var q=Quaternion.Euler(0,-yaw,0);
            a=q*(a-m);b=q*(b-m);
            if(world==10)return Box(a,b,0,0,25.7f,42)||Box(a,b,0,0,37.5f,17);
            if(world==4||world==8)return Box(a,b,-10.55f,0,8.8f,18.6f)||
                Box(a,b,9,8,11,8)||Box(a,b,10.52f,-9.32f,7,7);
            float scale=world==5?3.18f:1;
            for(int x=-1;x<=1;x+=2)for(int z=-1;z<=1;z+=2)
                if(Box(a,b,x*16.23f*scale,z*16.23f*scale,5*scale,5*scale))return true;
            return false;
        }

        // Only materialize props on streets traversed by actual routes.
        // All of these footprints lie within their cell before expansion.
        // FreePiece includes the shoulder margin when looking up cells.
        void PrepareStreet(int id,int x,int z)
        {
            ref var t=ref map[id];
            if(t.slip!=0){AddBox(id,Pos(x,z),Vector3.forward,16,16);return;}
            if(Curves.Curved(t)||t.land==Land.Sea||CycleTracks.Active(t))return;
            int links=Streets.Links(map,x,z);
            bool horizontal=links==10;
            var p=Pos(x,z);
            var forward=horizontal?Vector3.right:Vector3.forward;
            void Put(float u,float v,float w,float d){
                var center=p+new Vector3(forward.z,0,-forward.x)*u+forward*v;
                AddBox(id,center,forward,w+Radius,d+Radius);
            }
            if(links!=5&&!horizontal){
                bool crossing=Streets.Intersection(links);
                int driveways=Streets.Driveways(map,x,z);
                for(int i=0;i<4;i++){
                    int sides=(1<<i)|(1<<((i+1)&3));
                    if((driveways&sides)==0){
                        if((links&sides)==0)Put(6.115f,6.115f,1.565f,1.565f);
                        if(i==0||i==2&&crossing)Put(5.85f,5.8f,.13f,.13f);
                    }
                    forward=new Vector3(forward.z,0,-forward.x);
                }
                return;
            }
            if(t.busMask!=0||t.metroStop||t.Median!=0)return;
            int drives=Streets.Driveways(map,x,z)|Pavement.Blocked(t,links);
            if(t.design==Catalog.Pedestrian){
                int right=horizontal?2:1;
                if((drives&(1<<right))==0)Put(6.75f,0,.82f,3);
                if((drives&(1<<(right^2)))==0)Put(-6.75f,0,.82f,3);
                return;
            }
            if(t.design==Catalog.Avenue)Put(0,0,.52f,7.05f);
            int curb=Streets.CurbDirection(map,id);
            if(curb>=0){
                drives|=1<<((curb+1)&3);
                Put(curb<2?4.8f:-4.8f,0,1.05f,2.38f);
            }
            uint seed=Geo.Hash((uint)(id+845));
            for(int s=0;s<2;s++){
                var props=new Streets.PavementProps(seed,s,horizontal,drives,t.layout);
                float sign=s==0?1:-1,zPos=props.offset*sign;
                if(props.fitting!=0)Put(6.78f*sign,props.FittingZ*sign,.455f,.92f);
                if(props.bed)Put(6.85f*sign,zPos,.9f,2.36f);
                if(props.bench)Put(6.64f*sign,-zPos,.35f,.96f);
                else if(props.planter)Put(6.64f*sign,-zPos,.49f,1.16f);
                if(props.hydrant)Put(4.14f*sign,-zPos,.21f,.24f);
                if(props.lamp)Put(4.14f,-zPos,.13f,.13f);
            }
        }

        // Match HarborView.Wild's full-detail tree positions even when the camera
        // is far away. Only trunks and solid shrubs block a pedestrian.
        // Terrain noise and the shoreline are sampled once per visited cell.
        void PrepareGrove(int id,int x,int z,Land land)
        {
            if(Bay.Protected(id)||map[id].publicPath)return;
            uint seed=Geo.Hash((uint)(StyleSeed(x,z)+823));
            int trees=LandscapeDetail.Stand(x,z,land,seed);
            if(trees==0||Curves.Reserved(map,id))return;
            for(int j=0;j<trees;j++){
                uint s=Geo.Hash(seed+(uint)j*17);
                var offset=LandscapeDetail.Offset(trees,j,seed,s);
                float u=offset.x,v=offset.y;
                if(LandscapeDetail.Overridden(map[id].groundPlants,u,v))continue;
                float shore=Bay.Shore(x+u,z+v);
                if(shore<.47f)continue;
                float h=Bay.Height(x+u,z+v,shore);
                if(LandscapeDetail.AboveTreeLine(h,s))continue;
                float height=(land!=Land.Ridge&&shore<2.4f?4.25f:5.4f)+(s%310)*.02f;
                float trunk=Radius+.06f+height*.037f;
                var p=Pos(x,z)+new Vector3(Size*u,h-.072f-Min(h,.9f),Size*v);
                AddBox(id,p,Vector3.forward,trunk,trunk);
                if(h==0&&s%3==0)AddBox(id,p+new Vector3(1.17f,0,-.27f),
                    Vector3.forward,Radius+1.18f,Radius+1.03f);
            }
        }

        internal bool RailClear(Vector3 a,Vector3 b,float radius,HashSet<int> overhead)
        {
            a.y=b.y=MetroProfile.Deck;
            return !Monument(a,b)&&FreePiece(a,b,radius,overhead);
        }

        static bool HitsParcel(CurveParcel p,Tile t,Vector3 a,Vector3 b,float radius){
            var inverse=Quaternion.Euler(0,-p.fit.yaw,0);
            var u=inverse*(a-p.fit.Center);var v=inverse*(b-p.fit.Center);
            float width=p.fit.Width,depth=p.fit.Depth;
            bool Hits(Rect r)=>Box(u,v,r.center.x,r.center.y,r.width*.5f+radius,r.height*.5f+radius);
            if(Catalog.ForSale(t))return Box(u,v,p.painted?p.FrontX:0,4-depth*.5f,3.6f+radius,.2f+radius);
            if(p.Envelope(t) is BlockEnvelope block)return block.Hits(new Vector2(u.x,u.z),new Vector2(v.x,v.z),radius);
            for(int i=0;i<t.wings.Count;i++)if(Hits(t.wings[i].Rect(width,depth)))return true;
            var extra=new SitePatches(t.wings.site,width,depth);
            while(extra.Next(SiteUse.Building,out var r))if(Hits(r))return true;
            float dx=(width-2)/16,dz=(depth-2)/16;
            int seed=StyleSeed(p.address%N,p.address/N);
            int x0=Max(0,FloorToInt((Min(u.x,v.x)-radius-.17f)/dx+7.5f));
            int x1=Min(15,CeilToInt((Max(u.x,v.x)+radius+.17f)/dx+7.5f));
            int z0=Max(0,FloorToInt((Min(u.z,v.z)-radius-.17f)/dz+7.5f));
            int z1=Min(15,CeilToInt((Max(u.z,v.z)+radius+.17f)/dz+7.5f));
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                if(p.Editable(x,z)&&t.wings.site[x,z]==SiteUse.Grass&&t.wings.Owner(x,z)<0&&
                    Lot.HasTree(t.wings,seed,x,z,dx,dz,true)&&
                    Box(u,v,(x-7.5f)*dx,(z-7.5f)*dz,radius+.17f,radius+.17f))return true;
            var door=t.wings.Entrance(width,depth);
            return Box(u,v,door.center.x,door.yMin-.25f,Min(2.15f,door.width*.35f)+radius,.26f+radius);
        }

        bool FreePiece(Vector3 a,Vector3 b,float radius=Radius,HashSet<int> overhead=null,bool parkWalk=false)
        {
            float x0=Min(a.x,b.x)-radius,z0=Min(a.z,b.z)-radius;
            float x1=Max(a.x,b.x)+radius,z1=Max(a.z,b.z)+radius;
            int xMin=Cell(x0),xMax=Cell(x1),zMin=Cell(z0),zMax=Cell(z1);
            int visit=unchecked(++stamp);
            if(visit==0&&seen!=null){Array.Clear(seen,0,seen.Length);visit=++stamp;}
            for(int z=zMin;z<=zMax;z++)for(int x=xMin;x<=xMax;x++){
                int id=Index(x,z);
                if((uint)id>=map.Length)return false;
                ref var tile=ref map[id];
                // A direct visibility shortcut must not bypass a bridge and
                // cut across open water. Surveyed roads have independent paths.
                if(overhead==null&&region==null&&tile.land==Land.Sea&&tile.kind!=Kind.Road&&
                    Box(a,b,x*Size,z*Size,Size*.5f,Size*.5f))return false;
                // Include every reserved wing, construction site and child
                // of a multi-lot footprint, even when the owner is elsewhere.
                if(overhead!=null){
                    if(!Box(a,b,x*Size,z*Size,Size*.5f+radius,Size*.5f+radius))continue;
                    if(parcels.Occupied(id)||Bay.Protected(id)||!tile.mapped&&(tile.kind>=Kind.Homes||tile.lotParent!=0))return false;
                    overhead.Add(id);
                }else{
                    if(parcels.At(id,out var sites))foreach(var p in sites)
                        if(HitsParcel(p,map[p.address],a,b,radius))return false;
                    if(!tile.parcel.Active&&!tile.mapped&&(tile.kind>=Kind.Homes||tile.lotParent!=0)){
                        var offset=Vector3.zero;var fit=Vector3.one;
                        if(tile.walkEdges!=0)HomeFronts.Bounds(tile.walkEdges,out offset,out fit);
                        if(Box(a,b,x*Size+offset.x,z*Size+offset.z,Size*.5f*fit.x+Radius,Size*.5f*fit.z+Radius)&&
                            (!parkWalk||!ParkFloor(id,a)||!ParkFloor(id,b)))return false;
                    }
                    if(!tile.mapped&&!prepared[id]){
                        prepared[id]=true;
                        if(tile.kind==Kind.Road)PrepareStreet(id,x,z);
                        else if(region==null&&map.Length==Count&&tile.kind==Kind.Empty&&tile.walkEdges==0&&!parcels.Occupied(id)&&
                            tile.lotParent==0&&tile.land!=Land.Sea)PrepareGrove(id,x,z,tile.land);
                    }
                    if(streetHeads[id]!=0&&TransitObstacle(streetHeads[id],a,b))return false;
                }
                if(starts==null)continue;
                for(int k=starts[id];k<starts[id+1];k++){
                    int index=entries[k];
                    if(seen[index]==visit)continue;
                    seen[index]=visit;
                    var f=buildings[index];
                    if(!map[f.tile].mapped||f.minHeight>(overhead!=null?MetroProfile.Deck+5:Max(a.y,b.y)+2.05f))continue;
                    var lo=f.pickBounds.min;var hi=f.pickBounds.max;
                    if(lo.x>x1||hi.x<x0||lo.z>z1||hi.z<z0)continue;
                    if(Hit(f,a,b,x0,z0,x1,z1,radius*radius))return false;
                }
            }
            return true;
        }

        internal bool Check(Vector3 a,Vector3 b)
        {
            if(!(a.sqrMagnitude<1e9f&&b.sqrMagnitude<1e9f)||Monument(a,b)||publicPaths.Crosses(a,b))return false;
            if(publicPaths.PublicSegment(a,b))return true;
            // Long diagonals visit a narrow strip, not the entire bounding map.
            int divisions=CeilToInt(Max(Abs(a.x-b.x),Abs(a.z-b.z))/32f);
            if(divisions<=1)return FreePiece(a,b);
            Vector3 last=a;
            for(int i=1;i<=divisions;i++){
                Vector3 next=i==divisions?b:Vector3.Lerp(a,b,i/(float)divisions);
                if(!FreePiece(last,next))return false;
                last=next;
            }
            return true;
        }

        struct Segment
        {
            public Vector3 a,b;
            public int revision;
            public bool free;
        }

        readonly Segment[] checks=new Segment[16384];
        int revision;
        bool Free(Vector3 a,Vector3 b)
        {
            if(a.x>b.x||a.x==b.x&&a.z>b.z){var temp=b;b=a;a=temp;}
            uint key=unchecked((uint)((int)(a.x*16)*73856093^(int)(a.z*16)*19349663^
                (int)(b.x*16)*83492791^(int)(b.z*16)*7907));
            ref var entry=ref checks[(int)(Geo.Hash(key)&16383)];
            if(entry.revision==revision&&entry.a.Equals(a)&&entry.b.Equals(b))return entry.free;
            entry.revision=revision;entry.a=a;entry.b=b;
            return entry.free=Check(a,b);
        }
    }
}
