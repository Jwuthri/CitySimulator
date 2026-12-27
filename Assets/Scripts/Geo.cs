using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    // Workers append flat-shaded faces directly into one set of chunk buffers.
    public sealed class Geo
    {
        public Vector3 origin;
        public Vector3 scale=Vector3.one;
        public bool low;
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
        public void Clear() { verts.Clear(); normals.Clear(); colors.Clear(); indices.Clear(); yaw=0; scale=Vector3.one; origin=default; parked=default; }
        Vector3 P(Vector3 p) {
            p=Vector3.Scale(p,scale);
            return new Vector3(origin.x+p.x*cosine+p.z*sine, origin.y+p.y, origin.z+p.z*cosine-p.x*sine);
        }
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 color) => Tri(a,b,c,color,color,color);
        public void Tri(Vector3 a,Vector3 b,Vector3 c,Color32 ca,Color32 cb,Color32 cc)
        {
            int i=verts.Count;
            a=P(a); b=P(b); c=P(c);
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            verts.Add(a);verts.Add(b);verts.Add(c);
            normals.Add(n);normals.Add(n);normals.Add(n);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);
            indices.Add(i); indices.Add(i+1);indices.Add(i+2);
        }
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 color)
            => Quad(a,b,c,d,color,color,color,color);
        public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 ca,Color32 cb,Color32 cc,Color32 cd)
        {
            int i=verts.Count;
            a=P(a); b=P(b); c=P(c); d=P(d);
            Vector3 n=Vector3.Cross(b-a,c-a).normalized;
            verts.Add(a);verts.Add(b);verts.Add(c);verts.Add(d);
            normals.Add(n);normals.Add(n);normals.Add(n);normals.Add(n);
            colors.Add(ca);colors.Add(cb);colors.Add(cc);colors.Add(cd);
            indices.Add(i);indices.Add(i+1);indices.Add(i+2);
            indices.Add(i);indices.Add(i+2);indices.Add(i+3);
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
            Quad(a+u,b+u,d+u,e+u,c);
            Quad(a,a+u,e+u,e,c); Quad(e,e+u,d+u,d,c);
            Quad(d,d+u,b+u,b,c); Quad(b,b+u,a+u,a,c); Quad(a,e,d,b,c);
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
            Vector3 v=Vector3.forward;
            for(int i=1;i<=sides;i++){
                float a=i*(2*Mathf.PI/sides);
                Vector3 n=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                if(topRadius>0){
                    Quad(bottom+v*radius,bottom+n*radius,top+n*topRadius,top+v*topRadius,color);
                    Tri(top,top+v*topRadius,top+n*topRadius,color);
                } else Tri(bottom+v*radius,bottom+n*radius,top,color);
                Tri(bottom,bottom+n*radius,bottom+v*radius,color); v=n;
            }
        }

        static readonly int[] Leaves={0x75a742,0x469362,0x38835a,0x639945,0x8bb444,0x9bbe52,0x559752,0x4f9d71,0x6eaa48,0x447e53,0x83af48,0xc1c550};
        public void Tree(Vector3 bottom,float height,int seed)
        {
            uint s=Hash((uint)seed);
            float h=height, w=h*(.205f+(s%90)*.001f);
            bool pine=(s>>8)%7==1;
            Color32 col=C(Leaves[s%Leaves.Length]);
            if(pine)col=C((s&1)==0?0x347458:0x30695a);
            if(!low) Cylinder(bottom,.029f*h,h*.52f,C(0x725339),5,h*.018f);
            else if(h>5) Box(bottom+Vector3.up*h*.21f,new Vector3(.05f,.42f,.05f)*h,C(0x654736));
            if(pine){
                Cylinder(bottom+Vector3.up*h*.18f,w*.88f,h*.68f,col,6,0);
                if(!low)Cylinder(bottom+Vector3.up*h*.49f,w*.65f,h*.53f,Color32.Lerp(col,C(0xb4ce75),.15f),6,0);
            } else {
                Blob(bottom+Vector3.up*h*.638f,new Vector3(w,h*.352f,w),col,s);
                if(!low && (s&4)!=0)Blob(bottom+new Vector3(.61f*w,.521f*h,-.4f*w),new Vector3(.67f*w,h*.196f,.67f*w),col,s>>2);
            }
        }
        public static uint Hash(uint x) { unchecked { x ^= x >> 16; x *= 0x7feb352du; x ^= x >> 15; x *= 0x846ca68bu; return x^(x>>16); } }
        public void Blob(Vector3 o,Vector3 r, Color32 col,uint seed)
        {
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
        public Mesh Bake(){ Mesh mesh=new Mesh(); Write(mesh); return mesh; }
        public void Write(Mesh mesh)
        {
            mesh.Clear();
            if(verts.Count>65534)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(verts); mesh.SetNormals(normals); mesh.SetColors(colors);
            mesh.SetTriangles(indices,0,true);
        }
    }
}
