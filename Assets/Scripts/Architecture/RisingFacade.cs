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
        int[] belowDeck;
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
        internal bool FrameRoof(float deck){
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
            Beam(r,s,.21f,wood);
            var lift=Vector3.up*(deck+.28f-a.y);
            a+=lift;b+=lift;c+=lift;d+=lift;
            Beam(a,d,.17f,wood);Beam(b,c,.17f,wood);
            for(int j=0;j<=bays;j++){
                float t=j/(float)bays;
                var u=Vector3.Lerp(a,d,t);var v=Vector3.Lerp(b,c,t);
                var peak=Vector3.Lerp(r,s,Mathf.InverseLerp(inset,1-inset,t));
                Beam(u,peak,.153f,pine);Beam(v,peak,.153f,pine);
                if(!low){
                    Beam(u,v,.105f,wood);
                    if(t>=inset&&t<=1-inset)Beam((u+v)*.5f,peak,.109f,wood);
                }
            }
            if(inset>.02f&&!low)for(int j=1;j<6;j++){
                Beam(Vector3.Lerp(a,b,j/6f),r,.136f,pine);
                Beam(Vector3.Lerp(d,c,j/6f),s,.136f,pine);
            }
            origin=saved;yaw=heading;scale=size;
            return true;
        }

        // Clip in world height. A single wall panel can run from street to
        // parapet. Retain its actual texture coordinates at the slab edge.
        internal void Enclose(float height){
            var src=shell;
            var uv=src.KitUV();
            if(uv!=null){
                kitUv??=new List<Vector3>();
                while(kitUv.Count<Count)kitUv.Add(default);
            }
            if(belowDeck==null||belowDeck.Length<src.Count)belowDeck=new int[Mathf.NextPowerOfTwo(src.Count)];
            for(int i=0;i<src.Count;i++){
                var p=src.verts[i];
                if(p.y>height){belowDeck[i]=-1;continue;}
                belowDeck[i]=Count;
                verts.Add(p);normals.Add(src.normals[i]);colors.Add(src.colors[i]);
                if(uv!=null)kitUv.Add(uv[i]);
            }
            int Cut(int a,int b){
                var u=src.verts[a];var v=src.verts[b];
                if(u.y==height)return belowDeck[a];
                if(v.y==height)return belowDeck[b];
                float t=(height-u.y)/(v.y-u.y);
                verts.Add(Vector3.LerpUnclamped(u,v,t));
                normals.Add(Vector3.LerpUnclamped(src.normals[a],src.normals[b],t).normalized);
                colors.Add(Color32.Lerp(src.colors[a],src.colors[b],t));
                if(uv!=null)kitUv.Add(Vector3.LerpUnclamped(uv[a],uv[b],t));
                return Count-1;
            }
            var order=src.indices;
            for(int i=0;i<order.Count;i+=3){
                int a=order[i],b=order[i+1],c=order[i+2];
                int ia=belowDeck[a],ib=belowDeck[b],ic=belowDeck[c];
                if((ia|ib|ic)>=0){indices.Add(ia);indices.Add(ib);indices.Add(ic);continue;}
                if(ia<0&&ib<0&&ic<0)continue;
                // Rotate until a is the vertex alone on its side of the cut.
                if((ia<0)==(ib<0))(a,b,c)=(c,a,b);
                else if((ia<0)==(ic<0))(a,b,c)=(b,c,a);
                int ab=Cut(a,b),ac=Cut(a,c);
                if(belowDeck[a]>=0){
                    indices.Add(belowDeck[a]);indices.Add(ab);indices.Add(ac);
                }else{
                    indices.Add(ab);indices.Add(belowDeck[b]);indices.Add(belowDeck[c]);
                    indices.Add(ab);indices.Add(belowDeck[c]);indices.Add(ac);
                }
            }
        }
    }
}
