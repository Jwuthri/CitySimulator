using System;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    internal sealed partial class CurveParcel
    {
        // Generated geometry is derived from the saved ring. Keep handmade
        // plans (including renovations of generated lots) authoritative.
        [NonSerialized] BlockEnvelope cachedBlock;
        [NonSerialized] WingPlan cachedWings;
        [NonSerialized] int blockKey;
        [NonSerialized] bool blockReady;
        internal Tile Measure(Tile t){
            var shell=Envelope(t);
            t.shellPlate=shell==null?0:Max(1,RoundToInt(shell.area));
            t.garageArea=0;
            if(shell!=null&&shell.garageRight>shell.garageLeft){
                // The parking passage removes only the ground storey.
                float area=0;
                foreach(var e in shell.walls){
                    var a=e.a;var b=e.b;
                    float dx=b.x-a.x;if(Abs(dx)<.00001f)continue;
                    float l=Clamp01((shell.garageLeft-a.x)/dx),r=Clamp01((shell.garageRight-a.x)/dx);
                    area+=Abs(r-l)*dx*Lerp(a.y,b.y,(l+r)*.5f);
                }
                t.garageArea=Min(t.shellPlate,RoundToInt(Abs(area)));
            }
            return t;
        }
        internal BlockEnvelope Envelope(Tile t){
            if(yardOrigin!=null)return yardOrigin.Envelope(t);
            if(sideGarden||painted||!Grid.Zoned(t.kind)||t.mapped||!t.rules.Planned||!t.wings.Custom||
               Bay.World==1||Architecture.RegionalHome(t,Bay.World))return null;
            bool detached=t.blockForm==0&&fit.Width>=9.9f&&!t.district.continuous&&t.kind==Kind.Homes&&!Catalog.Mixed(t)&&t.design!=5&&t.wings.Tallest<=2;
            if(RectangleShape&&!t.district.Active&&(detached||t.kind==Kind.Industry))return null;
            int key=(int)t.kind+32*t.design+256*t.rules.building+65536*t.rules.parking;
            key=HashCode.Combine(key,t.shellSetback,t.blockForm,t.retainShell,t.district.setback,t.district.continuous,t.district.Active,t.district.shops);
            lock(this){
                if(blockReady&&key==blockKey&&cachedWings.Same(t.wings))return cachedBlock;
                var expected=Plan(t).wings;
                for(int i=0;i<expected.Count&&i<t.wings.Count;i++){
                    var w=expected[i];w.floors=t.wings[i].floors;expected[i]=w;
                }
                expected.site.planting=t.wings.site.planting;expected.site.species=t.wings.site.species;
                var basis=t;
                if(t.retainShell&&t.wings.site.Units==0){
                    // Garage cutouts belong to the original structural footprint.
                    basis.wings=expected;
                    expected.site=t.wings.site;
                }
                cachedBlock=expected.Same(t.wings)?new BlockEnvelope(this,basis,detached,t):null;
                if(cachedBlock!=null&&!cachedBlock.Valid)cachedBlock=null;
                blockKey=key;cachedWings=t.wings;blockReady=true;
                return cachedBlock;
            }
        }
    }

    // All geometry stays in the parcel's own street-facing frame. The third
    // coordinate is distance into the block, interpolated along each survey
    // spoke so even an inside bend retains its true concave street wall.
    internal sealed class BlockEnvelope
    {
        internal readonly struct Edge
        {
            internal readonly Vector2 a,b;
            internal readonly bool front;
            internal Edge(Vector2 a,Vector2 b,bool f){this.a=a;this.b=b;front=f;}
        }
        internal readonly List<Edge> walls=new();
        internal readonly List<Vector2> roof=new(),forecourt=new();
        internal readonly float doorX,doorZ,doorAngle,garageLeft,garageRight;
        internal readonly bool court,detached,ell;
        internal readonly float secondDoor;
        internal readonly Vector2 garden;
        internal readonly float gardenRadius;
        internal readonly int beds;
        internal Vector2 Bed(int side)=>garden+new Vector2(side*.54f,.08f)*Min(6,gardenRadius);
        internal readonly float area;
        internal bool GardenTree=>!industrial&&gardenRadius>3.6f;
        readonly bool industrial;
        internal bool Plantable(Vector2 p)=>!Inside(p)&&Clearance(p)>.45f&&
            (gardenRadius<=1.8f||(p-garden).sqrMagnitude>1.5f)&&
            (p.y>doorZ||Abs(p.x-doorX)>1.25f);
        internal readonly Vector2 balcony,balconyNormal,cafe;
        internal readonly bool hasCafe,hasBalcony;
        internal readonly float balconyHeight;
        internal bool Valid=>walls.Count>=3&&area>12&&doorZ<float.MaxValue;
        // Test the whole footprint in fitted coordinates, including every
        // intersected paint cell. A centre test alone can straddle a parking bay.
        internal static bool Room(in Tile t,Vector2 p,float rx,float rz,bool garden){
            float w=t.parcel.Width,d=t.parcel.Depth;
            if(w<=2||d<=2||Abs(p.x)+rx>w*.5f||Abs(p.y)+rz>d*.5f)return false;
            int Col(float x)=>Clamp(FloorToInt(8+16*x/(w-2)),0,15);
            int Row(float z)=>Clamp(FloorToInt(8+16*z/(d-2)),0,15);
            for(int j=Row(p.y-rz);j<=Row(p.y+rz);j++)
            for(int i=Col(p.x-rx);i<=Col(p.x+rx);i++){
                var use=t.wings.site[i,j];
                if(t.wings.site.At(i,j)!=PlantChoice.Auto||use==SiteUse.Parking||garden&&use!=SiteUse.Grass)return false;
            }
            return true;
        }
        internal bool RoofSpace(Vector2 point,float radius)=>Inside(point)&&Clearance(point)>=radius;
        // Compare the clipped roof triangles with the exterior and courtyard
        // loops independently. A missing plate or bridged void changes the sum.
        internal bool RoofSupported(){
            double skin=0,plate=0;
            foreach(var e in walls)skin+=Cross(e.a,e.b);
            for(int i=0;i<roof.Count;i+=3){
                var a=roof[i];var b=roof[i+1];var c=roof[i+2];
                var center=(a+b+c)/3;
                if(!Inside(center)&&Clearance(center)>.002f)return false;
                if(!SupportedEdge(a,b)||!SupportedEdge(b,c)||!SupportedEdge(c,a))return false;
                plate+=Abs(Cross(b-a,c-a));
            }
            return roof.Count>0&&System.Math.Abs(plate-System.Math.Abs(skin))<.15;
        }
        // A supported centroid alone can miss a diagonal crossing a court.
        bool SupportedEdge(Vector2 a,Vector2 b){
            var mid=(a+b)*.5f;
            if(!Inside(mid)&&Clearance(mid)>.005f)return false;
            // Endpoints and coincident seams within the weld tolerance are legal.
            static bool Straddles(Vector2 p,Vector2 q,Vector2 r,Vector2 s){
                var axis=(q-p).normalized;
                float l=Cross(axis,r-p),h=Cross(axis,s-p);
                return Min(l,h)<-.001f&&Max(l,h)>.001f;
            }
            foreach(var w in walls)
                if(Straddles(a,b,w.a,w.b)&&Straddles(w.a,w.b,a,b))return false;
            return true;
        }
        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
        static Vector2Int Key(Vector2 p)=>Vector2Int.RoundToInt(p*1000);
        internal BlockEnvelope(CurveParcel parcel,Tile t,bool house,in Tile surface){
            industrial=t.kind==Kind.Industry;
            detached=house;
            var inv=Quaternion.Euler(0,-parcel.fit.yaw,0);
            var points=new Vector3[parcel.ring.Length];
            int last=parcel.Last;
            float left=float.MaxValue,right=float.MinValue,rear=0;
            float curb=(inv*(parcel.Portal-parcel.fit.Center)).z;
            for(int i=0;i<points.Length;i++){
                var q=inv*(parcel.Point(i)-parcel.fit.Center);
                float depth=parcel.free?q.z-curb:i<=last?0:parcel.depth*.01f;
                points[i]=new Vector3(q.x,q.z,depth);
                rear=Max(rear,depth);
                if(i<=last){left=Min(left,q.x);right=Max(right,q.x);}
            }
            float width=right-left;
            var entry=t.wings.Entrance(parcel.fit.Width,parcel.fit.Depth);
            doorX=Clamp(entry.center.x,left+1.3f,right-1.3f);
            if(parcel.streetLot&&width<=10.1f&&width>=7.9f&&t.kind==Kind.Homes&&t.shellSetback==2&&
               t.rules.parking==0&&!t.district.Active){
                int side=(parcel.FrontSeed/23)%3-1;
                doorX=(left+right)*.5f+side*(width*.5f-1.85f);
            }
            doorZ=float.MaxValue;
            garageLeft=float.MaxValue;garageRight=float.MinValue;
            var parking=new SitePatches(t.wings.site,parcel.fit.Width,parcel.fit.Depth);
            while(parking.Next(SiteUse.Parking,out var pad)){
                garageLeft=Min(garageLeft,pad.xMin-.25f);
                garageRight=Max(garageRight,pad.xMax+.25f);
            }
            float setback=Min(rear-5.65f,(house?Min(3,rear*.14f):.84f)+t.district.setback);
            if(!t.district.Active&&t.blockForm==0&&!t.mapped&&rear>13&&Bay.World==0&&
               (t.shellSetback==2||t.shellSetback==0&&!t.retainShell&&(house||t.kind==Kind.Shops)))
                setback+=(parcel.streetLot&&width<=10.1f&&t.kind==Kind.Homes&&t.rules.parking==0?.55f:.24f)*((parcel.FrontSeed/11)%5);
            float ratio=Clamp(t.rules.building*.01f,.15f,.8f);
            bool mill=t.kind==Kind.Industry;
            court=!mill&&!house&&width>=23&&rear>=23&&(t.blockForm==3||t.blockForm==0&&ratio>=.42f);
            ell=!court&&!house&&!mill&&width>=17&&rear>=18&&(t.blockForm==2||t.blockForm==0&&ratio>=.35f);
            if(t.blockForm==4){doorX=left+width*.25f;secondDoor=left+width*.75f;}
            float band=Clamp(Min(width,rear)*.21f,4.2f,10f);
            float u0=left+band,u1=right-band;
            if(ell){if((parcel.address&1)==0)u1=500;else u0=-500;}
            if(house){u0=left+width*.11f;u1=right-width*.11f;}
            // Leave room for projecting trim on both party walls.
            bool terrace=parcel.streetLot&&width<12&&t.kind==Kind.Homes&&!house;
            if(terrace){u0=left+.10f;u1=right-.10f;}
            float finish=Min(rear-.65f,setback+Max(5,ratio*rear/(house?.78f:1)));
            float v0=finish,v1=finish;
            if(court||ell){
                finish=rear-(court?1.1f:2);
                float sideWidth=court?2*band:band;
                float bar=(ratio*width*rear-sideWidth*(finish-setback))/Max(1,width-sideWidth);
                float inset=Clamp(bar/(court?2:1),4.2f,(finish-setback)*(court?.37f:.68f));
                v0=setback+inset;v1=court?finish-inset:finish;
            }
            // Clip the original triangulation at every break in the plan.
            // Using identical cuts on both sides makes internal edges cancel
            // exactly, even along a shared diagonal across a courtyard.
            var edges=new Dictionary<(Vector2Int,Vector2Int),Edge>();
            var vertices=new Dictionary<Vector2Int,Vector2>();
            var a=new Vector3[16];var b=new Vector3[16];
            float sum=0;
            int Clip(Vector3[] input,Vector3[] output,int n,int axis,float line,bool positive){
                int count=0;
                for(int i=0;i<n;i++){
                    var p=input[i];var q=input[(i+1)%n];
                    bool inside=positive?p[axis]>=line:p[axis]<=line;
                    if(inside)output[count++]=p;
                    if(inside!=(positive?q[axis]>=line:q[axis]<=line)){
                        // Canonical ordering avoids round-off at reversed edges.
                        if(p[axis]>q[axis])(p,q)=(q,p);
                        var v=Vector3.LerpUnclamped(p,q,(line-p[axis])/(q[axis]-p[axis]));
                        v[axis]=line;output[count++]=v;
                    }
                }
                return count;
            }
            void Piece(int i,int j,int k,float x0,float x1,float z0,float z1){
                if(x1<=x0||z1<=z0)return;
                a[0]=points[i];a[1]=points[j];a[2]=points[k];
                int n=Clip(a,b,3,0,x0,true);
                n=Clip(b,a,n,0,x1,false);
                n=Clip(a,b,n,2,z0,true);
                n=Clip(b,a,n,2,z1,false);
                if(n<3)return;
                // Adjacent clips can reach a corner by different paths. Reuse
                // the same coordinates for each welded vertex so even a ray
                // through the exact corner cannot slip between two walls.
                for(int l=0;l<n;l++){
                    var key=Key(a[l]);
                    if(vertices.TryGetValue(key,out var point)){
                        a[l].x=point.x;a[l].y=point.y;
                    }else vertices.Add(key,a[l]);
                }
                float signed=0;
                for(int l=2;l<n;l++)signed+=Cross(a[l-1]-a[0],a[l]-a[0]);
                if(Abs(signed)<.00001f)return;
                if(signed<0)Array.Reverse(a,0,n);
                if(z1==setback){
                    for(int l=2;l<n;l++){forecourt.Add(a[0]);forecourt.Add(a[l]);forecourt.Add(a[l-1]);}
                    return;
                }
                sum+=Abs(signed)*.5f;
                for(int l=2;l<n;l++){roof.Add(a[0]);roof.Add(a[l]);roof.Add(a[l-1]);}
                for(int l=0;l<n;l++){
                    var p=a[l];var q=a[(l+1)%n];
                    var s=Key(p);var e=Key(q);
                    if(s==e)continue;
                    if(!edges.Remove((e,s)))edges[(s,e)]=new Edge(p,q,Abs(p.z-setback)<.001f&&Abs(q.z-setback)<.001f);
                }
            }
            void Triangle(int i,int j,int k){
                if(Catalog.Mixed(t)||t.kind==Kind.Shops||t.kind==Kind.Offices)
                    Piece(i,j,k,-500,500,0,setback);
                if(!court&&!ell){
                    Piece(i,j,k,house||terrace?u0:-500,house||terrace?u1:500,setback,finish);return;
                }
                for(int col=0;col<3;col++){
                    float x0=col==0?-500:col==1?u0:u1,x1=col==0?u0:col==1?u1:500;
                    Piece(i,j,k,x0,x1,setback,v0);
                    if(col!=1)Piece(i,j,k,x0,x1,v0,v1);
                    Piece(i,j,k,x0,x1,v1,finish);
                }
            }
            if(parcel.free)foreach(var tri in parcel.triangles)Triangle(tri.x,tri.y,tri.z);
            else for(int j=0;j<last;j++){
                int r=points.Length-1-j;
                Triangle(j,j+1,r);Triangle(j+1,r-1,r);
            }
            area=sum;
            foreach(var edge in edges.Values){
                if((edge.a-edge.b).sqrMagnitude<.000001f)continue;
                walls.Add(edge);
                if(edge.front&&doorX>=Min(edge.a.x,edge.b.x)&&doorX<=Max(edge.a.x,edge.b.x)&&Abs(edge.b.x-edge.a.x)>.0001f)
                {
                    doorZ=Lerp(edge.a.y,edge.b.y,(doorX-edge.a.x)/(edge.b.x-edge.a.x));
                    doorAngle=Atan2(edge.a.y-edge.b.y,edge.b.x-edge.a.x)*Rad2Deg;
                }
            }
            // Merge collinear cuts before distributing shop windows and bays.
            for(int i=0;i<walls.Count;i++){
                for(int j=0;j<walls.Count;j++){
                    if(i==j)continue;
                    var p=walls[i];var q=walls[j];
                    if(p.front!=q.front||Key(p.b)!=Key(q.a)||Vector2.Dot((p.b-p.a).normalized,(q.b-q.a).normalized)<.999999f)continue;
                    // A shallow bend can still put a long roof edge beyond
                    // the wall. Keep the joint if straightening moves it.
                    if(Distance(p.a,q.b,p.b)>.00025f)continue;
                    walls[i]=new Edge(p.a,q.b,p.front);
                    walls.RemoveAt(j);if(j<i)i--;j=-1;
                }
            }
            garden=new Vector2((left+right)*.5f,curb+(v0+v1)*.5f);
            // Scene details and resident poses use the same measured anchors.
            int terraceFloor=Max(1,DistrictPlan.BusinessFloors(t));
            foreach(var e in walls){
                if(!e.front)continue;
                var direction=(e.b-e.a).normalized;
                var normal=new Vector2(direction.y,-direction.x);
                var point=(e.a+e.b)*.5f;
                if((e.b-e.a).magnitude>=3.2f&&t.kind==Kind.Homes&&t.wings.Tallest>terraceFloor&&!hasBalcony){
                    balcony=point+normal*.36f;balconyNormal=normal;
                    balconyHeight=WingPlan.Pitch(t.kind)*terraceFloor+.66f;hasBalcony=true;
                }
                if(setback<2.55f||!(Catalog.Mixed(t)||t.kind==Kind.Shops)||hasCafe)continue;
                for(float u=1.7f;u<(e.b-e.a).magnitude-1.6f;u+=1.85f){
                    var table=e.a+direction*u+normal*1.58f;
                    if(Abs(table.x-doorX)<2.35f||table.x>garageLeft-1.5f&&table.x<garageRight+1.5f||
                       !Room(surface,table,1.43f,.96f,false)||Inside(table)||
                       Hits(table-Vector2.right*.49f,table+Vector2.right*.49f,1.02f))continue;
                    cafe=table;hasCafe=true;break;
                }
            }
            // Search the guaranteed interior of the survey for a usable patio.
            // The central garden of a ring and the rear yard of a terrace
            // both need clearance from the actual walls and vehicle aisle.
            float halfX=parcel.fit.Width*.5f,halfZ=parcel.fit.Depth*.5f;
            for(int z=1;z<8;z++)for(int x=-3;x<=3;x++){
                var point=new Vector2(halfX*x*.25f,halfZ*(z*.25f-1));
                if(court&&(point.y<=curb+v0||point.y>=curb+v1||point.x<=u0||point.x>=u1))continue;
                if(!court&&point.y<doorZ+3)continue;
                float r=Min(halfX-Abs(point.x),halfZ-Abs(point.y));
                if(garageRight>garageLeft)r=Min(r,Max(garageLeft-point.x,point.x-garageRight));
                if(r<=gardenRadius||Inside(point))continue;
                r=Min(r,Clearance(point));
                if(r>gardenRadius){garden=point;gardenRadius=r;}
            }
            if(!industrial&&gardenRadius>=3.25f&&!t.retainShell&&!t.mapped&&!t.district.historic)
                for(int side=-1;side<=1;side+=2){
                    var bed=Bed(side);
                    if(Plantable(bed)&&Clearance(bed)>=1.04f&&Room(surface,bed,.48f,.91f,true))
                        beds|=side<0?1:2;
                }
        }
        static float Distance(Vector2 a,Vector2 b,Vector2 p){
            var d=b-a;return (p-a-d*Clamp01(Vector2.Dot(p-a,d)/Max(.000001f,d.sqrMagnitude))).magnitude;
        }
        internal float Clearance(Vector2 point){
            float d=float.MaxValue;
            foreach(var e in walls)d=Min(d,Distance(e.a,e.b,point));
            return d;
        }
        internal bool Inside(Vector2 point){
            bool inside=false;
            foreach(var e in walls)if((e.a.y>point.y)!=(e.b.y>point.y)&&
                point.x<e.a.x+(point.y-e.a.y)*(e.b.x-e.a.x)/(e.b.y-e.a.y))inside=!inside;
            return inside;
        }
        internal bool Hits(Vector2 a,Vector2 b,float radius){
            if(garageRight<=garageLeft)return Solid(a,b,radius);
            if(a.x>b.x)(a,b)=(b,a);
            float l=garageLeft+radius,r=garageRight-radius;
            if(b.x<=l||a.x>=r)return Solid(a,b,radius);
            return a.x<l&&Solid(a,Vector2.Lerp(a,b,(l-a.x)/(b.x-a.x)),radius)||
                   b.x>r&&Solid(Vector2.Lerp(a,b,(r-a.x)/(b.x-a.x)),b,radius);
        }
        internal bool Solid(Vector2 a,Vector2 b,float radius){
            if(Inside(a)||Inside(b))return true;
            foreach(var e in walls){
                if(Distance(e.a,e.b,a)<radius||Distance(e.a,e.b,b)<radius||Distance(a,b,e.a)<radius||
                    Cross(e.b-e.a,a-e.a)*Cross(e.b-e.a,b-e.a)<0&&Cross(b-a,e.a-a)*Cross(b-a,e.b-a)<0)return true;
            }
            return false;
        }
    }
}
