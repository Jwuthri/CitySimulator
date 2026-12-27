using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using Object=UnityEngine.Object;

namespace Haven
{
    internal sealed partial class CabinView
    {
        // Once per floor, rasterize just the horizontal faces of the static
        // structure into a compact height field. Reuse it for ambient contact
        // and raking sunlight even while orbiting. No extra shadow cameras.
        const int Resolution=224;
        Texture2D heights;
        byte[] heightPixels;
        List<Vector3> lightPoints;
        List<int> lightIndices;

        void FloorShadows()=>FloorShadows(plan.Width,plan.Depth,false);

        void FloorShadows(float width,float depth,bool passageLight)
        {
            if(heights==null){
                heights=new Texture2D(Resolution,Resolution,TextureFormat.R8,false,true){
                    wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear,name="Floor occlusion"};
                heightPixels=new byte[Resolution*Resolution];
                lightPoints=new List<Vector3>(32768);lightIndices=new List<int>(49152);
                var shader=Resources.Load<Shader>("Cutaway");
                if(shader!=null){
                    finish.shader=shader;
                    finish.SetTexture("_Heights",heights);
                    finish.SetVector("_Anchor",root.transform.position);
                }
            }
            System.Array.Clear(heightPixels,0,heightPixels.Length);
            finish.SetFloat("_Passage",passageLight?1:0);
            float sx=1/(width+1),sz=1/(depth+1);
            finish.SetVector("_RoomBounds",new Vector4(sx,sz,0,0));
            shell.GetVertices(lightPoints);shell.GetTriangles(lightIndices,0);
            for(int i=0;i<lightPoints.Count;i++){
                Vector3 p=lightPoints[i];
                lightPoints[i]=new Vector3((.5f+p.x*sx)*Resolution-.5f,p.y,(.5f+p.z*sz)*Resolution-.5f);
            }
            for(int k=0;k<lightIndices.Count;k+=3){
                var a=lightPoints[lightIndices[k]];
                var b=lightPoints[lightIndices[k+1]];
                var c=lightPoints[lightIndices[k+2]];
                if(a.y<.075f||Abs(a.y-b.y)>.04f||Abs(a.y-c.y)>.04f)continue;
                float dx=b.x-a.x,dz=b.z-a.z,ex=c.x-a.x,ez=c.z-a.z;
                float area=ex*dz-dx*ez;
                if(area<.001f)continue;
                int x0=Max(0,CeilToInt(Min(a.x,Min(b.x,c.x))));
                int x1=Min(Resolution-1,FloorToInt(Max(a.x,Max(b.x,c.x))));
                int z0=Max(0,CeilToInt(Min(a.z,Min(b.z,c.z))));
                int z1=Min(Resolution-1,FloorToInt(Max(a.z,Max(b.z,c.z))));
                byte h=(byte)Clamp(RoundToInt(a.y*42.5f),0,255);
                for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                    int index=z*Resolution+x;
                    if(heightPixels[index]>=h)continue;
                    float u=ex*(z-a.z)-ez*(x-a.x),v=dz*(x-a.x)-dx*(z-a.z);
                    if(u>=-.001f&&v>=-.001f&&u+v<=area+.001f)heightPixels[index]=h;
                }
            }
            heights.LoadRawTextureData(heightPixels);heights.Apply(false,false);
        }

        void Ambient(float hour,Vector3 feet,bool occupied)
        {
            float t=(hour-11.75f)*PI/12;
            finish.SetFloat("_Evening",1-SmoothStep(0,1,Clamp01(Cos(t)*2.2f+.19f)));
            finish.SetVector("_SunAngle",new Vector4(Sin(t-.76f),-Cos(t-.76f),0,0));
            finish.SetVector("_Visitor",new Vector4(feet.x,feet.y,feet.z,occupied?1:0));
        }
    }
}
