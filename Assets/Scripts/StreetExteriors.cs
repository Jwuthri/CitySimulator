using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Haven
{
    internal readonly struct StreetPlacement
    {
        internal readonly int index;
        internal readonly Matrix4x4 matrix;
        internal StreetPlacement(int model,Matrix4x4 transform){index=model;matrix=transform;}
    }

    public sealed partial class Geo
    {
        // The district builder records instances. On a click or selection
        // outline, emit the same indexed surface into the existing CPU probe.
        internal StreetModels streetLibrary;
        internal List<StreetPlacement> placements;
        internal float exteriorTop;
        internal void PlaceStreetModel(int index,Vector3 offset,float turn=0){
            var asset=streetLibrary[index];
            var matrix=Matrix4x4.TRS(P(offset),Quaternion.Euler(0,yaw+turn,0),scale);
            exteriorTop=Mathf.Max(exteriorTop,matrix.m13+asset.near.bounds.max.y*scale.y);
            if(placements!=null){
                placements.Add(new StreetPlacement(index,matrix));
                return;
            }
            int start=Count;
            var mesh=asset.near;
            var points=mesh.vertices;var directions=mesh.normals;
            for(int j=0;j<points.Length;j++){
                verts.Add(matrix.MultiplyPoint3x4(points[j]));
                normals.Add(matrix.MultiplyVector(directions[j]).normalized);
                colors.Add(C(0xffffff));
            }
            foreach(int j in mesh.triangles)indices.Add(start+j);
        }
    }

    internal readonly partial struct Lot
    {
        internal void StreetExterior(bool home){
            bool villa=home && level<=2;
            int model;
            if(!home)model=level==1?28:level==2?27:level<=4?25:26;
            else if(level==1)model=16+Pick(120,2);
            else if(level==2)model=18+Pick(120,4);
            else model=level==3?22:level==4?23:24;

            float x=villa?-.88f:0;
            Yard(villa?Lawn:Paving);
            if(villa){
                float approach=model==18?-2.9f:model==21?1.1f:x;
                Path(approach,-5.54f,1.55f,4.91f);
                Path(5.87f,-4.87f,3.06f,6.25f);
                Tree(-6.1f,-5.52f,4.6f+Pick(7,3),17);
                if(Pick(8,4)>0)Tree(6.21f,5.78f,5.4f+Pick(79,3),98);
                MappedArt.HedgeRow(g,V(-7.34f,.028f,.11f),.64f,.94f,14.22f,(uint)Hash(seed,103));
                MappedArt.HedgeRow(g,V(-1,.028f,7.34f),13.28f,.8f,.7f,(uint)Hash(seed,104));
                for(int side=-1;side<=1;side+=2){
                    float a=side<0?-7.42f:approach+.93f,b=side<0?approach-.93f:4.12f;
                    MappedArt.HedgeRow(g,V((a+b)*.5f,.028f,-7.31f),b-a,.7f,.74f,(uint)Hash(seed,101+side));
                }
                if(HasDrivewayCar(level,seed))
                    TransportCar();
            }else{
                for(int s=-1;s<=1;s+=2){
                    Planter(s*5.57f,.05f,-6.93f,3.4f,1.35f);
                    Tree(s*5.7f,-6.95f,4.1f+Pick(98+s,3),78+s);
                }
            }
            g.PlaceStreetModel(model,V(x,.039f,villa?1.12f:.76f));
        }

        void TransportCar()=>StreetVehicles.Parked(g,V(5.87f,.062f,-5.64f),-1,Accents[Pick(92,Accents.Length)]);
    }

    public sealed partial class HarborView
    {
        internal readonly StreetModels streetLibrary=new();
        readonly List<StreetPlacement> stagedModels=new(96);
        // There is at most one detailed mesh per chunk, either active or
        // cached. Retain its placements when the coarse mesh takes its place.
        readonly List<StreetPlacement>[] streetsByChunk=new List<StreetPlacement>[Chunks];
        readonly Plane[] streetPlanes=new Plane[6];
        readonly Matrix4x4[][] streetMatrices=new Matrix4x4[58][];
        readonly int[] streetCounts=new int[58];

        void CommitModels(int chunk){
            var list=streetsByChunk[chunk];
            if(list==null && stagedModels.Count==0)return;
            list??=streetsByChunk[chunk]=new List<StreetPlacement>(stagedModels.Count);
            list.Clear();
            list.AddRange(stagedModels);
        }

        void DrawStreetModels(){
            GeometryUtility.CalculateFrustumPlanes(cam,streetPlanes);
            var eye=cam.transform.position;
            var draw=new RenderParams(material){camera=cam,shadowCastingMode=ShadowCastingMode.On,
                receiveShadows=true,lightProbeUsage=LightProbeUsage.Off,
                motionVectorMode=MotionVectorGenerationMode.ForceNoMotion};
            for(int chunk=0;chunk<Chunks;chunk++){
                var list=streetsByChunk[chunk];
                if(coarse[chunk] || list==null || list.Count==0)continue;
                foreach(var item in list){
                    var m=item.matrix;
                    var p=new Vector3(m.m03,m.m13,m.m23);
                    bool car=item.index<8;
                    float distance=(p-eye).sqrMagnitude;
                    if(car && distance>210*210)continue;
                    var box=car?new Bounds(p+Vector3.up,new Vector3(6,3,6)):
                        new Bounds(p+Vector3.up*13,new Vector3(18,32,18));
                    if(!GeometryUtility.TestPlanesAABB(streetPlanes,box))continue;
                    int slot=2*item.index+(distance<(car?50*50:94*94)?0:1);
                    var batch=streetMatrices[slot]??=new Matrix4x4[512];
                    batch[streetCounts[slot]++]=m;
                    if(streetCounts[slot]==batch.Length)FlushModels(draw,slot);
                }
            }
            for(int slot=0;slot<streetCounts.Length;slot++)
                if(streetCounts[slot]>0)FlushModels(draw,slot);
        }

        void FlushModels(RenderParams draw,int slot){
            streetLibrary[slot/2].Draw(draw,streetMatrices[slot],streetCounts[slot],slot%2==0);
            streetCounts[slot]=0;
        }
    }
}
