using UnityEngine;
using UnityEngine.Rendering;
using static Haven.Geo;

namespace Haven
{
    // A repeated leaf mesh includes both doorways along the coach. All leaves
    // for one line share a single draw call. The track side stays closed.
    internal sealed class SlidingDoors
    {
        readonly Mesh leaves;
        readonly Matrix4x4[] poses;
        readonly float closed;
        int count;

        internal SlidingDoors(bool local,int fleetCars)
        {
            poses=new Matrix4x4[fleetCars*4];
            var g=new Geo();
            float x=local?1.56f:1.5f;
            float h=local?2.35f:2.04f;
            float y=local?1.8f:1.59f;
            closed=local?.368f:.346f;
            float w=2*closed-.022f;
            for(int side=-1;side<=1;side+=2)
            {
                float z=side*(local?2.78f:3.06f);
                g.Box(x,y,z,.045f,h,w,C(0xe4e8dd));
                g.Box(x+.031f,y+.42f,z,.032f,.96f,w-.105f,C(0x183347));
                g.Box(x+.054f,y+.47f,z,.018f,.78f,w-.188f,C(0x517b91));
                g.Box(x+.031f,y-h*.32f,z,.029f,.11f,w-.003f,C(0xf0ba41,88));
                g.Box(x+.049f,y-.245f,z,.038f,.103f,.115f,C(0x28b997,222));
            }
            leaves=g.Bake();
            leaves.name="Sliding carriage doors";
            leaves.UploadMeshData(true);
        }

        internal void Add(Vector3 center,Vector3 forward,float open)
        {
            for(int side=-1;side<=1;side+=2)
            {
                float shift=closed+(side==1?open*closed*1.88f:0);
                var turn=Quaternion.LookRotation(side*forward);
                poses[count++]=Matrix4x4.TRS(center+forward*shift,turn,Vector3.one);
                poses[count++]=Matrix4x4.TRS(center-forward*shift,turn,Vector3.one);
            }
        }

        internal void Flush(Camera camera,Material material)
        {
            if(count==0)return;
            if(material.enableInstancing && SystemInfo.supportsInstancing)
                Graphics.RenderMeshInstanced(new RenderParams(material){camera=camera,
                    shadowCastingMode=ShadowCastingMode.Off,receiveShadows=false,
                    lightProbeUsage=LightProbeUsage.Off},leaves,0,poses,count);
            else for(int j=0;j<count;j++)
                Graphics.DrawMesh(leaves,poses[j],material,0,camera,0,null,ShadowCastingMode.Off,false);
            count=0;
        }

        internal void Dispose(){if(leaves)Object.Destroy(leaves);}
    }
}
