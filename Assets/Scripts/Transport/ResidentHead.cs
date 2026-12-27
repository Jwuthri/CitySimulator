using UnityEngine;
using System.IO;

namespace Haven
{
    public sealed partial class Geo
    {
        // Indexed, smooth-shaded MakeHuman crop. Units are relative to the
        // eye line, before the resident's body and head scales are applied.
        static class Portrait
        {
            internal static readonly Vector3[] Points, Normals;
            internal static readonly int[] Faces;
            static Portrait(){
                using var input=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("ResidentHead").bytes));
                Points=new Vector3[input.ReadInt32()];
                Normals=new Vector3[Points.Length];
                Faces=new int[input.ReadInt32()];
                Vector3 Read()=>new Vector3(input.ReadSingle(),input.ReadSingle(),input.ReadSingle());
                for(int i=0;i<Points.Length;i++){
                    Points[i]=Read();
                    Normals[i]=Read();
                }
                for(int i=0;i<Faces.Length;i++)Faces[i]=input.ReadUInt16();
            }
        }

        internal void ResidentHead(Vector3 center,Vector3 size,Color32 skin,Color32 hair,int style){
            int start=Count;
            for(int i=0;i<Portrait.Points.Length;i++){
                var p=Portrait.Points[i];
                var n=Portrait.Normals[i];
                float x=Mathf.Abs(p.x);
                var tint=skin;
                if(p.y>.088f || (p.y>.038f && p.z<.048f))tint=hair;
                else if(p.z>.105f && Mathf.Abs(p.y+.087f)+x*.19f<.016f)
                    tint=Color32.Lerp(skin,C(0x842f32),.56f);
                else if(style==3 && p.y<-.042f-x*.42f && p.z>.014f)
                    tint=Color32.Lerp(skin,hair,.82f);
                else if(p.z>.10f && Mathf.Abs(p.y)<.019f && Mathf.Abs(x-.046f)<.027f)
                    tint=Color32.Lerp(skin,C(0x39201b),.38f);
                if(p.y<-.10f && p.z<.07f)tint=Color32.Lerp(tint,C(0x391f1c),.28f);
                verts.Add(P(center+Vector3.Scale(p,size)));
                normals.Add(new Vector3(n.x*cosine+n.z*sine,n.y,n.z*cosine-n.x*sine));
                colors.Add(tint);
            }
            foreach(int index in Portrait.Faces)indices.Add(start+index);
        }
    }
}
