using UnityEngine;
using static UnityEngine.Mathf;

namespace Haven
{
    // Only surfaces that can intersect the 18 m shower field are published.
    // Reserve separate slots so a crowd cannot evict the roof of its stop.
    internal sealed class WeatherCover
    {
        const int Roofs=6,Capacity=16;
        readonly Vector4[] caps=new Vector4[Capacity],axes=new Vector4[Capacity];
        readonly float[] distances=new float[Capacity];
        Vector3 eye;
        int roofs,umbrellas,limit;
        internal int RoofCount=>roofs;
        internal int UmbrellaCount=>umbrellas;
        internal bool Active=>limit!=0;
        internal void Begin(Vector3 camera,float quality,bool active){
            eye=camera;roofs=umbrellas=0;
            limit=active&&camera.y<26?(quality<.78f?5:Capacity-Roofs):0;
        }
        void Put(int first,int cap,ref int count,Vector3 center,Vector4 shape){
            if(!Active)return;
            float sq=(center-eye).sqrMagnitude;
            if(sq>22*22)return;
            int pick=first+count;
            if(count==cap){
                pick=first;
                for(int i=first+1;i<first+cap;i++)if(distances[i]>distances[pick])pick=i;
                if(sq>=distances[pick])return;
            }else count++;
            distances[pick]=sq;
            axes[pick]=shape;
            caps[pick]=new Vector4(center.x,center.y,center.z,shape.z*shape.z+shape.w*shape.w);
        }
        internal void Roof(Vector3 center,Vector3 right,float halfWidth,float halfDepth){
            Put(0,Roofs,ref roofs,center,new Vector4(right.x,right.z,halfWidth,halfDepth));
        }
        internal void Umbrella(Vector3 center,float radius){
            if(radius>.23f)Put(Roofs,limit,ref umbrellas,center,new Vector4(0,0,radius,0));
        }
        internal bool Under(Vector3 p){
            for(int k=0;k<roofs;k++){
                var r=caps[k];var a=axes[k];
                float x=p.x-r.x,z=p.z-r.z;
                if(r.y<p.y+1.5f||r.y>p.y+3.8f||x*x+z*z>r.w)continue;
                if(Abs(x*a.x+z*a.y)<a.z&&Abs(z*a.x-x*a.y)<a.w)return true;
            }
            return false;
        }
        internal void Publish(){
            Shader.SetGlobalInteger("_DryRoofCount",roofs);
            Shader.SetGlobalInteger("_DryParasolCount",umbrellas);
            if(roofs+umbrellas==0)return;
            Shader.SetGlobalVectorArray("_DryCaps",caps);
            Shader.SetGlobalVectorArray("_DryAxes",axes);
        }
    }

    public sealed partial class Transit
    {
        internal WeatherCover cover;
    }
    public sealed partial class Mayor
    {
        readonly WeatherCover nearbyRoofs=new();
    }
    public sealed partial class BusNetwork
    {
        readonly float[] coverLengths=new float[LineCount*MaxStops];
        internal void Roofs(WeatherCover field,Vector3 eye){
            for(int j=0;j<stopCount;j++){
                ref var m=ref stopTransforms[j];
                float dx=eye.x-m.m03,dz=eye.z-m.m23;
                if(dx*dx+dz*dz>24*24)continue;
                field.Roof(m.MultiplyPoint3x4(new Vector3(-.11f,3,0)),m.GetColumn(0),1.145f,coverLengths[j]);
            }
        }
    }
}
