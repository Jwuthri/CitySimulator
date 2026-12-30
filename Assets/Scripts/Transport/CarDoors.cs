using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Clip just the street LOD, at import for the resident fleet and once
    // on loading a kit. A door and its parent remain one instanced mesh.
    public static class CarDoors
    {
        // Waist, roof rail, hinge, top of the A pillar. Model space +Z forward.
        static readonly Vector4[] opening={
            new(.985f,1.35f,.72f,.115f),new(.885f,1.17f,.54f,.025f),
            new(1.01f,1.35f,.78f,.115f),new(1.21f,1.57f,.74f,.067f),
            new(.98f,1.33f,.73f,.15f),new(1.03f,1.34f,.78f,.174f)
        };
        static Vector4 Profile(Bounds b,int model,bool kit){
            if(Cargo(model,kit))return new Vector4(b.max.y*.291f,b.max.y*.898f,b.min.z+.41f,b.extents.x*.77f);
            if(!kit)return opening[model];
            float h=b.max.y,l=b.size.z;
            return new Vector4(h*.665f,h*.917f,l*.165f,l*.032f);
        }
        static bool Cargo(int model,bool kit)=>kit?model==7:model==6;
        internal static Vector4 Pivot(Bounds b,int model,bool kit){
            var f=Profile(b,model,kit);
            if(Cargo(model,kit))return new Vector4(0,0,f.x,f.y);
            return new Vector4(b.extents.x*.913f,f.z,0,0);
        }
        // Coupe bodies have one long door. On four-door models use the
        // actual rear quarter and keep the lower edge clear of the arch.
        internal static bool Rear(int model,bool kit)=>model!=1&&!Cargo(model,kit);
        internal static Vector4 Screen(Bounds b,int model,bool kit){
            var f=Profile(b,model,kit);
            return new Vector4(f.x,f.y,f.z,f.w);
        }
        internal static Vector4 Motion(float travel,bool rear=false){
            float turn=travel*.94f;
            return new Vector4(Cos(turn),Sin(turn),0,(travel>0?2:3)+(rear?3:0));
        }
        public static void Bake(Mesh mesh,int model,bool kit){
            var box=mesh.bounds;
            var f=Profile(box,model,kit);
            bool cargo=Cargo(model,kit);
            float back=model==1?-.57f:-.297f;
            float bottom=Max(.245f,f.x*.31f),edge=box.extents.x*.627f;
            var p=new List<Vector3>();var n=new List<Vector3>();
            var uv=new List<Vector2>();var tags=new List<Vector4>();
            mesh.GetVertices(p);mesh.GetNormals(n);mesh.GetUVs(0,uv);mesh.GetUVs(1,tags);
            var tri=mesh.triangles;
            var output=new List<int>(tri.Length+4096);
            // Each split emits a fixed portion, passing only the remainder
            // to the next plane. Retain the original opaque/glass order.
            int[] src=new int[14],inside=new int[14],outside=new int[14];
            var moved=new Dictionary<int,int>();
            int section=0;
            float trunk=box.min.z*.702f;
            float Distance(int plane,Vector3 v,int side){
                if(section==2)return plane switch{
                    0=>trunk-v.z,1=>v.y-f.x*.776f,2=>f.x*1.09f-v.y,
                    3=>box.extents.x*.627f-v.x,_=>box.extents.x*.627f+v.x
                };
                if(section==1)return plane switch{
                    0=>side*v.x-edge,1=>v.y-bottom,2=>f.y-v.y,
                    3=>back-v.z,4=>v.z+box.size.z*.268f,
                    _=>v.z+.66f+(v.y-bottom)*.86f
                };
                if(cargo)return plane switch{
                    0=>f.z-v.z,1=>v.y-f.x,2=>f.y-v.y,3=>f.w-v.x,_=>f.w+v.x
                };
                switch(plane){
                    case 0:return side*v.x-edge;
                    case 1:return v.y-bottom;
                    case 2:return f.y-v.y;
                    case 3:return v.z-back;
                    case 4:return f.z-v.z;
                    default:return (f.z-v.z)*(f.y-f.x)-(v.y-f.x)*(f.z-f.w);
                }
            }
            int Add(Vector3 point,Vector3 normal,Vector2 t,Vector4 tag){
                p.Add(point);n.Add(normal);uv.Add(t);tags.Add(tag);return p.Count-1;
            }
            void Fan(int[] poly,int count){
                for(int k=2;k<count;k++){
                    output.Add(poly[0]);output.Add(poly[k-1]);output.Add(poly[k]);
                }
            }
            int passes=!kit&&model==4?3:Rear(model,kit)?2:1;
            for(section=0;section<passes;section++){
            if(section>0){
                tri=output.ToArray();output.Clear();moved.Clear();
            }
            for(int i=0;i<tri.Length;i+=3){
                int a=tri[i],b=tri[i+1],c=tri[i+2];
                int side=p[a].x+p[b].x+p[c].x>0?1:-1;
                int size=3;src[0]=a;src[1]=b;src[2]=c;
                if(tags[a].x!=0||tags[b].x!=0||tags[c].x!=0||
                   (section>0&&(tags[a].y!=0||tags[b].y!=0||tags[c].y!=0))||
                   (section==2?Min(p[a].z,Min(p[b].z,p[c].z))>trunk:
                   cargo?Min(p[a].z,Min(p[b].z,p[c].z))>f.z:
                   Max(p[a].x*side,Max(p[b].x*side,p[c].x*side))<edge)){
                    Fan(src,size);continue;
                }
                for(int plane=0;plane<(cargo||section==2?5:6)&&size>=3;plane++){
                    int v=src[size-1],yes=0,no=0;
                    float d=Distance(plane,p[v],side);
                    for(int j=0;j<size;j++){
                        int w=src[j];float e=Distance(plane,p[w],side);
                        if((d>=0)!=(e>=0)){
                            float t=d/(d-e);
                            int cut=Add(Vector3.LerpUnclamped(p[v],p[w],t),Vector3.LerpUnclamped(n[v],n[w],t).normalized,
                                Vector2.LerpUnclamped(uv[v],uv[w],t),Vector4.LerpUnclamped(tags[v],tags[w],t));
                            inside[yes++]=outside[no++]=cut;
                        }
                        if(e>=0)inside[yes++]=w;else outside[no++]=w;
                        v=w;d=e;
                    }
                    Fan(outside,no);
                    var temp=src;src=inside;inside=temp;size=yes;
                }
                if(size<3)continue;
                for(int j=0;j<size;j++){
                    int v=src[j];
                    if(!moved.TryGetValue(v,out int k)){
                        var tag=tags[v];tag.y=cargo?8:section==2?9:side*(section==1?5:4);
                        k=Add(p[v],n[v],uv[v],tag);moved.Add(v,k);
                    }
                    src[j]=k;
                }
                Fan(src,size);
            }
            }
            // Inward-facing upholstery and latch. The cabin recess stays
            // on the chassis. Negative x tags select the existing seat finish.
            for(int s=-1;s<=1;s+=2){
                float x=box.extents.x*s,span=f.z-back,mid=(back+f.z)*.5f;
                void Slab(float width,float y,float z,float depth,float h,float length,float tone,bool hinge,bool rear=false){
                    var center=new Vector3(x*width,y,z);
                    var dims=new Vector3(depth,h,length);
                    for(int axis=0;axis<3;axis++)for(int sign=-1;sign<=1;sign+=2){
                        var normal=Vector3.zero;var u=normal;var v=normal;
                        normal[axis]=sign;u[(axis+1)%3]=sign;v[(axis+2)%3]=1;
                        for(int j=0;j<4;j++){
                            var pt=normal+u*(j==0||j==3?-1:1)+v*(j<2?-1:1);
                            src[j]=Add(center+Vector3.Scale(dims,pt)*.5f,normal,new Vector2(j==0||j==3?0:1,j<2?0:1),
                                new Vector4(-tone,hinge?s*(rear?5:4):0,-1,0));
                        }
                        Fan(src,4);
                    }
                }
                if(cargo){
                    // Dark cargo hold and stacked parcels, behind the moving
                    // shutter. No second vehicle or per-stop material.
                    if(s<0)continue;
                    float h=f.y-f.x;
                    Slab(0,f.x+h*.5f,f.z+.41f,2*f.w+.1f,h+.1f,.071f,.051f,false);
                    Slab(0,f.x-.022f,f.z+.08f,2*f.w,.064f,.93f,.106f,false);
                    for(int side=-1;side<=1;side+=2){
                        Slab(side*.753f,f.x+h*.5f,f.z+.084f,.049f,h,.857f,.075f,false);
                        for(int j=0;j<(side<0?2:1);j++){
                            float y=f.x+.224f+j*.443f;
                            Slab(side*.32f,y,f.z-.018f,.53f,.424f,.49f,.30f,false);
                            Slab(side*.32f,y,f.z-.268f,.052f,.42f,.018f,.48f,false);
                        }
                    }
                    continue;
                }
                float height=f.x-bottom;
                float lining=kit?(model==1||model==5?.65f:.74f):.799f;
                Slab(lining,bottom+height*.5f,mid,.042f,height-.045f,span-.064f,.094f,true);
                Slab(lining-.043f,bottom+height*.57f,mid,.073f,.064f,span*.6f,.162f,true);
                Slab(lining-.045f,bottom+height*.78f,mid+.12f,.038f,.037f,.168f,.52f,true);
                Slab(lining,bottom+height*.32f,back+.031f,.043f,.048f,.021f,.41f,true);
                if(Rear(model,kit)){
                    Slab(.68f,bottom+height*.51f,-.474f,.035f,height-.091f,.313f,.094f,true,true);
                    Slab(.51f,bottom+.17f,-.653f,.365f,.16f,.48f,.126f,false);
                    Slab(.51f,bottom+.397f,-.878f,.354f,.52f,.098f,.102f,false);
                }
                if(!kit&&model==4&&s>0){
                    Slab(0,f.x*.75f,trunk-.27f,1.08f,.055f,.63f,.065f,false);
                    Slab(0,f.x*.89f,trunk+.03f,1.08f,.37f,.07f,.054f,false);
                    Slab(.15f,f.x*.849f,trunk-.247f,.655f,.16f,.423f,.24f,false);
                }
                Slab(.48f,bottom+.154f,mid,.38f,.175f,.51f,.126f,false);
                Slab(.51f,bottom+.36f,back+.044f,.39f,.59f,.108f,.102f,false);
                Slab(.64f,bottom-.015f,mid,.42f,.058f,span,.08f,false);
            }
            if(p.Count>65534)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(p);mesh.SetNormals(n);mesh.SetUVs(0,uv);mesh.SetUVs(1,tags);
            mesh.SetTriangles(output,0);
            mesh.RecalculateTangents();
        }
    }
}
