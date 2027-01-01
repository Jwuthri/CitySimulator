using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Workers append flat-shaded faces directly into one set of chunk buffers.
    public sealed partial class Geo
    {
        public Vector3 origin;
        public Vector3 scale=Vector3.one;
        public bool low;
        internal PlantBatch plants;
        internal Vector3 WorldPoint(Vector3 p)=>P(p);
#if UNITY_EDITOR
        public void CheckPlantBatch(Mesh mesh){
            var district=new Geo();
            for(int i=0;i<2800;i++)district.Box(i%50,i%17,i/50,1,2,3,C(0xff3469,92),i%19);
            district.Write(mesh);
            district.PrepareDistrict().CheckAgainst(mesh);
            for(int i=0;i<district.Count;i+=4096)
                district.MeasureBlock(i,Mathf.Min(i+4096,district.Count));
            district.PreparedBlock().CheckAgainst(mesh);
            // Reuse the same survey scratch across the 16/32-bit boundary.
            var building=new MapFeature{type=1,tile=187903};
            foreach(int n in new[]{2100,2800,6}){
                district.Clear();
                for(int i=0;i<n;i++)district.Box(i,2,1,1,3,1,C(0xf3d293));
                district.MarkFeature(building);
                mesh.Clear();mesh.indexFormat=IndexFormat.UInt16;
                district.Write(mesh);
                district.PrepareDistrict().CheckAgainst(mesh);
            }
            var batch=new PlantBatch();
            int[] trees={800,114,12}, bushes={10,6,4}, tufts={10,4,0};
            var point=new Vector3(1,.2f,2);
            // Compare a replayed detail change with fresh geometry, including
            // the transform of each planting operation on a rotated parcel.
            var probe=new Geo{origin=new Vector3(13,0,17),scale=new Vector3(2,.6f,3),yaw=73};
            void Garden(){
                batch.Tree(point,5,322,PlantingSite.Woodland);
                batch.Shrub(probe,point,Vector3.one,23);
                batch.Grass(probe,point,1,23);
                batch.Lawn(probe,point,4,3,C(0x98b676));
                batch.Row(probe,point,5,.85f,.7f,23);
            }
            var commands=new List<PlantBatch.Placement>();
            batch.Lod=2;batch.capture=commands;Garden();batch.capture=null;
            for(int level=0;level<3;level++){
                batch.Reset();batch.Lod=level;Garden();batch.Upload(mesh);
                var v=mesh.vertices;var triangles=mesh.triangles;
                batch.Replay(new Geo(),commands,level);batch.Upload(mesh);
                if(!System.Linq.Enumerable.SequenceEqual(v,mesh.vertices)||
                    !System.Linq.Enumerable.SequenceEqual(triangles,mesh.triangles))
                    throw new System.Exception("Vegetation replay changed a camera detail level");
            }
            plants=batch;
            try{
                for(int level=0;level<3;level++){
                    batch.Lod=level;batch.Reset();
                    for(int i=0;i<128;i++)Tree(point,6,i);
                    // Close trees differ in roots and leaves, so their count has only a limit.
                    if(level==0?batch.Triangles>128*trees[0]:batch.Triangles!=128*trees[level])throw new System.Exception("Tree detail budget");
                    batch.Upload(mesh);
                    if(level==0 && mesh.indexFormat!=IndexFormat.UInt32)
                        throw new System.Exception("Dense woodland index width");
                    if(level==0)batch.PrepareDistrict().CheckAgainst(mesh);
                    batch.Reset();
                    batch.Shrub(this,point,Vector3.one,23);
                    batch.Grass(this,point,.4f,17);
                    batch.Lawn(this,point,4,3,C(0x98b676));
                    if(batch.Triangles!=bushes[level]+tufts[level]+2)
                        throw new System.Exception("Garden detail budget");
                    MappedArt.HedgeRow(this,point,5,.85f,.7f,23);
                    batch.Upload(mesh);
                    if(mesh.GetIndexCount(0)!=batch.Triangles*3 || mesh.bounds.size.x<4.9f)
                        throw new System.Exception("Plant mesh reuse");
                }
            }finally{plants=null;}
        }
#endif
        float degrees, cosine=1, sine;
        public float yaw {
            get => degrees;
            set { if (value==degrees) return; degrees=value; cosine=Mathf.Cos(value*Mathf.Deg2Rad); sine=Mathf.Sin(value*Mathf.Deg2Rad); }
        }
        readonly List<Vector3> verts = new List<Vector3>(4096);
        readonly List<Vector3> normals = new List<Vector3>(4096);
        readonly List<Color32> colors = new List<Color32>(4096);
        readonly List<int> indices = new List<int>(6144);
        public int Count => verts.Count;
        public float TopSince(int n){
            float y=0;
            for(int i=n;i<verts.Count;i++)y=Mathf.Max(y,verts[i].y);
            return y;
        }
        public static Color32 C(int hex,byte glow=0) => new Color32((byte)(hex>>16),(byte)(hex>>8),(byte)hex,glow);
        public void Clear() { parkingBay=default;parcelVertices=false;layerLots?.Clear();kitUv?.Clear();buildingKit=null; streetLibrary=null;placements=null;exteriorTop=0;urbanSurfaces=false; verts.Clear(); normals.Clear(); colors.Clear(); indices.Clear(); yaw=0; scale=Vector3.one; origin=default; parked=default; }
        Vector3 P(Vector3 p) {
            p=Vector3.Scale(p,scale);
            return new Vector3(origin.x+p.x*cosine+p.z*sine, origin.y+p.y, origin.z+p.z*cosine-p.x*sine);
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 color) => Tri(a,b,c,color,color,color);
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ca,Color32 cb,Color32 cc)
            => WorldTri(P(a),P(b),P(c),ca,cb,cc);
        void WorldTri(Vector3 a,Vector3 b,Vector3 c,Color32 ca,Color32 cb,Color32 cc)
        {
            int i=verts.Count;
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            verts.Add(a);verts.Add(b);verts.Add(c);
            normals.Add(n);normals.Add(n);normals.Add(n);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);
            indices.Add(i); indices.Add(i+1);indices.Add(i+2);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
            => Quad(a,b,c,d,color,color,color,color);
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 ca,Color32 cb,Color32 cc,Color32 cd)
            => WorldQuad(P(a),P(b),P(c),P(d),ca,cb,cc,cd);
        void WorldQuad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 ca,Color32 cb,Color32 cc,Color32 cd)
        {
            int i=verts.Count;
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
            normals.Add(n);normals.Add(n);normals.Add(n);normals.Add(n);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);colors.Add(cd);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
        }
        // Smooth shared corners inside a curved pane, never across its gasket.
        internal void SmoothPanel(int start){
            var sums=new Dictionary<Vector3,Vector3>();
            for(int i=start;i<Count;i++){
                sums.TryGetValue(verts[i],out var sum);
                sums[verts[i]]=sum+normals[i];
            }
            for(int i=start;i<Count;i++)normals[i]=sums[verts[i]].normalized;
        }
        // Adjacent quads share a ring position but keep separate vertex colors.
        // Round just the sides so cuffs, hems and neckline keep a crisp edge.
        internal void ShadeRing(int start,int count){
            var last=normals[start+4*(count-1)];
            for(int j=0;j<count;j++){
                int i=start+4*j,prev=j==0?start+4*(count-1):i-4;
                var next=normals[i+1];
                var average=(last+next).normalized;
                normals[i]=normals[i+3]=normals[prev+1]=normals[prev+2]=average;
                last=next;
            }
        }
        public void Box(float x,float y,float z,float w,float h,float d,Color32 color,float yaw=0) =>
            Box(new Vector3(x,y,z),new Vector3(w,h,d),color,yaw);
        public void Box(Vector3 center,Vector3 size,Color32 color,float yaw=0)
        {
            float co=1, sn=0;
            if(yaw!=0) { co=Mathf.Cos(yaw*Mathf.Deg2Rad); sn=Mathf.Sin(yaw*Mathf.Deg2Rad); }
            Solid(center,new Vector3(co,0,-sn)*(size.x*.5f),Vector3.up*(size.y*.5f),new Vector3(sn,0,co)*(size.z*.5f),color);
        }
        public void Beam(Vector3 a,Vector3 b,float width,Color32 color)
        {
            Vector3 f=(b-a)*.5f;
            Vector3 r=Vector3.Cross(Vector3.up,f);
            r=(r.sqrMagnitude<1E-8f ? Vector3.right:r.normalized)*(width*.5f);
            Solid((a+b)*.5f,r,Vector3.Cross(f,r).normalized*(width*.5f),f,color);
        }
        void Solid(Vector3 o,Vector3 r,Vector3 u,Vector3 f,Color32 c)
        {
            Vector3 a=o-r-u-f, b=o-r-u+f, d=o+r-u+f, e=o+r-u-f; u*=2;
            // Transform each corner once. Retain separate vertices per face
            // for flat normals, surface IDs and the original picking order.
            var at=P(a+u);var bt=P(b+u);var dt=P(d+u);var et=P(e+u);
            a=P(a);b=P(b);d=P(d);e=P(e);
            WorldQuad(at,bt,dt,et,c,c,c,c);
            WorldQuad(a,at,et,e,c,c,c,c);WorldQuad(e,et,dt,d,c,c,c,c);
            WorldQuad(d,dt,bt,b,c,c,c,c);WorldQuad(b,bt,at,a,c,c,c,c);
            WorldQuad(a,e,d,b,c,c,c,c);
        }
        // Octagonal footprint with a sloping shoulder. Dimensions include the bevel.
        public void CappedBox(float y,float z,float w,float h,float d,float corner,float bevel,Color32 paint)
        {
            Vector3 Corner(int i,float inset,float level)
            {
                float x=w*.5f-inset, end=d*.5f-inset;
                float cut=corner-inset*.5f;
                if((i&3)==0 || (i&3)==1)x-=cut; else end-=cut;
                return new Vector3(i>=1 && i<=4?x:-x,level,z+(i<3 || i==7?end:-end));
            }
            var top=new Vector3(0,y+h,z);
            var baseCenter=new Vector3(0,y,z);
            for(int i=0,j=7;i<8;j=i++){
                var a=Corner(j,0,y);var b=Corner(i,0,y);
                var c=Corner(i,0,y+h-bevel);var e=Corner(j,0,y+h-bevel);
                var p=Corner(j,bevel,y+h);var q=Corner(i,bevel,y+h);
                Quad(a,b,c,e,paint);
                Quad(e,c,q,p,paint);
                Tri(top,p,q,paint);
                Tri(baseCenter,b,a,paint);
            }
        }

        public void Cylinder(Vector3 bottom,float radius,float height,Color32 color,int sides=8,float topRadius=-1)
        {
            if(topRadius<0)topRadius=radius;
            Vector3 top=bottom+Vector3.up*height;
            var baseCenter=P(bottom);var cap=P(top);
            var lower=P(bottom+Vector3.forward*radius);
            var upper=topRadius>0?P(top+Vector3.forward*topRadius):cap;
            for(int i=1;i<=sides;i++){
                float a=i*(2*Mathf.PI/sides);
                Vector3 n=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                var nextLower=P(bottom+n*radius);
                if(topRadius>0){
                    var nextUpper=P(top+n*topRadius);
                    WorldQuad(lower,nextLower,nextUpper,upper,color,color,color,color);
                    WorldTri(cap,upper,nextUpper,color,color,color);
                    upper=nextUpper;
                } else WorldTri(lower,nextLower,cap,color,color,color);
                WorldTri(baseCenter,nextLower,lower,color,color,color);
                lower=nextLower;
            }
        }

        // Blend facet normals toward the crown surface. Keep branches,
        // stonework and the rest of the district flat shaded.
        internal void SoftenFoliage(int start,Vector3 center)
        {
            var c=P(center);
            for(int i=start;i<verts.Count;i++){
                var radial=(verts[i]-c).normalized;
                normals[i]=(normals[i]*.42f+radial*.58f).normalized;
            }
        }

        public void Tree(Vector3 bottom,float height,int seed)
            => MappedArt.Plant(this,bottom,height,Hash((uint)seed),PlantingSite.Garden);

        public static uint Hash(uint x) { unchecked { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; return x^(x>>16); } }
        public void Blob(Vector3 o,Vector3 r, Color32 col,uint seed)
        {
            if(plants!=null && col.g>col.r && col.g>col.b){
                plants.Shrub(this,o,r,seed);
                return;
            }
            int sides=low ? 4:6;
            Vector3 top=o+new Vector3(.19f*r.x,r.y,.08f*r.z),bottom=o-new Vector3(.08f*r.x,r.y,.15f*r.z);
            Color32 shade=Color32.Lerp(col,C(0x104341),.43f), hi=Color32.Lerp(col,C(0xf2ef8a),.18f);
            Vector3 a=default,b=default;
            for(int i=0;i<=sides;i++){
                float angle=(i*6.2831853f/sides)+(seed%37)*.17f;
                Vector3 c=o+new Vector3(Mathf.Cos(angle)*r.x,-r.y*.31f,Mathf.Sin(angle)*r.z);
                Vector3 d=o+new Vector3(Mathf.Cos(angle+.5f)*r.x*.85f,r.y*.48f,Mathf.Sin(angle+.5f)*r.z*.85f);
                if(i!=0){
                    Tri(bottom,a,c,shade,shade,shade);
                    if(low)Tri(top,c,a,hi,col,col);
                    else{
                        Tri(top,d,b,hi,col,col);
                        Tri(a,b,c,shade,col,shade);Tri(c,b,d,shade,col,col);
                    }
                }
                a=c;b=d;
            }
        }
        // Only used on a pointer press for the handful of lots along the ray.
        // Reuse the procedural triangles so gaps between towers stay clickable.
        internal StreetActor parked;
        // Procedural streets use the same face palette for straights, bends and
        // junctions. Keep lane paint in the mask because it sits above the asphalt.
        internal void KeepRoadSurface(){
            int count=0;
            for(int i=0;i<indices.Count;i+=3){
                int first=indices[i];
                if(!Streets.RoadFace(colors[first]) || normals[first].y<.99f)continue;
                for(int j=0;j<3;j++)indices[count++]=indices[i+j];
            }
            indices.RemoveRange(count,indices.Count-count);
        }

        internal bool Nearest(Ray ray,ref float limit)=>Test(ray,ref limit,false);
        internal bool Intersect(Ray ray,ref float limit)=>Test(ray,ref limit,true);

        // Atlas selection can cull back faces just like its opaque material.
        // Keep two-sided queries for Streets' procedural models.
        bool Test(Ray ray,ref float limit,bool frontOnly)
        {
            bool hit=false;
            for(int i=0;i<indices.Count;i+=3){
                var a=verts[indices[i]];
                var u=verts[indices[i+1]]-a;
                var v=verts[indices[i+2]]-a;
                var p=Vector3.Cross(ray.direction,v);
                float det=Vector3.Dot(p,u);
                if((frontOnly?det:Mathf.Abs(det))<=.000001f)continue;
                var s=ray.origin-a;
                float r=Vector3.Dot(s,p)/det;
                if(r<0||r>1)continue;
                var q=Vector3.Cross(s,u);
                float t=Vector3.Dot(q,ray.direction)/det;
                if(t<0||r+t>1)continue;
                float depth=Vector3.Dot(q,v)/det;
                if(depth<=0||depth>=limit)continue;
                hit=true;limit=depth;
            }
            return hit;
        }
        // Only detailed city chunks encode material IDs in the color stream.
        // Resolve the flat street and facade palette when rebuilding the block.
        internal bool urbanSurfaces;

        internal void ResolveSurfaces(int start,int end){
            for(int i=start;i<end;i++){
                var c=colors[i];
                byte id=Finish(c,normals[i].y);
                if(id==0)continue;
                c.a=(byte)(id+1);
                colors[i]=c;
            }
        }

        static byte Finish(Color32 c, float up){
            if(c.a!=0)return 0;
            int rgb=c.r<<16 | c.g<<8 | c.b;
            if(up>.95f){
                switch(rgb){
                    case 0x56606a:return 1;
                    // Cycle lane resin and markings also pick up aggregate
                    // and rain. Preserve their pigment under the wet film.
                    case 0x387d70:case 0xe4ffea:
                    case 0xf5f3de:case 0xf7d18b:return 2;
                    case 0xcac5b5:case 0xd9ceba:return 3;
                    case 0xeee2c9:return 4;
                    default:return 0;
                }
            }
            if(Mathf.Abs(up)>.15f)return 0;
            if(rgb==0xab7058)return 5;
            if(rgb==0xd6b88f||rgb==0x95897f)return 6;
            if(c.r<166 || c.b>c.r+20 || c.g<148 || c.b<110)return 0;
            switch(rgb){
                case 0xf0b48a:case 0xf3d293:case 0xe89b7d:case 0xe2c9ae:return 5;
                default:return (byte)(c.r-c.b>43 || c.r-c.g>28 ? 0:6);
            }
        }
        // The existing alpha byte uses 0 for matte and 1 for wind. Reserve
        // 2..7 for flat materials and 8..11 for the four corners of a pane.
        // Pane RGB stores the style, original night light and gradient intensity.
        internal void Glazing(float finish){
            for(int k=0;k<4;k++){
                int i=verts.Count-4+k;
                var c=colors[i];
                colors[i]=new Color32((byte)((finish-7)*32),c.a,c.b,(byte)(8+k));
            }
        }
        // A surveyed facade can span multiple grid cells. Every vertex of
        // that building samples the same simulation address in data views.
        List<float> layerLots;
        bool parcelVertices;
        // A curb bay is selectable as street, but carries no through traffic.
        internal (int start,int end) parkingBay;
        // Share the picking mask with the data layers. Leave the square
        // sidewalk apron, street furniture and bridge supports unaddressed.
        internal void MarkRoad(int start,int id){
            BeginAddresses(start);
            for(int i=start;i<verts.Count;i++)
                layerLots.Add((i<parkingBay.start || i>=parkingBay.end) &&
                    normals[i].y>=.99f && Streets.RoadFace(colors[i]) ? id+1 : 0);
            parkingBay=default;
        }
        void BeginAddresses(int start){
            layerLots??=new List<float>(4096);
            parcelVertices=true;
            while(layerLots.Count<start)layerLots.Add(0);
        }
        internal void MarkParcel(int start,int id){
            BeginAddresses(start);
            while(layerLots.Count<verts.Count)layerLots.Add(id+1);
        }
        List<float> ParcelLots(){
            if(!parcelVertices)return null;
            while(layerLots.Count<verts.Count)layerLots.Add(0);
            return layerLots;
        }
        internal void MarkFeature(MapFeature f){
            layerLots??=new List<float>(4096);
            // Negative tags distinguish road strips and park polygons from
            // other scenery. Zero is reserved for procedural grid geometry.
            float owner=f.type==1?f.tile+1:f.type==2?-2:f.type==3?-3:-1;
            while(layerLots.Count<verts.Count)layerLots.Add(owner);
        }
        // The worker owns the scratch until the main thread has copied it.
        // Narrow just the indices in smaller mapped districts. A district can
        // still have more than 65k *indices* when its vertices fit in 16 bits.
        ushort[] compact;
        internal DistrictUpload PrepareDistrict(){
            if(urbanSurfaces)return default;
            var lots=layerLots?.Count>0?layerLots:null;
            // Canopy and live street props are appended after the last mapped
            // feature. Give them the scenery tag so all vertex streams match.
            if(lots!=null)while(lots.Count<verts.Count)lots.Add(-1);
            if(verts.Count>65534)return new DistrictUpload(verts,normals,colors,indices,uv:KitUV(),lots:lots);
            if(lots==null)return default;
            return new DistrictUpload(verts,normals,colors,indices,uv:KitUV(),lots:lots,narrow:CompactIndices());
        }
        ushort[] CompactIndices(){
            if(compact==null||compact.Length<indices.Count){
                int capacity=4096;
                while(capacity<indices.Count)capacity*=2;
                compact=new ushort[capacity];
            }
            for(int j=0;j<indices.Count;j++)compact[j]=checked((ushort)indices[j]);
            return compact;
        }
        // For generated blocks measure bounds alongside the time-sliced
        // material resolution pass, before committing the new mesh.
        Vector3 blockMin,blockMax;
        internal void MeasureBlock(int start,int end)=>
            DistrictUpload.Measure(verts,start,end,ref blockMin,ref blockMax);
        internal DistrictUpload PreparedBlock(){
            var bounds=new Bounds();
            bounds.SetMinMax(blockMin,blockMax);
            return new DistrictUpload(verts,normals,colors,indices,uv:KitUV(),lots:ParcelLots(),prepared:bounds);
        }
        public Mesh Bake(){ Mesh mesh=new Mesh(); Write(mesh); return mesh; }
        public void Write(Mesh mesh)
        {
            if(parcelVertices){
                if(urbanSurfaces)ResolveSurfaces(0,colors.Count);
                mesh.Clear(false);
                // Small generated street and building blocks fit in narrow
                // indices just like mapped districts. Vertex data stays exact.
                var narrow=!CityRendering.Reference&&verts.Count<=65534?CompactIndices():null;
                new DistrictUpload(verts,normals,colors,indices,uv:KitUV(),lots:ParcelLots(),narrow:narrow).Write(mesh);
                return;
            }
            mesh.Clear(false);
            if(verts.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(normals);
            if(urbanSurfaces)ResolveSurfaces(0,colors.Count);
            mesh.SetColors(colors);
            if(KitUV()!=null)mesh.SetUVs(0,kitUv);
            mesh.SetTriangles(indices,0,true);
        }
    }
}
