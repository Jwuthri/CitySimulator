using System.Collections.Generic;
using UnityEngine;

namespace Haven
{
    public sealed partial class Geo
    {
        // Reuse a separate buffer per district builder. A future roof, planting
        // batch or service outlet must never escape into the live block.
        Geo shell;
        internal bool assemblingFacade;
        internal Geo BeginShell(){
            shell??=new Geo{plants=new PlantBatch{Lod=2},assemblingFacade=true};
            shell.Clear();shell.plants.Reset();shell.low=low;shell.roofArea=0;
            shell.origin=origin;shell.yaw=yaw;shell.scale=scale;
            shell.urbanSurfaces=urbanSurfaces;
            return shell;
        }

        // Keep the largest pitched roof from the actual house model, in
        // world space so a rotated gable or inset hip has the same ridge.
        float roofArea;
        Vector3 eaveA,eaveB,eaveC,eaveD,ridgeA,ridgeB;
        internal void RecordRoof(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 r,Vector3 s){
            float area=(a-b).magnitude*(b-c).magnitude;
            if(area<=roofArea||r.y-a.y<1)return;
            roofArea=area;
            eaveA=P(a);eaveB=P(b);eaveC=P(c);eaveD=P(d);ridgeA=P(r);ridgeB=P(s);
        }
        internal bool FrameRoof(float deck,Vector3 axis,float limit){
            var src=shell;
            if(src.roofArea<16||Mathf.Abs(src.eaveA.y-deck)>.55f)return false;
            var saved=origin;var heading=yaw;var size=scale;
            origin=default;yaw=0;scale=Vector3.one;
            var a=src.eaveA;var b=src.eaveB;var c=src.eaveC;var d=src.eaveD;
            var r=src.ridgeA;var s=src.ridgeB;
            var wood=C(0xd49651);var pine=C(0xffcb80);
            float run=(d-a).magnitude;
            float inset=Vector3.Distance((a+b)*.5f,new Vector3(r.x,a.y,r.z))/run;
            int bays=Mathf.CeilToInt(run/(low?2.4f:1.13f));
            // Only expose timber on the unroofed side of the tiling front.
            void Rafter(Vector3 start,Vector3 end,float width,Color32 tint){
                float x=Vector3.Dot(start,axis)-limit,y=Vector3.Dot(end,axis)-limit;
                if(x<=0&&y<=0)return;
                if(x<0)start=Vector3.Lerp(start,end,x/(x-y));
                else if(y<0)end=Vector3.Lerp(start,end,x/(x-y));
                if((start-end).sqrMagnitude>.0025f)Beam(start,end,width,tint);
            }
            Rafter(r,s,.21f,wood);
            var lift=Vector3.up*(deck+.28f-a.y);
            a+=lift;b+=lift;c+=lift;d+=lift;
            Rafter(a,d,.17f,wood);Rafter(b,c,.17f,wood);
            for(int j=0;j<=bays;j++){
                float t=j/(float)bays;
                var u=Vector3.Lerp(a,d,t);var v=Vector3.Lerp(b,c,t);
                var peak=Vector3.Lerp(r,s,Mathf.InverseLerp(inset,1-inset,t));
                Rafter(u,peak,.153f,pine);Rafter(v,peak,.153f,pine);
                if(!low){
                    Rafter(u,v,.105f,wood);
                    if(t>=inset&&t<=1-inset)Rafter((u+v)*.5f,peak,.109f,wood);
                }
            }
            if(inset>.02f&&!low)for(int j=1;j<6;j++){
                Rafter(Vector3.Lerp(a,b,j/6f),r,.136f,pine);
                Rafter(Vector3.Lerp(d,c,j/6f),s,.136f,pine);
            }
            origin=saved;yaw=heading;scale=size;
            return true;
        }

        // Work from the surveyed finish mesh. The lower storeys are complete;
        // the next storey is installed from one end of the site to the other.
        // Cut in world space so rotated and scaled parcels retain their joints.
        struct ShellPoint {
            internal Vector3 p,n,uv;
            internal Color32 color;
            internal static ShellPoint Between(ShellPoint a,ShellPoint b,float t){
                return new ShellPoint{
                    p=Vector3.LerpUnclamped(a.p,b.p,t),
                    n=Vector3.LerpUnclamped(a.n,b.n,t).normalized,
                    uv=Vector3.LerpUnclamped(a.uv,b.uv,t),
                    color=Color32.Lerp(a.color,b.color,t)
                };
            }
        }
        readonly ShellPoint[] clipA=new ShellPoint[8],clipB=new ShellPoint[8];
        static int ClipShell(ShellPoint[] from,ShellPoint[] to,int count,Vector3 normal,float limit){
            if(count==0)return 0;
            int n=0;
            var a=from[count-1];float da=Vector3.Dot(normal,a.p)-limit;
            for(int i=0;i<count;i++){
                var b=from[i];float db=Vector3.Dot(normal,b.p)-limit;
                if((da<=0)!=(db<=0))to[n++]=ShellPoint.Between(a,b,da/(da-db));
                if(db<=0)to[n++]=b;
                a=b;da=db;
            }
            return n;
        }
        void AppendShell(ShellPoint[] points,int count,bool textured){
            if(count<3)return;
            int start=Count;
            for(int i=0;i<count;i++){
                var p=points[i];
                verts.Add(p.p);normals.Add(p.n);colors.Add(p.color);
                if(textured)kitUv.Add(p.uv);
            }
            for(int i=1;i<count-1;i++){
                indices.Add(start);indices.Add(start+i);indices.Add(start+i+1);
            }
        }
        internal void EncloseSections(float baseHeight,float topHeight,Vector3 axis,float limit){
            var src=shell;
            var uv=src.KitUV();
            bool textured=uv!=null;
            if(textured){
                kitUv??=new List<Vector3>();
                while(kitUv.Count<Count)kitUv.Add(default);
            }
            ShellPoint Point(int i)=>new ShellPoint{
                p=src.verts[i],n=src.normals[i],color=src.colors[i],uv=textured?uv[i]:default
            };
            var order=src.indices;
            for(int i=0;i<order.Count;i+=3){
                var a=Point(order[i]);var b=Point(order[i+1]);var c=Point(order[i+2]);
                clipA[0]=a;clipA[1]=b;clipA[2]=c;
                if(a.p.y<=baseHeight&&b.p.y<=baseHeight&&c.p.y<=baseHeight){
                    AppendShell(clipA,3,textured);continue;
                }
                if(a.p.y<baseHeight||b.p.y<baseHeight||c.p.y<baseHeight){
                    int lower=ClipShell(clipA,clipB,3,Vector3.up,baseHeight);
                    AppendShell(clipB,lower,textured);
                }
                // Clip the next storey between its sill and head, then at
                // the installation front. Every piece stays on its facade.
                int n=ClipShell(clipA,clipB,3,Vector3.down,-baseHeight);
                n=ClipShell(clipB,clipA,n,Vector3.up,topHeight);
                n=ClipShell(clipA,clipB,n,axis,limit);
                AppendShell(clipB,n,textured);
            }
        }

    }
}
