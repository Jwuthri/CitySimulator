using UnityEngine;
using static UnityEngine.Mathf;
using static Haven.Geo;

namespace Haven
{
    internal static class LandscapeDetail
    {
        // One stand map for trunks, woodland undergrowth and foot clearance.
        internal static int Stand(int x,int z,Land land,uint seed){
            if(land==Land.Sea)return 3;
            if(Bay.Generated!=null)return Bay.Generated.Trees(x,z);
            // A stand breaks up into small gaps rather than ending at a cell edge.
            float cover=PerlinNoise(x*.109f+13,z*.109f+36)+((seed>>8)%131-65f)*.0012f;
            if(land==Land.Ridge){
                float stand=cover*.58f+.42f*PerlinNoise(x*.043f+7.72f,z*.043f+11.34f);
                return stand<.34f?0:stand<.41f?1:stand<.49f?2:stand<.57f?3:5;
            }
            return cover>.62f?5:cover>.54f?3:cover>.49f?2:cover>.443f?1:(seed&7)==0?1:0;
        }

        // Keep the first two trees at both detail levels. Offset their common
        // centre and stagger the radii so a sparse hillside has no regular rows.
        internal static Vector2 Offset(int trees,int j,uint seed,uint s){
            float a=(seed%360)*Deg2Rad+(j%2)*PI+(j/2)*1.45f+((s>>11)%51-25f)*.009f;
            float r=trees==1?.095f+(s%279)*.001f:j==4?.041f:.21f+(s%154)*.001f;
            float x=((seed>>9)%157-78f)*.001f;
            float z=((seed>>18)%157-78f)*.001f;
            return new Vector2(x+r*Cos(a),z+r*Sin(a));
        }

        internal static bool Overridden(uint mask,float u,float v){
            int slot=FloorToInt(4*u+2)+4*FloorToInt(4*v+2);
            return ((mask>>(slot*2))&3)!=0;
        }

        internal static bool AboveTreeLine(float y,uint s)
            => y>58f+(s>>16)%62;

        // Central differences are in world metres. Adjacent patches use
        // the same four samples, including where a hill crosses a seam.
        internal static Vector3 Normal(float left,float right,float south,float north)
            => new Vector3(left-right,16,south-north).normalized;

        internal static Color32 Soil(float u,float v,float shore,float y,Vector3 normal){
            if(shore<-.65f)return C(0x897c67);
            float patch=PerlinNoise(u*.15f+31,v*.15f+2);
            float climate=PerlinNoise(u*.038f+3.8f,v*.038f+5.2f);
            float dry=Clamp01(.6f+(climate-.5f)*1.45f+(patch-.5f)*.92f
                -.33f*normal.z-(Bay.Delta?.27f:0));
            var field=Color32.Lerp(C(0x597e4b),C(0xb9ad6c),dry);
            float cliff=Clamp01((.916f-normal.y)*3.6f+Max(0,y-78)*.005f+(patch-.5f)*.74f);
            var outcrop=Color32.Lerp(C(0x5d625d),C(0xa59c85),patch);
            var earth=Color32.Lerp(field,outcrop,cliff);
            // Damp sand at the waterline, then a dry bank and rooted vegetation.
            var beach=Color32.Lerp(C(0x847359),C(0xcaba96),Clamp01((shore-.39f)*4.7f));
            return Color32.Lerp(beach,earth,Clamp01((shore-.68f)*1.84f+(patch-.5f)*.56f));
        }
    }
}
