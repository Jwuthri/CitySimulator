using System;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Grid;

namespace Haven
{
    // Main-thread queries on an immutable survey. Index by intersected cells
    // instead of owner address: a large building often spans many city blocks.
    // Demolitions and new local parcels are read from the live lot array.
    internal sealed partial class WalkField
    {
        const float Radius=.44f;
        const float R2=Radius*Radius;
        readonly Tile[] map;
        readonly RealRegion region;
        readonly int[] starts,entries,seen;
        readonly MapFeature[] buildings;
        int stamp;
        internal bool Matches(Tile[] tiles,RealRegion survey)=>map==tiles&&region==survey;

        static int Cell(float a)=>Clamp(FloorToInt(a/Size+.5f),0,N-1);
        internal WalkField(Tile[] tiles,RealRegion survey)
        {
            map=tiles;region=survey;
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
        static bool Touch(Vector3 a,Vector3 b,Vector3 u,Vector3 v)
        {
            float x=b.x-a.x,z=b.z-a.z,dx=v.x-u.x,dz=v.z-u.z;
            float r=u.x-a.x,s=u.z-a.z,d=x*dz-z*dx;
            if(d!=0){
                float t=(r*dz-s*dx)/d,q=(r*z-s*x)/d;
                if(t>=0&&t<=1&&q>=0&&q<=1)return true;
            }
            return Distance2(a,u,v)<=R2||Distance2(b,u,v)<=R2||
                Distance2(u,a,b)<=R2||Distance2(v,a,b)<=R2;
        }

        static bool Hit(MapFeature f,Vector3 a,Vector3 b,float x0,float z0,float x1,float z1)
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
                    if(!(u.x<x0&&v.x<x0||u.z<z0&&v.z<z0||u.x>x1&&v.x>x1||u.z>z1&&v.z>z1)&&Touch(a,b,u,v))return true;
                    u=v;
                }
            }
            return inside;
        }

        // Segment versus square with the pedestrian's shoulder clearance.
        // Separating axes are x, z and the normal of the segment.
        static bool Box(Vector3 a,Vector3 b,float x,float z,float hx,float hz)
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

        bool StreetObstacle(int id,int x,int z,Vector3 a,Vector3 b)
        {
            ref var t=ref map[id];
            if(Curves.Curved(t))return false;
            int links=Streets.Links(map,x,z);
            bool horizontal=links==10;
            a.x-=x*Size;a.z-=z*Size;b.x-=x*Size;b.z-=z*Size;
            if(links!=5&&!horizontal){
                // Junctions and corners use the four rotations in Streets.Draw.
                // Beacons remain on a dropped curb, unlike lamps and planters.
                if(Max(Abs(a.x),Abs(b.x))<3.56f||Max(Abs(a.z),Abs(b.z))<3.56f)return false;
                bool crossing=Streets.Intersection(links);
                int driveways=Streets.Driveways(map,x,z);
                for(int i=0;i<4;i++){
                    int forward=1<<i,right=1<<((i+1)&3);
                    if(crossing&&(links&forward)!=0&&Box(a,b,-4.08f,5.55f,.055f+Radius,.055f+Radius))return true;
                    if(t.land!=Land.Sea&&(driveways&(forward|right))==0){
                        if((links&(forward|right))==0&&Box(a,b,6.115f,6.115f,1.565f+Radius,1.565f+Radius))return true;
                        if((i==0||i==2&&crossing)&&Box(a,b,5.85f,5.8f,.13f+Radius,.13f+Radius))return true;
                    }
                    a=new Vector3(-a.z,0,a.x);b=new Vector3(-b.z,0,b.x);
                }
                return false;
            }
            if(t.land==Land.Sea||t.busMask!=0||t.metroStop)return false;
            // Inverse of the street renderer's right-angle rotation.
            if(horizontal){a=new Vector3(-a.z,0,a.x);b=new Vector3(-b.z,0,b.x);}
            if(Max(Abs(a.x),Abs(b.x))<3.56f)return false;
            int drives=Streets.Driveways(map,x,z);
            int curb=Streets.CurbDirection(map,id);
            if(curb>=0){
                // Keep the same clear strip as the street mesh and route
                // around a car even if it has not arrived yet.
                drives|=1<<((curb+1)&3);
                if(Box(a,b,curb<2?4.8f:-4.8f,0,1.05f+Radius,2.38f+Radius))return true;
            }
            uint seed=Geo.Hash((uint)(id+845));
            for(int s=0;s<2;s++){
                var props=new Streets.PavementProps(seed,s,horizontal,drives);
                float sign=s==0?1:-1,zPos=props.offset*sign;
                if(props.bed&&Box(a,b,6.85f*sign,zPos,.9f+Radius,2.36f+Radius)||
                   props.bench&&Box(a,b,6.64f*sign,-zPos,.33f+Radius,.94f+Radius)||
                   props.lamp&&Box(a,b,4.14f,-zPos,.13f+Radius,.13f+Radius))return true;
            }
            return false;
        }

        bool FreePiece(Vector3 a,Vector3 b)
        {
            float x0=Min(a.x,b.x)-Radius,z0=Min(a.z,b.z)-Radius;
            float x1=Max(a.x,b.x)+Radius,z1=Max(a.z,b.z)+Radius;
            int xMin=Cell(x0),xMax=Cell(x1),zMin=Cell(z0),zMax=Cell(z1);
            int visit=unchecked(++stamp);
            if(visit==0&&seen!=null){Array.Clear(seen,0,seen.Length);visit=++stamp;}
            for(int z=zMin;z<=zMax;z++)for(int x=xMin;x<=xMax;x++){
                int id=Index(x,z);
                if((uint)id>=map.Length)return false;
                ref var tile=ref map[id];
                // A direct visibility shortcut must not bypass a bridge and
                // cut across open water. Surveyed roads have independent paths.
                if(region==null&&tile.land==Land.Sea&&tile.kind!=Kind.Road&&
                    Box(a,b,x*Size,z*Size,Size*.5f,Size*.5f))return false;
                // Include every reserved wing, construction site and child
                // of a multi-lot footprint, even when the owner is elsewhere.
                if(!tile.mapped&&(tile.kind>=Kind.Homes||tile.lotParent!=0)&&
                    Box(a,b,x*Size,z*Size,Size*.5f+Radius,Size*.5f+Radius))return false;
                if(!tile.mapped&&tile.kind==Kind.Road&&StreetObstacle(id,x,z,a,b))return false;
                if(streetHeads.Count!=0&&TransitObstacle(id,a,b))return false;
                if(starts==null)continue;
                for(int k=starts[id];k<starts[id+1];k++){
                    int index=entries[k];
                    if(seen[index]==visit)continue;
                    seen[index]=visit;
                    var f=buildings[index];
                    if(!map[f.tile].mapped||f.minHeight>Max(a.y,b.y)+2.05f)continue;
                    var lo=f.pickBounds.min;var hi=f.pickBounds.max;
                    if(lo.x>x1||hi.x<x0||lo.z>z1||hi.z<z0)continue;
                    if(Hit(f,a,b,x0,z0,x1,z1))return false;
                }
            }
            return true;
        }

        internal bool Check(Vector3 a,Vector3 b)
        {
            if(!(a.sqrMagnitude<1e9f&&b.sqrMagnitude<1e9f)||Monument(a,b))return false;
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
