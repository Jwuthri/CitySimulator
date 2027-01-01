using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal static partial class StreetVision
    {
        internal sealed partial class ParisIndex
        {
            [Serializable] sealed class BoundaryFile
            {
                public BoundarySegment[] segments;
                public BoundaryTree[] trees;
            }
            [Serializable] sealed class BoundarySegment
            {
                public float x,z,x2,z2,height;
                public string kind,material;
                public bool historic;
                internal uint seed;
            }
            [Serializable] sealed class BoundaryTree
            {
                public float x,z,height;
                internal uint seed;
            }
            sealed class BoundaryCell
            {
                internal readonly List<BoundarySegment> walls=new();
                internal readonly List<BoundaryTree> trees=new();
            }

            // Region districts use 256 m cells with an 8 m offset. The outer
            // survey uses 512 m cells aligned to the world origin.
            readonly Dictionary<Vector2Int,BoundaryCell> boundaryCentral=new();
            readonly Dictionary<Vector2Int,BoundaryCell> boundaryWorld=new();
            static bool FiniteBoundary(float f)=>!float.IsNaN(f)&&!float.IsInfinity(f)&&Abs(f)<100000;
            static bool InBoundaryRegion(float x,float z)=>x>=-8&&z>=-8&&x<8184&&z<8184;
            static Vector2Int BoundaryKey(float x,float z,bool central){
                float size=central?256:512,offset=central?8:0;
                return new Vector2Int(FloorToInt((x+offset)/size),FloorToInt((z+offset)/size));
            }
            static BoundaryCell BoundaryBucket(Dictionary<Vector2Int,BoundaryCell> index,Vector2Int key){
                if(!index.TryGetValue(key,out var cell))index.Add(key,cell=new BoundaryCell());
                return cell;
            }
            static uint BoundarySeed(float x,float z,float xx,float zz){
                unchecked{
                    uint a=(uint)RoundToInt(x*4),b=(uint)RoundToInt(z*4);
                    uint c=(uint)RoundToInt(xx*4),d=(uint)RoundToInt(zz*4);
                    return Hash(a*73856093u ^ b*19349663u ^ c*83492791u ^ d*2654435761u);
                }
            }
            void LoadBoundaries(string folder){
                boundaryCentral.Clear();boundaryWorld.Clear();
                string path=Path.Combine(folder,"ParisStreetBoundary.json");
                if(!File.Exists(path))return;
                try{
                    var data=JsonUtility.FromJson<BoundaryFile>(File.ReadAllText(path));
                    if(data==null)return;
                    if(data.segments!=null)foreach(var s in data.segments){
                        if(s==null||!FiniteBoundary(s.x)||!FiniteBoundary(s.z)||!FiniteBoundary(s.x2)||
                           !FiniteBoundary(s.z2)||!FiniteBoundary(s.height)||s.height<=0||
                           s.kind is not ("wall" or "fence" or "hedge"))continue;
                        float dx=s.x2-s.x,dz=s.z2-s.z;
                        if(dx*dx+dz*dz<.09f||dx*dx+dz*dz>2048*2048)continue;
                        s.seed=BoundarySeed(s.x,s.z,s.x2,s.z2);
                        float x0=Min(s.x,s.x2),z0=Min(s.z,s.z2),x1=Max(s.x,s.x2),z1=Max(s.z,s.z2);
                        for(int mode=0;mode<2;mode++){
                            bool central=mode==0;
                            var index=central?boundaryCentral:boundaryWorld;
                            var lo=BoundaryKey(x0,z0,central);var hi=BoundaryKey(x1,z1,central);
                            if(central){
                                lo.x=Max(0,lo.x);lo.y=Max(0,lo.y);
                                hi.x=Min(RealRegion.Across-1,hi.x);hi.y=Min(RealRegion.Across-1,hi.y);
                            }else if(InBoundaryRegion(x0,z0)&&InBoundaryRegion(x1,z1))continue;
                            for(int z=lo.y;z<=hi.y;z++)for(int x=lo.x;x<=hi.x;x++)
                                BoundaryBucket(index,new Vector2Int(x,z)).walls.Add(s);
                        }
                    }
                    if(data.trees!=null)foreach(var t in data.trees){
                        if(t==null||!FiniteBoundary(t.x)||!FiniteBoundary(t.z)||
                           !FiniteBoundary(t.height)||t.height<2)continue;
                        t.seed=BoundarySeed(t.x,t.z,t.x,t.z);
                        bool central=InBoundaryRegion(t.x,t.z);
                        BoundaryBucket(central?boundaryCentral:boundaryWorld,BoundaryKey(t.x,t.z,central)).trees.Add(t);
                    }
                }catch(Exception e) when(e is IOException||e is ArgumentException||e is UnauthorizedAccessException){
                    boundaryCentral.Clear();boundaryWorld.Clear();
                    Debug.LogWarning("Paris street boundaries · "+e.Message);
                }
            }

            // Clip a segment in its original parameter space. Drawing only
            // the owned interval prevents overlap at district seams.
            static bool BoundaryEdge(float p,float q,ref float a,ref float b){
                if(Abs(p)<.00001f)return q>=0;
                float r=q/p;
                if(p<0){if(r>b)return false;if(r>a)a=r;}
                else{if(r<a)return false;if(r<b)b=r;}
                return true;
            }
            static bool BoundaryClip(float x,float z,float dx,float dz,float left,float bottom,float right,float top,
                                     ref float a,ref float b){
                return BoundaryEdge(-dx,x-left,ref a,ref b)&&BoundaryEdge(dx,right-x,ref a,ref b)&&
                       BoundaryEdge(-dz,z-bottom,ref a,ref b)&&BoundaryEdge(dz,top-z,ref a,ref b)&&b>a+.00001f;
            }
            internal void DrawBoundaries(Geo g,int district){
                if((uint)district>=RealRegion.Chunks)return;
                int x=district%RealRegion.Across,z=district/RealRegion.Across;
                var key=new Vector2Int(x,z);
                if(!boundaryCentral.TryGetValue(key,out var cell))return;
                DrawBoundaryCell(g,cell,x*256-8,z*256-8,256,false);
            }
            internal void DrawBoundaries(Geo g,Vector2Int cell){
                if(!boundaryWorld.TryGetValue(cell,out var bucket))return;
                DrawBoundaryCell(g,bucket,cell.x*512,cell.y*512,512,true);
            }
            static void DrawBoundaryCell(Geo g,BoundaryCell cell,float x,float z,float size,bool outer){
                foreach(var s in cell.walls){
                    float dx=s.x2-s.x,dz=s.z2-s.z,a=0,b=1;
                    // Segments precisely on the upper edge belong to the next cell.
                    if((Abs(dx)<.0001f&&Abs(s.x-x-size)<.0001f)||
                       (Abs(dz)<.0001f&&Abs(s.z-z-size)<.0001f))continue;
                    if(!BoundaryClip(s.x,s.z,dx,dz,x,z,x+size,z+size,ref a,ref b))continue;
                    if(outer){
                        float ca=a,cb=b;
                        if(BoundaryClip(s.x,s.z,dx,dz,-8,-8,8184,8184,ref ca,ref cb)){
                            if(ca>a)DrawBoundary(g,s,a,ca);
                            if(cb<b)DrawBoundary(g,s,cb,b);
                            continue;
                        }
                    }
                    DrawBoundary(g,s,a,b);
                }
                foreach(var t in cell.trees){
                    var p=new Vector3(t.x,.06f,t.z);
                    float h=Clamp(t.height,2,30);
                    if(g.plants!=null){
                        MappedArt.Plant(g,p,h,t.seed,PlantingSite.Pollard);
                    }else{
                        // The outer survey currently uploads one solid mesh per
                        // cell. Keep its trees inexpensive until it has a
                        // separate PlantBatch upload like the central region.
                        var bark=C(0x6e5941);
                        var leaf=Color32.Lerp(C(0x447940),C(0x718d43),((t.seed>>8)%17)/16f);
                        g.Cylinder(p,h*.031f,h*.59f,bark,5,h*.014f);
                        var crown=p+Vector3.up*(h*.70f);
                        g.Blob(crown,new Vector3(h*.29f,h*.30f,h*.28f),leaf,t.seed);
                    }
                }
            }
            static void DrawBoundary(Geo g,BoundarySegment s,float a,float b){
                var start=new Vector3(s.x,.035f,s.z);
                var delta=new Vector3(s.x2-s.x,0,s.z2-s.z);
                float length=delta.magnitude;
                var dir=delta/length;
                var side=new Vector3(-dir.z,0,dir.x);
                float yaw=Atan2(-dir.z,dir.x)*Rad2Deg;
                float lo=a*length,hi=b*length,span=hi-lo;
                if(span<.08f)return;
                var center=start+dir*((lo+hi)*.5f);
                float h=Clamp(s.height,.5f,12);
                void Box(Vector3 p,float y,float w,float ht,float depth,Color32 c)=>
                    g.Box(p+Vector3.up*y,new Vector3(w,ht,depth),c,yaw);
                if(s.kind=="hedge"){
                    var leaf=C(0x567840);
                    Box(center,h*.46f,span,h*.92f,.76f,leaf);
                    if(!g.low){
                        int n=Max(1,CeilToInt(span/1.45f));
                        for(int i=0;i<n;i++){
                            uint v=Hash(s.seed+(uint)(FloorToInt(lo/1.45f)+i));
                            var p=start+dir*(lo+span*(i+.5f)/n)+Vector3.up*(h*.88f);
                            g.Blob(p,new Vector3(.79f,.15f+(v%5)*.018f,.56f),
                                Color32.Lerp(leaf,C(0x789348),(v%11)*.035f),v);
                        }
                    }
                    return;
                }
                if(s.kind=="fence"){
                    bool wood=s.material=="wood";
                    var iron=C(wood?0x655347:0x394840);
                    float rail=wood?.09f:.045f;
                    Box(center,h*.26f,span,rail,rail,iron);
                    Box(center,h*.82f,span,rail,rail,iron);
                    float spacing=wood?.24f:.23f;
                    int first=CeilToInt(lo/spacing),last=FloorToInt(hi/spacing);
                    // Restrict tiny bars on unusually long survey segments.
                    int stride=Max(1,CeilToInt((last-first+1)/300f));
                    first=CeilToInt(first/(float)stride)*stride;
                    for(int i=first;i<=last;i+=stride){
                        var p=start+dir*(i*spacing);
                        Box(p,h*.5f,wood?.15f:.027f,h,wood?.063f:.027f,iron);
                    }
                    float postStep=2.05f;
                    for(int i=CeilToInt(lo/postStep);i<=FloorToInt(hi/postStep);i++){
                        var p=start+dir*(i*postStep);
                        Box(p,h*.5f,.087f,h+.10f,.087f,iron);
                        if(!g.low&&!wood)g.Cylinder(p+Vector3.up*(h+.05f),.073f,.13f,iron,5,0);
                    }
                    return;
                }

                bool brick=s.material=="brick", concrete=s.material=="concrete", metal=s.material=="metal";
                var face=C(brick?0x9d624b:concrete?0xaaa89c:metal?0x5b6058:s.historic?0xb5a184:0xb7a78e);
                var mortar=Color32.Lerp(face,C(0x766e60),.42f);
                var cap=Color32.Lerp(face,C(0xd1c4a9),.44f);
                float depth=Clamp(h*.16f,.24f,.62f),baseH=Min(.31f,h*.18f),capH=Min(.17f,h*.12f);
                Box(center,h*.5f,span,h,depth,mortar);
                Box(center,baseH*.5f,span,baseH,depth+.075f,face);
                Box(center,h-capH*.5f,span+.025f,capH,depth+.16f,cap);
                if(g.low)return;
                float body=h-baseH-capH;
                int courses=Clamp(RoundToInt(body/(brick?.24f:.43f)),1,12);
                float ch=body/courses,block=brick?.54f:1.35f;
                for(int row=0;row<courses;row++){
                    float shift=(row&1)*block*.5f;
                    int n0=FloorToInt((lo+shift)/block),n1=FloorToInt((hi+shift)/block);
                    // Very long walls retain courses without unbounded brick geometry.
                    int stride=Max(1,CeilToInt((n1-n0+1)/180f));
                    for(int j=n0;j<=n1;j+=stride){
                        float l=Max(lo,j*block-shift)+.009f;
                        float r=Min(hi,(j+stride)*block-shift)-.009f;
                        if(r<=l)continue;
                        uint v=Hash(s.seed ^ unchecked((uint)(row*7919+j*104729)));
                        var color=Color32.Lerp(face,(v&1)==0?cap:mortar,((v>>8)%13)*.012f);
                        float y0=baseH+row*ch+.008f,y1=baseH+(row+1)*ch-.008f;
                        for(int sign=-1;sign<=1;sign+=2){
                            var p=start+dir*l+side*(sign*(depth*.5f+.002f));
                            var q=start+dir*r+side*(sign*(depth*.5f+.002f));
                            var u=Vector3.up;
                            if(sign>0)g.Quad(p+u*y0,q+u*y0,q+u*y1,p+u*y1,color);
                            else g.Quad(q+u*y0,p+u*y0,p+u*y1,q+u*y1,color);
                        }
                    }
                }
            }
        }
    }
}
