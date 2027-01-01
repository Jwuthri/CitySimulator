using UnityEngine;
using System.Collections.Generic;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal readonly partial struct Lot
    {
        const float PitFloor=SiteShift.PitFloor;
        static readonly Color32 Silt=C(0x795038),Clay=C(0xad7850),Loam=C(0x69503a),
            Gravel=C(0x8b8170),WetConcrete=C(0x92999a);

        // Specify the face's outward direction explicitly. This works for both
        // sides of a rotated lot and for the triangular sides of the ramp.
        void SoilFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 normal,
                      Color32 ca,Color32 cb,Color32 cc,Color32 cd){
            if(Vector3.Dot(Vector3.Cross(b-a,c-a),normal)<0)
                g.Quad(d,c,b,a,cd,cc,cb,ca);
            else g.Quad(a,b,c,d,ca,cb,cc,cd);
        }

        void PitWall(Vector3 a,Vector3 b,Vector3 innerA,Vector3 innerB){
            // Grade, humus, clay and gravel follow the battered cut.
            var upper=C(0x74513a);var middle=C(0xa6754c);var lower=C(0x795339);
            for(int j=0;j<3;j++){
                float f0=j==0?0:j==1?.18f:.68f;
                float f1=j==0?.18f:j==1?.68f:1;
                var p=Vector3.Lerp(a,innerA,f0);var q=Vector3.Lerp(b,innerB,f0);
                var r=Vector3.Lerp(b,innerB,f1);var s=Vector3.Lerp(a,innerA,f1);
                var normal=Vector3.up;
                var top=j==0?upper:j==1?middle:lower;
                var bottom=j==0?middle:j==1?Clay:lower;
                SoilFace(p,q,r,s,normal,top,top,bottom,bottom);
            }
            if(!Fine)return;
            float length=(b-a).magnitude;
            int count=CeilToInt(length/.88f);
            for(int j=1;j<count;j++){
                float t=j/(float)count;
                var p=Vector3.Lerp(Vector3.Lerp(a,b,t),Vector3.Lerp(innerA,innerB,t),.77f);
                float h=.043f+Pick(183+j,7)*.012f;
                g.Blob(p,V(h*1.8f,h,h*1.45f),j%2==0?Gravel:Clay,(uint)(seed+j));
            }
        }

        void Excavation(float w,float d,int progress){
            float x=w*.5f,z=d*.5f, inset=.46f;
            if(w<6||d<6)return;
            g.DigFootings(w,d,progress,seed);
            var a=V(-x,.08f,-z);var b=V(x,.08f,-z);
            var c=V(x,.08f,z);var e=V(-x,.08f,z);
            var ia=V(-x+inset,PitFloor,-z+inset);var ib=V(x-inset,PitFloor,-z+inset);
            var ic=V(x-inset,PitFloor,z-inset);var ie=V(-x+inset,PitFloor,z-inset);
            PitWall(b,c,ib,ic);PitWall(c,e,ic,ie);PitWall(e,a,ie,ia);
            float half=1.82f;
            PitWall(a,V(-half,.08f,-z),ia,V(-half,PitFloor,-z+inset));
            PitWall(V(half,.08f,-z),b,V(half,PitFloor,-z+inset),ib);
            // Ramp top and the exposed triangular sides meet the pit floor.
            float end=-z+Min(4.3f,d*.75f);
            var l0=V(-half,.081f,-z);var r0=V(half,.081f,-z);
            var l1=V(-half,PitFloor+.008f,end);var r1=V(half,PitFloor+.008f,end);
            SoilFace(l0,r0,r1,l1,Vector3.up,Clay,Clay,Loam,Loam);
            g.Tri(l0,V(-half,PitFloor,-z),l1,Clay,Silt,Loam);
            g.Tri(r0,r1,V(half,PitFloor,-z),Clay,Loam,Silt);
            if(!Fine)return;
            // Timber stakes hold the cut at the rear and sides. The entrance
            // remains clear for deliveries.
            for(int side=-1;side<=1;side+=2){
                float xx=side*(x-inset-.08f);
                for(float zz=-z+1.1f;zz<z-.8f;zz+=2.3f){
                    B(xx,-.44f,zz,.13f,1.03f,.13f,Deck);
                    B(xx,-.06f,zz,.18f,.10f,.18f,Formwork);
                }
                B(xx,-.61f,0,.11f,.20f,d-1.4f,Deck);
            }
            for(float xx=-x+1;xx<x-.7f;xx+=2.3f)
                B(xx,-.44f,z-inset-.08f,.13f,1.03f,.13f,Deck);
            B(0,-.61f,z-inset-.08f,w-1.2f,.20f,.11f,Deck);
        }

        void FoundationPour(Rect r,int progress){
            float x=r.center.x,z=r.center.y;
            // The bed is compacted aggregate. Concrete advances towards
            // the entrance, covering the mesh as the pour proceeds.
            B(x,.053f,z,r.width,.104f,r.height,Gravel);
            float poured=r.height*InverseLerp(20,39,progress);
            float exposed=Max(0,r.height-poured);
            float boundary=r.yMax-poured;
            if(exposed>.05f&&Fine){
                for(float u=r.xMin+.29f;u<r.xMax;u+=.62f)
                    B(u,.164f,(r.yMin+boundary)*.5f,.034f,.034f,exposed,Rebar);
                for(float v=r.yMin+.29f;v<boundary;v+=.62f)
                    B(x,.193f,v,r.width,.034f,.034f,Rebar);
            }
            if(poured>.03f){
                B(x,.171f,r.yMax-poured*.5f,r.width,.205f,poured,WetConcrete);
                B(x,.271f,r.yMax-poured*.5f,r.width,.018f,poured,C(0xa3a9a8));
            }
            if(exposed>.14f&&poured>.14f)
                B(x,.233f,boundary,r.width,.22f,.092f,Formwork);
        }

        // Use the surveyed triangles for the bed and the advancing pour.
        // Rebar is clipped against those same triangles, including courtyard
        // voids and irregular property boundaries.
        void SurveyFoundation(BlockEnvelope block,int progress){
            var roof=block.roof;
            float front=float.MaxValue,back=float.MinValue;
            for(int i=0;i<roof.Count;i++){
                front=Min(front,roof[i].y);back=Max(back,roof[i].y);
            }
            if(roof.Count<3)return;
            float edge=Lerp(back,front,InverseLerp(20,39,progress));
            var polygon=new Vector2[4];
            var triangle=new Vector2[3];
            for(int i=0;i<roof.Count;i+=3){
                for(int j=0;j<3;j++)triangle[j]=roof[i+j];
                g.Tri(AtHeight(triangle[0],.104f),AtHeight(triangle[1],.104f),
                    AtHeight(triangle[2],.104f),Gravel);
                int n=0;
                var a=triangle[2];
                for(int j=0;j<3;j++){
                    var b=triangle[j];
                    if((a.y>=edge)!=(b.y>=edge))
                        polygon[n++]=Vector2.Lerp(a,b,(edge-a.y)/(b.y-a.y));
                    if(b.y>=edge)polygon[n++]=b;
                    a=b;
                }
                for(int j=1;j<n-1;j++)
                    g.Tri(AtHeight(polygon[0],.281f),AtHeight(polygon[j],.281f),
                        AtHeight(polygon[j+1],.281f),WetConcrete);
                if(!Fine||edge<=front+.02f)continue;
                // Intersect each grid bar with this plate triangle.
                for(int axis=0;axis<2;axis++){
                    float lo=float.MaxValue,hi=float.MinValue;
                    for(int j=0;j<3;j++){
                        float v=axis==0?triangle[j].x:triangle[j].y;
                        lo=Min(lo,v);hi=Max(hi,v);
                    }
                    for(float v=Ceil(lo/.62f)*.62f;v<hi;v+=.62f){
                        float from=float.MaxValue,to=float.MinValue;
                        a=triangle[2];
                        for(int j=0;j<3;j++){
                            var b=triangle[j];
                            float av=axis==0?a.x:a.y,bv=axis==0?b.x:b.y;
                            if((av>v)!=(bv>v)){
                                var q=Vector2.Lerp(a,b,(v-av)/(bv-av));
                                float u=axis==0?q.y:q.x;
                                from=Min(from,u);to=Max(to,u);
                            }
                            a=b;
                        }
                        if(to<=from)continue;
                        Vector2 p=axis==0?new Vector2(v,from):new Vector2(from,v);
                        Vector2 q2=axis==0?new Vector2(v,to):new Vector2(to,v);
                        if(p.y>=edge&&q2.y>=edge)continue;
                        if(p.y>edge)p=Vector2.Lerp(p,q2,(edge-p.y)/(q2.y-p.y));
                        if(q2.y>edge)q2=Vector2.Lerp(q2,p,(edge-q2.y)/(p.y-q2.y));
                        if((q2-p).sqrMagnitude>.001f)
                            g.Beam(AtHeight(p,.16f+axis*.033f),AtHeight(q2,.16f+axis*.033f),.034f,Rebar);
                    }
                }
            }
        }
    }

    public sealed partial class Geo
    {
        // Reuse the subdivision grid for the next excavated site in this
        // district. Each footing edge becomes a grid line. Overlapping wings
        // therefore have one trench bed and no coplanar floors.
        List<Rect> trenches;
        List<float> footingX,footingZ;
        bool[] trenchCells;
        internal void BeginFootings(){
            trenches??=new List<Rect>();
            footingX??=new List<float>();footingZ??=new List<float>();
            trenches.Clear();footingX.Clear();footingZ.Clear();
        }

        internal void FootingTrench(Rect r){
            if(Min(r.width,r.height)<1.8f)return;
            const float radius=.34f;
            for(int side=-1;side<=1;side+=2){
                trenches.Add(new Rect(r.center.x+side*r.width*.5f-radius,r.yMin-radius,
                    2*radius,r.height+2*radius));
                trenches.Add(new Rect(r.xMin-radius,r.center.y+side*r.height*.5f-radius,
                    r.width+2*radius,2*radius));
            }
        }

        static void SortFootingLines(List<float> lines,float size){
            float edge=size*.5f;
            lines.Add(-edge);lines.Add(edge);
            int steps=CeilToInt(size/3);
            for(int j=1;j<steps;j++)lines.Add(Lerp(-edge,edge,j/(float)steps));
            lines.Sort();
            int used=0;
            for(int i=0;i<lines.Count;i++){
                float v=Clamp(lines[i],-edge,edge);
                if(used==0||v-lines[used-1]>.01f)lines[used++]=v;
            }
            lines[used-1]=edge;
            lines.RemoveRange(used,lines.Count-used);
        }

        internal void DigFootings(float w,float d,int progress,int seed){
            foreach(var r in trenches){
                footingX.Add(r.xMin);footingX.Add(r.xMax);
                footingZ.Add(r.yMin);footingZ.Add(r.yMax);
            }
            // Retain a level haul road across the trenches.
            footingX.Add(-1.64f);footingX.Add(1.64f);
            SortFootingLines(footingX,w);SortFootingLines(footingZ,d);
            int nx=footingX.Count-1,nz=footingZ.Count-1;
            if(trenchCells==null||trenchCells.Length<nx*nz)trenchCells=new bool[NextPowerOfTwo(nx*nz)];
            System.Array.Clear(trenchCells,0,nx*nz);
            foreach(var r in trenches){
                for(int j=0;j<nz;j++){
                    float z=(footingZ[j]+footingZ[j+1])*.5f;
                    if(z<r.yMin||z>r.yMax)continue;
                    for(int i=0;i<nx;i++){
                        float x=(footingX[i]+footingX[i+1])*.5f;
                        if(x>=r.xMin&&x<=r.xMax&&(Abs(x)>1.64f||z>d*.24f))trenchCells[j*nx+i]=true;
                    }
                }
            }
            const float grade=SiteShift.PitFloor;
            float bed=grade-Lerp(.16f,.33f,InverseLerp(0,15,progress));
            var baseColor=C(0x463126);var clay=C(0x956241);
            void Bank(Vector3 a,Vector3 b){
                var rise=Vector3.up*(grade-bed);
                Quad(a,b,b+rise,a+rise,baseColor,baseColor,clay,clay);
                if(!low&&progress>=8&&(a-b).sqrMagnitude>.12f)
                    Beam(a+rise*.72f,b+rise*.72f,.056f,C(0xbd8851));
            }
            for(int j=0;j<nz;j++)for(int i=0;i<nx;i++){
                int k=j*nx+i;
                bool cut=trenchCells[k];
                float y=cut?bed:grade;
                var a=new Vector3(footingX[i],y,footingZ[j]);
                var b=new Vector3(footingX[i],y,footingZ[j+1]);
                var c=new Vector3(footingX[i+1],y,footingZ[j+1]);
                var e=new Vector3(footingX[i+1],y,footingZ[j]);
                float tone=(Lot.Hash(seed,k+4411)%100)*.01f;
                Quad(a,b,c,e,cut?baseColor:Color32.Lerp(C(0x61442f),C(0x6e4d37),tone));
                if(!cut)continue;
                if(i==0||!trenchCells[k-1])Bank(b,a);
                if(i+1==nx||!trenchCells[k+1])Bank(e,c);
                if(j==0||!trenchCells[k-nx])Bank(a,e);
                if(j+1==nz||!trenchCells[k+nx])Bank(c,b);
            }
        }
    }
}
